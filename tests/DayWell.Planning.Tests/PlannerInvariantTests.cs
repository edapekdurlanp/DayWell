namespace DayWell.Planning.Tests;

/// <summary>Rules that must hold for every plan, checked on a few thousand random calendars.</summary>
public class PlannerInvariantTests
{
    private static readonly DateTime Today = new(2027, 1, 4);

    public static TheoryData<int> Seeds => [.. Enumerable.Range(1, 8)];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Filling_places_minutes_without_touching_existing_blocks(int seed)
    {
        foreach (var input in RandomInputs(seed))
        {
            var plan = Planner.Fill(input);

            Assert.DoesNotContain(plan.Moves, move => move.From is not null);
            CheckNewBlocks(input, plan);
            CheckMinutes(input, plan);

            var again = Planner.Fill(input with { Blocks = After(input, plan) });
            Assert.Empty(again.Moves);
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Rearranging_solves_every_conflict_and_then_has_nothing_more_to_say(int seed)
    {
        foreach (var random in RandomInputs(seed))
        {
            // The application always fills before it rearranges.
            var input = random with { Blocks = After(random, Planner.Fill(random)) };
            var plan = Planner.Rearrange(input);

            // What a running block has already used up is history, only the time ahead has to be free.
            var ahead = plan.Blocks
                .Where(block => !block.IsPinned && block.End > input.Now)
                .Select(block => new TimeRange(block.Start > input.Now ? block.Start : input.Now, block.End));
            Assert.DoesNotContain(ahead, range => input.Busy.Any(busy => busy.Overlaps(range)));
            CheckNewBlocks(input, plan);
            CheckMinutes(input, plan);

            var again = Planner.Rearrange(input with { Blocks = After(input, plan) });
            Assert.Empty(again.Moves);
        }
    }

    /// <summary>Parts that were not there before are free, inside planning hours, before the deadline and long enough.</summary>
    private static void CheckNewBlocks(PlanInput input, Plan plan)
    {
        foreach (var block in plan.Blocks.Where(block => !block.IsPinned && !input.Blocks.Any(old => old.TaskId == block.TaskId && old.Range.Overlaps(block.Range))))
        {
            var task = input.Tasks.Single(task => task.Id == block.TaskId);

            Assert.True(block.Start >= input.Now);
            Assert.True(block.End <= task.Deadline.AddDays(1).ToDateTime(TimeOnly.MinValue));
            Assert.Equal(0, block.Start.Minute % Planner.GridMinutes);
            Assert.DoesNotContain(input.Busy, busy => busy.Overlaps(block.Range));
            Assert.Contains(input.Hours.On(DateOnly.FromDateTime(block.Start)), hours => hours.Start <= block.Start && block.End <= hours.End);
            Assert.DoesNotContain(plan.Blocks, other => other != block && other.Range.Overlaps(block.Range));
            Assert.True(block.Range.Minutes >= Planner.MinPartMinutes || block.Range.Minutes == Need(input, task));
        }
    }

    /// <summary>Every minute is done, planned or reported as unplaced.</summary>
    private static void CheckMinutes(PlanInput input, Plan plan)
    {
        foreach (var task in input.Tasks)
        {
            var past = input.Blocks.Where(block => block.TaskId == task.Id && block.End <= input.Now).Sum(block => block.Range.Minutes);
            var planned = plan.Blocks.Where(block => block.TaskId == task.Id).Sum(block => block.Range.Minutes);

            Assert.Equal(Math.Max(task.Minutes, past + PinnedMinutes(input, task)), past + planned + plan.Unplaced.GetValueOrDefault(task.Id));
        }
    }

    private static int PinnedMinutes(PlanInput input, PlanTask task) =>
        input.Blocks.Where(block => block.TaskId == task.Id && block.IsPinned && block.End > input.Now).Sum(block => block.Range.Minutes);

    private static int Need(PlanInput input, PlanTask task) =>
        task.Minutes - input.Blocks
            .Where(block => block.TaskId == task.Id)
            .Sum(block => Math.Max(0, new TimeRange(block.Start, block.End < input.Now || block.IsPinned ? block.End : input.Now).Minutes));

    private static List<Block> After(PlanInput input, Plan plan) =>
        [.. input.Blocks.Where(block => block.End <= input.Now), .. plan.Blocks];

    /// <summary>A week or so with events, tasks and blocks at random places. "Now" is on a quarter hour to keep the checks simple.</summary>
    private static IEnumerable<PlanInput> RandomInputs(int seed)
    {
        var random = new Random(seed);

        DateTime Quarter(int days) => Today.AddMinutes(random.Next(days * 96) * 15);

        for (var i = 0; i < 250; i++)
        {
            var hours = new PlanningHours(
                new TimeOnly(random.Next(6, 12), 0),
                new TimeOnly(random.Next(16, 24) % 24, 0),
                random.Next(2) == 0 ? new TimeOnly(12, 0) : null,
                new TimeOnly(13, 0),
                (Weekdays)random.Next(1, 128));

            var busy = Enumerable.Range(0, random.Next(12))
                .Select(_ => Quarter(8).AddMinutes(random.Next(4) == 0 ? random.Next(15) : 0))
                .Select(start => new TimeRange(start, start.AddMinutes(random.Next(1, 20) * 15)))
                .ToList();

            var tasks = Enumerable.Range(0, random.Next(1, 9))
                .Select(order => new PlanTask(
                    Guid.NewGuid(),
                    random.Next(1, 24) * 15,
                    DateOnly.FromDateTime(Today).AddDays(random.Next(9)),
                    (Priority)random.Next(3),
                    order))
                .ToList();

            var blocks = new List<Block>();

            foreach (var task in tasks)
            {
                // Existing blocks never add up to more than the task and never overlap each other.
                for (var left = task.Minutes; left >= 30 && random.Next(3) > 0;)
                {
                    var minutes = random.Next(2, left / 15 + 1) * 15;
                    var start = Quarter(8);
                    var block = new Block(task.Id, start, start.AddMinutes(minutes), random.Next(6) == 0);

                    if (!blocks.Any(other => other.Range.Overlaps(block.Range)))
                    {
                        blocks.Add(block);
                        left -= minutes;
                    }
                }
            }

            yield return new PlanInput(Quarter(4), hours, busy, tasks, blocks);
        }
    }
}
