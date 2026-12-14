using System.Runtime.CompilerServices;
using Godot;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Ui.Shell
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides style-box factories for compact editors, lists, and toolbars shared by mod settings
    ///         and modal overlays.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供由模组设置界面和模态浮层共享的紧凑编辑器、列表及工具栏样式框工厂。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Returned styles are shared cached resources. Do not modify or free them; duplicate a style
    ///         before customization. Use these Godot resources on the main thread.
    ///     </para>
    ///     <para xml:lang="zh-CN">返回的样式是共享缓存资源。不得修改或释放；定制前请复制样式。请在主线程使用这些 Godot 资源。</para>
    /// </remarks>
    public static class RitsuShellChromeStyles
    {
        private static readonly ConditionalWeakTable<RitsuShellTheme, SeparatorStyles> SeparatorStyleCache = new();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a rounded flat panel with a background, border, and soft shadow for general content.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为通用内容创建带背景、边框和柔和阴影的圆角平面面板。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for general content surfaces.</para>
        ///     <para xml:lang="zh-CN">供通用内容表面使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreateSurfaceStyle()
        {
            return RitsuShellStyleCache.GetOrBuild("chrome.surface", BuildSurfaceStyle);
        }

        internal static StyleBoxFlat CreateSurfaceStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "chrome.surface", BuildSurfaceStyle);
        }

        private static StyleBoxFlat BuildSurfaceStyle(RitsuShellTheme t)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.surface.layout.cornerRadius",
                t.State.ControlRadius);
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.surface.layout.borderWidth", 1);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.surface.layout.padding", 12, 8);
            return new()
            {
                BgColor = t.Surface.Entry.Bg,
                BorderColor = t.Surface.Entry.Border,
                BorderWidthLeft = border.Left,
                BorderWidthTop = border.Top,
                BorderWidthRight = border.Right,
                BorderWidthBottom = border.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ShadowColor = t.Surface.Entry.Shadow,
                ShadowSize = RitsuShellThemeLayoutResolver.ResolveInt(t, "components.surface.layout.shadowSize", 0),
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a frame for an entry or form field, optionally with a stronger border and shadow.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为条目或表单字段创建边框，可选择使用更醒目的边框和阴影。
        ///     </para>
        /// </summary>
        /// <param name="emphasized">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use a thicker border and stronger shadow.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若要使用更粗的边框和更强的阴影，则为 <see langword="true" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for entry or form field frames.</para>
        ///     <para xml:lang="zh-CN">供条目或表单字段边框使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreateEntryFieldFrameStyle(bool emphasized)
        {
            return emphasized
                ? RitsuShellStyleCache.GetOrBuild("chrome.entryField.emph", BuildEntryFieldFrameEmphasizedStyle)
                : RitsuShellStyleCache.GetOrBuild("chrome.entryField", BuildEntryFieldFrameNormalStyle);
        }

        internal static StyleBoxFlat CreateEntryFieldFrameStyle(RitsuShellTheme theme, bool emphasized)
        {
            return emphasized
                ? RitsuShellStyleCache.GetOrBuild(theme, "chrome.entryField.emph", BuildEntryFieldFrameEmphasizedStyle)
                : RitsuShellStyleCache.GetOrBuild(theme, "chrome.entryField", BuildEntryFieldFrameNormalStyle);
        }

        private static StyleBoxFlat BuildEntryFieldFrameNormalStyle(RitsuShellTheme t)
        {
            return BuildEntryFieldFrameStyle(t, false);
        }

        private static StyleBoxFlat BuildEntryFieldFrameEmphasizedStyle(RitsuShellTheme t)
        {
            return BuildEntryFieldFrameStyle(t, true);
        }

        private static StyleBoxFlat BuildEntryFieldFrameStyle(RitsuShellTheme t, bool emphasized)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.entryField.layout.cornerRadius",
                t.State.ControlRadius);
            var borderColor = emphasized ? t.State.Accent : t.Surface.Entry.Border;
            var borderW = emphasized ? t.Metric.BorderWidth.Normal : t.Metric.BorderWidth.Thin;
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                "components.entryField.layout.borderWidth", borderW);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.entryField.layout.padding", 12, 8);
            return new()
            {
                BgColor = t.Surface.Entry.Bg,
                BorderColor = borderColor,
                BorderWidthLeft = border.Left,
                BorderWidthTop = border.Top,
                BorderWidthRight = border.Right,
                BorderWidthBottom = border.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ShadowColor = emphasized
                    ? new(borderColor.R, borderColor.G, borderColor.B, 0.28f)
                    : t.Surface.Entry.Shadow,
                ShadowSize = emphasized
                    ? RitsuShellThemeLayoutResolver.ResolveInt(t, "components.entryField.layout.shadowSizeHover", 3)
                    : RitsuShellThemeLayoutResolver.ResolveInt(t, "components.entryField.layout.shadowSize", 0),
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a compact inset frame around a color-swatch preview.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为颜色样本预览创建紧凑的内嵌边框。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for color-swatch preview frames.</para>
        ///     <para xml:lang="zh-CN">供颜色样本预览边框使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreateColorPickerSwatchFrameStyle()
        {
            return RitsuShellStyleCache.GetOrBuild("chrome.colorSwatch", BuildColorPickerSwatchFrameStyle);
        }

        internal static StyleBoxFlat CreateColorPickerSwatchFrameStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "chrome.colorSwatch", BuildColorPickerSwatchFrameStyle);
        }

        private static StyleBoxFlat BuildColorPickerSwatchFrameStyle(RitsuShellTheme t)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.colorSwatch.layout.cornerRadius",
                t.State.ControlRadius);
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.colorSwatch.layout.borderWidth", 1);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.colorSwatch.layout.padding", 5);
            return new()
            {
                BgColor = t.Surface.Entry.Bg,
                BorderColor = t.Surface.Entry.Border,
                BorderWidthLeft = border.Left,
                BorderWidthTop = border.Top,
                BorderWidthRight = border.Right,
                BorderWidthBottom = border.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ShadowSize = RitsuShellThemeLayoutResolver.ResolveInt(t, "components.colorSwatch.layout.shadowSize", 0),
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a recessed panel for secondary content.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为次级内容创建凹陷面板。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for recessed inset surfaces.</para>
        ///     <para xml:lang="zh-CN">供凹陷次级内容区域使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreateInsetSurfaceStyle()
        {
            return RitsuShellStyleCache.GetOrBuild("chrome.inset", BuildInsetSurfaceStyle);
        }

        internal static StyleBoxFlat CreateInsetSurfaceStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "chrome.inset", BuildInsetSurfaceStyle);
        }

        private static StyleBoxFlat BuildInsetSurfaceStyle(RitsuShellTheme t)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.insetSurface.layout.cornerRadius",
                t.Metric.Radius.Default);
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.insetSurface.layout.borderWidth", 1);
            var padding =
                RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.insetSurface.layout.padding", 10, 8);
            return new()
            {
                BgColor = t.Surface.Inset.Bg,
                BorderColor = t.Surface.Inset.Border,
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
        ///     <para xml:lang="en">
        ///         Creates a compact menu row or pop-up action item using the menu background and border tokens.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用菜单的背景和边框令牌创建紧凑的菜单行或弹出式操作项。
        ///     </para>
        /// </summary>
        /// <param name="highlighted">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use the hover-state colors.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若要使用悬停状态的颜色，则为 <see langword="true" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for compact menu rows or action items.</para>
        ///     <para xml:lang="zh-CN">供紧凑菜单行或弹出操作项使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreateChromeActionsMenuStyle(bool highlighted)
        {
            return highlighted
                ? RitsuShellStyleCache.GetOrBuild("chrome.actionsMenu.hl", BuildChromeActionsMenuHighlightedStyle)
                : RitsuShellStyleCache.GetOrBuild("chrome.actionsMenu", BuildChromeActionsMenuDefaultStyle);
        }

        internal static StyleBoxFlat CreateChromeActionsMenuStyle(RitsuShellTheme theme, bool highlighted)
        {
            return highlighted
                ? RitsuShellStyleCache.GetOrBuild(theme, "chrome.actionsMenu.hl",
                    BuildChromeActionsMenuHighlightedStyle)
                : RitsuShellStyleCache.GetOrBuild(theme, "chrome.actionsMenu", BuildChromeActionsMenuDefaultStyle);
        }

        private static StyleBoxFlat BuildChromeActionsMenuDefaultStyle(RitsuShellTheme t)
        {
            return BuildChromeActionsMenuStyle(t, false);
        }

        private static StyleBoxFlat BuildChromeActionsMenuHighlightedStyle(RitsuShellTheme t)
        {
            return BuildChromeActionsMenuStyle(t, true);
        }

        private static StyleBoxFlat BuildChromeActionsMenuStyle(RitsuShellTheme t, bool highlighted)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.chromeMenu.layout.cornerRadius",
                t.State.ControlRadius);
            var state = highlighted ? t.Component.ChromeMenu.Hover : t.Component.ChromeMenu.Default;
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.chromeMenu.layout.borderWidth", 1);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.chromeMenu.layout.padding", 10, 6);
            return new()
            {
                BgColor = state.Bg,
                BorderColor = state.Border,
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
        ///     <para xml:lang="en">
        ///         Creates the tray behind page-level toolbar controls, such as search and action controls.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建页面级工具栏控件（如搜索及操作控件）后方的托盘。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for page-level toolbar trays.</para>
        ///     <para xml:lang="zh-CN">供页面级工具栏托盘使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreatePageToolbarTrayStyle()
        {
            return RitsuShellStyleCache.GetOrBuild("chrome.toolbarTray", BuildPageToolbarTrayStyle);
        }

        internal static StyleBoxFlat CreatePageToolbarTrayStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "chrome.toolbarTray", BuildPageToolbarTrayStyle);
        }

        private static StyleBoxFlat BuildPageToolbarTrayStyle(RitsuShellTheme t)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.pageToolbarTray.layout.cornerRadius",
                t.Metric.Radius.Default);
            var border =
                RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.pageToolbarTray.layout.borderWidth", 1);
            var padding =
                RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.pageToolbarTray.layout.padding", 10, 8);
            return new()
            {
                BgColor = t.Component.PageToolbarTray.Bg,
                BorderColor = t.Component.PageToolbarTray.Border,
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
        ///     <para xml:lang="en">
        ///         Creates the outer container for scrollable list content.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为可滚动的列表内容创建外层容器。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for outer scrollable list containers.</para>
        ///     <para xml:lang="zh-CN">供可滚动列表外层容器使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreateListShellStyle()
        {
            return RitsuShellStyleCache.GetOrBuild("chrome.listShell", BuildListShellStyle);
        }

        internal static StyleBoxFlat CreateListShellStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "chrome.listShell", BuildListShellStyle);
        }

        private static StyleBoxFlat BuildListShellStyle(RitsuShellTheme t)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.listShell.layout.cornerRadius",
                t.Metric.Radius.Overlay);
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.listShell.layout.borderWidth", 1);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.listShell.layout.padding", 12);
            return new()
            {
                BgColor = t.Component.ListShell.Bg,
                BorderColor = t.Component.ListShell.Border,
                BorderWidthLeft = border.Left,
                BorderWidthTop = border.Top,
                BorderWidthRight = border.Right,
                BorderWidthBottom = border.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ShadowColor = t.Component.ListShell.Shadow,
                ShadowSize = RitsuShellThemeLayoutResolver.ResolveInt(t,
                    "components.listShell.layout.shadowSize", t.State.PopupShadowSize),
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a card row within a list, optionally using accent styling for selection or emphasis.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在列表中创建卡片行，可选择使用强调样式表示选中或突出状态。
        ///     </para>
        /// </summary>
        /// <param name="accent">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use the accent background and border tokens.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若要使用强调背景及边框令牌，则为 <see langword="true" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for list card rows.</para>
        ///     <para xml:lang="zh-CN">供列表卡片行使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreateListItemCardStyle(bool accent = false)
        {
            return accent
                ? RitsuShellStyleCache.GetOrBuild("chrome.listItem.accent", BuildListItemCardAccentStyle)
                : RitsuShellStyleCache.GetOrBuild("chrome.listItem", BuildListItemCardDefaultStyle);
        }

        internal static StyleBoxFlat CreateSelectedListItemCardStyle()
        {
            return RitsuShellStyleCache.GetOrBuild("chrome.listItem.selected", BuildSelectedListItemCardStyle);
        }

        private static StyleBoxFlat BuildListItemCardDefaultStyle(RitsuShellTheme t)
        {
            return BuildListItemCardStyle(t, false);
        }

        private static StyleBoxFlat BuildListItemCardAccentStyle(RitsuShellTheme t)
        {
            return BuildListItemCardStyle(t, true);
        }

        private static StyleBoxFlat BuildSelectedListItemCardStyle(RitsuShellTheme t)
        {
            var style = BuildListItemCardStyle(t, true);
            var accent = t.Component.ListItem.Accent.Border;
            var borderWidth = Math.Max(2, style.BorderWidthLeft);
            style.BorderWidthLeft = borderWidth;
            style.BorderWidthTop = borderWidth;
            style.BorderWidthRight = borderWidth;
            style.BorderWidthBottom = borderWidth;
            style.ShadowColor = new(accent.R, accent.G, accent.B, Math.Min(0.40f, accent.A));
            style.ShadowSize = Math.Max(4, style.ShadowSize);
            return style;
        }

        private static StyleBoxFlat BuildListItemCardStyle(RitsuShellTheme t, bool accent)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.listItem.layout.cornerRadius",
                t.Metric.Radius.Default);
            var state = accent ? t.Component.ListItem.Accent : t.Component.ListItem.Default;
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.listItem.layout.borderWidth", 1);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.listItem.layout.padding", 10);
            return new()
            {
                BgColor = state.Bg,
                BorderColor = state.Border,
                BorderWidthLeft = border.Left,
                BorderWidthTop = border.Top,
                BorderWidthRight = border.Right,
                BorderWidthBottom = border.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ShadowColor = t.Component.ListItem.Shadow,
                ShadowSize = RitsuShellThemeLayoutResolver.ResolveInt(t, "components.listItem.layout.shadowSize", 0),
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates the inner editor panel used to edit list entries inline, such as path or text entries.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建用于内联编辑列表项的内部编辑器面板，例如路径或文本条目。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for inline list editor panels.</para>
        ///     <para xml:lang="zh-CN">供内联列表编辑器面板使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreateListEditorSurfaceStyle()
        {
            return RitsuShellStyleCache.GetOrBuild("chrome.listEditor", BuildListEditorSurfaceStyle);
        }

        private static StyleBoxFlat BuildListEditorSurfaceStyle(RitsuShellTheme t)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.listEditor.layout.cornerRadius",
                t.Metric.Radius.Default);
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.listEditor.layout.borderWidth", 1);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.listEditor.layout.padding", 10, 8);
            return new()
            {
                BgColor = t.Component.ListEditor.Bg,
                BorderColor = t.Component.ListEditor.Border,
                BorderWidthLeft = border.Left,
                BorderWidthTop = border.Top,
                BorderWidthRight = border.Right,
                BorderWidthBottom = border.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ShadowColor = t.Component.ListItem.Shadow,
                ShadowSize = RitsuShellThemeLayoutResolver.ResolveInt(t, "components.listEditor.layout.shadowSize", 0),
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a pill-shaped control for tags or compact buttons, optionally using hover emphasis.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为标签或紧凑按钮创建胶囊形控件，可选择使用悬停强调样式。
        ///     </para>
        /// </summary>
        /// <param name="highlighted">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use the hover background and border colors.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若要使用悬停状态的背景及边框颜色，则为 <see langword="true" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for pill-shaped controls.</para>
        ///     <para xml:lang="zh-CN">供胶囊形控件使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreatePillStyle(bool highlighted = false)
        {
            return highlighted
                ? RitsuShellStyleCache.GetOrBuild("chrome.pill.hl", BuildPillHighlightedStyle)
                : RitsuShellStyleCache.GetOrBuild("chrome.pill", BuildPillDefaultStyle);
        }

        private static StyleBoxFlat BuildPillDefaultStyle(RitsuShellTheme t)
        {
            return BuildPillStyle(t, false);
        }

        private static StyleBoxFlat BuildPillHighlightedStyle(RitsuShellTheme t)
        {
            return BuildPillStyle(t, true);
        }

        private static StyleBoxFlat BuildPillStyle(RitsuShellTheme t, bool highlighted)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.pill.layout.cornerRadius",
                t.State.PillRadius);
            var state = highlighted ? t.Component.Pill.Hover : t.Component.Pill.Default;
            var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.pill.layout.borderWidth", 1);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.pill.layout.padding", 10, 5);
            return new()
            {
                BgColor = state.Bg,
                BorderColor = state.Border,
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
        ///     <para xml:lang="en">
        ///         Creates a compact panel for Godot <c>TooltipPanel</c> pop-ups produced from
        ///         <see cref="Control.TooltipText" />, styled consistently with entry controls.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see cref="Control.TooltipText" /> 生成的 Godot <c>TooltipPanel</c> 弹出框创建紧凑面板，
        ///         并使其样式与条目控件保持一致。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Shared cached <see cref="StyleBoxFlat" /> for Godot <c>TooltipPanel</c> pop-ups.</para>
        ///     <para xml:lang="zh-CN">供 Godot <c>TooltipPanel</c> 弹出框使用的共享缓存 <see cref="StyleBoxFlat" />。</para>
        /// </returns>
        public static StyleBoxFlat CreateTooltipPanelStyle()
        {
            return RitsuShellStyleCache.GetOrBuild("chrome.tooltip", BuildTooltipPanelStyle);
        }

        internal static StyleBoxFlat CreateTooltipPanelStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "chrome.tooltip", BuildTooltipPanelStyle);
        }

        internal static StyleBoxFlat CreateFocusRingOverlayStyle(int cornerRadius = -1, int borderWidth = 2)
        {
            return CreateFocusRingOverlayStyle(RitsuShellTheme.Current, cornerRadius, borderWidth);
        }

        internal static StyleBoxFlat CreateFocusRingOverlayStyle(
            RitsuShellTheme t,
            int cornerRadius = -1,
            int borderWidth = 2)
        {
            var radius = cornerRadius >= 0 ? cornerRadius : t.State.ControlRadius;
            var key = $"chrome.focusRing.{radius}.{borderWidth}";
            return RitsuShellStyleCache.GetOrBuild(t, key, theme => new()
            {
                DrawCenter = false,
                BgColor = Colors.Transparent,
                BorderColor = theme.State.FocusRing,
                BorderWidthLeft = borderWidth,
                BorderWidthTop = borderWidth,
                BorderWidthRight = borderWidth,
                BorderWidthBottom = borderWidth,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomRight = radius,
                CornerRadiusBottomLeft = radius,
                ExpandMarginLeft = 1f,
                ExpandMarginTop = 1f,
                ExpandMarginRight = 1f,
                ExpandMarginBottom = 1f,
            });
        }

        internal static StyleBoxLine CreateSeparatorStyle(RitsuShellTheme theme, bool vertical = false)
        {
            var pair = SeparatorStyleCache.GetValue(theme, static t => new(
                new()
                {
                    Color = t.Color.Divider,
                    Thickness = 1,
                    Vertical = false,
                },
                new()
                {
                    Color = t.Color.Divider,
                    Thickness = 1,
                    Vertical = true,
                }));
            return vertical ? pair.Vertical : pair.Horizontal;
        }

        private sealed record SeparatorStyles(StyleBoxLine Horizontal, StyleBoxLine Vertical);

        private static StyleBoxFlat BuildTooltipPanelStyle(RitsuShellTheme t)
        {
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                "components.tooltip.layout.cornerRadius",
                t.Metric.Radius.Overlay);
            var borderWidth = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                "components.tooltip.layout.borderWidth",
                t.Metric.BorderWidth.Thin);
            var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.tooltip.layout.padding", 10, 8);
            return new()
            {
                BgColor = t.Component.OverlayPanel.Bg,
                BorderColor = t.Component.OverlayPanel.Border,
                BorderWidthLeft = borderWidth.Left,
                BorderWidthTop = borderWidth.Top,
                BorderWidthRight = borderWidth.Right,
                BorderWidthBottom = borderWidth.Bottom,
                CornerRadiusTopLeft = cornerRadii.TopLeft,
                CornerRadiusTopRight = cornerRadii.TopRight,
                CornerRadiusBottomRight = cornerRadii.BottomRight,
                CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                ShadowColor = t.State.TooltipShadowColor,
                ShadowSize = RitsuShellThemeLayoutResolver.ResolveInt(t,
                    "components.tooltip.layout.shadowSize", t.State.TooltipShadowSize),
                ContentMarginLeft = padding.Left,
                ContentMarginTop = padding.Top,
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }
    }
}
