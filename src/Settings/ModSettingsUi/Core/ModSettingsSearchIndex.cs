using System.Diagnostics;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib.Search;

namespace STS2RitsuLib.Settings
{
    internal enum ModSettingsSearchResultKind
    {
        Page,
        Section,
        Entry,
    }

    internal sealed record ModSettingsSearchResult(
        string Title,
        string Path,
        string SearchText,
        ModSettingsLocation Location,
        int Order,
        ModSettingsSearchResultKind Kind)
    {
        internal RitsuSearchPreparedText PreparedTitle { get; } = new(Title);
        internal RitsuSearchPreparedText PreparedPath { get; } = new(Path);
        internal RitsuSearchPreparedText PreparedSearchText { get; } = new(SearchText);
    }

    internal sealed record ModSettingsSearchBatch(
        IReadOnlyList<ModSettingsSearchResult> Results,
        int ProcessedCount,
        int TotalCount,
        bool IsComplete,
        bool HasMore);

    internal static class ModSettingsSearchIndex
    {
        private static long _cachedRevision = -1;
        private static string? _cachedLocale;
        private static List<CachedSearchEntry>? _cachedEntries;

        internal static void InvalidateCache()
        {
            _cachedRevision = -1;
            _cachedLocale = null;
            _cachedEntries = null;
        }

        internal static IReadOnlyList<ModSettingsSearchResult> BuildVisible()
        {
            var revision = ModSettingsRegistry.Revision;
            var locale = LocManager.Instance?.Language ?? string.Empty;
            if (_cachedEntries == null || _cachedRevision != revision ||
                !string.Equals(_cachedLocale, locale, StringComparison.OrdinalIgnoreCase))
            {
                var pages = ModSettingsRegistry.GetPages();
                _cachedEntries = BuildCachedEntries(pages);
                _cachedRevision = revision;
                _cachedLocale = locale;
            }

            return _cachedEntries
                .Where(static cached => cached.IsVisible())
                .Select(static cached => cached.Result)
                .ToList()
                .AsReadOnly();
        }

        internal static IReadOnlyList<ModSettingsSearchResult> Search(
            IReadOnlyList<ModSettingsSearchResult> index,
            string query,
            int limit)
        {
            ArgumentNullException.ThrowIfNull(index);
            ArgumentNullException.ThrowIfNull(query);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

            var terms = query.Split((char[]?)null,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (terms.Length == 0)
                return [];

            var top = new List<(ModSettingsSearchResult Result, int Score)>(Math.Min(limit, index.Count));
            foreach (var result in index)
            {
                var score = Score(result, terms);
                if (score >= 0)
                    InsertTopK(top, result, score, limit);
            }

            return [.. top.Select(static match => match.Result)];
        }

        internal static async Task<ModSettingsSearchBatch> SearchAsync(
            IReadOnlyList<ModSettingsSearchResult> index,
            string query,
            int limit,
            CancellationToken cancellationToken = default)
        {
            ModSettingsSearchBatch? completed = null;
            await foreach (var batch in SearchStreamAsync(index, query, limit, cancellationToken)
                               .ConfigureAwait(false))
                completed = batch;
            return completed ?? new([], 0, index.Count, true, false);
        }

        internal static async IAsyncEnumerable<ModSettingsSearchBatch> SearchStreamAsync(
            IReadOnlyList<ModSettingsSearchResult> index,
            string query,
            int limit,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(index);
            ArgumentNullException.ThrowIfNull(query);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

            var terms = query.Split((char[]?)null,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (terms.Length == 0)
            {
                yield return new([], 0, index.Count, true, false);
                yield break;
            }

            const int itemsPerBatch = 24;
            const double frameBudgetMs = 4d;
            var top = new List<(ModSettingsSearchResult Result, int Score)>(Math.Min(limit, index.Count));
            var totalMatches = 0;
            var sliceStart = Stopwatch.GetTimestamp();

            for (var indexPosition = 0; indexPosition < index.Count; indexPosition++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = index[indexPosition];
                var score = await ScoreAsync(result, terms, cancellationToken).ConfigureAwait(false);
                if (score >= 0)
                {
                    totalMatches++;
                    InsertTopK(top, result, score, limit);
                }

                var processedCount = indexPosition + 1;
                if (processedCount < index.Count &&
                    processedCount % itemsPerBatch == 0 &&
                    Stopwatch.GetElapsedTime(sliceStart).TotalMilliseconds >= frameBudgetMs)
                {
                    yield return CreateBatch(top, processedCount, index.Count, false, totalMatches > limit);
                    sliceStart = Stopwatch.GetTimestamp();
                }
            }

            yield return CreateBatch(top, index.Count, index.Count, true, totalMatches > limit);
        }

        private static List<CachedSearchEntry> BuildCachedEntries(IReadOnlyList<ModSettingsPage> pages)
        {
            var entries = new List<CachedSearchEntry>();
            var pageMap = pages.ToDictionary(
                static page => CreatePageKey(page.ModId, page.Id),
                StringComparer.OrdinalIgnoreCase);
            var rootPageCountByMod = pages
                .Where(static page => string.IsNullOrWhiteSpace(page.ParentPageId))
                .GroupBy(static page => page.ModId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(static group => group.Key, static group => group.Count(),
                    StringComparer.OrdinalIgnoreCase);
            var subpageExtraTerms = CollectSubpageTargetExtraTerms(pages, pageMap);
            var order = 0;

            foreach (var page in pages)
            {
                var capturedPage = page;
                var pageKey = CreatePageKey(page.ModId, page.Id);
                var modTitle = ModSettingsLocalization.ResolveModName(page.ModId, page.ModId);
                var modFallbackTitle = ModSettingsLocalization.ResolveModNameFallback(page.ModId, page.ModId);
                var hasSingleRoot = rootPageCountByMod.GetValueOrDefault(page.ModId) == 1;
                var isSoleRootPage = hasSingleRoot && string.IsNullOrWhiteSpace(page.ParentPageId);
                var pageTitles = ResolvePageTitles(page, pageMap, false);
                var pageFallbackTitles = ResolvePageTitles(page, pageMap, true);
                var pageTitle = pageTitles[^1];
                var hostVisibleSections = page.Sections
                    .Where(static section =>
                        ModSettingsHostSurfaceResolver.IsVisibleOnCurrentHost(section.VisibleOnHostSurfaces) &&
                        section.Entries.Count > 0)
                    .ToArray();
                var isSingleSectionPage = hostVisibleSections.Length == 1;
                var singleSectionTitle = isSingleSectionPage && hostVisibleSections[0].Title != null
                    ? ResolveSectionTitle(hostVisibleSections[0])
                    : string.Empty;
                var singleSectionFallback = isSingleSectionPage
                    ? hostVisibleSections[0].Title?.FallbackText ?? string.Empty
                    : string.Empty;
                var singleSectionDescription = isSingleSectionPage
                    ? hostVisibleSections[0].Description?.Resolve() ?? string.Empty
                    : string.Empty;
                var singleSectionFallbackDescription = isSingleSectionPage
                    ? hostVisibleSections[0].Description?.FallbackText ?? string.Empty
                    : string.Empty;
                var isPureSubpageHub = IsPureSubpageHub(page, hostVisibleSections, pageMap);

                var simplifiedPageTitles = hasSingleRoot && pageTitles.Count > 1
                    ? pageTitles.Skip(1).ToArray()
                    : isSoleRootPage
                        ? []
                        : [.. pageTitles];
                var pagePath = JoinPath([modTitle, .. simplifiedPageTitles]);
                var pageParentPath = isSoleRootPage
                    ? string.Empty
                    : JoinPath([modTitle, .. simplifiedPageTitles.Take(Math.Max(0, simplifiedPageTitles.Length - 1))]);
                var pageResultTitle = isSoleRootPage ? modTitle : pageTitle;
                var extraTargetTerms = subpageExtraTerms.GetValueOrDefault(pageKey) ?? [];

                if (!isPureSubpageHub || isSoleRootPage)
                    entries.Add(new(
                        CreateResult(
                            pageResultTitle,
                            pageParentPath,
                            ModSettingsUiContext.ResolvePageDescription(page),
                            new(page.ModId, page.Id),
                            order++,
                            ModSettingsSearchResultKind.Page,
                            [
                                modFallbackTitle,
                                pageTitle,
                                .. pageFallbackTitles,
                                page.Description?.FallbackText ?? string.Empty,
                                singleSectionTitle,
                                singleSectionFallback,
                                singleSectionDescription,
                                singleSectionFallbackDescription,
                                .. extraTargetTerms,
                            ],
                            page.ModId,
                            page.Id),
                        () => ModSettingsVisibility.IsPageVisible(capturedPage)));

                foreach (var section in page.Sections)
                {
                    var capturedSection = section;
                    var sectionTitle = ResolveSectionTitle(section);
                    var omitSectionLayer = isSingleSectionPage ||
                                           section.Title == null ||
                                           string.Equals(sectionTitle, pageResultTitle,
                                               StringComparison.OrdinalIgnoreCase) ||
                                           string.Equals(sectionTitle, pageTitle, StringComparison.OrdinalIgnoreCase);
                    if (!omitSectionLayer)
                        entries.Add(new(
                            CreateResult(
                                sectionTitle,
                                pagePath,
                                section.Description?.Resolve(),
                                new(page.ModId, page.Id, section.Id),
                                order++,
                                ModSettingsSearchResultKind.Section,
                                [
                                    modFallbackTitle,
                                    .. pageFallbackTitles,
                                    section.Title?.FallbackText ?? string.Empty,
                                    section.Description?.FallbackText ?? string.Empty,
                                ],
                                page.ModId,
                                page.Id,
                                section.Id),
                            () => ModSettingsVisibility.IsPageVisible(capturedPage) &&
                                  ModSettingsVisibility.IsSectionVisible(capturedPage, capturedSection)));

                    var sectionPath = omitSectionLayer
                        ? pagePath
                        : JoinPath([modTitle, .. simplifiedPageTitles, sectionTitle]);
                    foreach (var entry in section.Entries)
                    {
                        if (entry is SubpageModSettingsEntryDefinition subpage &&
                            pageMap.ContainsKey(CreatePageKey(page.ModId, subpage.TargetPageId)))
                            continue;

                        var capturedEntry = entry;
                        var entryTitle = ModSettingsUiFactory.ResolveEntryLabelDisplay(entry.Label);
                        entries.Add(new(
                            CreateResult(
                                entryTitle,
                                sectionPath,
                                entry.Description?.Resolve(),
                                new(page.ModId, page.Id, section.Id, entry.Id),
                                order++,
                                ModSettingsSearchResultKind.Entry,
                                [
                                    modFallbackTitle,
                                    .. pageFallbackTitles,
                                    sectionTitle,
                                    section.Title?.FallbackText ?? string.Empty,
                                    entry.Label.FallbackText ?? string.Empty,
                                    entry.Description?.FallbackText ?? string.Empty,
                                ],
                                page.ModId,
                                page.Id,
                                section.Id,
                                entry.Id),
                            () => ModSettingsVisibility.IsPageVisible(capturedPage) &&
                                  ModSettingsVisibility.IsSectionVisible(capturedPage, capturedSection) &&
                                  ModSettingsVisibility.IsEntryVisible(capturedPage, capturedEntry)));
                    }
                }
            }

            return entries;
        }

        private static Dictionary<string, List<string>> CollectSubpageTargetExtraTerms(
            IReadOnlyList<ModSettingsPage> pages,
            IReadOnlyDictionary<string, ModSettingsPage> pageMap)
        {
            var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var page in pages)
            foreach (var section in page.Sections)
            foreach (var entry in section.Entries.OfType<SubpageModSettingsEntryDefinition>())
            {
                var targetKey = CreatePageKey(page.ModId, entry.TargetPageId);
                if (!pageMap.ContainsKey(targetKey))
                    continue;

                if (!map.TryGetValue(targetKey, out var terms))
                {
                    terms = [];
                    map[targetKey] = terms;
                }

                var label = ModSettingsUiFactory.ResolveEntryLabelDisplay(entry.Label);
                if (!string.IsNullOrWhiteSpace(label))
                    terms.Add(label);
                if (!string.IsNullOrWhiteSpace(entry.Label.FallbackText))
                    terms.Add(entry.Label.FallbackText);
                var description = entry.Description?.Resolve();
                if (!string.IsNullOrWhiteSpace(description))
                    terms.Add(description);
                if (!string.IsNullOrWhiteSpace(entry.Description?.FallbackText))
                    terms.Add(entry.Description.FallbackText);
            }

            return map;
        }

        private static bool IsPureSubpageHub(
            ModSettingsPage page,
            ModSettingsSection[] hostVisibleSections,
            IReadOnlyDictionary<string, ModSettingsPage> pageMap)
        {
            return hostVisibleSections.Length > 0 &&
                   hostVisibleSections.All(section => section.Entries.All(entry =>
                       entry is SubpageModSettingsEntryDefinition subpage &&
                       pageMap.ContainsKey(CreatePageKey(page.ModId, subpage.TargetPageId))));
        }

        private static void InsertTopK(
            List<(ModSettingsSearchResult Result, int Score)> top,
            ModSettingsSearchResult candidate,
            int score,
            int limit)
        {
            if (top.Count >= limit && CompareMatches(score, candidate.Order, top[^1].Score, top[^1].Result.Order) >= 0)
                return;

            var insertIndex = top.Count;
            while (insertIndex > 0 &&
                   CompareMatches(score, candidate.Order, top[insertIndex - 1].Score,
                       top[insertIndex - 1].Result.Order) < 0)
                insertIndex--;

            if (top.Count >= limit)
                top.RemoveAt(top.Count - 1);
            top.Insert(insertIndex, (candidate, score));
        }

        private static int CompareMatches(int leftScore, int leftOrder, int rightScore, int rightOrder)
        {
            var scoreCmp = leftScore.CompareTo(rightScore);
            return scoreCmp != 0 ? scoreCmp : leftOrder.CompareTo(rightOrder);
        }

        private static ModSettingsSearchResult CreateResult(
            string title,
            string path,
            string? description,
            ModSettingsLocation location,
            int order,
            ModSettingsSearchResultKind kind,
            IReadOnlyList<string> alternateTexts,
            params string[] ids)
        {
            var displayTitle = string.IsNullOrWhiteSpace(title) ? ids[^1] : title.Trim();
            string[] searchParts =
                [displayTitle, path, description ?? string.Empty, .. alternateTexts, .. ids];
            var searchText = string.Join('\n',
                searchParts.Where(static value => !string.IsNullOrWhiteSpace(value)));
            return new(displayTitle, path, searchText, location, order, kind);
        }

        private static int Score(ModSettingsSearchResult result, IReadOnlyList<string> terms)
        {
            var score = 0;
            foreach (var term in terms)
            {
                var titleIndex = result.Title.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                if (titleIndex >= 0)
                {
                    score += titleIndex == 0 ? 0 : 12 + titleIndex;
                    continue;
                }

                var pathIndex = result.Path.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                if (pathIndex >= 0)
                {
                    score += 40 + pathIndex;
                    continue;
                }

                var searchIndex = result.SearchText.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                if (searchIndex >= 0)
                {
                    score += 80 + searchIndex;
                    continue;
                }

                var expandedTitleScore = result.PreparedTitle.ScoreExpansion(term);
                if (expandedTitleScore >= 0)
                {
                    score += 100 + expandedTitleScore;
                    continue;
                }

                var expandedPathScore = result.PreparedPath.ScoreExpansion(term);
                if (expandedPathScore >= 0)
                {
                    score += 140 + expandedPathScore;
                    continue;
                }

                var expandedSearchScore = result.PreparedSearchText.ScoreExpansion(term);
                if (expandedSearchScore < 0)
                    return -1;
                score += 180 + expandedSearchScore;
            }

            return score;
        }

        private static async ValueTask<int> ScoreAsync(
            ModSettingsSearchResult result,
            IReadOnlyList<string> terms,
            CancellationToken cancellationToken)
        {
            var score = 0;
            foreach (var term in terms)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var titleIndex = result.Title.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                if (titleIndex >= 0)
                {
                    score += titleIndex == 0 ? 0 : 12 + titleIndex;
                    continue;
                }

                var pathIndex = result.Path.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                if (pathIndex >= 0)
                {
                    score += 40 + pathIndex;
                    continue;
                }

                var searchIndex = result.SearchText.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                if (searchIndex >= 0)
                {
                    score += 80 + searchIndex;
                    continue;
                }

                var expandedTitleScore = await result.PreparedTitle.ScoreExpansionAsync(term, cancellationToken)
                    .ConfigureAwait(false);
                if (expandedTitleScore >= 0)
                {
                    score += 100 + expandedTitleScore;
                    continue;
                }

                var expandedPathScore = await result.PreparedPath.ScoreExpansionAsync(term, cancellationToken)
                    .ConfigureAwait(false);
                if (expandedPathScore >= 0)
                {
                    score += 140 + expandedPathScore;
                    continue;
                }

                var expandedSearchScore = await result.PreparedSearchText.ScoreExpansionAsync(term, cancellationToken)
                    .ConfigureAwait(false);
                if (expandedSearchScore < 0)
                    return -1;
                score += 180 + expandedSearchScore;
            }

            return score;
        }

        private static ModSettingsSearchBatch CreateBatch(
            IReadOnlyList<(ModSettingsSearchResult Result, int Score)> sortedTop,
            int processedCount,
            int totalCount,
            bool isComplete,
            bool hasMore)
        {
            IReadOnlyList<ModSettingsSearchResult> results = [.. sortedTop.Select(static match => match.Result)];
            return new(results, processedCount, totalCount, isComplete, hasMore);
        }

        private static IReadOnlyList<string> ResolvePageTitles(
            ModSettingsPage page,
            IReadOnlyDictionary<string, ModSettingsPage> pageMap,
            bool useFallbackText)
        {
            var titles = new List<string>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var current = page;
            while (current != null)
            {
                var key = CreatePageKey(current.ModId, current.Id);
                if (!visited.Add(key))
                    break;
                titles.Add(useFallbackText
                    ? current.Title?.FallbackText ?? current.Id
                    : ModSettingsLocalization.ResolvePageDisplayName(current));
                current = string.IsNullOrWhiteSpace(current.ParentPageId) ||
                          !pageMap.TryGetValue(CreatePageKey(current.ModId, current.ParentPageId), out var parent)
                    ? null
                    : parent;
            }

            titles.Reverse();
            return titles;
        }

        private static string ResolveSectionTitle(ModSettingsSection section)
        {
            var title = section.Title?.Resolve();
            return string.IsNullOrWhiteSpace(title)
                ? ModSettingsLocalization.Get("section.default", "Section")
                : title;
        }

        private static string JoinPath(IEnumerable<string> parts)
        {
            var collapsed = new List<string>();
            foreach (var raw in parts)
            {
                var trimmed = raw?.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                    continue;
                if (collapsed.Count > 0 && string.Equals(collapsed[^1], trimmed, StringComparison.OrdinalIgnoreCase))
                    continue;
                collapsed.Add(trimmed);
            }

            return string.Join("  ›  ", collapsed);
        }

        private static string CreatePageKey(string modId, string pageId)
        {
            return $"{modId}::{pageId}";
        }

        private sealed record CachedSearchEntry(ModSettingsSearchResult Result, Func<bool> IsVisible);
    }
}
