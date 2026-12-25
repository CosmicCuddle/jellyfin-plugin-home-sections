using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.HomeScreenSections.Services;

// Singleton, scoped to this Jellyfin process. Conservative global invalidation.
internal sealed class RecentlyAddedCacheService
{
    internal RecentlyAddedIdCache Cache { get; } = new();

    public RecentlyAddedCacheService(ILibraryManager library, IUserManager users)
    {
        library.ItemAdded += (_, _) => Cache.Invalidate();
        library.ItemUpdated += (_, _) => Cache.Invalidate();
        library.ItemRemoved += (_, _) => Cache.Invalidate();
        users.OnUserUpdated += (_, _) => Cache.Invalidate();
    }
}
