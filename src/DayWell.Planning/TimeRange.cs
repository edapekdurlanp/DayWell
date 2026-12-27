namespace DayWell.Planning;

/// <summary>A stretch of wall-clock time. The end is not part of it.</summary>
public readonly record struct TimeRange(DateTime Start, DateTime End)
{
    public int Minutes => (int)(End - Start).TotalMinutes;

    public bool Overlaps(TimeRange other) => Start < other.End && other.Start < End;

    /// <summary>What is left of this range after taking <paramref name="other"/> out: nothing, one piece or two.</summary>
    public IEnumerable<TimeRange> Without(TimeRange other)
    {
        if (!Overlaps(other))
        {
            yield return this;
            yield break;
        }

        if (Start < other.Start)
        {
            yield return this with { End = other.Start };
        }

        if (other.End < End)
        {
            yield return this with { Start = other.End };
        }
    }

    /// <summary>What is left of <paramref name="ranges"/> after taking all of <paramref name="taken"/> out.</summary>
    public static IEnumerable<TimeRange> Subtract(IEnumerable<TimeRange> ranges, IEnumerable<TimeRange> taken) =>
        taken.Aggregate(ranges, (rest, take) => rest.SelectMany(range => range.Without(take)).ToList());
}
