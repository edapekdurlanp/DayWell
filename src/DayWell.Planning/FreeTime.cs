using System.Collections;

namespace DayWell.Planning;

/// <summary>Free stretches of time, in order and never touching each other.</summary>
internal sealed class FreeTime(IEnumerable<TimeRange> ranges) : IEnumerable<TimeRange>
{
    private readonly List<TimeRange> _ranges = [.. ranges];

    public void Remove(TimeRange taken)
    {
        var first = _ranges.FindIndex(range => range.End > taken.Start);

        while (first >= 0 && first < _ranges.Count && _ranges[first].Start < taken.End)
        {
            var rest = _ranges[first].Without(taken).ToList();
            _ranges.RemoveAt(first);
            _ranges.InsertRange(first, rest);
            first += rest.Count;
        }
    }

    public void Add(TimeRange freed)
    {
        _ranges.Add(freed);
        var merged = Merge(_ranges);
        _ranges.Clear();
        _ranges.AddRange(merged);
    }

    /// <summary>The free pieces inside <paramref name="limits"/>.</summary>
    public IEnumerable<TimeRange> Within(TimeRange limits) =>
        from range in _ranges
        where range.Overlaps(limits)
        select new TimeRange(
            range.Start > limits.Start ? range.Start : limits.Start,
            range.End < limits.End ? range.End : limits.End);

    /// <summary>Puts ranges in order and joins those that touch.</summary>
    public static List<TimeRange> Merge(IEnumerable<TimeRange> ranges)
    {
        var merged = new List<TimeRange>();

        foreach (var range in ranges.OrderBy(range => range.Start))
        {
            if (merged.Count > 0 && merged[^1].End >= range.Start)
            {
                var end = merged[^1].End > range.End ? merged[^1].End : range.End;
                merged[^1] = merged[^1] with { End = end };
            }
            else
            {
                merged.Add(range);
            }
        }

        return merged;
    }

    public IEnumerator<TimeRange> GetEnumerator() => _ranges.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
