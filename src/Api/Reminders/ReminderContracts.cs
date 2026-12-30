using NeverMind.Data.Reminders;

namespace NeverMind.Api.Reminders;

public sealed record ReminderRequest(
    string? Title,
    string? Note,
    ReminderKind Kind,
    decimal? Amount,
    DateOnly StartDate,
    TimeOnly Time,
    RepeatUnit Repeat,
    int Interval,
    DateOnly? EndDate,
    List<int>? Alerts,
    bool PushEnabled);

/// <param name="Next">The date to act on: the oldest overdue one, otherwise the next one. Null = finished.</param>
public sealed record ReminderDto(
    Guid Id,
    string Title,
    string? Note,
    ReminderKind Kind,
    decimal? Amount,
    DateOnly StartDate,
    TimeOnly Time,
    RepeatUnit Repeat,
    int Interval,
    DateOnly? EndDate,
    List<int> Alerts,
    bool PushEnabled,
    DateOnly? Next,
    bool IsOverdue);

public sealed record OccurrenceDto(DateOnly Date, DateTime? DoneAtUtc, DateTime? SnoozedUntilUtc);

public sealed record ReminderDetailsDto(ReminderDto Reminder, List<OccurrenceDto> Open, List<OccurrenceDto> History);

public sealed record PushToggleRequest(bool Enabled);

public sealed record SnoozeRequest(int Minutes);

public sealed record PushActionResult(DateTime? SnoozedUntilUtc);

public sealed record ReminderSettingsDto(TimeOnly DefaultTime, List<int> DefaultAlerts);

public sealed record PushActionRequest(string? Token, string? Action);
