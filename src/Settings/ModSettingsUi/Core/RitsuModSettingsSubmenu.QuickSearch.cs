using System.Diagnostics;
using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Ui.Overlay;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Ui.Toast;
using STS2RitsuLib.Ui.Windows;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Settings
{
    public partial class RitsuModSettingsSubmenu
    {
        private const ulong QuickSearchDoubleShiftIntervalMsec = 420;
        private const int QuickSearchResultLimit = 40;
        private readonly List<QuickSearchResultRow> _quickSearchRowPool = [];
        private ColorRect? _quickSearchBackdrop;
        private ModSettingsMiniButton? _quickSearchButton;
        private CancellationTokenSource? _quickSearchCancellation;
        private LineEdit? _quickSearchEdit;
        private Label? _quickSearchHintLabel;
        private IReadOnlyList<ModSettingsSearchResult> _quickSearchIndex = [];
        private ulong _quickSearchLastShiftTapMsec;
        private bool _quickSearchOpen;

        private Control? _quickSearchOverlay;
        private Control? _quickSearchPreviousFocus;
        private int _quickSearchRefreshEpoch;
        private IReadOnlyList<ModSettingsSearchResult> _quickSearchResults = [];
        private VBoxContainer? _quickSearchResultsHost;
        private ScrollContainer? _quickSearchScroll;
        private int _quickSearchSelectedIndex = -1;
        private ModSettingsLocation? _quickSearchSelectedLocation;
        private Label? _quickSearchStatusLabel;
        private RitsuFloatingWindow? _quickSearchWindow;

        private bool TryHandleQuickSearchInput(InputEvent inputEvent)
        {
            if (_quickSearchOpen)
                return TryHandleOpenQuickSearchInput(inputEvent);
            if (!Visible || !IsInsideTree() || !ActiveScreenContext.Instance.IsCurrent(this))
                return false;

            if (inputEvent is InputEventMouseButton { Pressed: true })
            {
                _quickSearchLastShiftTapMsec = 0;
                return false;
            }

            if (inputEvent is not InputEventKey { Pressed: true } keyEvent || keyEvent.IsEcho())
                return false;

            if (IsQuickSearchFindShortcut(keyEvent) && !IsFocusNavigationBlocked() &&
                !IsQuickSearchShortcutClaimedByFocusedControl())
            {
                _quickSearchLastShiftTapMsec = 0;
                OpenQuickSearch();
                return true;
            }

            if (!IsBareShiftPress(keyEvent) || IsFocusNavigationBlocked() ||
                IsQuickSearchShortcutClaimedByFocusedControl())
            {
                _quickSearchLastShiftTapMsec = 0;
                return false;
            }

            var now = Time.GetTicksMsec();
            if (_quickSearchLastShiftTapMsec == 0 ||
                now - _quickSearchLastShiftTapMsec > QuickSearchDoubleShiftIntervalMsec)
            {
                _quickSearchLastShiftTapMsec = now;
                return false;
            }

            _quickSearchLastShiftTapMsec = 0;
            OpenQuickSearch();
            return true;
        }

        private bool TryHandleOpenQuickSearchInput(InputEvent inputEvent)
        {
            if (_quickSearchEdit != null && IsInstanceValid(_quickSearchEdit) && _quickSearchEdit.HasImeText())
                return false;

            var selectionDelta = inputEvent.IsActionPressed("ui_up", true) ||
                                 inputEvent.IsActionPressed(MegaInput.up, true)
                ? -1
                : inputEvent.IsActionPressed("ui_down", true) ||
                  inputEvent.IsActionPressed(MegaInput.down, true)
                    ? 1
                    : 0;
            if (selectionDelta != 0)
            {
                MoveQuickSearchSelection(selectionDelta);
                return true;
            }

            if (inputEvent.IsEcho())
                return false;
            if (IsQuickSearchCancelInput(inputEvent))
            {
                CloseQuickSearch(true);
                return true;
            }

            if (IsQuickSearchAcceptInput(inputEvent))
            {
                OpenSelectedQuickSearchResult();
                return true;
            }

            return false;
        }

        private void OpenQuickSearch()
        {
            EnsureQuickSearchOverlay();
            if (_quickSearchOverlay == null || _quickSearchWindow == null || _quickSearchEdit == null)
                return;

            _quickSearchPreviousFocus = GetViewport()?.GuiGetFocusOwner();
            _quickSearchIndex = ModSettingsSearchIndex.BuildVisible();
            _quickSearchOpen = true;
            _quickSearchSelectedLocation = null;
            _quickSearchEdit.Text = string.Empty;
            ApplyQuickSearchThemeIfOpen();
            RefreshQuickSearchResults();
            _quickSearchWindow.Show();
            _quickSearchOverlay.Show();
            Callable.From(() =>
            {
                if (!_quickSearchOpen || !IsInstanceValid(_quickSearchEdit) || !_quickSearchEdit.IsVisibleInTree())
                    return;
                _quickSearchEdit.GrabFocus();
            }).CallDeferred();
        }

        private void CloseQuickSearch(bool restoreFocus)
        {
            _quickSearchLastShiftTapMsec = 0;
            _quickSearchRefreshEpoch++;
            CancelQuickSearch();
            if (!_quickSearchOpen)
                return;

            _quickSearchOpen = false;
            _quickSearchOverlay?.Hide();
            _quickSearchWindow?.Hide();
            if (restoreFocus)
                RestoreQuickSearchFocus();
            else
                _quickSearchPreviousFocus = null;
        }

        private void ResetQuickSearchOverlay()
        {
            CloseQuickSearch(false);
            if (IsInstanceValid(_quickSearchOverlay))
                _quickSearchOverlay.QueueFree();
            _quickSearchOverlay = null;
            _quickSearchBackdrop = null;
            _quickSearchWindow = null;
            _quickSearchEdit = null;
            _quickSearchHintLabel = null;
            _quickSearchResultsHost = null;
            _quickSearchScroll = null;
            _quickSearchStatusLabel = null;
            _quickSearchIndex = [];
            _quickSearchResults = [];
            _quickSearchRowPool.Clear();
            _quickSearchSelectedIndex = -1;
            _quickSearchSelectedLocation = null;
        }

        private void ApplyQuickSearchThemeIfOpen()
        {
            if (!IsInstanceValid(_quickSearchOverlay))
                return;

            var theme = RitsuShellTheme.Current;
            if (_quickSearchBackdrop != null && IsInstanceValid(_quickSearchBackdrop))
                _quickSearchBackdrop.Color = theme.Color.ModalBackdrop;
            if (_quickSearchEdit != null && IsInstanceValid(_quickSearchEdit))
                ModSettingsUiControlTheming.ApplyEntryLineEditValueFieldThemeCore(_quickSearchEdit, theme.Font.Body, 18,
                    theme);
            if (_quickSearchHintLabel != null && IsInstanceValid(_quickSearchHintLabel))
            {
                _quickSearchHintLabel.Text = ModSettingsLocalization.Get("search.hint",
                    "Ctrl+F or double-tap Shift to open · ↑/↓ to select · Enter to navigate · Esc to close");
                _quickSearchHintLabel.AddThemeFontOverride("font", theme.Font.Body);
                _quickSearchHintLabel.AddThemeFontSizeOverride("font_size", 14);
                _quickSearchHintLabel.AddThemeColorOverride("font_color", theme.Text.RichMuted);
            }

            if (_quickSearchScroll != null && IsInstanceValid(_quickSearchScroll))
                ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(_quickSearchScroll, theme);
            if (_quickSearchStatusLabel != null && IsInstanceValid(_quickSearchStatusLabel))
            {
                _quickSearchStatusLabel.AddThemeFontOverride("font", theme.Font.Body);
                _quickSearchStatusLabel.AddThemeFontSizeOverride("font_size", 16);
                _quickSearchStatusLabel.AddThemeColorOverride("font_color", theme.Text.RichMuted);
            }

            foreach (var row in _quickSearchRowPool)
                if (IsInstanceValid(row))
                    row.ApplyTheme(theme);
        }

        private void EnsureQuickSearchOverlay()
        {
            if (IsInstanceValid(_quickSearchOverlay))
                return;

            var overlay = new Control
            {
                Name = "SettingsQuickSearchOverlay",
                MouseFilter = MouseFilterEnum.Stop,
                Visible = false,
                ZIndex = 500,
            };
            overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(overlay);
            _quickSearchOverlay = overlay;

            var backdrop = new ColorRect
            {
                Color = RitsuShellTheme.Current.Color.ModalBackdrop,
                MouseFilter = MouseFilterEnum.Stop,
            };
            backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            backdrop.GuiInput += inputEvent =>
            {
                if (inputEvent is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                    CloseQuickSearch(true);
            };
            overlay.AddChild(backdrop);
            _quickSearchBackdrop = backdrop;

            var window = new RitsuFloatingWindow(new()
            {
                Title = ModSettingsLocalization.Get("search.title", "Search settings"),
                InitialSize = new(780f, 560f),
                MinimumSize = new(560f, 360f),
                MaximumSize = new(900f, 680f),
                Movable = false,
                Resizable = false,
                Closable = true,
                StartCentered = true,
                ConstrainToViewport = true,
                FitInitialSizeToContent = false,
            })
            {
                ZIndex = 1,
            };
            window.Closed += (_, _) => CloseQuickSearch(true);
            window.SetContent(CreateQuickSearchContent());
            overlay.AddChild(window);
            _quickSearchWindow = window;
        }

        private Control CreateQuickSearchContent()
        {
            var theme = RitsuShellTheme.Current;
            var content = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            content.AddThemeConstantOverride("separation", 10);

            var edit = ModSettingsUiControlTheming.CreateStyledLineEdit(
                ModSettingsLocalization.Get("search.placeholder", "Search mods, pages, sections, and settings"),
                0f,
                48f,
                18);
            edit.ClearButtonEnabled = true;
            edit.TextChanged += _ => QueueQuickSearchRefresh();
            edit.TextSubmitted += _ => OpenSelectedQuickSearchResult();
            content.AddChild(edit);
            _quickSearchEdit = edit;

            var hint = new Label
            {
                Text = ModSettingsLocalization.Get("search.hint",
                    "Ctrl+F or double-tap Shift to open · ↑/↓ to select · Enter to navigate · Esc to close"),
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            hint.AddThemeFontOverride("font", theme.Font.Body);
            hint.AddThemeFontSizeOverride("font_size", 14);
            hint.AddThemeColorOverride("font_color", theme.Text.RichMuted);
            content.AddChild(hint);
            _quickSearchHintLabel = hint;

            var scroll = new ScrollContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            };
            ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(scroll);
            content.AddChild(scroll);
            _quickSearchScroll = scroll;

            var scrollFrame = new MarginContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkBegin,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            scrollFrame.AddThemeConstantOverride("margin_right",
                ModSettingsUiControlTheming.ResolveSettingsScrollContentRightGutter(scroll));
            scroll.AddChild(scrollFrame);

            var resultsHost = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkBegin,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            resultsHost.AddThemeConstantOverride("separation", 5);
            scrollFrame.AddChild(resultsHost);
            _quickSearchResultsHost = resultsHost;

            var statusLabel = new Label
            {
                CustomMinimumSize = new(0f, 56f),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            statusLabel.AddThemeFontOverride("font", theme.Font.Body);
            statusLabel.AddThemeFontSizeOverride("font_size", 16);
            statusLabel.AddThemeColorOverride("font_color", theme.Text.RichMuted);
            resultsHost.AddChild(statusLabel);
            _quickSearchStatusLabel = statusLabel;
            return content;
        }

        private void QueueQuickSearchRefresh()
        {
            var epoch = ++_quickSearchRefreshEpoch;
            Callable.From(() =>
            {
                if (!_quickSearchOpen || epoch != _quickSearchRefreshEpoch)
                    return;
                RefreshQuickSearchResults();
            }).CallDeferred();
        }

        private void RefreshQuickSearchResults()
        {
            if (_quickSearchResultsHost == null || _quickSearchEdit == null)
                return;

            CancelQuickSearch();
            HideAllQuickSearchRows();
            _quickSearchResults = [];
            _quickSearchSelectedIndex = -1;
            var query = _quickSearchEdit.Text.Trim();
            if (query.Length == 0)
            {
                _quickSearchSelectedLocation = null;
                SetQuickSearchStatus(ModSettingsLocalization.Get("search.start",
                    "Type a setting name or description to find its destination."));
                return;
            }

            var epoch = _quickSearchRefreshEpoch;
            _quickSearchCancellation = new();
            SetQuickSearchStatus(FormatQuickSearchProgress(0, _quickSearchIndex.Count));
            ObserveBackgroundUiTask(
                RefreshQuickSearchResultsAsync(query, epoch, _quickSearchCancellation.Token),
                $"quick_search:{query}");
        }

        private async Task RefreshQuickSearchResultsAsync(
            string query,
            int epoch,
            CancellationToken cancellationToken)
        {
            const double minPublishIntervalMs = 16d;
            var lastPublish = 0L;
            await foreach (var batch in ModSettingsSearchIndex.SearchStreamAsync(
                               _quickSearchIndex,
                               query,
                               QuickSearchResultLimit,
                               cancellationToken))
            {
                if (!_quickSearchOpen || epoch != _quickSearchRefreshEpoch || cancellationToken.IsCancellationRequested)
                    break;
                if (!batch.IsComplete)
                {
                    if (lastPublish == 0L ||
                        Stopwatch.GetElapsedTime(lastPublish).TotalMilliseconds >= minPublishIntervalMs)
                    {
                        RenderQuickSearchBatch(batch);
                        lastPublish = Stopwatch.GetTimestamp();
                    }

                    await RitsuGodotAwaitSafety.AwaitProcessFrameAsync(GetTree(), this, cancellationToken);
                    continue;
                }

                RenderQuickSearchBatch(batch);
                lastPublish = Stopwatch.GetTimestamp();
            }
        }

        private void RenderQuickSearchBatch(ModSettingsSearchBatch batch)
        {
            if (_quickSearchResultsHost == null)
                return;

            _quickSearchResults = batch.Results;
            if (_quickSearchResults.Count == 0)
            {
                HideAllQuickSearchRows();
                _quickSearchSelectedIndex = -1;
                SetQuickSearchStatus(batch.IsComplete
                    ? ModSettingsLocalization.Get("search.empty", "No matching settings found.")
                    : FormatQuickSearchProgress(batch.ProcessedCount, batch.TotalCount));
                return;
            }

            var theme = RitsuShellTheme.Current;
            EnsureQuickSearchRowPool(_quickSearchResults.Count, theme);
            for (var index = 0; index < _quickSearchRowPool.Count; index++)
            {
                var row = _quickSearchRowPool[index];
                if (index < _quickSearchResults.Count)
                {
                    var result = _quickSearchResults[index];
                    row.Bind(index, result, ResolveKindBadgeText(result.Kind));
                    row.Visible = true;
                }
                else
                {
                    row.Visible = false;
                }
            }

            if (_quickSearchStatusLabel != null && IsInstanceValid(_quickSearchStatusLabel))
                _quickSearchResultsHost.MoveChild(_quickSearchStatusLabel, _quickSearchResultsHost.GetChildCount() - 1);

            var preservedIndex = FindPreservedQuickSearchSelectionIndex(_quickSearchResults);
            SetQuickSearchSelection(preservedIndex >= 0 ? preservedIndex : 0, false);

            if (!batch.IsComplete)
                SetQuickSearchStatus(FormatQuickSearchProgress(batch.ProcessedCount, batch.TotalCount));
            else if (batch.HasMore)
                SetQuickSearchStatus(ModSettingsLocalizedFormatting.Format(
                    ModSettingsLocalization.Get("search.more", "Showing the top {0} matches. More are available."),
                    QuickSearchResultLimit));
            else
                SetQuickSearchStatus(null);
        }

        private int FindPreservedQuickSearchSelectionIndex(IReadOnlyList<ModSettingsSearchResult> results)
        {
            if (_quickSearchSelectedLocation == null)
                return -1;

            for (var i = 0; i < results.Count; i++)
                if (results[i].Location == _quickSearchSelectedLocation)
                    return i;

            return -1;
        }

        private void EnsureQuickSearchRowPool(int requiredCount, RitsuShellTheme theme)
        {
            if (_quickSearchResultsHost == null)
                return;

            while (_quickSearchRowPool.Count < requiredCount)
            {
                var row = new QuickSearchResultRow(
                    OpenQuickSearchResult,
                    index => SetQuickSearchSelection(index, false));
                row.ApplyTheme(theme);
                _quickSearchResultsHost.AddChild(row);
                _quickSearchRowPool.Add(row);
            }
        }

        private void HideAllQuickSearchRows()
        {
            foreach (var row in _quickSearchRowPool)
                if (IsInstanceValid(row))
                    row.Visible = false;
        }

        private void SetQuickSearchStatus(string? text)
        {
            if (_quickSearchStatusLabel == null || !IsInstanceValid(_quickSearchStatusLabel))
                return;

            if (string.IsNullOrWhiteSpace(text))
            {
                _quickSearchStatusLabel.Visible = false;
                return;
            }

            _quickSearchStatusLabel.Text = text;
            _quickSearchStatusLabel.Visible = true;
        }

        private static string ResolveKindBadgeText(ModSettingsSearchResultKind kind)
        {
            return kind switch
            {
                ModSettingsSearchResultKind.Page => ModSettingsLocalization.Get("search.badge.page", "Page"),
                ModSettingsSearchResultKind.Section => ModSettingsLocalization.Get("search.badge.section", "Section"),
                _ => ModSettingsLocalization.Get("search.badge.entry", "Setting"),
            };
        }

        private void CancelQuickSearch()
        {
            _quickSearchCancellation?.Cancel();
            _quickSearchCancellation?.Dispose();
            _quickSearchCancellation = null;
        }

        private static string FormatQuickSearchProgress(int processedCount, int totalCount)
        {
            return ModSettingsLocalizedFormatting.Format(
                ModSettingsLocalization.Get("search.searching", "Searching… {0}/{1}"),
                processedCount,
                totalCount);
        }

        private void MoveQuickSearchSelection(int delta)
        {
            if (_quickSearchResults.Count == 0)
                return;
            var next = _quickSearchSelectedIndex < 0
                ? delta > 0 ? 0 : _quickSearchResults.Count - 1
                : Math.Clamp(_quickSearchSelectedIndex + delta, 0, _quickSearchResults.Count - 1);
            SetQuickSearchSelection(next, true);
        }

        private void SetQuickSearchSelection(int index, bool ensureVisible)
        {
            if (index < 0 || index >= _quickSearchResults.Count || index >= _quickSearchRowPool.Count)
                return;

            _quickSearchSelectedIndex = index;
            _quickSearchSelectedLocation = _quickSearchResults[index].Location;
            for (var i = 0; i < _quickSearchResults.Count && i < _quickSearchRowPool.Count; i++)
                _quickSearchRowPool[i].SetSelected(i == index);

            if (ensureVisible && IsInstanceValid(_quickSearchScroll))
                _quickSearchScroll.EnsureControlVisible(_quickSearchRowPool[index]);
        }

        private void OpenSelectedQuickSearchResult()
        {
            OpenQuickSearchResult(_quickSearchSelectedIndex);
        }

        private void OpenQuickSearchResult(int index)
        {
            if (index < 0 || index >= _quickSearchResults.Count)
                return;
            var result = _quickSearchResults[index];
            CloseQuickSearch(false);
            ObserveBackgroundUiTask(OpenQuickSearchResultAsync(result),
                $"quick_search:{result.Location.ModId}:{result.Location.PageId}");
        }

        private async Task OpenQuickSearchResultAsync(ModSettingsSearchResult result)
        {
            var openResult = await OpenToAsync(result.Location, new()
            {
                ExpandCollapsedSection = true,
                Focus = true,
                Highlight = true,
            });
            if (openResult.Success)
                return;

            RitsuLibFramework.Logger.Warn(
                $"[Settings] Quick search could not open '{result.Title}': {openResult.Message}");
            var notice = string.Equals(openResult.Code, "entry-hidden", StringComparison.OrdinalIgnoreCase)
                ? ModSettingsLocalizedFormatting.Format(
                    ModSettingsLocalization.Get("search.targetHidden",
                        "'{0}' is currently hidden by another setting or screen condition."),
                    result.Title)
                : ModSettingsLocalizedFormatting.Format(
                    ModSettingsLocalization.Get("search.targetUnavailable",
                        "Could not navigate to '{0}' right now."),
                    result.Title);
            RitsuToastService.ShowWarning(notice);
        }

        private void RestoreQuickSearchFocus()
        {
            var target = _quickSearchPreviousFocus;
            _quickSearchPreviousFocus = null;
            if (!IsInstanceValid(target) || !target.IsVisibleInTree())
                return;
            Callable.From(() =>
            {
                if (IsInstanceValid(target) && target.IsVisibleInTree())
                    target.GrabFocus();
            }).CallDeferred();
        }

        private void ApplyQuickSearchButtonPresentation()
        {
            if (!IsInstanceValid(_quickSearchButton))
                return;
            _quickSearchButton.Text = string.Empty;
            _quickSearchButton.AddThemeStyleboxOverride("normal", ModSettingsMiniButton.CreateStyle(false));
            _quickSearchButton.AddThemeStyleboxOverride("hover", ModSettingsMiniButton.CreateStyle(true));
            _quickSearchButton.AddThemeStyleboxOverride("pressed", ModSettingsMiniButton.CreatePressedStyle());
            _quickSearchButton.AddThemeStyleboxOverride("focus", ModSettingsMiniButton.CreateFocusStyle());
            _quickSearchButton.AddThemeStyleboxOverride("disabled", ModSettingsMiniButton.CreateStyle(false, true));
            _quickSearchButton.Icon = RitsuDebugToolsIcons.Get(
                RitsuDebugToolsGlyph.Search,
                18,
                RitsuShellTheme.Current.Text.LabelPrimary);
            _quickSearchButton.TooltipText =
                $"{ModSettingsLocalization.Get("search.buttonTooltip", "Search all settings")}\n" +
                ModSettingsLocalization.Get("search.buttonShortcut",
                    "Shortcut: Ctrl+F or double-tap Shift");
        }

        private bool IsQuickSearchShortcutClaimedByFocusedControl()
        {
            var owner = GetViewport()?.GuiGetFocusOwner();
            if (owner is LineEdit or TextEdit)
                return true;

            for (Node? node = owner; node != null && !ReferenceEquals(node, this); node = node.GetParent())
                if (node is IModSettingsDirectionalInputClaimant { ClaimsDirectionalInput: true })
                    return true;
            return false;
        }

        private static bool IsQuickSearchFindShortcut(InputEventKey keyEvent)
        {
            var keycode = keyEvent.Keycode != Key.None ? keyEvent.Keycode : keyEvent.PhysicalKeycode;
            return keycode == Key.F &&
                   keyEvent is { CtrlPressed: true, AltPressed: false, ShiftPressed: false, MetaPressed: false };
        }

        private static bool IsBareShiftPress(InputEventKey keyEvent)
        {
            var keycode = keyEvent.Keycode != Key.None ? keyEvent.Keycode : keyEvent.PhysicalKeycode;
            return keycode == Key.Shift &&
                   keyEvent is { CtrlPressed: false, AltPressed: false, MetaPressed: false };
        }

        private static bool IsQuickSearchCancelInput(InputEvent inputEvent)
        {
            return inputEvent is InputEventKey { Pressed: true, Keycode: Key.Escape } ||
                   inputEvent.IsActionPressed("ui_cancel") ||
                   inputEvent.IsActionPressed(MegaInput.cancel) ||
                   inputEvent.IsActionPressed(MegaInput.pauseAndBack);
        }

        private static bool IsQuickSearchAcceptInput(InputEvent inputEvent)
        {
            return inputEvent is InputEventKey { Pressed: true, Keycode: Key.Enter or Key.KpEnter } ||
                   inputEvent.IsActionPressed("ui_accept") ||
                   inputEvent.IsActionPressed(MegaInput.select) ||
                   inputEvent.IsActionPressed(Sts2InputCompat.ConfirmAction);
        }

        private sealed partial class QuickSearchResultRow : Button
        {
            private readonly Label _badgeLabel;
            private readonly PanelContainer _badgePill;
            private readonly Label _pathLabel;
            private readonly Label _titleLabel;
            private int _boundIndex = -1;
            private bool _selected;

            public QuickSearchResultRow(Action<int> onActivated, Action<int> onHovered)
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill;
                CustomMinimumSize = new(0f, 60f);
                FocusMode = FocusModeEnum.None;
                MouseDefaultCursorShape = CursorShape.PointingHand;

                var margin = new MarginContainer
                {
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                margin.AddThemeConstantOverride("margin_left", 12);
                margin.AddThemeConstantOverride("margin_right", 12);
                margin.AddThemeConstantOverride("margin_top", 6);
                margin.AddThemeConstantOverride("margin_bottom", 6);
                AddChild(margin);

                var stack = new VBoxContainer
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    SizeFlagsVertical = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore,
                    Alignment = BoxContainer.AlignmentMode.Center,
                };
                stack.AddThemeConstantOverride("separation", 2);
                margin.AddChild(stack);

                var topRow = new HBoxContainer
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore,
                    Alignment = BoxContainer.AlignmentMode.Center,
                };
                topRow.AddThemeConstantOverride("separation", 8);
                stack.AddChild(topRow);

                _badgePill = new()
                {
                    MouseFilter = MouseFilterEnum.Ignore,
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                };
                _badgeLabel = new()
                {
                    MouseFilter = MouseFilterEnum.Ignore,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                _badgePill.AddChild(_badgeLabel);
                topRow.AddChild(_badgePill);

                _titleLabel = new()
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore,
                    AutowrapMode = TextServer.AutowrapMode.Off,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                topRow.AddChild(_titleLabel);

                _pathLabel = new()
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore,
                    AutowrapMode = TextServer.AutowrapMode.Off,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                stack.AddChild(_pathLabel);

                Pressed += () =>
                {
                    if (_boundIndex >= 0)
                        onActivated(_boundIndex);
                };
                MouseEntered += () =>
                {
                    if (_boundIndex >= 0)
                        onHovered(_boundIndex);
                };
            }

            public QuickSearchResultRow()
            {
                _badgeLabel = null!;
                _badgePill = null!;
                _pathLabel = null!;
                _titleLabel = null!;
            }

            internal void Bind(int index, ModSettingsSearchResult result, string badgeText)
            {
                _boundIndex = index;
                _badgeLabel.Text = badgeText;
                _titleLabel.Text = result.Title;
                _pathLabel.Text = result.Path;
                _pathLabel.Visible = !string.IsNullOrWhiteSpace(result.Path);
                TooltipText = string.IsNullOrWhiteSpace(result.Path)
                    ? result.Title
                    : $"{result.Title}\n{result.Path}";
            }

            internal void SetSelected(bool selected)
            {
                if (_selected == selected)
                    return;
                _selected = selected;
                ApplySelectionChrome(RitsuShellTheme.Current);
            }

            internal void ApplyTheme(RitsuShellTheme theme)
            {
                _badgePill.AddThemeStyleboxOverride("panel", RitsuShellStyleCache.GetOrBuild(
                    theme,
                    "quickSearch.badgePill",
                    static t => new()
                    {
                        BgColor = t.Surface.Inset.Bg,
                        BorderColor = t.Surface.Inset.Border,
                        BorderWidthLeft = 1,
                        BorderWidthTop = 1,
                        BorderWidthRight = 1,
                        BorderWidthBottom = 1,
                        CornerRadiusTopLeft = t.State.PillRadius,
                        CornerRadiusTopRight = t.State.PillRadius,
                        CornerRadiusBottomRight = t.State.PillRadius,
                        CornerRadiusBottomLeft = t.State.PillRadius,
                        ContentMarginLeft = 7,
                        ContentMarginTop = 1,
                        ContentMarginRight = 7,
                        ContentMarginBottom = 1,
                    }));

                _badgeLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                _badgeLabel.AddThemeFontSizeOverride("font_size", 12);
                _badgeLabel.AddThemeColorOverride("font_color", theme.Text.RichSecondary);

                _titleLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                _titleLabel.AddThemeFontSizeOverride("font_size", 17);

                _pathLabel.AddThemeFontOverride("font", theme.Font.Body);
                _pathLabel.AddThemeFontSizeOverride("font_size", 13);
                _pathLabel.AddThemeColorOverride("font_color", theme.Text.RichMuted);

                ApplySelectionChrome(theme);
            }

            private void ApplySelectionChrome(RitsuShellTheme theme)
            {
                BeginBulkThemeOverride();
                try
                {
                    AddThemeStyleboxOverride("normal",
                        ModSettingsSidebarButton.CreateStyle(theme, _selected, false,
                            ModSettingsSidebarItemKind.Utility));
                    AddThemeStyleboxOverride("hover",
                        ModSettingsSidebarButton.CreateStyle(theme, _selected, true,
                            ModSettingsSidebarItemKind.Utility));
                    AddThemeStyleboxOverride("pressed",
                        ModSettingsSidebarButton.CreateStyle(theme, true, true, ModSettingsSidebarItemKind.Utility));
                    AddThemeStyleboxOverride("focus",
                        RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme, theme.State.ControlRadius));
                    AddThemeStyleboxOverride("disabled",
                        ModSettingsUiControlTheming.GetDisabledSurfaceStyle(theme));
                }
                finally
                {
                    EndBulkThemeOverride();
                }

                _titleLabel.AddThemeColorOverride("font_color",
                    _selected ? theme.Text.HoverHighlight : theme.Text.LabelPrimary);
            }
        }
    }
}
