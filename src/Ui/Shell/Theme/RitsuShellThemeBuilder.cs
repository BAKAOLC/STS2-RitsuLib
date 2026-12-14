using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Localization.Fonts;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Builds an immutable <see cref="RitsuShellTheme" /> snapshot from a flat, reference-resolved token
    ///         table. Derived semantic and component defaults are materialized into the token table without
    ///         overwriting explicit overrides so path-based queries, typed tokens, child themes, and controls
    ///         share one consistent resolution view.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         根据扁平且完成引用解析的令牌表构建不可变的 <see cref="RitsuShellTheme" /> 快照。派生的语义及组件默认值
    ///         会在不覆盖显式配置的前提下物化到令牌表中，使路径查询、类型化令牌、子主题与控件共享一致的解析结果。
    ///     </para>
    /// </summary>
    internal static class RitsuShellThemeBuilder
    {
        private static readonly Color DefaultDarkCanvas = new(0.082f, 0.106f, 0.145f);
        private static readonly Color DefaultDarkText = new(0.949f, 0.961f, 0.980f);
        private static readonly Color DefaultLightText = new(0.157f, 0.173f, 0.165f);
        private static readonly Color DefaultAccentDark = new(0.541f, 0.784f, 0.949f);
        private static readonly Color DefaultAccentLight = new(0.129f, 0.396f, 0.388f);
        private static readonly Color DefaultSuccessDark = new(0.569f, 0.875f, 0.690f);
        private static readonly Color DefaultSuccessBgDark = new(0.129f, 0.302f, 0.231f);
        private static readonly Color DefaultSuccessLight = new(0.161f, 0.388f, 0.235f);
        private static readonly Color DefaultSuccessBgLight = new(0.851f, 0.914f, 0.843f);
        private static readonly Color DefaultDangerDark = new(0.941f, 0.635f, 0.624f);
        private static readonly Color DefaultDangerBgDark = new(0.271f, 0.153f, 0.173f);
        private static readonly Color DefaultDangerLight = new(0.639f, 0.216f, 0.212f);
        private static readonly Color DefaultDangerBgLight = new(0.973f, 0.898f, 0.875f);
        private static readonly Color DefaultWarningDark = new(0.922f, 0.776f, 0.455f);
        private static readonly Color DefaultWarningLight = new(0.475f, 0.361f, 0.043f);
        private static readonly Color DefaultInfoDark = new(0.541f, 0.784f, 0.949f);
        private static readonly Color DefaultInfoLight = new(0.157f, 0.420f, 0.541f);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Seeds invariant fixed color constants such as white and transparent before reference resolution.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在引用解析前写入白色与透明等固定颜色常量。
        ///     </para>
        /// </summary>
        internal static void SeedFixedConstants(Dictionary<string, object?> tokens)
        {
            TrySeedColor(tokens, "palette.white", Colors.White);
            TrySeedColor(tokens, "palette.transparent", Colors.Transparent);
            TrySeedColor(tokens, "semantic.palette.white", Colors.White);
            TrySeedColor(tokens, "semantic.palette.transparent", Colors.Transparent);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Materializes base text, surface, and metric defaults before full component derivation so
        ///         explicit accent or component references to base semantic tokens resolve accurately.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在完整组件派生前先物化基础文本、表面和度量默认值，使指向基础语义令牌的显式强调色或组件引用能够正确解析。
        ///     </para>
        /// </summary>
        internal static void MaterializeBaseDerivedDefaults(Dictionary<string, object?> tokens)
        {
            SeedFixedConstants(tokens);
            var palette = BuildPalette(tokens);
            var text = BuildTextTokens(tokens, palette);
            var surface = BuildSurfaceTokens(tokens, palette);
            var metric = BuildMetricTokens(tokens);

            TrySeedColor(tokens, "text.richTitle", text.RichTitle);
            TrySeedColor(tokens, "text.richBody", text.RichBody);
            TrySeedColor(tokens, "text.richSecondary", text.RichSecondary);
            TrySeedColor(tokens, "text.richMuted", text.RichMuted);
            TrySeedColor(tokens, "text.labelPrimary", text.LabelPrimary);
            TrySeedColor(tokens, "text.labelSecondary", text.LabelSecondary);
            TrySeedColor(tokens, "text.sidebarSection", text.SidebarSection);
            TrySeedColor(tokens, "text.grip", text.Grip);
            TrySeedColor(tokens, "text.hint", text.Hint);
            TrySeedColor(tokens, "text.dropdownRow", text.DropdownRow);

            TrySeedColor(tokens, "surface.sidebar", surface.Sidebar);
            TrySeedColor(tokens, "surface.content", surface.Content);
            TrySeedColor(tokens, "surface.entry.bg", surface.Entry.Bg);
            TrySeedColor(tokens, "surface.entry.border", surface.Entry.Border);
            TrySeedColor(tokens, "surface.entry.shadow", surface.Entry.Shadow);
            TrySeedColor(tokens, "surface.inset.bg", surface.Inset.Bg);
            TrySeedColor(tokens, "surface.inset.border", surface.Inset.Border);
            TrySeedColor(tokens, "surface.framed.border", surface.Framed.Border);
            TrySeedColor(tokens, "surface.framed.shadow", surface.Framed.Shadow);

            TrySeedValue(tokens, "metrics.radius.default", (long)metric.Radius.Default);
            TrySeedValue(tokens, "metrics.radius.validation", (long)metric.Radius.Validation);
            TrySeedValue(tokens, "metrics.radius.overlay", (long)metric.Radius.Overlay);
            TrySeedValue(tokens, "metrics.borderWidth.thin", (long)metric.BorderWidth.Thin);
            TrySeedValue(tokens, "metrics.borderWidth.normal", (long)metric.BorderWidth.Normal);
            TrySeedValue(tokens, "metrics.borderWidth.thick", (long)metric.BorderWidth.Thick);
            TrySeedValue(tokens, "metrics.borderWidth.overlay", (long)metric.BorderWidth.Overlay);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Materializes derived semantic and standard component leaf tokens for missing keys before final
        ///         reference resolution, preserving all explicit theme values and references.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在最终引用解析前为缺失键物化派生的语义及标准组件叶令牌，同时完整保留所有显式配置和引用。
        ///     </para>
        /// </summary>
        internal static void MaterializeDerivedDefaults(Dictionary<string, object?> tokens)
        {
            SeedFixedConstants(tokens);
            var palette = BuildPalette(tokens);
            var color = BuildColorTokens(tokens, palette);
            var text = BuildTextTokens(tokens, palette);
            var surface = BuildSurfaceTokens(tokens, palette);
            var metric = BuildMetricTokens(tokens);
            var component = BuildComponentTokens(tokens, palette, text, surface);
            var state = BuildSemanticStateTokens(tokens, palette, text, component, metric);

            TrySeedColor(tokens, "palette.white", color.White);
            TrySeedColor(tokens, "palette.transparent", color.Transparent);
            TrySeedColor(tokens, "semantic.palette.white", color.White);
            TrySeedColor(tokens, "semantic.palette.transparent", color.Transparent);
            TrySeedColor(tokens, "semantic.palette.divider", color.Divider);
            TrySeedColor(tokens, "semantic.palette.unsetPreview", color.UnsetPreview);
            TrySeedColor(tokens, "semantic.palette.modalBackdrop", color.ModalBackdrop);
            TrySeedColor(tokens, "semantic.shadow.ambient", color.Shadow.Ambient);

            TrySeedColor(tokens, "text.richTitle", text.RichTitle);
            TrySeedColor(tokens, "text.richBody", text.RichBody);
            TrySeedColor(tokens, "text.richSecondary", text.RichSecondary);
            TrySeedColor(tokens, "text.richMuted", text.RichMuted);
            TrySeedColor(tokens, "text.labelPrimary", text.LabelPrimary);
            TrySeedColor(tokens, "text.labelSecondary", text.LabelSecondary);
            TrySeedColor(tokens, "text.sidebarSection", text.SidebarSection);
            TrySeedColor(tokens, "text.hoverHighlight", text.HoverHighlight);
            TrySeedColor(tokens, "text.number", text.Number);
            TrySeedColor(tokens, "text.grip", text.Grip);
            TrySeedColor(tokens, "text.hint", text.Hint);
            TrySeedColor(tokens, "text.dropdownRow", text.DropdownRow);

            TrySeedColor(tokens, "surface.sidebar", surface.Sidebar);
            TrySeedColor(tokens, "surface.content", surface.Content);
            TrySeedColor(tokens, "surface.entry.bg", surface.Entry.Bg);
            TrySeedColor(tokens, "surface.entry.border", surface.Entry.Border);
            TrySeedColor(tokens, "surface.entry.shadow", surface.Entry.Shadow);
            TrySeedColor(tokens, "surface.inset.bg", surface.Inset.Bg);
            TrySeedColor(tokens, "surface.inset.border", surface.Inset.Border);
            TrySeedColor(tokens, "surface.framed.border", surface.Framed.Border);
            TrySeedColor(tokens, "surface.framed.shadow", surface.Framed.Shadow);

            TrySeedValue(tokens, "state.disabledOpacity", (double)state.DisabledOpacity);
            TrySeedValue(tokens, "state.disabled.opacity", (double)state.DisabledOpacity);
            TrySeedColor(tokens, "state.disabled.tint", state.DisabledTint);
            TrySeedColor(tokens, "state.disabled.overlay", state.DisabledOverlay);
            TrySeedColor(tokens, "state.disabled.text", state.DisabledText);
            TrySeedColor(tokens, "state.focusRing", state.FocusRing);

            TrySeedValue(tokens, "metrics.radius.default", (long)metric.Radius.Default);
            TrySeedValue(tokens, "metrics.radius.control", (long)state.ControlRadius);
            TrySeedValue(tokens, "metrics.radius.validation", (long)metric.Radius.Validation);
            TrySeedValue(tokens, "metrics.radius.overlay", (long)metric.Radius.Overlay);
            TrySeedValue(tokens, "metrics.radius.pill", (long)state.PillRadius);
            TrySeedValue(tokens, "metrics.borderWidth.thin", (long)metric.BorderWidth.Thin);
            TrySeedValue(tokens, "metrics.borderWidth.normal", (long)metric.BorderWidth.Normal);
            TrySeedValue(tokens, "metrics.borderWidth.thick", (long)metric.BorderWidth.Thick);
            TrySeedValue(tokens, "metrics.borderWidth.overlay", (long)metric.BorderWidth.Overlay);

            TrySeedBgBorder(tokens, "components.sidebarCard.default", component.SidebarCard.Default);
            TrySeedBgBorder(tokens, "components.sidebarCard.selected", component.SidebarCard.Selected);
            TrySeedColor(tokens, "components.sidebarCard.shadow", component.SidebarCard.Shadow);
            TrySeedBgBorder(tokens, "components.chromeMenu.default", component.ChromeMenu.Default);
            TrySeedBgBorder(tokens, "components.chromeMenu.hover", component.ChromeMenu.Hover);
            TrySeedColor(tokens, "components.pageToolbarTray.bg", component.PageToolbarTray.Bg);
            TrySeedColor(tokens, "components.pageToolbarTray.border", component.PageToolbarTray.Border);
            TrySeedColor(tokens, "components.listShell.bg", component.ListShell.Bg);
            TrySeedColor(tokens, "components.listShell.border", component.ListShell.Border);
            TrySeedColor(tokens, "components.listShell.shadow", component.ListShell.Shadow);
            TrySeedBgBorder(tokens, "components.listItem.default", component.ListItem.Default);
            TrySeedBgBorder(tokens, "components.listItem.accent", component.ListItem.Accent);
            TrySeedColor(tokens, "components.listItem.shadow", component.ListItem.Shadow);
            TrySeedColor(tokens, "components.listEditor.bg", component.ListEditor.Bg);
            TrySeedColor(tokens, "components.listEditor.border", component.ListEditor.Border);
            TrySeedBgBorder(tokens, "components.pill.default", component.Pill.Default);
            TrySeedBgBorder(tokens, "components.pill.hover", component.Pill.Hover);
            TrySeedBgBorder(tokens, "components.toggle.on", component.Toggle.On);
            TrySeedBgBorder(tokens, "components.toggle.off", component.Toggle.Off);
            TrySeedBgBorder(tokens, "components.toggle.offHover", component.Toggle.OffHover);
            TrySeedBgBorder(tokens, "components.toggle.disabled", component.Toggle.Disabled);
            TrySeedColor(tokens, "components.toggle.shadow", component.Toggle.Shadow);
            TrySeedColor(tokens, "components.toggle.switch.track.on.bg", state.ToggleTrackOnBg);
            TrySeedColor(tokens, "components.toggle.switch.track.on.border", state.ToggleTrackOnBorder);
            TrySeedColor(tokens, "components.toggle.switch.track.off.bg", state.ToggleTrackOffBg);
            TrySeedColor(tokens, "components.toggle.switch.track.off.border", state.ToggleTrackOffBorder);
            TrySeedColor(tokens, "components.toggle.switch.track.disabled.bg", state.ToggleTrackDisabledBg);
            TrySeedColor(tokens, "components.toggle.switch.track.disabled.border", state.ToggleTrackDisabledBorder);
            TrySeedValue(tokens, "components.toggle.switch.track.layout.cornerRadius", (long)state.PillRadius);
            TrySeedColor(tokens, "components.toggle.switch.thumb.on.bg", state.ToggleThumbOnBg);
            TrySeedColor(tokens, "components.toggle.switch.thumb.on.border", state.ToggleThumbOnBorder);
            TrySeedColor(tokens, "components.toggle.switch.thumb.off.bg", state.ToggleThumbOffBg);
            TrySeedColor(tokens, "components.toggle.switch.thumb.off.border", state.ToggleThumbOffBorder);
            TrySeedColor(tokens, "components.toggle.switch.thumb.disabled.bg", state.ToggleThumbDisabledBg);
            TrySeedColor(tokens, "components.toggle.switch.thumb.disabled.border", state.ToggleThumbDisabledBorder);
            TrySeedValue(tokens, "components.toggle.switch.thumb.layout.cornerRadius", (long)state.ControlRadius);
            TrySeedColor(tokens, "components.slider.grab.highlight", component.Slider.GrabHighlight);
            TrySeedColor(tokens, "components.slider.grab.shadow", component.Slider.GrabShadow);
            TrySeedColor(tokens, "components.slider.track.bg", state.SliderTrackBg);
            TrySeedColor(tokens, "components.slider.track.border", state.SliderTrackBorder);
            TrySeedColor(tokens, "components.slider.track.fill", state.SliderFillBg);
            TrySeedColor(tokens, "components.slider.track.highlight", state.SliderFillHoverBg);
            TrySeedBgBorder(tokens, "components.dropdown.open", component.Dropdown.Open);
            TrySeedBgBorder(tokens, "components.dropdown.hover", component.Dropdown.Hover);
            TrySeedBgBorder(tokens, "components.dropdown.pressed", component.Dropdown.Pressed);
            TrySeedBgBorder(tokens, "components.dropdown.focus", component.Dropdown.Focus);
            TrySeedBgBorder(tokens, "components.stepper.default", component.Stepper.Default);
            TrySeedBgBorder(tokens, "components.stepper.hover", component.Stepper.Hover);
            TrySeedBgBorder(tokens, "components.stepper.neutral", component.Stepper.Neutral);
            TrySeedBgBorder(tokens, "components.dragHandle.default", component.DragHandle.Default);
            TrySeedBgBorder(tokens, "components.dragHandle.selected", component.DragHandle.Selected);
            TrySeedBgBorder(tokens, "components.collapsible.default", component.Collapsible.Default);
            TrySeedBgBorder(tokens, "components.collapsible.hover", component.Collapsible.Hover);
            TrySeedBgBorder(tokens, "components.collapsible.selected", component.Collapsible.Selected);
            TrySeedBgBorder(tokens, "components.collapsible.disabled", component.Collapsible.Disabled);
            TrySeedBgBorder(tokens, "components.sidebarBtn.default", component.SidebarBtn.Default);
            TrySeedBgBorder(tokens, "components.sidebarBtn.hover", component.SidebarBtn.Hover);
            TrySeedBgBorder(tokens, "components.sidebarBtn.selected", component.SidebarBtn.Selected);
            TrySeedBgBorder(tokens, "components.sidebarBtn.selectedHover", component.SidebarBtn.SelectedHover);
            TrySeedBgBorder(tokens, "components.sidebarBtn.utilitySelected", component.SidebarBtn.UtilitySelected);
            TrySeedBgBorder(tokens, "components.sidebarBtn.idleDeep", component.SidebarBtn.IdleDeep);
            TrySeedBgBorder(tokens, "components.sidebarBtn.idleDeepHover", component.SidebarBtn.IdleDeepHover);
            TrySeedBgBorder(tokens, "components.sidebarBtn.idleDeeper", component.SidebarBtn.IdleDeeper);
            TrySeedBgBorder(tokens, "components.sidebarBtn.idleDeeperHover", component.SidebarBtn.IdleDeeperHover);
            TrySeedBgBorder(tokens, "components.sidebarBtn.mod", component.SidebarBtn.Mod);
            TrySeedBgBorder(tokens, "components.sidebarBtn.modHover", component.SidebarBtn.ModHover);
            TrySeedBgBorder(tokens, "components.sidebarBtn.modDeep", component.SidebarBtn.ModDeep);
            TrySeedColor(tokens, "components.sidebarBtn.deep.border", component.SidebarBtn.DeepBorder);
            TrySeedColor(tokens, "components.sidebarBtn.deepHover.border", component.SidebarBtn.DeepBorderHover);
            TrySeedColor(tokens, "components.sidebarBtn.shadow", component.SidebarBtn.Shadow);
            TrySeedColor(tokens, "components.sidebarRail.bg", component.SidebarRail.Bg);
            TrySeedColor(tokens, "components.sidebarRail.border", component.SidebarRail.Border);
            TrySeedColor(tokens, "components.textButton.accent.fg", component.TextButton.Accent.Fg);
            TrySeedColor(tokens, "components.textButton.accent.bg", component.TextButton.Accent.Bg);
            TrySeedColor(tokens, "components.textButton.accent.bgHover", component.TextButton.Accent.BgHover);
            TrySeedColor(tokens, "components.textButton.danger.fg", component.TextButton.Danger.Fg);
            TrySeedColor(tokens, "components.textButton.danger.bg", component.TextButton.Danger.Bg);
            TrySeedColor(tokens, "components.textButton.danger.bgHover", component.TextButton.Danger.BgHover);
            TrySeedColor(tokens, "components.textButton.neutral.fg", component.TextButton.Neutral.Fg);
            TrySeedColor(tokens, "components.textButton.neutral.bg", component.TextButton.Neutral.Bg);
            TrySeedColor(tokens, "components.textButton.neutral.bgHover", component.TextButton.Neutral.BgHover);
            TrySeedBgBorder(tokens, "components.stringValidation.neutral", component.StringValidation.Neutral);
            TrySeedBgBorder(tokens, "components.stringValidation.invalid", component.StringValidation.Invalid);
            TrySeedColor(tokens, "components.overlayPanel.bg", component.OverlayPanel.Bg);
            TrySeedColor(tokens, "components.overlayPanel.border", component.OverlayPanel.Border);
            TrySeedColor(tokens, "components.choiceCenter.highlight.top", component.ChoiceCenter.HighlightTop);
            TrySeedColor(tokens, "components.choiceCenter.highlight.bottom", component.ChoiceCenter.HighlightBottom);
            TrySeedColor(tokens, "components.scrollbar.track.bg", palette.Inset);
            TrySeedColor(tokens, "components.scrollbar.track.border", palette.Border);
            TrySeedColor(tokens, "components.scrollbar.grabber.bg", palette.Thumb);
            TrySeedColor(tokens, "components.scrollbar.grabber.border", palette.Accent);
            TrySeedColor(tokens, "components.scrollbar.grabberHover.bg", palette.ThumbHover);
            TrySeedColor(tokens, "components.scrollbar.grabberHover.border", palette.AccentHover);
            TrySeedColor(tokens, "components.scrollbar.grabberPressed.bg", palette.ThumbPressed);
            TrySeedColor(tokens, "components.scrollbar.grabberPressed.border", palette.Focus);
        }

        public static RitsuShellTheme Build(
            string resolvedId,
            string? displayName,
            Dictionary<string, object?> tokens,
            HashSet<string> presentPrefixes,
            Dictionary<string, JsonElement> extensions)
        {
            var palette = BuildPalette(tokens);
            var color = BuildColorTokens(tokens, palette);
            var text = BuildTextTokens(tokens, palette);
            var surface = BuildSurfaceTokens(tokens, palette);
            var metric = BuildMetricTokens(tokens);
            var component = BuildComponentTokens(tokens, palette, text, surface);
            var font = BuildFontTokens(tokens);
            var state = BuildSemanticStateTokens(tokens, palette, text, component, metric);
            return new(
                resolvedId,
                displayName,
                tokens,
                presentPrefixes,
                color,
                text,
                surface,
                component,
                metric,
                font,
                state,
                extensions);
        }

        internal static RitsuShellTheme RebuildFonts(RitsuShellTheme existing)
        {
            var font = BuildFontTokens(existing.Tokens);
            return new(
                existing.Id,
                existing.DisplayName,
                existing.Tokens,
                existing.PresentPrefixes,
                existing.Color,
                existing.Text,
                existing.Surface,
                existing.Component,
                existing.Metric,
                font,
                existing.State,
                existing.Extensions);
        }

        private static void TrySeedColor(Dictionary<string, object?> tokens, string key, Color value)
        {
            tokens.TryAdd(key, value);
        }

        private static void TrySeedBgBorder(Dictionary<string, object?> tokens, string basePath, BgBorder value)
        {
            TrySeedColor(tokens, basePath + ".bg", value.Bg);
            TrySeedColor(tokens, basePath + ".border", value.Border);
        }

        private static void TrySeedValue(Dictionary<string, object?> tokens, string key, object value)
        {
            tokens.TryAdd(key, value);
        }

        private static ResolvedPalette BuildPalette(Dictionary<string, object?> tokens)
        {
            var canvas = FirstColor(tokens, ["palette.canvas", "surface.content", "surface.entry.bg"],
                DefaultDarkCanvas);
            var isLight = RelativeLuminance(canvas) > 0.45f;

            var sidebar = FirstColor(tokens, ["palette.sidebar", "surface.sidebar"],
                isLight ? Darken(canvas, 0.05f) : Darken(canvas, 0.16f));
            var inset = FirstColor(tokens, ["palette.inset", "surface.inset.bg"],
                isLight ? Darken(canvas, 0.09f) : Darken(canvas, 0.28f));
            var panel = FirstColor(tokens, ["palette.panel", "surface.entry.bg"],
                isLight ? Lighten(canvas, 0.35f) : Lighten(canvas, 0.06f));
            var raised = FirstColor(tokens, ["palette.raised", "components.pill.default.bg"],
                isLight ? Darken(panel, 0.05f) : Lighten(panel, 0.08f));
            var hover = FirstColor(tokens, ["palette.hover", "components.pill.hover.bg"],
                isLight ? Darken(raised, 0.07f) : Lighten(raised, 0.10f));
            var overlay = FirstColor(tokens, ["palette.overlay", "components.overlayPanel.bg"],
                isLight ? Lighten(panel, 0.2f) : Lighten(panel, 0.06f));

            var primary = FirstColor(tokens, ["palette.primary", "text.richTitle", "text.labelPrimary"],
                isLight ? DefaultLightText : DefaultDarkText);
            var body = FirstColor(tokens, ["palette.body", "text.richBody", "text.labelSecondary"],
                primary.Lerp(canvas, 0.12f));
            var secondary = FirstColor(tokens, ["palette.secondary", "text.richSecondary"],
                primary.Lerp(canvas, 0.28f));
            var muted = FirstColor(tokens, ["palette.muted", "text.richMuted", "text.hint"],
                primary.Lerp(canvas, 0.42f));

            var accent = FirstColor(tokens, ["palette.accent", "components.textButton.accent.fg"],
                isLight ? DefaultAccentLight : DefaultAccentDark);
            var accentHover = FirstColor(tokens, ["palette.accentHover", "components.pill.hover.border"],
                isLight ? Darken(accent, 0.12f) : Lighten(accent, 0.22f));
            var focus = FirstColor(tokens, ["palette.focus", "text.hoverHighlight"],
                isLight ? Darken(accent, 0.20f) : Lighten(accent, 0.38f));

            var selected = FirstColor(tokens, ["palette.selected", "components.dropdown.open.bg"],
                panel.Lerp(accent, isLight ? 0.14f : 0.20f));
            var selectedHover = FirstColor(tokens, ["palette.selectedHover", "components.dropdown.hover.bg"],
                panel.Lerp(accent, isLight ? 0.22f : 0.30f));
            var pressed = FirstColor(tokens, ["palette.pressed", "components.dropdown.pressed.bg"],
                panel.Lerp(accent, isLight ? 0.30f : 0.38f));

            var border = FirstColor(tokens, ["palette.border", "surface.entry.border", "surface.framed.border"],
                canvas.Lerp(primary, isLight ? 0.38f : 0.28f));
            var divider = FirstColor(tokens, ["palette.divider", "semantic.palette.divider", "surface.inset.border"],
                canvas.Lerp(border, 0.55f));
            var disabled = FirstColor(tokens, ["palette.disabled", "components.toggle.disabled.bg"],
                canvas.Lerp(panel, 0.45f));
            var disabledBorder = FirstColor(tokens, ["palette.disabledBorder", "components.toggle.disabled.border"],
                disabled.Lerp(border, 0.55f));

            var track = FirstColor(tokens, ["palette.track", "components.slider.track.bg"],
                isLight ? Darken(inset, 0.10f) : Lighten(panel, 0.18f));
            var thumb = FirstColor(tokens, ["palette.thumb", "components.scrollbar.grabber.bg"],
                track.Lerp(accent, 0.45f));
            var thumbHover = FirstColor(tokens, ["palette.thumbHover", "components.scrollbar.grabberHover.bg"],
                thumb.Lerp(accentHover, 0.35f));
            var thumbPressed = FirstColor(tokens, ["palette.thumbPressed", "components.scrollbar.grabberPressed.bg"],
                thumbHover.Lerp(focus, 0.35f));

            var success = FirstColor(tokens, ["palette.success", "components.toggle.on.border"],
                isLight ? DefaultSuccessLight : DefaultSuccessDark);
            var successBg = FirstColor(tokens, ["palette.successBg", "components.toggle.on.bg"],
                isLight ? DefaultSuccessBgLight : DefaultSuccessBgDark);
            var danger = FirstColor(tokens, ["palette.danger", "components.textButton.danger.fg"],
                isLight ? DefaultDangerLight : DefaultDangerDark);
            var dangerBg = FirstColor(tokens, ["palette.dangerBg", "components.textButton.danger.bg"],
                isLight ? DefaultDangerBgLight : DefaultDangerBgDark);
            var dangerHover = FirstColor(tokens, ["palette.dangerHover", "components.textButton.danger.bgHover"],
                isLight ? Darken(dangerBg, 0.08f) : Lighten(dangerBg, 0.14f));
            var info = FirstColor(tokens, ["palette.info", "components.toast.levels.info.accent"],
                isLight ? DefaultInfoLight : DefaultInfoDark);
            var warning = FirstColor(tokens, ["palette.warning", "components.toast.levels.warning.accent"],
                isLight ? DefaultWarningLight : DefaultWarningDark);

            return new(
                isLight,
                canvas,
                sidebar,
                inset,
                panel,
                raised,
                hover,
                overlay,
                selected,
                selectedHover,
                pressed,
                primary,
                body,
                secondary,
                muted,
                focus,
                accent,
                accentHover,
                border,
                divider,
                disabled,
                disabledBorder,
                track,
                thumb,
                thumbHover,
                thumbPressed,
                successBg,
                success,
                danger,
                dangerBg,
                dangerHover,
                info,
                warning);
        }

        private static ColorTokens BuildColorTokens(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadColorOr(tokens, "semantic.palette.white", ReadColorOr(tokens, "palette.white", Colors.White)),
                ReadColorOr(tokens, "semantic.palette.transparent",
                    ReadColorOr(tokens, "palette.transparent", Colors.Transparent)),
                ReadColorOr(tokens, "semantic.palette.divider", p.Divider),
                ReadColorOr(tokens, "semantic.palette.unsetPreview", p.Warning),
                ReadColorOr(tokens, "semantic.palette.modalBackdrop",
                    ReadColorOr(tokens, "palette.modalBackdrop",
                        p.IsLight ? new(0.08f, 0.09f, 0.11f, 0.48f) : new(0f, 0f, 0f, 0.62f))),
                new(ReadColorOr(tokens, "semantic.shadow.ambient",
                    p.IsLight ? new(0.10f, 0.11f, 0.12f, 0.16f) : new(0f, 0f, 0f, 0.30f))));
        }

        private static TextTokens BuildTextTokens(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadColorOr(tokens, "text.richTitle", p.Primary),
                ReadColorOr(tokens, "text.richBody", p.Body),
                ReadColorOr(tokens, "text.richSecondary", p.Secondary),
                ReadColorOr(tokens, "text.richMuted", p.Muted),
                ReadColorOr(tokens, "text.labelPrimary", p.Primary),
                ReadColorOr(tokens, "text.labelSecondary", p.Body),
                ReadColorOr(tokens, "text.sidebarSection", p.Secondary),
                ReadColorOr(tokens, "text.hoverHighlight", p.Focus),
                ReadColorOr(tokens, "text.number", p.Primary),
                ReadColorOr(tokens, "text.grip", p.Secondary),
                ReadColorOr(tokens, "text.hint", p.Muted),
                ReadColorOr(tokens, "text.dropdownRow", p.Primary));
        }

        private static SurfaceTokens BuildSurfaceTokens(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            var defaultFramedShadow = p.IsLight
                ? new Color(0.10f, 0.11f, 0.12f, 0.20f)
                : new Color(0f, 0f, 0f, 0.34f);
            return new(
                ReadColorOr(tokens, "surface.sidebar", p.Sidebar),
                ReadColorOr(tokens, "surface.content", p.Canvas),
                new(
                    ReadColorOr(tokens, "surface.entry.bg", p.Panel),
                    ReadColorOr(tokens, "surface.entry.border", p.Border),
                    ReadColorOr(tokens, "surface.entry.shadow", Colors.Transparent)),
                new(
                    ReadColorOr(tokens, "surface.inset.bg", p.Inset),
                    ReadColorOr(tokens, "surface.inset.border", p.Divider)),
                new(
                    ReadColorOr(tokens, "surface.framed.border", p.Border),
                    ReadColorOr(tokens, "surface.framed.shadow", defaultFramedShadow)));
        }

        private static ComponentTokens BuildComponentTokens(
            Dictionary<string, object?> tokens,
            ResolvedPalette p,
            TextTokens text,
            SurfaceTokens surface)
        {
            return new(
                BuildSidebarCard(tokens, p),
                BuildChromeMenu(tokens, p),
                BuildPageToolbarTray(tokens, p),
                BuildListShell(tokens, p),
                BuildListItem(tokens, p),
                BuildListEditor(tokens, p),
                BuildPill(tokens, p),
                BuildToggle(tokens, p),
                BuildSlider(tokens, p),
                BuildDropdown(tokens, p),
                BuildStepper(tokens, p),
                BuildDragHandle(tokens, p),
                BuildCollapsible(tokens, p),
                BuildSidebarBtn(tokens, p),
                BuildSidebarRail(tokens, p),
                BuildTextButton(tokens, p),
                BuildStringValidation(tokens, p),
                BuildOverlayPanel(tokens, p),
                BuildChoiceCenter(tokens, p, surface, text));
        }

        private static SidebarCardTokens BuildSidebarCard(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadBgBorderOr(tokens, "components.sidebarCard.default", p.Panel, p.Border),
                ReadBgBorderOr(tokens, "components.sidebarCard.selected", p.Selected, p.Accent),
                ReadColorOr(tokens, "components.sidebarCard.shadow", Colors.Transparent));
        }

        private static ChromeMenuTokens BuildChromeMenu(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadBgBorderOr(tokens, "components.chromeMenu.default", p.Panel, p.Border),
                ReadBgBorderOr(tokens, "components.chromeMenu.hover", p.Hover, p.AccentHover));
        }

        private static PageToolbarTrayTokens BuildPageToolbarTray(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadColorOr(tokens, "components.pageToolbarTray.bg", p.Inset),
                ReadColorOr(tokens, "components.pageToolbarTray.border", p.Divider));
        }

        private static ListShellTokens BuildListShell(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            var defaultShadow = p.IsLight
                ? new Color(0.10f, 0.11f, 0.12f, 0.16f)
                : new Color(0f, 0f, 0f, 0.30f);
            return new(
                ReadColorOr(tokens, "components.listShell.bg", p.Inset),
                ReadColorOr(tokens, "components.listShell.border", p.Border),
                ReadColorOr(tokens, "components.listShell.shadow", defaultShadow));
        }

        private static ListItemTokens BuildListItem(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadBgBorderOr(tokens, "components.listItem.default", p.Panel, p.Border),
                ReadBgBorderOr(tokens, "components.listItem.accent", p.Selected, p.Accent),
                ReadColorOr(tokens, "components.listItem.shadow", Colors.Transparent));
        }

        private static ListEditorTokens BuildListEditor(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadColorOr(tokens, "components.listEditor.bg", p.Inset),
                ReadColorOr(tokens, "components.listEditor.border", p.Border));
        }

        private static PillTokens BuildPill(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadBgBorderOr(tokens, "components.pill.default", p.Raised, p.Border),
                ReadBgBorderOr(tokens, "components.pill.hover", p.Hover, p.AccentHover));
        }

        private static ToggleTokens BuildToggle(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            var on = ReadBgBorderOr(tokens, "components.toggle.on", p.SuccessBg, p.Success);
            var off = ReadBgBorderOr(tokens, "components.toggle.off", p.Raised, p.Border);
            var offHoverBg = ReadColorOr(tokens, "components.toggle.offHover.bg", p.Hover);
            var offHoverBorder = ReadColorOr(tokens, "components.toggle.offHover.border", p.AccentHover);
            var disabled = ReadBgBorderOr(tokens, "components.toggle.disabled", p.Disabled, p.DisabledBorder);
            return new(on, off, new(offHoverBg, offHoverBorder), disabled,
                ReadColorOr(tokens, "components.toggle.shadow", Colors.Transparent));
        }

        private static SliderTokens BuildSlider(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadColorOr(tokens, "components.slider.grab.highlight", p.Accent),
                ReadColorOr(tokens, "components.slider.grab.shadow", p.Track));
        }

        private static DropdownTokens BuildDropdown(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            var open = ReadBgBorderOr(tokens, "components.dropdown.open", p.Selected, p.Accent);
            var hoverBg = ReadColorOr(tokens, "components.dropdown.hover.bg", p.SelectedHover);
            var hoverBorder = ReadColorOr(tokens, "components.dropdown.hover.border", open.Border);
            var pressedBg = ReadColorOr(tokens, "components.dropdown.pressed.bg", p.Pressed);
            var pressedBorder = ReadColorOr(tokens, "components.dropdown.pressed.border", open.Border);
            var focus = ReadBgBorderOr(tokens, "components.dropdown.focus", p.SelectedHover, p.Focus);
            return new(open, new(hoverBg, hoverBorder), new(pressedBg, pressedBorder), focus);
        }

        private static StepperTokens BuildStepper(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadBgBorderOr(tokens, "components.stepper.default", p.Raised, p.Border),
                ReadBgBorderOr(tokens, "components.stepper.hover", p.Hover, p.AccentHover),
                ReadBgBorderOr(tokens, "components.stepper.neutral", p.Raised, p.Divider));
        }

        private static DragHandleTokens BuildDragHandle(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadBgBorderOr(tokens, "components.dragHandle.default", p.Raised, p.Border),
                ReadBgBorderOr(tokens, "components.dragHandle.selected", p.SelectedHover, p.Focus));
        }

        private static CollapsibleTokens BuildCollapsible(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadBgBorderOr(tokens, "components.collapsible.default", p.Panel, p.Border),
                ReadBgBorderOr(tokens, "components.collapsible.hover", p.Hover, p.AccentHover),
                ReadBgBorderOr(tokens, "components.collapsible.selected", p.Selected, p.Accent),
                ReadBgBorderOr(tokens, "components.collapsible.disabled", p.Disabled, p.DisabledBorder));
        }

        private static SidebarBtnTokens BuildSidebarBtn(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            var deepBorder = ReadColorOr(tokens, "components.sidebarBtn.deep.border", p.Border);
            var deepHoverBorder = ReadColorOr(tokens, "components.sidebarBtn.deepHover.border", p.AccentHover);
            var defaultPair = ReadBgBorderOr(tokens, "components.sidebarBtn.default", p.Panel, p.Border);
            var hoverPair = ReadBgBorderOr(tokens, "components.sidebarBtn.hover", p.Hover, p.AccentHover);
            var selectedPair = ReadBgBorderOr(tokens, "components.sidebarBtn.selected", p.Selected, p.Accent);
            var selectedHoverPair =
                ReadBgBorderOr(tokens, "components.sidebarBtn.selectedHover", p.SelectedHover, p.Focus);
            return new(
                defaultPair,
                hoverPair,
                selectedPair,
                selectedHoverPair,
                ReadBgBorderOr(tokens, "components.sidebarBtn.utilitySelected", p.Selected, selectedPair.Border),
                ReadBgBorderOr(tokens, "components.sidebarBtn.idleDeep", p.Sidebar, deepBorder),
                ReadBgBorderOr(tokens, "components.sidebarBtn.idleDeepHover", p.Hover, deepHoverBorder),
                ReadBgBorderOr(tokens, "components.sidebarBtn.idleDeeper", p.Inset, deepBorder),
                ReadBgBorderOr(tokens, "components.sidebarBtn.idleDeeperHover", p.Hover, deepHoverBorder),
                ReadBgBorderOr(tokens, "components.sidebarBtn.mod", p.Panel, defaultPair.Border),
                ReadBgBorderOr(tokens, "components.sidebarBtn.modHover", p.Hover, hoverPair.Border),
                ReadBgBorderOr(tokens, "components.sidebarBtn.modDeep", p.Sidebar, deepBorder),
                deepBorder,
                deepHoverBorder,
                ReadColorOr(tokens, "components.sidebarBtn.shadow", Colors.Transparent));
        }

        private static SidebarRailTokens BuildSidebarRail(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadColorOr(tokens, "components.sidebarRail.bg", p.Inset),
                ReadColorOr(tokens, "components.sidebarRail.border", p.Divider));
        }

        private static TextButtonTokens BuildTextButton(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                BuildTextButtonTone(tokens, "components.textButton.accent", p.Accent, p.Selected, p.SelectedHover),
                BuildTextButtonTone(tokens, "components.textButton.danger", p.Danger, p.DangerBg, p.DangerHover),
                BuildTextButtonTone(tokens, "components.textButton.neutral", p.Secondary, p.Raised, p.Hover));
        }

        private static TextButtonToneTokens BuildTextButtonTone(
            Dictionary<string, object?> tokens,
            string basePath,
            Color fallbackFg,
            Color fallbackBg,
            Color fallbackBgHover)
        {
            return new(
                ReadColorOr(tokens, basePath + ".fg", fallbackFg),
                ReadColorOr(tokens, basePath + ".bg", fallbackBg),
                ReadColorOr(tokens, basePath + ".bgHover", fallbackBgHover));
        }

        private static StringValidationTokens BuildStringValidation(Dictionary<string, object?> tokens,
            ResolvedPalette p)
        {
            return new(
                ReadBgBorderOr(tokens, "components.stringValidation.neutral", p.Raised, p.Border),
                ReadBgBorderOr(tokens, "components.stringValidation.invalid", p.DangerBg, p.Danger));
        }

        private static OverlayPanelTokens BuildOverlayPanel(Dictionary<string, object?> tokens, ResolvedPalette p)
        {
            return new(
                ReadColorOr(tokens, "components.overlayPanel.bg", p.Overlay),
                ReadColorOr(tokens, "components.overlayPanel.border", p.Border));
        }

        private static ChoiceCenterTokens BuildChoiceCenter(
            Dictionary<string, object?> tokens,
            ResolvedPalette p,
            SurfaceTokens surface,
            TextTokens text)
        {
            var defaultTop = p.SelectedHover;
            var defaultBottom = p.IsLight ? p.Selected : surface.Entry.Bg.Lerp(text.HoverHighlight, 0.22f);
            return new(
                ReadColorOr(tokens, "components.choiceCenter.highlight.top", defaultTop),
                ReadColorOr(tokens, "components.choiceCenter.highlight.bottom", defaultBottom));
        }

        private static FontSizeMetrics BuildFontSizeMetrics(Dictionary<string, object?> tokens)
        {
            var popupRow = ReadIntOr(tokens, "fontSize.popupRow", 18);
            var tooltipFont = ReadIntOr(tokens, "fontSize.tooltip", 17);
            if (tooltipFont <= 0)
                tooltipFont = popupRow;

            return new(
                ReadIntOr(tokens, "fontSize.button", 18),
                ReadIntOr(tokens, "fontSize.miniButton", 17),
                ReadIntOr(tokens, "fontSize.valueLabel", 17),
                popupRow,
                ReadIntOr(tokens, "fontSize.hintSmall", 15),
                tooltipFont,
                ReadIntOr(tokens, "fontSize.grip", 14),
                ReadIntOr(tokens, "fontSize.pillCount", 15),
                ReadIntOr(tokens, "fontSize.secondary", 16),
                ReadIntOr(tokens, "fontSize.headerArrow", 21),
                ReadIntOr(tokens, "fontSize.headerTitle", 24),
                ReadIntOr(tokens, "fontSize.headerSubtitle", 17),
                ReadIntOr(tokens, "fontSize.pageDescription", 18),
                ReadIntOr(tokens, "fontSize.overlayTitle", 22),
                ReadIntOr(tokens, "fontSize.overlayBody", 16),
                ReadIntOr(tokens, "fontSize.overlayPath", 14),
                ReadIntOr(tokens, "fontSize.settingsEntryButton", 28),
                ReadIntOr(tokens, "fontSize.settingLineTitle", 20));
        }

        private static MetricTokens BuildMetricTokens(Dictionary<string, object?> tokens)
        {
            var defaultRadius = ReadIntOr(tokens, "metrics.radius.default", 0);
            var validationRadius = ReadIntOr(tokens, "metrics.radius.validation", defaultRadius);
            var overlayRadius = ReadIntOr(tokens, "metrics.radius.overlay", defaultRadius);

            return new(
                new(defaultRadius, validationRadius, overlayRadius),
                new(
                    ReadIntOr(tokens, "metrics.borderWidth.thin", 1),
                    ReadIntOr(tokens, "metrics.borderWidth.normal", 2),
                    ReadIntOr(tokens, "metrics.borderWidth.thick", 3),
                    ReadIntOr(tokens, "metrics.borderWidth.overlay", 2)),
                new(
                    ReadFloatOr(tokens, "components.entry.layout.valueMinWidth", 220f),
                    ReadFloatOr(tokens, "components.entry.layout.valueMinHeight", 44f),
                    ReadIntOr(tokens, "components.entry.layout.miniStepperButtonSize", 42)),
                new(
                    ReadFloatOr(tokens, "components.slider.layout.rowMinWidth", 360f),
                    ReadFloatOr(tokens, "components.slider.layout.trackMinWidth", 216f),
                    ReadFloatOr(tokens, "components.slider.layout.valueFieldWidth", 84f),
                    ReadFloatOr(tokens, "components.slider.layout.valueFieldHeight", 40f)),
                new(
                    ReadFloatOr(tokens, "components.choice.layout.rowMinWidth", 280f),
                    ReadFloatOr(tokens, "components.choice.layout.centerMinWidth", 180f)),
                new(
                    ReadFloatOr(tokens, "components.color.layout.rowMinWidth", 300f),
                    ReadFloatOr(tokens, "components.color.layout.swatchSize", 40f)),
                new(
                    ReadFloatOr(tokens, "components.stringEntry.layout.minWidth", 320f),
                    ReadFloatOr(tokens, "components.stringEntry.layout.multilineMinHeight", 104f)),
                new(
                    ReadFloatOr(tokens, "components.keybinding.layout.blockWidth", 400f),
                    ReadFloatOr(tokens, "components.keybinding.layout.captureMinWidth", 300f),
                    ReadIntOr(tokens, "components.keybinding.layout.hintFontSize", 16)),
                new(
                    ReadIntOr(tokens, "components.overlayPanel.layout.paddingH", 20),
                    ReadIntOr(tokens, "components.overlayPanel.layout.paddingV", 18)),
                new(
                    ReadFloatOr(tokens, "components.sidebar.layout.width", 300f),
                    ReadFloatOr(tokens, "components.sidebar.layout.pageRowMinHeight", 36f),
                    ReadFloatOr(tokens, "components.sidebar.layout.sectionRowMinHeight", 30f),
                    ReadIntOr(tokens, "components.sidebar.layout.modListSeparation", 7),
                    ReadIntOr(tokens, "components.sidebar.layout.modCardInnerSeparation", 4),
                    ReadIntOr(tokens, "components.sidebar.layout.pageTreeSeparation", 4),
                    ReadIntOr(tokens, "components.sidebar.layout.sectionRailSeparation", 3),
                    ReadIntOr(tokens, "components.sidebar.layout.cardInnerMargin", 6),
                    ReadBoolOr(tokens, "components.sidebar.layout.showInlinePageCount", false)),
                BuildFontSizeMetrics(tokens));
        }

        private static FontTokens BuildFontTokens(Dictionary<string, object?> tokens)
        {
            return new(
                ReadFont(tokens, "fontFamily.body", FontType.Regular),
                ReadFont(tokens, "fontFamily.bodyBold", FontType.Bold),
                ReadFont(tokens, "fontFamily.button", FontType.Bold));
        }

        private static RitsuShellSemanticTokens BuildSemanticStateTokens(
            Dictionary<string, object?> tokens,
            ResolvedPalette p,
            TextTokens text,
            ComponentTokens component,
            MetricTokens metric)
        {
            var disabledOpacity = Math.Clamp(
                ReadFloatOr(tokens, "state.disabled.opacity",
                    ReadFloatOr(tokens, "state.disabledOpacity", 0.68f)),
                0.25f,
                1f);
            var disabledTint = ReadColorOr(tokens, "state.disabled.tint", Colors.White);
            var disabledOverlay = ReadColorOr(tokens, "state.disabled.overlay", Colors.Transparent);
            var disabledText = ReadColorOr(tokens, "state.disabled.text", p.Muted);

            var toggleTrackOnBg =
                ReadColorOr(tokens, "components.toggle.switch.track.on.bg", component.Toggle.On.Border);
            var toggleTrackOnBorder = ReadColorOr(tokens, "components.toggle.switch.track.on.border",
                p.IsLight ? Darken(toggleTrackOnBg, 0.20f) : Lighten(toggleTrackOnBg, 0.12f));
            var toggleTrackOffBg = ReadColorOr(tokens, "components.toggle.switch.track.off.bg",
                p.Inset.Lerp(p.Border, 0.45f));
            var toggleTrackOffBorder = ReadColorOr(tokens, "components.toggle.switch.track.off.border", p.Border);
            var toggleTrackDisabledBg = ReadColorOr(tokens, "components.toggle.switch.track.disabled.bg", p.Disabled);
            var toggleTrackDisabledBorder =
                ReadColorOr(tokens, "components.toggle.switch.track.disabled.border", p.DisabledBorder);

            var contrastThumbOn = PickHigherContrast(CompositeOver(toggleTrackOnBg, component.Toggle.On.Bg), p.Inset,
                Colors.White);
            var toggleThumbOnBg =
                TryReadColor(tokens, "components.toggle.switch.thumb.on.bg", out var explicitThumbOn) &&
                ContrastRatio(
                    CompositeOver(explicitThumbOn, CompositeOver(toggleTrackOnBg, component.Toggle.On.Bg)),
                    CompositeOver(toggleTrackOnBg, component.Toggle.On.Bg)) >= 3.0f
                    ? explicitThumbOn
                    : contrastThumbOn;
            var toggleThumbOnBorder = ReadColorOr(tokens, "components.toggle.switch.thumb.on.border",
                PickHigherContrast(CompositeOver(toggleThumbOnBg, toggleTrackOnBg), p.Inset, p.Primary));

            var contrastThumbOff = PickHigherContrast(CompositeOver(toggleTrackOffBg, component.Toggle.Off.Bg),
                p.Primary, p.Inset);
            var toggleThumbOffBg =
                TryReadColor(tokens, "components.toggle.switch.thumb.off.bg", out var explicitThumbOff) &&
                ContrastRatio(
                    CompositeOver(explicitThumbOff, CompositeOver(toggleTrackOffBg, component.Toggle.Off.Bg)),
                    CompositeOver(toggleTrackOffBg, component.Toggle.Off.Bg)) >= 3.0f
                    ? explicitThumbOff
                    : contrastThumbOff;
            var toggleThumbOffBorder = ReadColorOr(tokens, "components.toggle.switch.thumb.off.border", p.Inset);

            var toggleThumbDisabledBg = ReadColorOr(tokens, "components.toggle.switch.thumb.disabled.bg", p.Muted);
            var toggleThumbDisabledBorder =
                ReadColorOr(tokens, "components.toggle.switch.thumb.disabled.border", p.Disabled);

            var sliderTrackBg = ReadColorOr(tokens, "components.slider.track.bg",
                p.IsLight ? p.Inset : p.Inset.Lerp(p.Track, 0.55f));
            var sliderTrackBorder = ReadColorOr(tokens, "components.slider.track.border", p.Border);
            var sliderFillBg = ReadColorOr(tokens, "components.slider.track.fill",
                ReadColorOr(tokens, "components.slider.fill.bg", p.Accent));
            var sliderFillHoverBg = ReadColorOr(tokens, "components.slider.track.highlight", p.AccentHover);

            var defaultShadowColor = p.IsLight
                ? new Color(0.08f, 0.09f, 0.10f, 0.22f)
                : new Color(0f, 0f, 0f, 0.42f);
            var overlayShadowColor = ReadColorOr(tokens, "metrics.shadow.overlayColor", defaultShadowColor);
            var overlayShadowSize = ReadIntOr(tokens, "metrics.shadow.overlay", 10);
            var popupShadowColor = ReadColorOr(tokens, "metrics.shadow.popupColor", defaultShadowColor);
            var popupShadowSize = ReadIntOr(tokens, "metrics.shadow.popup", 8);
            var tooltipShadowColor = ReadColorOr(tokens, "metrics.shadow.tooltipColor", defaultShadowColor);
            var tooltipShadowSize = ReadIntOr(tokens, "metrics.shadow.tooltip", 6);

            var controlRadius = ReadIntOr(tokens, "metrics.radius.control", metric.Radius.Default);
            var pillRadius = ReadIntOr(tokens, "metrics.radius.pill",
                metric.Radius.Default > 0 ? Math.Max(metric.Radius.Default, 12) : 0);

            var focusRing = ReadColorOr(tokens, "state.focusRing", text.HoverHighlight);

            return new(
                p.Accent,
                p.AccentHover,
                p.Success,
                p.SuccessBg,
                p.Warning,
                p.Danger,
                p.DangerBg,
                p.DangerHover,
                p.Info,
                focusRing,
                disabledOpacity,
                disabledTint,
                disabledOverlay,
                p.Disabled,
                p.DisabledBorder,
                disabledText,
                p.IsLight,
                toggleTrackOnBg,
                toggleTrackOnBorder,
                toggleTrackOffBg,
                toggleTrackOffBorder,
                toggleTrackDisabledBg,
                toggleTrackDisabledBorder,
                toggleThumbOnBg,
                toggleThumbOnBorder,
                toggleThumbOffBg,
                toggleThumbOffBorder,
                toggleThumbDisabledBg,
                toggleThumbDisabledBorder,
                sliderTrackBg,
                sliderTrackBorder,
                sliderFillBg,
                sliderFillHoverBg,
                overlayShadowColor,
                overlayShadowSize,
                popupShadowColor,
                popupShadowSize,
                tooltipShadowColor,
                tooltipShadowSize,
                controlRadius,
                pillRadius,
                ReadFloatOr(tokens, "components.sidebar.layout.modGroupRowMinHeight", 44f),
                ReadFloatOr(tokens, "components.sidebar.layout.pageRowMinHeight", 36f),
                ReadFloatOr(tokens, "components.sidebar.layout.sectionRowMinHeight", 30f),
                ReadFloatOr(tokens, "components.sidebar.layout.utilityRowMinHeight", 36f));
        }

        private static Color FirstColor(Dictionary<string, object?> tokens, ReadOnlySpan<string> paths, Color fallback)
        {
            foreach (var path in paths)
                if (TryReadColor(tokens, path, out var color))
                    return color;

            return fallback;
        }

        private static Color ReadColorOr(Dictionary<string, object?> tokens, string path, Color fallback)
        {
            return TryReadColor(tokens, path, out var color) ? color : fallback;
        }

        private static bool TryReadColor(Dictionary<string, object?> tokens, string path, out Color color)
        {
            color = Colors.Transparent;
            return tokens.TryGetValue(path, out var raw) &&
                   RitsuShellThemeValueCoerce.TryAsColor(raw, out color);
        }

        private static BgBorder ReadBgBorderOr(
            Dictionary<string, object?> tokens,
            string basePath,
            Color fallbackBg,
            Color fallbackBorder)
        {
            return new(
                ReadColorOr(tokens, basePath + ".bg", fallbackBg),
                ReadColorOr(tokens, basePath + ".border", fallbackBorder));
        }

        private static int ReadIntOr(Dictionary<string, object?> tokens, string path, int fallback)
        {
            if (!tokens.TryGetValue(path, out var raw) || !RitsuShellThemeValueCoerce.TryAsDouble(raw, out var v))
                return fallback;

            var rounded = Math.Round(v, MidpointRounding.AwayFromZero);
            return rounded is >= int.MinValue and <= int.MaxValue ? (int)rounded : fallback;
        }

        private static float ReadFloatOr(Dictionary<string, object?> tokens, string path, float fallback)
        {
            return tokens.TryGetValue(path, out var raw) &&
                   RitsuShellThemeValueCoerce.TryAsDouble(raw, out var v) &&
                   v is >= -float.MaxValue and <= float.MaxValue
                ? (float)v
                : fallback;
        }

        private static bool ReadBoolOr(Dictionary<string, object?> tokens, string path, bool fallback)
        {
            return tokens.TryGetValue(path, out var raw) &&
                   RitsuShellThemeValueCoerce.TryAsBool(raw, out var v)
                ? v
                : fallback;
        }

        private static Font ReadFont(Dictionary<string, object?> tokens, string path, FontType fontType)
        {
            tokens.TryGetValue(path, out var raw);
            return RitsuShellThemeValueCoerce.AsFont(raw, fontType);
        }

        internal static Color CompositeOver(Color foreground, Color background)
        {
            var a = Math.Clamp(foreground.A, 0f, 1f);
            if (a >= 0.999f)
                return new(foreground.R, foreground.G, foreground.B);

            var inv = 1f - a;
            return new(
                foreground.R * a + background.R * inv,
                foreground.G * a + background.G * inv,
                foreground.B * a + background.B * inv);
        }

        internal static float RelativeLuminance(Color c)
        {
            return 0.2126f * Linearize(c.R) + 0.7152f * Linearize(c.G) + 0.0722f * Linearize(c.B);

            static float Linearize(float channel)
            {
                return channel <= 0.04045f
                    ? channel / 12.92f
                    : MathF.Pow((channel + 0.055f) / 1.055f, 2.4f);
            }
        }

        internal static float ContrastRatio(Color a, Color b)
        {
            var l1 = RelativeLuminance(a);
            var l2 = RelativeLuminance(b);
            var lighter = MathF.Max(l1, l2);
            var darker = MathF.Min(l1, l2);
            return (lighter + 0.05f) / (darker + 0.05f);
        }

        internal static Color PickHigherContrast(Color background, Color candidateA, Color candidateB)
        {
            return ContrastRatio(background, candidateA) >= ContrastRatio(background, candidateB)
                ? candidateA
                : candidateB;
        }

        private static Color Darken(Color color, float amount)
        {
            return color.Lerp(Colors.Black, Math.Clamp(amount, 0f, 1f));
        }

        private static Color Lighten(Color color, float amount)
        {
            return color.Lerp(Colors.White, Math.Clamp(amount, 0f, 1f));
        }

        private readonly record struct ResolvedPalette(
            bool IsLight,
            Color Canvas,
            Color Sidebar,
            Color Inset,
            Color Panel,
            Color Raised,
            Color Hover,
            Color Overlay,
            Color Selected,
            Color SelectedHover,
            Color Pressed,
            Color Primary,
            Color Body,
            Color Secondary,
            Color Muted,
            Color Focus,
            Color Accent,
            Color AccentHover,
            Color Border,
            Color Divider,
            Color Disabled,
            Color DisabledBorder,
            Color Track,
            Color Thumb,
            Color ThumbHover,
            Color ThumbPressed,
            Color SuccessBg,
            Color Success,
            Color Danger,
            Color DangerBg,
            Color DangerHover,
            Color Info,
            Color Warning);
    }
}
