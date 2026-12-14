using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using STS2RitsuLib.Platform;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;
using Array = System.Array;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">A virtualized dropdown editor for choosing among labeled values.</para>
    ///     <para xml:lang="zh-CN">用于从带标签值中选择一项的虚拟化下拉编辑器。</para>
    /// </summary>
    /// <typeparam name="TValue">
    ///     <para xml:lang="en">The option value type stored by the editor.</para>
    ///     <para xml:lang="zh-CN">编辑器所存储选项值的类型。</para>
    /// </typeparam>
    public sealed partial class ModSettingsDropdownChoiceControl<TValue> : HBoxContainer,
        IModSettingsTransientPopupOwner, IModSettingsDirectionalInputClaimant
    {
        private const float DropListMinWidth = 200f;
        private const float RowHeight = 38f;
        private const int DropdownVirtualOverscanRows = 2;
        private const float DropdownViewportEdgeMargin = 16f;
        private const int SearchFilterThreshold = 10;
        private const int MaxMeasuredOptions = 120;
        private const ulong TypeAheadResetMs = 900UL;

        private readonly Action<TValue>? _onChanged;
        private readonly List<ModSettingsMiniButton> _rowButtons = [];
        private readonly List<ModSettingsMiniButton> _virtualRowPool = [];
        private int _activePoolCount;
        private Control? _backdrop;
        private float _cachedDropdownBodyH;
        private int _dataVersion;
        private VBoxContainer? _dropColumn;
        private bool _dropOpen;
        private PanelContainer? _dropPanel;
        private ScrollContainer? _dropScroll;
        private float _dropdownListSeparation;
        private float _dropdownPanelMinWidth;
        private float _dropdownRowStride;
        private bool _dropdownScrollWired;
        private float _dropdownUniformRowLayoutWidth;
        private Label? _emptyMatchLabel;
        private ModSettingsGamepadCompatibleButton? _faceButton;
        private int[] _filteredOptionIndices = [];
        private bool _hasFaceThemeMinSize;
        private bool _hasThemeMinSize;
        private int _lastSyncAnchor = -1;
        private int _lastSyncDataVersion = -1;
        private bool _lastSyncScrollbarVisible;
        private int _lastSyncSelectedIndex = -1;
        private long _lastSyncThemeVersion = -1;
        private int _lastSyncUsableWidthBucket = -1;
        private Vector2 _lastFaceThemeMinSize;
        private Vector2 _lastThemeMinSize;
        private Action? _opening;
        private (TValue Value, string Label)[] _optionsWithValues = [];
        private LineEdit? _searchBox;
        private int _selectedIndex;
        private int[] _slotOptionIndex = [];
        private bool _suppressCallbacks;
        private string _typeAheadBuffer = string.Empty;
        private ulong _typeAheadLastTickMs;
        private Control? _virtualContent;

        /// <summary>
        ///     <para xml:lang="en">Creates a dropdown from labeled values and an initial selection.</para>
        ///     <para xml:lang="zh-CN">根据带标签选项和初始选中值创建下拉选项编辑器。</para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">The labeled values available to the editor.</para>
        ///     <para xml:lang="zh-CN">编辑器可用的带标签选项列表。</para>
        /// </param>
        /// <param name="currentValue">
        ///     <para xml:lang="en">The initial value; the first option is used when no value matches.</para>
        ///     <para xml:lang="zh-CN">初始选中值；没有匹配项时默认选择第一项。</para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">The callback invoked after the user chooses a value.</para>
        ///     <para xml:lang="zh-CN">用户选择某项后调用的回调。</para>
        /// </param>
        public ModSettingsDropdownChoiceControl(
            IReadOnlyList<(TValue Value, string Label)> options,
            TValue currentValue,
            Action<TValue> onChanged)
        {
            _optionsWithValues = [.. options];
            _onChanged = onChanged;

            SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            MouseFilter = MouseFilterEnum.Ignore;

            _selectedIndex = 0;
            for (var i = 0; i < _optionsWithValues.Length; i++)
                if (EqualityComparer<TValue>.Default.Equals(_optionsWithValues[i].Value, currentValue))
                {
                    _selectedIndex = i;
                    break;
                }

            var face = new ModSettingsGamepadCompatibleButton
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                FocusMode = FocusModeEnum.All,
                MouseFilter = MouseFilterEnum.Stop,
                ClipText = true,
                Flat = false,
                Disabled = _optionsWithValues.Length == 0,
                Alignment = HorizontalAlignment.Left,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            face.Pressed += OnFacePressed;
            AddChild(face);
            _faceButton = face;

            RebuildFilteredIndices(string.Empty);
            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
            RefreshFaceLabel();
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured dropdown for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的下拉控件。</para>
        /// </summary>
        public ModSettingsDropdownChoiceControl()
        {
        }

        bool IModSettingsDirectionalInputClaimant.ClaimsDirectionalInput => _dropOpen;

        void IModSettingsTransientPopupOwner.ForceCloseTransientUi()
        {
            CloseDropdown();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Occurs immediately before the dropdown opens so subscribers can populate or replace options on demand
        ///         via <see cref="SetOptions" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">在下拉列表展开前立即触发，订阅方可通过 <see cref="SetOptions" /> 按需填充或替换选项。</para>
        /// </summary>
        public event Action? Opening
        {
            add
            {
                _opening += value;
                SyncFaceAvailability();
            }
            remove
            {
                _opening -= value;
                SyncFaceAvailability();
            }
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            ApplyFaceDropdownChrome();
            RefreshFaceLabel();
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            if (_dropOpen)
                CloseDropdown();
            base._ExitTree();
        }

        /// <inheritdoc />
        public override void _Notification(int what)
        {
            base._Notification(what);
            if (what != NotificationThemeChanged)
                return;

            ApplyTheme(RitsuShellTheme.Current);
        }

        /// <inheritdoc />
        public override void _Input(InputEvent @event)
        {
            if (_dropOpen && !@event.IsEcho())
            {
                if (@event.IsActionPressed(MegaInput.cancel) || @event.IsActionPressed(MegaInput.pauseAndBack))
                {
                    CloseDropdown();
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                if (@event.IsActionPressed("ui_up"))
                {
                    HandleDropdownVerticalNavigation(-1);
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                if (@event.IsActionPressed("ui_down"))
                {
                    HandleDropdownVerticalNavigation(1);
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                if (@event is InputEventKey { Pressed: true } keyEvent)
                {
                    var searchFocused = _searchBox != null && IsInstanceValid(_searchBox) && _searchBox.HasFocus();
                    if (!searchFocused && TryHandleDropdownShortcutKey(keyEvent))
                    {
                        GetViewport()?.SetInputAsHandled();
                        return;
                    }
                }
            }

            base._Input(@event);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Selects a matching option without opening the dropdown or invoking the change callback;
        ///         unmatched values leave the selection unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">选择匹配的选项，不展开下拉列表也不调用变更回调；若没有匹配项，则保持当前选择不变。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The value to select.</para>
        ///     <para xml:lang="zh-CN">要选择的值。</para>
        /// </param>
        public void SetValue(TValue value)
        {
            if (_optionsWithValues.Length == 0 || _faceButton == null)
                return;

            var idx = Array.FindIndex(_optionsWithValues,
                option => EqualityComparer<TValue>.Default.Equals(option.Value, value));
            if (idx < 0)
                return;

            _suppressCallbacks = true;
            try
            {
                _selectedIndex = idx;
                RefreshFaceLabel();
                // Keep the dropdown-only refresh grouped without returning from inside the try/finally.
                // ReSharper disable once InvertIf
                if (_dropOpen)
                {
                    SyncVirtualDropdownRows(force: true);
                    WireRowFocusNeighbors();
                }
            }
            finally
            {
                _suppressCallbacks = false;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces all available options and selects the matching value, or the first option when no value
        ///         matches, without invoking the change callback.
        ///     </para>
        ///     <para xml:lang="zh-CN">替换全部可用选项，并在不调用变更回调的情况下选择匹配值；若没有匹配项，则选择第一项。</para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">The replacement labeled values.</para>
        ///     <para xml:lang="zh-CN">用于替换的带标签选项列表。</para>
        /// </param>
        /// <param name="selectedValue">
        ///     <para xml:lang="en">The value to select after replacement.</para>
        ///     <para xml:lang="zh-CN">替换后要选中的值。</para>
        /// </param>
        public void SetOptions(IReadOnlyList<(TValue Value, string Label)> options, TValue selectedValue)
        {
            _optionsWithValues = [.. options];
            _selectedIndex = 0;
            for (var i = 0; i < _optionsWithValues.Length; i++)
                if (EqualityComparer<TValue>.Default.Equals(_optionsWithValues[i].Value, selectedValue))
                {
                    _selectedIndex = i;
                    break;
                }

            _dataVersion++;
            if (_searchBox != null && IsInstanceValid(_searchBox))
            {
                var showSearch = _optionsWithValues.Length >= SearchFilterThreshold;
                _searchBox.Visible = showSearch;
                if (!showSearch)
                    _searchBox.Text = string.Empty;
            }

            RebuildFilteredIndices(_searchBox is { Visible: true } ? _searchBox.Text : string.Empty);
            SyncFaceAvailability();
            RefreshFaceLabel();
            if (!_dropOpen)
                return;

            RebuildListRows();
            SyncVirtualDropdownRows(force: true);
            LayoutDropdownInViewport();
            WireRowFocusNeighbors();
            Callable.From(GrabSelectedRowFocus).CallDeferred();
        }

        private void OnFacePressed()
        {
            if (_faceButton == null)
                return;

            if (_dropOpen)
            {
                CloseDropdown();
                return;
            }

            _opening?.Invoke();
            if (_faceButton.Disabled || _optionsWithValues.Length == 0)
                return;

            OpenDropdown();
        }

        private void SyncFaceAvailability()
        {
            if (_faceButton != null)
                _faceButton.Disabled = _optionsWithValues.Length == 0 && _opening == null;
        }

        private void BuildDropdownShell()
        {
            _backdrop = new()
            {
                Name = "ChoiceDropdownBackdrop",
                Visible = false,
                MouseFilter = MouseFilterEnum.Stop,
                TopLevel = true,
                ZIndex = 880,
            };
            _backdrop.SetAnchorsPreset(LayoutPreset.TopLeft);
            _backdrop.GuiInput += OnBackdropGuiInput;
            AddChild(_backdrop);

            _dropPanel = new()
            {
                Name = "ChoiceDropdownPanel",
                Visible = false,
                MouseFilter = MouseFilterEnum.Stop,
                ClipContents = true,
                TopLevel = true,
                ZIndex = 881,
            };
            _dropPanel.AddThemeStyleboxOverride("panel", RitsuShellChromeStyles.CreateListShellStyle());
            AddChild(_dropPanel);

            _dropColumn = new()
            {
                Name = "ChoiceDropdownColumn",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _dropColumn.AddThemeConstantOverride("separation", 6);
            _dropPanel.AddChild(_dropColumn);

            _searchBox = new()
            {
                Name = "ChoiceDropdownSearch",
                Visible = false,
                ClearButtonEnabled = true,
                PlaceholderText = RitsuModuleLocalization.Get("choice.dropdown.searchPlaceholder", "Filter options..."),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new(0f, 34f),
            };
            _searchBox.TextChanged += OnSearchFilterChanged;
            _searchBox.TextSubmitted += OnSearchFilterSubmitted;
            _dropColumn.AddChild(_searchBox);

            _emptyMatchLabel = new()
            {
                Name = "ChoiceDropdownEmpty",
                Visible = false,
                Text = RitsuModuleLocalization.Get("choice.dropdown.noMatches", "No matching options."),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                CustomMinimumSize = new(0f, RowHeight),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _dropColumn.AddChild(_emptyMatchLabel);

            _dropScroll = new()
            {
                Name = "ChoiceDropdownScroll",
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                // Dropdown width should follow content, not the viewport.
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Stop,
                ClipContents = true,
            };
            _dropColumn.AddChild(_dropScroll);

            _virtualContent = new()
            {
                Name = "ChoiceDropdownVirtualContent",
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                ClipContents = true,
            };
            _dropScroll.AddChild(_virtualContent);
            ApplyPopupTheme(RitsuShellTheme.Current);
        }

        private void OnBackdropGuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton
                {
                    Pressed: true,
                    ButtonIndex: MouseButton.Left or MouseButton.Right or MouseButton.Middle
                    or MouseButton.WheelUp or MouseButton.WheelDown,
                })
            {
                CloseDropdown();
                GetViewport()?.SetInputAsHandled();
            }
        }

        private void OpenDropdown()
        {
            if (_optionsWithValues.Length == 0)
                return;

            EnsureDropdownShell();
            if (_dropPanel == null || _virtualContent == null || _backdrop == null)
                return;

            _typeAheadBuffer = string.Empty;
            if (_searchBox != null)
            {
                _searchBox.Visible = _optionsWithValues.Length >= SearchFilterThreshold;
                _searchBox.Text = string.Empty;
            }

            RebuildFilteredIndices(string.Empty);
            ApplyPopupTheme(RitsuShellTheme.Current);
            RebuildListRows();
            if (_activePoolCount == 0 || _dropScroll == null)
                return;

            TryWireDropdownScroll();
            _dropOpen = true;
            ApplyFaceButtonStyle(RitsuShellTheme.Current);
            RefreshFaceLabel();
            SetProcessInput(true);
            SyncVirtualDropdownRows(force: true);
            LayoutDropdownInViewport();
            _backdrop.Visible = true;
            _dropPanel.Visible = true;
            WireRowFocusNeighbors();
            Callable.From(GrabSelectedRowFocus).CallDeferred();
            Callable.From(TryFinalizeDropdownLayoutAfterScrollResolved).CallDeferred();
        }

        private void EnsureDropdownShell()
        {
            if (_backdrop != null && IsInstanceValid(_backdrop) &&
                _dropPanel != null && IsInstanceValid(_dropPanel) &&
                _dropColumn != null && IsInstanceValid(_dropColumn) &&
                _dropScroll != null && IsInstanceValid(_dropScroll) &&
                _virtualContent != null && IsInstanceValid(_virtualContent))
                return;

            BuildDropdownShell();
        }

        private void CloseDropdown()
        {
            if (!_dropOpen)
                return;

            _dropOpen = false;
            _typeAheadBuffer = string.Empty;
            SetProcessInput(false);
            TryUnwireDropdownScroll();
            if (_faceButton != null && IsInstanceValid(_faceButton))
            {
                _faceButton.FocusNeighborBottom = null;
                ApplyFaceButtonStyle(RitsuShellTheme.Current);
                RefreshFaceLabel();
            }

            if (_backdrop != null)
                _backdrop.Visible = false;
            if (_dropPanel != null)
                _dropPanel.Visible = false;

            if (_faceButton != null && IsInstanceValid(_faceButton) && _faceButton.IsVisibleInTree())
                _faceButton.GrabFocus();
        }

        private void RebuildListRows()
        {
            if (_virtualContent == null || _dropScroll == null)
                return;

            _rowButtons.Clear();
            InvalidateSyncCache();
            _dropdownListSeparation =
                RitsuShellThemeLayoutResolver.ResolveInt("components.dropdown.layout.listSeparation", 8);
            _dropdownRowStride = RowHeight + _dropdownListSeparation;

            var vr = GetViewport().GetVisibleRect();
            var shell = GetDropdownListShellHorizontalInset();
            var faceOuter = ComputeDropdownOuterMinWidthProvisional();

            var n = _filteredOptionIndices.Length;
            if (_emptyMatchLabel != null)
                _emptyMatchLabel.Visible = n == 0;
            _dropScroll.Visible = n > 0;
            var totalContentH = GetTotalDropdownVirtualContentHeight(n);
            _cachedDropdownBodyH =
                Mathf.Min(totalContentH, EstimateMaxDropdownViewportListHeight(vr));

            if (n == 0)
            {
                var keepWidth = Mathf.Max(faceOuter, _dropdownPanelMinWidth);
                _dropdownUniformRowLayoutWidth = 0f;
                _dropdownPanelMinWidth = keepWidth;
                var shelfEmpty = GetDropdownInnerScrollMinWidth(_dropdownPanelMinWidth);
                _virtualContent.CustomMinimumSize = new(shelfEmpty, Mathf.Max(totalContentH, RowHeight));
                _activePoolCount = 0;
                _slotOptionIndex = [];
                HideExtraVirtualRows(0);
                if (_dropPanel != null)
                    _dropPanel.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                        "components.dropdown.layout.panel.minSize",
                        new(_dropdownPanelMinWidth, 0f));

                _dropScroll!.CustomMinimumSize = new(shelfEmpty, RowHeight);
                return;
            }

            if (_dropdownUniformRowLayoutWidth <= 0f || _searchBox is not { Visible: true } ||
                string.IsNullOrEmpty(_searchBox.Text))
                _dropdownUniformRowLayoutWidth =
                    ComputeUniformDropdownListRowLayoutWidth(vr, _optionsWithValues.Length);

            _dropdownPanelMinWidth = Mathf.Max(faceOuter, _dropdownUniformRowLayoutWidth + shell);
            var shelfW = GetDropdownInnerScrollMinWidth(_dropdownPanelMinWidth);
            if (_dropdownUniformRowLayoutWidth > shelfW + 0.5f)
            {
                _dropdownPanelMinWidth = _dropdownUniformRowLayoutWidth + shell;
                shelfW = GetDropdownInnerScrollMinWidth(_dropdownPanelMinWidth);
            }

            _virtualContent.CustomMinimumSize = new(shelfW, Mathf.Max(totalContentH, RowHeight));

            var poolSlots = Mathf.Min(n,
                Mathf.Max(
                    DropdownVirtualOverscanRows * 2 + 1,
                    Mathf.CeilToInt(_cachedDropdownBodyH / Mathf.Max(_dropdownRowStride, 0.001f))
                    + 1 + DropdownVirtualOverscanRows * 2));

            EnsureVirtualDropdownRows(poolSlots);
            _slotOptionIndex = new int[_virtualRowPool.Count];
            Array.Fill(_slotOptionIndex, -1);

            ApplyDropdownScrollViewportSizing(_cachedDropdownBodyH);

            if (_dropPanel != null)
                _dropPanel.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.dropdown.layout.panel.minSize",
                    new(_dropdownPanelMinWidth, 0f));

            _activePoolCount = poolSlots;

            HideExtraVirtualRows(poolSlots);
            var selectedFiltered = FindFilteredIndexForOption(_selectedIndex);
            ScrollDropdownContentToShowFilteredIndex(selectedFiltered >= 0 ? selectedFiltered : 0);
        }

        private float ComputeDropdownOuterMinWidthProvisional()
        {
            return _faceButton == null
                ? DropListMinWidth
                : Mathf.Max(Mathf.Max(DropListMinWidth, _faceButton.Size.X), _faceButton.CustomMinimumSize.X);
        }

        private float GetDropdownListShellHorizontalInset()
        {
            if (_dropPanel?.GetThemeStylebox("panel") is StyleBoxFlat sb)
                return sb.ContentMarginLeft + sb.ContentMarginRight;

            var pad = RitsuShellThemeLayoutResolver.ResolveEdges("components.listShell.layout.padding", 12);
            return pad.Left + pad.Right;
        }

        private float GetDropdownInnerScrollMinWidth(float outerMinWidth)
        {
            var inset = GetDropdownListShellHorizontalInset();
            return Mathf.Max(1f, outerMinWidth - inset);
        }

        private void ApplyDropdownOuterWidthFromViewport(Rect2 vr)
        {
            if (_faceButton == null || _dropPanel == null || _dropScroll == null || _virtualContent == null)
                return;

            var gr = _faceButton.GetGlobalRect();
            var faceW = gr.Size.X > 2f ? gr.Size.X : Mathf.Max(_faceButton.Size.X, _faceButton.CustomMinimumSize.X);
            var maxOuter = Mathf.Max(DropListMinWidth, vr.Size.X - DropdownViewportEdgeMargin * 2f);
            var faceBased = Mathf.Clamp(Mathf.Max(DropListMinWidth, faceW), DropListMinWidth, maxOuter);
            var newOuter = Mathf.Min(maxOuter, Mathf.Max(faceBased, _dropdownPanelMinWidth));

            if (Mathf.IsEqualApprox(newOuter, _dropdownPanelMinWidth))
                return;

            _dropdownPanelMinWidth = newOuter;
            var shelf = GetDropdownInnerScrollMinWidth(newOuter);
            var hContent = _virtualContent.CustomMinimumSize.Y;
            _virtualContent.CustomMinimumSize = new(shelf, hContent);
            _dropScroll.CustomMinimumSize = new(shelf, _dropScroll.CustomMinimumSize.Y);
            _dropPanel.CustomMinimumSize = new(newOuter, 0f);
            if (_dropOpen)
                SyncVirtualDropdownRows();
        }

        private void SyncDropdownVirtualContentWidthToShelf()
        {
            if (_virtualContent == null)
                return;

            var shelfW = GetDropdownInnerScrollMinWidth(_dropdownPanelMinWidth);
            _virtualContent.CustomMinimumSize = new(shelfW, _virtualContent.CustomMinimumSize.Y);
        }

        private float GetDropdownRowHorizontalChromeWidth()
        {
            var pad = RitsuShellThemeLayoutResolver.ResolveEdges("components.stepper.layout.padding", 10);
            var border = RitsuShellThemeLayoutResolver.ResolveEdges("components.stepper.layout.borderWidth", 1);
            return pad.Left + pad.Right + border.Left + border.Right;
        }

        private static float MeasureDropdownLabelDrawableWidth(string label, Font? font, int fontSize,
            float horizontalChrome)
        {
            if (string.IsNullOrEmpty(label))
                return horizontalChrome;

            if (font is null)
                return horizontalChrome + label.Length * 8f;

            return horizontalChrome + font.GetStringSize(label, HorizontalAlignment.Left, -1f, fontSize).X;
        }

        private float ComputeMaxDropdownOptionDrawableWidth(int optionCount)
        {
            if (optionCount <= 0)
                return DropListMinWidth;

            var font = RitsuShellTheme.Current.Font.Body;
            var fontSize = RitsuShellTheme.Current.Metric.FontSize.PopupRow;
            var checkPrefixWidth = font != null
                ? font.GetStringSize("\u2713 ", HorizontalAlignment.Left, -1f, fontSize).X
                : 18f;
            var chrome = GetDropdownRowHorizontalChromeWidth() + checkPrefixWidth;
            var maxW = 0f;
            if (optionCount <= MaxMeasuredOptions)
            {
                for (var i = 0; i < optionCount; i++)
                {
                    var label = _optionsWithValues[i].Label ?? string.Empty;
                    maxW = Mathf.Max(maxW, MeasureDropdownLabelDrawableWidth(label, font, fontSize, chrome));
                }
            }
            else
            {
                var sampled = new HashSet<int>();
                if (_selectedIndex >= 0 && _selectedIndex < optionCount)
                    sampled.Add(_selectedIndex);
                for (var i = 0; i < Math.Min(40, optionCount); i++)
                    sampled.Add(i);
                for (var i = Math.Max(0, optionCount - 20); i < optionCount; i++)
                    sampled.Add(i);

                var byLength = Enumerable.Range(0, optionCount)
                    .OrderByDescending(i => (_optionsWithValues[i].Label ?? string.Empty).Length)
                    .Take(60);
                foreach (var idx in byLength)
                    sampled.Add(idx);

                maxW = sampled
                    .Select(i =>
                        MeasureDropdownLabelDrawableWidth(_optionsWithValues[i].Label ?? string.Empty, font, fontSize,
                            chrome))
                    .Prepend(maxW)
                    .Max();
            }

            return Mathf.Max(maxW, DropListMinWidth);
        }

        private float ResolveDropdownListInnerMaxUniformWidth(Rect2 vr)
        {
            const float edge = DropdownViewportEdgeMargin * 2f;
            var frac = RitsuShellThemeLayoutResolver.ResolveFloat(
                "components.dropdown.layout.list.maxUniformContentWidthFraction", 0.92f);
            var shell = GetDropdownListShellHorizontalInset();
            var fromViewport = Mathf.Max(DropListMinWidth, vr.Size.X * frac - edge - shell);
            var hard = RitsuShellThemeLayoutResolver.ResolveFloat(
                "components.dropdown.layout.list.maxUniformContentWidth", 0f);
            return hard > 1f ? Mathf.Max(DropListMinWidth, Mathf.Min(fromViewport, hard)) : fromViewport;
        }

        private float ComputeUniformDropdownListRowLayoutWidth(Rect2 vr, int optionCount)
        {
            var raw = ComputeMaxDropdownOptionDrawableWidth(optionCount);
            var cap = ResolveDropdownListInnerMaxUniformWidth(vr);
            return Mathf.Max(DropListMinWidth, Mathf.Min(raw, cap));
        }

        private void TryFinalizeDropdownLayoutAfterScrollResolved()
        {
            if (!IsInstanceValid(this) || !IsInsideTree() || !_dropOpen || _dropScroll == null ||
                _virtualContent == null)
                return;

            _dropScroll.QueueSort();
            var inner = _dropScroll.Size.X;
            if (inner < 2f && _dropScroll.GetGlobalRect().Size.X > 2f)
                inner = _dropScroll.GetGlobalRect().Size.X;

            if (inner < 2f || _dropdownUniformRowLayoutWidth <= 0f)
                return;

            if (_dropdownUniformRowLayoutWidth <= inner + 0.5f)
                return;

            _dropdownUniformRowLayoutWidth = inner;
            SyncVirtualDropdownRows();
            WireRowFocusNeighbors();
        }

        private static float RowTopOffset(int rowIndex, float rowStride)
        {
            return rowIndex * rowStride;
        }

        private float GetTotalDropdownVirtualContentHeight(int optionCount)
        {
            return optionCount == 0 ? 0f : optionCount * RowHeight + (optionCount - 1) * _dropdownListSeparation;
        }

        private static float EstimateMaxDropdownViewportListHeight(Rect2 visibleRect)
        {
            const float edge = DropdownViewportEdgeMargin * 2f;
            return Mathf.Max(RowHeight, visibleRect.Size.Y * 0.5f - edge);
        }

        private static float ClampToOrderedRange(float value, float a, float b)
        {
            var min = Mathf.Min(a, b);
            var max = Mathf.Max(a, b);
            return Mathf.Clamp(value, min, max);
        }

        private void ApplyDropdownScrollViewportSizing(float bodyH)
        {
            if (_dropScroll == null)
                return;

            var h = Mathf.Max(RowHeight, bodyH);
            var shelf = GetDropdownInnerScrollMinWidth(_dropdownPanelMinWidth);
            _dropScroll.CustomMinimumSize = new(shelf, h);
            _cachedDropdownBodyH = h;
            SyncDropdownVirtualContentWidthToShelf();
        }

        private void EnsureVirtualDropdownRows(int poolSlots)
        {
            if (_virtualContent == null)
                return;

            while (_virtualRowPool.Count < poolSlots)
            {
                var slotIndex = _virtualRowPool.Count;
                var row = new ModSettingsMiniButton(string.Empty, () => OnVirtualPoolRowActivated(slotIndex),
                    autoTheme: false)
                {
                    Alignment = HorizontalAlignment.Left,
                };
                row.SetAnchorsPreset(LayoutPreset.TopLeft);
                row.FocusEntered += () => _dropScroll?.EnsureControlVisible(row);
                _virtualContent.AddChild(row);
                _virtualRowPool.Add(row);
            }
        }

        private void HideExtraVirtualRows(int firstHiddenIndex)
        {
            for (var i = firstHiddenIndex; i < _virtualRowPool.Count; i++)
            {
                var row = _virtualRowPool[i];
                row.Visible = false;
                row.FocusMode = FocusModeEnum.None;
            }
        }

        private void OnVirtualPoolRowActivated(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slotOptionIndex.Length)
                return;

            var optIndex = _slotOptionIndex[slotIndex];
            if (optIndex < 0)
                return;

            ActivateRow(optIndex);
        }

        private void TryWireDropdownScroll()
        {
            if (_dropdownScrollWired || _dropScroll == null)
                return;

            _dropScroll.GetVScrollBar().ValueChanged += OnDropdownScrollValueChanged;
            _dropdownScrollWired = true;
        }

        private void TryUnwireDropdownScroll()
        {
            if (!_dropdownScrollWired || _dropScroll == null)
                return;

            _dropScroll.GetVScrollBar().ValueChanged -= OnDropdownScrollValueChanged;
            _dropdownScrollWired = false;
        }

        private void OnDropdownScrollValueChanged(double _)
        {
            SyncVirtualDropdownRows();
        }

        private void SyncVirtualDropdownRows(bool force = false)
        {
            if (_virtualContent == null || _dropScroll == null || _activePoolCount == 0)
                return;

            var n = _filteredOptionIndices.Length;
            if (n == 0)
                return;

            var totalH = GetTotalDropdownVirtualContentHeight(n);
            var viewH = Mathf.Max(RowHeight, _cachedDropdownBodyH);
            var maxScroll = Mathf.Max(0f, totalH - viewH);
            var scrollFloat = (float)_dropScroll.ScrollVertical;
            var clampedScroll = ClampToOrderedRange(scrollFloat, 0f, maxScroll);
            if (!Mathf.IsEqualApprox(scrollFloat, clampedScroll))
                _dropScroll.ScrollVertical = (int)Mathf.Round(clampedScroll);

            var scrollY = (float)_dropScroll.ScrollVertical;

            var maxAnchor = Mathf.Max(0, n - _activePoolCount);
            var anchor = Mathf.Clamp(Mathf.FloorToInt(scrollY / Mathf.Max(_dropdownRowStride, 0.001f)), 0, maxAnchor);

            // Reserve scrollbar width (and separation) when visible; otherwise rows will extend under it and get clipped.
            var shelfW = _dropScroll.Size.X > 2f ? _dropScroll.Size.X : _dropScroll.GetGlobalRect().Size.X;
            var reserve = 0f;
            var bar = _dropScroll.GetVScrollBar();
            var barVisible = false;
            if (bar != null && IsInstanceValid(bar) && bar.Visible)
            {
                barVisible = true;
                var sep = RitsuShellThemeLayoutResolver.ResolveInt(
                    "components.dropdown.layout.scroll.scrollbarVSeparation",
                    RitsuShellThemeLayoutResolver.ResolveInt("components.scrollbar.layout.scrollbarVSeparation", 0));
                reserve = Mathf.Max(0f, bar.Size.X + sep);
            }

            var usableW = Mathf.Max(0f, shelfW - reserve);
            var usableWBucket = Mathf.RoundToInt(usableW);
            var theme = RitsuShellTheme.Current;
            if (!force &&
                anchor == _lastSyncAnchor &&
                usableWBucket == _lastSyncUsableWidthBucket &&
                barVisible == _lastSyncScrollbarVisible &&
                _selectedIndex == _lastSyncSelectedIndex &&
                _dataVersion == _lastSyncDataVersion &&
                theme.SnapshotVersion == _lastSyncThemeVersion)
                return;

            _lastSyncAnchor = anchor;
            _lastSyncUsableWidthBucket = usableWBucket;
            _lastSyncScrollbarVisible = barVisible;
            _lastSyncSelectedIndex = _selectedIndex;
            _lastSyncDataVersion = _dataVersion;
            _lastSyncThemeVersion = theme.SnapshotVersion;

            _rowButtons.Clear();

            for (var slot = 0; slot < _activePoolCount; slot++)
            {
                var filteredIndex = anchor + slot;
                if (filteredIndex >= n)
                {
                    _slotOptionIndex[slot] = -1;
                    var hidden = _virtualRowPool[slot];
                    hidden.Visible = false;
                    hidden.FocusMode = FocusModeEnum.None;
                    continue;
                }

                var optIndex = _filteredOptionIndices[filteredIndex];
                _slotOptionIndex[slot] = optIndex;
                var row = _virtualRowPool[slot];
                row.Visible = true;
                row.FocusMode = FocusModeEnum.All;
                row.BeginBulkThemeOverride();
                try
                {
                    ResetDropdownVirtualRowState(row);
                    ApplyDropdownVirtualRowPresentation(row, theme, optIndex, usableW);
                    var yTop = RowTopOffset(filteredIndex, _dropdownRowStride);
                    row.Position = new(0f, yTop);
                    row.TooltipText = _optionsWithValues[optIndex].Label;

                    row.AddThemeFontOverride("font", theme.Font.Body);
                    row.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.PopupRow);
                    ModSettingsUiControlTheming.EnableAdaptiveButtonText(row, 10, theme.Metric.FontSize.PopupRow);

                    if (optIndex == _selectedIndex)
                    {
                        row.TooltipText += "\n" +
                                           RitsuModuleLocalization.Get("choice.dropdown.currentRow",
                                               "Currently selected.");
                        row.AddThemeColorOverride("font_color", theme.Text.DropdownRow);
                        row.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                        row.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                        row.AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                        row.AddThemeStyleboxOverride("normal", CreateDropdownCurrentRowNormal());
                        row.AddThemeStyleboxOverride("hover", CreateDropdownCurrentRowHover());
                        row.AddThemeStyleboxOverride("pressed", CreateDropdownCurrentRowPressed());
                        row.AddThemeStyleboxOverride("focus", CreateDropdownCurrentRowFocus());
                    }
                    else
                    {
                        row.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                        row.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                        row.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                        row.AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                        row.AddThemeStyleboxOverride("normal", ModSettingsMiniButton.CreateStyle(theme, false));
                        row.AddThemeStyleboxOverride("hover", ModSettingsMiniButton.CreateStyle(theme, true));
                        row.AddThemeStyleboxOverride("pressed", ModSettingsMiniButton.CreatePressedStyle(theme));
                        row.AddThemeStyleboxOverride("focus", ModSettingsMiniButton.CreateFocusStyle(theme));
                    }
                }
                finally
                {
                    row.EndBulkThemeOverride();
                }

                _rowButtons.Add(row);
            }

            HideExtraVirtualRows(_activePoolCount);
        }

        private static void ResetDropdownVirtualRowState(ModSettingsMiniButton row)
        {
            // Virtual rows are recycled; clear any leftover toggle/pressed state and theme overrides
            // so slot appearance always reflects the current bound option index.
            row.ToggleMode = false;
            row.ButtonPressed = false;

            row.RemoveThemeColorOverride("font_color");
            row.RemoveThemeColorOverride("font_hover_color");
            row.RemoveThemeColorOverride("font_pressed_color");

            row.RemoveThemeStyleboxOverride("normal");
            row.RemoveThemeStyleboxOverride("hover");
            row.RemoveThemeStyleboxOverride("pressed");
            row.RemoveThemeStyleboxOverride("focus");
        }

        private void ApplyDropdownVirtualRowPresentation(
            ModSettingsMiniButton row,
            RitsuShellTheme theme,
            int optIndex,
            float rowW)
        {
            var opt = _optionsWithValues[optIndex];
            // Make the actual selected option unambiguous vs hover/focus on recycled rows.
            row.Text = optIndex == _selectedIndex ? $"\u2713 {opt.Label}" : opt.Label;
            row.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                "components.dropdown.layout.row.minSize",
                new(rowW, RowHeight));
            row.Size = row.CustomMinimumSize;
        }

        private void ScrollDropdownContentToShowFilteredIndex(int filteredIndex)
        {
            if (_dropScroll == null)
                return;

            var n = _filteredOptionIndices.Length;
            if (n == 0)
                return;

            filteredIndex = Mathf.Clamp(filteredIndex, 0, n - 1);
            var y = RowTopOffset(filteredIndex, _dropdownRowStride);
            var viewH = Mathf.Max(RowHeight, _cachedDropdownBodyH);
            var totalH = GetTotalDropdownVirtualContentHeight(n);
            var maxScroll = Mathf.Max(0f, totalH - viewH);
            var scroll = (float)_dropScroll.ScrollVertical;
            if (y < scroll)
                scroll = y;
            else if (y + RowHeight > scroll + viewH)
                scroll = y + RowHeight - viewH;

            _dropScroll.ScrollVertical = (int)Mathf.Round(ClampToOrderedRange(scroll, 0f, maxScroll));
        }

        private void ActivateRow(int index)
        {
            if (_suppressCallbacks)
                return;

            if (index < 0 || index >= _optionsWithValues.Length)
                return;

            _selectedIndex = index;
            RefreshFaceLabel();
            InvokeOnChanged(_optionsWithValues[index].Value);
            CloseDropdown();
        }

        private void InvokeOnChanged(TValue value)
        {
            _onChanged?.Invoke(value);
        }

        private void ApplyFaceDropdownChrome()
        {
            if (_faceButton == null)
                return;

            if (SteamCompatibilityRuntime.IsProtonLaunch)
            {
                _faceButton.Icon = null;
                _faceButton.ExpandIcon = false;
                return;
            }

            var arrow = _faceButton.GetThemeIcon("arrow", "OptionButton")
                        ?? _faceButton.GetThemeIcon("select_arrow", "Tree");
            if (arrow == null)
            {
                _faceButton.Icon = null;
                _faceButton.ExpandIcon = false;
                return;
            }

            _faceButton.Icon = arrow;
            _faceButton.IconAlignment = HorizontalAlignment.Right;
            _faceButton.ExpandIcon = false;
        }

        private void RefreshFaceLabel()
        {
            if (_faceButton == null)
                return;
            if (_optionsWithValues.Length == 0)
            {
                _faceButton.Text = RitsuModuleLocalization.Get("choice.noAvailableOptions", "No available options");
                _faceButton.TooltipText = _faceButton.Text;
                return;
            }

            var i = Mathf.Clamp(_selectedIndex, 0, _optionsWithValues.Length - 1);
            var label = _optionsWithValues[i].Label;
            var chevron = _dropOpen
                ? RitsuModuleLocalization.Get("choice.dropdown.chevronOpen", "\u25b4")
                : RitsuModuleLocalization.Get("choice.dropdown.chevron", "\u25be");
            _faceButton.Text = _faceButton.Icon != null
                ? label
                : label + RitsuModuleLocalization.Get("choice.dropdown.chevronGap", "  ") + chevron;
            _faceButton.TooltipText = $"{RitsuModuleLocalization.Get("choice.dropdown.title", "Choose a value")}\n" +
                                      ModSettingsLocalizedFormatting.Format(
                                          RitsuModuleLocalization.Get("choice.dropdown.tooltip",
                                              "Opens a list to choose a value. Current: {0}"),
                                          label);
            ModSettingsUiControlTheming.RefreshAdaptiveButtonText(_faceButton);
        }

        private void InvalidateSyncCache()
        {
            _lastSyncAnchor = -1;
            _lastSyncUsableWidthBucket = -1;
            _lastSyncSelectedIndex = -1;
            _lastSyncDataVersion = -1;
            _lastSyncThemeVersion = -1;
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                this,
                ref _lastThemeMinSize,
                ref _hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.dropdown.layout.entry.minSize",
                    new(theme.Metric.Entry.ValueMinWidth, theme.Metric.Entry.ValueMinHeight)));

            if (_faceButton != null)
            {
                ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                    _faceButton,
                    ref _lastFaceThemeMinSize,
                    ref _hasFaceThemeMinSize,
                    RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                        "components.dropdown.layout.face.minSize",
                        new(theme.Metric.Entry.ValueMinWidth, theme.Metric.Entry.ValueMinHeight)));
                _faceButton.BeginBulkThemeOverride();
                try
                {
                    _faceButton.AddThemeFontOverride("font", theme.Font.BodyBold);
                    _faceButton.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.ValueLabel);
                    _faceButton.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                    _faceButton.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                    _faceButton.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                    _faceButton.AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                    _faceButton.AddThemeColorOverride("font_disabled_color", theme.State.DisabledText);
                    ApplyFaceButtonStyleCore(theme);
                    ModSettingsUiControlTheming.EnableAdaptiveButtonText(_faceButton, 11,
                        theme.Metric.FontSize.ValueLabel);
                }
                finally
                {
                    _faceButton.EndBulkThemeOverride();
                }
            }

            ApplyPopupTheme(theme);
            if (!_dropOpen || _optionsWithValues.Length == 0)
                return;

            SyncDropdownVirtualContentWidthToShelf();
            SyncVirtualDropdownRows(force: true);
            WireRowFocusNeighbors();
        }

        private void ApplyFaceButtonStyle(RitsuShellTheme theme)
        {
            if (_faceButton == null)
                return;

            _faceButton.BeginBulkThemeOverride();
            try
            {
                ApplyFaceButtonStyleCore(theme);
            }
            finally
            {
                _faceButton.EndBulkThemeOverride();
            }
        }

        private void ApplyFaceButtonStyleCore(RitsuShellTheme theme)
        {
            if (_faceButton == null)
                return;

            if (_dropOpen)
            {
                var openStyle = CreateDropdownCurrentRowNormal();
                _faceButton.AddThemeStyleboxOverride("normal", openStyle);
                _faceButton.AddThemeStyleboxOverride("hover", CreateDropdownCurrentRowHover());
                _faceButton.AddThemeStyleboxOverride("pressed", CreateDropdownCurrentRowPressed());
                _faceButton.AddThemeStyleboxOverride("focus",
                    RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius));
                _faceButton.AddThemeStyleboxOverride("disabled",
                    ModSettingsUiControlTheming.GetDisabledSurfaceStyle(theme));
                return;
            }

            ModSettingsUiControlTheming.ApplyInteractiveSurfaceButtonStates(_faceButton, theme);
        }

        private void ApplyPopupTheme(RitsuShellTheme theme)
        {
            if (_dropPanel != null && IsInstanceValid(_dropPanel))
                _dropPanel.AddThemeStyleboxOverride("panel", RitsuShellChromeStyles.CreateListShellStyle());
            if (_dropScroll != null && IsInstanceValid(_dropScroll))
                ModSettingsUiControlTheming.ApplySettingsScrollContainerThemeForDropdownList(_dropScroll);
            if (_searchBox != null && IsInstanceValid(_searchBox))
                ModSettingsUiControlTheming.ApplyEntryLineEditValueFieldThemeCore(_searchBox, theme.Font.Body,
                    theme.Metric.FontSize.Secondary, theme);
            if (_emptyMatchLabel != null && IsInstanceValid(_emptyMatchLabel))
            {
                _emptyMatchLabel.BeginBulkThemeOverride();
                try
                {
                    _emptyMatchLabel.AddThemeFontOverride("font", theme.Font.Body);
                    _emptyMatchLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.Secondary);
                    _emptyMatchLabel.AddThemeColorOverride("font_color", theme.Text.LabelSecondary);
                }
                finally
                {
                    _emptyMatchLabel.EndBulkThemeOverride();
                }
            }
        }

        private void RebuildFilteredIndices(string query)
        {
            var n = _optionsWithValues.Length;
            var trimmed = query.Trim();
            if (trimmed.Length == 0)
            {
                _filteredOptionIndices = new int[n];
                for (var i = 0; i < n; i++)
                    _filteredOptionIndices[i] = i;
                return;
            }

            var matches = new List<int>(Math.Min(n, 32));
            for (var i = 0; i < n; i++)
            {
                var label = _optionsWithValues[i].Label ?? string.Empty;
                if (label.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                    matches.Add(i);
            }

            _filteredOptionIndices = [.. matches];
        }

        private int FindFilteredIndexForOption(int optionIndex)
        {
            return Array.IndexOf(_filteredOptionIndices, optionIndex);
        }

        private void OnSearchFilterChanged(string newText)
        {
            if (!_dropOpen)
                return;

            _dataVersion++;
            RebuildFilteredIndices(newText);
            if (_dropScroll != null)
                _dropScroll.ScrollVertical = 0;
            RebuildListRows();
            SyncVirtualDropdownRows(force: true);
            LayoutDropdownInViewport();
            WireRowFocusNeighbors();
        }

        private void OnSearchFilterSubmitted(string _)
        {
            if (!_dropOpen || _filteredOptionIndices.Length == 0)
                return;

            ActivateRow(_filteredOptionIndices[0]);
        }

        private static StyleBoxFlat CreateDropdownCurrentRowNormal()
        {
            return RitsuShellStyleCache.GetOrBuild("settings.dropdown.current.normal", BuildDropdownCurrentRowNormal);
        }

        private static StyleBoxFlat BuildDropdownCurrentRowNormal()
        {
            var border =
                RitsuShellThemeLayoutResolver.ResolveEdges("components.dropdown.layout.currentRow.borderWidth", 2);
            var cornerRadii =
                RitsuShellThemeLayoutResolver.ResolveCornerRadii("components.dropdown.layout.currentRow.cornerRadius",
                    RitsuShellTheme.Current.Metric.Radius.Default);
            var padding =
                RitsuShellThemeLayoutResolver.ResolveEdges("components.dropdown.layout.currentRow.padding", 10);
            padding = new(
                RitsuShellThemeLayoutResolver.ResolveInt("components.dropdown.layout.currentRow.padding.left",
                    padding.Left),
                RitsuShellThemeLayoutResolver.ResolveInt("components.dropdown.layout.currentRow.padding.top", 5),
                RitsuShellThemeLayoutResolver.ResolveInt("components.dropdown.layout.currentRow.padding.right",
                    padding.Right),
                RitsuShellThemeLayoutResolver.ResolveInt("components.dropdown.layout.currentRow.padding.bottom", 5));
            return new()
            {
                BgColor = RitsuShellTheme.Current.Component.Dropdown.Open.Bg,
                BorderColor = RitsuShellTheme.Current.Component.Dropdown.Open.Border,
                BorderWidthLeft = border.Left,
                BorderWidthTop = border.Top,
                BorderWidthRight = border.Right,
                BorderWidthBottom = border.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }

        private static StyleBoxFlat CreateDropdownCurrentRowHover()
        {
            return RitsuShellStyleCache.GetOrBuild("settings.dropdown.current.hover", () =>
            {
                var s = BuildDropdownCurrentRowNormal();
                s.BgColor = RitsuShellTheme.Current.Component.Dropdown.Hover.Bg;
                return s;
            });
        }

        private static StyleBoxFlat CreateDropdownCurrentRowPressed()
        {
            return RitsuShellStyleCache.GetOrBuild("settings.dropdown.current.pressed", () =>
            {
                var s = BuildDropdownCurrentRowNormal();
                s.BgColor = RitsuShellTheme.Current.Component.Dropdown.Pressed.Bg;
                return s;
            });
        }

        private static StyleBoxFlat CreateDropdownCurrentRowFocus()
        {
            return RitsuShellStyleCache.GetOrBuild("settings.dropdown.current.focus", BuildDropdownCurrentRowFocus);
        }

        private static StyleBoxFlat BuildDropdownCurrentRowFocus()
        {
            return RitsuShellChromeStyles.CreateFocusRingOverlayStyle(RitsuShellTheme.Current.State.ControlRadius);
        }

        private void WireRowFocusNeighbors()
        {
            var searchVisible = _searchBox is { Visible: true };
            if (_faceButton != null)
                _faceButton.FocusNeighborBottom =
                    searchVisible
                        ? _searchBox!.GetPath()
                        : _rowButtons.Count > 0
                            ? _rowButtons[0].GetPath()
                            : null;

            if (searchVisible)
            {
                _searchBox!.FocusNeighborBottom = _rowButtons.Count > 0 ? _rowButtons[0].GetPath() : null;
                _searchBox.FocusNeighborLeft = _searchBox.GetPath();
                _searchBox.FocusNeighborRight = _searchBox.GetPath();
            }

            for (var i = 0; i < _rowButtons.Count; i++)
            {
                var row = _rowButtons[i];
                row.FocusNeighborLeft = row.GetPath();
                row.FocusNeighborRight = row.GetPath();

                var optIdx = LookupVirtualPoolOptionIndex(row);
                var filteredIdx = FindFilteredIndexForOption(optIdx);
                row.FocusNeighborTop = i > 0
                    ? _rowButtons[i - 1].GetPath()
                    : filteredIdx == 0
                        ? searchVisible ? _searchBox!.GetPath() : row.GetPath()
                        : null;

                row.FocusNeighborBottom =
                    i < _rowButtons.Count - 1
                        ? _rowButtons[i + 1].GetPath()
                        : filteredIdx == _filteredOptionIndices.Length - 1
                            ? row.GetPath()
                            : null;
            }
        }

        private int LookupVirtualPoolOptionIndex(ModSettingsMiniButton row)
        {
            if (_virtualRowPool.Count == 0 || _slotOptionIndex.Length == 0)
                return -1;

            var limit = Mathf.Min(Mathf.Min(_activePoolCount, _slotOptionIndex.Length), _virtualRowPool.Count);
            for (var s = 0; s < limit; s++)
                if (_virtualRowPool[s] == row)
                    return _slotOptionIndex[s];

            return -1;
        }

        private void HandleDropdownVerticalNavigation(int delta)
        {
            if (!_dropOpen || _filteredOptionIndices.Length == 0)
                return;

            var focusOwner = GetViewport()?.GuiGetFocusOwner();
            if (_searchBox != null && IsInstanceValid(_searchBox) && ReferenceEquals(focusOwner, _searchBox))
            {
                if (delta > 0)
                    NavigateToFilteredIndex(0);
                return;
            }

            if (focusOwner is not ModSettingsMiniButton focus)
            {
                NavigateToFilteredIndex(delta > 0 ? 0 : _filteredOptionIndices.Length - 1);
                return;
            }

            var optIdx = LookupVirtualPoolOptionIndex(focus);
            var currentFiltered = FindFilteredIndexForOption(optIdx);
            if (currentFiltered < 0)
            {
                NavigateToFilteredIndex(0);
                return;
            }

            var targetFiltered = currentFiltered + delta;
            if (targetFiltered < 0)
            {
                switch (delta)
                {
                    case -1 when _searchBox is { Visible: true } && IsInstanceValid(_searchBox):
                        _searchBox.GrabFocus();
                        break;
                    case < -1 when currentFiltered > 0:
                        NavigateToFilteredIndex(0);
                        break;
                }

                return;
            }

            if (targetFiltered >= _filteredOptionIndices.Length)
            {
                if (delta > 1 && currentFiltered < _filteredOptionIndices.Length - 1)
                    NavigateToFilteredIndex(_filteredOptionIndices.Length - 1);
                return;
            }

            NavigateToFilteredIndex(targetFiltered);
        }

        private bool TryHandleDropdownShortcutKey(InputEventKey keyEvent)
        {
            if (_filteredOptionIndices.Length == 0)
                return false;

            var pageStep = Math.Max(1, Mathf.FloorToInt(_cachedDropdownBodyH / Mathf.Max(_dropdownRowStride, 1f)));
            switch (keyEvent.Keycode)
            {
                case Key.Home:
                    NavigateToFilteredIndex(0);
                    return true;
                case Key.End:
                    NavigateToFilteredIndex(_filteredOptionIndices.Length - 1);
                    return true;
                case Key.Pageup:
                    HandleDropdownVerticalNavigation(-pageStep);
                    return true;
                case Key.Pagedown:
                    HandleDropdownVerticalNavigation(pageStep);
                    return true;
            }

            if (keyEvent.CtrlPressed || keyEvent.AltPressed || keyEvent.MetaPressed || keyEvent.Unicode == 0)
                return false;

            var ch = (char)keyEvent.Unicode;
            if (char.IsControl(ch))
                return false;

            if (_searchBox is { Visible: true } && IsInstanceValid(_searchBox))
            {
                _searchBox.GrabFocus();
                _searchBox.InsertTextAtCaret(ch.ToString());
                return true;
            }

            var now = Time.GetTicksMsec();
            if (now - _typeAheadLastTickMs > TypeAheadResetMs)
                _typeAheadBuffer = string.Empty;
            _typeAheadLastTickMs = now;
            _typeAheadBuffer += ch;

            for (var i = 0; i < _filteredOptionIndices.Length; i++)
            {
                var label = _optionsWithValues[_filteredOptionIndices[i]].Label ?? string.Empty;
                if (!label.StartsWith(_typeAheadBuffer, StringComparison.OrdinalIgnoreCase))
                    continue;

                NavigateToFilteredIndex(i);
                return true;
            }

            return false;
        }

        private void NavigateToFilteredIndex(int targetFiltered)
        {
            if (_filteredOptionIndices.Length == 0)
                return;

            targetFiltered = Mathf.Clamp(targetFiltered, 0, _filteredOptionIndices.Length - 1);
            if (_dropScroll != null)
            {
                var scrollY = (float)_dropScroll.ScrollVertical;
                var viewH = Mathf.Max(RowHeight, _cachedDropdownBodyH);
                var y = RowTopOffset(targetFiltered, _dropdownRowStride);
                var outOfView = y < scrollY || y + RowHeight > scrollY + viewH;
                if (outOfView)
                    ScrollDropdownContentToShowFilteredIndex(targetFiltered);
            }

            var targetOption = _filteredOptionIndices[targetFiltered];
            SyncVirtualDropdownRows();
            WireRowFocusNeighbors();
            Callable.From(() => TryGrabVirtualRowForOption(targetOption)).CallDeferred();
        }

        private void TryGrabVirtualRowForOption(int optionIndex)
        {
            if (!IsInstanceValid(this) || !IsInsideTree() || !_dropOpen)
                return;

            for (var s = 0; s < _activePoolCount; s++)
            {
                if (!IsInstanceValid(_virtualRowPool[s]) ||
                    !_virtualRowPool[s].Visible ||
                    s >= _slotOptionIndex.Length)
                    continue;
                if (_slotOptionIndex[s] != optionIndex)
                    continue;
                _virtualRowPool[s].GrabFocus();
                return;
            }
        }

        private void GrabSelectedRowFocus()
        {
            if (!IsInstanceValid(this) || !IsInsideTree() || !_dropOpen || _virtualRowPool.Count == 0)
                return;

            var targetFiltered = FindFilteredIndexForOption(_selectedIndex);
            if (targetFiltered < 0)
                targetFiltered = 0;
            ScrollDropdownContentToShowFilteredIndex(targetFiltered);
            SyncVirtualDropdownRows();
            WireRowFocusNeighbors();
            if (_searchBox is { Visible: true } && IsInstanceValid(_searchBox))
                _searchBox.GrabFocus();
            else
                Callable.From(TryGrabVirtualRowForOptionDelegate).CallDeferred();
        }

        private void TryGrabVirtualRowForOptionDelegate()
        {
            TryGrabVirtualRowForOption(_selectedIndex);
        }

        private void LayoutDropdownInViewport()
        {
            if (_backdrop == null || _dropPanel == null || _faceButton == null)
                return;

            var vr = GetViewport().GetVisibleRect();
            _backdrop.GlobalPosition = vr.Position;
            _backdrop.Size = vr.Size;

            ApplyDropdownOuterWidthFromViewport(vr);

            var scrollBodyH =
                Mathf.Max(RowHeight, _dropScroll?.CustomMinimumSize.Y ?? _cachedDropdownBodyH);

            ApplyDropdownScrollViewportSizing(scrollBodyH);

            _dropPanel.ResetSize();
            _dropPanel.QueueSort();
            var measured = _dropPanel.GetCombinedMinimumSize();
            var panelW = Mathf.Max(_dropdownPanelMinWidth, measured.X);
            var panelSize = new Vector2(panelW, measured.Y);

            var gr = _faceButton.GetGlobalRect();
            var spaceBelow = vr.End.Y - gr.End.Y;
            var spaceAbove = gr.Position.Y - vr.Position.Y;
            var openAbove = spaceBelow < panelSize.Y && spaceAbove > spaceBelow;
            var desiredTopLeft = new Vector2(
                gr.Position.X,
                openAbove ? gr.Position.Y - panelSize.Y : gr.End.Y);

            var maxX = Mathf.Max(vr.Position.X, vr.End.X - panelSize.X);
            var maxY = Mathf.Max(vr.Position.Y, vr.End.Y - panelSize.Y);

            desiredTopLeft = new(
                ClampToOrderedRange(desiredTopLeft.X, vr.Position.X, maxX),
                ClampToOrderedRange(desiredTopLeft.Y, vr.Position.Y, maxY));
            _dropPanel.GlobalPosition = desiredTopLeft;
            Callable.From(TryFinalizeDropdownLayoutAfterScrollResolved).CallDeferred();
        }
    }
}
