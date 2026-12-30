// SPDX-License-Identifier: GPL-3.0-only
namespace Jellyfin.Plugin.HomeScreenSections.Services;

internal static class PlaybackContinuity
{
    // Keep input order (the server supplies DatePlayed descending for resumes).
    // Unknown series identity falls back to the individual item, never a title.
    internal static List<T> Unique<T>(IEnumerable<T> ordered, Func<T, Guid> itemId,
        Func<T, Guid?> seriesId, int limit = int.MaxValue)
    {
        var seenItems = new HashSet<Guid>();
        var seenSeries = new HashSet<Guid>();
        var result = new List<T>();
        foreach (var item in ordered)
        {
            if (result.Count >= limit) break;
            var id = itemId(item);
            var series = seriesId(item);
            if (id != Guid.Empty && seenItems.Contains(id)) continue;
            if (series.HasValue && series.Value != Guid.Empty && !seenSeries.Add(series.Value)) continue;
            if (id != Guid.Empty) seenItems.Add(id);
            result.Add(item);
        }
        return result;
    }

    // Only supersede an unfinished resume if a different Next Up candidate
    // exists and a strictly later completed playback is known for that series.
    // Ties, missing history and identical episode IDs favour the resume.
    internal static List<T> Combine<T>(IEnumerable<T> resumes, IEnumerable<T> next,
        Func<T, Guid> itemId, Func<T, Guid?> seriesId, Func<T, DateTime?> playedDate,
        IReadOnlyDictionary<Guid, DateTime> completedDates)
    {
        var resumeList = Unique(resumes, itemId, seriesId);
        var nextList = Unique(next, itemId, seriesId);
        var nextBySeries = nextList.Where(x => seriesId(x) is Guid id && id != Guid.Empty)
            .ToDictionary(x => seriesId(x)!.Value);
        var retained = resumeList.Where(x =>
        {
            var series = seriesId(x);
            var date = playedDate(x);
            if (!series.HasValue || series.Value == Guid.Empty || !date.HasValue ||
                !nextBySeries.TryGetValue(series.Value, out var candidate) ||
                itemId(candidate) == itemId(x) ||
                !completedDates.TryGetValue(series.Value, out var completed))
                return true;
            return completed <= date.Value;
        });
        return Unique(retained.Concat(nextList), itemId, seriesId);
    }
}
