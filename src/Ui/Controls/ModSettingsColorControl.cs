using System.Globalization;
using System.Runtime.CompilerServices;
using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">A color editor with a swatch picker and an editable serialized value field.</para>
    ///     <para xml:lang="zh-CN">带色块选择器与可编辑序列化颜色字段的颜色编辑器。</para>
    /// </summary>
    public sealed partial class ModSettingsColorControl : HBoxContainer, IModSettingsTransientPopupOwner
    {
        private static readonly ConditionalWeakTable<RitsuShellTheme, Theme> PickerPopupThemeCache = new();
        private readonly bool _editAlpha = true;
        private readonly Action<string?>? _onChanged;
        private bool _hasInvalidInput;
        private bool _hasThemeMinSize;
        private LineEdit? _hexEdit;
        private bool _isSet;
        private string _lastCommitted = string.Empty;
        private Color? _lastCommittedColor;
        private string _lastDisplayedText = string.Empty;
        private Vector2 _lastThemeMinSize;
        private ColorPickerButton? _pickerButton;
        private bool _suppressCallbacks;
        private Control? _unsetSlashOverlay;

        /// <summary>
        ///     <para xml:lang="en">Creates a color editor with alpha editing enabled and HDR intensity editing disabled.</para>
        ///     <para xml:lang="zh-CN">创建启用 Alpha 编辑、禁用 HDR 强度编辑的颜色编辑器。</para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en">The initial serialized color; <see langword="null" />, empty, or whitespace text leaves the value unset.</para>
        ///     <para xml:lang="zh-CN">初始序列化颜色文本；为 <see langword="null" />、空或空白字符串时保持未设置状态。</para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">The callback invoked after the user commits a color or clears the value to <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用户提交颜色或将值清空为 <see langword="null" /> 后调用的回调。</para>
        /// </param>
        public ModSettingsColorControl(string? initialValue, Action<string?> onChanged)
            // ReSharper disable once RedundantArgumentDefaultValue
            : this(initialValue, onChanged, true, false)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a color editor with configurable alpha and HDR intensity editing.</para>
        ///     <para xml:lang="zh-CN">创建可配置 Alpha 和 HDR 强度编辑的颜色编辑器。</para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en">
        ///         The initial hex, Godot HTML, or BaseLib-compatible component string; <see langword="null" />, empty,
        ///         or whitespace text leaves the value unset.
        ///     </para>
        ///     <para xml:lang="zh-CN">初始十六进制、Godot HTML 或 BaseLib 兼容的四分量颜色字符串；为 <see langword="null" />、空或空白字符串时保持未设置状态。</para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">The callback invoked after the user commits a color or clears the value to <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用户提交颜色或将值清空为 <see langword="null" /> 后调用的回调。</para>
        /// </param>
        /// <param name="editAlpha">
        ///     <para xml:lang="en"><see langword="true" /> to allow editing the alpha channel; <see langword="false" /> to preserve the existing alpha channel while editing.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时允许编辑 Alpha 通道；为 <see langword="false" /> 时在编辑期间保留现有 Alpha 值。</para>
        /// </param>
        /// <param name="editIntensity">
        ///     <para xml:lang="en"><see langword="true" /> to allow HDR intensity values outside the standard <c>0</c> to <c>1</c> component range; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时允许使用超出标准 <c>0</c> 至 <c>1</c> 分量范围的 HDR 强度值；否则为 <see langword="false" />。</para>
        /// </param>
        public ModSettingsColorControl(
            string? initialValue,
            Action<string?> onChanged,
            bool editAlpha = true,
            bool editIntensity = false)
        {
            _editAlpha = editAlpha;
            _onChanged = onChanged;

            SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            MouseFilter = MouseFilterEnum.Ignore;
            Alignment = AlignmentMode.Center;

            var pickerButton = new ColorPickerButton
            {
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Stop,
                FocusMode = FocusModeEnum.All,
                EditAlpha = editAlpha,
            };
            AddChild(pickerButton);
            _pickerButton = pickerButton;

            var unsetOverlay = new UnsetSwatchOverlay
            {
                Visible = false,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            unsetOverlay.SetAnchorsPreset(LayoutPreset.FullRect);
            pickerButton.AddChild(unsetOverlay);
            _unsetSlashOverlay = unsetOverlay;

            var hexEdit = new LineEdit
            {
                PlaceholderText = editAlpha ? "#RRGGBBAA" : "#RRGGBB",
                SelectAllOnFocus = true,
                Alignment = HorizontalAlignment.Center,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            AddChild(hexEdit);
            _hexEdit = hexEdit;

            if (pickerButton.GetPicker() is { } picker)
            {
                picker.EditAlpha = editAlpha;
                picker.EditIntensity = editIntensity;
                picker.PresetsVisible = true;
                picker.SamplerVisible = true;
                picker.DeferredMode = false;
            }

            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
            ApplyFromHex(initialValue, false);
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured color editor for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的颜色编辑器。</para>
        /// </summary>
        public ModSettingsColorControl()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the serialized value shown by the editor, or an empty string while unset.</para>
        ///     <para xml:lang="zh-CN">获取编辑器当前显示的序列化颜色文本；未设置时为空字符串。</para>
        /// </summary>
        public string ValueText => _hexEdit?.Text ?? _lastCommitted;

        void IModSettingsTransientPopupOwner.ForceCloseTransientUi()
        {
            if (_pickerButton?.GetPopup() is { Visible: true } popup)
                popup.Hide();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Serializes a standard-range color as <c>#RRGGBBAA</c>, or an HDR color as a BaseLib-compatible
        ///         invariant component list.
        ///     </para>
        ///     <para xml:lang="zh-CN">将标准范围颜色序列化为 <c>#RRGGBBAA</c>，将超出标准范围的 HDR 颜色序列化为 BaseLib 兼容的固定区域性分量列表（<c>[r, g, b, a]</c>）。</para>
        /// </summary>
        /// <param name="color">
        ///     <para xml:lang="en">The finite color to serialize.</para>
        ///     <para xml:lang="zh-CN">要序列化的有限颜色值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The serialized color string for settings storage.</para>
        ///     <para xml:lang="zh-CN">用于设置存储的序列化颜色字符串。</para>
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">Any component of <paramref name="color" /> is not finite.</para>
        ///     <para xml:lang="zh-CN"><paramref name="color" /> 的任一分量不是有限值。</para>
        /// </exception>
        public static string FormatStoredColorString(Color color)
        {
            return FormatColorValue(color);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to parse a hex, Godot HTML, or BaseLib-compatible invariant four-component color string.</para>
        ///     <para xml:lang="zh-CN">尝试解析十六进制、Godot HTML 或 BaseLib 兼容的固定区域性四分量颜色字符串。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The serialized color text to parse.</para>
        ///     <para xml:lang="zh-CN">要解析的序列化颜色文本。</para>
        /// </param>
        /// <param name="color">
        ///     <para xml:lang="en">When this method returns <see langword="true" />, receives the parsed finite color; otherwise receives the default <see cref="Color" /> value.</para>
        ///     <para xml:lang="zh-CN">方法返回 <see langword="true" /> 时接收解析得到的有限颜色；否则为默认的 <see cref="Color" /> 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="text" /> contains a supported finite color; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="text" /> 包含受支持的有限颜色时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryDeserializeColorForSettings(string? text, out Color color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            var trimmed = text.Trim();
            if (TryParseHexColorString(trimmed, out color))
                return true;

            if (!Color.HtmlIsValid(trimmed))
                return TryParseBracketRgbaColor(trimmed, out color);

            color = Color.FromHtml(trimmed);
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Connects text and picker events when the control becomes ready.</para>
        ///     <para xml:lang="zh-CN">控件就绪时连接文本字段和颜色选择器事件。</para>
        /// </summary>
        public override void _Ready()
        {
            if (_hexEdit != null)
            {
                _hexEdit.TextChanged += _ => ClearInvalidInputFeedback();
                _hexEdit.TextSubmitted += text =>
                {
                    ApplyFromHex(text, true);
                    _hexEdit.ReleaseFocusIfInsideTree();
                };
                _hexEdit.FocusExited += () => ApplyFromHex(_hexEdit.Text, true);
            }

            if (_pickerButton == null) return;
            _pickerButton.PopupClosed += OnPickerPopupClosed;
            _pickerButton.ColorChanged += OnPickerColorChanged;
            ApplyPickerPopupTheme(RitsuShellTheme.Current);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Parses and displays a value without invoking the change callback; invalid text restores the
        ///         current presentation.
        ///     </para>
        ///     <para xml:lang="zh-CN">解析并显示一个值而不调用变更回调；文本无效时恢复当前显示。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The supported serialized color text, or <see langword="null" />, empty, or whitespace text to display the unset state.</para>
        ///     <para xml:lang="zh-CN">受支持的序列化颜色文本；为 <see langword="null" />、空或空白字符串时显示未设置状态。</para>
        /// </param>
        public void SetValue(string? value)
        {
            ApplyFromHex(value, false);
        }

        private void ApplyFromHex(string? text, bool notify)
        {
            var trimmed = text?.Trim() ?? string.Empty;
            if (notify && string.Equals(trimmed, _lastDisplayedText, StringComparison.Ordinal))
                return;

            if (string.IsNullOrWhiteSpace(trimmed))
            {
                ApplyUnset(notify);
                return;
            }

            if (!TryDeserializeColorForSettings(trimmed, out var color, out var explicitAlpha))
            {
                RestoreCurrentPresentation();
                if (notify)
                    ShowInvalidInputFeedback();
                return;
            }

            if (notify && !_editAlpha && !explicitAlpha && _lastCommittedColor.HasValue)
                color = new(color.R, color.G, color.B, _lastCommittedColor.Value.A);

            ApplyColor(color, notify);
        }

        private void ApplyUnset(bool notify)
        {
            if (_suppressCallbacks)
                return;

            var changed = _isSet || !string.IsNullOrEmpty(_lastCommitted);
            ClearInvalidInputFeedback();
            _isSet = false;
            _lastCommitted = string.Empty;
            _lastCommittedColor = null;
            _lastDisplayedText = string.Empty;
            _suppressCallbacks = true;
            try
            {
                _hexEdit?.Set("text", string.Empty);
                _pickerButton?.Set("color", Colors.Transparent);
            }
            finally
            {
                _suppressCallbacks = false;
            }

            UpdateUnsetIndicator();

            if (notify && changed)
                InvokeOnChanged(null);
        }

        private void ApplyColor(Color color, bool notify)
        {
            if (_suppressCallbacks)
                return;

            var stored = FormatColorValue(color);
            var display = FormatDisplayColorValue(color, _editAlpha);
            var changed = !_isSet || !string.Equals(_lastCommitted, stored, StringComparison.Ordinal);
            ClearInvalidInputFeedback();
            _isSet = true;
            _lastCommitted = stored;
            _lastCommittedColor = color;
            _lastDisplayedText = display;
            _suppressCallbacks = true;
            try
            {
                _pickerButton?.Set("color", color);
                _hexEdit?.Set("text", display);
            }
            finally
            {
                _suppressCallbacks = false;
            }

            UpdateUnsetIndicator();

            if (notify && changed)
                InvokeOnChanged(stored);
        }

        private void RestoreCurrentPresentation()
        {
            ApplyFromHex(_lastCommitted, false);
        }

        private void OnPickerColorChanged(Color color)
        {
            if (!_editAlpha && _lastCommittedColor.HasValue)
                color = new(color.R, color.G, color.B, _lastCommittedColor.Value.A);
            ApplyColor(color, true);
        }

        private void InvokeOnChanged(string? value)
        {
            _onChanged?.Invoke(value);
        }

        private void OnPickerPopupClosed()
        {
            if (_pickerButton != null && IsInstanceValid(_pickerButton) && _pickerButton.IsVisibleInTree())
                _pickerButton.GrabFocus();
        }

        private void UpdateUnsetIndicator()
        {
            if (_unsetSlashOverlay != null)
            {
                _unsetSlashOverlay.Visible = !_isSet;
                _unsetSlashOverlay.QueueRedraw();
            }

            if (_pickerButton != null)
                _pickerButton.TooltipText = _isSet
                    ? _lastCommitted
                    : RitsuModuleLocalization.Get("color.unsetTooltip", "Unset. Click to choose a color.");
        }

        private void ShowInvalidInputFeedback()
        {
            if (_hexEdit == null)
                return;

            _hasInvalidInput = true;
            var theme = RitsuShellTheme.Current;
            var errorStyle = ModSettingsUiControlTheming.CreateInvalidEntryFieldStyle(theme);
            _hexEdit.AddThemeStyleboxOverride("normal", errorStyle);
            _hexEdit.AddThemeStyleboxOverride("focus", errorStyle);
            _hexEdit.TooltipText = RitsuModuleLocalization.Get("color.invalidTooltip",
                "Invalid color format. Use #RRGGBB, #RRGGBBAA, or [r, g, b, a].");
        }

        private void ClearInvalidInputFeedback()
        {
            if (!_hasInvalidInput || _hexEdit == null)
                return;

            _hasInvalidInput = false;
            var theme = RitsuShellTheme.Current;
            ModSettingsUiControlTheming.ApplyEntryLineEditValueFieldThemeCore(_hexEdit, theme.Font.BodyBold, 17, theme);
            _hexEdit.TooltipText = string.Empty;
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                this,
                ref _lastThemeMinSize,
                ref _hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.color.layout.rowMinSize",
                    new(theme.Metric.Color.RowMinWidth, theme.Metric.Entry.ValueMinHeight)));
            AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.color.layout.rowSeparation", 8));

            if (_pickerButton != null)
            {
                _pickerButton.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.color.layout.swatch.minSize",
                    new(theme.Metric.Color.SwatchSize, theme.Metric.Color.SwatchSize));
                ModSettingsUiControlTheming.ApplyColorPickerSwatchButtonChrome(_pickerButton, theme);
            }

            if (_hexEdit != null)
            {
                _hexEdit.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.color.layout.valueField.minSize",
                    new(0f, theme.Metric.Slider.ValueFieldHeight));
                ModSettingsUiControlTheming.ApplyEntryLineEditValueFieldThemeCore(_hexEdit, theme.Font.BodyBold, 17,
                    theme);
                if (_hasInvalidInput)
                    ShowInvalidInputFeedback();
            }

            ApplyPickerPopupTheme(theme);
            _unsetSlashOverlay?.QueueRedraw();
        }

        private void ApplyPickerPopupTheme(RitsuShellTheme theme)
        {
            if (_pickerButton == null || !IsInstanceValid(_pickerButton))
                return;

            var pickerTheme = GetOrBuildColorPickerTheme(theme);
            if (_pickerButton.GetPopup() is { } popup)
            {
                popup.Theme = pickerTheme;
                popup.AddThemeStyleboxOverride("panel", RitsuShellChromeStyles.CreateListShellStyle(theme));
            }

            if (_pickerButton.GetPicker() is not { } picker)
                return;

            picker.Theme = pickerTheme;
            picker.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
            picker.AddThemeFontOverride("font", theme.Font.Body);
        }

        private static Theme GetOrBuildColorPickerTheme(RitsuShellTheme theme)
        {
            return PickerPopupThemeCache.GetValue(theme, static t =>
            {
                var popupTheme = new Theme();
                var entryNormal = RitsuShellChromeStyles.CreateEntryFieldFrameStyle(t, false);
                var entryFocus = RitsuShellChromeStyles.CreateEntryFieldFrameStyle(t, true);
                var entryDisabled = ModSettingsUiControlTheming.GetDisabledSurfaceStyle(t);
                var buttonNormal = ModSettingsMiniButton.CreateStyle(t, false);
                var buttonHover = ModSettingsMiniButton.CreateStyle(t, true);
                var buttonPressed = ModSettingsMiniButton.CreatePressedStyle(t);
                var buttonDisabled = ModSettingsMiniButton.CreateStyle(t, false, true);
                var focusRing = RitsuShellChromeStyles.CreateFocusRingOverlayStyle(t, t.State.ControlRadius);

                popupTheme.SetFont("font", "Label", t.Font.Body);
                popupTheme.SetFontSize("font_size", "Label", t.Metric.FontSize.HintSmall);
                popupTheme.SetColor("font_color", "Label", t.Text.LabelPrimary);

                popupTheme.SetFont("font", "LineEdit", t.Font.Body);
                popupTheme.SetFontSize("font_size", "LineEdit", t.Metric.FontSize.HintSmall);
                popupTheme.SetColor("font_color", "LineEdit", t.Text.RichBody);
                popupTheme.SetColor("font_uneditable_color", "LineEdit", t.State.DisabledText);
                popupTheme.SetColor("font_selected_color", "LineEdit", t.Text.LabelPrimary);
                popupTheme.SetColor("selection_color", "LineEdit",
                    new(t.State.Accent.R, t.State.Accent.G, t.State.Accent.B, t.State.IsLightTheme ? 0.28f : 0.36f));
                popupTheme.SetColor("caret_color", "LineEdit", t.Text.RichBody);
                popupTheme.SetStylebox("normal", "LineEdit", entryNormal);
                popupTheme.SetStylebox("focus", "LineEdit", entryFocus);
                popupTheme.SetStylebox("read_only", "LineEdit", entryDisabled);

                popupTheme.SetFont("font", "Button", t.Font.BodyBold);
                popupTheme.SetFontSize("font_size", "Button", t.Metric.FontSize.HintSmall);
                popupTheme.SetColor("font_color", "Button", t.Text.LabelPrimary);
                popupTheme.SetColor("font_hover_color", "Button", t.Text.HoverHighlight);
                popupTheme.SetColor("font_pressed_color", "Button", t.Text.HoverHighlight);
                popupTheme.SetColor("font_disabled_color", "Button", t.State.DisabledText);
                popupTheme.SetStylebox("normal", "Button", buttonNormal);
                popupTheme.SetStylebox("hover", "Button", buttonHover);
                popupTheme.SetStylebox("pressed", "Button", buttonPressed);
                popupTheme.SetStylebox("focus", "Button", focusRing);
                popupTheme.SetStylebox("disabled", "Button", buttonDisabled);

                popupTheme.SetStylebox("panel", "PopupMenu", RitsuShellChromeStyles.CreateListShellStyle(t));
                popupTheme.SetStylebox("hover", "PopupMenu", buttonHover);
                popupTheme.SetStylebox("separator", "PopupMenu", RitsuShellChromeStyles.CreateSeparatorStyle(t));
                popupTheme.SetColor("font_color", "PopupMenu", t.Text.DropdownRow);
                popupTheme.SetColor("font_hover_color", "PopupMenu", t.Text.HoverHighlight);
                popupTheme.SetColor("font_disabled_color", "PopupMenu", t.State.DisabledText);
                ModSettingsUiControlTheming.ApplyScrollBarThemeToGodotTheme(popupTheme, t);
                return popupTheme;
            });
        }

        private static string FormatDisplayColorValue(Color color, bool editAlpha)
        {
            var stored = FormatColorValue(color);
            if (!editAlpha && stored.Length == 9 && stored.StartsWith('#'))
                return stored[..7];

            return stored;
        }

        private static bool TryDeserializeColorForSettings(string? text, out Color color, out bool explicitAlpha)
        {
            color = default;
            explicitAlpha = false;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            var trimmed = text.Trim();
            if (TryParseHexColorString(trimmed, out color, out explicitAlpha))
                return true;

            if (!Color.HtmlIsValid(trimmed))
            {
                if (!TryParseBracketRgbaColor(trimmed, out color))
                    return false;
                explicitAlpha = true;
                return true;
            }

            color = Color.FromHtml(trimmed);
            var hex = trimmed.StartsWith('#') ? trimmed[1..] : trimmed;
            explicitAlpha = hex.Length is 4 or 8;
            return true;
        }

        private static bool TryParseHexColorString(string text, out Color color, out bool explicitAlpha)
        {
            explicitAlpha = false;
            var trimmed = text.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                color = default;
                return false;
            }

            if (!trimmed.StartsWith('#'))
                trimmed = $"#{trimmed}";

            var hex = trimmed[1..];
            if (hex.Length is not (3 or 4 or 6 or 8) || hex.Any(c => !Uri.IsHexDigit(c)))
            {
                color = default;
                return false;
            }

            explicitAlpha = hex.Length is 4 or 8;
            if (hex.Length is 3 or 4)
                hex = string.Concat(hex.Select(c => new string(c, 2)));
            if (hex.Length == 6)
                hex += "FF";

            color = new(
                Convert.ToByte(hex[..2], 16) / 255f,
                Convert.ToByte(hex[2..4], 16) / 255f,
                Convert.ToByte(hex[4..6], 16) / 255f,
                Convert.ToByte(hex[6..8], 16) / 255f);
            return true;
        }

        private sealed partial class UnsetSwatchOverlay : Control
        {
            public override void _Draw()
            {
                var rect = new Rect2(new(5f, 5f), new(Mathf.Max(0f, Size.X - 10f), Mathf.Max(0f, Size.Y - 10f)));
                if (rect.Size.X <= 2f || rect.Size.Y <= 2f)
                    return;

                var theme = RitsuShellTheme.Current;
                var bgA = theme.Surface.Inset.Bg;
                var bgB = theme.Surface.Entry.Bg;
                const float cell = 6f;
                var cols = Mathf.CeilToInt(rect.Size.X / cell);
                var rows = Mathf.CeilToInt(rect.Size.Y / cell);
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                {
                    var x = rect.Position.X + c * cell;
                    var y = rect.Position.Y + r * cell;
                    var w = Mathf.Min(cell, rect.End.X - x);
                    var h = Mathf.Min(cell, rect.End.Y - y);
                    DrawRect(new(x, y, w, h), ((r + c) & 1) == 0 ? bgA : bgB);
                }

                var slash = theme.State.Danger;
                DrawLine(
                    new(rect.Position.X + 2f, rect.End.Y - 2f),
                    new(rect.End.X - 2f, rect.Position.Y + 2f),
                    new(slash.R, slash.G, slash.B, 0.85f),
                    2f,
                    true);
            }
        }

        private static bool TryParseHexColorString(string text, out Color color)
        {
            return TryParseHexColorString(text, out color, out _);
        }

        private static bool TryParseBracketRgbaColor(string text, out Color color)
        {
            color = default;
            var s = text.Trim();
            if (s.Length < 7)
                return false;

            s = s.Trim('[', ']');
            var parts = s.Split(',');
            if (parts.Length != 4)
                return false;

            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var g) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var b) ||
                !float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var a)) return false;
            if (!float.IsFinite(r) || !float.IsFinite(g) || !float.IsFinite(b) || !float.IsFinite(a))
                return false;
            color = new(r, g, b, a);
            return true;
        }

        private static string FormatColorValue(Color color)
        {
            if (!float.IsFinite(color.R) || !float.IsFinite(color.G) ||
                !float.IsFinite(color.B) || !float.IsFinite(color.A))
                throw new ArgumentOutOfRangeException(nameof(color), color,
                    "Color components must be finite.");

            if (color.R is < 0f or > 1f || color.G is < 0f or > 1f ||
                color.B is < 0f or > 1f || color.A is < 0f or > 1f)
                return string.Create(CultureInfo.InvariantCulture,
                    $"[{color.R:R}, {color.G:R}, {color.B:R}, {color.A:R}]");

            return
                $"#{Mathf.RoundToInt(color.R * 255f):X2}{Mathf.RoundToInt(color.G * 255f):X2}{Mathf.RoundToInt(color.B * 255f):X2}{Mathf.RoundToInt(color.A * 255f):X2}";
        }
    }
}
