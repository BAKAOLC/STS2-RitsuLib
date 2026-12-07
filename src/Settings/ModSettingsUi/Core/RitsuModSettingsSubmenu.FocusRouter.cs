using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Ui.Controls;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    public partial class RitsuModSettingsSubmenu
    {
        private static readonly StringName PaneSidebarHotkey = MegaInput.viewDeckAndTabLeft;
        private static readonly StringName PaneContentHotkey = MegaInput.viewExhaustPileAndTabRight;

        private readonly List<Control> _contentFocusChain = [];
        private readonly List<Control> _sidebarFocusChain = [];

        private bool _contentOnlyRebuildNeedsContentFocus;
        private bool _focusNavigationRefreshScheduled;
        private bool _guiFocusSignalConnected;
        private Action? _hotkeyPaneContent;
        private Action? _hotkeyPaneSidebar;
        private Control? _initialFocusedControl;
        private ModSettingsPage? _lastOuterBreadcrumbsPage;
        private TextureRect? _leftPaneHotkeyIcon;
        private Callable _modSettingsGuiFocusCallable;
        private HBoxContainer? _outerBreadcrumbsHost;
        private Control? _outerChromeSidebarSlot;
        private long _paneContentHotkeySequence;
        private HBoxContainer? _paneHotkeyHintRow;
        private bool _paneHotkeySignalsConnected;
        private bool _paneHotkeysPushed;
        private long _paneSidebarHotkeySequence;
        private TextureRect? _rightPaneHotkeyIcon;
        private Callable _updatePaneHotkeyIconsCallable;

        /// <inheritdoc />
        protected override Control? InitialFocusedControl => _initialFocusedControl;

        /// <inheritdoc />
        public override void _Input(InputEvent @event)
        {
            if (TryHandleQuickSearchInput(@event))
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }

            var focusOwner = GetViewport()?.GuiGetFocusOwner();
            if (IsFocusNavigationBlocked() && !IsFocusUnderBlockingOverlay(focusOwner) && IsBlockedFocusInput(@event))
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }

            if (TryHandleIntraRowHorizontalFocusInput(@event))
                return;

            if (TryHandleDirectionalFocusInput(@event))
                return;
            base._Input(@event);
        }

        private Control CreateOuterTopChrome()
        {
            var row = new HBoxContainer
            {
                Name = "PaneHotkeyHints",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Center,
            };
            row.AddThemeConstantOverride("separation", 0);
            _paneHotkeyHintRow = row;

            var sidebarSlot = new Control
            {
                Name = "OuterChromeSidebarSlot",
                CustomMinimumSize = new(RitsuShellTheme.Current.Metric.Sidebar.Width + 14f, 0f),
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _outerChromeSidebarSlot = sidebarSlot;
            row.AddChild(sidebarSlot);

            _leftPaneHotkeyIcon = new()
            {
                CustomMinimumSize = new(44f, 32f),
                Size = new(44f, 32f),
                AnchorTop = 0.5f,
                AnchorBottom = 0.5f,
                OffsetLeft = 0f,
                OffsetRight = 44f,
                OffsetTop = -16f,
                OffsetBottom = 16f,
                MouseFilter = MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Visible = false,
            };
            sidebarSlot.AddChild(_leftPaneHotkeyIcon);

            var contentStrip = new HBoxContainer
            {
                Name = "OuterChromeContentStrip",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            contentStrip.AddThemeConstantOverride("separation", 10);
            row.AddChild(contentStrip);

            _outerBreadcrumbsHost = new()
            {
                Name = "OuterBreadcrumbsHost",
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            contentStrip.AddChild(_outerBreadcrumbsHost);

            contentStrip.AddChild(new Control
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            });

            contentStrip.AddChild(CreateSaveStatusControl());

            _rightPaneHotkeyIcon = new()
            {
                CustomMinimumSize = new(44f, 32f),
                MouseFilter = MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Visible = false,
            };
            contentStrip.AddChild(_rightPaneHotkeyIcon);

            return row;
        }

        private void UpdateOuterChromeSidebarSpacer()
        {
            if (_outerChromeSidebarSlot == null || !IsInstanceValid(_outerChromeSidebarSlot))
                return;

            var sidebarWidth = _sidebarPanelRoot != null && IsInstanceValid(_sidebarPanelRoot) &&
                               _sidebarPanelRoot.Size.X > 1f
                ? _sidebarPanelRoot.Size.X
                : RitsuShellTheme.Current.Metric.Sidebar.Width;
            _outerChromeSidebarSlot.CustomMinimumSize = new(Math.Max(44f, sidebarWidth + 14f), 0f);
        }

        private void RefreshOuterBreadcrumbs(ModSettingsPage? page, bool force = false)
        {
            if (_outerBreadcrumbsHost == null || !IsInstanceValid(_outerBreadcrumbsHost))
                return;

            if (!force && ReferenceEquals(_lastOuterBreadcrumbsPage, page))
                return;

            _lastOuterBreadcrumbsPage = page;
            foreach (var child in _outerBreadcrumbsHost.GetChildren())
            {
                _outerBreadcrumbsHost.RemoveChild(child);
                child.QueueFree();
            }

            if (page == null)
            {
                _outerBreadcrumbsHost.Visible = false;
                return;
            }

            var breadcrumbs = ModSettingsUiFactory.CreatePageBreadcrumbsBar(page, NavigateToPage);
            if (breadcrumbs == null)
            {
                _outerBreadcrumbsHost.Visible = false;
                return;
            }

            _outerBreadcrumbsHost.AddChild(breadcrumbs);
            _outerBreadcrumbsHost.Visible = true;
        }

        private void TryConnectPaneHotkeyStyleSignals()
        {
            if (_paneHotkeySignalsConnected)
                return;

            if (NControllerManager.Instance != null)
            {
                NControllerManager.Instance.Connect(NControllerManager.SignalName.MouseDetected,
                    _updatePaneHotkeyIconsCallable);
                NControllerManager.Instance.Connect(NControllerManager.SignalName.ControllerDetected,
                    _updatePaneHotkeyIconsCallable);
            }

            NInputManager.Instance?.Connect(NInputManager.SignalName.InputRebound, _updatePaneHotkeyIconsCallable);
            _paneHotkeySignalsConnected = true;
        }

        private void TryDisconnectPaneHotkeyStyleSignals()
        {
            if (!_paneHotkeySignalsConnected)
                return;

            if (NControllerManager.Instance != null)
            {
                NControllerManager.Instance.Disconnect(NControllerManager.SignalName.MouseDetected,
                    _updatePaneHotkeyIconsCallable);
                NControllerManager.Instance.Disconnect(NControllerManager.SignalName.ControllerDetected,
                    _updatePaneHotkeyIconsCallable);
            }

            NInputManager.Instance?.Disconnect(NInputManager.SignalName.InputRebound,
                _updatePaneHotkeyIconsCallable);
            _paneHotkeySignalsConnected = false;
        }

        private void UpdatePaneHotkeyHintIcons()
        {
            if (_paneHotkeyHintRow == null)
                return;

            var usingController = Sts2InputCompat.IsUsingController;
            if (_leftPaneHotkeyIcon != null)
                _leftPaneHotkeyIcon.Visible = usingController && Visible;
            if (_rightPaneHotkeyIcon != null)
                _rightPaneHotkeyIcon.Visible = usingController && Visible;

            if (!usingController || NInputManager.Instance == null)
                return;

            if (_leftPaneHotkeyIcon != null)
                _leftPaneHotkeyIcon.Texture = NInputManager.Instance.GetHotkeyIcon(PaneSidebarHotkey);
            if (_rightPaneHotkeyIcon != null)
                _rightPaneHotkeyIcon.Texture = NInputManager.Instance.GetHotkeyIcon(PaneContentHotkey);
        }

        private void PushPaneHotkeys()
        {
            if (_paneHotkeysPushed || NHotkeyManager.Instance is not { } manager)
                return;

            _hotkeyPaneSidebar = OnHotkeyPressedFocusSidebar;
            _hotkeyPaneContent = OnHotkeyPressedFocusContent;
            Sts2HotkeyBindings.PushPressed(manager, PaneSidebarHotkey, this,
                _hotkeyPaneSidebar, _paneSidebarHotkeySequence);
            Sts2HotkeyBindings.PushPressed(manager, PaneContentHotkey, this,
                _hotkeyPaneContent, _paneContentHotkeySequence);
            _paneHotkeysPushed = true;
        }

        private void PopPaneHotkeys()
        {
            if (!_paneHotkeysPushed || NHotkeyManager.Instance is not { } manager)
                return;

            if (_hotkeyPaneSidebar != null)
                _paneSidebarHotkeySequence = Sts2HotkeyBindings.RemovePressed(manager, PaneSidebarHotkey, this,
                    _hotkeyPaneSidebar);
            if (_hotkeyPaneContent != null)
                _paneContentHotkeySequence = Sts2HotkeyBindings.RemovePressed(manager, PaneContentHotkey, this,
                    _hotkeyPaneContent);

            _hotkeyPaneSidebar = null;
            _hotkeyPaneContent = null;
            _paneHotkeysPushed = false;
        }

        private void OnHotkeyPressedFocusSidebar()
        {
            if (!Visible || !IsInstanceValid(this) || !ActiveScreenContext.Instance.IsCurrent(this))
                return;
            if (IsFocusNavigationBlocked())
                return;

            FocusSidebarPaneFromInput();
        }

        private void OnHotkeyPressedFocusContent()
        {
            if (!Visible || !IsInstanceValid(this) || !ActiveScreenContext.Instance.IsCurrent(this))
                return;
            if (IsContentBuildOverlayVisible() || IsFocusNavigationBlocked())
                return;

            FocusContentPaneFromInput();
        }

        private static bool IsFocusUnderPopupOrTransientWindow(Control? c)
        {
            for (Node? n = c; n != null; n = n.GetParent())
                switch (n)
                {
                    case PopupMenu:
                    case Window { Visible: true, PopupWindow: true }:
                        return true;
                }

            return false;
        }

        private void FocusContentPaneFromInput()
        {
            if (!IsInstanceValid(this) || !Visible || !ActiveScreenContext.Instance.IsCurrent(this))
                return;
            if (IsContentBuildOverlayVisible())
                return;

            var fo = GetViewport()?.GuiGetFocusOwner();
            if (IsFocusUnderPopupOrTransientWindow(fo))
                return;

            if (fo != null && IsInstanceValid(fo) && _contentPanelRoot.IsAncestorOf(fo))
                return;

            RebuildFocusChainsOnly();
            GrabControlDeferred(ResolveContentFocusTargetForSection());
        }

        private Control? ResolveContentFocusTargetForSection()
        {
            if (_contentFocusChain.Count == 0)
                return null;

            if (!string.IsNullOrWhiteSpace(_selectedSectionId) &&
                TryFindSectionAnchorOnSelectedPage(_selectedSectionId, out var anchor))
                foreach (var c in _contentFocusChain.Where(UnderScrollBody)
                             .Where(c => anchor == c || anchor.IsAncestorOf(c)))
                    return c;

            foreach (var c in _contentFocusChain.Where(UnderScrollBody))
                return c;

            return _contentFocusChain.FirstOrDefault();

            bool UnderScrollBody(Control c)
            {
                return _contentList.IsAncestorOf(c);
            }
        }

        private void FocusSidebarPaneFromInput()
        {
            if (!IsInstanceValid(this) || !Visible || !ActiveScreenContext.Instance.IsCurrent(this))
                return;

            var fo = GetViewport()?.GuiGetFocusOwner();
            if (IsFocusUnderPopupOrTransientWindow(fo))
                return;

            if (fo is ModSettingsSidebarList focusedSidebarList)
            {
                focusedSidebarList.ShowFocusTooltipFromNavigation();
                return;
            }

            if (fo != null && IsInstanceValid(fo) && _sidebarPanelRoot.IsAncestorOf(fo))
                return;

            RebuildFocusChainsOnly();
            GrabControlDeferred(ResolveSidebarTargetMatchingContent(), true);
        }

        private Control? ResolveSidebarTargetMatchingContent()
        {
            return _modButtonList is { Visible: true } ? _modButtonList : _sidebarFocusChain.FirstOrDefault();
        }

        private Control? ResolveInitialSidebarFocus()
        {
            return _modButtonList is { Visible: true } ? _modButtonList : null;
        }

        private void OnModSettingsGuiFocusChanged(Control node)
        {
            if (!Visible || !IsInstanceValid(this) || !IsInstanceValid(node))
                return;

            if (!ActiveScreenContext.Instance.IsCurrent(this))
                return;

            if ((!ReferenceEquals(node, this) && !IsAncestorOf(node)) ||
                !Sts2InputCompat.IsUsingDirectionalNavigation)
                return;

            if (_suppressScrollSync)
                return;

            if (node is ModSettingsSidebarList focusedSidebarList)
                focusedSidebarList.EnsureActiveRowVisible();
            else if (_sidebarScrollContainer.IsAncestorOf(node))
                _sidebarScrollContainer.EnsureControlVisible(node);
            else if (_scrollContainer.IsAncestorOf(node))
                _scrollContainer.EnsureControlVisible(node);
        }

        private void FocusTarget(Control target)
        {
            var focusTarget = FindFirstFocusable(target);
            if (focusTarget != null)
                GrabControlDeferred(focusTarget);
        }

        private static Control? FindFirstFocusable(Control root)
        {
            if (root.IsVisibleInTree() && root.FocusMode == FocusModeEnum.All && IsSettingsFocusTerminal(root))
                return root;

            foreach (var child in root.GetChildren())
            {
                if (child is not Control control || !control.IsVisibleInTree())
                    continue;

                var candidate = FindFirstFocusable(control);
                if (candidate != null)
                    return candidate;
            }

            return null;
        }

        private void RefreshFocusNavigation()
        {
            if (_focusNavigationRefreshScheduled)
                return;
            _focusNavigationRefreshScheduled = true;
            CallDeferredIfAlive(FlushFocusNavigationDeferred);
        }

        private void FlushFocusNavigationDeferred()
        {
            _focusNavigationRefreshScheduled = false;
            if (!IsInstanceValid(this) || !Visible)
                return;

            ApplySplitPaneFocusNavigation();
            ApplySettingsFocusBehavior();
        }

        private void ApplySettingsFocusBehavior()
        {
            var mode = Visible && IsInsideTree()
                ? FocusBehaviorRecursiveEnum.Enabled
                : FocusBehaviorRecursiveEnum.Disabled;
            FocusBehaviorRecursive = mode;
            if (_contentPanelRoot != null && IsInstanceValid(_contentPanelRoot))
                _contentPanelRoot.FocusBehaviorRecursive = mode;
        }

        private void RebuildFocusChainsOnly()
        {
            _sidebarFocusChain.Clear();
            _contentFocusChain.Clear();
            CollectSettingsFocusChainPreorder(_sidebarPanelRoot, _sidebarFocusChain);
            if (_outerBreadcrumbsHost is { Visible: true } && IsInstanceValid(_outerBreadcrumbsHost))
                CollectSettingsFocusChainPreorder(_outerBreadcrumbsHost, _contentFocusChain);
            if (IsSaveStatusRetryFocusable())
                _contentFocusChain.Add(_saveStatusButton!);
            if (!IsContentBuildOverlayVisible())
                CollectSettingsFocusChainPreorder(_contentPanelRoot, _contentFocusChain);

            WireVerticalOnlyChain(_sidebarFocusChain);
            WireVerticalOnlyChain(_contentFocusChain);

            _initialFocusedControl = ResolveInitialSidebarFocus() ?? _sidebarFocusChain.FirstOrDefault();
            UpdatePaneHotkeyHintIcons();
        }

        private void ApplySplitPaneFocusNavigation()
        {
            RebuildFocusChainsOnly();
            var owner = GetViewport()?.GuiGetFocusOwner();

            switch (_contentOnlyRebuildNeedsContentFocus)
            {
                case false when IsInstanceValid(owner) && IsAncestorOf(owner):
                    return;
                case true:
                {
                    _contentOnlyRebuildNeedsContentFocus = false;
                    var contentTarget = ResolveContentFocusTargetForSection();
                    if (contentTarget != null && contentTarget.IsVisibleInTree())
                    {
                        GrabControlDeferred(contentTarget);
                        return;
                    }

                    break;
                }
            }

            if (IsFocusUnderPopupOrTransientWindow(owner) || IsFocusNavigationBlocked())
                return;

            var focusLost = owner == null || !IsInstanceValid(owner) || !IsAncestorOf(owner);
            if (focusLost)
                GrabControlDeferred(_initialFocusedControl,
                    _initialFocusedControl is ModSettingsSidebarList && IsDirectionalNavigationActive());
            else
                _initialFocusedControl?.TryGrabFocus();
        }

        private static bool IsDirectionalNavigationActive()
        {
            return Sts2InputCompat.IsUsingDirectionalNavigation;
        }

        private void GrabControlDeferred(Control? target, bool showSidebarFocusTooltip = false)
        {
            if (target == null)
                return;

            var t = target;
            Callable.From(() =>
            {
                if (!IsInstanceValid(t) || !t.IsVisibleInTree())
                    return;

                t.GrabFocus();
                if (showSidebarFocusTooltip && t is ModSettingsSidebarList sidebarList)
                    sidebarList.ShowFocusTooltipFromNavigation();
            }).CallDeferred();
        }

        private static void WireVerticalOnlyChain(IReadOnlyList<Control> chain)
        {
            foreach (var current in chain)
            {
                var selfPath = current.GetPath();
                current.FocusNeighborLeft = selfPath;
                current.FocusNeighborRight = selfPath;
                current.FocusNeighborTop = selfPath;
                current.FocusNeighborBottom = selfPath;
            }
        }

        private bool TryHandleIntraRowHorizontalFocusInput(InputEvent @event)
        {
            if (!Visible || !IsInstanceValid(this) || !ActiveScreenContext.Instance.IsCurrent(this) ||
                IsFocusNavigationBlocked() || @event.IsEcho())
                return false;

            var delta = @event.IsActionPressed("ui_left")
                ? -1
                : @event.IsActionPressed("ui_right")
                    ? 1
                    : 0;
            if (delta == 0)
                return false;

            var owner = GetViewport()?.GuiGetFocusOwner();
            if (owner == null || !IsInstanceValid(owner) || IsFocusUnderPopupOrTransientWindow(owner))
                return false;

            if (ClaimsHorizontalInput(owner))
                return false;

            Control? rowScope = _outerBreadcrumbsHost is { Visible: true } &&
                                IsInstanceValid(_outerBreadcrumbsHost) &&
                                _outerBreadcrumbsHost.IsAncestorOf(owner)
                ? _outerBreadcrumbsHost
                : FindAncestorFastSettingLine(owner);
            if (rowScope == null)
                return false;

            var rowFocusables = new List<Control>(4);
            CollectSettingsFocusChainPreorder(rowScope, rowFocusables);
            if (rowFocusables.Count < 2)
                return false;

            var currentIndex = rowFocusables.IndexOf(owner);
            if (currentIndex < 0)
                return false;

            var nextIndex = currentIndex + delta;
            if (nextIndex < 0 || nextIndex >= rowFocusables.Count)
                return false;

            rowFocusables[nextIndex].GrabFocus();
            GetViewport()?.SetInputAsHandled();
            return true;
        }

        private bool ClaimsHorizontalInput(Control owner)
        {
            if (owner is HSlider or LineEdit or TextEdit or SpinBox)
                return true;

            for (Node? n = owner; n != null && !ReferenceEquals(n, this); n = n.GetParent())
            {
                if (n is IModSettingsDirectionalInputClaimant { ClaimsDirectionalInput: true })
                    return true;
                var type = n.GetType();
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ModSettingsChoiceControl<>))
                    return true;
            }

            return false;
        }

        private ModSettingsUiFactory.FastSettingLine? FindAncestorFastSettingLine(Control control)
        {
            for (Node? n = control; n != null && !ReferenceEquals(n, this); n = n.GetParent())
                if (n is ModSettingsUiFactory.FastSettingLine line)
                    return line;

            return null;
        }

        private bool TryHandleDirectionalFocusInput(InputEvent @event)
        {
            if (!Visible || !IsInstanceValid(this))
                return false;
            if (!ActiveScreenContext.Instance.IsCurrent(this))
                return false;
            if (IsFocusNavigationBlocked())
                return false;

            int delta;
            if (@event.IsActionPressed("ui_up"))
                delta = -1;
            else if (@event.IsActionPressed("ui_down"))
                delta = 1;
            else
                return false;

            var owner = GetViewport()?.GuiGetFocusOwner();
            if (owner == null || !IsInstanceValid(owner))
                return false;

            if (IsFocusUnderPopupOrTransientWindow(owner))
                return false;

            switch (owner)
            {
                case TextEdit { Editable: true }:
                case LineEdit lineEdit when lineEdit.HasImeText():
                    return false;
                case ModSettingsSidebarList sidebarList:
                    if (delta < 0 && sidebarList.ActiveVisibleIndex <= 0)
                    {
                        var headerTarget = ResolveSidebarHeaderFocusTarget();
                        if (headerTarget != null)
                        {
                            headerTarget.GrabFocus();
                            GetViewport()?.SetInputAsHandled();
                            return true;
                        }
                    }

                    sidebarList.MoveActiveBy(delta);
                    GetViewport()?.SetInputAsHandled();
                    return true;
            }

            for (Node? n = owner; n != null && !ReferenceEquals(n, this); n = n.GetParent())
                if (n is IModSettingsDirectionalInputClaimant { ClaimsDirectionalInput: true })
                    return false;

            if (_sidebarHeaderCard != null && IsInstanceValid(_sidebarHeaderCard) &&
                _sidebarHeaderCard.IsAncestorOf(owner) && delta > 0 &&
                _modButtonList is { Visible: true, VisibleRowCount: > 0 })
            {
                _modButtonList.FocusFirstRowFromTop();
                GetViewport()?.SetInputAsHandled();
                return true;
            }

            Control paneRoot;
            ScrollContainer paneScroll;
            var isOuterBreadcrumb = _outerBreadcrumbsHost is { Visible: true } &&
                                    IsInstanceValid(_outerBreadcrumbsHost) &&
                                    _outerBreadcrumbsHost.IsAncestorOf(owner);
            var isContentPane = isOuterBreadcrumb || ReferenceEquals(owner, _saveStatusButton) ||
                                _contentPanelRoot.IsAncestorOf(owner);
            if (isContentPane)
            {
                paneRoot = _contentPanelRoot;
                paneScroll = _scrollContainer;
            }
            else if (_sidebarPanelRoot.IsAncestorOf(owner))
            {
                paneRoot = _sidebarPanelRoot;
                paneScroll = _sidebarScrollContainer;
            }
            else
            {
                return false;
            }

            var focusables = new List<Control>();
            if (isContentPane)
            {
                if (_outerBreadcrumbsHost is { Visible: true } && IsInstanceValid(_outerBreadcrumbsHost))
                    CollectSettingsFocusChainPreorder(_outerBreadcrumbsHost, focusables);
                if (IsSaveStatusRetryFocusable())
                    focusables.Add(_saveStatusButton!);
            }

            CollectSettingsFocusChainPreorder(paneRoot, focusables);
            if (focusables.Count == 0)
                return false;

            var currentIndex = focusables.IndexOf(owner);
            if (currentIndex < 0)
                currentIndex = ResolveNearestFocusIndex(focusables, owner, delta);
            if (currentIndex < 0)
                return false;

            var nextIndex = currentIndex + delta;
            if (nextIndex >= 0 && nextIndex < focusables.Count)
            {
                var target = focusables[nextIndex];
                if (target is ModSettingsSidebarList targetSidebarList && delta > 0 &&
                    targetSidebarList.VisibleRowCount > 0)
                {
                    targetSidebarList.FocusFirstRowFromTop();
                    GetViewport()?.SetInputAsHandled();
                    return true;
                }

                target.GrabFocus();
                if (!IsInstanceValid(paneScroll) || !paneScroll.IsAncestorOf(target))
                {
                    GetViewport()?.SetInputAsHandled();
                    return true;
                }

                if (ReferenceEquals(paneScroll, _scrollContainer))
                    Callable.From(() =>
                    {
                        if (!IsInstanceValid(paneScroll) || !IsInstanceValid(target) ||
                            !paneScroll.IsAncestorOf(target))
                            return;

                        paneScroll.EnsureControlVisible(target);
                    }).CallDeferred();
                else
                    paneScroll.EnsureControlVisible(target);
            }

            GetViewport()?.SetInputAsHandled();
            return true;
        }

        private Control? ResolveSidebarHeaderFocusTarget()
        {
            if (_quickSearchButton != null && IsInstanceValid(_quickSearchButton) &&
                _quickSearchButton.IsVisibleInTree())
                return _quickSearchButton;
            return null;
        }

        private bool IsSaveStatusRetryFocusable()
        {
            return _saveStatusButton != null &&
                   IsInstanceValid(_saveStatusButton) &&
                   _saveStatusButton.Visible &&
                   !_saveStatusButton.Disabled &&
                   _saveStatusButton.FocusMode == FocusModeEnum.All &&
                   _saveStatusButton.IsVisibleInTree();
        }

        private static int ResolveNearestFocusIndex(IReadOnlyList<Control> focusables, Control owner, int delta)
        {
            for (var i = 0; i < focusables.Count; i++)
            {
                var candidate = focusables[i];
                if (candidate == owner || candidate.IsAncestorOf(owner) || owner.IsAncestorOf(candidate))
                    return i;
            }

            var ownerCenterY = owner.GetGlobalRect().GetCenter().Y;
            if (delta > 0)
            {
                for (var i = focusables.Count - 1; i >= 0; i--)
                    if (focusables[i].GetGlobalRect().GetCenter().Y <= ownerCenterY)
                        return i;
                return -1;
            }

            for (var i = 0; i < focusables.Count; i++)
                if (focusables[i].GetGlobalRect().GetCenter().Y >= ownerCenterY)
                    return i;

            return -1;
        }

        private static void CollectSettingsFocusChainPreorder(Control parent, List<Control> controls)
        {
            foreach (var child in parent.GetChildren())
            {
                if (child is not Control item || !item.IsVisibleInTree())
                    continue;

                if (IsSettingsFocusTerminal(item))
                {
                    if (item.FocusMode == FocusModeEnum.All)
                        controls.Add(item);
                    continue;
                }

                CollectSettingsFocusChainPreorder(item, controls);
            }
        }

        private static bool IsSettingsFocusTerminal(Control c)
        {
            return c switch
            {
                ModSettingsSidebarList => true,
                ModSettingsSidebarButton or ModSettingsTextButton or ModSettingsCollapsibleHeaderButton
                    or ModSettingsToggleControl or ModSettingsMiniButton or ModSettingsDragHandle
                    or ModSettingsActionsButton or NButton
                    or HSlider or OptionButton or ColorPickerButton or MenuButton
                    or LineEdit or TextEdit => true,
                _ => c is Button,
            };
        }

        private bool IsFocusNavigationBlocked()
        {
            if (_quickSearchOpen)
                return true;

            var viewport = GetViewport();
            if (ModSettingsModalHost.HasActiveModal(viewport) ||
                RitsuBlockingOverlayRegistry.HasActiveBlockingOverlay(viewport))
                return true;

            var focusOwner = viewport?.GuiGetFocusOwner();
            return IsFocusUnderPopupOrTransientWindow(focusOwner);
        }

        private bool IsFocusUnderBlockingOverlay(Control? c)
        {
            if (c == null)
                return false;

            if (_quickSearchOpen && _quickSearchOverlay != null && IsInstanceValid(_quickSearchOverlay) &&
                _quickSearchOverlay.IsAncestorOf(c))
                return true;

            var viewport = GetViewport();
            return ModSettingsModalHost.IsFocusInsideTopModal(viewport, c) ||
                   RitsuBlockingOverlayRegistry.IsFocusUnderActiveBlockingOverlay(c);
        }

        private static bool IsBlockedFocusInput(InputEvent @event)
        {
            if (@event.IsEcho())
                return false;

            return @event.IsActionPressed("ui_up") ||
                   @event.IsActionPressed("ui_down") ||
                   @event.IsActionPressed("ui_left") ||
                   @event.IsActionPressed("ui_right") ||
                   @event.IsActionPressed("ui_accept") ||
                   @event.IsActionPressed("ui_cancel") ||
                   @event.IsActionPressed(MegaInput.left) ||
                   @event.IsActionPressed(MegaInput.right) ||
                   @event.IsActionPressed(MegaInput.select) ||
                   @event.IsActionPressed(Sts2InputCompat.ConfirmAction) ||
                   @event.IsActionPressed(MegaInput.cancel) ||
                   @event.IsActionPressed(MegaInput.pauseAndBack) ||
                   @event.IsActionPressed(PaneSidebarHotkey) ||
                   @event.IsActionPressed(PaneContentHotkey);
        }
    }
}
