using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">A themed navigation button for mod, page, section, and utility rows in the settings sidebar.</para>
    ///     <para xml:lang="zh-CN">设置侧栏中模组、页面、节和工具行使用的主题化导航按钮。</para>
    /// </summary>
    public sealed partial class ModSettingsSidebarButton : ModSettingsGamepadCompatibleButton
    {
        private readonly int _indentLevel;
        private readonly ModSettingsSidebarItemKind _kind;
        private readonly string? _prefix;
        private readonly string? _rawText;
        private bool _hasThemeMinSize;
        private Vector2 _lastThemeMinSize;
        private bool _selected;

        /// <summary>
        ///     <para xml:lang="en">Creates a sidebar row with role-specific styling and an optional pressed action.</para>
        ///     <para xml:lang="zh-CN">创建采用角色特定样式并可带按下动作的侧栏行。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The row label and tooltip text.</para>
        ///     <para xml:lang="zh-CN">行标签和工具提示文本。</para>
        /// </param>
        /// <param name="action">
        ///     <para xml:lang="en">The optional action invoked when the row is pressed.</para>
        ///     <para xml:lang="zh-CN">按下该行时调用的可选动作。</para>
        /// </param>
        /// <param name="kind">
        ///     <para xml:lang="en">The semantic role that selects the row's typography and surface styling.</para>
        ///     <para xml:lang="zh-CN">用于选择行字体和表面样式的语义角色。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional text displayed before the row label.</para>
        ///     <para xml:lang="zh-CN">显示在行标签之前的可选文本。</para>
        /// </param>
        /// <param name="indentLevel">
        ///     <para xml:lang="en">The non-negative visual nesting level; negative values are treated as zero.</para>
        ///     <para xml:lang="zh-CN">非负的视觉嵌套层级；负值按零处理。</para>
        /// </param>
        public ModSettingsSidebarButton(string text, Action? action,
            ModSettingsSidebarItemKind kind = ModSettingsSidebarItemKind.Page,
            string? prefix = null,
            int indentLevel = 0)
        {
            _rawText = text;
            _indentLevel = Math.Max(0, indentLevel);
            _kind = kind;
            _prefix = prefix;
            Text = text;
            TooltipText = text;
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            FocusMode = FocusModeEnum.All;
            MouseFilter = MouseFilterEnum.Stop;
            Flat = false;
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            Alignment = HorizontalAlignment.Left;
            IconAlignment = HorizontalAlignment.Left;

            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);

            Pressed += () =>
            {
                if (action == null)
                    return;
                action();
            };
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured sidebar button for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的侧栏按钮。</para>
        /// </summary>
        public ModSettingsSidebarButton()
        {
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            Text = string.IsNullOrWhiteSpace(_prefix) ? _rawText ?? string.Empty : $"{_prefix}  {_rawText}";
            SetSelected(_selected);
        }

        /// <summary>
        ///     <para xml:lang="en">Updates the selected surface styling without invoking the pressed action.</para>
        ///     <para xml:lang="zh-CN">更新选中表面样式，但不调用按下动作。</para>
        /// </summary>
        /// <param name="selected">
        ///     <para xml:lang="en">Whether the row should render as selected.</para>
        ///     <para xml:lang="zh-CN">该行是否应呈现为选中状态。</para>
        /// </param>
        public void SetSelected(bool selected)
        {
            _selected = selected;
            ApplyStateStyles(RitsuShellTheme.Current);
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            var minHeight = _kind switch
            {
                ModSettingsSidebarItemKind.ModGroup => theme.State.SidebarModGroupHeight,
                ModSettingsSidebarItemKind.Page => theme.State.SidebarPageHeight,
                ModSettingsSidebarItemKind.Section => theme.State.SidebarSectionHeight,
                _ => theme.State.SidebarUtilityHeight,
            };
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                this,
                ref _lastThemeMinSize,
                ref _hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.sidebar.layout.button.minSize",
                    new(0f, minHeight)));
            BeginBulkThemeOverride();
            try
            {
                AddThemeFontOverride("font", _kind == ModSettingsSidebarItemKind.ModGroup
                    ? theme.Font.BodyBold
                    : theme.Font.Body);
                AddThemeFontSizeOverride("font_size", _kind switch
                {
                    ModSettingsSidebarItemKind.ModGroup => 22,
                    ModSettingsSidebarItemKind.Page => 19,
                    ModSettingsSidebarItemKind.Section => 16,
                    _ => 17,
                });
                AddThemeColorOverride("font_color", _kind == ModSettingsSidebarItemKind.Section
                    ? theme.Text.SidebarSection
                    : theme.Text.LabelPrimary);
                AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_disabled_color", theme.State.DisabledText);
                ApplyStateStylesCore(theme);
            }
            finally
            {
                EndBulkThemeOverride();
            }
        }

        private void ApplyStateStyles(RitsuShellTheme theme)
        {
            BeginBulkThemeOverride();
            try
            {
                ApplyStateStylesCore(theme);
            }
            finally
            {
                EndBulkThemeOverride();
            }
        }

        private void ApplyStateStylesCore(RitsuShellTheme theme)
        {
            AddThemeStyleboxOverride("normal", CreateStyle(theme, _selected, false, _kind, _indentLevel));
            AddThemeStyleboxOverride("hover", CreateStyle(theme, _selected, true, _kind, _indentLevel));
            AddThemeStyleboxOverride("pressed", CreateStyle(theme, true, true, _kind, _indentLevel));
            AddThemeStyleboxOverride("focus", CreateFocusStyle(theme, _selected, _kind, _indentLevel));
            AddThemeStyleboxOverride("disabled", CreateDisabledStyle(theme, _kind, _indentLevel));
        }

        internal static StyleBoxFlat CreateStyle(bool selected, bool hovered,
            ModSettingsSidebarItemKind kind = ModSettingsSidebarItemKind.Page,
            int indentLevel = 0)
        {
            return CreateStyle(RitsuShellTheme.Current, selected, hovered, kind, indentLevel);
        }

        internal static StyleBoxFlat CreateStyle(RitsuShellTheme theme, bool selected, bool hovered,
            ModSettingsSidebarItemKind kind = ModSettingsSidebarItemKind.Page,
            int indentLevel = 0)
        {
            var key = $"settings.sidebar.{kind}.{indentLevel}.{selected}.{hovered}";
            return RitsuShellStyleCache.GetOrBuild(theme, key,
                t => BuildStyle(t, selected, hovered, kind, indentLevel));
        }

        internal static StyleBoxFlat CreateFocusStyle(bool selected,
            ModSettingsSidebarItemKind kind = ModSettingsSidebarItemKind.Page,
            int indentLevel = 0)
        {
            return CreateFocusStyle(RitsuShellTheme.Current, selected, kind, indentLevel);
        }

        internal static StyleBoxFlat CreateFocusStyle(RitsuShellTheme theme, bool selected,
            ModSettingsSidebarItemKind kind = ModSettingsSidebarItemKind.Page,
            int indentLevel = 0)
        {
            _ = selected;
            _ = kind;
            _ = indentLevel;
            return RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius);
        }

        private static StyleBoxFlat BuildStyle(RitsuShellTheme theme, bool selected, bool hovered,
            ModSettingsSidebarItemKind kind,
            int indentLevel)
        {
            var bg = kind switch
            {
                ModSettingsSidebarItemKind.ModGroup => selected && hovered
                    ? theme.Component.SidebarBtn.SelectedHover.Bg.Lerp(theme.State.Accent, 0.14f)
                    : selected
                        ? theme.Component.SidebarBtn.SelectedHover.Bg
                        : hovered
                            ? theme.Component.SidebarBtn.Selected.Bg
                            : theme.Component.SidebarBtn.Mod.Bg,
                ModSettingsSidebarItemKind.Section => selected && hovered
                    ? theme.Component.SidebarBtn.Hover.Bg.Lerp(theme.State.Accent, 0.14f)
                    : selected
                        ? theme.Component.SidebarBtn.Hover.Bg
                        : hovered
                            ? theme.Component.SidebarBtn.Default.Bg
                            : theme.Component.SidebarBtn.IdleDeep.Bg,
                ModSettingsSidebarItemKind.Utility => selected && hovered
                    ? theme.Component.SidebarBtn.UtilitySelected.Bg.Lerp(theme.State.Accent, 0.14f)
                    : selected
                        ? theme.Component.SidebarBtn.UtilitySelected.Bg
                        : hovered
                            ? theme.Component.SidebarBtn.IdleDeepHover.Bg
                            : theme.Component.SidebarBtn.IdleDeep.Bg,
                _ => selected && hovered
                    ? theme.Component.SidebarBtn.ModHover.Bg.Lerp(theme.State.Accent, 0.14f)
                    : selected
                        ? theme.Component.SidebarBtn.ModHover.Bg
                        : hovered
                            ? theme.Component.SidebarBtn.Mod.Bg
                            : theme.Component.SidebarBtn.ModDeep.Bg,
            };

            var borderColor = kind switch
            {
                ModSettingsSidebarItemKind.ModGroup => selected
                    ? theme.Component.SidebarBtn.SelectedHover.Border
                    : theme.Component.SidebarBtn.Selected.Border,
                ModSettingsSidebarItemKind.Section => selected
                    ? theme.Component.SidebarBtn.Hover.Border
                    : theme.Component.SidebarBtn.Default.Border,
                _ => selected
                    ? theme.Component.SidebarBtn.DeepBorderHover
                    : theme.Component.SidebarBtn.DeepBorder,
            };

            var leftBorder = selected
                ? kind == ModSettingsSidebarItemKind.Section ? 3 : 4
                : kind == ModSettingsSidebarItemKind.ModGroup
                    ? 2
                    : 1;
            var borderWidths =
                RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.sidebar.layout.button.borderWidth", 1);
            borderWidths = new(
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.sidebar.layout.button.borderWidth.left",
                    leftBorder),
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.sidebar.layout.button.borderWidth.top",
                    borderWidths.Top),
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.sidebar.layout.button.borderWidth.right",
                    borderWidths.Right),
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.sidebar.layout.button.borderWidth.bottom",
                    borderWidths.Bottom));
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(
                theme,
                "components.sidebar.layout.button.cornerRadius",
                theme.State.ControlRadius);
            var shadowSize = kind == ModSettingsSidebarItemKind.ModGroup ? 2 : 0;
            shadowSize = RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.sidebar.layout.button.shadowSize",
                shadowSize);
            var fallbackTopBottom = kind == ModSettingsSidebarItemKind.Section ? 8 : 10;
            var fallbackRight = kind == ModSettingsSidebarItemKind.Section ? 14 : 18;
            var fallbackLeft = (kind == ModSettingsSidebarItemKind.Section ? 14 : 18) + indentLevel * 14;
            BoxEdges padding = new(
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.sidebar.layout.button.padding.left",
                    fallbackLeft),
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.sidebar.layout.button.padding.top",
                    fallbackTopBottom),
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.sidebar.layout.button.padding.right",
                    fallbackRight),
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.sidebar.layout.button.padding.bottom",
                    fallbackTopBottom));

            return new()
            {
                BgColor = bg,
                BorderColor = borderColor,
                BorderWidthLeft = borderWidths.Left,
                BorderWidthTop = borderWidths.Top,
                BorderWidthRight = borderWidths.Right,
                BorderWidthBottom = borderWidths.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ShadowColor = theme.Component.SidebarBtn.Shadow,
                ShadowSize = shadowSize,
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }

        internal static StyleBoxFlat CreateDisabledStyle()
        {
            return CreateDisabledStyle(RitsuShellTheme.Current, ModSettingsSidebarItemKind.Page, 0);
        }

        internal static StyleBoxFlat CreateDisabledStyle(
            RitsuShellTheme theme,
            ModSettingsSidebarItemKind kind,
            int indentLevel)
        {
            var key = $"settings.sidebar.disabled.{kind}.{indentLevel}";
            return RitsuShellStyleCache.GetOrBuild(theme, key, t =>
            {
                var border =
                    RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.sidebar.layout.disabled.borderWidth", 1);
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.sidebar.layout.disabled.cornerRadius",
                    t.State.ControlRadius);
                var fallbackTopBottom = kind == ModSettingsSidebarItemKind.Section ? 8 : 10;
                var fallbackRight = kind == ModSettingsSidebarItemKind.Section ? 14 : 18;
                var fallbackLeft = (kind == ModSettingsSidebarItemKind.Section ? 14 : 18) + indentLevel * 14;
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
                    ContentMarginLeft = fallbackLeft,
                    ContentMarginTop = fallbackTopBottom,
                    ContentMarginRight = fallbackRight,
                    ContentMarginBottom = fallbackTopBottom,
                };
            });
        }
    }
}
