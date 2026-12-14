using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Settings.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Adds <see cref="RitsuModSettingsSubmenu" /> support to the main-menu submenu stack and reuses one instance
    ///         per stack.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为主菜单子菜单栈添加 <see cref="RitsuModSettingsSubmenu" /> 支持，并为每个栈复用一个实例。
    ///     </para>
    /// </summary>
    [HarmonyAfter(Const.BaseLibHarmonyId)]
    [HarmonyPriority(Priority.Last)]
    internal class ModSettingsSubmenuPatch : IPatchMethod
    {
        private const string BaseLibSubmenuTypeName = "BaseLib.Config.UI.NModConfigSubmenu";
        private const string BaseLibListButtonTypeName = "BaseLib.Config.UI.NModListButton";
        private const string BaseLibShortcutSectionName = "RitsuLibModSettingsShortcutSection";
        private const string BaseLibNoResultsLabelName = "NoResultsLabel";
        private const string BaseLibShortcutName = "RitsuLibModSettingsShortcut";
        private const string BaseLibShortcutHeaderName = "RitsuLibModSettingsShortcutHeader";
        private const string BaseLibShortcutDirectivePrefix = "RitsuLib.BaseLibShortcut.Mod.";

        private static readonly Lock BaseLibPopulatePatchGate = new();

        private static readonly Harmony
            BaseLibInteropHarmony = new($"{Const.ModId}.interop.baselib_mod_config_submenu");

        private static readonly HashSet<Type> PatchedBaseLibSubmenuTypes = [];

        private static readonly ConditionalWeakTable<NSubmenu, List<BaseLibShortcutBinding>>
            ActiveShortcutBindings = [];

        private static readonly ConditionalWeakTable<LineEdit, object> WiredFilterControls = [];

        internal static readonly AttachedState<NSubmenuStack, RitsuModSettingsSubmenu> Submenus = new();
        public static string PatchId => "ritsulib_mod_settings_submenu";
        public static string Description => "Inject RitsuLib mod settings submenu into the main menu stack";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NMainMenuSubmenuStack), nameof(NMainMenuSubmenuStack.GetSubmenuType), [typeof(Type)])];
        }

        public static bool Prefix(NMainMenuSubmenuStack __instance, Type type, ref NSubmenu __result)
        {
            if (type != typeof(RitsuModSettingsSubmenu))
                return true;

            __result = Submenus.GetOrAdd(__instance, CreateSubmenu);
            return false;
        }

        public static void Postfix(Type type, NSubmenu __result)
        {
            if (type.FullName != BaseLibSubmenuTypeName || !GodotObject.IsInstanceValid(__result))
                return;

            EnsureBaseLibPopulateModListPatched(type);
            if (__result.IsNodeReady())
            {
                EnsureBaseLibFilterSubmitHandler(__result);
                TryAddBaseLibShortcut(__result, GetCurrentFilterText(__result), false);
            }
            else
            {
                __result.Ready += () =>
                {
                    EnsureBaseLibFilterSubmitHandler(__result);
                    TryAddBaseLibShortcut(__result, GetCurrentFilterText(__result), false);
                };
            }
        }

        private static void EnsureBaseLibPopulateModListPatched(Type submenuType)
        {
            lock (BaseLibPopulatePatchGate)
            {
                if (!PatchedBaseLibSubmenuTypes.Add(submenuType))
                    return;

                var populateMethod = AccessTools.Method(submenuType, "PopulateModList", [typeof(string)]);
                if (populateMethod != null)
                {
                    var postfix =
                        AccessTools.Method(typeof(ModSettingsSubmenuPatch), nameof(BaseLibPopulateModListPostfix));
                    if (postfix != null)
                        BaseLibInteropHarmony.Patch(populateMethod, postfix: new(postfix));
                    return;
                }

                var legacyPopulateMethod = AccessTools.Method(submenuType, "PopulateModList", Type.EmptyTypes);
                if (legacyPopulateMethod == null)
                    return;

                var legacyPostfix = AccessTools.Method(
                    typeof(ModSettingsSubmenuPatch),
                    nameof(BaseLibPopulateModListLegacyPostfix));
                if (legacyPostfix == null)
                    return;

                BaseLibInteropHarmony.Patch(legacyPopulateMethod, postfix: new(legacyPostfix));
            }
        }

        private static void BaseLibPopulateModListPostfix(NSubmenu __instance, string filterText)
        {
            EnsureBaseLibFilterSubmitHandler(__instance);
            TryAddBaseLibShortcut(__instance, filterText, true);
        }

        private static void BaseLibPopulateModListLegacyPostfix(NSubmenu __instance)
        {
            EnsureBaseLibFilterSubmitHandler(__instance);
            TryAddBaseLibShortcut(__instance, GetCurrentFilterText(__instance), true);
        }

        private static void EnsureBaseLibFilterSubmitHandler(NSubmenu submenu)
        {
            if (!GodotObject.IsInstanceValid(submenu))
                return;

            if (AccessTools.Field(submenu.GetType(), "_modListFilter")?.GetValue(submenu) is not LineEdit filterControl)
                return;

            if (!WiredFilterControls.TryAdd(filterControl, new()))
                return;

            filterControl.TextSubmitted += _ =>
            {
                if (!GodotObject.IsInstanceValid(submenu))
                    return;

                if (AccessTools.Field(submenu.GetType(), "_modListVbox")?.GetValue(submenu) is VBoxContainer list &&
                    list.GetChildren().OfType<NButton>().Any())
                    return;

                if (!ActiveShortcutBindings.TryGetValue(submenu, out var bindings) || bindings.Count == 0)
                    return;

                OpenRitsuLibSettings(bindings[0].ModId, bindings[0].PageId);
                if (filterControl.HasFocus())
                    filterControl.ReleaseFocus();
            };
        }

        private static string GetCurrentFilterText(NSubmenu submenu)
        {
            return AccessTools.Field(submenu.GetType(), "_modListFilter")?.GetValue(submenu) is LineEdit filterControl
                ? filterControl.Text
                : string.Empty;
        }

        private static void TryAddBaseLibShortcut(NSubmenu submenu, string? filterText, bool replaceExisting)
        {
            try
            {
                if (!GodotObject.IsInstanceValid(submenu))
                    return;

                if (AccessTools.Field(submenu.GetType(), "_modListVbox")?.GetValue(submenu) is not VBoxContainer list)
                    return;

                var existingSection = list.GetNodeOrNull<Control>(BaseLibShortcutSectionName);
                if (existingSection != null)
                {
                    if (!replaceExisting)
                        return;

                    list.RemoveChild(existingSection);
                    existingSection.QueueFreeSafely();
                }
                else if (!replaceExisting && list.GetNodeOrNull<Control>(BaseLibShortcutName) != null)
                {
                    return;
                }

                var buttonType = submenu.GetType().Assembly.GetType(BaseLibListButtonTypeName);
                if (buttonType == null)
                    return;

                RitsuLibModSettingsBootstrap.EnsureFrameworkPagesRegistered();
                var filter = (filterText ?? string.Empty).Trim();
                var entries = BuildShortcutEntries(filter);
                ActiveShortcutBindings.AddOrUpdate(
                    submenu,
                    [.. entries.Select(static entry => new BaseLibShortcutBinding(entry.ModId, entry.PageId))]);
                if (entries.Count == 0)
                    return;

                if (list.GetNodeOrNull<Control>(BaseLibNoResultsLabelName) is { } noResults)
                {
                    list.RemoveChild(noResults);
                    noResults.QueueFreeSafely();
                }

                var modListFilter =
                    AccessTools.Field(submenu.GetType(), "_modListFilter")?.GetValue(submenu) as Control;
                var modButtons = list.GetChildren().OfType<NButton>().ToArray();
                var section = new VBoxContainer
                {
                    Name = BaseLibShortcutSectionName,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                var header = new HBoxContainer
                {
                    Name = BaseLibShortcutHeaderName,
                    CustomMinimumSize = new(0f, 34f),
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                var headerTitle = new Label
                {
                    Text = ModSettingsLocalization.Get("baselib.shortcut.title", "RitsuLib Settings"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                headerTitle.AddThemeFontOverride("font",
                    PreloadManager.Cache.GetAsset<Font>("res://themes/kreon_regular_glyph_space_one.tres"));
                headerTitle.AddThemeColorOverride("font_color", new(0.36f, 0.83f, 0.85f));
                headerTitle.AddThemeFontSizeOverride("font_size", 20);
                header.AddChild(CreateHeaderLine());
                header.AddChild(headerTitle);
                header.AddChild(CreateHeaderLine());
                section.AddChild(header);
                var hasTrailingSpacer = list.GetChildCount() > 0 &&
                                        list.GetChild(list.GetChildCount() - 1).GetType() == typeof(Control);
                list.AddChild(section);
                if (hasTrailingSpacer)
                    list.MoveChild(section, Math.Max(0, list.GetChildCount() - 2));

                var localization = ModSettingsLocalization.Instance;
                var headerSubscribed = false;
                header.TreeEntered += SubscribeHeaderTitle;
                header.TreeExiting += UnsubscribeHeaderTitle;
                SubscribeHeaderTitle();

                void SubscribeHeaderTitle()
                {
                    if (headerSubscribed)
                        return;

                    localization.Changed += RefreshHeaderTitle;
                    headerSubscribed = true;
                    RefreshHeaderTitle();
                }

                void UnsubscribeHeaderTitle()
                {
                    if (!headerSubscribed)
                        return;

                    localization.Changed -= RefreshHeaderTitle;
                    headerSubscribed = false;
                }

                void RefreshHeaderTitle()
                {
                    if (GodotObject.IsInstanceValid(headerTitle))
                        headerTitle.Text = ModSettingsLocalization.Get("baselib.shortcut.title", "RitsuLib Settings");
                }

                static HSeparator CreateHeaderLine()
                {
                    return new()
                    {
                        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                    };
                }

                var previous = modButtons.LastOrDefault();
                var shortcuts = new List<NButton>();
                foreach (var entry in entries)
                    AddShortcut(entry.Name, entry.ModId, entry.PageId, entry.ResolveTitle);

                if (shortcuts.Count == 0)
                    return;

                var firstShortcut = shortcuts[0];
                var last = shortcuts[^1];
                if (modListFilter != null)
                {
                    last.FocusNeighborBottom = last.GetPathTo(modListFilter);
                    modListFilter.FocusNeighborTop = modListFilter.GetPathTo(last);
                    if (modButtons.Length == 0)
                    {
                        firstShortcut.FocusNeighborTop = firstShortcut.GetPathTo(modListFilter);
                        modListFilter.FocusNeighborBottom = modListFilter.GetPathTo(firstShortcut);
                    }
                }
                else if (modButtons.Length > 0)
                {
                    var first = modButtons[0];
                    last.FocusNeighborBottom = last.GetPathTo(first);
                    first.FocusNeighborTop = first.GetPathTo(last);
                }
                else
                {
                    last.FocusNeighborBottom = last.GetPathTo(firstShortcut);
                    firstShortcut.FocusNeighborTop = firstShortcut.GetPathTo(last);
                }

                void AddShortcut(string name, string modId, string? pageId, Func<string> resolveTitle)
                {
                    var initialTitle = resolveTitle();
                    if (CreateBaseLibListButton(buttonType, initialTitle) is not { } button)
                        return;

                    button.Name = name;
                    if (FindBaseLibListButtonLabel(button) is { } label)
                        label.Text = initialTitle;
                    button.Connect(NClickableControl.SignalName.Released,
                        Callable.From<NClickableControl>(_ => OpenRitsuLibSettings(modId, pageId)));
                    button.AddChild(new ColorRect
                    {
                        Name = "RitsuLibAccent",
                        Color = new(0.36f, 0.83f, 0.85f),
                        AnchorBottom = 1f,
                        OffsetRight = 5f,
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                    });
                    section.AddChild(button);
                    SubscribeToShortcutTitleChanges(button, resolveTitle);
                    shortcuts.Add(button);

                    if (previous != null)
                    {
                        previous.FocusNeighborBottom = previous.GetPathTo(button);
                        button.FocusNeighborTop = button.GetPathTo(previous);
                    }

                    button.FocusNeighborLeft = new(".");
                    button.FocusNeighborRight = new(".");
                    previous = button;
                }
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn($"[Settings] Failed to add BaseLib shortcut: {ex.Message}");
            }
        }

        internal static NButton? CreateBaseLibListButton(Type buttonType, string labelText)
        {
            var constructors = buttonType.GetConstructors(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            ConstructorInfo? bestCtor = null;
            object?[]? bestArgs = null;

            foreach (var ctor in constructors)
            {
                var parameters = ctor.GetParameters();
                if (parameters.Length == 0 || parameters[0].ParameterType != typeof(string))
                    continue;

                var args = new object?[parameters.Length];
                args[0] = labelText;
                var compatible = true;
                for (var i = 1; i < parameters.Length; i++)
                {
                    var parameter = parameters[i];
                    if (parameter.HasDefaultValue)
                    {
                        args[i] = parameter.DefaultValue;
                    }
                    else if (!parameter.ParameterType.IsValueType ||
                             Nullable.GetUnderlyingType(parameter.ParameterType) != null)
                    {
                        args[i] = null;
                    }
                    else
                    {
                        compatible = false;
                        break;
                    }
                }

                if (!compatible)
                    continue;

                if (bestCtor != null && parameters.Length >= bestCtor.GetParameters().Length)
                    continue;

                bestCtor = ctor;
                bestArgs = args;
            }

            if (bestCtor == null)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Settings] Could not find a compatible constructor on {buttonType.FullName} for BaseLib shortcut.");
                return null;
            }

            return bestCtor.Invoke(bestArgs) as NButton;
        }

        private static Label? FindBaseLibListButtonLabel(NButton button)
        {
            return button.GetChildren().OfType<Label>().FirstOrDefault() ??
                   AccessTools.Field(button.GetType(), "_label")?.GetValue(button) as Label;
        }

        private static List<BaseLibShortcutEntry> BuildShortcutEntries(string filter)
        {
            var entries = new List<BaseLibShortcutEntry>();
            TryAddEntry(
                BaseLibShortcutName,
                Const.ModId,
                null,
                static () => ModSettingsLocalization.ResolveModName(Const.ModId, "RitsuLib"));

            var pages = ModSettingsRegistry.GetPages()
                .Where(page => !string.Equals(page.ModId, Const.ModId, StringComparison.OrdinalIgnoreCase) &&
                               string.IsNullOrWhiteSpace(page.ParentPageId) &&
                               ModSettingsVisibility.IsPageVisible(page) &&
                               !page.SidebarVisibleOnlyWhenActive)
                .OrderBy(page => ModSettingsRegistry.GetModSidebarOrder(page.ModId))
                .ThenBy(page => ModSettingsLocalization.ResolveModName(page.ModId, page.ModId),
                    StringComparer.OrdinalIgnoreCase)
                .ThenBy(page => page.ModId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(ModSettingsRegistry.GetEffectivePageSortOrder)
                .ThenBy(page => page.Id, StringComparer.OrdinalIgnoreCase)
                .GroupBy(page => page.ModId, StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var enabled = GetBaseLibShortcutOverride(group.Key);
                    if (enabled == false)
                        return null;

                    return group.FirstOrDefault(page => !IsBaseLibMirror(page)) ??
                           (enabled == true ? group.First() : null);
                })
                .OfType<ModSettingsPage>()
                .ToArray();
            var pageIndex = 0;
            foreach (var page in pages)
                TryAddEntry(
                    $"{BaseLibShortcutName}_{pageIndex++}",
                    page.ModId,
                    page.Id,
                    () => ModSettingsLocalization.ResolveModName(page.ModId, page.ModId));

            return entries;

            void TryAddEntry(string name, string modId, string? pageId, Func<string> resolveTitle)
            {
                if (filter.Length > 0 &&
                    !resolveTitle().Contains(filter, StringComparison.OrdinalIgnoreCase) &&
                    !modId.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    return;

                entries.Add(new(name, modId, pageId, resolveTitle));
            }
        }

        private static bool IsBaseLibMirror(ModSettingsPage page)
        {
            return ModSettingsMirrorSyncPolicyRegistry.TryGetPolicy(page.ModId, page.Id, out var policy) &&
                   policy.Source is ModSettingsMirrorSource.BaseLib or
                       ModSettingsMirrorSource.BaseLibToRitsuGenerated;
        }

        private static bool? GetBaseLibShortcutOverride(string modId)
        {
            var key = $"{BaseLibShortcutDirectivePrefix}{modId}.Enabled";
            var enabled = false;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                object[] attributes;
                try
                {
                    attributes = assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), false);
                }
                catch
                {
                    continue;
                }

                foreach (var attribute in attributes)
                {
                    if (attribute is not AssemblyMetadataAttribute metadata ||
                        !string.Equals(metadata.Key, key, StringComparison.OrdinalIgnoreCase) ||
                        !bool.TryParse(metadata.Value, out var value))
                        continue;

                    if (!value)
                        return false;

                    enabled = true;
                }
            }

            return enabled ? true : null;
        }

        private static void OpenRitsuLibSettings(string modId, string? pageId)
        {
            RitsuLibModSettingsBootstrap.EnsureFrameworkPagesRegistered();
            var result = ModSettingsNavigator.RequestOpenByIds(modId, pageId, null, null);
            if (!result.Success)
                RitsuLibFramework.Logger.Warn($"[Settings] BaseLib shortcut failed: {result.Message}");
        }

        private static void SubscribeToShortcutTitleChanges(NButton button, Func<string> resolveTitle)
        {
            if (FindBaseLibListButtonLabel(button) is not { } label)
                return;

            var localization = ModSettingsLocalization.Instance;
            var subscribed = false;
            button.TreeEntered += Subscribe;
            button.TreeExiting += Unsubscribe;
            Subscribe();
            return;

            void Subscribe()
            {
                if (subscribed)
                    return;

                localization.Changed += RefreshTitle;
                subscribed = true;
                RefreshTitle();
            }

            void Unsubscribe()
            {
                if (!subscribed)
                    return;

                localization.Changed -= RefreshTitle;
                subscribed = false;
            }

            void RefreshTitle()
            {
                if (GodotObject.IsInstanceValid(label))
                    label.Text = resolveTitle();
            }
        }

        internal static RitsuModSettingsSubmenu CreateSubmenu(NSubmenuStack stack)
        {
            var submenu = new RitsuModSettingsSubmenu
            {
                Visible = false,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                FocusMode = Control.FocusModeEnum.None,
            };

            stack.AddChildSafely(submenu);
            return submenu;
        }

        private readonly record struct BaseLibShortcutBinding(string ModId, string? PageId);

        private readonly record struct BaseLibShortcutEntry(
            string Name,
            string ModId,
            string? PageId,
            Func<string> ResolveTitle);
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Adds <see cref="RitsuModSettingsSubmenu" /> support to the in-run submenu stack and reuses one instance
    ///         per stack, matching <see cref="ModSettingsSubmenuPatch" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为单局内子菜单栈添加 <see cref="RitsuModSettingsSubmenu" /> 支持，并为每个栈复用一个实例，
    ///         与 <see cref="ModSettingsSubmenuPatch" /> 保持一致。
    ///     </para>
    /// </summary>
    internal class ModSettingsRunSubmenuStackPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_mod_settings_submenu_run_stack";
        public static string Description => "Inject RitsuLib mod settings submenu into the run submenu stack";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NRunSubmenuStack), nameof(NRunSubmenuStack.GetSubmenuType), [typeof(Type)])];
        }

        public static bool Prefix(NRunSubmenuStack __instance, Type type, ref NSubmenu __result)
        {
            if (type != typeof(RitsuModSettingsSubmenu))
                return true;

            __result = ModSettingsSubmenuPatch.Submenus.GetOrAdd(__instance, ModSettingsSubmenuPatch.CreateSubmenu);
            return false;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Adds the “Mod Settings (RitsuLib)” and “Open Logs Folder” rows to the game's General settings panel and
    ///         keeps the panel size and focus navigation synchronized.
    ///     </para>
    ///     <para xml:lang="en">
    ///         The mod settings entry remains available in a run and is shown even when no mod pages are registered.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在游戏的“游戏设置”标签页中添加“模组设置（RitsuLib）”与“打开日志文件夹”行，
    ///         并同步面板尺寸和焦点导航。
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         模组设置入口在单局内仍可使用，且即使没有已注册的模组页面也会显示。
    ///     </para>
    /// </summary>
    [HarmonyAfter(Const.BaseLibHarmonyId)]
    [HarmonyPriority(Priority.Last)]
    internal class SettingsScreenModSettingsButtonPatch : IPatchMethod
    {
        private const string GeneralSettingsResizeHookMeta = "ritsulib_general_settings_content_resize_hook";

        private const string EntryLineNodeName = "RitsuLibModSettings";

        private const string EntryDividerNodeName = "RitsuLibModSettingsDivider";

        private const string LogsLineNodeName = "RitsuLibOpenLogs";

        private const string LogsDividerNodeName = "RitsuLibOpenLogsDivider";

        public static string PatchId => "ritsulib_mod_settings_button";
        public static string Description => "Add RitsuLib mod settings entry point to the settings screen";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NSettingsScreen), nameof(NSettingsScreen._Ready)),
                new(typeof(NSettingsScreen), nameof(NSettingsScreen.OnSubmenuOpened)),
                new(typeof(NSettingsScreen), "OnSubmenuShown"),
            ];
        }

        public static void Postfix(NSettingsScreen __instance)
        {
            RitsuLibModSettingsBootstrap.EnsureFrameworkPagesRegistered();

            try
            {
                var line = EnsureEntryPoint(__instance);
                var logsLine = EnsureLogsEntryPoint(__instance);
                RefreshState(line, __instance);
                RefreshLogsState(logsLine);
                var generalPanel = __instance.GetNode<NSettingsPanel>("%GeneralSettings");
                ScheduleRefreshGeneralSettingsPanelSize(generalPanel);
                if (generalPanel.Content is { } generalVBox)
                    GeneralSettingsModEntryFocusWire.ScheduleTryWire(generalVBox);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn($"[Settings] Failed to add mod settings entry point: {ex.Message}");
            }
        }

        private static MarginContainer EnsureEntryPoint(NSettingsScreen screen)
        {
            var panel = screen.GetNode<NSettingsPanel>("%GeneralSettings");
            var content = panel.Content;
            EnsureGeneralSettingsContentTracksChildAdds(content);

            if (TryGetEntryLine(content) is { } existing)
            {
                if (content.GetNodeOrNull<Control>(EntryDividerNodeName) is { } existingDivider)
                    MoveEntryAboveNativeModSettings(content, existingDivider, existing);
                return existing;
            }

            RemoveStaleEntryNodes(content);

            var divider = CreateNativeSettingsDivider(content);
            divider.Name = EntryDividerNodeName;

            var line = ModSettingsGameSettingsEntryLine.Create(OpenSubmenu);

            content.AddChild(divider);
            content.AddChild(line);

            MoveEntryAboveNativeModSettings(content, divider, line);

            return line;

            void OpenSubmenu()
            {
                var result = ModSettingsNavigator.RequestOpenByIds(Const.ModId, null, null, null);
                if (!result.Success)
                    RitsuLibFramework.Logger.Warn($"[Settings] Game-settings shortcut failed: {result.Message}");
            }
        }

        private static MarginContainer EnsureLogsEntryPoint(NSettingsScreen screen)
        {
            var panel = screen.GetNode<NSettingsPanel>("%GeneralSettings");
            var content = panel.Content;
            EnsureGeneralSettingsContentTracksChildAdds(content);

            if (TryGetLogsLine(content) is { } existing)
            {
                if (content.GetNodeOrNull<Control>(LogsDividerNodeName) is { } existingDivider)
                    MoveLogsEntryAboveCredits(content, existingDivider, existing);
                return existing;
            }

            RemoveStaleLogsNodes(content);

            var divider = CreateNativeSettingsDivider(content);
            divider.Name = LogsDividerNodeName;

            var line = ModSettingsGameSettingsEntryLine.CreateOpenLogs(OpenLogsFolder);

            content.AddChild(divider);
            content.AddChild(line);

            MoveLogsEntryAboveCredits(content, divider, line);

            return line;

            static void OpenLogsFolder()
            {
                GameLogFolderOpener.OpenFromUi(
                    ModSettingsLocalization.Get("entry.openLogs.toastTitle", "Logs"),
                    "[Settings][OpenLogs]");
            }
        }

        private static ColorRect CreateNativeSettingsDivider(VBoxContainer content)
        {
            var nativeDivider = content.GetNodeOrNull<ColorRect>("SendFeedbackDivider") ??
                                content.GetNodeOrNull<ColorRect>("CreditsDivider");
            return new()
            {
                CustomMinimumSize = nativeDivider?.CustomMinimumSize ?? new Vector2(0f, 2f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Color = nativeDivider?.Color ?? new Color(0.909804f, 0.862745f, 0.745098f, 0.25098f),
            };
        }

        private static void MoveEntryAboveNativeModSettings(
            VBoxContainer content,
            Control divider,
            MarginContainer line)
        {
            var anchor = content.GetNodeOrNull<Control>("ModdingDivider") ??
                         content.GetNodeOrNull<Control>("CreditsDivider");
            if (anchor == null)
                return;

            MoveChildBefore(content, line, anchor);
            MoveChildBefore(content, divider, line);
        }

        private static void MoveLogsEntryAboveCredits(
            VBoxContainer content,
            Control divider,
            MarginContainer line)
        {
            var anchor = content.GetNodeOrNull<Control>("CreditsDivider") ??
                         content.GetNodeOrNull<Control>("Credits");
            if (anchor == null)
                return;

            MoveChildBefore(content, line, anchor);
            MoveChildBefore(content, divider, line);
        }

        private static void MoveChildBefore(VBoxContainer content, Control child, Control anchor)
        {
            var targetIndex = anchor.GetIndex();
            if (child.GetIndex() < targetIndex)
                targetIndex--;

            content.MoveChild(child, targetIndex);
        }

        internal static MarginContainer? TryGetEntryLine(VBoxContainer content)
        {
            var line = content.GetNodeOrNull<MarginContainer>(EntryLineNodeName);
            if (line is null || !GodotObject.IsInstanceValid(line) || line.GetParent() != content)
                return null;

            return line;
        }

        internal static MarginContainer? TryGetLogsLine(VBoxContainer content)
        {
            var line = content.GetNodeOrNull<MarginContainer>(LogsLineNodeName);
            if (line is null || !GodotObject.IsInstanceValid(line) || line.GetParent() != content)
                return null;

            return line;
        }

        internal static bool HasInjectedGeneralSettingsEntry(VBoxContainer content)
        {
            return TryGetEntryLine(content) != null || TryGetLogsLine(content) != null;
        }

        private static void RemoveStaleEntryNodes(VBoxContainer content)
        {
            var divider = content.GetNodeOrNull<Control>(EntryDividerNodeName);
            if (divider != null && GodotObject.IsInstanceValid(divider))
                divider.QueueFree();

            var line = content.GetNodeOrNull<Control>(EntryLineNodeName);
            if (line != null && GodotObject.IsInstanceValid(line))
                line.QueueFree();
        }

        private static void RemoveStaleLogsNodes(VBoxContainer content)
        {
            var divider = content.GetNodeOrNull<Control>(LogsDividerNodeName);
            if (divider != null && GodotObject.IsInstanceValid(divider))
                divider.QueueFree();

            var line = content.GetNodeOrNull<Control>(LogsLineNodeName);
            if (line != null && GodotObject.IsInstanceValid(line))
                line.QueueFree();
        }

        private static void EnsureGeneralSettingsContentTracksChildAdds(VBoxContainer content)
        {
            if (content.HasMeta(GeneralSettingsResizeHookMeta))
                return;

            content.SetMeta(GeneralSettingsResizeHookMeta, true);
            content.ChildEnteredTree += OnGeneralSettingsContentChildEntered;
        }

        private static void OnGeneralSettingsContentChildEntered(Node child)
        {
            var content = child.GetParentOrNull<VBoxContainer>();
            // ReSharper disable once UseNullPropagation
            if (content is null)
                return;

            var panel = content.GetParentOrNull<NSettingsPanel>();
            if (panel is null)
                return;

            ScheduleRefreshGeneralSettingsPanelSize(panel);
            if (HasInjectedGeneralSettingsEntry(content))
                GeneralSettingsModEntryFocusWire.ScheduleTryWire(content);
        }

        private static void ScheduleRefreshGeneralSettingsPanelSize(NSettingsPanel panel)
        {
            Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(panel))
                    RefreshPanelSize(panel);
            }).CallDeferred();
        }

        private static void RefreshState(MarginContainer line, NSettingsScreen screen)
        {
            line.Visible = true;

            if (line.GetNodeOrNull<MegaRichTextLabel>("ContentRow/Label") is { } label)
                label.SetTextAutoSize(ModSettingsLocalization.Get("entry.title", "Mod Settings (RitsuLib)"));

            if (line.GetNodeOrNull<NButton>("ContentRow/RitsuLibModSettingsButton") is { } button)
                button.Enable();
        }

        private static void RefreshLogsState(MarginContainer line)
        {
            line.Visible = true;

            if (line.GetNodeOrNull<MegaRichTextLabel>("ContentRow/Label") is { } label)
                label.SetTextAutoSize(ModSettingsLocalization.Get("entry.openLogs.title", "Open Logs Folder"));

            if (line.GetNodeOrNull<NButton>("ContentRow/RitsuLibOpenLogsButton") is { } button)
                button.Enable();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Mirrors <see cref="NSettingsPanel" />'s private size refresh. When the content plus padding exceeds
        ///         the viewport, adds 40 percent of the parent height as the game's bottom scrolling allowance.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         复现 <see cref="NSettingsPanel" /> 的私有尺寸刷新逻辑。当内容加留白超过视口时，
        ///         按游戏逻辑额外加入父控件高度的 40% 作为底部滚动余量。
        ///     </para>
        /// </summary>
        /// <param name="panel">
        ///     <para xml:lang="en">The settings panel whose size is recalculated.</para>
        ///     <para xml:lang="zh-CN">要重新计算尺寸的设置面板。</para>
        /// </param>
        private static void RefreshPanelSize(NSettingsPanel panel)
        {
            try
            {
                if (!GodotObject.IsInstanceValid(panel))
                    return;

                var content = panel.Content;
                if (!GodotObject.IsInstanceValid(content))
                    return;

                content.QueueSort();

                var parent = panel.GetParent<Control>();
                if (parent is null)
                    return;

                var parentSize = parent.Size;
                var minimumSize = content.GetMinimumSize();
                var stackedMinY = ComputeVBoxContentMinHeight(content);
                var needHeightY = Mathf.Max(minimumSize.Y, stackedMinY);
                const float minPadding = 50f;
                var width = content.Size.X > 1f ? content.Size.X : parentSize.X;
                panel.Size = needHeightY + minPadding >= parentSize.Y
                    ? new(width, needHeightY + parentSize.Y * 0.4f)
                    : new Vector2(width, needHeightY);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn($"[Settings] Failed to refresh settings panel size: {ex.Message}");
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes the combined minimum height of visible direct children and their vertical separation,
        ///         providing a fallback when the root container temporarily reports an undersized minimum.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         计算可见直接子控件的组合最小高度及其垂直间距，在根容器暂时报告过小的最小尺寸时用作回退。
        ///     </para>
        /// </summary>
        /// <param name="box">
        ///     <para xml:lang="en">The vertical container whose visible direct children are measured.</para>
        ///     <para xml:lang="zh-CN">要测量可见直接子控件的垂直容器。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The combined minimum height of visible children including vertical separation.</para>
        ///     <para xml:lang="zh-CN">包含垂直间距在内的可见子控件组合最小高度。</para>
        /// </returns>
        private static float ComputeVBoxContentMinHeight(VBoxContainer box)
        {
            var sep = box.GetThemeConstant("separation");
            var y = 0f;
            var first = true;
            foreach (var node in box.GetChildren())
            {
                if (node is not Control { Visible: true } c)
                    continue;

                if (!first)
                    y += sep;
                first = false;
                y += c.GetCombinedMinimumSize().Y;
            }

            return y;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Rebuilds the General settings tab's vertical focus chain after the injected rows are present, following
    ///         the same rules that <see cref="NSettingsPanel" /> applies during <see cref="NSettingsPanel._Ready" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在注入行存在后重建“游戏设置”标签页的垂直焦点链，采用
    ///         <see cref="NSettingsPanel" /> 在 <see cref="NSettingsPanel._Ready" /> 期间使用的相同规则。
    ///     </para>
    /// </summary>
    internal static class GeneralSettingsModEntryFocusWire
    {
        internal static void ScheduleTryWire(VBoxContainer content)
        {
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(content))
                    return;

                TryRebuildEntireGeneralFocusChain(content);
                Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(content))
                        TryRebuildEntireGeneralFocusChain(content);
                }).CallDeferred();
            }).CallDeferred();
        }

        internal static void TryRebuildEntireGeneralFocusChain(VBoxContainer content)
        {
            if (!GodotObject.IsInstanceValid(content))
                return;

            if (!SettingsScreenModSettingsButtonPatch.HasInjectedGeneralSettingsEntry(content))
                return;

            var list = new List<Control>();
            GetSettingsOptionsRecursive(content, list);
            if (list.Count == 0)
                return;

            for (var i = 0; i < list.Count; i++)
            {
                var current = list[i];
                current.FocusNeighborLeft = current.GetPath();
                current.FocusNeighborRight = current.GetPath();
                current.FocusNeighborTop = i > 0 ? list[i - 1].GetPath() : current.GetPath();
                current.FocusNeighborBottom = i < list.Count - 1 ? list[i + 1].GetPath() : current.GetPath();
            }
        }

        private static void GetSettingsOptionsRecursive(Control parent, List<Control> ancestors)
        {
            foreach (var child in parent.GetChildren())
            {
                if (child is not Control item)
                    continue;

                if (!IsVanillaGeneralSettingsFocusTarget(item))
                    GetSettingsOptionsRecursive(item, ancestors);
                else if (item.GetParent<Control>() is { } itemParent &&
                         itemParent.IsVisible() &&
                         item.FocusMode == Control.FocusModeEnum.All)
                    ancestors.Add(item);
            }
        }

        private static bool IsVanillaGeneralSettingsFocusTarget(Control c)
        {
            if (c is NButton nButton)
                return nButton.IsEnabled;

            return c is NPaginator or NTickbox or NButton or NDropdownPositioner or NSettingsSlider;
        }
    }
}
