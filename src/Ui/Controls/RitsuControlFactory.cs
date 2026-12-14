using Godot;
using MegaCrit.Sts2.addons.mega_text;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Ui.Controls
{
    /// <summary>
    ///     <para xml:lang="en">Creates reusable themed labels, dividers, and navigation controls on the Godot main thread.</para>
    ///     <para xml:lang="zh-CN">在 Godot 主线程上创建可复用的主题标签、分隔线与导航控件。</para>
    /// </summary>
    public static class RitsuControlFactory
    {
        private static readonly StyleBoxFlat ZeroMarginRichTextStyle = new()
        {
            BgColor = Colors.Transparent,
            DrawCenter = false,
            ContentMarginLeft = 0f,
            ContentMarginTop = 0f,
            ContentMarginRight = 0f,
            ContentMarginBottom = 0f,
        };

        /// <summary>
        ///     <para xml:lang="en">Creates a themed settings sidebar button for a mod group, page, section, or utility item.</para>
        ///     <para xml:lang="zh-CN">创建用于模组分组、页面、分区或工具项的主题设置侧栏按钮。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The button label and tooltip text.</para>
        ///     <para xml:lang="zh-CN">按钮的标签与工具提示文本。</para>
        /// </param>
        /// <param name="onPressed">
        ///     <para xml:lang="en">Callback invoked when the button is pressed.</para>
        ///     <para xml:lang="zh-CN">按下按钮时调用的回调。</para>
        /// </param>
        /// <param name="kind">
        ///     <para xml:lang="en">The semantic sidebar item kind that determines typography, height, and visual styling.</para>
        ///     <para xml:lang="zh-CN">决定按钮字体、高度和视觉样式的侧栏项语义类型。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional prefix displayed before <paramref name="text" /> when non-whitespace, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">显示在 <paramref name="text" /> 之前的可选前缀文本；为空白或 <see langword="null" /> 时不显示。</para>
        /// </param>
        /// <param name="indentLevel">
        ///     <para xml:lang="en">The non-negative visual indentation level; negative values are clamped to zero.</para>
        ///     <para xml:lang="zh-CN">非负的视觉缩进层级；负值按零处理。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured <see cref="ModSettingsSidebarButton" />.</para>
        ///     <para xml:lang="zh-CN">配置完成的 <see cref="ModSettingsSidebarButton" />。</para>
        /// </returns>
        public static ModSettingsSidebarButton CreateSidebarButton(string text, Action onPressed,
            ModSettingsSidebarItemKind kind = ModSettingsSidebarItemKind.Page,
            string? prefix = null,
            int indentLevel = 0)
        {
            return new(text, onPressed, kind, prefix, indentLevel);
        }


        /// <summary>
        ///     <para xml:lang="en">Creates a non-interactive horizontal divider bound to the current shell theme.</para>
        ///     <para xml:lang="zh-CN">创建绑定当前界面主题的不可交互水平分隔线。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A themed <see cref="ColorRect" /> configured as a horizontal divider.</para>
        ///     <para xml:lang="zh-CN">配置为水平分隔线的主题 <see cref="ColorRect" />。</para>
        /// </returns>
        public static ColorRect CreateDivider()
        {
            var divider = new ColorRect
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            RitsuShellThemeBinding.Attach(divider, theme =>
            {
                divider.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.divider.layout.minSize",
                    new(0f, 2f));
                divider.Color = theme.Color.Divider;
            }, applyImmediately: true);
            return divider;
        }


        /// <summary>
        ///     <para xml:lang="en">Creates a themed section title label. The returned control is owned by the caller until parented.</para>
        ///     <para xml:lang="zh-CN">创建主题分区标题标签。返回的控件在挂载到父节点前由调用方管理。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The BBCode-enabled title text.</para>
        ///     <para xml:lang="zh-CN">支持 BBCode 的标题文本。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured section title <see cref="MegaRichTextLabel" />.</para>
        ///     <para xml:lang="zh-CN">配置完成的分区标题 <see cref="MegaRichTextLabel" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="text" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="text" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static MegaRichTextLabel CreateSectionTitle(string text)
        {
            var label = CreateHeaderLabel(text, 22, HorizontalAlignment.Left, null,
                RitsuShellTheme.Current.Text.RichTitle);
            label.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                "components.section.layout.title.minSize",
                new(0f, 34f));
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            RitsuShellThemeBinding.Attach(label, theme =>
            {
                label.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.section.layout.title.minSize",
                    new(0f, 34f));
                label.Modulate = theme.Text.RichTitle;
            });
            return label;
        }


        /// <summary>
        ///     <para xml:lang="en">Creates a BBCode-enabled, horizontally bound rich-text label bound to the current shell theme.</para>
        ///     <para xml:lang="zh-CN">创建支持 BBCode、受水平宽度约束并绑定当前界面主题的富文本标签。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The initial BBCode text.</para>
        ///     <para xml:lang="zh-CN">初始 BBCode 文本。</para>
        /// </param>
        /// <param name="fontSize">
        ///     <para xml:lang="en">The maximum font size used for normal and emphasized text. Must be at least 1.</para>
        ///     <para xml:lang="zh-CN">普通与强调文本使用的最大字号，必须大于或等于 1。</para>
        /// </param>
        /// <param name="alignment">
        ///     <para xml:lang="en">The horizontal text alignment.</para>
        ///     <para xml:lang="zh-CN">文本的水平对齐方式。</para>
        /// </param>
        /// <param name="scrollViewportHeight">
        ///     <para xml:lang="en">
        ///         Optional finite positive viewport height in pixels that enables internal scrolling; other values use
        ///         fit-to-content layout.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于启用内部滚动的可选有限正数视口高度（像素）；其他值或 <see langword="null" /> 将采用自适应内容高度布局。</para>
        /// </param>
        /// <param name="textModulate">
        ///     <para xml:lang="en">
        ///         Optional explicit text modulation color. When <see langword="null" />, the label uses and tracks the
        ///         active shell theme's rich-body text color.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的显式文本调制颜色；为 <see langword="null" /> 时使用当前界面主题的正文富文本颜色并随主题切换更新。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured <see cref="MegaRichTextLabel" />.</para>
        ///     <para xml:lang="zh-CN">配置完成的 <see cref="MegaRichTextLabel" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="text" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="text" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="fontSize" /> is less than 1, or <paramref name="alignment" /> is not a defined
        ///         <see cref="HorizontalAlignment" /> value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="fontSize" /> 小于 1，或 <paramref name="alignment" /> 不是有效的
        ///         <see cref="HorizontalAlignment" /> 枚举值。
        ///     </para>
        /// </exception>
        public static MegaRichTextLabel CreateHeaderLabel(string text, int fontSize, HorizontalAlignment alignment,
            float? scrollViewportHeight = null, Color? textModulate = null)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentOutOfRangeException.ThrowIfLessThan(fontSize, 1);
            if (!Enum.IsDefined(alignment))
                throw new ArgumentOutOfRangeException(nameof(alignment));
            var boundedScroll = scrollViewportHeight is > 0f && float.IsFinite(scrollViewportHeight.Value);
            var label = new MegaRichTextLabel
            {
                BbcodeEnabled = true,
                AutoSizeEnabled = false,
                FitContent = !boundedScroll,
                ScrollActive = boundedScroll,
                ClipContents = boundedScroll,
                FocusMode = Control.FocusModeEnum.None,
                MouseFilter = boundedScroll ? Control.MouseFilterEnum.Pass : Control.MouseFilterEnum.Ignore,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = alignment,
                Theme = ModSettingsUiResources.SettingsLineTheme,
                IsHorizontallyBound = true,
                Modulate = textModulate ?? RitsuShellTheme.Current.Text.RichBody,
            };
            label.AddThemeStyleboxOverride("normal", ZeroMarginRichTextStyle);

            if (boundedScroll)
                label.CustomMinimumSize = new(0f, scrollViewportHeight!.Value);

            var followBodyColor = !textModulate.HasValue;
            RitsuShellThemeBinding.Attach(label, theme =>
            {
                label.BeginBulkThemeOverride();
                try
                {
                    label.AddThemeFontOverride("normal_font", theme.Font.Body);
                    label.AddThemeFontOverride("bold_font", theme.Font.BodyBold);
                    label.AddThemeFontSizeOverride("normal_font_size", fontSize);
                    label.AddThemeFontSizeOverride("bold_font_size", fontSize);
                    label.AddThemeFontSizeOverride("italics_font_size", fontSize);
                    label.AddThemeFontSizeOverride("bold_italics_font_size", fontSize);
                    label.AddThemeFontSizeOverride("mono_font_size", fontSize);
                }
                finally
                {
                    label.EndBulkThemeOverride();
                }

                if (followBodyColor)
                    label.Modulate = theme.Text.RichBody;

                if (boundedScroll)
                    ModSettingsUiControlTheming.ApplySettingsVerticalScrollBarTheme(label.GetVScrollBar(), theme);
            }, applyImmediately: true);
            label.MinFontSize = Math.Max(14, fontSize - 3);
            label.MaxFontSize = fontSize;
            label.SetTextAutoSize(text);
            return label;
        }


        /// <summary>
        ///     <para xml:lang="en">Creates a left-aligned, horizontally expanding inline description label using the secondary text color.</para>
        ///     <para xml:lang="zh-CN">创建左对齐、可水平扩展并采用次要文本颜色的行内说明标签。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The BBCode-enabled description text.</para>
        ///     <para xml:lang="zh-CN">支持 BBCode 的说明文本。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured description <see cref="MegaRichTextLabel" />.</para>
        ///     <para xml:lang="zh-CN">配置完成的说明 <see cref="MegaRichTextLabel" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="text" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="text" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static MegaRichTextLabel CreateInlineDescription(string text)
        {
            var label = CreateHeaderLabel(text, 16, HorizontalAlignment.Left, null,
                RitsuShellTheme.Current.Text.RichSecondary);
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            RitsuShellThemeBinding.Attach(label, theme => label.Modulate = theme.Text.RichSecondary);
            return label;
        }
    }
}
