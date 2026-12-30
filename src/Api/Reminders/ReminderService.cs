using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NeverMind.Api.Account;
using NeverMind.Data;
using NeverMind.Data.Reminders;

namespace NeverMind.Api.Reminders;

/// <summary>Changes of reminder state shared by the API, the notification buttons and the scheduler.</summary>
public sealed class ReminderService(AppDbContext db)
{
    public static HashSet<DateOnly> DoneDates(Reminder r) =>
        r.Occurrences.Where(o => o.DoneAtUtc is not null).Select(o => o.Date).ToHashSet();

    public static void Reschedule(Reminder r, TimeZoneInfo zone, DateTime nowUtc) =>
        r.NextAlertAtUtc = r.PushEnabled ? Schedule.NextAlert(r, zone, nowUtc, DoneDates(r)) : null;

    public Task<Reminder?> FindAsync(Guid userId, Guid id, CancellationToken ct) =>
        db.Set<Reminder>().Include(r => r.Occurrences).SingleOrDefaultAsync(r => r.Id == id && r.UserId == userId, ct);

    /// <summary>Returns false when the reminder does not fall on that date.</summary>
    public async Task<bool> SetDoneAsync(Reminder r, DateOnly date, bool done, TimeZoneInfo zone, CancellationToken ct)
    {
        var occurrence = Touch(r, date);
        if (occurrence is null) return false;
        occurrence.DoneAtUtc = done ? occurrence.DoneAtUtc ?? DateTime.UtcNow : null;
        occurrence.SnoozedUntilUtc = null;
        Reschedule(r, zone, DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> SnoozeAsync(Reminder r, DateOnly date, int minutes, CancellationToken ct)
    {
        var occurrence = Touch(r, date);
        if (occurrence is null) return false;
        if (occurrence.DoneAtUtc is null) occurrence.SnoozedUntilUtc = DateTime.UtcNow.AddMinutes(minutes);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> CancelSnoozeAsync(Reminder r, DateOnly date, CancellationToken ct)
    {
        if (r.Occurrences.Find(o => o.Date == date) is not { } occurrence) return false;
        occurrence.SnoozedUntilUtc = null;
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>The time zone moves every planned notification.</summary>
    public async Task RescheduleAllAsync(Guid userId, TimeZoneInfo zone, CancellationToken ct)
    {
        foreach (var r in await db.Set<Reminder>().Include(r => r.Occurrences).Where(r => r.UserId == userId).ToListAsync(ct))
        {
            Reschedule(r, zone, DateTime.UtcNow);
        }
        await db.SaveChangesAsync(ct);
    }

    public ReminderOccurrence? Touch(Reminder r, DateOnly date)
    {
        var occurrence = r.Occurrences.SingleOrDefault(o => o.Date == date);
        if (occurrence is not null) return occurrence;
        if (!Schedule.IsOccurrence(r, date)) return null;
        occurrence = new ReminderOccurrence { Id = Guid.NewGuid(), ReminderId = r.Id, Date = date };
        db.Add(occurrence); // also appears in r.Occurrences
        return occurrence;
    }
}

/// <summary>
/// Signed token inside a notification. It lets the "Done" button work without a session, only for that one
/// reminder and date, and only for a week.
/// </summary>
public sealed class ReminderActionTokens(IDataProtectionProvider protection)
{
    private readonly ITimeLimitedDataProtector _protector =
        protection.CreateProtector("reminder-push-action").ToTimeLimitedDataProtector();

    public string Create(Guid reminderId, DateOnly date) => _protector.Protect($"{reminderId:N}|{date.DayNumber}", TimeSpan.FromDays(7));

    public (Guid ReminderId, DateOnly Date)? Read(string? token)
    {
        try
        {
            var parts = _protector.Unprotect(token ?? string.Empty).Split('|');
            return (Guid.ParseExact(parts[0], "N"), DateOnly.FromDayNumber(int.Parse(parts[1])));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
