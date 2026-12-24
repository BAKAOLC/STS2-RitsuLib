using STS2RitsuLib.Data;
using STS2RitsuLib.Data.Models;
using STS2RitsuLib.Graphics;
using STS2RitsuLib.RuntimeInput;
using STS2RitsuLib.Search;
using STS2RitsuLib.Search.Pinyin;
using STS2RitsuLib.Ui.Overlay;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Ui.Toast;

namespace STS2RitsuLib.Settings
{
    internal sealed class RitsuLibModSettingsUiBindings
    {
        private RitsuLibModSettingsUiBindings()
        {
        }

        public IModSettingsValueBinding<bool> SyncModDataSteamCloud { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DebugCompatibility { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DebugCompatLocTable { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DebugCompatUnlockEpoch { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DebugLogViewerAutoOpen { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DebugLogViewerLanAccessEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<int> DebugLogViewerPort { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DevConsoleHistoryNavigationPatchEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DevConsoleAutocompleteEnhancementsEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DevConsoleClearInputOnVisibilityChange { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DeveloperToolsEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<bool> DeveloperToolsAllowClientRequests { get; private init; } = null!;
        public IModSettingsValueBinding<string> DebugToolsOpenHotkey { get; private init; } = null!;
        public IModSettingsValueBinding<string> CreaturePickerHotkey { get; private init; } = null!;
        public IModSettingsValueBinding<string> SettingsOpenHotkey { get; private init; } = null!;

        public IModSettingsValueBinding<bool> DebugCompatAncientArchitect { get; private init; } =
            null!;

        public IModSettingsValueBinding<bool> ModSourceHoverTipsEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<string> ModSourceHoverTipsDisplayStyle { get; private init; } = null!;
        public IModSettingsValueBinding<string> ModSourceHoverTipsPlacement { get; private init; } = null!;
        public IModSettingsValueBinding<string> ModSourceHoverTipsColor { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsSeparateFromBody { get; private init; } = null!;
        public IModSettingsValueBinding<string> ModSourceHoverTipsFormat { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsIncludeVanilla { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsIncludeNonDetails { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsCards { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsRelics { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsPotions { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsPowers { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsOrbs { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsEnchantments { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsAfflictions { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsKeywords { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsEvents { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsCreatures { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ModSourceHoverTipsGameTerms { get; private init; } = null!;

        public IModSettingsValueBinding<string> HarmonyPatchDumpOutputPath { get; private init; } =
            null!;

        public IModSettingsValueBinding<bool> HarmonyPatchDumpOnFirstMainMenu { get; private init; } =
            null!;

        public IModSettingsValueBinding<string> SelfCheckOutputFolder { get; private init; } = null!;
        public IModSettingsValueBinding<bool> SelfCheckOnFirstMainMenu { get; private init; } = null!;
        public IModSettingsValueBinding<string> SettingsLanguage { get; private init; } = null!;
        public IModSettingsValueBinding<string> UiShellThemeId { get; private init; } = null!;
        public IModSettingsValueBinding<string> CanvasTextureFilterMode { get; private init; } = null!;
        public IModSettingsValueBinding<bool> UpdateCheckEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<double> UpdateCheckIntervalMinutes { get; private init; } = null!;
        public IModSettingsValueBinding<bool> UpdateCheckSkipInCombat { get; private init; } = null!;
        public IModSettingsValueBinding<bool> SteamWorkshopAutoUpdateCheckEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<bool> PinyinSearchEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<bool> PinyinAutomaticDownloads { get; private init; } = null!;
        public IModSettingsValueBinding<bool> PinyinKeepSourceArchive { get; private init; } = null!;

        public IModSettingsValueBinding<bool> MainMenuModSettingsButtonEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<bool> MainMenuScrollingEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<string> ModelDbDeterministicSortMode { get; private init; } = null!;
        public IModSettingsValueBinding<bool> ToastEnabled { get; private init; } = null!;
        public IModSettingsValueBinding<string> ToastAnchor { get; private init; } = null!;
        public IModSettingsValueBinding<double> ToastOffsetX { get; private init; } = null!;
        public IModSettingsValueBinding<double> ToastOffsetY { get; private init; } = null!;
        public IModSettingsValueBinding<int> ToastMaxVisible { get; private init; } = null!;
        public IModSettingsValueBinding<double> ToastDurationSeconds { get; private init; } = null!;
        public IModSettingsValueBinding<string> ToastAnimation { get; private init; } = null!;
        public IModSettingsValueBinding<string> CardPngExportOutputPath { get; private init; } = null!;
        public IModSettingsValueBinding<bool> CardPngExportUseLocalizedFileNames { get; private init; } = null!;
        public IModSettingsValueBinding<bool> CardPngExportIncludeHover { get; private init; } = null!;

        public IModSettingsValueBinding<bool> CardPngExportIncludeUpgrades { get; private init; } =
            null!;

        public IModSettingsValueBinding<double> CardPngExportScale { get; private init; } = null!;
        public IModSettingsValueBinding<string> CardPngExportIdFilter { get; private init; } = null!;

        public IModSettingsValueBinding<bool> CardPngExportIncludeHiddenFromLibrary { get; private init; } =
            null!;

        public IModSettingsValueBinding<string> RelicDetailPngExportOutputPath { get; private init; } =
            null!;

        public IModSettingsValueBinding<bool> RelicDetailPngExportUseLocalizedFileNames { get; private init; } =
            null!;

        public IModSettingsValueBinding<double> RelicDetailPngExportScale { get; private init; } =
            null!;

        public IModSettingsValueBinding<string> RelicDetailPngExportIdFilter { get; private init; } =
            null!;

        public IModSettingsValueBinding<bool> RelicDetailPngExportIncludeHover { get; private init; } =
            null!;

        public IModSettingsValueBinding<string> PotionDetailPngExportOutputPath { get; private init; } =
            null!;

        public IModSettingsValueBinding<bool> PotionDetailPngExportUseLocalizedFileNames { get; private init; } =
            null!;

        public IModSettingsValueBinding<double> PotionDetailPngExportScale { get; private init; } =
            null!;

        public IModSettingsValueBinding<string> PotionDetailPngExportIdFilter { get; private init; } =
            null!;

        public ModSettingsDebugShowcaseState DebugShowcase { get; private init; } = null!;
        public IModSettingsValueBinding<bool> PreviewToggle { get; private init; } = null!;
        public IModSettingsValueBinding<double> PreviewSlider { get; private init; } = null!;
        public IModSettingsValueBinding<int> PreviewIntSlider { get; private init; } = null!;
        public IModSettingsValueBinding<string> PreviewChoice { get; private init; } = null!;
        public IModSettingsValueBinding<string> PreviewChoiceDropdown { get; private init; } = null!;
        public IModSettingsValueBinding<ModSettingsDebugShowcaseMode> PreviewMode { get; private init; } = null!;
        public IModSettingsValueBinding<string> PreviewString { get; private init; } = null!;
        public IModSettingsValueBinding<string> PreviewStringMulti { get; private init; } = null!;
        public IModSettingsValueBinding<string> PreviewValidatedString { get; private init; } = null!;
        public IModSettingsValueBinding<int> PreviewActionCount { get; private init; } = null!;
        public IModSettingsValueBinding<string> PreviewHotkey { get; private init; } = null!;
        public IModSettingsValueBinding<List<string>> PreviewHotkeyMulti { get; private init; } = null!;

        public IModSettingsValueBinding<List<ModSettingsDebugShowcaseListItem>> PreviewList { get; private init; } =
            null!;

        public IModSettingsValueBinding<bool> HostSurfaceCombatReadOnlyDemo { get; private init; } = null!;

        public static RitsuLibModSettingsUiBindings Create()
        {
            var debugShowcase = new ModSettingsDebugShowcaseState();
            var defaults = new RitsuLibSettings();
            return new()
            {
                SyncModDataSteamCloud = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.SyncModDataToSteamCloud,
                        (settings, value) => settings.SyncModDataToSteamCloud = value),
                    () => defaults.SyncModDataToSteamCloud),
                PinyinSearchEnabled = CreateSearchSettingBinding(
                    "pinyin_search_enabled",
                    () => RitsuSearchSettingsStore.IsProviderEnabled(
                        PinyinSearchExpansionProvider.ProviderId,
                        false),
                    value => RitsuSearchSettingsStore.SetProviderEnabled(
                        PinyinSearchExpansionProvider.ProviderId,
                        value),
                    false),
                PinyinAutomaticDownloads = CreateSearchSettingBinding(
                    "pinyin_automatic_downloads",
                    RitsuSearchSettingsStore.GetAutomaticPinyinDataDownloads,
                    RitsuSearchSettingsStore.SetAutomaticPinyinDataDownloads,
                    false),
                PinyinKeepSourceArchive = CreateSearchSettingBinding(
                    "pinyin_keep_source_archive",
                    RitsuSearchSettingsStore.GetKeepPinyinSourceArchive,
                    RitsuSearchSettingsStore.SetKeepPinyinSourceArchive,
                    false),
                DebugCompatibility = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DebugCompatibilityMode,
                        (settings, value) => settings.DebugCompatibilityMode = value),
                    () => defaults.DebugCompatibilityMode),
                DebugCompatLocTable = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DebugCompatLocTable,
                        (settings, value) => settings.DebugCompatLocTable = value),
                    () => defaults.DebugCompatLocTable),
                DebugCompatUnlockEpoch = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DebugCompatUnlockEpoch,
                        (settings, value) => settings.DebugCompatUnlockEpoch = value),
                    () => defaults.DebugCompatUnlockEpoch),
                DebugCompatAncientArchitect = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DebugCompatAncientArchitect,
                        (settings, value) => settings.DebugCompatAncientArchitect = value),
                    () => defaults.DebugCompatAncientArchitect),
                DebugLogViewerAutoOpen = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DebugLogViewerAutoOpen,
                        (settings, value) => settings.DebugLogViewerAutoOpen = value),
                    () => defaults.DebugLogViewerAutoOpen),
                DebugLogViewerLanAccessEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DebugLogViewerLanAccessEnabled,
                        (settings, value) => settings.DebugLogViewerLanAccessEnabled = value),
                    () => defaults.DebugLogViewerLanAccessEnabled),
                DebugLogViewerPort = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, int>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => Math.Clamp(settings.DebugLogViewerPort, 1, 65535),
                        (settings, value) => settings.DebugLogViewerPort = Math.Clamp(value, 1, 65535)),
                    () => defaults.DebugLogViewerPort),
                DevConsoleHistoryNavigationPatchEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DevConsoleHistoryNavigationPatchEnabled,
                        (settings, value) => settings.DevConsoleHistoryNavigationPatchEnabled = value),
                    () => defaults.DevConsoleHistoryNavigationPatchEnabled),
                DevConsoleAutocompleteEnhancementsEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DevConsoleAutocompleteEnhancementsEnabled,
                        (settings, value) => settings.DevConsoleAutocompleteEnhancementsEnabled = value),
                    () => defaults.DevConsoleAutocompleteEnhancementsEnabled),
                DevConsoleClearInputOnVisibilityChange = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DevConsoleClearInputOnVisibilityChange,
                        (settings, value) => settings.DevConsoleClearInputOnVisibilityChange = value),
                    () => defaults.DevConsoleClearInputOnVisibilityChange),
                DeveloperToolsEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DeveloperToolsEnabled,
                        (settings, value) =>
                        {
                            settings.DeveloperToolsEnabled = value;
                            RitsuOverlayHostService.NotifyDeveloperToolsAvailabilityChanged(value);
                        }),
                    () => defaults.DeveloperToolsEnabled),
                DeveloperToolsAllowClientRequests = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.DeveloperToolsAllowClientRequests,
                        (settings, value) => settings.DeveloperToolsAllowClientRequests = value),
                    () => defaults.DeveloperToolsAllowClientRequests),
                DebugToolsOpenHotkey = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RuntimeHotkeyService.NormalizeOrDefault(
                            settings.DebugToolsOpenHotkey,
                            RitsuLibSettings.DefaultDebugToolsOpenHotkey),
                        (settings, value) =>
                        {
                            var normalized = RuntimeHotkeyService.NormalizeOrDefault(
                                value,
                                RitsuLibSettings.DefaultDebugToolsOpenHotkey);
                            settings.DebugToolsOpenHotkey = normalized;
                            RitsuOverlayHostService.TryRebindDebugToolsHotkey(normalized);
                        }),
                    () => defaults.DebugToolsOpenHotkey),
                CreaturePickerHotkey = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RuntimeHotkeyService.NormalizeOrDefault(
                            settings.CreaturePickerHotkey,
                            RitsuLibSettings.DefaultCreaturePickerHotkey),
                        (settings, value) =>
                        {
                            var normalized = RuntimeHotkeyService.NormalizeOrDefault(
                                value,
                                RitsuLibSettings.DefaultCreaturePickerHotkey);
                            settings.CreaturePickerHotkey = normalized;
                            RitsuOverlayHostService.TryRebindCreaturePickerHotkey(normalized);
                        }),
                    () => defaults.CreaturePickerHotkey),
                SettingsOpenHotkey = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RuntimeHotkeyService.NormalizeOrDefault(
                            settings.SettingsOpenHotkey,
                            RitsuLibSettings.DefaultSettingsOpenHotkey),
                        (settings, value) =>
                        {
                            var normalized = RuntimeHotkeyService.NormalizeOrDefault(
                                value,
                                RitsuLibSettings.DefaultSettingsOpenHotkey);
                            settings.SettingsOpenHotkey = normalized;
                            RitsuOverlayHostService.TryRebindSettingsHotkey(normalized);
                        }),
                    () => defaults.SettingsOpenHotkey),
                ModSourceHoverTipsEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.ModSourceHoverTipsEnabled,
                        (settings, value) => settings.ModSourceHoverTipsEnabled = value),
                    () => defaults.ModSourceHoverTipsEnabled),
                ModSourceHoverTipsDisplayStyle = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RitsuLibSettingsStore.NormalizeModSourceHoverTipsDisplayStyle(
                            settings.ModSourceHoverTipsDisplayStyle),
                        (settings, value) =>
                            settings.ModSourceHoverTipsDisplayStyle =
                                RitsuLibSettingsStore.NormalizeModSourceHoverTipsDisplayStyle(value)),
                    () => defaults.ModSourceHoverTipsDisplayStyle),
                ModSourceHoverTipsPlacement = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RitsuLibSettingsStore.NormalizeModSourceHoverTipsPlacement(
                            settings.ModSourceHoverTipsPlacement),
                        (settings, value) =>
                            settings.ModSourceHoverTipsPlacement =
                                RitsuLibSettingsStore.NormalizeModSourceHoverTipsPlacement(value)),
                    () => defaults.ModSourceHoverTipsPlacement),
                ModSourceHoverTipsColor = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RitsuLibSettingsStore.NormalizeModSourceHoverTipsColor(
                            settings.ModSourceHoverTipsColor),
                        (settings, value) =>
                            settings.ModSourceHoverTipsColor =
                                RitsuLibSettingsStore.NormalizeModSourceHoverTipsColor(value)),
                    () => defaults.ModSourceHoverTipsColor),
                ModSourceHoverTipsSeparateFromBody = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.ModSourceHoverTipsSeparateFromBody,
                        (settings, value) => settings.ModSourceHoverTipsSeparateFromBody = value),
                    () => defaults.ModSourceHoverTipsSeparateFromBody),
                ModSourceHoverTipsFormat = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RitsuLibSettingsStore.PrepareModSourceHoverTipsFormatForEditing(
                            settings.ModSourceHoverTipsFormat),
                        (settings, value) =>
                            settings.ModSourceHoverTipsFormat =
                                RitsuLibSettingsStore.PrepareModSourceHoverTipsFormatForEditing(value)),
                    () => defaults.ModSourceHoverTipsFormat),
                ModSourceHoverTipsIncludeVanilla = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.ModSourceHoverTipsIncludeVanilla,
                        (settings, value) => settings.ModSourceHoverTipsIncludeVanilla = value),
                    () => defaults.ModSourceHoverTipsIncludeVanilla),
                ModSourceHoverTipsIncludeNonDetails = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.ModSourceHoverTipsIncludeNonDetails,
                        (settings, value) => settings.ModSourceHoverTipsIncludeNonDetails = value),
                    () => defaults.ModSourceHoverTipsIncludeNonDetails),
                ModSourceHoverTipsCards = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsCards,
                    (settings, value) => settings.ModSourceHoverTipsCards = value,
                    () => defaults.ModSourceHoverTipsCards),
                ModSourceHoverTipsRelics = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsRelics,
                    (settings, value) => settings.ModSourceHoverTipsRelics = value,
                    () => defaults.ModSourceHoverTipsRelics),
                ModSourceHoverTipsPotions = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsPotions,
                    (settings, value) => settings.ModSourceHoverTipsPotions = value,
                    () => defaults.ModSourceHoverTipsPotions),
                ModSourceHoverTipsPowers = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsPowers,
                    (settings, value) => settings.ModSourceHoverTipsPowers = value,
                    () => defaults.ModSourceHoverTipsPowers),
                ModSourceHoverTipsOrbs = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsOrbs,
                    (settings, value) => settings.ModSourceHoverTipsOrbs = value,
                    () => defaults.ModSourceHoverTipsOrbs),
                ModSourceHoverTipsEnchantments = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsEnchantments,
                    (settings, value) => settings.ModSourceHoverTipsEnchantments = value,
                    () => defaults.ModSourceHoverTipsEnchantments),
                ModSourceHoverTipsAfflictions = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsAfflictions,
                    (settings, value) => settings.ModSourceHoverTipsAfflictions = value,
                    () => defaults.ModSourceHoverTipsAfflictions),
                ModSourceHoverTipsKeywords = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsKeywords,
                    (settings, value) => settings.ModSourceHoverTipsKeywords = value,
                    () => defaults.ModSourceHoverTipsKeywords),
                ModSourceHoverTipsEvents = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsEvents,
                    (settings, value) => settings.ModSourceHoverTipsEvents = value,
                    () => defaults.ModSourceHoverTipsEvents),
                ModSourceHoverTipsCreatures = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsCreatures,
                    (settings, value) => settings.ModSourceHoverTipsCreatures = value,
                    () => defaults.ModSourceHoverTipsCreatures),
                ModSourceHoverTipsGameTerms = CreateModSourceHoverTipsBinding(
                    settings => settings.ModSourceHoverTipsGameTerms,
                    (settings, value) => settings.ModSourceHoverTipsGameTerms = value,
                    () => defaults.ModSourceHoverTipsGameTerms),
                HarmonyPatchDumpOutputPath = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.HarmonyPatchDumpOutputPath,
                        (settings, value) => settings.HarmonyPatchDumpOutputPath = value),
                    () => defaults.HarmonyPatchDumpOutputPath),
                HarmonyPatchDumpOnFirstMainMenu = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.HarmonyPatchDumpOnFirstMainMenu,
                        (settings, value) => settings.HarmonyPatchDumpOnFirstMainMenu = value),
                    () => defaults.HarmonyPatchDumpOnFirstMainMenu),
                SelfCheckOutputFolder = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.SelfCheckOutputFolderPath,
                        (settings, value) => settings.SelfCheckOutputFolderPath = value),
                    () => defaults.SelfCheckOutputFolderPath),
                SelfCheckOnFirstMainMenu = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.SelfCheckOnFirstMainMenu,
                        (settings, value) => settings.SelfCheckOnFirstMainMenu = value),
                    () => defaults.SelfCheckOnFirstMainMenu),
                SettingsLanguage = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RitsuModuleLocalization.NormalizeLanguage(settings.SettingsLanguage),
                        (settings, value) =>
                        {
                            settings.SettingsLanguage = RitsuModuleLocalization.NormalizeLanguage(value);
                            RitsuModuleLocalization.ApplyLanguage(settings.SettingsLanguage);
                        }),
                    () => defaults.SettingsLanguage),
                UiShellThemeId = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => string.IsNullOrWhiteSpace(settings.UiShellThemeId)
                            ? "default"
                            : settings.UiShellThemeId.Trim().ToLowerInvariant(),
                        (settings, value) =>
                        {
                            var n = string.IsNullOrWhiteSpace(value) ? "default" : value.Trim().ToLowerInvariant();
                            settings.UiShellThemeId = n;
                            RitsuShellThemeRuntime.ApplyThemeId(n);
                        }),
                    () => defaults.UiShellThemeId),
                CanvasTextureFilterMode = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RitsuCanvasTextureFilterService.NormalizeMode(settings.CanvasTextureFilterMode),
                        (settings, value) =>
                        {
                            var normalized = RitsuCanvasTextureFilterService.NormalizeMode(value);
                            settings.CanvasTextureFilterMode = normalized;
                            RitsuCanvasTextureFilterService.ApplyMode(normalized);
                        }),
                    () => defaults.CanvasTextureFilterMode),
                UpdateCheckEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.UpdateCheckEnabled,
                        (settings, value) => settings.UpdateCheckEnabled = value),
                    () => defaults.UpdateCheckEnabled),
                UpdateCheckIntervalMinutes = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, double>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => Math.Clamp(settings.UpdateCheckIntervalMinutes, 5d, 1440d),
                        (settings, value) => settings.UpdateCheckIntervalMinutes = Math.Clamp(value, 5d, 1440d)),
                    () => defaults.UpdateCheckIntervalMinutes),
                UpdateCheckSkipInCombat = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.UpdateCheckSkipInCombat,
                        (settings, value) => settings.UpdateCheckSkipInCombat = value),
                    () => defaults.UpdateCheckSkipInCombat),
                SteamWorkshopAutoUpdateCheckEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.SteamWorkshopAutoUpdateCheckEnabled,
                        (settings, value) => settings.SteamWorkshopAutoUpdateCheckEnabled = value),
                    () => defaults.SteamWorkshopAutoUpdateCheckEnabled),
                MainMenuModSettingsButtonEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.MainMenuModSettingsButtonEnabled,
                        (settings, value) => settings.MainMenuModSettingsButtonEnabled = value),
                    () => defaults.MainMenuModSettingsButtonEnabled),
                MainMenuScrollingEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.MainMenuScrollingEnabled,
                        (settings, value) => settings.MainMenuScrollingEnabled = value),
                    () => defaults.MainMenuScrollingEnabled),
                ModelDbDeterministicSortMode = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => RitsuLibSettingsStore.NormalizeModelDbDeterministicSortMode(
                            settings.ModelDbDeterministicSortMode),
                        (settings, value) =>
                            settings.ModelDbDeterministicSortMode =
                                RitsuLibSettingsStore.NormalizeModelDbDeterministicSortMode(value)),
                    () => defaults.ModelDbDeterministicSortMode),
                ToastEnabled = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.ToastEnabled,
                        (settings, value) =>
                        {
                            settings.ToastEnabled = value;
                            RitsuToastService.RefreshSettingsFromStore();
                        }),
                    () => true),
                ToastAnchor = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => NormalizeToastAnchor(settings.ToastAnchor),
                        (settings, value) =>
                        {
                            settings.ToastAnchor = NormalizeToastAnchor(value);
                            RitsuToastService.RefreshSettingsFromStore();
                        }),
                    () => "topright"),
                ToastOffsetX = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, double>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.ToastOffsetX,
                        (settings, value) =>
                        {
                            settings.ToastOffsetX = value;
                            RitsuToastService.RefreshSettingsFromStore();
                        }),
                    () => -24d),
                ToastOffsetY = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, double>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.ToastOffsetY,
                        (settings, value) =>
                        {
                            settings.ToastOffsetY = value;
                            RitsuToastService.RefreshSettingsFromStore();
                        }),
                    () => 24d),
                ToastMaxVisible = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, int>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => Math.Clamp(settings.ToastMaxVisible, 1, 8),
                        (settings, value) =>
                        {
                            settings.ToastMaxVisible = Math.Clamp(value, 1, 8);
                            RitsuToastService.RefreshSettingsFromStore();
                        }),
                    () => 3),
                ToastDurationSeconds = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, double>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => Math.Clamp(settings.ToastDurationSeconds, 0.5d, 30d),
                        (settings, value) =>
                        {
                            settings.ToastDurationSeconds = Math.Clamp(value, 0.5d, 30d);
                            RitsuToastService.RefreshSettingsFromStore();
                        }),
                    () => RitsuLibSettings.DefaultToastDurationSeconds),
                ToastAnimation = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => NormalizeToastAnimation(settings.ToastAnimation),
                        (settings, value) =>
                        {
                            settings.ToastAnimation = NormalizeToastAnimation(value);
                            RitsuToastService.RefreshSettingsFromStore();
                        }),
                    () => "fadeslide"),
                CardPngExportOutputPath = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.CardPngExportOutputPath,
                        (settings, value) => settings.CardPngExportOutputPath = value),
                    () => defaults.CardPngExportOutputPath),
                CardPngExportUseLocalizedFileNames = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.CardPngExportUseLocalizedFileNames,
                        (settings, value) => settings.CardPngExportUseLocalizedFileNames = value),
                    () => defaults.CardPngExportUseLocalizedFileNames),
                CardPngExportIncludeHover = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.CardPngExportIncludeHover,
                        (settings, value) => settings.CardPngExportIncludeHover = value),
                    () => defaults.CardPngExportIncludeHover),
                CardPngExportIncludeUpgrades = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.CardPngExportIncludeUpgrades,
                        (settings, value) => settings.CardPngExportIncludeUpgrades = value),
                    () => defaults.CardPngExportIncludeUpgrades),
                CardPngExportScale = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, double>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.CardPngExportScale,
                        (settings, value) => settings.CardPngExportScale = value),
                    () => defaults.CardPngExportScale),
                CardPngExportIdFilter = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.CardPngExportIdFilter,
                        (settings, value) => settings.CardPngExportIdFilter = value),
                    () => defaults.CardPngExportIdFilter),
                CardPngExportIncludeHiddenFromLibrary = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.CardPngExportIncludeHiddenFromLibrary,
                        (settings, value) => settings.CardPngExportIncludeHiddenFromLibrary = value),
                    () => defaults.CardPngExportIncludeHiddenFromLibrary),
                RelicDetailPngExportOutputPath = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.RelicDetailPngExportOutputPath,
                        (settings, value) => settings.RelicDetailPngExportOutputPath = value),
                    () => defaults.RelicDetailPngExportOutputPath),
                RelicDetailPngExportUseLocalizedFileNames = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.RelicDetailPngExportUseLocalizedFileNames,
                        (settings, value) => settings.RelicDetailPngExportUseLocalizedFileNames = value),
                    () => defaults.RelicDetailPngExportUseLocalizedFileNames),
                RelicDetailPngExportScale = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, double>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.RelicDetailPngExportScale,
                        (settings, value) => settings.RelicDetailPngExportScale = value),
                    () => defaults.RelicDetailPngExportScale),
                RelicDetailPngExportIdFilter = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.RelicDetailPngExportIdFilter,
                        (settings, value) => settings.RelicDetailPngExportIdFilter = value),
                    () => defaults.RelicDetailPngExportIdFilter),
                RelicDetailPngExportIncludeHover = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.RelicDetailPngExportIncludeHover,
                        (settings, value) => settings.RelicDetailPngExportIncludeHover = value),
                    () => defaults.RelicDetailPngExportIncludeHover),
                PotionDetailPngExportOutputPath = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.PotionDetailPngExportOutputPath,
                        (settings, value) => settings.PotionDetailPngExportOutputPath = value),
                    () => defaults.PotionDetailPngExportOutputPath),
                PotionDetailPngExportUseLocalizedFileNames = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, bool>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.PotionDetailPngExportUseLocalizedFileNames,
                        (settings, value) => settings.PotionDetailPngExportUseLocalizedFileNames = value),
                    () => defaults.PotionDetailPngExportUseLocalizedFileNames),
                PotionDetailPngExportScale = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, double>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.PotionDetailPngExportScale,
                        (settings, value) => settings.PotionDetailPngExportScale = value),
                    () => defaults.PotionDetailPngExportScale),
                PotionDetailPngExportIdFilter = ModSettingsBindings.WithDefault(
                    ModSettingsBindings.Global<RitsuLibSettings, string>(
                        Const.ModId,
                        Const.SettingsKey,
                        settings => settings.PotionDetailPngExportIdFilter,
                        (settings, value) => settings.PotionDetailPngExportIdFilter = value),
                    () => defaults.PotionDetailPngExportIdFilter),
                DebugShowcase = debugShowcase,
                PreviewToggle =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_toggle", debugShowcase.ToggleValue),
                PreviewSlider =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_slider", debugShowcase.SliderValue),
                PreviewIntSlider =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_int_slider", debugShowcase.IntSliderValue),
                PreviewChoice =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_choice", debugShowcase.ChoiceValue),
                PreviewChoiceDropdown = ModSettingsBindings.InMemory(
                    Const.ModId,
                    "preview_choice_dropdown",
                    debugShowcase.ChoiceDropdownValue),
                PreviewMode =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_mode", debugShowcase.ModeValue),
                PreviewString =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_string", debugShowcase.StringValue),
                PreviewStringMulti =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_string_multi", debugShowcase.StringMultiValue),
                PreviewValidatedString =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_validated_string",
                        debugShowcase.ValidatedStringValue),
                PreviewActionCount =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_action_count", debugShowcase.ActionCount),
                PreviewHotkey = ModSettingsBindings.InMemory(Const.ModId, "preview_hotkey", "Ctrl+K"),
                PreviewHotkeyMulti = ModSettingsBindings.WithAdapter(
                    ModSettingsBindings.InMemory(Const.ModId, "preview_hotkey_multi",
                        new List<string> { "Ctrl+K", "Shift+F1" }),
                    ModSettingsStructuredData.List<string>()),
                PreviewList =
                    ModSettingsBindings.InMemory(Const.ModId, "preview_list", debugShowcase.ListItems.ToList()),
                HostSurfaceCombatReadOnlyDemo =
                    ModSettingsBindings.InMemory(Const.ModId, "host_surface_ro_demo", false),
            };
        }

        private static IModSettingsValueBinding<bool> CreateModSourceHoverTipsBinding(
            Func<RitsuLibSettings, bool> getter,
            Action<RitsuLibSettings, bool> setter,
            Func<bool> defaultValue)
        {
            return ModSettingsBindings.WithDefault(
                ModSettingsBindings.Global(Const.ModId, Const.SettingsKey, getter, setter),
                defaultValue);
        }

        private static IModSettingsValueBinding<bool> CreateSearchSettingBinding(
            string dataKey,
            Func<bool> read,
            Action<bool> write,
            bool defaultValue)
        {
            return ModSettingsBindings.WithDefault(
                ModSettingsBindings.Callback(
                    Const.ModId,
                    dataKey,
                    read,
                    write,
                    static () => { }),
                () => defaultValue);
        }

        private static string NormalizeToastAnchor(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "topleft" => "topleft",
                "topcenter" => "topcenter",
                "topright" => "topright",
                "middleleft" => "middleleft",
                "middlecenter" => "middlecenter",
                "middleright" => "middleright",
                "bottomleft" => "bottomleft",
                "bottomcenter" => "bottomcenter",
                "bottomright" => "bottomright",
                _ => "topright",
            };
        }

        private static string NormalizeToastAnimation(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "fade" => "fade",
                "fadescale" => "fadescale",
                _ => "fadeslide",
            };
        }
    }
}
