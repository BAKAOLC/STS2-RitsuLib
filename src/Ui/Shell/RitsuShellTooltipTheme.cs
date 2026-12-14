using Godot;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Ui.Shell
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Maps shell-theme tokens to Godot's native <c>TooltipPanel</c> and <c>TooltipLabel</c> theme types
    ///         through a <see cref="Control.Theme" /> attached to an ancestor control.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过附加到祖先控件的 <see cref="Control.Theme" />，将 Shell 主题令牌映射到 Godot 原生的
    ///         <c>TooltipPanel</c> 和 <c>TooltipLabel</c> 主题类型。
    ///     </para>
    /// </summary>
    public static class RitsuShellTooltipTheme
    {
        private static readonly StringName TooltipPanelClass = new("TooltipPanel");

        /// <seealso href="https://docs.godotengine.org/en/stable/classes/class_tooltippanel.html" />
        private static readonly StringName TooltipLabelClass = new("TooltipLabel");

        /// <seealso href="https://docs.godotengine.org/en/stable/classes/class_tooltip.html" />
        private static readonly StringName PanelStyle = new("panel");

        private static readonly StringName FontColor = new("font_color");
        private static readonly StringName FontShadowColor = new("font_shadow_color");
        private static readonly StringName FontOutlineColor = new("font_outline_color");
        private static readonly StringName NormalFont = new("font");
        private static readonly StringName FontSize = new("font_size");
        private static readonly StringName ShadowOffsetX = new("shadow_offset_x");
        private static readonly StringName ShadowOffsetY = new("shadow_offset_y");
        private static readonly StringName OutlineSize = new("outline_size");

        private static readonly AttachedState<Control, RootTooltipThemeState> RootStates = new();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies the current theme's tooltip panel style and typography to <paramref name="root" /> so
        ///         descendant controls resolve tooltip theme items consistently.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将当前主题的工具提示面板样式及排版应用到 <paramref name="root" />，使其后代控件能够一致地解析
        ///         工具提示主题项。
        ///     </para>
        /// </summary>
        /// <param name="root">
        ///     <para xml:lang="en">
        ///         The root of the subtree, typically the mod-settings submenu control.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         子树的根控件，通常为模组设置子菜单控件。
        ///     </para>
        /// </param>
        public static void ApplyToTreeRoot(Control root)
        {
            ArgumentNullException.ThrowIfNull(root);
            ApplyToTreeRoot(root, RitsuShellTheme.Current);
        }

        internal static void ApplyToTreeRoot(Control root, RitsuShellTheme theme)
        {
            ArgumentNullException.ThrowIfNull(root);
            ArgumentNullException.ThrowIfNull(theme);

            var state = RootStates.GetOrAdd(root, static _ => new());
            if (state.AppliedThemeVersion == theme.SnapshotVersion &&
                state.OwnedTheme != null &&
                GodotObject.IsInstanceValid(state.OwnedTheme) &&
                ReferenceEquals(root.Theme, state.OwnedTheme))
                return;

            Godot.Theme target;
            if (state.OwnedTheme != null &&
                GodotObject.IsInstanceValid(state.OwnedTheme) &&
                ReferenceEquals(root.Theme, state.OwnedTheme))
            {
                target = state.OwnedTheme;
            }
            else
            {
                target = root.Theme != null && GodotObject.IsInstanceValid(root.Theme)
                    ? (Godot.Theme)root.Theme.Duplicate()
                    : new();
                state.OwnedTheme = target;
                root.Theme = target;
            }

            ApplyTooltipItems(target, theme);
            state.AppliedThemeVersion = theme.SnapshotVersion;
        }

        private static void ApplyTooltipItems(Godot.Theme target, RitsuShellTheme t)
        {
            target.SetStylebox(PanelStyle, TooltipPanelClass, RitsuShellChromeStyles.CreateTooltipPanelStyle(t));
            target.SetColor(FontColor, TooltipLabelClass, t.Text.LabelPrimary);
            target.SetColor(FontShadowColor, TooltipLabelClass, Colors.Transparent);
            target.SetColor(FontOutlineColor, TooltipLabelClass, Colors.Transparent);
            target.SetFont(NormalFont, TooltipLabelClass, t.Font.Body);
            var fontPx = t.Metric.FontSize.Tooltip;
            if (fontPx <= 0)
                fontPx = t.Metric.FontSize.PopupRow;
            target.SetFontSize(FontSize, TooltipLabelClass, fontPx);
            target.SetConstant(ShadowOffsetX, TooltipLabelClass, 0);
            target.SetConstant(ShadowOffsetY, TooltipLabelClass, 0);
            target.SetConstant(OutlineSize, TooltipLabelClass, 0);
            ModSettingsUiControlTheming.ApplyScrollBarThemeToGodotTheme(target, t);
        }

        private sealed class RootTooltipThemeState
        {
            public long AppliedThemeVersion = -1;
            public Godot.Theme? OwnedTheme;
        }
    }
}
