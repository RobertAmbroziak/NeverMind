namespace NeverMind.Data.Reminders;

public enum ReminderKind
{
    General,
    Payment,
    Anniversary,
}

public enum RepeatUnit
{
    None,
    Day,
    Week,
    Month,
    Year,
}

public class Reminder
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Note { get; set; }

    public ReminderKind Kind { get; set; }

    /// <summary>Payments only: how much to pay (PLN).</summary>
    public decimal? Amount { get; set; }

    /// <summary>Date of the first occurrence, in the user's time zone. Later ones are always counted from it.</summary>
    public DateOnly StartDate { get; set; }

    public TimeOnly Time { get; set; }

    public RepeatUnit Repeat { get; set; }

    /// <summary>Every how many units, e.g. 3 with Month = quarterly.</summary>
    public int Interval { get; set; } = 1;

    public DateOnly? EndDate { get; set; }

    /// <summary>
    /// When to notify, in minutes before the due time. 0 = at the due time, 1440 = the day before,
    /// negative = after the due time (only while the occurrence is not done).
    /// </summary>
    public List<int> Alerts { get; set; } = [];

    public bool PushEnabled { get; set; } = true;

    /// <summary>Occurrences before this date are never overdue (e.g. a birthday entered with the year of birth).</summary>
    public DateOnly ActiveFrom { get; set; }

    /// <summary>When the scheduler has to look at this reminder next. Null = nothing more to send.</summary>
    public DateTime? NextAlertAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public List<ReminderOccurrence> Occurrences { get; set; } = [];
}

/// <summary>State of one due date. The row exists only after the user (or a retry) touched that date.</summary>
public class ReminderOccurrence
{
    public Guid Id { get; set; }

    public Guid ReminderId { get; set; }

    public Reminder Reminder { get; set; } = null!;

    public DateOnly Date { get; set; }

    public DateTime? DoneAtUtc { get; set; }

    /// <summary>Send the notification again at this time (snoozed by the user, or a failed delivery).</summary>
    public DateTime? SnoozedUntilUtc { get; set; }
}

/// <summary>Defaults for new reminders.</summary>
public class ReminderSettings
{
    public Guid UserId { get; set; }

    public TimeOnly DefaultTime { get; set; } = new(9, 0);

    public List<int> DefaultAlerts { get; set; } = [1440, 0];
}
