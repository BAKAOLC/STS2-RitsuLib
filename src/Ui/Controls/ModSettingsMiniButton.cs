using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">A compact themed button for dense settings controls such as steppers and binding rows.</para>
    ///     <para xml:lang="zh-CN">供步进控件、绑定行等紧凑设置控件使用的主题化小型按钮。</para>
    /// </summary>
    public sealed partial class ModSettingsMiniButton : ModSettingsGamepadCompatibleButton
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a compact button and attaches its pressed action.</para>
        ///     <para xml:lang="zh-CN">创建紧凑按钮并绑定按下时执行的回调。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The button label text.</para>
        ///     <para xml:lang="zh-CN">按钮显示的标签文本。</para>
        /// </param>
        /// <param name="action">
        ///     <para xml:lang="en">The callback invoked when the button is pressed.</para>
        ///     <para xml:lang="zh-CN">按钮被按下时调用的回调。</para>
        /// </param>
        public ModSettingsMiniButton(string text, Action action)
            : this(text, action, true)
        {
        }

        internal ModSettingsMiniButton(string text, Action action, bool autoTheme)
            : this(text, action, autoTheme, null)
        {
        }

        internal ModSettingsMiniButton(string text, Action action, RitsuShellThemeScope? themeScope)
            : this(text, action, true, themeScope)
        {
        }

        private ModSettingsMiniButton(string text, Action action, bool autoTheme, RitsuShellThemeScope? themeScope)
        {
            Text = text;
            FocusMode = FocusModeEnum.All;
            MouseFilter = MouseFilterEnum.Stop;
            Flat = false;
            ClipText = true;
            if (autoTheme)
                _ = themeScope != null
                    ? RitsuShellThemeBinding.Attach(this, themeScope, ApplyTheme, applyImmediately: true)
                    : RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
            Pressed += action;
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured mini button for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的小型按钮。</para>
        /// </summary>
        public ModSettingsMiniButton()
        {
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            BeginBulkThemeOverride();
            try
            {
                AddThemeFontOverride("font", theme.Font.BodyBold);
                AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.MiniButton);
                AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_disabled_color", theme.State.DisabledText);
                AddThemeStyleboxOverride("normal", CreateStyle(theme, false));
                AddThemeStyleboxOverride("hover", CreateStyle(theme, true));
                AddThemeStyleboxOverride("pressed", CreatePressedStyle(theme));
                AddThemeStyleboxOverride("focus", CreateFocusStyle(theme));
                AddThemeStyleboxOverride("disabled", CreateStyle(theme, false, true));
                ModSettingsUiControlTheming.EnableAdaptiveButtonText(this, 10, theme.Metric.FontSize.MiniButton);
            }
            finally
            {
                EndBulkThemeOverride();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the shared mini-button surface style for the requested highlight and disabled state under the current theme.</para>
        ///     <para xml:lang="zh-CN">获取当前主题下指定高亮与禁用状态对应的共享小型按钮表面样式。</para>
        /// </summary>
        /// <param name="highlighted">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use hover/highlighted surface colors when not disabled;
        ///         <see langword="false" /> to use the default surface colors.
        ///     </para>
        ///     <para xml:lang="zh-CN">未禁用时，为 <see langword="true" /> 使用悬停高亮表面颜色；为 <see langword="false" /> 使用默认表面颜色。</para>
        /// </param>
        /// <param name="disabled">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use disabled surface colors, taking precedence over
        ///         <paramref name="highlighted" />; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时使用禁用表面颜色（优先于 <paramref name="highlighted" />）；否则为 <see langword="false" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The cached <see cref="StyleBoxFlat" /> instance; callers must not mutate it.</para>
        ///     <para xml:lang="zh-CN">缓存的 <see cref="StyleBoxFlat" /> 实例；调用方不得修改它。</para>
        /// </returns>
        public static StyleBoxFlat CreateStyle(bool highlighted, bool disabled = false)
        {
            return CreateStyle(RitsuShellTheme.Current, highlighted, disabled);
        }

        internal static StyleBoxFlat CreateStyle(RitsuShellTheme theme, bool highlighted, bool disabled = false)
        {
            var key = disabled
                ? "settings.miniButton.disabled"
                : highlighted
                    ? "settings.miniButton.highlighted"
                    : "settings.miniButton";
            return RitsuShellStyleCache.GetOrBuild(theme, key, t => BuildStyle(t, highlighted, disabled));
        }

        private static StyleBoxFlat BuildStyle(RitsuShellTheme theme, bool highlighted, bool disabled)
        {
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.stepper.layout.borderWidth", 1);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.stepper.layout.padding", 10, 5);
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(theme,
                "components.stepper.layout.cornerRadius",
                theme.State.ControlRadius);
            return new()
            {
                BgColor = disabled
                    ? theme.State.DisabledBg
                    : highlighted
                        ? theme.Component.Stepper.Hover.Bg
                        : theme.Component.Stepper.Default.Bg,
                BorderColor = disabled
                    ? theme.State.DisabledBorder
                    : highlighted
                        ? theme.Component.Stepper.Hover.Border
                        : theme.Component.Stepper.Default.Border,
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

        /// <summary>
        ///     <para xml:lang="en">Gets the shared surface style used for a pressed mini button under the current theme.</para>
        ///     <para xml:lang="zh-CN">获取当前主题下小型按钮按下状态使用的共享表面样式。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The cached pressed <see cref="StyleBoxFlat" /> instance; callers must not mutate it.</para>
        ///     <para xml:lang="zh-CN">缓存的按下状态 <see cref="StyleBoxFlat" /> 实例；调用方不得修改它。</para>
        /// </returns>
        public static StyleBoxFlat CreatePressedStyle()
        {
            return CreatePressedStyle(RitsuShellTheme.Current);
        }

        internal static StyleBoxFlat CreatePressedStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "settings.miniButton.pressed", static t =>
            {
                var style = BuildStyle(t, true, false);
                style.BgColor = t.Component.Dropdown.Pressed.Bg;
                style.BorderColor = t.Component.Dropdown.Pressed.Border;
                return style;
            });
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the shared focus overlay style for a focused mini button under the current theme.</para>
        ///     <para xml:lang="zh-CN">获取当前主题下小型按钮获得焦点时使用的共享焦点样式。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The cached focus <see cref="StyleBoxFlat" /> instance; callers must not mutate it.</para>
        ///     <para xml:lang="zh-CN">缓存的焦点 <see cref="StyleBoxFlat" /> 实例；调用方不得修改它。</para>
        /// </returns>
        public static StyleBoxFlat CreateFocusStyle()
        {
            return CreateFocusStyle(RitsuShellTheme.Current);
        }

        internal static StyleBoxFlat CreateFocusStyle(RitsuShellTheme theme)
        {
            return RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius);
        }
    }
}
