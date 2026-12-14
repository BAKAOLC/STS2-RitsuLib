using Godot;
using MegaCrit.Sts2.addons.mega_text;
using STS2RitsuLib.Ui.Controls;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Ui.Toast;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Creates themed controls, shared shell style boxes, and modal dialogs used by RitsuLib mod settings
    ///         pages.
    ///     </para>
    ///     <para xml:lang="zh-CN">创建 RitsuLib 模组设置页面使用的主题控件、共享界面样式框与模态对话框。</para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Call these Godot UI helpers on the main thread. Style-box factory methods return shared cached
    ///         <see cref="StyleBoxFlat" /> instances that must not be mutated or freed directly; duplicate a style
    ///         before customizing it.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         请在 Godot 主线程调用这些界面辅助方法。样式框工厂方法返回共享缓存的 <see cref="StyleBoxFlat" /> 实例，
    ///         不得直接修改或释放；如需自定义，请先复制后再修改。
    ///     </para>
    /// </remarks>
    public static partial class ModSettingsUiFactory
    {
        private const float DisabledOpacityFactorFallback = 0.78f;
        private const string DisabledOpacityTokenPath = "semantic.state.disabled.opacity";
        private const string DisabledTintTokenPath = "semantic.state.disabled.tint";
        private const string DisabledOverlayTokenPath = "semantic.state.disabled.overlay";
        private const string DisabledFixedTokenPath = "semantic.state.disabled.fixed";

        private const string DisabledStylePathMetaKey = "__ritsu_disabled_style_path";

        private const double ContextMenuLongPressSeconds = 0.55;
        private const string ContextMenuButtonMetaKey = "_ritsulib_context_menu_button";

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a themed settings-sidebar button for a mod group, page, section, or utility row.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建用于模组分组、页面、设置节或工具行的主题设置侧边栏按钮。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The button label and tooltip text.</para>
        ///     <para xml:lang="zh-CN">按钮标签与提示文本。</para>
        /// </param>
        /// <param name="onPressed">
        ///     <para xml:lang="en">The action invoked when the button is pressed.</para>
        ///     <para xml:lang="zh-CN">按钮按下时调用的操作。</para>
        /// </param>
        /// <param name="kind">
        ///     <para xml:lang="en">
        ///         The sidebar row role that selects its typography and surface styling. Defaults to
        ///         <see cref="ModSettingsSidebarItemKind.Page" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于选择字体与表面样式的侧边栏项类型，默认为 <see cref="ModSettingsSidebarItemKind.Page" />。
        ///     </para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional prefix displayed before the main label when non-whitespace.</para>
        ///     <para xml:lang="zh-CN">非空白时显示在主标签之前的可选前缀文本。</para>
        /// </param>
        /// <param name="indentLevel">
        ///     <para xml:lang="en">The visual nesting level; negative values are treated as zero.</para>
        ///     <para xml:lang="zh-CN">视觉层级缩进级别；负值按零处理。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured sidebar button control.</para>
        ///     <para xml:lang="zh-CN">配置完成的侧边栏按钮控件。</para>
        /// </returns>
        public static ModSettingsSidebarButton CreateSidebarButton(string text, Action onPressed,
            ModSettingsSidebarItemKind kind = ModSettingsSidebarItemKind.Page,
            string? prefix = null,
            int indentLevel = 0)
        {
            return RitsuControlFactory.CreateSidebarButton(text, onPressed, kind, prefix,
                indentLevel);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a noninteractive horizontal divider bound to the active shell theme.</para>
        ///     <para xml:lang="zh-CN">创建绑定到当前界面主题的不可交互水平分隔线。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A newly created themed divider control.</para>
        ///     <para xml:lang="zh-CN">新建的主题分隔线控件。</para>
        /// </returns>
        public static ColorRect CreateDivider()
        {
            return RitsuControlFactory.CreateDivider();
        }

        private static Control CreateSettingLine<TValue>(ModSettingsUiContext context,
            Func<string> labelProvider,
            Func<string> descriptionBodyProvider, Control valueControl, IModSettingsValueBinding<TValue> binding,
            ModSettingsText? labelRefreshSource = null,
            ModSettingsText? descriptionRefreshSource = null)
        {
            var line = CreateSettingLine(context, labelProvider, descriptionBodyProvider, valueControl,
                CreateEntryActionsButton(context, binding),
                labelRefreshSource, descriptionRefreshSource);
            AttachModifiedFromDefaultIndicator(context, line, binding);
            return line;
        }

        private static Control CreateSettingLine<TValue>(ModSettingsUiContext context,
            Func<string> labelProvider,
            Func<string> descriptionBodyProvider, Control valueControl, IModSettingsValueBinding<TValue> binding,
            ModSettingsMenuCapabilities capabilities,
            ModSettingsText? labelRefreshSource = null,
            ModSettingsText? descriptionRefreshSource = null)
        {
            var line = CreateSettingLine(context, labelProvider, descriptionBodyProvider, valueControl,
                CreateEntryActionsButton(context, binding, capabilities),
                labelRefreshSource, descriptionRefreshSource);
            AttachModifiedFromDefaultIndicator(context, line, binding);
            return line;
        }

        private static Control CreateSettingLine(ModSettingsUiContext context, Func<string> labelProvider,
            Func<string> descriptionBodyProvider, Control valueControl, Control? actionControl = null,
            ModSettingsText? labelRefreshSource = null,
            ModSettingsText? descriptionRefreshSource = null)
        {
            var line = new FastSettingLine(valueControl);
            line.Bind(context, ResolveLabelText, descriptionBodyProvider, actionControl,
                labelRefreshSource, descriptionRefreshSource);
            return line;

            string ResolveLabelText()
            {
                var s = labelProvider();
                return string.IsNullOrWhiteSpace(s)
                    ? ModSettingsLocalization.Get("entry.label.empty", "-")
                    : s;
            }
        }

        internal static void AttachContextMenuTargets(Control line, Control valueControl,
            ModSettingsActionsButton button, bool overwriteExisting = true)
        {
            AttachContextMenuSurface(line, button, true, overwriteExisting);
            if (!ReferenceEquals(line, valueControl) && !line.IsAncestorOf(valueControl))
                AttachContextMenuSurface(valueControl, button, true, overwriteExisting);
        }

        private static void AttachContextMenuSurface(Control target, ModSettingsActionsButton button,
            bool attachRoot = false, bool overwriteExisting = true)
        {
            if (attachRoot || ShouldAttachContextMenuDescendant(target))
                AttachContextMenu(target, button, overwriteExisting);

            foreach (var child in target.GetChildren())
                if (child is Control childControl)
                    AttachContextMenuSurface(childControl, button, false, overwriteExisting);
        }

        private static bool ShouldAttachContextMenuDescendant(Control control)
        {
            if (control.MouseFilter != Control.MouseFilterEnum.Ignore)
                return true;

            return control is BaseButton or LineEdit or TextEdit or HSlider or OptionButton or ColorPickerButton
                or MenuButton;
        }

        internal static void AttachContextMenu(Control target, ModSettingsActionsButton button,
            bool overwriteExisting = true)
        {
            if (!overwriteExisting && target.HasMeta(ContextMenuButtonMetaKey))
                return;

            target.SetMeta(ContextMenuButtonMetaKey, button);

            if (target.HasMeta(ContextMenuAttachedMetaKey))
                return;

            target.SetMeta(ContextMenuAttachedMetaKey, true);

            if (target.MouseFilter == Control.MouseFilterEnum.Ignore)
                target.MouseFilter = Control.MouseFilterEnum.Pass;

            object? activeLongPressToken;

            target.GuiInput += @event =>
            {
                switch (@event)
                {
                    case InputEventScreenTouch touch:
                    {
                        if (touch.Pressed)
                        {
                            var currentButton = ResolveContextMenuButton(target);
                            if (currentButton == null || !CanOpenContextMenu(target, currentButton))
                            {
                                ResolveContextMenuButton(target)?.ForceCloseDropdown();
                                activeLongPressToken = null;
                                return;
                            }

                            var pendingTouchPosition =
                                target.GetGlobalTransformWithCanvas().Origin + touch.Position;
                            var token = new object();
                            activeLongPressToken = token;
                            var tree = target.GetTree();
                            var timer = tree?.CreateTimer(ContextMenuLongPressSeconds);
                            if (timer != null)
                                timer.Timeout += () =>
                                {
                                    if (!GodotObject.IsInstanceValid(target))
                                    {
                                        activeLongPressToken = null;
                                        return;
                                    }

                                    if (!ReferenceEquals(activeLongPressToken, token))
                                        return;
                                    activeLongPressToken = null;
                                    var resolveContextMenuButton = ResolveContextMenuButton(target);
                                    if (resolveContextMenuButton == null ||
                                        !CanOpenContextMenu(target, resolveContextMenuButton))
                                    {
                                        resolveContextMenuButton?.ForceCloseDropdown();
                                        return;
                                    }

                                    resolveContextMenuButton.OpenAt(pendingTouchPosition);
                                };
                        }
                        else
                        {
                            activeLongPressToken = null;
                        }

                        return;
                    }
                    case InputEventScreenDrag:
                        activeLongPressToken = null;
                        return;
                }

                if (@event is not InputEventMouseButton
                    {
                        Pressed: true,
                        ButtonIndex: MouseButton.Right,
                    })
                    return;

                var menuButton = ResolveContextMenuButton(target);
                if (menuButton == null || !CanOpenContextMenu(target, menuButton))
                {
                    menuButton?.ForceCloseDropdown();
                    return;
                }

                menuButton.OpenAt(target.GetGlobalMousePosition());
                target.GetViewport().SetInputAsHandled();
            };
        }

        private static ModSettingsActionsButton? ResolveContextMenuButton(Control target)
        {
            if (!target.HasMeta(ContextMenuButtonMetaKey))
                return null;

            return target.GetMeta(ContextMenuButtonMetaKey).AsGodotObject() as ModSettingsActionsButton;
        }

        private static bool CanOpenContextMenu(Control target, ModSettingsActionsButton button)
        {
            if (!GodotObject.IsInstanceValid(target) || !GodotObject.IsInstanceValid(button))
                return false;
            if (!button.IsVisibleInTree() || button.Disabled || button.ProcessMode == Node.ProcessModeEnum.Disabled)
                return false;
            return !IsControlEffectivelyDisabled(target);
        }

        private static bool IsControlEffectivelyDisabled(Control control)
        {
            for (Node? n = control; n != null; n = n.GetParent())
            {
                if (n is not Control c)
                    continue;
                if (c.ProcessMode == Node.ProcessModeEnum.Disabled)
                    return true;
                if (c is BaseButton { Disabled: true })
                    return true;
            }

            return false;
        }

        internal static Control? CreateEntryActionsButton<TValue>(ModSettingsUiContext context,
            IModSettingsValueBinding<TValue> binding,
            ModSettingsMenuCapabilities capabilities = ModSettingsMenuCapabilities.All)
        {
            if (!HasBindingActions(binding, capabilities))
                return null;

            return new ModSettingsActionsButton(() => BuildBindingActions(context, binding, capabilities),
                context.RequestRefresh);
        }

        private static bool HasBindingActions<TValue>(IModSettingsValueBinding<TValue> binding,
            ModSettingsMenuCapabilities capabilities)
        {
            if (capabilities.HasFlag(ModSettingsMenuCapabilities.Copy) ||
                capabilities.HasFlag(ModSettingsMenuCapabilities.Paste))
                return true;

            if (capabilities.HasFlag(ModSettingsMenuCapabilities.ResetToDefault) &&
                binding is IDefaultModSettingsValueBinding<TValue>)
                return true;

            return ModSettingsUiActionRegistry.HasBindingActionAppender<TValue>();
        }

        private static List<ModSettingsMenuAction> BuildBindingActions<TValue>(ModSettingsUiContext context,
            IModSettingsValueBinding<TValue> binding, ModSettingsMenuCapabilities capabilities)
        {
            var actions = new List<ModSettingsMenuAction>();
            if (capabilities.HasFlag(ModSettingsMenuCapabilities.ResetToDefault) &&
                binding is IDefaultModSettingsValueBinding<TValue> defaults)
                actions.Add(new(
                    ModSettingsStandardActionIds.ResetToDefault,
                    ModSettingsLocalization.Get("button.resetDefault", "Reset to default"),
                    true,
                    () =>
                    {
                        binding.Write(defaults.CreateDefaultValue());
                        context.MarkDirty(binding);
                        context.RequestRefresh();
                        RitsuToastService.ShowInfo(
                            ModSettingsLocalization.Get("toast.resetEntry", "Reset setting to default."));
                    }));

            if (capabilities.HasFlag(ModSettingsMenuCapabilities.Copy))
                actions.Add(new(
                    ModSettingsStandardActionIds.Copy,
                    ModSettingsLocalization.Get("button.copy", "Copy data"),
                    true,
                    () =>
                    {
                        CopyBindingValueToClipboard(binding);
                        context.RequestRefresh();
                        RitsuToastService.ShowInfo(
                            ModSettingsLocalization.Get("toast.copied", "Copied to clipboard."));
                    }));
            if (capabilities.HasFlag(ModSettingsMenuCapabilities.Paste))
                actions.Add(new(
                    ModSettingsStandardActionIds.Paste,
                    ModSettingsLocalization.Get("button.paste", "Paste data"),
                    () => CanPasteBindingValueFromClipboard(binding),
                    () =>
                    {
                        if (!TryPasteBindingValueFromClipboard(context, binding)) return;
                        context.MarkDirty(binding);
                        context.RequestRefresh();
                        RitsuToastService.ShowInfo(
                            ModSettingsLocalization.Get("toast.pasted", "Pasted from clipboard."));
                    }));
            ModSettingsUiActionRegistry.AppendBindingActions(context, binding, actions);
            return actions;
        }

        internal static List<ModSettingsMenuAction> BuildListItemMenuActions<TItem>(ModSettingsUiContext context,
            ModSettingsListItemContext<TItem> itemContext, ModSettingsMenuCapabilities capabilities)
        {
            var actions = new List<ModSettingsMenuAction>
            {
                new(ModSettingsStandardActionIds.MoveUp, ModSettingsLocalization.Get("button.moveUp", "Move up"),
                    itemContext.CanMoveUp,
                    itemContext.MoveUp),
                new(ModSettingsStandardActionIds.MoveDown, ModSettingsLocalization.Get("button.moveDown", "Move down"),
                    itemContext.CanMoveDown,
                    itemContext.MoveDown),
                new(ModSettingsStandardActionIds.Duplicate,
                    ModSettingsLocalization.Get("button.duplicate", "Duplicate"),
                    itemContext.SupportsStructuredClipboard,
                    itemContext.Duplicate),
                new(ModSettingsStandardActionIds.Remove, ModSettingsLocalization.Get("button.remove", "Remove"), true,
                    itemContext.Remove),
            };
            if (capabilities.HasFlag(ModSettingsMenuCapabilities.Copy))
                actions.Insert(actions.Count - 1,
                    new(ModSettingsStandardActionIds.Copy, ModSettingsLocalization.Get("button.copy", "Copy data"),
                        itemContext.SupportsStructuredClipboard,
                        () => { itemContext.TryCopyToClipboard(); }));
            if (capabilities.HasFlag(ModSettingsMenuCapabilities.Paste))
                actions.Insert(actions.Count - 1,
                    new(ModSettingsStandardActionIds.Paste, ModSettingsLocalization.Get("button.paste", "Paste data"),
                        itemContext.CanPasteFromClipboard,
                        () => { itemContext.TryPasteFromClipboard(); }));
            ModSettingsUiActionRegistry.AppendListItemActions(context, itemContext, actions);
            return actions;
        }

        internal static List<ModSettingsMenuAction> BuildPageMenuActions(ModSettingsUiContext context,
            ModSettingsPageUiContext pageContext)
        {
            var actions = new List<ModSettingsMenuAction>();
            if (pageContext.Page.MenuCapabilities.HasFlag(ModSettingsMenuCapabilities.Copy))
                actions.Add(new(ModSettingsStandardActionIds.PageCopy,
                    ModSettingsLocalization.Get("button.copy", "Copy data"),
                    true,
                    () =>
                    {
                        ModSettingsUiChromeClipboard.TryCopyPage(pageContext);
                        context.RequestRefresh();
                        RitsuToastService.ShowInfo(
                            ModSettingsLocalization.Get("toast.copiedPage", "Copied page settings to clipboard."));
                    }));
            if (pageContext.Page.MenuCapabilities.HasFlag(ModSettingsMenuCapabilities.Paste))
                actions.Add(new(ModSettingsStandardActionIds.PagePaste,
                    ModSettingsLocalization.Get("button.paste", "Paste data"),
                    () => ModSettingsInteractionPolicy.CanMutateAnyEntry(pageContext.Page) &&
                          ModSettingsUiChromeClipboard.CanPastePage(pageContext),
                    () =>
                    {
                        var result = ModSettingsUiChromeClipboard.TryPastePageDetailed(pageContext);
                        context.RequestRefresh();
                        NotifyBulkPasteFeedback(result);
                    }));
            if (pageContext.Page.MenuCapabilities.HasFlag(ModSettingsMenuCapabilities.ResetToDefault) &&
                PageHasResettableEntries(pageContext.Page))
                actions.Add(new(ModSettingsStandardActionIds.PageResetToDefault,
                    ModSettingsLocalization.Get("button.resetPageDefaults", "Reset page to defaults"),
                    () => PageCanResetToDefault(pageContext.Page),
                    () => ConfirmResetPageToDefaults(context, pageContext)));
            ModSettingsUiActionRegistry.AppendPageActions(context, pageContext, actions);
            return actions;
        }

        internal static List<ModSettingsMenuAction> BuildSectionMenuActions(ModSettingsUiContext context,
            ModSettingsSectionUiContext sectionContext)
        {
            var actions = new List<ModSettingsMenuAction>();
            if (sectionContext.Section.MenuCapabilities.HasFlag(ModSettingsMenuCapabilities.Copy))
                actions.Add(new(ModSettingsStandardActionIds.SectionCopy,
                    ModSettingsLocalization.Get("button.copy", "Copy data"),
                    true,
                    () =>
                    {
                        ModSettingsUiChromeClipboard.TryCopySection(sectionContext);
                        context.RequestRefresh();
                        RitsuToastService.ShowInfo(
                            ModSettingsLocalization.Get("toast.copiedSection",
                                "Copied section settings to clipboard."));
                    }));
            if (sectionContext.Section.MenuCapabilities.HasFlag(ModSettingsMenuCapabilities.Paste))
                actions.Add(new(ModSettingsStandardActionIds.SectionPaste,
                    ModSettingsLocalization.Get("button.paste", "Paste data"),
                    () => ModSettingsInteractionPolicy.CanMutateAnyEntry(sectionContext.Page,
                              sectionContext.Section) &&
                          ModSettingsUiChromeClipboard.CanPasteSection(sectionContext),
                    () =>
                    {
                        var result = ModSettingsUiChromeClipboard.TryPasteSectionDetailed(sectionContext);
                        context.RequestRefresh();
                        NotifyBulkPasteFeedback(result);
                    }));
            if (sectionContext.Section.MenuCapabilities.HasFlag(ModSettingsMenuCapabilities.ResetToDefault) &&
                SectionHasResettableEntries(sectionContext.Section))
                actions.Add(new(ModSettingsStandardActionIds.SectionResetToDefault,
                    ModSettingsLocalization.Get("button.resetSectionDefaults", "Reset section to defaults"),
                    () => SectionCanResetToDefault(sectionContext.Page, sectionContext.Section),
                    () => ConfirmResetSectionToDefaults(context, sectionContext)));
            ModSettingsUiActionRegistry.AppendSectionActions(context, sectionContext, actions);
            return actions;
        }

        private static void NotifyBulkPasteFeedback(ModSettingsUiChromeClipboard.BulkPasteResult result)
        {
            if (result.HandledBySubscriber)
                return;

            var unapplied = result.SkippedCount + result.FailedCount;
            switch (result.AppliedCount)
            {
                case > 0 when unapplied == 0:
                    RitsuToastService.ShowInfo(ModSettingsLocalizedFormatting.Format(
                        ModSettingsLocalization.Get("toast.bulkPasteSuccess",
                            "Applied {0} setting(s) from clipboard."),
                        result.AppliedCount));
                    break;
                case > 0:
                    RitsuToastService.ShowWarning(ModSettingsLocalizedFormatting.Format(
                        ModSettingsLocalization.Get("toast.bulkPastePartial",
                            "Applied {0} setting(s); {1} skipped or incompatible."),
                        result.AppliedCount,
                        unapplied));
                    break;
                default:
                    RitsuToastService.ShowWarning(
                        ModSettingsLocalization.Get("toast.bulkPasteNone",
                            "No compatible settings were applied from the clipboard."));
                    break;
            }
        }

        private static void ConfirmResetPageToDefaults(ModSettingsUiContext context,
            ModSettingsPageUiContext pageContext)
        {
            var pageName = ModSettingsLocalization.ResolvePageDisplayName(pageContext.Page);
            ShowStyledConfirm(
                context.ModalHost,
                ModSettingsLocalization.Get("confirm.resetPage.title", "Reset page to defaults?"),
                ModSettingsLocalizedFormatting.Format(
                    ModSettingsLocalization.Get("confirm.resetPage.body",
                        "Reset all editable settings on '{0}' to their default values?"),
                    pageName),
                ModSettingsLocalization.Get("button.cancel", "Cancel"),
                ModSettingsLocalization.Get("button.resetPageDefaults", "Reset page to defaults"),
                true,
                () =>
                {
                    var count = ResetPageToDefaults(pageContext);
                    if (count > 0)
                        RitsuToastService.ShowInfo(ModSettingsLocalizedFormatting.Format(
                            ModSettingsLocalization.Get("toast.resetCount",
                                "Reset {0} setting(s) to default."),
                            count));
                });
        }

        private static void ConfirmResetSectionToDefaults(ModSettingsUiContext context,
            ModSettingsSectionUiContext sectionContext)
        {
            var sectionName = ResolveSectionTitleText(sectionContext.Section);
            ShowStyledConfirm(
                context.ModalHost,
                ModSettingsLocalization.Get("confirm.resetSection.title", "Reset section to defaults?"),
                ModSettingsLocalizedFormatting.Format(
                    ModSettingsLocalization.Get("confirm.resetSection.body",
                        "Reset all editable settings in '{0}' to their default values?"),
                    sectionName),
                ModSettingsLocalization.Get("button.cancel", "Cancel"),
                ModSettingsLocalization.Get("button.resetSectionDefaults", "Reset section to defaults"),
                true,
                () =>
                {
                    var count = ResetSectionToDefaults(sectionContext);
                    if (count > 0)
                        RitsuToastService.ShowInfo(ModSettingsLocalizedFormatting.Format(
                            ModSettingsLocalization.Get("toast.resetCount",
                                "Reset {0} setting(s) to default."),
                            count));
                });
        }

        private static bool PageCanResetToDefault(ModSettingsPage page)
        {
            return page.Sections.Any(section => SectionCanResetToDefault(page, section));
        }

        private static bool PageHasResettableEntries(ModSettingsPage page)
        {
            return page.Sections.Any(SectionHasResettableEntries);
        }

        private static bool SectionCanResetToDefault(ModSettingsPage page, ModSettingsSection section)
        {
            return section.Entries.Any(entry => entry.CanResetToDefault &&
                                                ModSettingsInteractionPolicy.CanMutateEntry(page, section, entry));
        }

        private static bool SectionHasResettableEntries(ModSettingsSection section)
        {
            return section.Entries.Any(static entry => entry.CanResetToDefault);
        }

        private static int ResetPageToDefaults(ModSettingsPageUiContext pageContext)
        {
            var count = pageContext.Page.Sections.Sum(section =>
                ResetSectionEntriesToDefaults(pageContext.Host, pageContext.Page, section));

            if (count > 0)
                pageContext.Host.RequestRefreshAfterDataModelBatchChange();
            return count;
        }

        private static int ResetSectionToDefaults(ModSettingsSectionUiContext sectionContext)
        {
            var count = ResetSectionEntriesToDefaults(sectionContext.Host, sectionContext.Page, sectionContext.Section);
            if (count > 0)
                sectionContext.Host.RequestRefreshAfterDataModelBatchChange();
            return count;
        }

        private static int ResetSectionEntriesToDefaults(IModSettingsUiActionHost host, ModSettingsPage page,
            ModSettingsSection section)
        {
            return section.Entries.Count(entry =>
                ModSettingsInteractionPolicy.CanMutateEntry(page, section, entry) && entry.TryResetToDefault(host));
        }

        private static void CopyBindingValueToClipboard<TValue>(IModSettingsValueBinding<TValue> binding)
        {
            var adapter = ResolveClipboardAdapter(binding);
            ModSettingsClipboardOperations.InvokeCopy(binding, ModSettingsClipboardScope.Self, adapter, binding.Read());
        }

        private static bool CanPasteBindingValueFromClipboard<TValue>(IModSettingsValueBinding<TValue> binding)
        {
            var adapter = ResolveClipboardAdapter(binding);
            return ModSettingsClipboardOperations.CanPasteBindingValue(binding, adapter);
        }

        private static bool TryPasteBindingValueFromClipboard<TValue>(ModSettingsUiContext context,
            IModSettingsValueBinding<TValue> binding)
        {
            var adapter = ResolveClipboardAdapter(binding);
            if (!ModSettingsClipboardOperations.TryPasteBindingValue(binding, adapter, out var value,
                    out var failureReason))
            {
                context.NotifyPasteFailure(failureReason);
                return false;
            }

            binding.Write(value);
            return true;
        }

        internal static IStructuredModSettingsValueAdapter<TValue> ResolveClipboardAdapter<TValue>(
            IModSettingsValueBinding<TValue> binding)
        {
            return binding is IStructuredModSettingsValueBinding<TValue> structured
                ? structured.Adapter
                : ModSettingsStructuredData.Json<TValue>();
        }

        internal static string ResolveEntryLabelDisplay(ModSettingsText? label)
        {
            var s = ModSettingsUiContext.Resolve(label);
            return string.IsNullOrWhiteSpace(s)
                ? ModSettingsLocalization.Get("entry.label.empty", "—")
                : s;
        }

        private static string ResolveSectionTitleText(ModSettingsSection section)
        {
            return section.Title != null
                ? ResolveEntryLabelDisplay(section.Title)
                : ModSettingsLocalization.Get("section.default", "Section");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Synchronizes a control's visibility with a predicate immediately and on each settings refresh,
        ///         treating predicate failures as hidden.
        ///     </para>
        ///     <para xml:lang="zh-CN">立即并在每次设置刷新时根据谓词同步控件可见性；谓词求值失败时按不可见处理。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The UI context that owns refresh registration.</para>
        ///     <para xml:lang="zh-CN">负责注册刷新操作的界面上下文。</para>
        /// </param>
        /// <param name="inner">
        ///     <para xml:lang="en">The control whose visibility is synchronized.</para>
        ///     <para xml:lang="zh-CN">要同步可见性的控件。</para>
        /// </param>
        /// <param name="predicate">
        ///     <para xml:lang="en">The optional visibility predicate; <see langword="null" /> leaves the control unchanged.</para>
        ///     <para xml:lang="zh-CN">可选的可见性谓词；传入 <see langword="null" /> 时保持控件不变。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The same control instance.</para>
        ///     <para xml:lang="zh-CN">传入的同一控件实例。</para>
        /// </returns>
        internal static Control MaybeWrapDynamicVisibility(ModSettingsUiContext context, Control inner,
            Func<bool>? predicate)
        {
            if (predicate == null)
                return inner;

            Apply();
            context.RegisterDynamicVisibility(inner, predicate);
            return inner;

            void Apply()
            {
                if (!GodotObject.IsInstanceValid(inner))
                    return;
                var visible = ModSettingsPredicate.Evaluate(predicate);
                if (inner.Visible == visible)
                    return;
                inner.Visible = visible;
                FastVerticalStack.RequestAncestorLayouts(inner);
            }
        }

        private static SectionBuildPlan CreateSectionShell(ModSettingsUiContext context, ModSettingsPage page,
            ModSettingsSection section)
        {
            var sectionUiContext = new ModSettingsSectionUiContext(page, section, context);
            var sectionMenuActions = BuildSectionMenuActions(context, sectionUiContext);
            var sectionActionsButton = sectionMenuActions.Count == 0
                ? null
                : new ModSettingsActionsButton(sectionMenuActions, context.RequestRefresh);
            if (sectionActionsButton != null)
                sectionActionsButton.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

            Control built;
            Control entryHost;
            if (section.IsCollapsible)
            {
                var collapsible = new ModSettingsCollapsibleSection(
                    ResolveSectionTitleText(section),
                    section.Id,
                    section.Description != null ? ModSettingsUiContext.Resolve(section.Description) : null,
                    section.StartCollapsed,
                    [],
                    sectionActionsButton);
                if (sectionActionsButton != null)
                    AttachContextMenuTargets(collapsible, collapsible, sectionActionsButton);
                built = collapsible;
                entryHost = collapsible.ContentHost;
            }
            else
            {
                var container = new FastVerticalStack(
                    RitsuShellThemeLayoutResolver.ResolveInt("components.section.layout.separation", 8))
                {
                    Name = $"Section_{section.Id}",
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };

                if (section.Title != null || sectionActionsButton != null)
                {
                    var headerRow = new HBoxContainer
                    {
                        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                        Alignment = BoxContainer.AlignmentMode.Center,
                    };
                    headerRow.AddThemeConstantOverride("separation",
                        RitsuShellThemeLayoutResolver.ResolveInt("components.section.layout.headerSeparation", 10));
                    if (section.Title != null)
                    {
                        var title = CreateRefreshableSectionTitle(context, section.Title,
                            () => ResolveEntryLabelDisplay(section.Title));
                        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                        headerRow.AddChild(title);
                    }
                    else
                    {
                        headerRow.AddChild(new Control
                        {
                            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                            MouseFilter = Control.MouseFilterEnum.Ignore,
                        });
                    }

                    if (sectionActionsButton != null)
                        headerRow.AddChild(sectionActionsButton);
                    container.AddChild(headerRow);
                }

                if (section.Description != null)
                    container.AddChild(CreateRefreshableDescriptionLabel(context, section.Description,
                        () => ModSettingsUiContext.Resolve(section.Description)));
                if (sectionActionsButton != null)
                    AttachContextMenuTargets(container, container, sectionActionsButton);
                built = container;
                entryHost = container;
            }

            var visibleHost = MaybeWrapDynamicVisibility(context, built,
                ModSettingsVisibility.CreateSectionVisibilityPredicate(page, section));
            context.RegisterSectionAnchor(page, section, visibleHost);
            object? enableGate = null;
            if (section.EnabledWhen != null)
            {
                enableGate = new();
                Apply();
                RegisterRefreshWhenAlive(context, visibleHost, Apply, ModSettingsUiRefreshSpec.Always);
            }

            return new(visibleHost, entryHost, sectionActionsButton,
                built is ModSettingsCollapsibleSection lazyCollapsible && section.StartCollapsed
                    ? lazyCollapsible
                    : null,
                enableGate);

            void Apply()
            {
                var enabled = ModSettingsPredicate.Evaluate(section.EnabledWhen);
                if (built is ModSettingsCollapsibleSection collapsible)
                {
                    ApplyEnabledRecursive(entryHost, enableGate!, enabled);
                    if (sectionActionsButton != null)
                        ApplyEnabledRecursive(sectionActionsButton, enableGate!, enabled);
                    collapsible.SetContentEnabled(enabled);
                    return;
                }

                ApplyEnabledRecursive(built, enableGate!, enabled);
            }
        }

        private static PageBuildItem CreateEntryBuildItem(ModSettingsUiContext context, ModSettingsPage page,
            ModSettingsSection section, ModSettingsEntryDefinition entry, SectionBuildPlan sectionPlan,
            ModSettingsReusableEntryNodePool? entryNodePool)
        {
            Control control;
            context.BeginSectionSurfaceScope(page, section);
            context.BeginEntrySurfaceScope(entry);
            try
            {
                control = TryCreatePooledStandardEntry(context, entry, entryNodePool, out var pooled)
                    ? pooled
                    : entry.CreateControl(context);
                Func<bool>? canApply = null;
                if (control is ReusableSettingLine reusable)
                {
                    var reuseVersion = reusable.ReuseVersion;
                    canApply = () => reusable.ReuseVersion == reuseVersion;
                }

                control = MaybeWrapDynamicVisibility(context, control,
                    CreateEntryVisibilityPredicate(page, entry));
                AttachHostSurfaceReadOnlySync(context, control, context.GetSectionHostReadOnlyMask(), canApply);
                control = MaybeWrapDynamicEnabled(context, control, entry.EnabledPredicate, canApply);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Settings] Failed to build entry '{page.ModId}:{page.Id}:{section.Id}:{entry.Id}': {ex}");
                control = CreateBuildErrorPlaceholder(
                    ModSettingsLocalization.Get("entry.failed.title", "Setting failed to load"),
                    string.Format(ModSettingsLocalization.Get("entry.failed.body", "Failed to build setting '{0}'."),
                        entry.Id));
            }
            finally
            {
                context.EndEntrySurfaceScope();
                context.EndSectionSurfaceScope();
            }

            return new(control, sectionPlan.EntryHost, added =>
            {
                context.RegisterEntryAnchor(page, section, entry, added);
                if (sectionPlan.EnableGate != null)
                    ApplyEnabledRecursive(added, sectionPlan.EnableGate,
                        ModSettingsPredicate.Evaluate(section.EnabledWhen));
                if (context.PageEnableGate != null)
                    ApplyEnabledRecursive(added, context.PageEnableGate,
                        ModSettingsPredicate.Evaluate(page.EnabledWhen));
                if (added is ReusableSettingLine reusable)
                    reusable.RefreshLayoutAfterAdded();
                if (sectionPlan.SectionActionsButton != null)
                    AttachContextMenuTargets(added, added, sectionPlan.SectionActionsButton, false);
            });
        }

        private static Func<bool>? CreateEntryVisibilityPredicate(ModSettingsPage page,
            ModSettingsEntryDefinition entry)
        {
            if (!ModSettingsVisibility.RequiresDynamicEvaluation(entry))
                return null;

            return () => ModSettingsVisibility.IsEntryVisible(page, entry);
        }

        internal static void SetDisabledStylePath(Control control, string tokenBasePath)
        {
            control.SetMeta(DisabledStylePathMetaKey, tokenBasePath);
        }

        private static Color ResolveDisabledModulate(Control control, Color original)
        {
            var basePath = control.HasMeta(DisabledStylePathMetaKey)
                ? control.GetMeta(DisabledStylePathMetaKey).AsString()
                : string.Empty;

            var opacity = ResolveDisabledNumber(basePath, ".opacity", DisabledOpacityTokenPath,
                DisabledOpacityFactorFallback);

            // 1) Fixed ARGB override (explicit, strongest).
            if (TryResolveDisabledColor(basePath, ".fixed", DisabledFixedTokenPath, out var fixedArgb))
                return new(fixedArgb.R, fixedArgb.G, fixedArgb.B, fixedArgb.A * opacity);

            // 2) Overlay: lerp original -> overlay by overlay alpha.
            if (TryResolveDisabledColor(basePath, ".overlay", DisabledOverlayTokenPath, out var overlay) &&
                overlay.A > 0.001f)
            {
                var t = overlay.A;
                var r = Mathf.Lerp(original.R, overlay.R, t);
                var g = Mathf.Lerp(original.G, overlay.G, t);
                var b = Mathf.Lerp(original.B, overlay.B, t);
                return new(r, g, b, original.A * opacity);
            }

            // 3) Tint: multiply RGB.
            if (TryResolveDisabledColor(basePath, ".tint", DisabledTintTokenPath, out var tint))
                return new(original.R * tint.R, original.G * tint.G, original.B * tint.B, original.A * opacity);

            // 4) Opacity only.
            return new(original.R, original.G, original.B, original.A * opacity);
        }

        private static bool TryResolveDisabledColor(string basePath, string suffix, string fallbackPath,
            out Color color)
        {
            var t = RitsuShellTheme.Current;
            if (!string.IsNullOrWhiteSpace(basePath) &&
                t.TryGetColor(basePath + suffix, out color))
                return true;
            return t.TryGetColor(fallbackPath, out color);
        }

        private static float ResolveDisabledNumber(string basePath, string suffix, string fallbackPath, float fallback)
        {
            var t = RitsuShellTheme.Current;
            if (!string.IsNullOrWhiteSpace(basePath) &&
                t.TryGetNumber(basePath + suffix, out var v1) &&
                v1 is > 0.05 and <= 1.0)
                return (float)v1;

            if (t.TryGetNumber(fallbackPath, out var v) && v is > 0.05 and <= 1.0)
                return (float)v;

            return fallback;
        }

        internal static MegaRichTextLabel CreateSectionTitle(string text)
        {
            return RitsuControlFactory.CreateSectionTitle(text);
        }

        internal static MegaRichTextLabel CreateRefreshableSectionTitle(ModSettingsUiContext context,
            ModSettingsText? refreshSource,
            Func<string> textProvider)
        {
            var label = CreateSectionTitle(textProvider());
            var spec = refreshSource?.GetUiRefreshSpec() ?? ModSettingsUiRefreshSpec.StaticDisplay;
            RegisterRefreshWhenAlive(context, label, () => label.SetTextAutoSize(textProvider()), spec);
            return label;
        }

        private static MegaRichTextLabel CreateRefreshableHeaderLabel(ModSettingsUiContext context,
            ModSettingsText? refreshSource,
            Func<string> textProvider,
            int fontSize, HorizontalAlignment alignment, Color? textModulate = null)
        {
            var label = CreateHeaderLabel(textProvider(), fontSize, alignment, null, textModulate);
            var spec = refreshSource?.GetUiRefreshSpec() ?? ModSettingsUiRefreshSpec.StaticDisplay;
            RegisterRefreshWhenAlive(context, label, () => label.SetTextAutoSize(textProvider()), spec);
            return label;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a BBCode-enabled, horizontally bound rich-text label styled with the active shell theme fonts.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建支持 BBCode、受水平宽度约束并采用当前界面主题字体的富文本标签。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The initial BBCode text; must not be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">初始 BBCode 文本，不能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="fontSize">
        ///     <para xml:lang="en">The maximum font size in pixels for normal and emphasized text; must be at least 1.</para>
        ///     <para xml:lang="zh-CN">普通与强调文本使用的最大字号（像素），必须不小于 1。</para>
        /// </param>
        /// <param name="alignment">
        ///     <para xml:lang="en">The horizontal text alignment.</para>
        ///     <para xml:lang="zh-CN">文本的水平对齐方式。</para>
        /// </param>
        /// <param name="scrollViewportHeight">
        ///     <para xml:lang="en">
        ///         An optional finite positive viewport height that enables internal scrolling and clipping; other values
        ///         use fit-to-content layout.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于启用内部滚动与裁剪的可选有限正数视口高度；其他值使用适应内容的布局。</para>
        /// </param>
        /// <param name="textModulate">
        ///     <para xml:lang="en">
        ///         An optional fixed modulation color; when <see langword="null" />, uses the active shell theme's body text
        ///         color and updates with theme changes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的固定调制颜色；为 <see langword="null" /> 时使用当前界面主题的正文文本颜色，并随主题切换自动更新。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A newly created themed rich-text label.</para>
        ///     <para xml:lang="zh-CN">新建的主题富文本标签。</para>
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
        ///         <paramref name="fontSize" /> 小于 1，或 <paramref name="alignment" /> 不是已定义的
        ///         <see cref="HorizontalAlignment" /> 值。
        ///     </para>
        /// </exception>
        public static MegaRichTextLabel CreateHeaderLabel(string text, int fontSize, HorizontalAlignment alignment,
            float? scrollViewportHeight = null, Color? textModulate = null)
        {
            return RitsuControlFactory.CreateHeaderLabel(text, fontSize, alignment,
                scrollViewportHeight, textModulate);
        }


        private static MegaRichTextLabel CreatePageToolbarTitleLabel(string primaryTitle, string fallbackId)
        {
            var text = !string.IsNullOrWhiteSpace(primaryTitle)
                ? primaryTitle
                : !string.IsNullOrWhiteSpace(fallbackId)
                    ? fallbackId
                    : ModSettingsLocalization.Get("page.untitled", "Untitled");
            var label = CreateHeaderLabel(text, 24, HorizontalAlignment.Center, null,
                RitsuShellTheme.Current.Text.RichTitle);
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            RitsuShellThemeBinding.Attach(label, theme =>
            {
                label.Modulate = theme.Text.RichTitle;
                label.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.pageToolbar.layout.title.minSize",
                    new(0f, 30f));
            }, applyImmediately: true);
            return label;
        }

        internal static Control CreateRefreshableParagraphBlock(ModSettingsUiContext context,
            ModSettingsText? refreshSource,
            Func<string> textProvider, float? maxViewportHeight)
        {
            var wrap = new MarginContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            wrap.AddThemeConstantOverride("margin_top",
                RitsuShellThemeLayoutResolver.ResolveInt("components.paragraph.layout.margin.top", 0));
            wrap.AddThemeConstantOverride("margin_bottom",
                RitsuShellThemeLayoutResolver.ResolveInt("components.paragraph.layout.margin.bottom", 0));

            var initial = ResolvedText();
            wrap.Visible = initial.Length > 0;

            var useCap = maxViewportHeight is > 0f && float.IsFinite(maxViewportHeight.Value);
            var label = CreateHeaderLabel(
                initial.Length == 0 ? "\u200b" : initial,
                16,
                HorizontalAlignment.Left,
                useCap ? maxViewportHeight : null);
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            wrap.AddChild(label);

            var spec = refreshSource?.GetUiRefreshSpec() ?? ModSettingsUiRefreshSpec.StaticDisplay;
            RegisterRefreshWhenAlive(context, wrap, () =>
            {
                var t = ResolvedText();
                wrap.Visible = t.Length > 0;
                label.SetTextAutoSize(t.Length == 0 ? "\u200b" : t);
            }, spec);

            return wrap;

            string ResolvedText()
            {
                return textProvider()?.Trim() ?? string.Empty;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a left-aligned, BBCode-enabled inline description label bound to the active shell theme's
        ///         secondary text color.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建支持 BBCode、左对齐且绑定到当前界面主题次要文本颜色的行内说明标签。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The description text; must not be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">说明文本，不能为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A newly created themed description label.</para>
        ///     <para xml:lang="zh-CN">新建的主题说明标签。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="text" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="text" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static MegaRichTextLabel CreateInlineDescription(string text)
        {
            return RitsuControlFactory.CreateInlineDescription(text);
        }

        internal static Control CreateBuildErrorPlaceholder(string title, string body)
        {
            var panel = new PanelContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };

            var stack = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            panel.AddChild(stack);

            stack.AddChild(CreateSectionTitle(title));
            stack.AddChild(CreateInlineDescription(body));
            RitsuShellThemeBinding.Attach(panel, theme =>
            {
                panel.AddThemeStyleboxOverride("panel",
                    RitsuShellChromeStyles.CreateChromeActionsMenuStyle(theme, true));
                stack.AddThemeConstantOverride("separation",
                    RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.errorPlaceholder.layout.separation",
                        4));
            }, applyImmediately: true);
            return panel;
        }

        private static MegaRichTextLabel CreateDescriptionLabel(string text)
        {
            return CreateInlineDescription(text);
        }

        internal static MegaRichTextLabel CreateRefreshableDescriptionLabel(ModSettingsUiContext context,
            ModSettingsText? refreshSource,
            Func<string> textProvider)
        {
            var initial = textProvider();
            var label = CreateDescriptionLabel(initial);
            label.Visible = !string.IsNullOrWhiteSpace(initial);
            var spec = refreshSource?.GetUiRefreshSpec() ?? ModSettingsUiRefreshSpec.StaticDisplay;
            RegisterRefreshWhenAlive(context, label, () =>
            {
                var text = textProvider();
                label.SetTextAutoSize(text);
                label.Visible = !string.IsNullOrWhiteSpace(text);
            }, spec);
            return label;
        }

        private static string SanitizeName(string text)
        {
            return string.Join("_", text.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the standard settings surface style from the active shell theme.</para>
        ///     <para xml:lang="zh-CN">返回当前界面主题下的标准设置表面样式。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The shared cached surface style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的表面样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreateSurfaceStyle()
        {
            return RitsuShellChromeStyles.CreateSurfaceStyle();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the standard settings entry field frame style for its normal or emphasized state.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回设置条目值字段在普通或强调状态下使用的边框样式。</para>
        /// </summary>
        /// <param name="emphasized">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use the emphasized accent border and shadow; <see langword="false" /> for
        ///         the normal state.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时使用强调边框与阴影；为 <see langword="false" /> 时使用普通状态。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The shared cached entry field frame style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的条目值字段边框样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreateEntryFieldFrameStyle(bool emphasized)
        {
            return RitsuShellChromeStyles.CreateEntryFieldFrameStyle(emphasized);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a color-picker swatch frame style with uniform padding so the inner swatch remains square.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回具有均等内边距的颜色选择器色样边框样式，使内部色样保持正方形。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The shared cached color-picker swatch frame style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的颜色选择器色样边框样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreateColorPickerSwatchFrameStyle()
        {
            return RitsuShellChromeStyles.CreateColorPickerSwatchFrameStyle();
        }

        private static StyleBoxFlat CreateEntrySurfaceStyle()
        {
            return CreateSurfaceStyle();
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the standard inset settings surface style for secondary or recessed content.</para>
        ///     <para xml:lang="zh-CN">返回用于次要或内嵌内容的标准设置表面样式。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The shared cached inset surface style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的内嵌表面样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreateInsetSurfaceStyle()
        {
            return RitsuShellChromeStyles.CreateInsetSurfaceStyle();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the page-chrome actions-menu style for its normal or highlighted state.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回页面框架操作菜单在普通或高亮状态下使用的样式。</para>
        /// </summary>
        /// <param name="highlighted">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use the highlighted hover colors; <see langword="false" /> for the normal
        ///         state.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时使用高亮悬停配色；为 <see langword="false" /> 时使用普通状态。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The shared cached actions-menu style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的操作菜单样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreateChromeActionsMenuStyle(bool highlighted)
        {
            return RitsuShellChromeStyles.CreateChromeActionsMenuStyle(highlighted);
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the standard page-toolbar tray style from the active shell theme.</para>
        ///     <para xml:lang="zh-CN">返回当前界面主题下的标准页面工具栏托盘样式。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The shared cached page-toolbar tray style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的页面工具栏托盘样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreatePageToolbarTrayStyle()
        {
            return RitsuShellChromeStyles.CreatePageToolbarTrayStyle();
        }

        internal static Control CreateModSettingsPageHeaderBar(ModSettingsUiContext context, ModSettingsPage page,
            bool showBack, Action onBack)
        {
            var pageUiContext = new ModSettingsPageUiContext(page, context);
            var pageActions = BuildPageMenuActions(context, pageUiContext);
            var pageBtn = pageActions.Count == 0
                ? null
                : new ModSettingsActionsButton(pageActions, context.RequestRefresh);
            if (pageBtn != null)
                pageBtn.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

            var bar = CreatePageHeaderBar(context, page, showBack, onBack, pageBtn);
            if (pageBtn != null)
                AttachContextMenuTargets(bar, bar, pageBtn);
            return bar;
        }

        private static Control CreatePageHeaderBar(ModSettingsUiContext context, ModSettingsPage page, bool showBack,
            Action onBack,
            ModSettingsActionsButton? trailingMenu)
        {
            var pageTitle = ModSettingsLocalization.ResolvePageDisplayName(page);
            Control? back = null;
            if (showBack)
                back = new ModSettingsMiniButton(ModSettingsLocalization.Get("button.back", "Back"), onBack)
                {
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                    CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                        "components.pageToolbar.layout.backButton.minSize",
                        new(88f, 38f)),
                };

            var titleLabel = CreatePageToolbarTitleLabel(pageTitle, page.Id);

            var pageDescription = CreateRefreshableDescriptionLabel(context, page.Description,
                () => ModSettingsUiContext.ResolvePageDescription(page) ?? string.Empty);
            pageDescription.HorizontalAlignment = HorizontalAlignment.Center;
            RitsuShellThemeBinding.Attach(pageDescription, theme =>
            {
                var descSize = theme.Metric.FontSize.PageDescription;
                pageDescription.BeginBulkThemeOverride();
                try
                {
                    pageDescription.AddThemeFontSizeOverride("normal_font_size", descSize);
                    pageDescription.AddThemeFontSizeOverride("bold_font_size", descSize);
                    pageDescription.AddThemeFontSizeOverride("italics_font_size", descSize);
                    pageDescription.AddThemeFontSizeOverride("bold_italics_font_size", descSize);
                    pageDescription.AddThemeFontSizeOverride("mono_font_size", descSize);
                }
                finally
                {
                    pageDescription.EndBulkThemeOverride();
                }

                pageDescription.MinFontSize = 16;
                pageDescription.MaxFontSize = descSize;
                pageDescription.Modulate = theme.Text.RichSecondary;
            }, applyImmediately: true);
            if (trailingMenu != null)
                trailingMenu.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

            return new FastPageHeaderBar(titleLabel, pageDescription, back, trailingMenu);
        }

        internal static Control? CreatePageBreadcrumbsBar(ModSettingsPage page, Action<string> navigateToPage)
        {
            if (string.IsNullOrWhiteSpace(page.ParentPageId))
                return null;

            var pages = ModSettingsRegistry.GetPages();
            var modPages = new Dictionary<string, ModSettingsPage>(StringComparer.OrdinalIgnoreCase);
            foreach (var candidate in pages)
                if (string.Equals(candidate.ModId, page.ModId, StringComparison.OrdinalIgnoreCase))
                    modPages[candidate.Id] = candidate;

            var ancestors = new List<ModSettingsPage>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { page.Id };
            var parentId = page.ParentPageId;
            while (!string.IsNullOrWhiteSpace(parentId) &&
                   visited.Add(parentId) &&
                   modPages.TryGetValue(parentId, out var ancestor))
            {
                ancestors.Add(ancestor);
                parentId = ancestor.ParentPageId;
            }

            if (ancestors.Count == 0)
                return null;

            ancestors.Reverse();
            var pill = new PanelContainer
            {
                Name = "OuterPageBreadcrumbs",
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Stop,
            };

            var row = new HBoxContainer
            {
                Name = "PageBreadcrumbs",
                Alignment = BoxContainer.AlignmentMode.Begin,
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            row.AddThemeConstantOverride("separation", 6);
            pill.AddChild(row);

            var crumbButtons = new List<Button>(ancestors.Count);
            var separators = new List<Label>(ancestors.Count);
            foreach (var ancestor in ancestors)
            {
                var targetPageId = ancestor.Id;
                var crumb = new ModSettingsGamepadCompatibleButton
                {
                    Text = ModSettingsLocalization.ResolvePageDisplayName(ancestor),
                    Flat = true,
                    FocusMode = Control.FocusModeEnum.All,
                    MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                };
                crumb.Pressed += () => navigateToPage(targetPageId);
                row.AddChild(crumb);
                crumbButtons.Add(crumb);

                var sep = new Label
                {
                    Text = "›",
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                row.AddChild(sep);
                separators.Add(sep);
            }

            var currentLabel = new Label
            {
                Text = ModSettingsLocalization.ResolvePageDisplayName(page),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                VerticalAlignment = VerticalAlignment.Center,
            };
            row.AddChild(currentLabel);

            RitsuShellThemeBinding.Attach(pill, theme =>
            {
                var pillStyle = RitsuShellStyleCache.GetOrBuild(theme, "outerBreadcrumbs.pill", static t => new()
                {
                    BgColor = t.Surface.Content,
                    BorderColor = t.Surface.Inset.Border,
                    BorderWidthLeft = 1,
                    BorderWidthTop = 1,
                    BorderWidthRight = 1,
                    BorderWidthBottom = 1,
                    CornerRadiusTopLeft = t.State.PillRadius,
                    CornerRadiusTopRight = t.State.PillRadius,
                    CornerRadiusBottomRight = t.State.PillRadius,
                    CornerRadiusBottomLeft = t.State.PillRadius,
                    ContentMarginLeft = 12,
                    ContentMarginTop = 3,
                    ContentMarginRight = 12,
                    ContentMarginBottom = 3,
                });
                pill.AddThemeStyleboxOverride("panel", pillStyle);
                var focusRing = RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme, theme.State.ControlRadius);
                foreach (var crumb in crumbButtons)
                {
                    crumb.BeginBulkThemeOverride();
                    try
                    {
                        crumb.AddThemeFontOverride("font", theme.Font.Body);
                        crumb.AddThemeFontSizeOverride("font_size", 14);
                        crumb.AddThemeColorOverride("font_color", theme.Text.RichSecondary);
                        crumb.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                        crumb.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                        crumb.AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                        crumb.AddThemeColorOverride("font_disabled_color", theme.State.DisabledText);
                        crumb.AddThemeStyleboxOverride("focus", focusRing);
                    }
                    finally
                    {
                        crumb.EndBulkThemeOverride();
                    }
                }

                foreach (var sep in separators)
                {
                    sep.AddThemeFontOverride("font", theme.Font.Body);
                    sep.AddThemeFontSizeOverride("font_size", 14);
                    sep.AddThemeColorOverride("font_color", theme.Text.RichMuted);
                }

                currentLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                currentLabel.AddThemeFontSizeOverride("font_size", 14);
                currentLabel.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
            }, applyImmediately: true);

            return pill;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the outer container style for scrollable settings lists.</para>
        ///     <para xml:lang="zh-CN">返回可滚动设置列表的外层容器样式。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The shared cached list-shell style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的列表外框样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreateListShellStyle()
        {
            return RitsuShellChromeStyles.CreateListShellStyle();
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the list-item card style for its default or accented state.</para>
        ///     <para xml:lang="zh-CN">返回列表项卡片在默认或强调状态下使用的样式。</para>
        /// </summary>
        /// <param name="accent">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use the accented card colors; <see langword="false" /> for the default
        ///         state.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时使用强调卡片配色；为 <see langword="false" /> 时使用默认状态。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The shared cached list-item card style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的列表项卡片样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreateListItemCardStyle(bool accent = false)
        {
            return RitsuShellChromeStyles.CreateListItemCardStyle(accent);
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the inner surface style for inline list-entry editors.</para>
        ///     <para xml:lang="zh-CN">返回行内列表项编辑器的内部表面样式。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The shared cached list-editor surface style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的列表编辑器表面样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreateListEditorSurfaceStyle()
        {
            return RitsuShellChromeStyles.CreateListEditorSurfaceStyle();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the compact pill style for tags or small buttons in its normal or highlighted state.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回标签或紧凑按钮在普通或高亮状态下使用的胶囊样式。</para>
        /// </summary>
        /// <param name="highlighted">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use the highlighted hover colors; <see langword="false" /> for the normal
        ///         state.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时使用高亮悬停配色；为 <see langword="false" /> 时使用普通状态。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The shared cached compact pill style; duplicate before modifying.</para>
        ///     <para xml:lang="zh-CN">共享缓存的紧凑胶囊样式；修改前请先复制。</para>
        /// </returns>
        public static StyleBoxFlat CreatePillStyle(bool highlighted = false)
        {
            return RitsuShellChromeStyles.CreatePillStyle(highlighted);
        }

        private sealed record SectionBuildPlan(
            Control Control,
            Control EntryHost,
            ModSettingsActionsButton? SectionActionsButton,
            ModSettingsCollapsibleSection? LazyContentSection,
            object? EnableGate);
    }
}
