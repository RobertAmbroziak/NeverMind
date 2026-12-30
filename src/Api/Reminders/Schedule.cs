using NeverMind.Api.Account;
using NeverMind.Data.Reminders;

namespace NeverMind.Api.Reminders;

public readonly record struct Alert(DateOnly Occurrence, DateTime AtUtc);

/// <summary>
/// All date arithmetic of reminders. Pure functions: no database and no clock.
/// </summary>
public static class Schedule
{
    public const int MinutesPerDay = 1440;

    /// <summary>Unpaid payments stay on the overdue list for a quarter.</summary>
    private const int OverduePaymentDays = 92;

    /// <summary>Late birthday wishes make sense only for a few days.</summary>
    private const int OverdueAnniversaryDays = 3;

    private static readonly DateOnly Horizon = new(2200, 1, 1);

    /// <summary>Due dates from the given day on, in order. Endless for repeating reminders without an end date.</summary>
    public static IEnumerable<DateOnly> OccurrencesFrom(Reminder r, DateOnly from)
    {
        // Each date is counted from the start date, so "the 31st" returns to the 31st after a shorter month.
        for (var n = FirstIndex(r, from); ; n++)
        {
            if (n > 0 && r.Repeat == RepeatUnit.None) yield break;
            var date = Nth(r, n);
            if (date > (r.EndDate ?? Horizon) || date > Horizon) yield break;
            if (date >= from) yield return date;
        }
    }

    public static bool IsOccurrence(Reminder r, DateOnly date) => OccurrencesFrom(r, date).FirstOrDefault() == date;

    /// <summary>
    /// Past dates that still wait for "done". A missed payment stays until it is paid; for anything else
    /// only the latest date counts, so a skipped daily reminder does not pile up.
    /// </summary>
    public static List<DateOnly> Overdue(Reminder r, DateOnly today, IReadOnlySet<DateOnly> done)
    {
        var from = today.AddDays(-OverduePaymentDays);
        if (r.Kind != ReminderKind.Payment)
        {
            // Everything before the latest past date is covered by it.
            var latest = LastBefore(r, today);
            if (latest is null || OccurrencesFrom(r, today).FirstOrDefault() == today) return [];
            if (r.Kind == ReminderKind.Anniversary && latest < today.AddDays(-OverdueAnniversaryDays)) return [];
            from = latest.Value;
        }
        if (from < r.ActiveFrom) from = r.ActiveFrom;
        return OccurrencesFrom(r, from).TakeWhile(d => d < today).Where(d => !done.Contains(d)).ToList();
    }

    /// <summary>First date from today on that is not done yet.</summary>
    public static DateOnly? Next(Reminder r, DateOnly today, IReadOnlySet<DateOnly> done)
    {
        foreach (var date in OccurrencesFrom(r, today))
        {
            if (!done.Contains(date)) return date;
        }
        return null;
    }

    /// <summary>The earliest notification after the given moment, for dates that are not done.</summary>
    public static DateTime? NextAlert(Reminder r, TimeZoneInfo zone, DateTime afterUtc, IReadOnlySet<DateOnly> done)
    {
        if (r.Alerts.Count == 0) return null;
        DateTime? best = null;
        foreach (var date in OccurrencesFrom(r, SearchStart(r, zone, afterUtc)))
        {
            // Later dates cannot have an earlier alert than this one (a day of slack covers clock changes).
            if (best is not null && UserTime.ToUtc(date.ToDateTime(r.Time), zone).AddMinutes(-r.Alerts.Max()).AddDays(-1) > best) break;
            if (date < r.ActiveFrom || done.Contains(date)) continue;
            foreach (var at in AlertTimes(r, zone, date))
            {
                if (at > afterUtc && (best is null || at < best)) best = at;
            }
        }
        return best;
    }

    /// <summary>
    /// Notifications to send now: planned between the two moments (both included). After a longer break only
    /// the latest one for each date is kept, for at most three dates.
    /// </summary>
    public static List<Alert> DueAlerts(Reminder r, TimeZoneInfo zone, DateTime fromUtc, DateTime nowUtc, IReadOnlySet<DateOnly> done)
    {
        if (r.Alerts.Count == 0) return [];
        var lastDate = DateOnly.FromDateTime(nowUtc.AddMinutes(Math.Max(0, r.Alerts.Max())).AddDays(2));
        return OccurrencesFrom(r, SearchStart(r, zone, fromUtc))
            .TakeWhile(d => d <= lastDate)
            .Where(d => d >= r.ActiveFrom && !done.Contains(d))
            .Select(d => (Date: d, Times: AlertTimes(r, zone, d).Where(t => t >= fromUtc && t <= nowUtc).ToList()))
            .Where(x => x.Times.Count > 0)
            .Select(x => new Alert(x.Date, x.Times.Max()))
            .OrderByDescending(a => a.AtUtc)
            .Take(3)
            .Reverse()
            .ToList();
    }

    /// <summary>"The day before" means the same wall-clock hour, also when the clocks change in between.</summary>
    private static IEnumerable<DateTime> AlertTimes(Reminder r, TimeZoneInfo zone, DateOnly date) =>
        r.Alerts.Select(minutes => UserTime.ToUtc(date.ToDateTime(r.Time).AddMinutes(-minutes), zone));

    private static DateOnly SearchStart(Reminder r, TimeZoneInfo zone, DateTime utc)
    {
        var daysAfterDue = Math.Max(0, -r.Alerts.Min()) / MinutesPerDay + 2;
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone)).AddDays(-daysAfterDue);
    }

    private static DateOnly? LastBefore(Reminder r, DateOnly day)
    {
        for (var n = FirstIndex(r, day) + 1; n >= 0; n--)
        {
            if (n > 0 && r.Repeat == RepeatUnit.None) continue;
            var date = Nth(r, n);
            if (date < day && !(date > r.EndDate)) return date;
        }
        return null;
    }

    private static DateOnly Nth(Reminder r, int n) => r.Repeat switch
    {
        RepeatUnit.Day => r.StartDate.AddDays(n * r.Interval),
        RepeatUnit.Week => r.StartDate.AddDays(n * r.Interval * 7),
        RepeatUnit.Month => r.StartDate.AddMonths(n * r.Interval),
        RepeatUnit.Year => r.StartDate.AddYears(n * r.Interval),
        _ => r.StartDate,
    };

    /// <summary>An index at or just before the first date from the given day on.</summary>
    private static int FirstIndex(Reminder r, DateOnly from)
    {
        if (from <= r.StartDate) return 0;
        var days = from.DayNumber - r.StartDate.DayNumber;
        var months = (from.Year - r.StartDate.Year) * 12 + from.Month - r.StartDate.Month;
        var index = r.Repeat switch
        {
            RepeatUnit.Day => days / r.Interval,
            RepeatUnit.Week => days / (7 * r.Interval),
            RepeatUnit.Month => months / r.Interval,
            RepeatUnit.Year => (from.Year - r.StartDate.Year) / r.Interval,
            _ => 0,
        };
        return Math.Max(0, index - 1);
    }
}
