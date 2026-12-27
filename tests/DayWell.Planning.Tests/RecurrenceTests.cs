namespace DayWell.Planning.Tests;

public class RecurrenceTests
{
    private static DateOnly D(string date) => DateOnly.Parse(date);

    private static string[] Dates(Recurrence recurrence, string first, string from, string to) =>
        [.. recurrence.Dates(D(first), D(from), D(to)).Select(d => d.ToString("yyyy-MM-dd"))];

    [Fact]
    public void One_time_event_occurs_only_on_its_own_date()
    {
        Assert.Equal(["2026-12-29"], Dates(Recurrence.Once, "2026-12-29", "2026-12-01", "2026-12-31"));
        Assert.Empty(Dates(Recurrence.Once, "2026-12-29", "2027-01-01", "2027-01-31"));
        Assert.Empty(Dates(Recurrence.Once, "2026-12-29", "2026-12-01", "2026-12-28"));
    }

    [Fact]
    public void Daily_keeps_its_rhythm_when_the_range_starts_in_the_middle()
    {
        var everyThirdDay = new Recurrence(Frequency.Daily, Interval: 3);

        Assert.Equal(["2026-12-07", "2026-12-10"], Dates(everyThirdDay, "2026-12-01", "2026-12-05", "2026-12-12"));
    }

    [Fact]
    public void Weekly_without_days_repeats_on_the_weekday_of_the_first_date()
    {
        Assert.Equal(
            ["2026-12-01", "2026-12-08", "2026-12-15"],
            Dates(new Recurrence(Frequency.Weekly), "2026-12-01", "2026-11-01", "2026-12-20"));
    }

    [Fact]
    public void Weekly_skips_days_before_the_first_date_and_counts_weeks_from_monday()
    {
        var mondayAndWednesday = new Recurrence(Frequency.Weekly, Interval: 2, Weekdays.Monday | Weekdays.Wednesday);

        // The series starts on a Wednesday, so the Monday of that week is not part of it.
        Assert.Equal(
            ["2026-12-30", "2027-01-11", "2027-01-13", "2027-01-25"],
            Dates(mondayAndWednesday, "2026-12-30", "2026-12-28", "2027-01-26"));
    }

    [Fact]
    public void Monthly_skips_months_without_that_day()
    {
        Assert.Equal(
            ["2026-01-31", "2026-03-31", "2026-05-31", "2026-07-31"],
            Dates(new Recurrence(Frequency.Monthly), "2026-01-31", "2026-01-01", "2026-07-31"));
    }

    [Fact]
    public void Yearly_on_a_leap_day_occurs_only_in_leap_years()
    {
        Assert.Equal(
            ["2028-02-29", "2032-02-29"],
            Dates(new Recurrence(Frequency.Yearly), "2024-02-29", "2025-01-01", "2035-12-31"));
    }

    [Fact]
    public void Until_is_the_last_possible_day()
    {
        var untilTuesday = new Recurrence(Frequency.Weekly, Until: D("2026-12-15"));

        Assert.Equal(
            ["2026-12-08", "2026-12-15"],
            Dates(untilTuesday, "2026-12-08", "2026-12-01", "2027-12-31"));
    }

    [Fact]
    public void Looking_far_ahead_gives_the_same_dates_as_walking_there()
    {
        var random = new Random(7);
        var origin = D("2026-01-01");

        for (var i = 0; i < 500; i++)
        {
            var recurrence = new Recurrence(
                (Frequency)random.Next(1, 5),
                random.Next(1, 5),
                (Weekdays)random.Next(0, 128),
                random.Next(4) == 0 ? origin.AddDays(random.Next(900)) : null);
            var first = origin.AddDays(random.Next(400));
            var from = first.AddDays(random.Next(-30, 1500));
            var to = from.AddDays(random.Next(0, 200));

            var walked = recurrence.Dates(first, first, to).Where(d => d >= from);

            Assert.Equal(walked, recurrence.Dates(first, from, to));
        }
    }
}
