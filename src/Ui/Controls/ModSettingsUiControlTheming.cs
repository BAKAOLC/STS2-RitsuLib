using Godot;
using STS2RitsuLib.Ui.Controls;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">Provides shared Godot theme overrides and compact editor-control factories for settings UI.</para>
    ///     <para xml:lang="zh-CN">提供设置界面共用的 Godot 主题覆盖辅助方法与紧凑编辑控件工厂。</para>
    /// </summary>
    public static class ModSettingsUiControlTheming
    {
        private const string AdaptiveButtonTextEnabledMeta = "ritsulib_adaptive_button_text";
        private const string AdaptiveButtonTextMaximumMeta = "ritsulib_adaptive_button_text_maximum";
        private const string AdaptiveButtonTextMinimumMeta = "ritsulib_adaptive_button_text_minimum";
        private const string DisabledOpacityTokenPath = "semantic.state.disabled.opacity";
        private const float DisabledOpacityFallback = 0.78f;

        internal static void EnableAdaptiveButtonText(Button button, int minimumFontSize, int maximumFontSize)
        {
            ArgumentNullException.ThrowIfNull(button);
            if (minimumFontSize < 1 || maximumFontSize < minimumFontSize)
                throw new ArgumentOutOfRangeException(nameof(minimumFontSize));
            var alreadyEnabled = button.HasMeta(AdaptiveButtonTextEnabledMeta);
            button.SetMeta(AdaptiveButtonTextEnabledMeta, true);
            button.SetMeta(AdaptiveButtonTextMinimumMeta, minimumFontSize);
            button.SetMeta(AdaptiveButtonTextMaximumMeta, maximumFontSize);
            button.ClipText = true;
            if (alreadyEnabled)
            {
                RefreshAdaptiveButtonText(button);
                return;
            }

            button.Resized += () => RefreshAdaptiveButtonText(button);
            button.Ready += () => RefreshAdaptiveButtonText(button);
            RefreshAdaptiveButtonText(button);
        }

        internal static void RefreshAdaptiveButtonText(Button button)
        {
            if (!GodotObject.IsInstanceValid(button) || !button.HasMeta(AdaptiveButtonTextEnabledMeta))
                return;
            var minimumFontSize = button.GetMeta(AdaptiveButtonTextMinimumMeta).AsInt32();
            var maximumFontSize = button.GetMeta(AdaptiveButtonTextMaximumMeta).AsInt32();
            var font = button.GetThemeFont("font");
            var available = button.Size;
            if (button.GetThemeStylebox("normal") is StyleBoxFlat style)
            {
                available.X -= style.ContentMarginLeft + style.ContentMarginRight;
                available.Y -= style.ContentMarginTop + style.ContentMarginBottom;
            }

            if (button.Icon != null)
                available.X -= button.Icon.GetWidth() + button.GetThemeConstant("h_separation");
            if (available.X <= 1f || available.Y <= 1f)
            {
                button.AddThemeFontSizeOverride("font_size", maximumFontSize);
                return;
            }

            var fontSize = maximumFontSize;
            while (fontSize > minimumFontSize &&
                   (font.GetStringSize(button.Text, HorizontalAlignment.Left, -1f, fontSize).X > available.X ||
                    font.GetHeight(fontSize) > available.Y))
                fontSize--;
            if (button.GetThemeFontSize("font_size") != fontSize)
                button.AddThemeFontSizeOverride("font_size", fontSize);
        }

        internal static Color ResolveDisabledForeground(Color foreground)
        {
            return ResolveDisabledForeground(RitsuShellTheme.Current, foreground);
        }

        internal static Color ResolveDisabledForeground(RitsuShellTheme theme, Color foreground)
        {
            var opacity = theme.TryGetNumber(DisabledOpacityTokenPath, out var resolved) &&
                          resolved is > 0.05 and <= 1.0
                ? (float)resolved
                : theme.State.DisabledOpacity > 0.05f
                    ? theme.State.DisabledOpacity
                    : DisabledOpacityFallback;
            return new(foreground.R, foreground.G, foreground.B, foreground.A * opacity);
        }

        internal static void ApplyThemeDefaultMinSize(
            Control control,
            ref Vector2 lastThemeMinSize,
            ref bool hasThemeMinSize,
            Vector2 themeMinSize)
        {
            if (hasThemeMinSize && !control.CustomMinimumSize.IsEqualApprox(lastThemeMinSize))
                return;

            control.CustomMinimumSize = themeMinSize;
            lastThemeMinSize = themeMinSize;
            hasThemeMinSize = true;
        }

        internal static StyleBoxFlat GetDisabledSurfaceStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "chrome.surface.disabled", static t =>
            {
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.surface.layout.cornerRadius", t.State.ControlRadius);
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.surface.layout.borderWidth", 1);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.surface.layout.padding", 12, 8);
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

        internal static StyleBoxFlat CreateInvalidEntryFieldStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "chrome.entryField.invalid", static t =>
            {
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.entryField.layout.cornerRadius", t.State.ControlRadius);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.entryField.layout.padding", 12, 8);
                return new()
                {
                    BgColor = t.Surface.Entry.Bg,
                    BorderColor = t.State.Danger,
                    BorderWidthLeft = 2,
                    BorderWidthTop = 2,
                    BorderWidthRight = 2,
                    BorderWidthBottom = 2,
                    CornerRadiusTopLeft = cornerRadii.TopLeft,
                    CornerRadiusTopRight = cornerRadii.TopRight,
                    CornerRadiusBottomRight = cornerRadii.BottomRight,
                    CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                    ShadowColor = new(t.State.Danger.R, t.State.Danger.G, t.State.Danger.B, 0.28f),
                    ShadowSize = 3,
                    ContentMarginLeft = padding.Left,
                    ContentMarginTop = padding.Top,
                    ContentMarginRight = padding.Right,
                    ContentMarginBottom = padding.Bottom,
                };
            });
        }

        internal static void ApplyInteractiveSurfaceButtonStates(BaseButton control, RitsuShellTheme theme)
        {
            var normal = RitsuShellChromeStyles.CreateSurfaceStyle();
            var hover = RitsuShellStyleCache.GetOrBuild(theme, "chrome.surface.hover", static t =>
            {
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.surface.layout.cornerRadius", t.State.ControlRadius);
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.surface.layout.borderWidth", 1);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.surface.layout.padding", 12, 8);
                return new()
                {
                    BgColor = t.Component.Dropdown.Hover.Bg,
                    BorderColor = t.Component.Dropdown.Hover.Border,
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
            var pressed = RitsuShellStyleCache.GetOrBuild(theme, "chrome.surface.pressed", static t =>
            {
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.surface.layout.cornerRadius", t.State.ControlRadius);
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.surface.layout.borderWidth", 1);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.surface.layout.padding", 12, 8);
                return new()
                {
                    BgColor = t.Component.Dropdown.Pressed.Bg,
                    BorderColor = t.Component.Dropdown.Pressed.Border,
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
            var focus = RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius);
            var disabled = GetDisabledSurfaceStyle(theme);
            control.AddThemeStyleboxOverride("normal", normal);
            control.AddThemeStyleboxOverride("hover", hover);
            control.AddThemeStyleboxOverride("pressed", pressed);
            control.AddThemeStyleboxOverride("focus", focus);
            control.AddThemeStyleboxOverride("disabled", disabled);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies themed interactive surface styles to a button's normal, hover, pressed, focus, and disabled
        ///         states.
        ///     </para>
        ///     <para xml:lang="zh-CN">为按钮的常态、悬停、按下、焦点与禁用状态应用主题交互表面样式。</para>
        /// </summary>
        /// <param name="control">
        ///     <para xml:lang="en">The button to style.</para>
        ///     <para xml:lang="zh-CN">要设置样式的按钮。</para>
        /// </param>
        public static void ApplyUniformSurfaceButtonStates(BaseButton control)
        {
            control.BeginBulkThemeOverride();
            try
            {
                ApplyInteractiveSurfaceButtonStates(control, RitsuShellTheme.Current);
            }
            finally
            {
                control.EndBulkThemeOverride();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies themed swatch-frame styles to the normal, hover, pressed, focus, and disabled states of a
        ///         <see cref="ColorPickerButton" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see cref="ColorPickerButton" /> 的常态、悬停、按下、焦点与禁用状态应用主题色样边框样式。</para>
        /// </summary>
        /// <param name="picker">
        ///     <para xml:lang="en">The color-picker button to style.</para>
        ///     <para xml:lang="zh-CN">要设置样式的颜色选择按钮。</para>
        /// </param>
        public static void ApplyColorPickerSwatchButtonChrome(ColorPickerButton picker)
        {
            ApplyColorPickerSwatchButtonChrome(picker, RitsuShellTheme.Current);
        }

        internal static void ApplyColorPickerSwatchButtonChrome(ColorPickerButton picker, RitsuShellTheme theme)
        {
            var normal = RitsuShellChromeStyles.CreateColorPickerSwatchFrameStyle();
            var hover = RitsuShellStyleCache.GetOrBuild(theme, "chrome.colorSwatch.hover", static t =>
            {
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.colorSwatch.layout.cornerRadius", t.State.ControlRadius);
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.colorSwatch.layout.borderWidth",
                    1);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.colorSwatch.layout.padding", 5);
                return new()
                {
                    BgColor = t.Component.Dropdown.Hover.Bg,
                    BorderColor = t.State.Accent,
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
            var focus = RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius);
            picker.BeginBulkThemeOverride();
            try
            {
                picker.AddThemeStyleboxOverride("normal", normal);
                picker.AddThemeStyleboxOverride("hover", hover);
                picker.AddThemeStyleboxOverride("pressed", hover);
                picker.AddThemeStyleboxOverride("focus", focus);
                picker.AddThemeStyleboxOverride("disabled", normal);
            }
            finally
            {
                picker.EndBulkThemeOverride();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Applies the settings font, colors, caret styling, and framed value-field states to a <see cref="LineEdit" />.</para>
        ///     <para xml:lang="zh-CN">将设置界面的字体、配色、光标样式及带框数值字段状态应用到 <see cref="LineEdit" />。</para>
        /// </summary>
        /// <param name="edit">
        ///     <para xml:lang="en">The single-line text editor to style.</para>
        ///     <para xml:lang="zh-CN">要设置样式的单行文本编辑器。</para>
        /// </param>
        /// <param name="font">
        ///     <para xml:lang="en">The font used for the editor text.</para>
        ///     <para xml:lang="zh-CN">编辑器文本使用的字体。</para>
        /// </param>
        /// <param name="fontSize">
        ///     <para xml:lang="en">The editor text font size.</para>
        ///     <para xml:lang="zh-CN">编辑器文本的字号。</para>
        /// </param>
        public static void ApplyEntryLineEditValueFieldTheme(LineEdit edit, Font font, int fontSize = 17)
        {
            ApplyEntryLineEditValueFieldThemeCore(edit, font, fontSize, RitsuShellTheme.Current);
        }

        internal static void ApplyEntryLineEditValueFieldThemeCore(
            LineEdit edit,
            Font font,
            int fontSize,
            RitsuShellTheme theme)
        {
            var normal = RitsuShellChromeStyles.CreateEntryFieldFrameStyle(false);
            var emphasis = RitsuShellChromeStyles.CreateEntryFieldFrameStyle(true);
            var readOnly = GetDisabledSurfaceStyle(theme);
            edit.BeginBulkThemeOverride();
            try
            {
                edit.AddThemeFontOverride("font", font);
                edit.AddThemeFontSizeOverride("font_size", fontSize);
                edit.AddThemeColorOverride("font_color", theme.Text.RichBody);
                edit.AddThemeColorOverride("font_uneditable_color", theme.State.DisabledText);
                edit.AddThemeColorOverride("font_placeholder_color",
                    theme.Text.LabelSecondary.Lerp(normal.BgColor, 0.25f));
                edit.AddThemeColorOverride("caret_color", theme.Text.RichBody);
                edit.AddThemeConstantOverride("caret_width", 2);
                edit.AddThemeStyleboxOverride("normal", normal);
                edit.AddThemeStyleboxOverride("hover", emphasis);
                edit.AddThemeStyleboxOverride("focus", emphasis);
                edit.AddThemeStyleboxOverride("read_only", readOnly);
            }
            finally
            {
                edit.EndBulkThemeOverride();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Applies the settings font, colors, caret styling, and framed value-field states to a <see cref="TextEdit" />.</para>
        ///     <para xml:lang="zh-CN">将设置界面的字体、配色、光标样式及带框数值字段状态应用到 <see cref="TextEdit" />。</para>
        /// </summary>
        /// <param name="edit">
        ///     <para xml:lang="en">The multiline text editor to style.</para>
        ///     <para xml:lang="zh-CN">要设置样式的多行文本编辑器。</para>
        /// </param>
        /// <param name="font">
        ///     <para xml:lang="en">The font used for the editor text.</para>
        ///     <para xml:lang="zh-CN">编辑器文本使用的字体。</para>
        /// </param>
        /// <param name="fontSize">
        ///     <para xml:lang="en">The editor text font size.</para>
        ///     <para xml:lang="zh-CN">编辑器文本的字号。</para>
        /// </param>
        public static void ApplyEntryTextEditValueFieldTheme(TextEdit edit, Font font, int fontSize = 17)
        {
            var t = RitsuShellTheme.Current;
            var normal = RitsuShellChromeStyles.CreateEntryFieldFrameStyle(false);
            var emphasis = RitsuShellChromeStyles.CreateEntryFieldFrameStyle(true);
            var readOnly = GetDisabledSurfaceStyle(t);
            edit.BeginBulkThemeOverride();
            try
            {
                edit.AddThemeFontOverride("font", font);
                edit.AddThemeFontSizeOverride("font_size", fontSize);
                edit.AddThemeColorOverride("font_color", t.Text.RichBody);
                edit.AddThemeColorOverride("font_readonly_color", t.State.DisabledText);
                edit.AddThemeColorOverride("font_placeholder_color",
                    t.Text.LabelSecondary.Lerp(normal.BgColor, 0.25f));
                edit.AddThemeColorOverride("caret_color", t.Text.RichBody);
                edit.AddThemeConstantOverride("caret_width", 2);
                edit.AddThemeStyleboxOverride("normal", normal);
                edit.AddThemeStyleboxOverride("hover", emphasis);
                edit.AddThemeStyleboxOverride("focus", emphasis);
                edit.AddThemeStyleboxOverride("read_only", readOnly);
            }
            finally
            {
                edit.EndBulkThemeOverride();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Applies settings fonts, colors, spacing, panel, and hover styles to a <see cref="PopupMenu" />.</para>
        ///     <para xml:lang="zh-CN">将设置界面的字体、配色、间距、面板与悬停样式应用到 <see cref="PopupMenu" />。</para>
        /// </summary>
        /// <param name="popup">
        ///     <para xml:lang="en">The popup menu to style.</para>
        ///     <para xml:lang="zh-CN">要设置样式的弹出菜单。</para>
        /// </param>
        /// <param name="fontSize">
        ///     <para xml:lang="en">The font size used by menu items.</para>
        ///     <para xml:lang="zh-CN">菜单项使用的字号。</para>
        /// </param>
        public static void ApplyPopupMenuListTheme(PopupMenu popup, int fontSize)
        {
            var t = RitsuShellTheme.Current;
            popup.BeginBulkThemeOverride();
            try
            {
                popup.AddThemeFontOverride("font", t.Font.Body);
                popup.AddThemeFontSizeOverride("font_size", fontSize);
                popup.AddThemeColorOverride("font_color", t.Text.DropdownRow);
                popup.AddThemeColorOverride("font_hover_color", t.Text.HoverHighlight);
                popup.AddThemeColorOverride("font_disabled_color", t.State.DisabledText);
                popup.AddThemeConstantOverride("v_separation",
                    RitsuShellThemeLayoutResolver.ResolveInt(t, "components.dropdown.layout.popup.vSeparation", 12));
                popup.AddThemeConstantOverride("h_separation",
                    RitsuShellThemeLayoutResolver.ResolveInt(t, "components.dropdown.layout.popup.hSeparation", 10));
                popup.AddThemeStyleboxOverride("panel", RitsuShellChromeStyles.CreateListShellStyle());
                popup.AddThemeStyleboxOverride("hover", ModSettingsMiniButton.CreateStyle(true));
            }
            finally
            {
                popup.EndBulkThemeOverride();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a horizontal container populated with the supplied segmented buttons using themed spacing.</para>
        ///     <para xml:lang="zh-CN">创建包含所给分段按钮并采用主题间距的水平容器。</para>
        /// </summary>
        /// <param name="buttons">
        ///     <para xml:lang="en">The buttons to add to the row in order.</para>
        ///     <para xml:lang="zh-CN">按顺序添加到行中的按钮。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A configured <see cref="HBoxContainer" /> containing <paramref name="buttons" />.</para>
        ///     <para xml:lang="zh-CN">包含 <paramref name="buttons" /> 的水平容器。</para>
        /// </returns>
        public static HBoxContainer CreateSegmentedButtonRow(params Button[] buttons)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.segmented.layout.rowSeparation", 8));
            foreach (var button in buttons)
                row.AddChild(button);
            return row;
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a horizontally expanding toggle button sized for segmented controls and bound to the current theme.</para>
        ///     <para xml:lang="zh-CN">创建适配分段控件尺寸、可水平扩展并绑定当前主题的切换按钮。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The button label text.</para>
        ///     <para xml:lang="zh-CN">按钮显示的标签文本。</para>
        /// </param>
        /// <param name="pressed">
        ///     <para xml:lang="en"><see langword="true" /> to initialize the button as pressed; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时初始处于按下状态；否则为 <see langword="false" />。</para>
        /// </param>
        /// <param name="group">
        ///     <para xml:lang="en">Optional <see cref="ButtonGroup" /> controlling exclusive selection, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用于控制互斥选中的可选 <see cref="ButtonGroup" />；可为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured segmented toggle button.</para>
        ///     <para xml:lang="zh-CN">配置完成的分段切换按钮。</para>
        /// </returns>
        public static Button CreateSegmentedToggleButton(string text, bool pressed, ButtonGroup? group = null)
        {
            var button = new ModSettingsGamepadCompatibleButton
            {
                Text = text,
                ToggleMode = true,
                ButtonGroup = group,
                ButtonPressed = pressed,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.toggle.layout.segmented.minSize",
                    new(0f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight)),
            };
            WireSettingsToggleButtonBehavior(button, true);
            return button;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a horizontally expanding settings toggle button whose style tracks its pressed, hover, focus,
        ///         and theme state.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建可水平扩展的设置切换按钮，其样式会随开启、悬停、焦点与主题变化自动更新。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The button label text.</para>
        ///     <para xml:lang="zh-CN">按钮显示的标签文本。</para>
        /// </param>
        /// <param name="pressed">
        ///     <para xml:lang="en"><see langword="true" /> to initialize the toggle as on; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时初始处于开启状态；否则为 <see langword="false" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured settings toggle button.</para>
        ///     <para xml:lang="zh-CN">配置完成的设置切换按钮。</para>
        /// </returns>
        public static Button CreateSettingsToggleButton(string text, bool pressed)
        {
            var button = new ModSettingsGamepadCompatibleButton
            {
                Text = text,
                ToggleMode = true,
                ButtonPressed = pressed,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.toggle.layout.settings.minSize",
                    new(0f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight)),
            };
            WireSettingsToggleButtonBehavior(button, true);
            return button;
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a start-aligned settings toggle button sized for list headers and other dense layouts.</para>
        ///     <para xml:lang="zh-CN">创建靠起始侧对齐、适用于列表标题等紧凑布局的设置切换按钮。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The button label text.</para>
        ///     <para xml:lang="zh-CN">按钮显示的标签文本。</para>
        /// </param>
        /// <param name="pressed">
        ///     <para xml:lang="en"><see langword="true" /> to initialize the toggle as on; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时初始处于开启状态；否则为 <see langword="false" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured compact settings toggle button.</para>
        ///     <para xml:lang="zh-CN">配置完成的紧凑设置切换按钮。</para>
        /// </returns>
        public static Button CreateCompactSettingsToggleButton(string text, bool pressed)
        {
            return CreateCompactSettingsToggleButton(text, pressed, themeScope: null);
        }

        internal static Button CreateCompactSettingsToggleButton(
            string text,
            bool pressed,
            RitsuShellThemeScope? themeScope)
        {
            var initialTheme = themeScope?.Current ?? RitsuShellTheme.Current;
            var button = new ModSettingsGamepadCompatibleButton
            {
                Text = text,
                ToggleMode = true,
                ButtonPressed = pressed,
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    initialTheme,
                    "components.toggle.layout.compact.minSize",
                    new(110f, initialTheme.Metric.Entry.ValueMinHeight)),
            };
            WireSettingsToggleButtonBehavior(button, false, themeScope);
            return button;
        }

        private static void WireSettingsToggleButtonBehavior(
            Button button,
            bool adaptiveText,
            RitsuShellThemeScope? themeScope = null)
        {
            var hovered = false;
            var focused = false;
            var initialTheme = themeScope?.Current ?? RitsuShellTheme.Current;

            if (adaptiveText)
                EnableAdaptiveButtonText(button, 11, initialTheme.Metric.FontSize.Button);

            ApplySettingsToggleButtonStyle(button, button.ButtonPressed, false, initialTheme);
            button.Toggled += _ => Refresh();
            button.MouseEntered += () =>
            {
                hovered = true;
                Refresh();
            };
            button.MouseExited += () =>
            {
                hovered = false;
                Refresh();
            };
            button.FocusEntered += () =>
            {
                focused = true;
                Refresh();
            };
            button.FocusExited += () =>
            {
                focused = false;
                Refresh();
            };

            if (themeScope != null)
                RitsuShellThemeBinding.Attach(button, themeScope, Apply);
            else
                RitsuShellThemeBinding.Attach(button, Apply);
            return;

            void Apply(RitsuShellTheme theme)
            {
                if (adaptiveText)
                    EnableAdaptiveButtonText(button, 11, theme.Metric.FontSize.Button);
                ApplySettingsToggleButtonStyle(button, button.ButtonPressed, hovered || focused, theme);
            }

            void Refresh()
            {
                if (!GodotObject.IsInstanceValid(button))
                    return;
                ApplySettingsToggleButtonStyle(
                    button,
                    button.ButtonPressed,
                    hovered || focused,
                    themeScope?.Current ?? RitsuShellTheme.Current);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a horizontally expanding <see cref="ModSettingsToggleControl" /> sized for a compact editor field.</para>
        ///     <para xml:lang="zh-CN">创建适配紧凑编辑字段尺寸、可水平扩展的 <see cref="ModSettingsToggleControl" />。</para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en"><see langword="true" /> to start in the on state; <see langword="false" /> for the off state.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时初始为开启状态；为 <see langword="false" /> 时初始为关闭状态。</para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">Callback invoked with the new state when the user toggles the control.</para>
        ///     <para xml:lang="zh-CN">用户切换控件后以新状态调用的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured toggle control.</para>
        ///     <para xml:lang="zh-CN">配置完成的开关控件。</para>
        /// </returns>
        public static ModSettingsToggleControl CreateCompactStateToggle(bool initialValue, Action<bool> onChanged)
        {
            return new(initialValue, onChanged)
            {
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.toggle.layout.compactState.minSize",
                    new(0f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight)),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">Stacks an inline description label above an editor control for compact layouts.</para>
        ///     <para xml:lang="zh-CN">将行内说明标签置于编辑控件上方，组成适用于紧凑布局的字段容器。</para>
        /// </summary>
        /// <param name="labelText">
        ///     <para xml:lang="en">The label shown above the editor.</para>
        ///     <para xml:lang="zh-CN">显示在编辑控件上方的说明标签文本。</para>
        /// </param>
        /// <param name="editor">
        ///     <para xml:lang="en">The editor placed below the label.</para>
        ///     <para xml:lang="zh-CN">放置在标签下方的编辑控件。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A vertical container holding the label and <paramref name="editor" />.</para>
        ///     <para xml:lang="zh-CN">包含标签与 <paramref name="editor" /> 的垂直容器。</para>
        /// </returns>
        public static Control CreateCompactEditorField(string labelText, Control editor)
        {
            var wrapper = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            wrapper.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.editor.layout.fieldSeparation", 6));
            wrapper.AddChild(RitsuControlFactory.CreateInlineDescription(labelText));
            wrapper.AddChild(editor);
            return wrapper;
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a themed <see cref="GridContainer" /> populated with the supplied editor controls.</para>
        ///     <para xml:lang="zh-CN">创建包含所给编辑控件并采用主题间距的 <see cref="GridContainer" />。</para>
        /// </summary>
        /// <param name="columns">
        ///     <para xml:lang="en">The number of grid columns.</para>
        ///     <para xml:lang="zh-CN">网格的列数。</para>
        /// </param>
        /// <param name="controls">
        ///     <para xml:lang="en">The controls to add to the grid in order.</para>
        ///     <para xml:lang="zh-CN">按顺序添加到网格中的控件。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The populated grid container.</para>
        ///     <para xml:lang="zh-CN">填充后的网格容器。</para>
        /// </returns>
        public static Control CreateCompactEditorRow(int columns, params Control[] controls)
        {
            var grid = new GridContainer
            {
                Columns = columns,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            grid.AddThemeConstantOverride("h_separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.editor.layout.gridHSeparation", 8));
            grid.AddThemeConstantOverride("v_separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.editor.layout.gridVSeparation", 8));
            foreach (var control in controls)
                grid.AddChild(control);
            return grid;
        }

        /// <summary>
        ///     <para xml:lang="en">Stacks an inline description label above a toggle control for compact layouts.</para>
        ///     <para xml:lang="zh-CN">将行内说明标签置于开关控件上方，组成适用于紧凑布局的字段容器。</para>
        /// </summary>
        /// <param name="labelText">
        ///     <para xml:lang="en">The label shown above the toggle.</para>
        ///     <para xml:lang="zh-CN">显示在开关控件上方的说明标签文本。</para>
        /// </param>
        /// <param name="toggle">
        ///     <para xml:lang="en">The toggle placed below the label.</para>
        ///     <para xml:lang="zh-CN">放置在标签下方的开关控件。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A vertical container holding the label and <paramref name="toggle" />.</para>
        ///     <para xml:lang="zh-CN">包含标签与 <paramref name="toggle" /> 的垂直容器。</para>
        /// </returns>
        public static Control CreateCompactToggleField(string labelText, Control toggle)
        {
            return CreateCompactEditorField(labelText, toggle);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a three-column themed grid populated with the supplied toggle fields.</para>
        ///     <para xml:lang="zh-CN">创建包含所给开关字段并采用主题间距的三列网格容器。</para>
        /// </summary>
        /// <param name="controls">
        ///     <para xml:lang="en">The toggle fields to add to the grid in order.</para>
        ///     <para xml:lang="zh-CN">按顺序添加到网格中的开关字段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The populated three-column grid container.</para>
        ///     <para xml:lang="zh-CN">填充后的三列网格容器。</para>
        /// </returns>
        public static Control CreateCompactToggleRow(params Control[] controls)
        {
            return CreateCompactEditorRow(3, controls);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a themed single-line text editor prefilled with initial text.</para>
        ///     <para xml:lang="zh-CN">创建绑定当前主题并预填初始文本的单行文本编辑器。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The initial text assigned to the editor.</para>
        ///     <para xml:lang="zh-CN">设置到编辑器中的初始文本。</para>
        /// </param>
        /// <param name="placeholder">
        ///     <para xml:lang="en">The placeholder shown while the field is empty.</para>
        ///     <para xml:lang="zh-CN">字段为空时显示的占位文本。</para>
        /// </param>
        /// <param name="width">
        ///     <para xml:lang="en">The fallback minimum width in pixels when not overridden by the theme.</para>
        ///     <para xml:lang="zh-CN">主题未覆盖时使用的回退最小宽度（像素）。</para>
        /// </param>
        /// <param name="height">
        ///     <para xml:lang="en">The fallback minimum height in pixels when not overridden by the theme.</para>
        ///     <para xml:lang="zh-CN">主题未覆盖时使用的回退最小高度（像素）。</para>
        /// </param>
        /// <param name="fontSize">
        ///     <para xml:lang="en">The editor text font size.</para>
        ///     <para xml:lang="zh-CN">编辑器文本的字号。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured <see cref="LineEdit" /> control.</para>
        ///     <para xml:lang="zh-CN">配置完成的 <see cref="LineEdit" /> 控件。</para>
        /// </returns>
        public static LineEdit CreateStyledLineEdit(string text, string placeholder, float width = 220f,
            float height = 44f,
            int fontSize = 17)
        {
            var edit = CreateStyledLineEdit(placeholder, width, height, fontSize);
            edit.Text = text;
            return edit;
        }

        /// <summary>
        ///     <para xml:lang="en">Applies settings toggle fonts, colors, and state styles matching the specified toggle and emphasis state.</para>
        ///     <para xml:lang="zh-CN">根据指定的开关与强调状态，为切换按钮应用设置界面的字体、配色和状态样式。</para>
        /// </summary>
        /// <param name="button">
        ///     <para xml:lang="en">The toggle button to style.</para>
        ///     <para xml:lang="zh-CN">要设置样式的切换按钮。</para>
        /// </param>
        /// <param name="on">
        ///     <para xml:lang="en"><see langword="true" /> to style the button as on; <see langword="false" /> for the off state.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时按开启状态设置样式；为 <see langword="false" /> 时按关闭状态设置样式。</para>
        /// </param>
        /// <param name="hovered">
        ///     <para xml:lang="en"><see langword="true" /> to use the emphasized hover or focus appearance; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时使用强调的悬停或焦点外观；否则为 <see langword="false" />。</para>
        /// </param>
        public static void ApplySettingsToggleButtonStyle(Button button, bool on, bool hovered)
        {
            ApplySettingsToggleButtonStyle(button, on, hovered, RitsuShellTheme.Current);
        }

        internal static void ApplySettingsToggleButtonStyle(
            Button button,
            bool on,
            bool hovered,
            RitsuShellTheme theme)
        {
            button.BeginBulkThemeOverride();
            try
            {
                button.AddThemeFontOverride("font", theme.Font.BodyBold);
                button.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.Button);
                button.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                button.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                button.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                button.AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                button.AddThemeColorOverride("font_disabled_color", theme.State.DisabledText);
                button.AddThemeStyleboxOverride("normal", CreateSettingsToggleButtonStyle(theme, on, hovered));
                button.AddThemeStyleboxOverride("hover", CreateSettingsToggleButtonStyle(theme, on, true));
                button.AddThemeStyleboxOverride("pressed", CreateSettingsToggleButtonStyle(theme, true, true));
                button.AddThemeStyleboxOverride("focus",
                    RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius));
                button.AddThemeStyleboxOverride("disabled", CreateSettingsToggleButtonDisabledStyle(theme));
                RefreshAdaptiveButtonText(button);
            }
            finally
            {
                button.EndBulkThemeOverride();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the cached flat style for a settings toggle button's on and emphasis state.</para>
        ///     <para xml:lang="zh-CN">获取设置切换按钮在指定开关与强调状态下的缓存扁平样式。</para>
        /// </summary>
        /// <param name="on">
        ///     <para xml:lang="en"><see langword="true" /> for the on state; <see langword="false" /> for the off state.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时对应开启状态；为 <see langword="false" /> 时对应关闭状态。</para>
        /// </param>
        /// <param name="hovered">
        ///     <para xml:lang="en"><see langword="true" /> for the emphasized hover or focus appearance; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时对应强调的悬停或焦点外观；否则为 <see langword="false" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The cached shared <see cref="StyleBoxFlat" /> instance; callers must not mutate it.</para>
        ///     <para xml:lang="zh-CN">缓存的共享 <see cref="StyleBoxFlat" /> 实例；调用方不得修改。</para>
        /// </returns>
        public static StyleBoxFlat CreateSettingsToggleButtonStyle(bool on, bool hovered)
        {
            return CreateSettingsToggleButtonStyle(RitsuShellTheme.Current, on, hovered);
        }

        private static StyleBoxFlat CreateSettingsToggleButtonStyle(RitsuShellTheme theme, bool on, bool hovered)
        {
            var key = (on, hovered) switch
            {
                (true, true) => "toggle.on.hover",
                (true, false) => "toggle.on",
                (false, true) => "toggle.off.hover",
                _ => "toggle.off",
            };
            return RitsuShellStyleCache.GetOrBuild(theme, key, t => BuildSettingsToggleButtonStyle(t, on, hovered));
        }

        private static StyleBoxFlat BuildSettingsToggleButtonStyle(RitsuShellTheme theme, bool on, bool hovered)
        {
            var borderColor =
                on
                    ? theme.Component.Toggle.On.Border
                    : hovered
                        ? theme.State.Accent
                        : theme.Component.Toggle.Off.Border;
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.toggle.layout.borderWidth", 2);
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(theme,
                "components.toggle.layout.cornerRadius",
                theme.State.ControlRadius);
            var shadowSize = hovered
                ? RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.toggle.layout.shadowSizeHover", 4)
                : RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.toggle.layout.shadowSize", 0);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.toggle.layout.padding", 14, 8);
            return new()
            {
                BgColor = on
                    ? theme.Component.Toggle.On.Bg
                    : hovered
                        ? theme.Component.Toggle.OffHover.Bg
                        : theme.Component.Toggle.Off.Bg,
                BorderColor = borderColor,
                BorderWidthLeft = border.Left,
                BorderWidthTop = border.Top,
                BorderWidthRight = border.Right,
                BorderWidthBottom = border.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                ShadowColor = hovered
                    ? new(borderColor.R, borderColor.G, borderColor.B, 0.28f)
                    : theme.Component.Toggle.Shadow,
                ShadowSize = shadowSize,
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }

        private static StyleBoxFlat CreateSettingsToggleButtonDisabledStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "toggle.button.disabled", static t =>
            {
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.toggle.layout.borderWidthDisabled", 2);
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.toggle.layout.cornerRadius", t.State.ControlRadius);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.toggle.layout.padding", 14, 8);
                return new()
                {
                    BgColor = t.Component.Toggle.Disabled.Bg,
                    BorderColor = t.Component.Toggle.Disabled.Border,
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

        /// <summary>
        ///     <para xml:lang="en">Creates an empty themed single-line text editor with a placeholder and theme-resolved minimum size.</para>
        ///     <para xml:lang="zh-CN">创建带占位文本、按主题解析最小尺寸并绑定实时主题的空单行文本编辑器。</para>
        /// </summary>
        /// <param name="placeholder">
        ///     <para xml:lang="en">The placeholder shown while the field is empty.</para>
        ///     <para xml:lang="zh-CN">字段为空时显示的占位文本。</para>
        /// </param>
        /// <param name="width">
        ///     <para xml:lang="en">The fallback minimum width in pixels when not overridden by the theme.</para>
        ///     <para xml:lang="zh-CN">主题未覆盖时使用的回退最小宽度（像素）。</para>
        /// </param>
        /// <param name="height">
        ///     <para xml:lang="en">The fallback minimum height in pixels when not overridden by the theme.</para>
        ///     <para xml:lang="zh-CN">主题未覆盖时使用的回退最小高度（像素）。</para>
        /// </param>
        /// <param name="fontSize">
        ///     <para xml:lang="en">The editor text font size.</para>
        ///     <para xml:lang="zh-CN">编辑器文本的字号。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured <see cref="LineEdit" /> control.</para>
        ///     <para xml:lang="zh-CN">配置完成的 <see cref="LineEdit" /> 控件。</para>
        /// </returns>
        public static LineEdit CreateStyledLineEdit(string placeholder, float width = 220f, float height = 44f,
            int fontSize = 17)
        {
            var edit = new LineEdit
            {
                PlaceholderText = placeholder,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.entryField.layout.styledLineEdit.minSize",
                    new(width, height)),
            };
            RitsuShellThemeBinding.Attach(edit,
                theme => ApplyEntryLineEditValueFieldThemeCore(edit, theme.Font.Body, fontSize, theme),
                applyImmediately: true);
            return edit;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies the settings vertical scrollbar track, grabber states, width, separation, and optional minimum
        ///         grabber length to a <see cref="ScrollContainer" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">将设置界面的垂直滚动条轨道、滑块状态、宽度、间距及可选滑块最小长度应用到 <see cref="ScrollContainer" />。</para>
        /// </summary>
        /// <param name="container">
        ///     <para xml:lang="en">The scroll container to style.</para>
        ///     <para xml:lang="zh-CN">要设置样式的滚动容器。</para>
        /// </param>
        public static void ApplySettingsScrollContainerTheme(ScrollContainer container)
        {
            ApplySettingsScrollContainerTheme(container, RitsuShellTheme.Current);
        }

        internal static void ApplySettingsScrollContainerTheme(ScrollContainer container, RitsuShellTheme theme)
        {
            ApplySettingsScrollContainerThemeCore(
                container,
                theme,
                "components.scrollbar.layout.size",
                8,
                "components.scrollbar.layout.scrollbarVSeparation",
                0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Calculates the right content gutter from theme defaults and, when available, the scroll
        ///         container's actual scrollbar width and separation.
        ///     </para>
        ///     <para xml:lang="zh-CN">根据主题默认值以及可用时滚动容器的实际滚动条宽度与间距，计算内容区右侧留白。</para>
        /// </summary>
        /// <param name="container">
        ///     <para xml:lang="en">The themed scroll container, or <see langword="null" /> to calculate from theme defaults only.</para>
        ///     <para xml:lang="zh-CN">已应用主题的滚动容器；传入 <see langword="null" /> 时仅按主题默认值计算。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The required non-negative right gutter in pixels.</para>
        ///     <para xml:lang="zh-CN">所需的非负右侧留白宽度（像素）。</para>
        /// </returns>
        public static int ResolveSettingsScrollContentRightGutter(ScrollContainer? container)
        {
            return ResolveSettingsScrollContentRightGutter(container, RitsuShellTheme.Current);
        }

        internal static int ResolveSettingsScrollContentRightGutter(ScrollContainer? container, RitsuShellTheme theme)
        {
            const string gutterToken = "components.scrollbar.layout.contentRightGutter";
            const string sizeToken = "components.scrollbar.layout.size";
            const string separationToken = "components.scrollbar.layout.scrollbarVSeparation";

            var themedSize = RitsuShellThemeLayoutResolver.ResolveInt(theme, sizeToken, 8);
            var themedSeparation = RitsuShellThemeLayoutResolver.ResolveInt(theme, separationToken, 0);
            var themedGutter = RitsuShellThemeLayoutResolver.ResolveInt(theme, gutterToken,
                themedSize + themedSeparation);
            var nonBarGutter = Mathf.Max(0, themedGutter - themedSize - themedSeparation);

            if (container == null || !GodotObject.IsInstanceValid(container))
                return themedGutter;

            var actualSeparation = Mathf.Max(0, container.GetThemeConstant("scrollbar_v_separation"));
            var actualSize = (float)themedSize;
            var vScrollBar = container.GetVScrollBar();
            if (GodotObject.IsInstanceValid(vScrollBar))
                actualSize = Mathf.Max(actualSize, Mathf.Max(vScrollBar.CustomMinimumSize.X, vScrollBar.Size.X));

            return Mathf.CeilToInt(Mathf.Max(0f, actualSize + actualSeparation + nonBarGutter));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies the settings vertical scrollbar theme using dropdown-specific width and separation tokens,
        ///         falling back to global scrollbar tokens when unspecified.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用下拉列表专用的宽度与间距主题项为 <see cref="ScrollContainer" /> 应用设置滚动条主题，未指定时回退至全局滚动条配置。</para>
        /// </summary>
        /// <param name="container">
        ///     <para xml:lang="en">The dropdown-list scroll container to style.</para>
        ///     <para xml:lang="zh-CN">要设置样式的下拉列表滚动容器。</para>
        /// </param>
        public static void ApplySettingsScrollContainerThemeForDropdownList(ScrollContainer container)
        {
            ApplySettingsScrollContainerThemeForDropdownList(container, RitsuShellTheme.Current);
        }

        internal static void ApplySettingsScrollContainerThemeForDropdownList(
            ScrollContainer container,
            RitsuShellTheme theme)
        {
            var globalBar = RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.scrollbar.layout.size", 8);
            var globalSep =
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.scrollbar.layout.scrollbarVSeparation", 0);
            ApplySettingsScrollContainerThemeCore(
                container,
                theme,
                "components.dropdown.layout.scroll.barWidth",
                globalBar,
                "components.dropdown.layout.scroll.scrollbarVSeparation",
                globalSep);
        }

        private static void ApplySettingsScrollContainerThemeCore(ScrollContainer container,
            RitsuShellTheme theme,
            string scrollBarWidthToken, int scrollBarWidthIfMissing, string scrollbarVSeparationToken,
            int scrollbarVSeparationIfMissing)
        {
            if (!GodotObject.IsInstanceValid(container))
                return;

            var vScrollBar = container.GetVScrollBar();
            var scrollSize =
                RitsuShellThemeLayoutResolver.ResolveInt(theme, scrollBarWidthToken, scrollBarWidthIfMissing);
            ApplySettingsVerticalScrollBarTheme(vScrollBar, theme, scrollSize);

            var sep = RitsuShellThemeLayoutResolver.ResolveInt(theme, scrollbarVSeparationToken,
                scrollbarVSeparationIfMissing);
            container.AddThemeConstantOverride("scrollbar_v_separation", sep);
        }

        internal static void ApplySettingsVerticalScrollBarTheme(VScrollBar vScrollBar, int? width = null)
        {
            ApplySettingsVerticalScrollBarTheme(vScrollBar, RitsuShellTheme.Current, width);
        }

        internal static void ApplySettingsVerticalScrollBarTheme(
            VScrollBar vScrollBar,
            RitsuShellTheme theme,
            int? width = null)
        {
            if (!GodotObject.IsInstanceValid(vScrollBar))
                return;

            vScrollBar.AddThemeStyleboxOverride("scroll", CreateSettingsScrollTrackStyle(theme));
            vScrollBar.AddThemeStyleboxOverride("grabber",
                CreateSettingsScrollGrabberStyle(theme, "components.scrollbar.grabber"));
            vScrollBar.AddThemeStyleboxOverride("grabber_highlight",
                CreateSettingsScrollGrabberStyle(theme, "components.scrollbar.grabberHover"));
            vScrollBar.AddThemeStyleboxOverride("grabber_pressed",
                CreateSettingsScrollGrabberStyle(theme, "components.scrollbar.grabberPressed"));

            var scrollSize = width ??
                             RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.scrollbar.layout.size", 8);
            vScrollBar.CustomMinimumSize = new(scrollSize, vScrollBar.CustomMinimumSize.Y);

            if (!TryResolveThemeConstantInt(theme, "components.scrollbar.layout.grabber.minLength",
                    out var minGrabberLen) ||
                minGrabberLen <= 0) return;
            // Some Godot versions use different constant names; set both when present.
            vScrollBar.AddThemeConstantOverride("grabber_min_size", minGrabberLen);
            vScrollBar.AddThemeConstantOverride("minimum_grabber_size", minGrabberLen);
        }

        private static bool TryResolveThemeConstantInt(RitsuShellTheme theme, string path, out int value)
        {
            if (!theme.TryGetNumber(path, out var n))
            {
                value = 0;
                return false;
            }

            value = (int)Math.Round(n);
            return true;
        }

        private static Color ResolveSettingsScrollThemeColor(
            RitsuShellTheme theme,
            string path,
            string fallbackPath,
            Color fallback)
        {
            return theme.TryGetColor(path, out var color)
                ? color
                : theme.TryGetColor(fallbackPath, out color)
                    ? color
                    : fallback;
        }

        private static StyleBoxFlat CreateSettingsScrollTrackStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "settings.scrollbar.track", BuildSettingsScrollTrackStyle);
        }

        private static StyleBoxFlat BuildSettingsScrollTrackStyle(RitsuShellTheme theme)
        {
            var bg = ResolveSettingsScrollThemeColor(theme, "components.scrollbar.track.bg",
                "semantic.color.surface.inset.bg", theme.Surface.Inset.Bg);
            var border = ResolveSettingsScrollThemeColor(theme, "components.scrollbar.track.border",
                "semantic.color.surface.inset.border", theme.Surface.Inset.Border);
            var borderWidth =
                RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.scrollbar.layout.track.borderWidth", 1);
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(
                theme,
                "components.scrollbar.layout.track.cornerRadius",
                theme.Metric.Radius.Default);
            var padding =
                RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.scrollbar.layout.track.padding", 0);
            return new()
            {
                BgColor = bg,
                BorderColor = border,
                BorderWidthLeft = borderWidth.Left,
                BorderWidthTop = borderWidth.Top,
                BorderWidthRight = borderWidth.Right,
                BorderWidthBottom = borderWidth.Bottom,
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

        private static StyleBoxFlat CreateSettingsScrollGrabberStyle(RitsuShellTheme theme, string basePath)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "settings.scrollbar.grabber." + basePath,
                t => BuildSettingsScrollGrabberStyle(t, basePath));
        }

        private static StyleBoxFlat BuildSettingsScrollGrabberStyle(RitsuShellTheme theme, string basePath)
        {
            var bg = ResolveSettingsScrollThemeColor(theme, basePath + ".bg", "components.chromeMenu.default.bg",
                theme.Component.ChromeMenu.Default.Bg);
            var border = ResolveSettingsScrollThemeColor(theme, basePath + ".border",
                "components.chromeMenu.default.border",
                theme.Component.ChromeMenu.Default.Border);
            var borderWidth =
                RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.scrollbar.layout.grabber.borderWidth", 1);
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(
                theme,
                "components.scrollbar.layout.grabber.cornerRadius",
                theme.Metric.Radius.Default);
            return new()
            {
                BgColor = bg,
                BorderColor = border,
                BorderWidthLeft = borderWidth.Left,
                BorderWidthTop = borderWidth.Top,
                BorderWidthRight = borderWidth.Right,
                BorderWidthBottom = borderWidth.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
            };
        }
    }
}
