using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">A themed text action button with configurable visual tones and selected-state styling.</para>
    ///     <para xml:lang="zh-CN">支持可配置视觉色调与选中状态样式的主题文本按钮。</para>
    /// </summary>
    public partial class ModSettingsTextButton : ModSettingsGamepadCompatibleButton
    {
        private Action? _action;
        private bool _hasThemeMinSize;
        private Vector2 _lastThemeMinSize;
        private bool _pressedHandlerAttached;
        private bool _selected;
        private string? _text;
        private readonly RitsuShellThemeScope? _themeScope;
        private RitsuShellThemeBinding? _themeBinding;
        private ModSettingsButtonTone _tone;

        /// <summary>
        ///     <para xml:lang="en">Creates a themed text button with the specified label, visual tone, and optional press callback.</para>
        ///     <para xml:lang="zh-CN">创建具有指定标签、视觉色调和可选点击回调的主题文本按钮。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The button label text.</para>
        ///     <para xml:lang="zh-CN">按钮显示的标签文本。</para>
        /// </param>
        /// <param name="tone">
        ///     <para xml:lang="en">The visual tone applied to the button's foreground and surfaces.</para>
        ///     <para xml:lang="zh-CN">应用于按钮前景与背景外观的视觉色调。</para>
        /// </param>
        /// <param name="action">
        ///     <para xml:lang="en">Optional callback invoked when the button is pressed, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">按下按钮时调用的可选回调；为 <see langword="null" /> 时不绑定点击行为。</para>
        /// </param>
        public ModSettingsTextButton(string text, ModSettingsButtonTone tone, Action? action)
        {
            Configure(text, tone, action);
            EnsurePressedHandlerAttached();
        }

        internal ModSettingsTextButton(string text, ModSettingsButtonTone tone, Action? action,
            RitsuShellThemeScope? themeScope)
        {
            _themeScope = themeScope;
            Configure(text, tone, action);
            EnsurePressedHandlerAttached();
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured text button for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化未配置的文本按钮。</para>
        /// </summary>
        public ModSettingsTextButton()
        {
            EnsurePressedHandlerAttached();
        }

        internal void Configure(string text, ModSettingsButtonTone tone, Action? action)
        {
            _text = text;
            _tone = tone;
            _action = action;
            _hasThemeMinSize = false;
            Text = text;
            Alignment = HorizontalAlignment.Center;
            SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            FocusMode = FocusModeEnum.All;
            MouseFilter = MouseFilterEnum.Stop;
            Flat = false;
            ClipText = true;
            if (_themeBinding == null)
            {
                _themeBinding = _themeScope != null
                    ? RitsuShellThemeBinding.Attach(this, _themeScope, ApplyTheme, applyImmediately: true)
                    : RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
            }
            else
            {
                var activeTheme = _themeScope?.Current ?? RitsuShellTheme.Current;
                _themeBinding.RebindForPool();
                ApplyTheme(activeTheme);
                _themeBinding.MarkApplied(activeTheme);
            }
        }

        internal void ClearAction()
        {
            _action = null;
            _selected = false;
            this.ReleaseFocusIfInsideTree();
            Disabled = false;
            ProcessMode = ProcessModeEnum.Inherit;
            Modulate = Colors.White;
            ApplyVisualState(_themeScope?.Current ?? RitsuShellTheme.Current);
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            if (string.IsNullOrEmpty(Text) && !string.IsNullOrEmpty(_text))
                Text = _text;
            ApplyVisualState();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Updates the selected styling used by segmented groups and previews without invoking the press
        ///         callback.
        ///     </para>
        ///     <para xml:lang="zh-CN">更新分段按钮组与预览使用的选中样式，但不触发点击回调。</para>
        /// </summary>
        /// <param name="selected">
        ///     <para xml:lang="en"><see langword="true" /> to render the button as selected; <see langword="false" /> to render its unselected state.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时呈现选中状态；为 <see langword="false" /> 时呈现未选中状态。</para>
        /// </param>
        public void SetSelected(bool selected)
        {
            _selected = selected;
            ApplyVisualState();
        }

        private void EnsurePressedHandlerAttached()
        {
            if (_pressedHandlerAttached)
                return;
            Pressed += InvokeAction;
            _pressedHandlerAttached = true;
        }

        private void InvokeAction()
        {
            _action?.Invoke();
        }

        private void ApplyVisualState()
        {
            ApplyVisualState(_themeScope?.Current ?? RitsuShellTheme.Current);
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                this,
                ref _lastThemeMinSize,
                ref _hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.textButton.layout.minSize",
                    new(theme.Metric.Entry.ValueMinWidth, theme.Metric.Entry.ValueMinHeight)));
            BeginBulkThemeOverride();
            try
            {
                AddThemeFontOverride("font", theme.Font.BodyBold);
                AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.Button);
                AddThemeColorOverride("font_color", ResolveToneTextForeground(theme, _tone));
                AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_disabled_color", theme.State.DisabledText);
                ModSettingsUiControlTheming.EnableAdaptiveButtonText(this, 11, theme.Metric.FontSize.Button);
                ApplyVisualStateCore(theme);
            }
            finally
            {
                EndBulkThemeOverride();
            }
        }

        private void ApplyVisualState(RitsuShellTheme theme)
        {
            BeginBulkThemeOverride();
            try
            {
                ApplyVisualStateCore(theme);
            }
            finally
            {
                EndBulkThemeOverride();
            }
        }

        private void ApplyVisualStateCore(RitsuShellTheme theme)
        {
            AddThemeStyleboxOverride("normal", CreateStyle(theme, _selected, false, false, _tone));
            AddThemeStyleboxOverride("hover", CreateStyle(theme, _selected, true, false, _tone));
            AddThemeStyleboxOverride("pressed", CreateStyle(theme, true, true, true, _tone));
            AddThemeStyleboxOverride("focus",
                RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme, theme.State.ControlRadius));
            AddThemeStyleboxOverride("disabled", CreateDisabledStyle(theme));
        }

        private static Color ResolveToneForeground(RitsuShellTheme theme, ModSettingsButtonTone tone)
        {
            return tone switch
            {
                ModSettingsButtonTone.Accent => theme.Component.TextButton.Accent.Fg,
                ModSettingsButtonTone.Danger => theme.Component.TextButton.Danger.Fg,
                _ => theme.Component.TextButton.Neutral.Fg,
            };
        }

        private static Color ResolveToneTextForeground(RitsuShellTheme theme, ModSettingsButtonTone tone)
        {
            return ResolveToneForeground(theme, tone).Lerp(theme.Text.LabelPrimary, 0.5f);
        }

        private static StyleBoxFlat CreateStyle(
            RitsuShellTheme theme,
            bool selected,
            bool hovered,
            bool pressed,
            ModSettingsButtonTone tone)
        {
            var key = $"settings.textButton.{tone}.{selected}.{hovered}.{pressed}";
            return RitsuShellStyleCache.GetOrBuild(theme, key, t => BuildStyle(t, selected, hovered, pressed, tone));
        }

        private static StyleBoxFlat CreateDisabledStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "settings.textButton.disabled", static t =>
            {
                var border =
                    RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.textButton.layout.borderWidth", 1);
                var padding =
                    RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.textButton.layout.padding", 14, 8);
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.textButton.layout.cornerRadius", t.State.ControlRadius);
                return new()
                {
                    BgColor = t.State.DisabledBg,
                    BorderColor = t.State.DisabledBorder,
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
            });
        }

        private static StyleBoxFlat BuildStyle(
            RitsuShellTheme theme,
            bool selected,
            bool hovered,
            bool pressed,
            ModSettingsButtonTone tone)
        {
            var borderColor = ResolveToneForeground(theme, tone);
            var baseBg = tone switch
            {
                ModSettingsButtonTone.Accent => selected || hovered
                    ? theme.Component.TextButton.Accent.BgHover
                    : theme.Component.TextButton.Accent.Bg,
                ModSettingsButtonTone.Danger => selected || hovered
                    ? theme.Component.TextButton.Danger.BgHover
                    : theme.Component.TextButton.Danger.Bg,
                _ => selected || hovered
                    ? theme.Component.TextButton.Neutral.BgHover
                    : theme.Component.TextButton.Neutral.Bg,
            };
            var backgroundColor = pressed ? baseBg.Lerp(theme.Surface.Inset.Bg, 0.25f) : baseBg;

            var shadowSize = pressed
                ? 0
                : RitsuShellThemeLayoutResolver.ResolveInt(theme,
                    hovered
                        ? "components.textButton.layout.shadowSizeHover"
                        : "components.textButton.layout.shadowSize",
                    hovered ? 4 : 0);
            var shadowColor = hovered && !pressed
                ? new(borderColor.R, borderColor.G, borderColor.B, 0.28f)
                : theme.Color.Shadow.Ambient;
            var border =
                RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.textButton.layout.borderWidth", 1);
            var padding =
                RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.textButton.layout.padding", 14, 8);
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(theme,
                "components.textButton.layout.cornerRadius",
                theme.State.ControlRadius);

            return new()
            {
                BgColor = backgroundColor,
                BorderColor = borderColor,
                BorderWidthLeft = border.Left,
                BorderWidthTop = border.Top,
                BorderWidthRight = border.Right,
                BorderWidthBottom = border.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ShadowColor = shadowColor,
                ShadowSize = shadowSize,
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }
    }
}
