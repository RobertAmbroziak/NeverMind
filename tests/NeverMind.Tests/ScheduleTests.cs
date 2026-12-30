using NeverMind.Api.Account;
using NeverMind.Api.Reminders;
using NeverMind.Data.Reminders;
using Xunit;

namespace NeverMind.Tests;

public class ScheduleTests
{
    private static readonly TimeZoneInfo Warsaw = UserTime.Zone("Europe/Warsaw");
    private static readonly HashSet<DateOnly> Nothing = [];

    private static DateOnly D(string date) => DateOnly.Parse(date);

    private static DateTime Utc(string time) => DateTime.SpecifyKind(DateTime.Parse(time), DateTimeKind.Utc);

    private static Reminder Make(string start, RepeatUnit repeat, int interval = 1, string time = "09:00", ReminderKind kind = ReminderKind.General, params int[] alerts) => new()
    {
        StartDate = D(start), Repeat = repeat, Interval = interval, Time = TimeOnly.Parse(time), Kind = kind,
        ActiveFrom = D(start), Alerts = alerts.Length == 0 ? [0] : [.. alerts],
    };

    [Fact]
    public void Monthly_on_the_31st_uses_the_last_day_and_comes_back_to_the_31st()
    {
        var r = Make("2027-01-31", RepeatUnit.Month);
        Assert.Equal([D("2027-01-31"), D("2027-02-28"), D("2027-03-31"), D("2027-04-30")], Schedule.OccurrencesFrom(r, D("2027-01-01")).Take(4));
        Assert.Equal(D("2028-02-29"), Schedule.OccurrencesFrom(r, D("2028-02-01")).First());
        Assert.True(Schedule.IsOccurrence(r, D("2027-02-28")));
        Assert.False(Schedule.IsOccurrence(r, D("2027-03-28")));
    }

    [Fact]
    public void Leap_day_birthday_falls_on_the_28th_in_common_years()
    {
        var r = Make("1988-02-29", RepeatUnit.Year);
        Assert.Equal([D("2027-02-28"), D("2028-02-29")], Schedule.OccurrencesFrom(r, D("2027-01-01")).Take(2));
    }

    [Theory]
    [InlineData(RepeatUnit.Day, 3)]
    [InlineData(RepeatUnit.Week, 2)]
    [InlineData(RepeatUnit.Month, 3)]
    [InlineData(RepeatUnit.Year, 2)]
    public void Starting_in_the_middle_gives_the_same_dates_as_counting_from_the_beginning(RepeatUnit unit, int interval)
    {
        var r = Make("2020-05-31", unit, interval);
        var all = Schedule.OccurrencesFrom(r, r.StartDate).TakeWhile(d => d.Year < 2028).ToList();
        for (var day = D("2020-05-01"); day < D("2024-01-01"); day = day.AddDays(1))
        {
            Assert.Equal(all.First(d => d >= day), Schedule.OccurrencesFrom(r, day).First());
        }
    }

    [Fact]
    public void End_date_and_single_reminders_stop()
    {
        var r = Make("2027-01-10", RepeatUnit.Month);
        r.EndDate = D("2027-03-10");
        Assert.Equal(3, Schedule.OccurrencesFrom(r, D("2027-01-01")).Count());
        Assert.Single(Schedule.OccurrencesFrom(Make("2027-01-10", RepeatUnit.None), D("2020-01-01")));
        Assert.Empty(Schedule.OccurrencesFrom(Make("2027-01-10", RepeatUnit.None), D("2027-01-11")));
    }

    [Fact]
    public void Day_before_keeps_the_hour_across_the_spring_clock_change()
    {
        // Clocks change on 28 March 2027: 10:00 is 09:00 UTC the day before and 08:00 UTC on the day.
        var r = Make("2027-03-28", RepeatUnit.None, time: "10:00", alerts: [1440, 0]);
        var first = Schedule.NextAlert(r, Warsaw, Utc("2027-03-01"), Nothing);
        Assert.Equal(Utc("2027-03-27 09:00"), first);
        Assert.Equal(Utc("2027-03-28 08:00"), Schedule.NextAlert(r, Warsaw, first!.Value, Nothing));
    }

    [Fact]
    public void Skipped_hour_moves_forward_and_repeated_hour_means_the_first_one()
    {
        Assert.Equal(Utc("2027-03-28 01:30"), UserTime.ToUtc(new DateTime(2027, 3, 28, 2, 30, 0), Warsaw)); // 03:30 summer time
        Assert.Equal(Utc("2027-10-31 00:30"), UserTime.ToUtc(new DateTime(2027, 10, 31, 2, 30, 0), Warsaw)); // still summer time
    }

    [Fact]
    public void Done_date_gets_no_more_alerts_but_the_next_month_does()
    {
        var r = Make("2027-01-10", RepeatUnit.Month, alerts: [1440, 0]);
        Assert.Equal(Utc("2027-01-09 08:00"), Schedule.NextAlert(r, Warsaw, Utc("2027-01-05"), Nothing));
        Assert.Equal(Utc("2027-02-09 08:00"), Schedule.NextAlert(r, Warsaw, Utc("2027-01-09 08:00"), new HashSet<DateOnly> { D("2027-01-10") }));
    }

    [Fact]
    public void Alerts_after_the_due_time_are_planned_until_done()
    {
        var r = Make("2027-01-10", RepeatUnit.None, alerts: [0, -1440, -2880]);
        Assert.Equal(Utc("2027-01-12 08:00"), Schedule.NextAlert(r, Warsaw, Utc("2027-01-11 08:00"), Nothing));
        Assert.Null(Schedule.NextAlert(r, Warsaw, Utc("2027-01-12 08:00"), Nothing));
        Assert.Null(Schedule.NextAlert(r, Warsaw, Utc("2027-01-11 08:00"), new HashSet<DateOnly> { D("2027-01-10") }));
    }

    [Fact]
    public void After_an_outage_each_date_is_sent_once_and_only_the_latest_three()
    {
        var once = Make("2027-01-10", RepeatUnit.None, alerts: [1440, 60, 0]);
        Assert.Equal([new Alert(D("2027-01-10"), Utc("2027-01-10 08:00"))],
            Schedule.DueAlerts(once, Warsaw, Utc("2027-01-09 08:00"), Utc("2027-01-10 12:00"), Nothing));

        var daily = Make("2027-01-01", RepeatUnit.Day);
        Assert.Equal([D("2027-01-08"), D("2027-01-09"), D("2027-01-10")],
            Schedule.DueAlerts(daily, Warsaw, Utc("2027-01-02 08:00"), Utc("2027-01-10 12:00"), Nothing).Select(a => a.Occurrence));
    }

    [Fact]
    public void Missed_payments_pile_up_but_a_missed_daily_reminder_does_not()
    {
        var payment = Make("2027-01-10", RepeatUnit.Month, kind: ReminderKind.Payment);
        Assert.Equal([D("2027-01-10"), D("2027-03-10")],
            Schedule.Overdue(payment, D("2027-03-15"), new HashSet<DateOnly> { D("2027-02-10") }));

        var daily = Make("2027-01-01", RepeatUnit.Day);
        Assert.Empty(Schedule.Overdue(daily, D("2027-03-15"), Nothing));

        var weekly = Make("2027-01-04", RepeatUnit.Week);
        Assert.Equal([D("2027-03-08")], Schedule.Overdue(weekly, D("2027-03-10"), Nothing));
    }

    [Fact]
    public void Birthday_entered_with_the_year_of_birth_is_not_overdue()
    {
        var r = Make("1960-05-12", RepeatUnit.Year, kind: ReminderKind.Anniversary);
        r.ActiveFrom = D("2027-01-02");
        Assert.Empty(Schedule.Overdue(r, D("2027-01-02"), Nothing));
        Assert.Equal(D("2027-05-12"), Schedule.Next(r, D("2027-01-02"), Nothing));
        Assert.Equal([D("2027-05-12")], Schedule.Overdue(r, D("2027-05-14"), Nothing));
        Assert.Empty(Schedule.Overdue(r, D("2027-05-20"), Nothing));
    }
}
