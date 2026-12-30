using Microsoft.EntityFrameworkCore;
using NeverMind.Api.Account;
using NeverMind.Api.Auth;
using NeverMind.Api.Modules;
using NeverMind.Data;
using NeverMind.Data.Reminders;

namespace NeverMind.Api.Reminders;

/// <summary>Recurring payments, anniversaries and any other reminders, delivered as push notifications.</summary>
public sealed class RemindersModule : IAppModule
{
    private const int MaxReminders = 500;
    private const int MaxAlerts = 10;
    private const int MinAlert = -30 * Schedule.MinutesPerDay;
    private const int MaxAlert = 365 * Schedule.MinutesPerDay;

    public string Id => "reminders";

    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<ReminderService>();
        services.AddSingleton<ReminderActionTokens>();
        services.AddHostedService<ReminderScheduler>();
    }

    public void MapEndpoints(RouteGroupBuilder group)
    {
        group.MapGet("/", async (CurrentUser me, AppDbContext db, CancellationToken ct) =>
        {
            var today = await me.TodayAsync(ct);
            var userId = me.Id;
            var reminders = await db.Set<Reminder>().AsNoTracking().Include(r => r.Occurrences).Where(r => r.UserId == userId).ToListAsync(ct);
            return reminders.Select(r => ToDto(r, today)).OrderBy(r => r.Next ?? DateOnly.MaxValue).ThenBy(r => r.Time).ThenBy(r => r.Title);
        });

        group.MapGet("/{id:guid}", async (Guid id, CurrentUser me, ReminderService service, CancellationToken ct) =>
        {
            var r = await service.FindAsync(me.Id, id, ct);
            return r is null ? NotFound() : Results.Ok(ToDetails(r, await me.TodayAsync(ct)));
        });

        group.MapPost("/", async (ReminderRequest request, CurrentUser me, AppDbContext db, CancellationToken ct) =>
        {
            var today = await me.TodayAsync(ct);
            if (Validate(request) is { } error) return error;
            if (request.Repeat == RepeatUnit.None && request.StartDate < today) return PastDate();
            var userId = me.Id;
            if (await db.Set<Reminder>().CountAsync(r => r.UserId == userId, ct) >= MaxReminders)
            {
                return AuthEndpoints.Error(400, "too_many", L.T("Masz już 500 przypomnień. Usuń niepotrzebne.", "You already have 500 reminders. Delete some first."));
            }

            var r = new Reminder { Id = Guid.NewGuid(), UserId = userId, CreatedAtUtc = DateTime.UtcNow, ActiveFrom = today };
            Apply(r, request);
            ReminderService.Reschedule(r, await me.ZoneAsync(ct), DateTime.UtcNow);
            db.Add(r);
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToDto(r, today));
        });

        group.MapPut("/{id:guid}", async (Guid id, ReminderRequest request, CurrentUser me, ReminderService service, AppDbContext db, CancellationToken ct) =>
        {
            var today = await me.TodayAsync(ct);
            if (Validate(request) is { } error) return error;
            var r = await service.FindAsync(me.Id, id, ct);
            if (r is null) return NotFound();

            if (r.StartDate != request.StartDate || r.Repeat != request.Repeat || r.Interval != request.Interval)
            {
                if (request.Repeat == RepeatUnit.None && request.StartDate < today) return PastDate();
                r.ActiveFrom = today; // dates of the new schedule must not show up as overdue
            }
            Apply(r, request);
            ReminderService.Reschedule(r, await me.ZoneAsync(ct), DateTime.UtcNow);
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToDto(r, today));
        });

        group.MapDelete("/{id:guid}", async (Guid id, CurrentUser me, AppDbContext db, CancellationToken ct) =>
        {
            var userId = me.Id;
            var deleted = await db.Set<Reminder>().Where(r => r.Id == id && r.UserId == userId).ExecuteDeleteAsync(ct);
            return deleted == 0 ? NotFound() : Results.NoContent();
        });

        group.MapPut("/{id:guid}/push", async (Guid id, PushToggleRequest request, CurrentUser me, ReminderService service, AppDbContext db, CancellationToken ct) =>
        {
            var r = await service.FindAsync(me.Id, id, ct);
            if (r is null) return NotFound();
            r.PushEnabled = request.Enabled;
            // A snooze from before the pause must not fire when the reminder is turned on again.
            if (!request.Enabled) r.Occurrences.ForEach(o => o.SnoozedUntilUtc = null);
            ReminderService.Reschedule(r, await me.ZoneAsync(ct), DateTime.UtcNow);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        group.MapPut("/{id:guid}/occurrences/{date}/done", (Guid id, DateOnly date, CurrentUser me, ReminderService service, CancellationToken ct) =>
            SetDoneAsync(id, date, true, me, service, ct));

        group.MapDelete("/{id:guid}/occurrences/{date}/done", (Guid id, DateOnly date, CurrentUser me, ReminderService service, CancellationToken ct) =>
            SetDoneAsync(id, date, false, me, service, ct));

        group.MapPost("/{id:guid}/occurrences/{date}/snooze", async (Guid id, DateOnly date, SnoozeRequest request, CurrentUser me, ReminderService service, CancellationToken ct) =>
        {
            if (request.Minutes is < 5 or > 7 * Schedule.MinutesPerDay) return Invalid(L.T("Odłożyć można na od 5 minut do 7 dni.", "Snooze for 5 minutes to 7 days."));
            var r = await service.FindAsync(me.Id, id, ct);
            return r is not null && await service.SnoozeAsync(r, date, request.Minutes, ct) ? Results.NoContent() : NotFound();
        });

        group.MapDelete("/{id:guid}/occurrences/{date}/snooze", async (Guid id, DateOnly date, CurrentUser me, ReminderService service, CancellationToken ct) =>
        {
            var r = await service.FindAsync(me.Id, id, ct);
            return r is not null && await service.CancelSnoozeAsync(r, date, ct) ? Results.NoContent() : NotFound();
        });

        group.MapGet("/settings", async (CurrentUser me, AppDbContext db, CancellationToken ct) =>
        {
            var settings = await db.Set<ReminderSettings>().FindAsync([me.Id], ct) ?? new ReminderSettings();
            return new ReminderSettingsDto(settings.DefaultTime, settings.DefaultAlerts);
        });

        group.MapPut("/settings", async (ReminderSettingsDto request, CurrentUser me, AppDbContext db, CancellationToken ct) =>
        {
            if (!AreValidAlerts(request.DefaultAlerts)) return InvalidAlerts();
            var settings = await db.Set<ReminderSettings>().FindAsync([me.Id], ct);
            if (settings is null)
            {
                settings = new ReminderSettings { UserId = me.Id };
                db.Add(settings);
            }
            settings.DefaultTime = request.DefaultTime;
            settings.DefaultAlerts = Normalize(request.DefaultAlerts);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // Buttons of a notification. The signed token replaces the session.
        group.MapPost("/push-action", async (PushActionRequest request, ReminderActionTokens tokens, ReminderService service, AppDbContext db, CancellationToken ct) =>
        {
            if (tokens.Read(request.Token) is not { } target) return Invalid(L.T("To powiadomienie wygasło.", "This notification has expired."));
            var r = await db.Set<Reminder>().Include(x => x.Occurrences).SingleOrDefaultAsync(x => x.Id == target.ReminderId, ct);
            if (r is null) return NotFound();

            var ok = request.Action switch
            {
                "done" => await service.SetDoneAsync(r, target.Date, true,
                    UserTime.Zone(await db.Users.Where(u => u.Id == r.UserId).Select(u => u.TimeZoneId).SingleAsync(ct)), ct),
                "snooze" => await service.SnoozeAsync(r, target.Date, 60, ct),
                _ => false,
            };
            // The service worker confirms the snooze with this time.
            return ok ? Results.Ok(new PushActionResult(r.Occurrences.Find(o => o.Date == target.Date)?.SnoozedUntilUtc)) : NotFound();
        }).AllowAnonymous();
    }

    public async Task<ModuleHome> HomeAsync(AppDbContext db, Guid userId, DateOnly today, DateOnly until, CancellationToken ct)
    {
        var reminders = await db.Set<Reminder>().AsNoTracking().Include(r => r.Occurrences).Where(r => r.UserId == userId).ToListAsync(ct);
        var items = new List<HomeItem>();
        var active = 0;
        foreach (var r in reminders)
        {
            var done = ReminderService.DoneDates(r);
            var overdue = Schedule.Overdue(r, today, done);
            if (overdue.Count > 0 || Schedule.Next(r, today, done) is not null) active++;

            // Done dates stay visible only today, as ticked off.
            var dates = overdue.Concat(Schedule.OccurrencesFrom(r, today).TakeWhile(d => d <= until).Where(d => d == today || !done.Contains(d)));
            // A daily reminder would fill the whole week: after today show just its next date.
            if (r.Repeat == RepeatUnit.Day) dates = dates.Where(d => d <= today);
            items.AddRange(dates.Select(d => new HomeItem(Id, r.Id.ToString(), r.Title, d, r.Time, done.Contains(d), $"/przypomnienia/{r.Id}", r.Amount)));
        }
        return new ModuleHome(active, items);
    }

    public async Task MoveUserDataAsync(AppDbContext db, Guid fromUserId, Guid toUserId, CancellationToken ct) =>
        await db.Set<Reminder>().Where(r => r.UserId == fromUserId).ExecuteUpdateAsync(s => s.SetProperty(r => r.UserId, toUserId), ct);

    private static async Task<IResult> SetDoneAsync(Guid id, DateOnly date, bool done, CurrentUser me, ReminderService service, CancellationToken ct)
    {
        var r = await service.FindAsync(me.Id, id, ct);
        return r is not null && await service.SetDoneAsync(r, date, done, await me.ZoneAsync(ct), ct) ? Results.NoContent() : NotFound();
    }

    private static void Apply(Reminder r, ReminderRequest request)
    {
        r.Title = request.Title!.Trim();
        r.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        r.Kind = request.Kind;
        r.Amount = request.Kind == ReminderKind.Payment ? request.Amount : null;
        r.StartDate = request.StartDate;
        r.Time = new TimeOnly(request.Time.Hour, request.Time.Minute);
        r.Repeat = request.Repeat;
        r.Interval = request.Repeat == RepeatUnit.None ? 1 : request.Interval;
        r.EndDate = request.Repeat == RepeatUnit.None ? null : request.EndDate;
        r.Alerts = Normalize(request.Alerts!);
        r.PushEnabled = request.PushEnabled;
    }

    private static IResult? Validate(ReminderRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Title) || r.Title.Trim().Length > 200) return Invalid(L.T("Podaj tytuł (do 200 znaków).", "Enter a title (up to 200 characters)."));
        if (r.Note?.Trim().Length > 2000) return Invalid(L.T("Notatka może mieć do 2000 znaków.", "A note can have up to 2000 characters."));
        if (!Enum.IsDefined(r.Kind) || !Enum.IsDefined(r.Repeat)) return Invalid(L.T("Nieznany rodzaj przypomnienia.", "Unknown kind of reminder."));
        if (r.Amount is < 0 or > 1_000_000_000) return Invalid(L.T("Podaj poprawną kwotę.", "Enter a valid amount."));
        if (r.StartDate.Year is < 1900 or > 2100) return Invalid(L.T("Podaj poprawną datę.", "Enter a valid date."));
        if (r.Repeat != RepeatUnit.None && r.Interval is < 1 or > 99) return Invalid(L.T("Odstęp musi wynosić od 1 do 99.", "The interval must be 1 to 99."));
        if (r.Repeat != RepeatUnit.None && r.EndDate < r.StartDate) return Invalid(L.T("Koniec nie może być przed początkiem.", "The end cannot be before the start."));
        return AreValidAlerts(r.Alerts) ? null : InvalidAlerts();
    }

    private static bool AreValidAlerts(List<int>? alerts) => alerts is { Count: <= MaxAlerts } && alerts.All(a => a is >= MinAlert and <= MaxAlert);

    private static List<int> Normalize(List<int> alerts) => alerts.Distinct().OrderDescending().ToList();

    private static ReminderDto ToDto(Reminder r, DateOnly today)
    {
        var done = ReminderService.DoneDates(r);
        var overdue = Schedule.Overdue(r, today, done);
        return new ReminderDto(r.Id, r.Title, r.Note, r.Kind, r.Amount, r.StartDate, r.Time, r.Repeat, r.Interval, r.EndDate, r.Alerts, r.PushEnabled,
            overdue.Count > 0 ? overdue[0] : Schedule.Next(r, today, done), overdue.Count > 0);
    }

    private static ReminderDetailsDto ToDetails(Reminder r, DateOnly today)
    {
        var done = ReminderService.DoneDates(r);
        var open = Schedule.Overdue(r, today, done);
        if (Schedule.Next(r, today, done) is { } next) open.Add(next);
        var rows = r.Occurrences.ToDictionary(o => o.Date);
        return new ReminderDetailsDto(
            ToDto(r, today),
            open.Select(d => new OccurrenceDto(d, null, rows.GetValueOrDefault(d)?.SnoozedUntilUtc)).ToList(),
            r.Occurrences.Where(o => o.DoneAtUtc is not null).OrderByDescending(o => o.Date).Take(12)
                .Select(o => new OccurrenceDto(o.Date, o.DoneAtUtc, null)).ToList());
    }

    private static IResult NotFound() => AuthEndpoints.Error(404, "not_found", L.T("Nie ma takiego przypomnienia lub terminu.", "There is no such reminder or date."));

    private static IResult Invalid(string message) => AuthEndpoints.Error(400, "invalid", message);

    private static IResult InvalidAlerts() => Invalid(L.T("Wybierz do 10 powiadomień: od roku przed terminem do 30 dni po nim.", "Choose up to 10 notifications: from a year before to 30 days after the due time."));

    private static IResult PastDate() => Invalid(L.T("Ta data już minęła. Wybierz dzisiejszą lub późniejszą.", "This date has passed. Choose today or later."));
}
