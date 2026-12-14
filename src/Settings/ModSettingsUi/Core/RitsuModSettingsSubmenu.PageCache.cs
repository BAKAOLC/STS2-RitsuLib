using System.Text;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Settings
{
    public partial class RitsuModSettingsSubmenu
    {
        private const ulong PageBuildFrameBudgetMsec = 6;
        private const int RetainedPageContentCacheLimit = 2;
        private const ulong RetainedPageContentIdleReleaseMsec = 5_000;

        private static readonly ModSettingsReusableEntryNodePool SharedReusableEntryNodePool = new();

        private readonly Dictionary<string, PageContentCache>
            _pageContentCaches = new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, PageSnapshot> _pageSnapshots = new(StringComparer.OrdinalIgnoreCase);
        private readonly ModSettingsReusableEntryNodePool _reusableEntryNodePool = SharedReusableEntryNodePool;

        private Control? _contentBuildOverlay;
        private MegaRichTextLabel? _contentEmptyStateLabel;

        internal void RegisterSectionAnchor(ModSettingsPage page, ModSettingsSection section, Control control)
        {
            var pageKey = CreatePageCacheKey(page.ModId, page.Id);
            if (!_pageContentCaches.TryGetValue(pageKey, out var cache))
                return;

            cache.SectionAnchors[section.Id] = control;
        }

        internal void RegisterEntryAnchor(ModSettingsPage page, ModSettingsSection section,
            ModSettingsEntryDefinition entry, Control control)
        {
            var pageKey = CreatePageCacheKey(page.ModId, page.Id);
            if (!_pageContentCaches.TryGetValue(pageKey, out var cache))
                return;

            cache.EntryAnchors[CreateEntryCacheKey(page.ModId, page.Id, section.Id, entry.Id)] = control;
        }

        private void RefreshPageSnapshots()
        {
            var pages = ModSettingsRegistry.GetPages();
            var next = pages.ToDictionary(page => CreatePageCacheKey(page.ModId, page.Id),
                page => new PageSnapshot(page, page.Id, page.ModId, page.ParentPageId,
                    CreatePageStructureSignature(page)),
                StringComparer.OrdinalIgnoreCase);

            var structureChanged = _pageSnapshots.Count != next.Count;
            foreach (var pair in _pageSnapshots)
            {
                if (next.TryGetValue(pair.Key, out var nextSnapshot) &&
                    ReferenceEquals(nextSnapshot.Page, pair.Value.Page) &&
                    nextSnapshot == pair.Value)
                    continue;

                structureChanged = true;
                if (_pageContentCaches.TryGetValue(pair.Key, out var staleCache))
                    ReleasePageContentCache(pair.Key, staleCache);
            }

            if (structureChanged)
            {
                _sidebarStructureDirty = true;
                _contentStructureDirty = true;
            }

            _pageSnapshots.Clear();
            foreach (var pair in next)
                _pageSnapshots[pair.Key] = pair.Value;
        }

        private void EnsureSelectedPageContentStructure()
        {
            EnsurePageContentCacheStructure();

            if (ResolveSelectedPage() is { } pageToRender)
                EnsurePageContentCache(pageToRender);
        }

        private void EnsurePageContentCacheStructure()
        {
            if (!_contentStructureDirty) return;
            var livePageKeys = new HashSet<string>(
                ModSettingsRegistry.GetPages().Select(page => CreatePageCacheKey(page.ModId, page.Id)),
                StringComparer.OrdinalIgnoreCase);

            foreach (var staleKey in _pageContentCaches.Keys.Where(key => !livePageKeys.Contains(key)).ToArray())
                if (_pageContentCaches.TryGetValue(staleKey, out var staleCache))
                    ReleasePageContentCache(staleKey, staleCache);

            foreach (var cache in _pageContentCaches.Values)
            {
                CancelPageBuild(cache);
                if (IsInstanceValid(cache.Root))
                    cache.Root.Visible = false;
            }

            _globalRefreshRegistrations.Clear();
            HideTransientContentState();
            _contentStructureDirty = false;
        }

        private PageContentCache EnsurePageContentCache(ModSettingsPage pageToRender)
        {
            var pageKey = CreatePageCacheKey(pageToRender.ModId, pageToRender.Id);
            if (_pageContentCaches.TryGetValue(pageKey, out var existingCache))
            {
                if (existingCache.Root.GetParent() != _contentList)
                    _contentList.AddChild(existingCache.Root);
                return existingCache;
            }

            var root = new FastVerticalStack(8)
            {
                Name = $"CachedPage_{SanitizePageNodeName(pageKey)}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };

            var headerHost = new FastVerticalStack(8)
            {
                Name = $"PageHeader_{SanitizePageNodeName(pageKey)}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };

            var contentHost = ModSettingsUiFactory.CreatePageContentHost(pageToRender);
            _contentList.AddChild(root);
            root.AddChild(headerHost);
            root.AddChild(contentHost);

            var cache = new PageContentCache
            {
                PageId = pageToRender.Id,
                PageKey = pageKey,
                Root = root,
                HeaderHost = headerHost,
                ContentHost = contentHost,
                State = PageBuildState.NotBuilt,
                BuildVersion = 0,
                LastUsedMsec = Time.GetTicksMsec(),
            };
            _pageContentCaches[pageKey] = cache;
            return cache;
        }

        private void SweepPageContentCachePool(string selectedPageKey)
        {
            var now = Time.GetTicksMsec();
            var inactive = _pageContentCaches
                .Where(pair => !string.Equals(pair.Key, selectedPageKey, StringComparison.OrdinalIgnoreCase))
                .OrderBy(pair => pair.Value.LastUsedMsec)
                .ToArray();

            var warmInactiveLimit = Math.Max(0, RetainedPageContentCacheLimit - 1);
            var idleOverflowCount = Math.Max(0, inactive.Length - warmInactiveLimit);
            for (var i = 0; i < inactive.Length; i++)
            {
                var (pageKey, cache) = inactive[i];
                var idleOverflow = i < idleOverflowCount;
                var idleExpired = now >= cache.LastUsedMsec &&
                                  now - cache.LastUsedMsec >= RetainedPageContentIdleReleaseMsec;
                if (!idleOverflow || !idleExpired)
                    continue;

                ReleasePageContentCache(pageKey, cache);
            }
        }

        private void ReleasePageContentCache(string pageKey, PageContentCache cache)
        {
            CancelPageBuild(cache);
            cache.RefreshRegistrations.Clear();
            cache.VisibilityTargets.Clear();
            cache.SectionAnchors.Clear();
            cache.EntryAnchors.Clear();
            if (IsInstanceValid(cache.Root))
            {
                RecycleReusableEntryNodes(cache.Root);
                cache.Root.QueueFree();
            }

            _pageContentCaches.Remove(pageKey);
            _reusableEntryNodePool.Sweep();
        }

        private void ShowTransientContentState(string text)
        {
            if (_contentEmptyStateLabel == null || !IsInstanceValid(_contentEmptyStateLabel))
            {
                _contentEmptyStateLabel = CreateEmptyStateLabel(text);
                _contentList.AddChild(_contentEmptyStateLabel);
            }
            else if (_contentEmptyStateLabel.GetParent() != _contentList)
            {
                _contentList.AddChild(_contentEmptyStateLabel);
            }

            _contentEmptyStateLabel.SetTextAutoSize(text);
            _contentEmptyStateLabel.Visible = true;
            foreach (var cache in _pageContentCaches.Values)
                cache.Root.Visible = false;
        }

        private void HideTransientContentState()
        {
            if (_contentEmptyStateLabel != null && IsInstanceValid(_contentEmptyStateLabel))
                _contentEmptyStateLabel.Visible = false;
        }

        private void CreateContentBuildOverlay(Control parent)
        {
            var overlay = new ContentBuildOverlay
            {
                Name = "RitsuContentBuildOverlay",
                AnchorRight = 1f,
                AnchorBottom = 1f,
                GrowHorizontal = GrowDirection.Both,
                GrowVertical = GrowDirection.Both,
                MouseFilter = MouseFilterEnum.Stop,
                FocusMode = FocusModeEnum.All,
                Visible = false,
            };
            parent.AddChild(overlay);
            _contentBuildOverlay = overlay;
        }

        private void ShowContentBuildOverlay()
        {
            if (_contentBuildOverlay == null || !IsInstanceValid(_contentBuildOverlay))
                return;

            _contentBuildOverlay.Visible = true;
            _contentBuildOverlay.MoveToFront();
            if (_contentBuildOverlay is ContentBuildOverlay buildOverlay)
                buildOverlay.SetActive(true);
            var focusOwner = GetViewport()?.GuiGetFocusOwner();
            if (focusOwner != null && IsInstanceValid(focusOwner) && _contentPanelRoot.IsAncestorOf(focusOwner))
                GrabControlDeferred(ResolveSidebarTargetMatchingContent());
        }

        private void HideContentBuildOverlay()
        {
            if (_contentBuildOverlay == null || !IsInstanceValid(_contentBuildOverlay))
                return;

            _contentBuildOverlay.Visible = false;
            if (_contentBuildOverlay is ContentBuildOverlay buildOverlay)
                buildOverlay.SetActive(false);
        }

        private void RefreshContentBuildOverlayVisibility()
        {
            if (!Visible || !IsInsideTree())
            {
                HideContentBuildOverlay();
                return;
            }

            if (TryGetSelectedPageContentCache(out var cache) && cache.State == PageBuildState.Building)
                ShowContentBuildOverlay();
            else
                HideContentBuildOverlay();
        }

        private bool IsContentBuildOverlayVisible()
        {
            return _contentBuildOverlay != null &&
                   IsInstanceValid(_contentBuildOverlay) &&
                   _contentBuildOverlay.Visible;
        }

        private void StartBuildPage(ModSettingsPage page, PageContentCache cache)
        {
            if (cache.State is PageBuildState.Ready or PageBuildState.Building)
                return;

            CancelPageBuild(cache);
            cache.State = PageBuildState.Building;
            if (IsPageCurrentlySelected(cache))
                ShowContentBuildOverlay();

            var buildVersion = cache.BuildVersion;
            var cts = new CancellationTokenSource();
            cache.BuildCancellation = cts;
            cache.BuildTask = BuildPageAsync(page, cache, buildVersion, cts);
            ObserveBackgroundUiTask(cache.BuildTask, $"build_page:{page.ModId}:{page.Id}");
        }

        private async Task BuildPageAsync(ModSettingsPage page, PageContentCache cache, int buildVersion,
            CancellationTokenSource cts)
        {
            var ct = cts.Token;
            IDisposable? layoutDefer = null;

            try
            {
                await YieldPageBuildAsync(cache, buildVersion, ct);
                cache.RefreshRegistrations.Clear();
                cache.VisibilityTargets.Clear();
                cache.SectionAnchors.Clear();
                cache.EntryAnchors.Clear();

                ClearHostChildren(cache.HeaderHost);
                ClearHostChildren(cache.ContentHost);

                var context = new ModSettingsUiContext(this, cache.PageKey, cache.EnableGate);
                var isChildPage = !string.IsNullOrWhiteSpace(page.ParentPageId);
                Action onBack = isChildPage
                    ? () => NavigateToPage(page.ParentPageId!)
                    : static () => { };

                try
                {
                    var pageHeader =
                        ModSettingsUiFactory.CreateModSettingsPageHeaderBar(context, page, isChildPage, onBack);
                    pageHeader.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    cache.HeaderHost.AddChild(pageHeader);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Settings] Failed to build page header '{page.ModId}:{page.Id}': {ex.Message}");
                    cache.HeaderHost.AddChild(ModSettingsUiFactory.CreateBuildErrorPlaceholder(
                        ModSettingsLocalization.Get("page.failed.title", "Page failed to load"),
                        string.Format(ModSettingsLocalization.Get("page.failed.body", "Failed to build page '{0}'."),
                            page.Id)));
                }

                layoutDefer = FastVerticalStack.DeferLayoutRequests();
                var frameStartedAt = Time.GetTicksMsec();
                foreach (var item in ModSettingsUiFactory.CreatePageBuildItems(context, page,
                             _reusableEntryNodePool))
                {
                    ThrowIfPageBuildCanceled(cache, buildVersion, ct);

                    (item.Parent ?? cache.ContentHost).AddChild(item.Control);
                    item.AfterAdded?.Invoke(item.Control);

                    if (Time.GetTicksMsec() - frameStartedAt < PageBuildFrameBudgetMsec)
                        continue;

                    layoutDefer.Dispose();
                    layoutDefer = null;
                    RefreshPageHostLayout(cache);
                    await YieldPageBuildAsync(cache, buildVersion, ct);
                    layoutDefer = FastVerticalStack.DeferLayoutRequests();
                    frameStartedAt = Time.GetTicksMsec();
                }

                layoutDefer.Dispose();
                layoutDefer = null;
                ThrowIfPageBuildCanceled(cache, buildVersion, ct);

                if (IsPageCurrentlySelected(cache))
                {
                    cache.Root.Visible = true;
                    cache.Root.Modulate = Colors.White;
                }
                else
                {
                    cache.Root.Visible = false;
                }

                RefreshPageHostLayout(cache);
                CompletePageBuild(page, cache);
            }
            catch (OperationCanceledException)
            {
                if (ReferenceEquals(cache.BuildCancellation, cts) && cache.State == PageBuildState.Building)
                    cache.State = PageBuildState.NotBuilt;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                if (!ReferenceEquals(cache.BuildCancellation, cts) || !IsLivePageCache(cache))
                    return;

                cache.State = PageBuildState.Failed;
                RitsuLibFramework.Logger.Warn(
                    $"[Settings] Failed to build page '{page.ModId}:{page.Id}': {ex.Message}");
                ClearHostChildren(cache.ContentHost);
                cache.ContentHost.AddChild(ModSettingsUiFactory.CreateBuildErrorPlaceholder(
                    ModSettingsLocalization.Get("page.failed.title", "Page failed to load"),
                    string.Format(ModSettingsLocalization.Get("page.failed.body", "Failed to build page '{0}'."),
                        page.Id)));
                if (IsPageCurrentlySelected(cache))
                {
                    cache.Root.Visible = true;
                    cache.Root.Modulate = Colors.White;
                    RefreshPageHostLayout(cache);
                    FlushRefreshActionsImmediate();
                    RefreshSelectionState();
                }
                else
                {
                    if (IsInstanceValid(cache.Root))
                        cache.Root.Visible = false;
                    RefreshPageHostLayout(cache);
                }
            }
            finally
            {
                layoutDefer?.Dispose();
                if (ReferenceEquals(cache.BuildCancellation, cts))
                {
                    cache.BuildCancellation = null;
                    cache.BuildTask = null;
                }

                cts.Dispose();
                RefreshContentBuildOverlayVisibility();
            }
        }

        private void ClearHostChildren(Node host)
        {
            foreach (var child in host.GetChildren().ToArray())
            {
                if (child is ModSettingsUiFactory.ReusableSettingLine line)
                {
                    _reusableEntryNodePool.Return(line);
                    continue;
                }

                if (child != null)
                    RecycleReusableEntryNodes(child);
                if (child?.GetParent() == host)
                    host.RemoveChild(child);
                child?.QueueFree();
            }
        }

        private static void CancelPageBuild(PageContentCache cache)
        {
            cache.BuildVersion++;
            cache.BuildCancellation?.Cancel();
            if (cache.State == PageBuildState.Building)
                cache.State = PageBuildState.NotBuilt;
        }

        private async Task YieldPageBuildAsync(PageContentCache cache, int buildVersion, CancellationToken ct)
        {
            ThrowIfPageBuildCanceled(cache, buildVersion, ct);
            await RitsuGodotAwaitSafety.AwaitProcessFrameAsync(GetTree(), this, ct);
            ThrowIfPageBuildCanceled(cache, buildVersion, ct);
        }

        private void ThrowIfPageBuildCanceled(PageContentCache cache, int buildVersion, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (buildVersion != cache.BuildVersion || !IsLivePageCache(cache))
                throw new OperationCanceledException(ct);
        }

        private bool IsLivePageCache(PageContentCache cache)
        {
            return IsInstanceValid(cache.Root) &&
                   _pageContentCaches.TryGetValue(cache.PageKey, out var current) &&
                   ReferenceEquals(current, cache);
        }

        private void CompletePageBuild(ModSettingsPage page, PageContentCache cache)
        {
            if (!IsLivePageCache(cache))
                return;

            cache.State = PageBuildState.Ready;

            if (page.EnabledWhen != null)
            {
                var initiallyEnabled = ModSettingsPredicate.Evaluate(page.EnabledWhen);
                ModSettingsUiFactory.ApplyEnabledRecursive(cache.HeaderHost, cache.EnableGate, initiallyEnabled);
                ModSettingsUiFactory.ApplyEnabledRecursive(cache.ContentHost, cache.EnableGate, initiallyEnabled);
                RegisterRefreshAction(() =>
                {
                    var enabled = ModSettingsPredicate.Evaluate(page.EnabledWhen);
                    ModSettingsUiFactory.ApplyEnabledRecursive(cache.HeaderHost, cache.EnableGate, enabled);
                    ModSettingsUiFactory.ApplyEnabledRecursive(cache.ContentHost, cache.EnableGate, enabled);
                }, ModSettingsUiRefreshSpec.Always, cache.PageKey);
            }

            if (!IsPageCurrentlySelected(cache))
                return;

            FlushRefreshActionsImmediate(emptyDirtyIsFullPass: false);
            RefreshSelectionState();
            RefreshFocusNavigation();
            CallDeferredIfAlive(ScrollToSelectedAnchor);
        }

        private void RecycleReusableEntryNodes(Node root)
        {
            foreach (var child in root.GetChildren().ToArray())
            {
                if (child is ModSettingsUiFactory.ReusableSettingLine line)
                {
                    _reusableEntryNodePool.Return(line);
                    continue;
                }

                if (child != null)
                    RecycleReusableEntryNodes(child);
            }
        }

        private bool TryFindSectionAnchorOnSelectedPage(string sectionId, out Control anchor)
        {
            anchor = null!;
            if (!TryGetSelectedPageContentCache(out var cache))
                return false;

            if (cache.SectionAnchors.TryGetValue(sectionId, out var cached) && IsInstanceValid(cached))
            {
                anchor = cached;
                return true;
            }

            var node = cache.ContentHost.FindChild($"Section_{sectionId}", true, false);
            if (node is not Control control || !IsInstanceValid(control))
                return false;

            cache.SectionAnchors[sectionId] = control;
            anchor = control;
            return true;
        }

        private bool TryFindEntryAnchorOnSelectedPage(string sectionId, string entryId, out Control anchor)
        {
            anchor = null!;
            if (string.IsNullOrWhiteSpace(_selectedModId) || string.IsNullOrWhiteSpace(_selectedPageId))
                return false;
            if (!TryGetSelectedPageContentCache(out var cache))
                return false;

            var key = CreateEntryCacheKey(_selectedModId, _selectedPageId, sectionId, entryId);
            if (!cache.EntryAnchors.TryGetValue(key, out var control) || !IsInstanceValid(control))
                return false;

            anchor = control;
            return true;
        }

        private bool TryGetSelectedPageContentCache(out PageContentCache cache)
        {
            cache = null!;
            var modId = _selectedModId;
            var pageId = _selectedPageId;
            if (string.IsNullOrWhiteSpace(modId) || string.IsNullOrWhiteSpace(pageId))
                return false;

            if (!_pageContentCaches.TryGetValue(CreatePageCacheKey(modId, pageId), out var resolved) ||
                resolved == null)
                return false;

            cache = resolved;
            return true;
        }

        private static bool TryMeasurePageContentHeight(PageContentCache? cache, out float height)
        {
            height = 0f;
            if (cache is not { State: PageBuildState.Ready } || !IsInstanceValid(cache.Root))
                return false;

            height = cache.Root.GetCombinedMinimumSize().Y;
            return true;
        }

        private bool IsPageCurrentlySelected(PageContentCache cache)
        {
            var selectedPageKey = GetSelectedPageKey();
            return !string.IsNullOrWhiteSpace(selectedPageKey) &&
                   string.Equals(cache.PageKey, selectedPageKey, StringComparison.OrdinalIgnoreCase);
        }

        private void ResetUiPresentationCaches()
        {
            _sidebarStructureDirty = true;
            _contentStructureDirty = true;
            _selectionDirty = true;

            foreach (var cache in _pageContentCaches.Values)
            {
                CancelPageBuild(cache);
                if (IsInstanceValid(cache.Root))
                    cache.Root.QueueFree();
            }

            _pageContentCaches.Clear();
            _globalDynamicVisibilityTargets.Clear();
            _globalRefreshRegistrations.Clear();
            HideTransientContentState();
        }

        private static string CreatePageCacheKey(string modId, string pageId)
        {
            return $"{modId}::{pageId}";
        }

        private static string CreateSectionCacheKey(string modId, string pageId, string sectionId)
        {
            return $"{modId}::{pageId}::{sectionId}";
        }

        private static string CreateEntryCacheKey(string modId, string pageId, string sectionId, string entryId)
        {
            return $"{modId}::{pageId}::{sectionId}::{entryId}";
        }

        private static string SanitizePageNodeName(string text)
        {
            return text.Replace(':', '_');
        }

        private static string CreatePageStructureSignature(ModSettingsPage page)
        {
            var builder = new StringBuilder();
            builder.Append(page.Id).Append('|')
                .Append(page.ModId).Append('|')
                .Append(page.ParentPageId ?? string.Empty).Append('|')
                .Append(page.SidebarVisibleOnlyWhenActive ? '1' : '0').Append('|')
                .Append(page.Sections.Count);

            foreach (var section in page.Sections)
            {
                builder.Append("||")
                    .Append(section.Id)
                    .Append('|')
                    .Append(section.IsCollapsible ? '1' : '0')
                    .Append('|')
                    .Append(section.StartCollapsed ? '1' : '0')
                    .Append('|')
                    .Append(section.Entries.Count);

                foreach (var entry in section.Entries)
                    builder.Append("::")
                        .Append(entry.Id)
                        .Append('@')
                        .Append(entry.GetType().FullName);
            }

            return builder.ToString();
        }

        private sealed partial class ContentBuildOverlay : Control
        {
            private const float FullCircleRadians = 6.2831855f;
            private const float SpinRadiansPerSecond = 4.8f;
            private float _spin;

            public ContentBuildOverlay()
            {
                SetProcess(false);
            }

            public void SetActive(bool active)
            {
                SetProcess(active);
                if (active)
                    QueueRedraw();
            }

            public override void _Process(double delta)
            {
                _spin = Mathf.PosMod(_spin + (float)delta * SpinRadiansPerSecond, FullCircleRadians);
                QueueRedraw();
            }

            public override void _Draw()
            {
                var theme = RitsuShellTheme.Current;
                var backdrop = theme.Color.ModalBackdrop;
                DrawRect(new(Vector2.Zero, Size),
                    new(backdrop.R, backdrop.G, backdrop.B, Math.Clamp(backdrop.A * 0.65f, 0.22f, 0.52f)));

                var minSide = Math.Min(Size.X, Size.Y);
                if (minSide < 24f)
                    return;

                var center = Size * 0.5f;
                var radius = Mathf.Clamp(minSide * 0.045f, 18f, 38f);
                var width = Mathf.Clamp(radius * 0.16f, 3.5f, 6f);
                var ink = theme.Text.LabelPrimary;
                var trackColor = new Color(ink.R, ink.G, ink.B, theme.State.IsLightTheme ? 0.24f : 0.18f);
                var accent = theme.State.IsLightTheme ? theme.State.Accent : theme.Text.HoverHighlight;
                var arcColor = new Color(accent.R, accent.G, accent.B, 0.92f);
                var dotColor = new Color(ink.R, ink.G, ink.B, 0.52f);

                DrawArc(center, radius, 0f, FullCircleRadians, 72, trackColor, width, true);
                DrawArc(center, radius, _spin, _spin + FullCircleRadians * 0.72f, 48, arcColor, width, true);
                DrawCircle(center, Math.Max(2.5f, width * 0.55f), dotColor);
            }
        }

        private sealed class PageContentCache
        {
            public required int BuildVersion { get; set; }
            public CancellationTokenSource? BuildCancellation { get; set; }
            public Task? BuildTask { get; set; }
            public required Control HeaderHost { get; init; }
            public required Control ContentHost { get; init; }
            public required string PageId { get; init; }
            public required string PageKey { get; init; }
            public required Control Root { get; init; }
            public required PageBuildState State { get; set; }
            public object EnableGate { get; } = new();
            public ulong LastUsedMsec { get; set; }
            public List<ModSettingsRefreshRegistration> RefreshRegistrations { get; } = [];
            public List<(Control Control, Func<bool> Predicate)> VisibilityTargets { get; } = [];
            public Dictionary<string, Control> SectionAnchors { get; } = new(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Control> EntryAnchors { get; } = new(StringComparer.OrdinalIgnoreCase);
        }

        private enum PageBuildState
        {
            NotBuilt,
            Building,
            Ready,
            Failed,
        }

        private sealed record PageSnapshot(
            ModSettingsPage Page,
            string Id,
            string ModId,
            string? ParentPageId,
            string StructureSignature);
    }
}
