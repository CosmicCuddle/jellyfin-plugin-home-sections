// SPDX-License-Identifier: GPL-3.0-only
namespace Jellyfin.Plugin.HomeScreenSections.Services;

// Bounded, process-local cache of ordered IDs only. No DTOs, paths or playback state.
internal sealed class RecentlyAddedIdCache
{
    internal readonly record struct Key(Guid UserId, Guid FolderId);
    private sealed record Entry(Guid[] Ids, DateTimeOffset ExpiresAt);
    private readonly object gate = new();
    private readonly Dictionary<Key, Entry> entries = new();
    private readonly TimeProvider clock;
    private readonly int capacity;
    private readonly TimeSpan lifetime;
    private long generation;

    internal RecentlyAddedIdCache(TimeProvider? clock = null, int capacity = 128, TimeSpan? lifetime = null)
    {
        this.clock = clock ?? TimeProvider.System;
        this.capacity = Math.Max(1, capacity);
        this.lifetime = lifetime ?? TimeSpan.FromSeconds(60);
    }

    internal long Generation { get { lock (gate) return generation; } }
    internal int Count { get { lock (gate) return entries.Count; } }

    internal bool TryGet(Key key, out Guid[] ids, out long stamp)
    {
        lock (gate)
        {
            stamp = generation;
            if (entries.TryGetValue(key, out var entry) && entry.ExpiresAt > clock.GetUtcNow())
            {
                ids = (Guid[])entry.Ids.Clone();
                return true;
            }
            entries.Remove(key);
            ids = Array.Empty<Guid>();
            return false;
        }
    }

    internal void Store(Key key, long stamp, Guid[] ids)
    {
        // Empty ID filters can mean "all items" in some query implementations.
        if (key.UserId == Guid.Empty || key.FolderId == Guid.Empty || ids.Length == 0
            || ids.Length > 16 || ids.Any(id => id == Guid.Empty) || ids.Distinct().Count() != ids.Length)
            return;
        lock (gate)
        {
            if (stamp != generation) return;
            var now = clock.GetUtcNow();
            foreach (var expired in entries.Where(x => x.Value.ExpiresAt <= now).Select(x => x.Key).ToArray())
                entries.Remove(expired);
            if (!entries.ContainsKey(key) && entries.Count >= capacity)
                entries.Remove(entries.MinBy(x => x.Value.ExpiresAt).Key);
            entries[key] = new Entry((Guid[])ids.Clone(), now + lifetime);
        }
    }

    internal void Remove(Key key) { lock (gate) entries.Remove(key); }

    internal void Invalidate()
    {
        lock (gate)
        {
            generation++;
            entries.Clear();
        }
    }
}
