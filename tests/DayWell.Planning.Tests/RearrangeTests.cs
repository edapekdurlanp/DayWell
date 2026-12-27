namespace DayWell.Planning.Tests;

/// <summary>Solving conflicts while moving as little as possible.</summary>
public class RearrangeTests
{
    [Fact]
    public void Plan_without_conflicts_does_not_move()
    {
        var s = new Scenario("04 08:00")
            .Event("04 09:00", "04 12:00")
            .Task("Report", 60, dueDay: 8).Block("Report", "06 13:00", "06 14:00");

        var plan = s.Rearrange();

        Assert.Empty(plan.Moves);
        Assert.Equal(["Report 06 13:00-14:00"], s.Blocks(plan));
    }

    [Fact]
    public void Only_the_covered_hour_moves_and_it_stays_on_the_same_day()
    {
        // The day from the mock-up: lesson 9-12, dentist 15-16, and a new meeting at 14.
        var s = new Scenario("03 10:00")
            .Event("04 09:00", "04 12:00").Event("04 15:00", "04 16:00").Event("04 14:00", "04 15:00")
            .Task("Report", 180, dueDay: 6)
            .Block("Report", "04 13:00", "04 15:00").Block("Report", "04 16:00", "04 17:00")
            .Task("Sport", 60, dueDay: 6).Block("Sport", "04 17:00", "04 18:00");

        var plan = s.Rearrange();

        Assert.Equal(["Report 60: 04 14:00 -> 04 18:00"], s.Moves(plan));
        Assert.Equal(
            ["Report 04 13:00-14:00", "Report 04 16:00-17:00", "Sport 04 17:00-18:00", "Report 04 18:00-19:00"],
            s.Blocks(plan));
    }

    [Fact]
    public void Full_day_sends_the_task_to_the_earliest_free_time()
    {
        var s = new Scenario("04 08:00")
            .Event("04 09:00", "04 22:00").Event("05 09:00", "05 15:00")
            .Task("Report", 60, dueDay: 8).Block("Report", "04 13:00", "04 14:00");

        Assert.Equal(["Report 60: 04 13:00 -> 05 15:00"], s.Moves(s.Rearrange()));
    }

    [Fact]
    public void Short_overlap_moves_half_an_hour_so_no_part_gets_too_short()
    {
        var s = new Scenario("04 08:00")
            .Event("04 09:00", "04 12:00").Event("04 14:45", "04 16:00")
            .Task("Report", 120, dueDay: 4).Block("Report", "04 13:00", "04 15:00");

        var plan = s.Rearrange();

        Assert.Equal(["Report 04 13:00-14:30", "Report 04 16:00-16:30"], s.Blocks(plan));
        Assert.Equal(["Report 30: 04 14:30 -> 04 16:00"], s.Moves(plan));
    }

    [Fact]
    public void Pinned_block_stays_and_others_make_room_for_it()
    {
        var s = new Scenario("04 08:00")
            .Event("04 13:00", "04 14:00")
            .Task("Report", 60, dueDay: 4).Block("Report", "04 13:30", "04 14:30", pinned: true)
            .Task("Sport", 60, dueDay: 4).Block("Sport", "04 14:00", "04 15:00");

        var plan = s.Rearrange();

        Assert.Equal(["Report 04 13:30-14:30 pinned", "Sport 04 14:30-15:30"], s.Blocks(plan));
    }

    [Fact]
    public void Started_block_goes_on_until_the_event()
    {
        var s = new Scenario("04 14:10")
            .Event("04 14:30", "04 16:00")
            .Task("Report", 120, dueDay: 4).Block("Report", "04 13:00", "04 15:00");

        // It is 14:10 and the block is under way, so it goes on until the event begins.
        Assert.Equal(["Report 04 13:00-14:30", "Report 04 16:00-16:30"], s.Blocks(s.Rearrange()));
    }

    [Fact]
    public void Block_after_an_earlier_deadline_moves_before_it()
    {
        var s = new Scenario("04 08:00")
            .Task("Report", 60, dueDay: 4).Block("Report", "06 09:00", "06 10:00");

        Assert.Equal(["Report 60: 06 09:00 -> 04 09:00"], s.Moves(s.Rearrange()));
    }

    [Fact]
    public void Block_outside_new_planning_hours_moves_inside()
    {
        var s = new Scenario("04 08:00") { Hours = new(new(9, 0), new(18, 0), null, null, Weekdays.All) }
            .Task("Report", 60, dueDay: 5).Block("Report", "04 20:00", "04 21:00");

        Assert.Equal(["Report 60: 04 20:00 -> 04 09:00"], s.Moves(s.Rearrange()));
    }

    [Fact]
    public void Least_urgent_task_gives_way_and_the_others_stay()
    {
        // Today is full. The new task is due today, so one of the later ones has to leave.
        var s = new Scenario("04 18:00")
            .Task("Soon", 120, dueDay: 5).Block("Soon", "04 18:00", "04 20:00")
            .Task("Whenever", 120, dueDay: 9).Block("Whenever", "04 20:00", "04 22:00")
            .Task("Today", 60, dueDay: 4);

        var plan = s.Rearrange();

        Assert.Equal(
            ["Today 60: none -> 04 20:00", "Whenever 60: 04 20:00 -> 05 09:00"],
            s.Moves(plan));
        Assert.Empty(plan.Unplaced);
    }

    [Fact]
    public void Tasks_that_are_not_in_the_way_stay_even_if_there_is_earlier_free_time()
    {
        var s = new Scenario("04 20:00")
            .Task("Whenever", 180, dueDay: 9).Block("Whenever", "04 20:00", "04 22:00").Block("Whenever", "08 10:00", "08 11:00")
            .Task("Far", 60, dueDay: 20).Block("Far", "15 09:00", "15 10:00")
            .Task("Today", 60, dueDay: 4);

        Assert.Equal(
            ["Today 60: none -> 04 20:00", "Whenever 60: 04 20:00 -> 05 09:00"],
            s.Moves(s.Rearrange()));
    }

    [Fact]
    public void Higher_priority_wins_when_only_one_fits()
    {
        var s = new Scenario("04 21:00")
            .Task("Low", 60, dueDay: 4, Priority.Low).Block("Low", "04 21:00", "04 22:00")
            .Task("High", 60, dueDay: 4, Priority.High);

        var plan = s.Rearrange();

        Assert.Equal(["High 60: none -> 04 21:00", "Low 60: 04 21:00 -> none"], s.Moves(plan));
        Assert.Equal(["Low 60"], s.Unplaced(plan));
    }

    [Fact]
    public void Task_that_cannot_fit_anywhere_does_not_disturb_the_others()
    {
        var s = new Scenario("04 20:00")
            .Task("Early", 60, dueDay: 4, Priority.High).Block("Early", "04 21:00", "04 22:00")
            .Task("Huge", 600, dueDay: 4).Block("Huge", "04 20:00", "04 21:00");

        var plan = s.Rearrange();

        Assert.Empty(plan.Moves);
        Assert.Equal(["Huge 540"], s.Unplaced(plan));
    }
}
