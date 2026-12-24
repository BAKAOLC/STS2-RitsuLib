using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Utils;
using Timer = Godot.Timer;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Displays the full-screen mod settings browser, including its mod, page, and section sidebar and its
    ///         scrollable settings content pane.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         显示全屏模组设置浏览器，包含模组、页面与设置节导航侧边栏以及可滚动的设置内容窗格。
    ///     </para>
    /// </summary>
    public partial class RitsuModSettingsSubmenu : NSubmenu
    {
        private const string ScrollbarContentRightGutterTokenPath = "components.scrollbar.layout.contentRightGutter";
        private const float ScrollSpyTopThreshold = 36f;

        private static readonly AttachedState<Control, PulseHighlightState> PulseHighlightStates = new();

        private readonly Action<IModSettingsBinding> _bindingWriteListener;
        private bool _bindingWriteSubscribed;
        private readonly HashSet<string> _expandedModIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<(Control Control, Func<bool> Predicate)> _globalDynamicVisibilityTargets = [];
        private readonly List<ModSettingsRefreshRegistration> _globalRefreshRegistrations = [];
        private readonly HashSet<IModSettingsBinding> _refreshBindingTriggers = [];

        private Label? _birthdayLabel;
        private bool _contentLayoutRefreshQueued;
        private FastVerticalStack _contentList = null!;
        private Control _contentPanelRoot = null!;
        private FixedWidthScrollContent _contentScrollContent = null!;
        private MarginContainer? _outerFrame;
        private Control? _outerChrome;
        private bool _contentStructureDirty = true;
        private Action? _diskThemesReloadedHandler;
        private string? _lastVisibleContentPageKey;
        private string? _lastVisibleMirrorRefreshPageKey;
        private bool _localeSubscribed;
        private ModSettingsSidebarList _modButtonList = null!;
        private bool _pendingRefreshFlush;
        private Timer? _refreshDebounceTimer;
        private bool _refreshNextFlushAsFullPass;
        private bool _resizeLayoutFinalRefreshQueued;
        private int _resizeLayoutRefreshEpoch;
        private bool _resizeLayoutRefreshQueued;
        private ScrollContainer _scrollContainer = null!;
        private string? _selectedModId;
        private string? _selectedPageId;
        private string? _selectedSectionId;
        private bool _selectionDirty = true;
        private Action? _shellThemeChangedHandler;
        private IDisposable? _shellThemeWatcherLease;
        private PanelContainer? _sidebarHeaderCard;
        private Label? _sidebarHeaderSubtitleLabel;
        private Label? _sidebarHeaderTitleLabel;
        private Control _sidebarPanelRoot = null!;
        private ScrollContainer _sidebarScrollContainer = null!;
        private MarginContainer _sidebarScrollFrame = null!;
        private bool _sidebarStructureDirty = true;
        private bool _suppressScrollSync;
        private IDisposable? _tooltipTimingScope;
        private Callable _viewportSizeChangedCallable;
        private bool _viewportSizeSignalConnected;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Initializes the submenu layout, including the sidebar panel, scrollable content pane, and outer top
        ///         chrome bar, and connects their initial layout bindings.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         初始化子菜单布局（包含侧边栏面板、可滚动内容窗格与顶部外框栏），并建立初始布局关联。
        ///     </para>
        /// </summary>
        public RitsuModSettingsSubmenu()
        {
            _bindingWriteListener = OnBindingValueWrittenForSettingsUi;
            AnchorRight = 1f;
            AnchorBottom = 1f;
            GrowHorizontal = GrowDirection.Both;
            GrowVertical = GrowDirection.Both;
            FocusMode = FocusModeEnum.None;
            SetProcess(false);

            var frame = new MarginContainer
            {
                Name = "Frame",
                AnchorRight = 1f,
                AnchorBottom = 1f,
                GrowHorizontal = GrowDirection.Both,
                GrowVertical = GrowDirection.Both,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _outerFrame = frame;
            frame.AddThemeConstantOverride("margin_left", 144);
            frame.AddThemeConstantOverride("margin_top", 64);
            frame.AddThemeConstantOverride("margin_right", 144);
            frame.AddThemeConstantOverride("margin_bottom", 64);
            AddChild(frame);

            var root = new VBoxContainer
            {
                Name = "Root",
                AnchorRight = 1f,
                AnchorBottom = 1f,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            root.AddThemeConstantOverride("separation", 12);
            frame.AddChild(root);

            var body = new HBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            body.AddThemeConstantOverride("separation", 14);
            root.AddChild(body);

            body.AddChild(CreateSidebarPanel());
            body.AddChild(CreateContentPanel());
            root.AddChild(CreateBirthdayLabel());

            var outerChrome = CreateOuterTopChrome();
            _outerChrome = outerChrome;
            outerChrome.AnchorLeft = 0f;
            outerChrome.AnchorRight = 1f;
            outerChrome.AnchorTop = 0f;
            outerChrome.AnchorBottom = 0f;
            outerChrome.OffsetLeft = 144f;
            outerChrome.OffsetRight = -144f;
            outerChrome.OffsetTop = 18f;
            outerChrome.OffsetBottom = 56f;
            AddChild(outerChrome);
            _sidebarPanelRoot.Resized += UpdateOuterChromeSidebarSpacer;
            UpdateOuterChromeSidebarSpacer();
            ApplyResponsiveOuterMargins();
        }

        internal string? GetSelectedModId() => _selectedModId;

        internal bool IsInitialUiReady { get; private set; }

        internal Task WaitForInitialUiReadyAsync()
        {
            EnsureUiUpToDate(true);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            var backButton = PreloadManager.Cache.GetScene(SceneHelper.GetScenePath("ui/back_button"))
                .Instantiate<Control>();
            backButton.Name = "BackButton";
            AddChild(backButton);

            ConnectSignals();
            _updatePaneHotkeyIconsCallable = Callable.From(UpdatePaneHotkeyHintIcons);
            TryConnectPaneHotkeyStyleSignals();
            _scrollContainer.GetVScrollBar().ValueChanged += OnContentScrollChanged;
            _scrollContainer.GetVScrollBar().VisibilityChanged += OnScrollbarVisibilityChanged;
            _sidebarScrollContainer.GetVScrollBar().VisibilityChanged += OnScrollbarVisibilityChanged;
            SyncScrollbarContentGutters();
            SubscribeLocaleChanges();
            _shellThemeChangedHandler = OnShellThemeChanged;
            RitsuShellThemeRuntime.ThemeChanged += _shellThemeChangedHandler;
            TryStartShellThemeWatcher();
            RitsuShellTooltipTheme.ApplyToTreeRoot(this);
            ProcessMode = ProcessModeEnum.Disabled;
            FocusMode = FocusModeEnum.None;
            UpdateSaveCoordinatorProcessState();
        }

        /// <inheritdoc />
        public override void _Notification(int what)
        {
            base._Notification(what);
            if (what == NotificationResized)
            {
                ApplyResponsiveOuterMargins();
                QueueResizeLayoutRefresh();
            }
        }

        private void ApplyResponsiveOuterMargins()
        {
            if (_outerFrame == null || !IsInstanceValid(_outerFrame) ||
                _outerChrome == null || !IsInstanceValid(_outerChrome))
                return;

            var viewportWidth = GetViewport()?.GetVisibleRect().Size.X ?? Size.X;
            if (viewportWidth <= 1f)
                return;

            var horizontalMargin = Mathf.Clamp((int)MathF.Round(viewportWidth * 0.075f), 32, 144);
            if (_outerFrame.GetThemeConstant("margin_left") != horizontalMargin)
            {
                _outerFrame.AddThemeConstantOverride("margin_left", horizontalMargin);
                _outerFrame.AddThemeConstantOverride("margin_right", horizontalMargin);
            }

            _outerChrome.OffsetLeft = horizontalMargin;
            _outerChrome.OffsetRight = -horizontalMargin;
        }

        /// <inheritdoc />
        protected override void ConnectSignals()
        {
            base.ConnectSignals();
            var vp = GetViewport();
            if (vp == null)
                return;

            _modSettingsGuiFocusCallable = Callable.From<Control>(OnModSettingsGuiFocusChanged);
            vp.Connect(Viewport.SignalName.GuiFocusChanged, _modSettingsGuiFocusCallable);
            _guiFocusSignalConnected = true;

            _viewportSizeChangedCallable = Callable.From(OnViewportSizeChanged);
            vp.Connect(Viewport.SignalName.SizeChanged, _viewportSizeChangedCallable);
            _viewportSizeSignalConnected = true;
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            CancelPendingUiWork();
            CloseQuickSearch(false);

            var vp = GetViewport();
            if (vp != null && _guiFocusSignalConnected &&
                vp.IsConnected(Viewport.SignalName.GuiFocusChanged, _modSettingsGuiFocusCallable))
            {
                vp.Disconnect(Viewport.SignalName.GuiFocusChanged, _modSettingsGuiFocusCallable);
                _guiFocusSignalConnected = false;
            }

            if (vp != null && _viewportSizeSignalConnected &&
                vp.IsConnected(Viewport.SignalName.SizeChanged, _viewportSizeChangedCallable))
            {
                vp.Disconnect(Viewport.SignalName.SizeChanged, _viewportSizeChangedCallable);
                _viewportSizeSignalConnected = false;
            }

            TryDisconnectPaneHotkeyStyleSignals();
            if (IsInstanceValid(_scrollContainer))
            {
                _scrollContainer.GetVScrollBar().ValueChanged -= OnContentScrollChanged;
                _scrollContainer.GetVScrollBar().VisibilityChanged -= OnScrollbarVisibilityChanged;
            }

            if (IsInstanceValid(_sidebarScrollContainer))
                _sidebarScrollContainer.GetVScrollBar().VisibilityChanged -= OnScrollbarVisibilityChanged;
            PopPaneHotkeys();
            if (_shellThemeChangedHandler != null)
                RitsuShellThemeRuntime.ThemeChanged -= _shellThemeChangedHandler;
            DeactivateVisibleSession();
            base._ExitTree();
            UnsubscribeLocaleChanges();
        }

        /// <inheritdoc />
        public override void OnSubmenuOpened()
        {
            base.OnSubmenuOpened();
            FocusMode = FocusModeEnum.None;
            ActivateVisibleSession();
            RitsuShellThemeRuntime.ValidateRuntimeFontsIfNeeded();
            _lastVisibleMirrorRefreshPageKey = null;
            SyncBirthdayLabelVisibility();
            ShowContentBuildOverlay();
            if (!IsInitialUiReady)
            {
                ObserveBackgroundUiTask(EnsureOpenContentReadyAsync(), "open_content_ready");
                return;
            }

            EnsureUiUpToDate(false, true);
            QueueResizeLayoutRefresh();
        }

        /// <inheritdoc />
        public override void OnSubmenuClosed()
        {
            DeactivateVisibleSession();
            _paneSidebarHotkeySequence = 0L;
            _paneContentHotkeySequence = 0L;
            base.OnSubmenuClosed();
        }

        /// <inheritdoc />
        protected override void OnSubmenuShown()
        {
            base.OnSubmenuShown();
            _quickSearchLastShiftTapMsec = 0;
            ActivateVisibleSession();
            PushPaneHotkeys();
            UpdatePaneHotkeyHintIcons();
            SyncBirthdayLabelVisibility();
            RequestMirrorVisibilitySyncRefreshIfNeeded();
            QueueResizeLayoutRefresh();
        }

        /// <inheritdoc />
        protected override void OnSubmenuHidden()
        {
            DeactivateVisibleSession();
            base.OnSubmenuHidden();
        }

        private void ActivateVisibleSession()
        {
            SubscribeBindingWrites();
            ProcessMode = ProcessModeEnum.Inherit;
            SetProcessInput(true);
            UpdateSaveCoordinatorProcessState();
            _tooltipTimingScope ??= RitsuShellTooltipTiming.Acquire(RitsuShellTooltipTiming.StandardDelaySeconds);
            TryStartShellThemeWatcher();
            ApplySettingsFocusBehavior();
        }

        private void DeactivateVisibleSession()
        {
            UnsubscribeBindingWrites();
            ModSettingsModalHost.CloseModalsForHost(this);
            CloseQuickSearch(false);
            PopPaneHotkeys();
            FlushPendingRefreshActionsImmediate();
            HideContentBuildOverlay();
            FlushDirtyBindings();
            ProcessMode = ProcessModeEnum.Disabled;
            _lastVisibleMirrorRefreshPageKey = null;
            StopShellThemeWatcher();
            ReleaseQuickTooltipTiming();
            CallDeferredIfAlive(ApplySettingsFocusBehavior);
        }

        private void SubscribeBindingWrites()
        {
            if (_bindingWriteSubscribed)
                return;

            ModSettingsBindingWriteEvents.ValueWritten += _bindingWriteListener;
            _bindingWriteSubscribed = true;
        }

        private void UnsubscribeBindingWrites()
        {
            if (!_bindingWriteSubscribed)
                return;

            ModSettingsBindingWriteEvents.ValueWritten -= _bindingWriteListener;
            _bindingWriteSubscribed = false;
        }

        /// <inheritdoc />
        public override void _Process(double delta)
        {
            base._Process(delta);
            StepSaveCoordinator(delta);
        }

        private void ReleaseQuickTooltipTiming()
        {
            _tooltipTimingScope?.Dispose();
            _tooltipTimingScope = null;
        }

        private void TryStartShellThemeWatcher()
        {
            if (_shellThemeWatcherLease != null)
                return;

            _shellThemeWatcherLease = RitsuShellThemeFileWatcher.Acquire();
            _diskThemesReloadedHandler ??= OnDiskThemesReloaded;
            RitsuShellThemeFileWatcher.DiskThemesReloaded += _diskThemesReloadedHandler;
        }

        private void StopShellThemeWatcher()
        {
            if (_diskThemesReloadedHandler != null)
                RitsuShellThemeFileWatcher.DiskThemesReloaded -= _diskThemesReloadedHandler;
            _shellThemeWatcherLease?.Dispose();
            _shellThemeWatcherLease = null;
        }

        private void OnDiskThemesReloaded()
        {
            CallDeferredIfAlive(() => RefreshVisibleContent(true));
        }

        private void OnBindingValueWrittenForSettingsUi(IModSettingsBinding binding)
        {
            MarkDirty(binding);
            if (ShouldRunDeterministicMirrorFullRefresh(binding))
                RequestRefreshAfterDataModelBatchChange();
            else
                RequestRefresh();
        }

        private bool ShouldRunDeterministicMirrorFullRefresh(IModSettingsBinding binding)
        {
            if (string.IsNullOrWhiteSpace(_selectedModId) || string.IsNullOrWhiteSpace(_selectedPageId))
                return false;
            if (!string.Equals(binding.ModId, _selectedModId, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!TryGetSelectedMirrorSyncPolicy(out var policy))
                return false;

            return !policy.HasStableExternalSync;
        }

        internal void RequestRefresh()
        {
            _pendingRefreshFlush = true;
            EnsureRefreshDebounceTimer();
            _refreshDebounceTimer!.Stop();
            _refreshDebounceTimer.Start();
        }

        internal void RequestRefreshAfterDataModelBatchChange()
        {
            _refreshNextFlushAsFullPass = true;
            RequestRefresh();
        }

        internal void RegisterRefreshAction(Action action, ModSettingsUiRefreshSpec spec, string? pageScopeId = null)
        {
            ArgumentNullException.ThrowIfNull(action);
            if (spec.IsStaticDisplay)
                return;

            var registration = new ModSettingsRefreshRegistration(action, spec);
            if (!string.IsNullOrWhiteSpace(pageScopeId) &&
                _pageContentCaches.TryGetValue(pageScopeId, out var pageCache))
            {
                pageCache.RefreshRegistrations.Add(registration);
                return;
            }

            _globalRefreshRegistrations.Add(registration);
        }

        internal void RegisterDynamicVisibility(Control control, Func<bool> predicate, string? pageScopeId = null)
        {
            ArgumentNullException.ThrowIfNull(control);
            ArgumentNullException.ThrowIfNull(predicate);
            if (!string.IsNullOrWhiteSpace(pageScopeId) &&
                _pageContentCaches.TryGetValue(pageScopeId, out var pageCache))
            {
                pageCache.VisibilityTargets.Add((control, predicate));
                return;
            }

            _globalDynamicVisibilityTargets.Add((control, predicate));
        }

        private static bool ApplyDynamicVisibilityTargets(IEnumerable<(Control Control, Func<bool> Predicate)> targets)
        {
            var changed = false;
            foreach (var (control, predicate) in targets)
            {
                if (!IsInstanceValid(control))
                    continue;
                var visible = ModSettingsPredicate.Evaluate(predicate);
                if (control.Visible == visible)
                    continue;
                control.Visible = visible;
                FastVerticalStack.RequestAncestorLayouts(control);
                changed = true;
            }

            return changed;
        }

        internal void ShowPasteFailure(ModSettingsPasteFailureReason reason)
        {
            if (reason == ModSettingsPasteFailureReason.None)
                return;

            var key = reason switch
            {
                ModSettingsPasteFailureReason.ClipboardEmpty => "clipboard.pasteFailedEmpty",
                ModSettingsPasteFailureReason.PasteRuleDenied => "clipboard.pasteFailedBlocked",
                _ => "clipboard.pasteFailedIncompatible",
            };

            var fallback = reason switch
            {
                ModSettingsPasteFailureReason.ClipboardEmpty => "Clipboard is empty or unavailable.",
                ModSettingsPasteFailureReason.PasteRuleDenied => "Paste was blocked by a custom rule.",
                _ => "Clipboard contents are not compatible with this setting.",
            };

            ModSettingsUiFactory.ShowStyledNotice(
                this,
                ModSettingsLocalization.Get("clipboard.pasteFailedTitle", "Paste failed"),
                ModSettingsLocalization.Get(key, fallback),
                ModSettingsLocalization.Get("clipboard.pasteErrorOk", "OK"));
        }

        private void EnsureRefreshDebounceTimer()
        {
            if (_refreshDebounceTimer != null)
                return;

            _refreshDebounceTimer = new()
            {
                Name = "ModSettingsRefreshDebounce",
                OneShot = true,
                WaitTime = RefreshDebounceSeconds,
                ProcessCallback = Timer.TimerProcessCallback.Idle,
            };
            AddChild(_refreshDebounceTimer);
            _refreshDebounceTimer.Timeout += OnRefreshDebounceTimeout;
        }

        private void OnRefreshDebounceTimeout()
        {
            if (!_pendingRefreshFlush)
                return;

            _pendingRefreshFlush = false;
            FlushRefreshActionsImmediate();
        }

        private void CancelDeferredRefreshFlush()
        {
            _pendingRefreshFlush = false;
            _refreshDebounceTimer?.Stop();
        }

        private void CancelPendingUiWork()
        {
            CancelDeferredRefreshFlush();
            _focusNavigationRefreshScheduled = false;
            _suppressScrollSync = false;

            foreach (var cache in _pageContentCaches.Values)
                CancelPageBuild(cache);
        }

        private void OnViewportSizeChanged()
        {
            QueueResizeLayoutRefresh();
        }

        private void ObserveBackgroundUiTask(Task task, string operation)
        {
            _ = ObserveBackgroundUiTaskAsync(task, operation);
        }

        private static async Task ObserveBackgroundUiTaskAsync(Task task, string operation)
        {
            try
            {
                await task;
            }
            catch (OperationCanceledException)
            {
                // Normal when the submenu is closed or freed between deferred frame waits.
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[Settings] Background UI task '{operation}' failed: {ex.Message}");
            }
        }

        private void CallDeferredIfAlive(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            var owner = this;
            Callable.From(() =>
            {
                if (!IsInstanceValid(owner))
                    return;

                action();
            }).CallDeferred();
        }

        private static void RefreshPageRegistryForUi()
        {
            Sts2ModManagerCompat.EnsureFrameworkPagesRegistered();
            ModSettingsMirrorRegistrarBootstrap.TryRegisterMirroredPages();
            Sts2ModManagerCompat.RefreshDynamicPages();
        }

        private void FlushPendingRefreshActionsImmediate()
        {
            _refreshDebounceTimer?.Stop();
            if (!_pendingRefreshFlush)
                return;

            _pendingRefreshFlush = false;
            FlushRefreshActionsImmediate();
        }

        private void FlushRefreshActionsImmediate(bool includeAllPages = false, bool emptyDirtyIsFullPass = true)
        {
            var forceFullPass = _refreshNextFlushAsFullPass;
            _refreshNextFlushAsFullPass = false;
            var treatAsFullPass = includeAllPages ||
                                  forceFullPass ||
                                  (emptyDirtyIsFullPass && _refreshBindingTriggers.Count == 0);
            var dirtySnapshot = _refreshBindingTriggers.ToHashSet();
            var selectedLayoutPage = TryGetSelectedPageContentCache(out var selectedBefore) ? selectedBefore : null;
            var hadSelectedHeight = TryMeasurePageContentHeight(selectedLayoutPage, out var selectedHeightBefore);

            RunRegistrations([.. _globalRefreshRegistrations]);

            if (includeAllPages)
                foreach (var pageCache in _pageContentCaches.Values)
                    RunRegistrations([.. pageCache.RefreshRegistrations]);
            else if (!string.IsNullOrWhiteSpace(_selectedPageId) && !string.IsNullOrWhiteSpace(_selectedModId) &&
                     _pageContentCaches.TryGetValue(CreatePageCacheKey(_selectedModId, _selectedPageId),
                         out var selectedPageCache))
                RunRegistrations([.. selectedPageCache.RefreshRegistrations]);

            _refreshBindingTriggers.Clear();

            var selectionChanged = EnsureSelectionIsValid();

            var contentVisibilityChanged = ApplyDynamicVisibilityTargets(_globalDynamicVisibilityTargets);
            if (_modButtonList != null && IsInstanceValid(_modButtonList))
                _modButtonList.RefreshRows();
            if (includeAllPages)
                contentVisibilityChanged = _pageContentCaches.Values.Aggregate(contentVisibilityChanged,
                    (current, pageCache) => current | ApplyDynamicVisibilityTargets(pageCache.VisibilityTargets));
            else if (!string.IsNullOrWhiteSpace(_selectedPageId) && !string.IsNullOrWhiteSpace(_selectedModId) &&
                     _pageContentCaches.TryGetValue(CreatePageCacheKey(_selectedModId, _selectedPageId),
                         out var selectedVisibilityPage))
                contentVisibilityChanged |= ApplyDynamicVisibilityTargets(selectedVisibilityPage.VisibilityTargets);

            if (selectionChanged)
            {
                _sidebarStructureDirty = true;
                RebuildSidebar();
                EnsureSelectedPageContentStructure();
                RefreshSelectionState();
                RefreshVisibleContent(includeAllPages, false);
                RefreshContentBuildOverlayVisibility();
                return;
            }

            if (contentVisibilityChanged &&
                !TryGetSelectedPageContentCache(out selectedLayoutPage))
                selectedLayoutPage = null;

            var heightChanged = selectedLayoutPage != null &&
                                hadSelectedHeight &&
                                TryMeasurePageContentHeight(selectedLayoutPage, out var selectedHeightAfter) &&
                                Math.Abs(selectedHeightAfter - selectedHeightBefore) >= 0.5f;
            if (selectedLayoutPage != null && (contentVisibilityChanged || heightChanged))
                RefreshPageHostLayout(selectedLayoutPage);
            return;

            void RunRegistrations(ModSettingsRefreshRegistration[] registrations)
            {
                foreach (var registration in registrations)
                {
                    if (!ModSettingsUiRefreshSpec.ShouldRun(registration.Spec, treatAsFullPass, dirtySnapshot))
                        continue;
                    registration.Action();
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Selects a mod, expands only that mod in the sidebar, optionally selects one of its pages, and refreshes
        ///         the UI.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         选择指定模组并在侧边栏中仅展开该模组，同时可选定其下某个页面并刷新界面。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The ID of the mod to select.</para>
        ///     <para xml:lang="zh-CN">要选择的模组 ID。</para>
        /// </param>
        /// <param name="pageId">
        ///     <para xml:lang="en">
        ///         Optional ID of the page to select; when <see langword="null" /> or not visible, falls back to the mod's
        ///         first visible root page.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要选择的可选页面 ID；为 <see langword="null" /> 或不可见时回退到该模组的第一个可见根页面。
        ///     </para>
        /// </param>
        public void SelectMod(string modId, string? pageId = null)
        {
            _selectedModId = modId;
            _selectedPageId = pageId;
            _selectedSectionId = null;
            ExpandOnlyMod(modId);
            _sidebarStructureDirty = true;
            _selectionDirty = true;
            EnsureUiUpToDate();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Selects a page within the currently selected mod, clears any active section selection, and refreshes
        ///         the UI. Ignored when no mod is selected.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在当前选中的模组内切换到指定页面，清除当前设置节选中状态并刷新界面；未选择模组时忽略该请求。
        ///     </para>
        /// </summary>
        /// <param name="pageId">
        ///     <para xml:lang="en">The ID of the page to select within the current mod.</para>
        ///     <para xml:lang="zh-CN">当前模组内要切换到的页面 ID。</para>
        /// </param>
        public void NavigateToPage(string pageId)
        {
            if (string.IsNullOrWhiteSpace(_selectedModId))
                return;

            _selectedPageId = pageId;
            _selectedSectionId = null;
            _sidebarStructureDirty = true;
            _selectionDirty = true;
            _contentOnlyRebuildNeedsContentFocus = false;
            EnsureUiUpToDate();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Selects a page and section within the currently selected mod, then scrolls the target section into view
        ///         and updates focus navigation. Ignored when no mod is selected.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在当前选中的模组内定位到指定页面与设置节，将目标设置节滚动到可见区域并更新焦点导航；未选择模组时忽略该请求。
        ///     </para>
        /// </summary>
        /// <param name="pageId">
        ///     <para xml:lang="en">The ID of the page that contains the target section.</para>
        ///     <para xml:lang="zh-CN">目标设置节所属页面的 ID。</para>
        /// </param>
        /// <param name="sectionId">
        ///     <para xml:lang="en">The ID of the section to select and scroll into view.</para>
        ///     <para xml:lang="zh-CN">要选中并滚动到可见区域的设置节 ID。</para>
        /// </param>
        public void NavigateToSection(string pageId, string sectionId)
        {
            if (string.IsNullOrWhiteSpace(_selectedModId))
                return;

            if (string.Equals(_selectedPageId, pageId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_selectedSectionId, sectionId, StringComparison.OrdinalIgnoreCase))
            {
                CallDeferredIfAlive(ScrollToSelectedAnchor);
                RefreshFocusNavigation();
                CallDeferredIfAlive(() =>
                {
                    if (IsInstanceValid(_modButtonList) && _modButtonList.IsVisibleInTree())
                        _modButtonList.GrabFocus();
                });
                return;
            }

            var pageChanged = !string.Equals(_selectedPageId, pageId, StringComparison.OrdinalIgnoreCase);
            if (!pageChanged)
            {
                _selectedSectionId = sectionId;
                RefreshSelectionState();
                CallDeferredIfAlive(ScrollToSelectedAnchor);
                RefreshFocusNavigation();
                return;
            }

            _selectedPageId = pageId;
            _selectedSectionId = sectionId;
            _sidebarStructureDirty = true;
            _selectionDirty = true;
            _contentOnlyRebuildNeedsContentFocus = true;
            EnsureUiUpToDate(false, pageChanged);
        }

        internal async Task<ModSettingsOpenResult> OpenToAsync(ModSettingsLocation location,
            ModSettingsOpenOptions options)
        {
            ArgumentNullException.ThrowIfNull(location);
            ArgumentNullException.ThrowIfNull(options);
            if (!IsInstanceValid(this))
                return ModSettingsOpenResult.Error("ui-not-available", "The mod settings UI is not available.",
                    location);

            var resolved = ModSettingsNavigator.ResolveLocation(location);
            if (!resolved.Success)
                return resolved;

            var target = new ModSettingsLocation(resolved.ModId, resolved.PageId, resolved.SectionId,
                resolved.EntryId);
            SelectMod(target.ModId, target.PageId);
            await WaitForInitialUiReadyAsync();
            if (!IsInstanceValid(this))
                return ModSettingsOpenResult.Error("ui-not-available", "The mod settings UI was closed.", target);

            await WaitForSelectedPageContentReadyAsync();
            if (!IsInstanceValid(this))
                return ModSettingsOpenResult.Error("ui-not-available", "The mod settings UI was closed.", target);

            Control? scrollTarget = null;
            if (!string.IsNullOrWhiteSpace(target.SectionId))
            {
                _selectedSectionId = target.SectionId;
                RefreshSelectionState();
                var sectionAnchor = await ResolveSectionAnchorForOpenAsync(target.SectionId);
                if (sectionAnchor == null)
                    return ModSettingsOpenResult.Error("section-not-found",
                        $"Settings section '{target.SectionId}' was not found after the page loaded.", target);

                if (options.ExpandCollapsedSection)
                    ExpandSectionAnchor(sectionAnchor);
                else if (!string.IsNullOrWhiteSpace(target.EntryId))
                    EnsureSectionContentBuilt(sectionAnchor);
                scrollTarget = sectionAnchor;
            }

            if (!string.IsNullOrWhiteSpace(target.EntryId))
            {
                if (string.IsNullOrWhiteSpace(target.SectionId))
                    return ModSettingsOpenResult.Error("section-not-found",
                        "A resolved section id is required before opening an entry.", target);

                var entryAnchor = await ResolveEntryAnchorForOpenAsync(target.SectionId, target.EntryId);
                if (entryAnchor == null)
                    return ModSettingsOpenResult.Error("entry-not-found",
                        $"Settings entry '{target.EntryId}' was not found after the page loaded.", target);
                if (!entryAnchor.IsVisibleInTree())
                    return ModSettingsOpenResult.Error("entry-hidden",
                        $"Settings entry '{target.EntryId}' is currently hidden.", target);
                scrollTarget = entryAnchor;
            }

            if (scrollTarget != null)
            {
                AlignScrollToAnchor(scrollTarget);
                if (options.Focus)
                    FocusTarget(scrollTarget);
                if (options.Highlight)
                    PulseTarget(scrollTarget);
            }
            else
            {
                _scrollContainer.ScrollVertical = 0;
            }

            return ModSettingsOpenResult.Ok("opened",
                $"Opened settings location '{ModSettingsNavigator.FormatLocation(target)}'.",
                target);
        }

        private async Task<Control?> ResolveSectionAnchorForOpenAsync(string sectionId)
        {
            if (TryFindSectionAnchorOnSelectedPage(sectionId, out var anchor))
                return anchor;

            await WaitForSelectedPageContentReadyAsync();
            return TryFindSectionAnchorOnSelectedPage(sectionId, out anchor) ? anchor : null;
        }

        private async Task<Control?> ResolveEntryAnchorForOpenAsync(string sectionId, string entryId)
        {
            if (TryFindEntryAnchorOnSelectedPage(sectionId, entryId, out var anchor))
                return anchor;

            if (TryFindSectionAnchorOnSelectedPage(sectionId, out var sectionAnchor))
                EnsureSectionContentBuilt(sectionAnchor);

            await WaitForSelectedPageContentReadyAsync();
            return TryFindEntryAnchorOnSelectedPage(sectionId, entryId, out anchor) ? anchor : null;
        }

        private Control CreateSidebarPanel()
        {
            var theme = RitsuShellTheme.Current;
            var panel = new Panel
            {
                Name = "RitsuSidebarPanel",
                CustomMinimumSize = new(theme.Metric.Sidebar.Width, 0f),
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _sidebarPanelRoot = panel;
            panel.AddThemeStyleboxOverride("panel", RitsuShellPanelStyles.GetFramedSidebarSurfaceCached(theme));

            var frame = new MarginContainer
            {
                AnchorRight = 1f,
                AnchorBottom = 1f,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            frame.AddThemeConstantOverride("margin_left", 12);
            frame.AddThemeConstantOverride("margin_top", 12);
            frame.AddThemeConstantOverride("margin_right", 12);
            frame.AddThemeConstantOverride("margin_bottom", 12);
            panel.AddChild(frame);

            var root = new VBoxContainer
            {
                AnchorRight = 1f,
                AnchorBottom = 1f,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            root.AddThemeConstantOverride("separation", 10);
            frame.AddChild(root);

            var headerCard = new PanelContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            headerCard.AddThemeStyleboxOverride("panel", RitsuShellChromeStyles.CreateInsetSurfaceStyle());
            _sidebarHeaderCard = headerCard;
            root.AddChild(headerCard);

            var headerBox = new VBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
            };
            headerBox.AddThemeConstantOverride("separation", 6);
            headerCard.AddChild(headerBox);

            var headerTitle = new Label
            {
                Text = ModSettingsLocalization.Get("sidebar.title", "Mods"),
                CustomMinimumSize = new(0f, 26f),
                MouseFilter = MouseFilterEnum.Ignore,
                AutowrapMode = TextServer.AutowrapMode.Off,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                Modulate = theme.Text.SidebarSection,
            };
            headerTitle.AddThemeFontOverride("font", theme.Font.BodyBold);
            headerTitle.AddThemeFontSizeOverride("font_size", 22);
            _sidebarHeaderTitleLabel = headerTitle;

            var headerTitleRow = new HBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Center,
            };
            headerTitleRow.AddThemeConstantOverride("separation", 6);
            headerTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            headerTitleRow.AddChild(headerTitle);

            _quickSearchButton = new(
                string.Empty,
                OpenQuickSearch)
            {
                CustomMinimumSize = new(38f, 32f),
                SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
                IconAlignment = HorizontalAlignment.Center,
                ExpandIcon = false,
            };
            ApplyQuickSearchButtonPresentation();
            headerTitleRow.AddChild(_quickSearchButton);
            headerBox.AddChild(headerTitleRow);

            var subtitleLabel = new Label
            {
                Text = ModSettingsLocalization.Get("sidebar.subtitle", "Browse mods, pages, and sections."),
                MouseFilter = MouseFilterEnum.Ignore,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = theme.Text.RichSecondary,
            };
            subtitleLabel.AddThemeFontOverride("font", theme.Font.Body);
            subtitleLabel.AddThemeFontSizeOverride("font_size", 15);
            _sidebarHeaderSubtitleLabel = subtitleLabel;
            headerBox.AddChild(subtitleLabel);

            var scroll = new ScrollContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                FollowFocus = false,
                FocusMode = FocusModeEnum.None,
            };
            _sidebarScrollContainer = scroll;
            ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(scroll);
            root.AddChild(scroll);

            var sidebarScrollFrame = new MarginContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _sidebarScrollFrame = sidebarScrollFrame;
            sidebarScrollFrame.AddThemeConstantOverride("margin_right", 0);
            scroll.AddChild(sidebarScrollFrame);

            _modButtonList = new(this)
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkBegin,
                MouseFilter = MouseFilterEnum.Stop,
            };
            sidebarScrollFrame.AddChild(_modButtonList);
            return panel;
        }

        private Control CreateContentPanel()
        {
            var theme = RitsuShellTheme.Current;
            var panel = new Panel
            {
                Name = "RitsuContentPanel",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
                ClipContents = true,
            };
            _contentPanelRoot = panel;
            panel.AddThemeStyleboxOverride("panel", RitsuShellPanelStyles.GetFramedContentSurfaceCached(theme));

            var frame = new MarginContainer
            {
                AnchorRight = 1f,
                AnchorBottom = 1f,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            frame.AddThemeConstantOverride("margin_left", 14);
            frame.AddThemeConstantOverride("margin_top", 14);
            frame.AddThemeConstantOverride("margin_right", 14);
            frame.AddThemeConstantOverride("margin_bottom", 14);
            panel.AddChild(frame);

            var root = new VBoxContainer
            {
                AnchorRight = 1f,
                AnchorBottom = 1f,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            root.AddThemeConstantOverride("separation", 8);
            frame.AddChild(root);

            _scrollContainer = new()
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                FollowFocus = true,
                FocusMode = FocusModeEnum.None,
            };
            ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(_scrollContainer);
            root.AddChild(_scrollContainer);

            var scrollContent = new FixedWidthScrollContent
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _contentScrollContent = scrollContent;
            _scrollContainer.AddChild(scrollContent);

            _contentList = new(RitsuShellThemeLayoutResolver.ResolveInt("components.page.layout.sectionSeparation", 8))
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkBegin,
                MouseFilter = MouseFilterEnum.Ignore,
            };

            scrollContent.Configure(_contentList, 0);
            CreateContentBuildOverlay(panel);
            return panel;
        }

        private Label CreateBirthdayLabel()
        {
            var label = new Label
            {
                Name = "RitsuBirthdayLabel",
                HorizontalAlignment = HorizontalAlignment.Center,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkEnd,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            _birthdayLabel = label;
            ApplyBirthdayLabelText();
            ApplyBirthdayLabelTheme();
            SyncBirthdayLabelVisibility();
            return label;
        }

        private void EnsureUiUpToDate(bool forceStructure = false, bool includeAllPagesRefresh = false)
        {
            RefreshPageRegistryForUi();
            ApplyStaticTexts();
            RefreshPageSnapshots();
            EnsureSelectionIsValid();

            if (forceStructure)
            {
                _sidebarStructureDirty = true;
                _contentStructureDirty = true;
            }

            if (_sidebarStructureDirty)
                RebuildSidebar();

            EnsureSelectedPageContentStructure();
            RefreshSelectionState();
            RefreshVisibleContent(includeAllPagesRefresh);
            RefreshContentBuildOverlayVisibility();
            IsInitialUiReady = true;
            QueueDeferredContentLayoutRefresh();
        }

        private async Task EnsureOpenContentReadyAsync()
        {
            await RitsuGodotAwaitSafety.AwaitProcessFrameAsync(GetTree(), this);
            if (!IsInstanceValid(this))
                return;

            EnsureUiUpToDate(true, true);
            QueueResizeLayoutRefresh();
        }

        private async Task WaitForSelectedPageContentReadyAsync()
        {
            EnsureSelectedPageContentStructure();
            RefreshVisibleContent(true);
            if (ResolveSelectedPage() is not { } page)
                return;

            var cache = EnsurePageContentCache(page);
            if (cache.State is not (PageBuildState.Ready or PageBuildState.Failed))
                StartBuildPage(page, cache);

            if (cache.BuildTask != null)
                await cache.BuildTask;
            if (!IsInstanceValid(this) || !IsPageCurrentlySelected(cache))
                return;

            RefreshPageHostLayout(cache);
            await RitsuGodotAwaitSafety.AwaitProcessFrameAsync(GetTree(), this);
            if (IsInstanceValid(this) && IsPageCurrentlySelected(cache))
                RefreshPageHostLayout(cache);
        }

        private bool EnsureSelectionIsValid()
        {
            var previousModId = _selectedModId;
            var previousPageId = _selectedPageId;
            var previousSectionId = _selectedSectionId;
            var rootPages = ModSettingsRegistry.GetPages()
                .Where(page => string.IsNullOrWhiteSpace(page.ParentPageId) &&
                               IsPageVisibleOnCurrentHost(page))
                .GroupBy(page => page.ModId, StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => ModSettingsRegistry.GetModSidebarOrder(group.Key))
                .ThenBy(group => ModSettingsLocalization.ResolveModName(group.Key, group.Key),
                    StringComparer.OrdinalIgnoreCase)
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (rootPages.Length == 0)
            {
                _selectedModId = null;
                _selectedPageId = null;
                _selectedSectionId = null;
                return SelectionChanged();
            }

            if (string.IsNullOrWhiteSpace(_selectedModId) || rootPages.All(group =>
                    !string.Equals(group.Key, _selectedModId, StringComparison.OrdinalIgnoreCase)))
            {
                _selectedModId = rootPages[0].Key;
                _selectionDirty = true;
                ExpandOnlyMod(_selectedModId);
            }

            var modPages = ModSettingsRegistry.GetPages()
                .Where(page => string.Equals(page.ModId, _selectedModId, StringComparison.OrdinalIgnoreCase) &&
                               IsPageVisibleOnCurrentHost(page))
                .OrderBy(ModSettingsRegistry.GetEffectivePageSortOrder)
                .ThenBy(page => page.Id, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var rootModPages = modPages.Where(page => string.IsNullOrWhiteSpace(page.ParentPageId)).ToArray();
            if (rootModPages.Length == 0)
            {
                _selectedPageId = null;
                _selectedSectionId = null;
                return SelectionChanged();
            }

            if (!string.IsNullOrWhiteSpace(_selectedPageId) && modPages.Any(page =>
                    string.Equals(page.Id, _selectedPageId, StringComparison.OrdinalIgnoreCase)))
                return SelectionChanged();
            _selectedPageId = rootModPages[0].Id;
            _selectedSectionId = null;
            _selectionDirty = true;
            return SelectionChanged();

            bool SelectionChanged()
            {
                return !string.Equals(previousModId, _selectedModId, StringComparison.OrdinalIgnoreCase) ||
                       !string.Equals(previousPageId, _selectedPageId, StringComparison.OrdinalIgnoreCase) ||
                       !string.Equals(previousSectionId, _selectedSectionId, StringComparison.OrdinalIgnoreCase);
            }
        }

        private void RebuildSidebar()
        {
            _modButtonList.ClearRows();

            var rootPages = ModSettingsRegistry.GetPages()
                .Where(page => string.IsNullOrWhiteSpace(page.ParentPageId) &&
                               CanPageAppearOnCurrentHost(page))
                .GroupBy(page => page.ModId, StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => ModSettingsRegistry.GetModSidebarOrder(group.Key))
                .ThenBy(group => ModSettingsLocalization.ResolveModName(group.Key, group.Key),
                    StringComparer.OrdinalIgnoreCase)
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            _modButtonList.SetRows(BuildSidebarRows(rootPages));
            _sidebarStructureDirty = false;
            _selectionDirty = true;
        }

        private List<ModSettingsSidebarRow> BuildSidebarRows(
            IReadOnlyList<IGrouping<string, ModSettingsPage>> rootPages)
        {
            var rows = new List<ModSettingsSidebarRow>();
            foreach (var group in rootPages)
            {
                var modId = group.Key;
                var pages = ModSettingsRegistry.GetPages()
                    .Where(page => string.Equals(page.ModId, modId, StringComparison.OrdinalIgnoreCase) &&
                                   CanPageAppearOnCurrentHost(page))
                    .OrderBy(ModSettingsRegistry.GetEffectivePageSortOrder)
                    .ThenBy(page => page.Id, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                var rootModPages = pages.Where(page => string.IsNullOrWhiteSpace(page.ParentPageId)).ToArray();
                var navVisible = ShouldShowExpandedModNav(modId);
                var titleSourcePages = rootModPages.Length > 0 ? rootModPages : pages;
                var title = ResolveSidebarModTitle(titleSourcePages);
                var pageCountText = string.Format(
                    ModSettingsLocalization.Get("sidebar.modMeta", "{0} pages"),
                    pages.Length);

                if (rootModPages.Length == 1)
                {
                    var singleRoot = ResolveSingleChildHubTarget(pages, rootModPages[0]);
                    var childPages = GetOrderedChildPages(pages, singleRoot.Id);
                    var visibleSections = GetVisibleSections(singleRoot);
                    var isExpandable = childPages.Length > 0 || visibleSections.Length > 1;
                    var prefix = !isExpandable ? "▪" : navVisible ? "▼" : "▶";

                    rows.Add(new(
                        ModSettingsSidebarItemKind.ModGroup,
                        modId,
                        null,
                        null,
                        modId,
                        title,
                        prefix,
                        0,
                        pageCountText,
                        () => ActivateSidebarMod(modId),
                        () => pages.Any(IsPageVisibleOnCurrentHost))
                    {
                        CollapseToggle = isExpandable && navVisible ? () => CollapseSidebarMod(modId) : null,
                        TooltipInfo = ResolveSidebarModTooltipInfo(modId, title, titleSourcePages),
                    });

                    if (navVisible && isExpandable)
                        AddSidebarSingleRootModChildren(rows, pages, singleRoot, childPages, visibleSections);
                    continue;
                }

                rows.Add(new(
                    ModSettingsSidebarItemKind.ModGroup,
                    modId,
                    null,
                    null,
                    modId,
                    title,
                    navVisible ? "▼" : "▶",
                    0,
                    pageCountText,
                    () => ActivateSidebarMod(modId),
                    () => pages.Any(IsPageVisibleOnCurrentHost))
                {
                    CollapseToggle = navVisible ? () => CollapseSidebarMod(modId) : null,
                    TooltipInfo = ResolveSidebarModTooltipInfo(modId, title, titleSourcePages),
                });

                if (!navVisible)
                    continue;

                foreach (var page in rootModPages)
                    AddSidebarPageRows(rows, pages, page, 1);
            }

            return rows;
        }

        private static bool CanPageAppearOnCurrentHost(ModSettingsPage page)
        {
            return ModSettingsHostSurfaceResolver.IsVisibleOnCurrentHost(page.VisibleOnHostSurfaces) &&
                   page.Sections.Any(section =>
                       ModSettingsHostSurfaceResolver.IsVisibleOnCurrentHost(section.VisibleOnHostSurfaces) &&
                       section.Entries.Count > 0);
        }

        private static ModSettingsPage[] GetOrderedChildPages(IReadOnlyList<ModSettingsPage> pages, string parentPageId)
        {
            return
            [
                .. pages
                    .Where(candidate =>
                        string.Equals(candidate.ParentPageId, parentPageId, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(ModSettingsRegistry.GetEffectivePageSortOrder)
                    .ThenBy(candidate => candidate.Id, StringComparer.OrdinalIgnoreCase),
            ];
        }

        private static ModSettingsSection[] GetVisibleSections(ModSettingsPage page)
        {
            return
            [
                .. page.Sections
                    .Where(section =>
                        ModSettingsHostSurfaceResolver.IsVisibleOnCurrentHost(section.VisibleOnHostSurfaces) &&
                        section.Entries.Count > 0 &&
                        ModSettingsVisibility.IsSectionVisible(page, section)),
            ];
        }

        private static ModSettingsPage ResolveSingleChildHubTarget(IReadOnlyList<ModSettingsPage> pages,
            ModSettingsPage page)
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { page.Id };
            var current = page;
            while (true)
            {
                var childPages = GetOrderedChildPages(pages, current.Id);
                var visibleSections = GetVisibleSections(current);
                if (childPages.Length != 1 || visibleSections.Length != 1 ||
                    visibleSections[0].Entries is not [SubpageModSettingsEntryDefinition subpage] ||
                    !string.Equals(subpage.TargetPageId, childPages[0].Id, StringComparison.OrdinalIgnoreCase) ||
                    !visited.Add(childPages[0].Id))
                    return current;

                current = childPages[0];
            }
        }

        private void AddSidebarSingleRootModChildren(List<ModSettingsSidebarRow> rows,
            IReadOnlyList<ModSettingsPage> pages, ModSettingsPage rootPage, ModSettingsPage[] childPages,
            ModSettingsSection[] visibleSections)
        {
            var isSelectedRootPage = string.Equals(rootPage.Id, _selectedPageId, StringComparison.OrdinalIgnoreCase);
            if (isSelectedRootPage && visibleSections.Length > 1)
                AddSidebarSectionRows(rows, rootPage, visibleSections, 1);

            if (childPages.Length > 0)
                foreach (var child in childPages)
                    AddSidebarPageRows(rows, pages, child, 1);
            else if (!isSelectedRootPage && visibleSections.Length > 1)
                AddSidebarSectionRows(rows, rootPage, visibleSections, 1);
        }

        private void AddSidebarPageRows(List<ModSettingsSidebarRow> rows, IReadOnlyList<ModSettingsPage> pages,
            ModSettingsPage page, int depth)
        {
            var resolvedPage = ResolveSingleChildHubTarget(pages, page);
            var pageKey = CreatePageCacheKey(resolvedPage.ModId, resolvedPage.Id);
            rows.Add(new(
                ModSettingsSidebarItemKind.Page,
                resolvedPage.ModId,
                resolvedPage.Id,
                null,
                pageKey,
                ResolvePageTabTitle(resolvedPage),
                "◦",
                Math.Max(0, depth - 1),
                null,
                () => ActivateSidebarPage(resolvedPage.ModId, resolvedPage.Id),
                CreateSidebarPageVisibilityPredicate(resolvedPage, pages)));

            if (string.Equals(resolvedPage.Id, _selectedPageId, StringComparison.OrdinalIgnoreCase))
            {
                var visibleSections = GetVisibleSections(resolvedPage);
                if (visibleSections.Length > 1)
                    AddSidebarSectionRows(rows, resolvedPage, visibleSections, depth + 1);
            }

            if (!IsSelectedPageInNavSubtree(_selectedPageId, resolvedPage, pages))
                return;

            foreach (var child in GetOrderedChildPages(pages, resolvedPage.Id))
                AddSidebarPageRows(rows, pages, child, depth + 1);
        }

        private void AddSidebarSectionRows(List<ModSettingsSidebarRow> rows, ModSettingsPage page,
            IReadOnlyList<ModSettingsSection> sections, int depth)
        {
            rows.AddRange(sections.Select(section => new ModSettingsSidebarRow(
                ModSettingsSidebarItemKind.Section,
                page.ModId,
                page.Id,
                section.Id,
                CreateSectionCacheKey(page.ModId, page.Id, section.Id),
                ResolveSectionTitle(section),
                "·",
                depth,
                null,
                () => ActivateSidebarSection(page.ModId, page.Id, section.Id),
                CreateSidebarSectionVisibilityPredicate(page, section))));
        }

        private void CollapseSidebarMod(string modId)
        {
            if (!_expandedModIds.Remove(modId))
                return;
            _sidebarStructureDirty = true;
            _selectionDirty = true;
            EnsureUiUpToDate();
        }

        private void ActivateSidebarMod(string modId)
        {
            if (_expandedModIds.Contains(modId))
            {
                if (TryNavigateBackToFoldedSingleRootPage(modId))
                    return;

                if (_expandedModIds.Remove(modId))
                {
                    _sidebarStructureDirty = true;
                    _selectionDirty = true;
                    EnsureUiUpToDate();
                    return;
                }
            }

            if (!string.Equals(_selectedModId, modId, StringComparison.OrdinalIgnoreCase))
            {
                _selectedModId = modId;
                _selectedPageId = ModSettingsRegistry.GetPages()
                    .Where(page => string.Equals(page.ModId, modId, StringComparison.OrdinalIgnoreCase) &&
                                   string.IsNullOrWhiteSpace(page.ParentPageId) &&
                                   IsPageVisibleOnCurrentHost(page))
                    .OrderBy(ModSettingsRegistry.GetEffectivePageSortOrder)
                    .ThenBy(page => page.Id, StringComparer.OrdinalIgnoreCase)
                    .Select(page => page.Id)
                    .FirstOrDefault();
                _selectedSectionId = null;
            }

            ExpandOnlyMod(modId);
            _sidebarStructureDirty = true;
            _selectionDirty = true;
            EnsureUiUpToDate();
        }

        private bool TryNavigateBackToFoldedSingleRootPage(string modId)
        {
            if (!string.Equals(_selectedModId, modId, StringComparison.OrdinalIgnoreCase))
                return false;

            var rootModPages = ModSettingsRegistry.GetPages()
                .Where(page => string.Equals(page.ModId, modId, StringComparison.OrdinalIgnoreCase) &&
                               string.IsNullOrWhiteSpace(page.ParentPageId) &&
                               CanPageAppearOnCurrentHost(page))
                .OrderBy(ModSettingsRegistry.GetEffectivePageSortOrder)
                .ThenBy(page => page.Id, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (rootModPages.Length != 1 ||
                string.Equals(_selectedPageId, rootModPages[0].Id, StringComparison.OrdinalIgnoreCase))
                return false;

            NavigateToPage(rootModPages[0].Id);
            return true;
        }

        private void ActivateSidebarPage(string modId, string pageId)
        {
            var samePage = string.Equals(_selectedPageId, pageId, StringComparison.OrdinalIgnoreCase);
            _selectedModId = modId;
            _selectedPageId = pageId;
            if (!samePage)
                _selectedSectionId = null;
            ExpandOnlyMod(modId);
            _sidebarStructureDirty = true;
            _selectionDirty = true;
            EnsureUiUpToDate();
        }

        private void ActivateSidebarSection(string modId, string pageId, string sectionId)
        {
            _selectedModId = modId;
            NavigateToSection(pageId, sectionId);
        }

        private void RefreshSelectionState()
        {
            var selectedPageKey = GetSelectedPageKey();
            var selectedSectionKey = GetSelectedSectionKey();

            _modButtonList.SyncSelection(_selectedModId, selectedPageKey, selectedSectionKey);
            _selectionDirty = false;
        }

        private void RefreshVisibleContent(bool includeAllPagesRefresh, bool flushRefreshActions = true)
        {
            foreach (var cache in _pageContentCaches.Values)
                cache.Root.Visible = false;

            HideTransientContentState();

            if (string.IsNullOrWhiteSpace(_selectedModId))
            {
                _lastVisibleContentPageKey = null;
                RefreshOuterBreadcrumbs(null);
                ShowTransientContentState(ModSettingsLocalization.Get("empty.none",
                    "No mod settings pages are currently registered."));
                RefreshFocusNavigation();
                return;
            }

            var rootPages = ModSettingsRegistry.GetPages()
                .Where(page => string.Equals(page.ModId, _selectedModId, StringComparison.OrdinalIgnoreCase) &&
                               string.IsNullOrWhiteSpace(page.ParentPageId) &&
                               IsPageVisibleOnCurrentHost(page))
                .OrderBy(ModSettingsRegistry.GetEffectivePageSortOrder)
                .ThenBy(page => page.Id, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (rootPages.Length == 0)
            {
                _lastVisibleContentPageKey = null;
                RefreshOuterBreadcrumbs(null);
                ShowTransientContentState(ModSettingsLocalization.Get("empty.mod",
                    "This mod does not currently expose a settings page."));
                RefreshFocusNavigation();
                return;
            }

            var pageToRender = ResolveSelectedPage();
            if (pageToRender == null)
            {
                _lastVisibleContentPageKey = null;
                RefreshOuterBreadcrumbs(null);
                ShowTransientContentState(ModSettingsLocalization.Get("empty.page",
                    "The selected settings page could not be found."));
                RefreshFocusNavigation();
                return;
            }

            RefreshOuterBreadcrumbs(pageToRender);
            var pageKey = CreatePageCacheKey(pageToRender.ModId, pageToRender.Id);
            if (!_pageContentCaches.TryGetValue(pageKey, out var selectedCache))
            {
                RefreshFocusNavigation();
                return;
            }

            selectedCache.LastUsedMsec = Time.GetTicksMsec();
            RequestMirrorVisibilitySyncRefreshIfNeeded(pageKey);

            var visiblePageChanged = !string.Equals(_lastVisibleContentPageKey, pageKey,
                StringComparison.OrdinalIgnoreCase);
            _lastVisibleContentPageKey = pageKey;
            if (visiblePageChanged && string.IsNullOrWhiteSpace(_selectedSectionId))
                ResetContentScrollToTopSilently();

            selectedCache.Root.Visible = true;
            switch (selectedCache.State)
            {
                case PageBuildState.NotBuilt or PageBuildState.Failed:
                    StartBuildPage(pageToRender, selectedCache);
                    break;
                case PageBuildState.Building:
                    ShowContentBuildOverlay();
                    RefreshPageHostLayout(selectedCache);
                    break;
                case PageBuildState.Ready:
                    RefreshPageHostLayout(selectedCache);
                    if (flushRefreshActions)
                        FlushRefreshActionsImmediate(includeAllPagesRefresh);
                    break;
            }

            RefreshFocusNavigation();
            if (!string.IsNullOrWhiteSpace(_selectedSectionId))
                CallDeferredIfAlive(ScrollToSelectedAnchor);
            SweepPageContentCachePool(pageKey);
        }

        private void RequestMirrorVisibilitySyncRefreshIfNeeded(string? selectedPageKey = null)
        {
            if (!TryGetSelectedMirrorSyncPolicy(out var policy) || policy.HasStableExternalSync)
                return;

            var pageKey = selectedPageKey;
            if (string.IsNullOrWhiteSpace(pageKey))
            {
                if (string.IsNullOrWhiteSpace(_selectedModId) || string.IsNullOrWhiteSpace(_selectedPageId))
                    return;
                pageKey = CreatePageCacheKey(_selectedModId, _selectedPageId);
            }

            if (string.Equals(_lastVisibleMirrorRefreshPageKey, pageKey, StringComparison.OrdinalIgnoreCase))
                return;

            _lastVisibleMirrorRefreshPageKey = pageKey;
            RequestRefreshAfterDataModelBatchChange();
        }

        private bool TryGetSelectedMirrorSyncPolicy(out ModSettingsMirrorSyncPolicy policy)
        {
            policy = default;
            return !string.IsNullOrWhiteSpace(_selectedModId) &&
                   !string.IsNullOrWhiteSpace(_selectedPageId) &&
                   ModSettingsMirrorSyncPolicyRegistry.TryGetPolicy(_selectedModId, _selectedPageId, out policy);
        }

        private static bool IsSelectedPageInNavSubtree(string? selectedPageId, ModSettingsPage subtreeRoot,
            IReadOnlyList<ModSettingsPage> pages)
        {
            if (string.IsNullOrWhiteSpace(selectedPageId))
                return false;

            var map = new Dictionary<string, ModSettingsPage>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in pages)
                map[p.Id] = p;

            if (!map.TryGetValue(selectedPageId, out _))
                return false;

            if (string.Equals(selectedPageId, subtreeRoot.Id, StringComparison.OrdinalIgnoreCase))
                return true;

            var cur = map[selectedPageId];
            while (!string.IsNullOrWhiteSpace(cur.ParentPageId))
            {
                if (string.Equals(cur.ParentPageId, subtreeRoot.Id, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (!map.TryGetValue(cur.ParentPageId, out cur!))
                    break;
            }

            return false;
        }

        private Func<bool>? CreateSidebarPageVisibilityPredicate(ModSettingsPage page,
            IReadOnlyList<ModSettingsPage> pages)
        {
            if (page is
                {
                    VisibleOnHostSurfaces: ModSettingsHostSurface.All,
                    SidebarVisibleOnlyWhenActive: false,
                    VisibleWhen: null,
                    Sections.Count: > 0,
                } &&
                page.Sections.All(section => section is
                                             {
                                                 VisibleWhen: null,
                                                 VisibleOnHostSurfaces: ModSettingsHostSurface.All,
                                                 Entries.Count: > 0,
                                             } &&
                                             section.Entries.All(entry =>
                                                 !ModSettingsVisibility.RequiresDynamicEvaluation(entry))))
                return null;

            return () => IsPageVisibleOnCurrentHost(page) &&
                         (!page.SidebarVisibleOnlyWhenActive ||
                          IsSelectedPageInNavSubtree(_selectedPageId, page, pages));
        }

        private static Func<bool>? CreateSidebarSectionVisibilityPredicate(ModSettingsPage page,
            ModSettingsSection section)
        {
            return ModSettingsVisibility.CreateSectionVisibilityPredicate(page, section);
        }

        private ModSettingsPage? ResolveSelectedPage()
        {
            return ModSettingsRegistry.GetPages().FirstOrDefault(page =>
                string.Equals(page.ModId, _selectedModId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(page.Id, _selectedPageId, StringComparison.OrdinalIgnoreCase) &&
                IsPageVisibleOnCurrentHost(page));
        }

        private static bool IsPageVisibleOnCurrentHost(ModSettingsPage page)
        {
            return ModSettingsVisibility.IsPageVisible(page);
        }

        private void RefreshPageHostLayout(PageContentCache cache)
        {
            if (!IsInstanceValid(cache.Root))
                return;

            cache.HeaderHost.UpdateMinimumSize();
            cache.ContentHost.UpdateMinimumSize();
            if (cache.HeaderHost is FastVerticalStack headerStack)
                headerStack.RequestLayout();
            if (cache.ContentHost is FastVerticalStack contentStack)
                contentStack.RequestLayout();
            if (cache.Root is FastVerticalStack rootStack)
                rootStack.RequestLayout();

            ApplyContentViewportWidth();
            _contentList.RequestLayout();
            _scrollContainer.QueueSort();
            RefreshContentLayout();
            QueueDeferredContentLayoutRefresh();
        }

        private static string ResolvePageTabTitle(ModSettingsPage page)
        {
            return ModSettingsLocalization.ResolvePageDisplayName(page);
        }

        private static string ResolveSidebarModTitle(IReadOnlyList<ModSettingsPage> pages)
        {
            var modId = pages[0].ModId;
            return ModSettingsLocalization.ResolveModName(modId, modId);
        }

        private static ModSettingsSidebarTooltipInfo ResolveSidebarModTooltipInfo(string modId, string displayName,
            IReadOnlyList<ModSettingsPage> pages)
        {
            foreach (var assembly in pages
                         .Where(static page => page.UseSourceAssemblyManifestLookup && page.SourceAssembly != null)
                         .Select(static page => page.SourceAssembly!)
                         .Distinct())
                if (Sts2ModManagerCompat.TryGetBestModPresentationInfoForAssembly(assembly, out var assemblyInfo) &&
                    assemblyInfo != null)
                    return new(
                        modId,
                        string.IsNullOrWhiteSpace(assemblyInfo.Name) ? displayName : assemblyInfo.Name,
                        assemblyInfo.Author,
                        assemblyInfo.Version,
                        assemblyInfo.Description,
                        assemblyInfo.ModImagePath);

            return Sts2ModManagerCompat.TryGetBestModPresentationInfo(modId, out var info) && info != null
                ? new(
                    modId,
                    string.IsNullOrWhiteSpace(info.Name) ? displayName : info.Name,
                    info.Author,
                    info.Version,
                    info.Description,
                    info.ModImagePath)
                : new(modId, displayName, null, null, null, null);
        }

        private static string ResolveSectionTitle(ModSettingsSection section)
        {
            return section.Title?.Resolve() ?? ModSettingsLocalization.Get("section.default", "Section");
        }

        internal string? GetSelectedPageKey()
        {
            return string.IsNullOrWhiteSpace(_selectedModId) || string.IsNullOrWhiteSpace(_selectedPageId)
                ? null
                : CreatePageCacheKey(_selectedModId, _selectedPageId);
        }

        internal string? GetSelectedSectionKey()
        {
            return string.IsNullOrWhiteSpace(_selectedModId) || string.IsNullOrWhiteSpace(_selectedPageId) ||
                   string.IsNullOrWhiteSpace(_selectedSectionId)
                ? null
                : CreateSectionCacheKey(_selectedModId, _selectedPageId, _selectedSectionId);
        }

        private void QueueResizeLayoutRefresh()
        {
            if (!IsInsideTree())
                return;

            _resizeLayoutRefreshEpoch++;
            if (!_resizeLayoutRefreshQueued)
            {
                _resizeLayoutRefreshQueued = true;
                CallDeferredIfAlive(FlushResizeLayoutRefresh);
            }

            QueueFinalResizeLayoutRefresh();
        }

        private void FlushResizeLayoutRefresh()
        {
            _resizeLayoutRefreshQueued = false;
            RefreshLayoutAfterResize();
        }

        private void QueueFinalResizeLayoutRefresh()
        {
            if (_resizeLayoutFinalRefreshQueued)
                return;

            _resizeLayoutFinalRefreshQueued = true;
            ObserveBackgroundUiTask(FlushResizeLayoutAfterContainerSortAsync(), "resize_layout_refresh");
        }

        private async Task FlushResizeLayoutAfterContainerSortAsync()
        {
            try
            {
                while (IsInstanceValid(this))
                {
                    var observedEpoch = _resizeLayoutRefreshEpoch;
                    await RitsuGodotAwaitSafety.AwaitProcessFramesAsync(GetTree(), 1, this);
                    if (observedEpoch == _resizeLayoutRefreshEpoch)
                        break;
                }

                _resizeLayoutFinalRefreshQueued = false;
                RefreshLayoutAfterResize();
            }
            catch
            {
                _resizeLayoutFinalRefreshQueued = false;
                throw;
            }
        }

        private void RefreshLayoutAfterResize()
        {
            if (!IsInsideTree())
                return;

            if (_sidebarPanelRoot != null && IsInstanceValid(_sidebarPanelRoot))
                _sidebarPanelRoot.UpdateMinimumSize();
            if (_sidebarScrollContainer != null && IsInstanceValid(_sidebarScrollContainer))
                _sidebarScrollContainer.QueueSort();
            if (_modButtonList != null && IsInstanceValid(_modButtonList))
            {
                _modButtonList.UpdateMinimumSize();
                _modButtonList.QueueRedraw();
            }

            if (!IsInstanceValid(_contentList) || !IsInstanceValid(_scrollContainer))
                return;

            if (TryGetSelectedPageContentCache(out var cache))
                RefreshPageHostLayout(cache);
            else
                RefreshContentLayout();
        }

        private void RefreshContentLayout()
        {
            if (!IsInstanceValid(_contentList) || !IsInstanceValid(_scrollContainer))
                return;

            ApplyContentViewportWidth();
            _contentList.RequestLayout();
            _contentScrollContent.RequestLayout();

            _scrollContainer.QueueSort();
            _scrollContainer.ScrollVertical = Mathf.Max(0, _scrollContainer.ScrollVertical);
        }

        private void QueueDeferredContentLayoutRefresh()
        {
            if (_contentLayoutRefreshQueued)
                return;

            _contentLayoutRefreshQueued = true;
            CallDeferredIfAlive(FlushDeferredContentLayoutRefresh);
        }

        private void FlushDeferredContentLayoutRefresh()
        {
            _contentLayoutRefreshQueued = false;
            RefreshContentLayout();
        }

        private void ResetContentScrollToTopSilently()
        {
            _suppressScrollSync = true;
            try
            {
                if (!IsInstanceValid(_scrollContainer))
                    return;

                _scrollContainer.ScrollHorizontal = 0;
                _scrollContainer.ScrollVertical = 0;
            }
            finally
            {
                _suppressScrollSync = false;
            }
        }

        private void ApplyContentViewportWidth()
        {
            SyncScrollbarContentGutters();
            var viewportWidth = ResolveStableContentViewportWidth();
            if (viewportWidth <= 1f)
                return;

            var contentWidth = Mathf.Max(0f, viewportWidth - _contentScrollContent.RightGutter);
            _contentScrollContent.SetViewportSize(new(viewportWidth, 0f));
            _contentList.SetLayoutWidth(contentWidth);
        }

        private float ResolveStableContentViewportWidth()
        {
            if (_contentScrollContent is { } content && IsInstanceValid(content) && content.Size.X > 1f)
                return content.Size.X;

            if (_scrollContainer is { } scroll && IsInstanceValid(scroll) && scroll.Size.X > 1f)
                return scroll.Size.X;

            if (_scrollContainer.GetParent() is Control scrollParent && IsInstanceValid(scrollParent) &&
                scrollParent.Size.X > 1f)
                return scrollParent.Size.X;

            if (_contentPanelRoot is { } panel && IsInstanceValid(panel) && panel.Size.X > 28f)
                return Math.Max(0f, panel.Size.X - 28f);

            return 0f;
        }

        private void ScrollToSelectedAnchor()
        {
            RefreshContentLayout();
            _suppressScrollSync = true;
            if (!string.IsNullOrWhiteSpace(_selectedSectionId) &&
                TryFindSectionAnchorOnSelectedPage(_selectedSectionId, out var target))
            {
                AlignScrollToAnchor(target);
                CallDeferredIfAlive(() => _suppressScrollSync = false);
                return;
            }

            _scrollContainer.ScrollVertical = 0;
            CallDeferredIfAlive(() => _suppressScrollSync = false);
        }

        private void AlignScrollToAnchor(Control target)
        {
            RefreshContentLayout();
            var desired = TryComputeTargetOffsetInSelectedContent(target, out var targetTopInContent)
                ? Mathf.RoundToInt(targetTopInContent - 12f)
                : Mathf.RoundToInt(target.GlobalPosition.Y -
                    _scrollContainer.GlobalPosition.Y + _scrollContainer.ScrollVertical - 12f);
            _scrollContainer.ScrollVertical = Math.Max(0, desired);
        }

        private bool TryComputeTargetOffsetInSelectedContent(Control target, out float y)
        {
            y = 0f;
            if (!TryGetSelectedPageContentCache(out var cache))
                return false;

            var cursor = target;
            while (true)
            {
                y += cursor.Position.Y;
                var parent = cursor.GetParent();
                if (parent == cache.Root || parent == _contentList)
                    return true;
                if (parent is not Control parentControl || !IsInstanceValid(parentControl))
                    return false;
                cursor = parentControl;
            }
        }

        private void OnContentScrollChanged(double value)
        {
            _ = value;
            if (_suppressScrollSync)
                return;

            var page = ResolveSelectedPage();
            if (page == null || page.Sections.Count == 0)
                return;

            var thresholdY = _scrollContainer.GlobalPosition.Y + ScrollSpyTopThreshold;
            string? firstVisibleId = null;
            string? activeSectionId = null;

            foreach (var section in page.Sections)
            {
                if (!TryFindSectionAnchorOnSelectedPage(section.Id, out var target) || !target.Visible)
                    continue;

                firstVisibleId ??= section.Id;
                if (target.GlobalPosition.Y <= thresholdY)
                    activeSectionId = section.Id;
                else if (activeSectionId != null)
                    break;
            }

            var bestSectionId = activeSectionId ?? firstVisibleId;
            if (string.IsNullOrWhiteSpace(bestSectionId) ||
                string.Equals(bestSectionId, _selectedSectionId, StringComparison.OrdinalIgnoreCase))
                return;

            _selectedSectionId = bestSectionId;
            _modButtonList.SyncSelection(_selectedModId, GetSelectedPageKey(), GetSelectedSectionKey());
        }

        private static void ExpandSectionAnchor(Control anchor)
        {
            if (anchor is ModSettingsCollapsibleSection collapsible)
            {
                collapsible.Expand();
                return;
            }

            foreach (var child in anchor.GetChildren())
                if (child is Control control)
                    ExpandSectionAnchor(control);
        }

        private static void EnsureSectionContentBuilt(Control anchor)
        {
            if (anchor is ModSettingsCollapsibleSection collapsible)
            {
                collapsible.EnsureContentBuilt();
                return;
            }

            foreach (var child in anchor.GetChildren())
                if (child is Control control)
                    EnsureSectionContentBuilt(control);
        }

        private static void PulseTarget(Control target)
        {
            if (!IsInstanceValid(target))
                return;

            var state = GetOrCreatePulseHighlightState(target);
            state.Tween?.Kill();
            target.Modulate = state.Original;

            var original = state.Original;
            var theme = RitsuShellTheme.Current;
            var highlight = theme.State.IsLightTheme
                ? original.Lerp(theme.State.Accent, 0.32f)
                : new(1.35f, 1.18f, 0.65f, original.A);
            var tween = target.CreateTween();
            state.Tween = tween;
            tween.TweenProperty(target, "modulate", highlight, 0.22d);
            tween.TweenInterval(0.18d);
            tween.TweenProperty(target, "modulate", original, 0.35d);
            tween.TweenInterval(0.12d);
            tween.TweenProperty(target, "modulate", highlight, 0.22d);
            tween.TweenInterval(0.18d);
            tween.TweenProperty(target, "modulate", original, 0.45d);
            tween.TweenCallback(Callable.From(() => FinishPulseHighlight(target, state)));
        }

        private static PulseHighlightState GetOrCreatePulseHighlightState(Control target)
        {
            if (PulseHighlightStates.TryGetValue(target, out var state))
                return state;

            state = new(target.Modulate);
            PulseHighlightStates.Add(target, state);
            return state;
        }

        private static void FinishPulseHighlight(Control target, PulseHighlightState state)
        {
            if (!IsInstanceValid(target))
                return;

            if (!PulseHighlightStates.TryGetValue(target, out var current) || !ReferenceEquals(current, state))
                return;

            target.Modulate = state.Original;
            state.Tween = null;
            PulseHighlightStates.Remove(target);
        }

        private void ApplyStaticTexts()
        {
            var theme = RitsuShellTheme.Current;
            if (_sidebarHeaderTitleLabel != null && IsInstanceValid(_sidebarHeaderTitleLabel))
            {
                _sidebarHeaderTitleLabel.Text = ModSettingsLocalization.Get("sidebar.title", "Mods");
                _sidebarHeaderTitleLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
            }

            if (_sidebarHeaderSubtitleLabel != null && IsInstanceValid(_sidebarHeaderSubtitleLabel))
            {
                _sidebarHeaderSubtitleLabel.Text =
                    ModSettingsLocalization.Get("sidebar.subtitle", "Browse mods, pages, and sections.");
                _sidebarHeaderSubtitleLabel.AddThemeFontOverride("font", theme.Font.Body);
            }

            RefreshOuterBreadcrumbs(ResolveSelectedPage(), true);
            ApplySaveStatusPresentation();
            ApplyBirthdayLabelText();
            ApplyQuickSearchButtonPresentation();
        }

        private void ExpandOnlyMod(string? modId)
        {
            _expandedModIds.Clear();
            if (!string.IsNullOrWhiteSpace(modId))
                _expandedModIds.Add(modId);
        }

        private bool ShouldShowExpandedModNav(string modId)
        {
            return _expandedModIds.Contains(modId);
        }

        private void SubscribeLocaleChanges()
        {
            if (_localeSubscribed)
                return;

            LocManager.Instance.SubscribeToLocaleChange(OnLocaleChanged);
            RitsuModuleLocalization.LanguageChanged += OnSettingsLanguageChanged;
            _localeSubscribed = true;
        }

        private void UnsubscribeLocaleChanges()
        {
            if (!_localeSubscribed)
                return;

            LocManager.Instance.UnsubscribeToLocaleChange(OnLocaleChanged);
            RitsuModuleLocalization.LanguageChanged -= OnSettingsLanguageChanged;
            _localeSubscribed = false;
        }

        private void OnSettingsLanguageChanged()
        {
            CallDeferredIfAlive(OnLocaleChanged);
        }

        private void OnLocaleChanged()
        {
            FlushDirtyBindings();
            ResetQuickSearchOverlay();
            ModSettingsSearchIndex.InvalidateCache();
            ModSettingsRegistry.InvalidateOrderingCache();
            CallDeferredIfAlive(() =>
            {
                SyncBirthdayLabelVisibility();
                ResetUiPresentationCaches();
                EnsureUiUpToDate(true, true);
            });
        }

        private void OnShellThemeChanged()
        {
            CallDeferredIfAlive(() =>
            {
                ApplyShellThemeToExistingChrome();
                ApplyQuickSearchThemeIfOpen();
                ResetUiPresentationCaches();
                EnsureUiUpToDate(true, true);
            });
        }

        private void ApplyShellThemeToExistingChrome()
        {
            if (!IsInsideTree())
                return;

            var theme = RitsuShellTheme.Current;
            if (_sidebarPanelRoot != null && IsInstanceValid(_sidebarPanelRoot))
            {
                _sidebarPanelRoot.CustomMinimumSize = new(theme.Metric.Sidebar.Width, 0f);
                _sidebarPanelRoot.AddThemeStyleboxOverride("panel",
                    RitsuShellPanelStyles.GetFramedSidebarSurfaceCached(theme));
            }

            if (_contentPanelRoot != null && IsInstanceValid(_contentPanelRoot))
                _contentPanelRoot.AddThemeStyleboxOverride("panel",
                    RitsuShellPanelStyles.GetFramedContentSurfaceCached(theme));

            if (_sidebarHeaderCard != null && IsInstanceValid(_sidebarHeaderCard))
                _sidebarHeaderCard.AddThemeStyleboxOverride("panel",
                    RitsuShellChromeStyles.CreateInsetSurfaceStyle(theme));

            if (_sidebarHeaderTitleLabel != null && IsInstanceValid(_sidebarHeaderTitleLabel))
                _sidebarHeaderTitleLabel.Modulate = theme.Text.SidebarSection;

            if (_sidebarHeaderSubtitleLabel != null && IsInstanceValid(_sidebarHeaderSubtitleLabel))
                _sidebarHeaderSubtitleLabel.Modulate = theme.Text.RichSecondary;

            if (_sidebarScrollContainer != null && IsInstanceValid(_sidebarScrollContainer))
                ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(_sidebarScrollContainer, theme);

            if (_scrollContainer != null && IsInstanceValid(_scrollContainer))
                ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(_scrollContainer, theme);

            UpdateOuterChromeSidebarSpacer();
            RefreshOuterBreadcrumbs(ResolveSelectedPage(), true);
            ApplySaveStatusPresentation();
            ApplyBirthdayLabelTheme();
            RitsuShellTooltipTheme.ApplyToTreeRoot(this, theme);
        }

        private void ApplyBirthdayLabelTheme()
        {
            if (_birthdayLabel == null || !IsInstanceValid(_birthdayLabel))
                return;

            var theme = RitsuShellTheme.Current;
            _birthdayLabel.AddThemeFontOverride("font", theme.Font.Body);
            _birthdayLabel.AddThemeFontSizeOverride("font_size", 17);
            _birthdayLabel.Modulate = theme.Text.RichSecondary;
        }

        private void ApplyBirthdayLabelText()
        {
            if (_birthdayLabel == null || !IsInstanceValid(_birthdayLabel))
                return;

            _birthdayLabel.Text = RitsuLibEasterEggLocalization.Get(
                "birthday.label",
                "Today is RitsuLib author OLC's birthday. Yay~");
        }

        private void SyncBirthdayLabelVisibility()
        {
            if (_birthdayLabel == null || !IsInstanceValid(_birthdayLabel))
                return;

            var visible = RitsuLibEasterEggPolicy.IsJuneTwentySeventhInBeijing();
            if (_birthdayLabel.Visible != visible)
                _birthdayLabel.Visible = visible;
        }

        private static int ResolveScrollbarContentRightGutter(ScrollContainer scroll)
        {
            return ModSettingsUiControlTheming.ResolveSettingsScrollContentRightGutter(scroll);
        }

        private void OnScrollbarVisibilityChanged()
        {
            SyncScrollbarContentGutters();
            QueueDeferredContentLayoutRefresh();
            if (IsInstanceValid(_modButtonList))
                _modButtonList.RefreshRows();
        }

        private void SyncScrollbarContentGutters()
        {
            if (IsInstanceValid(_contentScrollContent) && IsInstanceValid(_scrollContainer))
            {
                var gutter = _scrollContainer.GetVScrollBar().Visible
                    ? ResolveScrollbarContentRightGutter(_scrollContainer)
                    : 0;
                _contentScrollContent.SetRightGutter(gutter);
            }

            if (!IsInstanceValid(_sidebarScrollFrame) || !IsInstanceValid(_sidebarScrollContainer))
                return;

            var sidebarGutter = _sidebarScrollContainer.GetVScrollBar().Visible
                ? ResolveScrollbarContentRightGutter(_sidebarScrollContainer)
                : 0;
            if (_sidebarScrollFrame.GetThemeConstant("margin_right") == sidebarGutter)
                return;
            _sidebarScrollFrame.AddThemeConstantOverride("margin_right", sidebarGutter);
            _sidebarScrollFrame.QueueSort();
        }

        private static MegaRichTextLabel CreateTitleLabel(int fontSize, HorizontalAlignment alignment)
        {
            var theme = RitsuShellTheme.Current;
            var label = new MegaRichTextLabel
            {
                Theme = ModSettingsUiResources.SettingsLineTheme,
                BbcodeEnabled = true,
                AutoSizeEnabled = false,
                ScrollActive = false,
                HorizontalAlignment = alignment,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
                FocusMode = FocusModeEnum.None,
            };

            label.AddThemeFontOverride("normal_font", theme.Font.Body);
            label.AddThemeFontOverride("bold_font", theme.Font.BodyBold);
            label.AddThemeFontSizeOverride("normal_font_size", fontSize);
            label.AddThemeFontSizeOverride("bold_font_size", fontSize);
            label.AddThemeFontSizeOverride("italics_font_size", fontSize);
            label.AddThemeFontSizeOverride("bold_italics_font_size", fontSize);
            label.AddThemeFontSizeOverride("mono_font_size", fontSize);
            label.MinFontSize = Math.Min(fontSize, 16);
            label.MaxFontSize = fontSize;
            return label;
        }

        private static MegaRichTextLabel CreateEmptyStateLabel(string text)
        {
            var label = CreateTitleLabel(24, HorizontalAlignment.Center);
            label.CustomMinimumSize = new(0f, 120f);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            label.SetTextAutoSize(text);
            return label;
        }

        private sealed class PulseHighlightState(Color original)
        {
            public Color Original { get; } = original;
            public Tween? Tween { get; set; }
        }
    }
}
