using Jellyfin.Plugin.HomeScreenSections.Configuration;
using Jellyfin.Plugin.HomeScreenSections.Library;
using Jellyfin.Plugin.HomeScreenSections.Model.Dto;
using Jellyfin.Plugin.HomeScreenSections.Services;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.HomeScreenSections.HomeScreen.Sections
{
    public class ContinueWatchingNextUpSection : IHomeScreenSection
    {
        public string? Section => "ContinueWatchingNextUp";
        public string? DisplayText { get; set; } = "On Deck";
        public int? Limit => 1;
        public string? Route => null;
        public string? AdditionalData { get; set; } = null;
        public object? OriginalPayload => null;

        private ContinueWatchingSection? m_continueWatchingSection;
        private NextUpSection? m_nextUpSection;
        private readonly ILibraryManager m_libraryManager;
        private readonly IUserManager m_userManager;
        private readonly IUserDataManager m_userDataManager;
        
        public ContinueWatchingNextUpSection(
            IHomeScreenManager homeScreenManager,
            ILibraryManager libraryManager,
            IUserManager userManager,
            IUserDataManager userDataManager)
        {
            m_continueWatchingSection = homeScreenManager.GetSection("ContinueWatching") as ContinueWatchingSection;
            m_nextUpSection = homeScreenManager.GetSection("NextUp") as NextUpSection;
            m_libraryManager = libraryManager;
            m_userManager = userManager;
            m_userDataManager = userDataManager;
        }
        
        public QueryResult<BaseItemDto> GetResults(HomeScreenSectionPayload payload, IQueryCollection queryCollection)
        {
            IReadOnlyList<BaseItemDto>? cwResults = m_continueWatchingSection?.GetResults(payload, queryCollection).Items;
            
            // Modern web clients pass the user's actual Next Up preferences.
            // Keep the previous combined-row defaults when they are absent or invalid.
            var rewatch = queryCollection["EnableRewatching"].FirstOrDefault();
            var cutoff = queryCollection["NextUpDateCutoff"].FirstOrDefault();
            var nuQuery = new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
            {
                ["UserId"] = queryCollection["UserId"],
                ["EnableRewatching"] = bool.TryParse(rewatch, out bool enabled) && enabled ? "true" : "false",
                ["NextUpDateCutoff"] = DateTime.TryParse(cutoff, out DateTime parsedCutoff)
                    ? parsedCutoff.ToString("O") : DateTime.UtcNow.AddDays(-365).ToString("O")
            };
            
            IReadOnlyList<BaseItemDto>? nuResults = m_nextUpSection?.GetResults(payload, new QueryCollection(nuQuery)).Items;
            
            // Keep the original watched-item setting, but apply it before selecting representatives.
            var config = HomeScreenSectionsPlugin.Instance?.Configuration;
            var sectionSettings = config?.SectionSettings.FirstOrDefault(x => x.SectionId == Section);
            var resumes = (cwResults ?? Array.Empty<BaseItemDto>()).Where(x =>
                sectionSettings?.HideWatchedItems != true || x.UserData?.Played != true).ToList();
            var next = (nuResults ?? Array.Empty<BaseItemDto>()).Where(x =>
                sectionSettings?.HideWatchedItems != true || x.UserData?.Played != true).ToList();

            // Existing lookup also supplies a verified completion date when a resume
            // and a different Next Up episode compete for the same show.
            var resumedSeries = resumes.Where(x => x.Type == BaseItemKind.Episode && x.SeriesId.HasValue)
                .Select(x => x.SeriesId!.Value).ToHashSet();
            var lookupCandidates = next.Where(x => x.UserData?.LastPlayedDate == null ||
                (x.SeriesId.HasValue && resumedSeries.Contains(x.SeriesId.Value))).ToList();
            Dictionary<Guid, DateTime> seriesLastPlayed = BuildSeriesLastPlayedLookup(lookupCandidates, payload.UserId);
            var returnItems = PlaybackContinuity.Combine(resumes, next, x => x.Id,
                x => x.Type == BaseItemKind.Episode ? x.SeriesId : null,
                x => x.UserData?.LastPlayedDate, seriesLastPlayed);
            List<BaseItemDto> sortedItems = returnItems
                .OrderByDescending(x => GetSortDate(x, seriesLastPlayed))
                .ToList();

            return new QueryResult<BaseItemDto>(sortedItems);
        }

        private Dictionary<Guid, DateTime> BuildSeriesLastPlayedLookup(List<BaseItemDto> items, Guid userId)
        {
            Dictionary<Guid, DateTime> lookup = new Dictionary<Guid, DateTime>();
            User? user = m_userManager.GetUserById(userId);
            if (user == null) return lookup;

            // Collect distinct Next Up series; at most 24 scoped lookups.
            List<Guid> seriesIds = items
                .Where(x => x.Type == BaseItemKind.Episode &&
                           x.SeriesId != null && x.SeriesId != Guid.Empty)
                .Select(x => x.SeriesId!.Value)
                .Distinct()
                .ToList();

            if (seriesIds.Count == 0) return lookup;

            // Query recent played episodes for each series
            // Limit 2: most recent + fallback in case first lacks LastPlayedDate
            foreach (Guid seriesId in seriesIds)
            {
                IReadOnlyList<BaseItem> recentEpisodes = m_libraryManager.GetItemList(new InternalItemsQuery(user)
                {
                    AncestorIds = new[] { seriesId },
                    IncludeItemTypes = new[] { BaseItemKind.Episode },
                    IsPlayed = true,
                    OrderBy = new[] { (ItemSortBy.DatePlayed, SortOrder.Descending) },
                    Limit = 2
                });

                // Find the first episode with a valid LastPlayedDate
                foreach (BaseItem episode in recentEpisodes)
                {
                    DateTime? lastPlayedDate = m_userDataManager.GetUserData(user, episode)?.LastPlayedDate;
                    if (lastPlayedDate != null)
                    {
                        lookup[seriesId] = lastPlayedDate.Value;
                        break;  // Found it, move to next series
                    }
                }
            }
            return lookup;
        }

        // Uses native LastPlayedDate if available,
        // otherwise checks series LastPlayedDate,
        // and otherwise keeps undated items after real playback activity.
        private DateTime GetSortDate(BaseItemDto item, Dictionary<Guid, DateTime> seriesLastPlayed)
        {
            if (item.UserData?.LastPlayedDate != null)
                return item.UserData.LastPlayedDate.Value;

            if (item.SeriesId != null && seriesLastPlayed.TryGetValue(item.SeriesId.Value, out DateTime seriesDate))
                return seriesDate;

            // A library scan or file replacement is not a playback event.
            // Stable native order is retained for items without activity evidence.
            return DateTime.MinValue;
        }

        public IEnumerable<IHomeScreenSection> CreateInstances(Guid? userId, int instanceCount)
        {
            yield return this;
        }

        public HomeScreenSectionInfo GetInfo()
        {
            return new HomeScreenSectionInfo
            {
                Section = Section,
                DisplayText = DisplayText,
                AdditionalData = AdditionalData,
                Route = Route,
                Limit = Limit ?? 1,
                OriginalPayload = OriginalPayload,
                ViewMode = SectionViewMode.Landscape,
                AllowHideWatched = true,
                PluginConfigurationOptions = (this as IHomeScreenSection).GetPluginConfigurationOptions().ToArray()
            };
        }
    }
}