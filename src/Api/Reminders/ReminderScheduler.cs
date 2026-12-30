using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NeverMind.Api.Account;
using NeverMind.Api.Push;
using NeverMind.Data;
using NeverMind.Data.Reminders;

namespace NeverMind.Api.Reminders;

/// <summary>
/// Sends due notifications every 20 seconds. The plan is in the database (NextAlertAtUtc, SnoozedUntilUtc),
/// so after a restart everything missed in the meantime is sent. Run one instance of the API only.
/// </summary>
public sealed class ReminderScheduler(IServiceScopeFactory scopes, ILogger<ReminderScheduler> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await TickAsync(stop);
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                logger.LogError(ex, "Reminder scheduler tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stop));
    }

    private async Task TickAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        List<Guid> ids;
        using (var scope = scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ids = await db.Set<Reminder>()
                .Where(r => r.PushEnabled && (r.NextAlertAtUtc <= now
                    || r.Occurrences.Any(o => o.SnoozedUntilUtc <= now)))
                .OrderBy(r => r.NextAlertAtUtc)
                .Select(r => r.Id)
                .Take(500)
                .ToListAsync(ct);
        }

        foreach (var id in ids)
        {
            // One broken reminder must not stop the others.
            try
            {
                using var scope = scopes.CreateScope();
                await ProcessAsync(scope.ServiceProvider, id, now, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Reminder {Id} could not be processed", id);
            }
        }
    }

    private static async Task ProcessAsync(IServiceProvider services, Guid id, DateTime now, CancellationToken ct)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var reminder = await db.Set<Reminder>().Include(r => r.Occurrences).SingleOrDefaultAsync(r => r.Id == id, ct);
        if (reminder is null || !reminder.PushEnabled) return;

        var user = await db.Users.Where(u => u.Id == reminder.UserId).Select(u => new { u.TimeZoneId, u.Language }).SingleAsync(ct);
        var zone = UserTime.Zone(user.TimeZoneId);
        CultureInfo.CurrentUICulture = new CultureInfo(user.Language); // L.T() below; ends with this async method
        var dates = new SortedSet<DateOnly>();

        if (reminder.NextAlertAtUtc is { } planned && planned <= now)
        {
            dates.UnionWith(Schedule.DueAlerts(reminder, zone, planned, now, ReminderService.DoneDates(reminder)).Select(a => a.Occurrence));
        }
        foreach (var occurrence in reminder.Occurrences.Where(o => o.SnoozedUntilUtc <= now))
        {
            occurrence.SnoozedUntilUtc = null;
            if (occurrence.DoneAtUtc is null) dates.Add(occurrence.Date);
        }

        // Saved before sending: a failure while saving must not repeat the same notification every 20 seconds.
        ReminderService.Reschedule(reminder, zone, now);
        await db.SaveChangesAsync(ct);

        var push = services.GetRequiredService<PushService>();
        var tokens = services.GetRequiredService<ReminderActionTokens>();
        var reminders = services.GetRequiredService<ReminderService>();
        foreach (var date in dates)
        {
            var result = await push.SendAsync(reminder.UserId, Message(reminder, date, zone, now, tokens), ct);
            if (result == PushResult.TemporaryFailure && UserTime.ToUtc(date.ToDateTime(reminder.Time), zone) > now.AddDays(-1)
                && reminders.Touch(reminder, date) is { } retry)
            {
                retry.SnoozedUntilUtc = now + RetryDelay;
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private static PushMessage Message(Reminder r, DateOnly date, TimeZoneInfo zone, DateTime now, ReminderActionTokens tokens)
    {
        var culture = new CultureInfo(L.IsEnglish ? "en-GB" : "pl-PL");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, zone));
        var when = (date.DayNumber - today.DayNumber) switch
        {
            0 => L.T("Dziś", "Today"),
            1 => L.T("Jutro", "Tomorrow"),
            -1 => L.T("Termin był wczoraj", "Was due yesterday"),
            < 0 => L.T("Termin był ", "Was due on ") + date.ToString("d MMMM", culture),
            _ => date.ToString("dddd, d MMMM", culture),
        };
        var body = $"{when}, {r.Time:HH\\:mm}";
        if (r.Amount is { } amount) body += $" · {amount.ToString("N2", culture)} zł";
        if (!string.IsNullOrWhiteSpace(r.Note)) body += $"\n{(r.Note.Length > 200 ? r.Note[..200] + "…" : r.Note)}";

        return new PushMessage(r.Title, char.ToUpper(body[0], culture) + body[1..], $"/przypomnienia/{r.Id}",
            $"reminder-{r.Id:N}-{date.DayNumber}", tokens.Create(r.Id, date));
    }
}
