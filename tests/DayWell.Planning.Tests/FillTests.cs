namespace DayWell.Planning.Tests;

/// <summary>Placing tasks into free time without touching what is already planned.</summary>
public class FillTests
{
    [Fact]
    public void Nearest_deadline_goes_first_then_priority_then_age()
    {
        var s = new Scenario("04 09:00")
            .Task("Later", 60, dueDay: 8, Priority.High)
            .Task("Old", 60, dueDay: 5)
            .Task("Important", 60, dueDay: 5, Priority.High)
            .Task("New", 60, dueDay: 5);

        Assert.Equal(
            ["Important 04 09:00-10:00", "Old 04 10:00-11:00", "New 04 11:00-12:00", "Later 04 13:00-14:00"],
            s.Blocks(s.Fill()));
    }

    [Fact]
    public void Task_is_split_around_events_and_the_break()
    {
        var s = new Scenario("04 08:00")
            .Event("04 09:00", "04 12:00")
            .Event("04 15:00", "04 16:00")
            .Task("Report", 180, dueDay: 4)
            .Task("Sport", 60, dueDay: 5);

        Assert.Equal(
            ["Report 04 13:00-15:00", "Report 04 16:00-17:00", "Sport 04 17:00-18:00"],
            s.Blocks(s.Fill()));
    }

    [Fact]
    public void Gap_shorter_than_half_an_hour_is_not_used_for_a_part()
    {
        var s = new Scenario("04 09:00")
            .Event("04 09:15", "04 12:00")
            .Task("Report", 60, dueDay: 4);

        Assert.Equal(["Report 04 13:00-14:00"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Split_never_leaves_a_remainder_shorter_than_half_an_hour()
    {
        var s = new Scenario("04 09:00")
            .Event("04 09:45", "04 12:00")
            .Task("Report", 60, dueDay: 4);

        // 45 minutes are free, but taking them all would leave a part of 15.
        Assert.Equal(["Report 04 09:00-09:30", "Report 04 13:00-13:30"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Task_that_cannot_be_split_waits_for_a_big_enough_gap()
    {
        var s = new Scenario("04 09:00")
            .Event("04 09:30", "04 12:00")
            .Task("Reading", 45, dueDay: 4);

        Assert.Equal(["Reading 04 13:00-13:45"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Short_task_fits_into_a_short_gap()
    {
        var s = new Scenario("04 09:00")
            .Event("04 09:15", "04 12:00")
            .Task("Call", 15, dueDay: 4);

        Assert.Equal(["Call 04 09:00-09:15"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Blocks_start_on_the_next_quarter_hour()
    {
        var s = new Scenario("04 09:07")
            .Event("04 10:00", "04 13:20")
            .Task("Report", 75, dueDay: 4);

        Assert.Equal(["Report 04 09:15-10:00", "Report 04 13:30-14:00"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Only_the_chosen_days_and_hours_are_used()
    {
        var s = new Scenario("04 09:00") { Hours = new(new(18, 0), new(0, 0), null, null, Weekdays.Tuesday | Weekdays.Thursday) }
            .Task("Course", 420, dueDay: 10);

        // An end of 00:00 means midnight.
        Assert.Equal(["Course 05 18:00-00:00", "Course 07 18:00-19:00"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Event_across_midnight_blocks_both_days()
    {
        var s = new Scenario("04 20:00") { Hours = new(new(0, 0), new(0, 0), null, null, Weekdays.All) }
            .Event("04 20:00", "05 01:00")
            .Task("Report", 60, dueDay: 5);

        Assert.Equal(["Report 05 01:00-02:00"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Minutes_without_room_before_the_deadline_are_reported()
    {
        var s = new Scenario("04 20:00")
            .Task("Report", 180, dueDay: 4);

        var plan = s.Fill();

        Assert.Equal(["Report 04 20:00-22:00"], s.Blocks(plan));
        Assert.Equal(["Report 60"], s.Unplaced(plan));
    }

    [Theory]
    [InlineData("04 21:50")]
    [InlineData("04 23:59")]
    [InlineData("06 10:00")]
    public void Task_due_on_a_day_that_is_over_is_reported(string now)
    {
        var s = new Scenario(now).Task("Report", 60, dueDay: 4);

        var plan = s.Fill();

        Assert.Empty(plan.Blocks);
        Assert.Equal(["Report 60"], s.Unplaced(plan));
    }

    [Fact]
    public void Existing_blocks_stay_even_when_an_event_covers_them()
    {
        var s = new Scenario("04 08:00")
            .Event("04 09:00", "04 10:00")
            .Task("Report", 60, dueDay: 4).Block("Report", "04 09:00", "04 10:00")
            .Task("Sport", 60, dueDay: 4);

        Assert.Equal(["Report 04 09:00-10:00", "Sport 04 10:00-11:00"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Shorter_task_loses_its_last_minutes()
    {
        var s = new Scenario("04 08:00")
            .Task("Report", 90, dueDay: 5)
            .Block("Report", "04 09:00", "04 10:00")
            .Block("Report", "04 13:00", "04 15:00");

        Assert.Equal(["Report 04 09:00-10:00", "Report 04 13:00-13:30"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Longer_task_grows_where_it_already_is()
    {
        var s = new Scenario("04 08:00")
            .Task("Report", 75, dueDay: 5).Block("Report", "04 14:00", "04 15:00");

        Assert.Equal(["Report 04 14:00-15:15"], s.Blocks(s.Fill()));
    }

    [Fact]
    public void Time_that_has_passed_counts_as_done()
    {
        var s = new Scenario("04 14:10")
            .Task("Report", 180, dueDay: 4)
            .Block("Report", "04 09:00", "04 10:00")
            .Block("Report", "04 13:00", "04 15:00");

        var plan = s.Fill();

        // The first block is over and the second one is under way, so nothing is missing.
        Assert.Equal(["Report 04 09:00-10:00", "Report 04 13:00-15:00"], s.Blocks(plan));
        Assert.Empty(plan.Unplaced);
    }

    [Fact]
    public void Pinned_minutes_belong_to_the_task()
    {
        var s = new Scenario("04 08:00")
            .Task("Report", 120, dueDay: 5).Block("Report", "04 20:00", "04 21:00", pinned: true);

        Assert.Equal(["Report 04 09:00-10:00", "Report 04 20:00-21:00 pinned"], s.Blocks(s.Fill()));
    }
}
