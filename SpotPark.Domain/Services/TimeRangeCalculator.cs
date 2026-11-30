namespace SpotPark.Domain.Services;

/// <summary>
/// Pure interval arithmetic used for availability checks.
/// Intervals are half-open: [Start, End). Adjacent intervals (a.End == b.Start) do not overlap.
/// </summary>
public static class TimeRangeCalculator
{
    public static bool Overlaps(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd)
        => aStart < bEnd && bStart < aEnd;

    /// <summary>Sorts intervals and merges overlapping or adjacent ones.</summary>
    public static List<(DateTime Start, DateTime End)> Merge(IEnumerable<(DateTime Start, DateTime End)> ranges)
    {
        var merged = new List<(DateTime Start, DateTime End)>();
        foreach (var range in ranges.Where(r => r.Start < r.End).OrderBy(r => r.Start))
        {
            if (merged.Count > 0 && range.Start <= merged[^1].End)
            {
                var last = merged[^1];
                merged[^1] = (last.Start, range.End > last.End ? range.End : last.End);
            }
            else
            {
                merged.Add(range);
            }
        }
        return merged;
    }

    /// <summary>
    /// True when [start, end) is fully covered by the union of the windows
    /// (back-to-back windows count as one continuous window).
    /// </summary>
    public static bool Covers(IEnumerable<(DateTime Start, DateTime End)> windows, DateTime start, DateTime end)
        => start < end && Merge(windows).Any(w => w.Start <= start && end <= w.End);

    /// <summary>
    /// Free time inside [from, to): union of the windows minus the busy intervals.
    /// </summary>
    public static List<(DateTime Start, DateTime End)> Subtract(
        IEnumerable<(DateTime Start, DateTime End)> windows,
        IEnumerable<(DateTime Start, DateTime End)> busy,
        DateTime from,
        DateTime to)
    {
        var result = new List<(DateTime Start, DateTime End)>();
        var busyMerged = Merge(busy);

        foreach (var window in Merge(windows))
        {
            var cursor = window.Start > from ? window.Start : from;
            var windowEnd = window.End < to ? window.End : to;
            if (cursor >= windowEnd) continue;

            foreach (var b in busyMerged)
            {
                if (b.End <= cursor) continue;
                if (b.Start >= windowEnd) break;
                if (b.Start > cursor) result.Add((cursor, b.Start));
                if (b.End > cursor) cursor = b.End;
                if (cursor >= windowEnd) break;
            }

            if (cursor < windowEnd) result.Add((cursor, windowEnd));
        }

        return result;
    }
}
