using Jellyfin.Plugin.HomeScreenSections.Services;

static void Check(bool result, string name)
{
    if (!result) throw new Exception("Failed: " + name);
    Console.WriteLine("PASS: " + name);
}

var clock = new TestClock();
var cache = new RecentlyAddedIdCache(clock, 2);
var user = Guid.NewGuid();
var folder = Guid.NewGuid();
var key = new RecentlyAddedIdCache.Key(user, folder);
var otherUser = new RecentlyAddedIdCache.Key(Guid.NewGuid(), folder);
var otherFolder = new RecentlyAddedIdCache.Key(user, Guid.NewGuid());
var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };
var expected = ids.ToArray();
var stamp = cache.Generation;
Check(!cache.TryGet(key, out _, out _), "cold miss");
cache.Store(key, stamp, ids);
ids[0] = Guid.NewGuid();
Check(cache.TryGet(key, out var hit, out _) && hit.SequenceEqual(expected), "ordered IDs and defensive store copy");
hit[0] = Guid.NewGuid();
Check(cache.TryGet(key, out hit, out _) && hit.SequenceEqual(expected), "defensive read copy");
Check(!cache.TryGet(otherUser, out _, out _) && !cache.TryGet(otherFolder, out _, out _), "user and folder isolation");
clock.Advance(TimeSpan.FromSeconds(59));
Check(cache.TryGet(key, out _, out _), "warm hit");
clock.Advance(TimeSpan.FromSeconds(1));
Check(!cache.TryGet(key, out _, out _), "absolute 60-second expiry");
cache.Store(key, cache.Generation, Array.Empty<Guid>());
Check(!cache.TryGet(key, out _, out _), "empty result not cached");
cache.Store(key, cache.Generation, Enumerable.Repeat(Guid.NewGuid(), 2).ToArray());
Check(!cache.TryGet(key, out _, out _), "duplicate ID result not cached");
cache.Store(key, cache.Generation, expected);
cache.Store(otherUser, cache.Generation, expected);
cache.Store(otherFolder, cache.Generation, expected);
Check(cache.Count == 2, "bounded capacity");
var oldGeneration = cache.Generation;
cache.Invalidate();
Check(cache.Count == 0 && cache.Generation != oldGeneration, "invalidation");
cache.Store(key, oldGeneration, expected);
Check(!cache.TryGet(key, out _, out _), "in-flight stale store rejected");
cache.Store(key, cache.Generation, expected);
cache.Remove(key);
Check(!cache.TryGet(key, out _, out _), "explicit removal");
Parallel.For(0, 100, index => {
    var k = new RecentlyAddedIdCache.Key(Guid.NewGuid(), folder);
    cache.Store(k, cache.Generation, expected);
    cache.TryGet(k, out _, out _);
});
Check(cache.Count <= 2, "concurrent bounded writes");

sealed class TestClock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UnixEpoch;
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance(TimeSpan span) => now += span;
}
