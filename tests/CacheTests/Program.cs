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

// Exercise the actual selection helper with synthetic identities.
var a = Guid.NewGuid();
var b = Guid.NewGuid();
var t = DateTime.UtcNow;
var latest = new ResumeCandidate(Guid.NewGuid(), a, t);
var older = new ResumeCandidate(Guid.NewGuid(), a, t.AddDays(-1));
var unrelated = new ResumeCandidate(Guid.NewGuid(), b, t.AddDays(-2));
var movie = new ResumeCandidate(Guid.NewGuid(), null, t);
var unknown1 = new ResumeCandidate(Guid.NewGuid(), Guid.Empty, t);
var unknown2 = new ResumeCandidate(Guid.NewGuid(), Guid.Empty, t);
var nextEpisode = new ResumeCandidate(Guid.NewGuid(), a, null);
List<ResumeCandidate> Unique(IEnumerable<ResumeCandidate> items, int limit = 12) =>
    PlaybackContinuity.Unique(items, x => x.Id, x => x.Series, limit);
List<ResumeCandidate> Combine(IEnumerable<ResumeCandidate> resumes, IEnumerable<ResumeCandidate> next, DateTime? completed = null) =>
    PlaybackContinuity.Combine(resumes, next, x => x.Id, x => x.Series, x => x.Played,
        completed.HasValue ? new Dictionary<Guid, DateTime>{{a,completed.Value}} : new Dictionary<Guid, DateTime>());
Check(Unique(new[]{latest, older, unrelated, movie}).SequenceEqual(new[]{latest,unrelated,movie}), "one newest resume per series, unrelated and movie preserved");
Check(Unique(new[]{latest,older,unrelated}, 2).SequenceEqual(new[]{latest,unrelated}), "deduplicate before limiting");
Check(Unique(new[]{unknown1,unknown2,unknown1}).SequenceEqual(new[]{unknown1,unknown2}), "missing series identity never groups unrelated items");
Check(Unique(Array.Empty<ResumeCandidate>()).Count == 0, "empty inputs");
Check(Combine(new[]{latest,older},new[]{nextEpisode,unrelated}).SequenceEqual(new[]{latest,unrelated}), "resume wins without completion evidence");
Check(Combine(new[]{latest},new[]{nextEpisode},t.AddDays(1)).SequenceEqual(new[]{nextEpisode}), "later completion advances to native Next Up");
Check(Combine(new[]{latest},new[]{nextEpisode},t).SequenceEqual(new[]{latest}), "tie keeps resume");
Check(Combine(new[]{latest},new[]{latest},t.AddDays(1)).SequenceEqual(new[]{latest}), "same episode never loses resume");
Check(Combine(new[]{latest},Array.Empty<ResumeCandidate>(),t.AddDays(1)).SequenceEqual(new[]{latest}), "no next candidate retains progress");
Check(Combine(new[]{movie},new[]{movie,unrelated}).SequenceEqual(new[]{movie,unrelated}), "exact item deduplication preserves movies");
Check(Combine(new[]{latest with { Played = null }},new[]{nextEpisode},t.AddDays(1)).Single().Id == latest.Id, "missing playback timestamp fails safe");

sealed record ResumeCandidate(Guid Id, Guid? Series, DateTime? Played);

sealed class TestClock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UnixEpoch;
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance(TimeSpan span) => now += span;
}
