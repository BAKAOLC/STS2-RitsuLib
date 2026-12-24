using System.Security.Cryptography;
using STS2RitsuLib.Data.Migrations;
using STS2RitsuLib.Data.Models;
using STS2RitsuLib.Diagnostics.DebugTools;
using STS2RitsuLib.Diagnostics.Logging;
using STS2RitsuLib.RuntimeInput;
using STS2RitsuLib.Search;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Ui.Toast;
using STS2RitsuLib.Utils.Persistence;
using GodotColor = Godot.Color;

namespace STS2RitsuLib.Data
{
    internal static class RitsuLibSettingsStore
    {
        private static readonly ModDataStore Store = ModDataStore.For(Const.ModId);

        private static readonly Lock InitLock = new();
        private static bool _initialized;
        private static volatile bool _initializing;

        internal static void Initialize()
        {
            lock (InitLock)
            {
                if (_initialized)
                    return;

                if (_initializing)
                    return;

                _initializing = true;

                try
                {
                    using (RitsuLibFramework.BeginModDataRegistration(Const.ModId, false))
                    {
                        Store.Register<RitsuLibSettings>(
                            Const.SettingsKey,
                            Const.SettingsFileName,
                            SaveScope.Global,
                            () => new(),
                            true,
                            new()
                            {
                                CurrentDataVersion = RitsuLibSettings.CurrentSchemaVersion,
                                MinimumSupportedDataVersion = 0,
                            },
                            [
                                new RitsuLibSettingsV0Or1ToV2Migration(),
                                new RitsuLibSettingsV2ToV4Migration(),
                                new RitsuLibSettingsV4ToV5Migration(),
                                new RitsuLibSettingsV5ToV6Migration(),
                                new RitsuLibSettingsV6ToV7Migration(),
                                new RitsuLibSettingsV7ToV8Migration(),
                                new RitsuLibSettingsV8ToV9Migration(),
                                new RitsuLibSettingsV9ToV10Migration(),
                                new RitsuLibSettingsV10ToV11Migration(),
                                new RitsuLibSettingsV11ToV12Migration(),
                                new RitsuLibSettingsV12ToV13Migration(),
                                new RitsuLibSettingsV13ToV14Migration(),
                                new RitsuLibSettingsV14ToV15Migration(),
                                new RitsuLibSettingsV15ToV16Migration(),
                                new RitsuLibSettingsV16ToV17Migration(),
                            ]);
                        RitsuDebugToolsInterfaceStateStore.Register(Store);
                        RitsuSearchSettingsStore.Register(Store);
                        Store.Register<RitsuDebugStatePresetCollection>(
                            RitsuDebugStatePresetStore.DataKey,
                            RitsuDebugStatePresetStore.FileName,
                            SaveScope.Global,
                            static () => new(),
                            true,
                            new()
                            {
                                CurrentDataVersion = RitsuDebugStatePresetCollection.CurrentSchemaVersion,
                                MinimumSupportedDataVersion = RitsuDebugStatePresetCollection.CurrentSchemaVersion,
                            });
                        Store.Register<RitsuDebugCreaturePresetCollection>(
                            RitsuDebugCreaturePresetStore.DataKey,
                            RitsuDebugCreaturePresetStore.FileName,
                            SaveScope.Global,
                            static () => new(),
                            true,
                            new()
                            {
                                CurrentDataVersion = RitsuDebugCreaturePresetCollection.CurrentSchemaVersion,
                                MinimumSupportedDataVersion = RitsuDebugCreaturePresetCollection.CurrentSchemaVersion,
                            });
                    }

                    _initialized = true;
                    RitsuModuleLocalization.ApplyLanguage(GetSettings().SettingsLanguage);
                    RitsuShellThemeRuntime.ApplyThemeId(GetSettings().UiShellThemeId);
                    LogConfigSnapshot();
                }
                finally
                {
                    _initializing = false;
                }
            }
        }

        private static void LogConfigSnapshot()
        {
            var s = GetSettings();
            var master = s.DebugCompatibilityMode;
            RitsuLibFramework.Logger.Info(
                $"[Config] Debug compatibility master is {(master ? "enabled" : "disabled")}. " +
                $"Sub-flags (only when master on): LocTable={s.DebugCompatLocTable}, UnlockEpoch={s.DebugCompatUnlockEpoch}, AncientArchitect={s.DebugCompatAncientArchitect}. " +
                $"Mod Steam cloud mirror: {(s.SyncModDataToSteamCloud ? "enabled" : "disabled")}. " +
                $"Config file: {ProfileManager.GetFilePath(Const.SettingsFileName, SaveScope.Global, 0, Const.ModId)}");
        }

        /// <summary>
        ///     <para xml:lang="en">Gets whether the master switch for RitsuLib's debug-compatibility fallbacks is enabled.</para>
        ///     <para xml:lang="zh-CN">获取 RitsuLib 调试兼容回退的总开关是否已启用。</para>
        /// </summary>
        internal static bool IsDebugCompatibilityMasterEnabled()
        {
            Initialize();
            return GetSettings().DebugCompatibilityMode;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets whether missing <c>LocTable</c> keys use placeholders and warnings.</para>
        ///     <para xml:lang="zh-CN">获取缺失的 <c>LocTable</c> 键是否使用占位文本并输出警告。</para>
        /// </summary>
        internal static bool IsLocTableCompatEnabled()
        {
            Initialize();
            var s = GetSettings();
            return s is { DebugCompatibilityMode: true, DebugCompatLocTable: true };
        }

        /// <summary>
        ///     <para xml:lang="en">Gets whether invalid epoch grants are skipped with warnings instead of throwing.</para>
        ///     <para xml:lang="zh-CN">获取无效的历史节点授予是否会被跳过并输出警告，而不是抛出异常。</para>
        /// </summary>
        internal static bool IsUnlockEpochCompatEnabled()
        {
            Initialize();
            var s = GetSettings();
            return s is { DebugCompatibilityMode: true, DebugCompatUnlockEpoch: true };
        }

        /// <summary>
        ///     <para xml:lang="en">Gets whether registered characters receive an empty <c>THE_ARCHITECT</c> dialogue fallback.</para>
        ///     <para xml:lang="zh-CN">获取已注册角色是否使用空白的 <c>THE_ARCHITECT</c> 对话回退。</para>
        /// </summary>
        internal static bool IsAncientArchitectCompatEnabled()
        {
            Initialize();
            var s = GetSettings();
            return s is { DebugCompatibilityMode: true, DebugCompatAncientArchitect: true };
        }

        internal static bool IsModSourceHoverTipsEnabled()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsEnabled;
        }

        internal static ContentSourceDisplayStyle GetModSourceHoverTipsDisplayStyle()
        {
            Initialize();
            return ParseContentSourceDisplayStyle(GetSettings().ModSourceHoverTipsDisplayStyle);
        }

        internal static string NormalizeModSourceHoverTipsDisplayStyle(string? value)
        {
            return ParseContentSourceDisplayStyle(value) switch
            {
                ContentSourceDisplayStyle.Name => "name",
                ContentSourceDisplayStyle.Id => "id",
                _ => "name_and_id",
            };
        }

        internal static ContentSourcePlacement GetModSourceHoverTipsPlacement()
        {
            Initialize();
            return ParseContentSourcePlacement(GetSettings().ModSourceHoverTipsPlacement);
        }

        internal static string NormalizeModSourceHoverTipsPlacement(string? value)
        {
            return ParseContentSourcePlacement(value) == ContentSourcePlacement.Bottom
                ? "bottom"
                : RitsuLibSettings.DefaultModSourceHoverTipsPlacement;
        }

        internal static string GetModSourceHoverTipsColor()
        {
            Initialize();
            return NormalizeModSourceHoverTipsColor(GetSettings().ModSourceHoverTipsColor);
        }

        internal static string NormalizeModSourceHoverTipsColor(string? value)
        {
            var trimmed = value?.Trim();
            return trimmed != null && GodotColor.HtmlIsValid(trimmed)
                ? trimmed
                : RitsuLibSettings.DefaultModSourceHoverTipsColor;
        }

        internal static bool ShouldSeparateModSourceHoverTipsFromBody()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsSeparateFromBody;
        }

        internal static string GetModSourceHoverTipsFormat()
        {
            Initialize();
            return NormalizeModSourceHoverTipsFormat(GetSettings().ModSourceHoverTipsFormat);
        }

        internal static string NormalizeModSourceHoverTipsFormat(string? value)
        {
            var singleLine = PrepareModSourceHoverTipsFormatForEditing(value).Trim();
            if (singleLine.Length == 0)
                return RitsuLibSettings.DefaultModSourceHoverTipsFormat;

            return singleLine;
        }

        internal static string PrepareModSourceHoverTipsFormatForEditing(string? value)
        {
            var singleLine = (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            return singleLine.Length <= RitsuLibSettings.MaxModSourceHoverTipsFormatLength
                ? singleLine
                : singleLine[..RitsuLibSettings.MaxModSourceHoverTipsFormatLength];
        }

        internal static bool ShouldIncludeVanillaModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsIncludeVanilla;
        }

        internal static bool ShouldIncludeNonDetailModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsIncludeNonDetails;
        }

        internal static bool ShouldShowCardModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsCards;
        }

        internal static bool ShouldShowRelicModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsRelics;
        }

        internal static bool ShouldShowPotionModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsPotions;
        }

        internal static bool ShouldShowPowerModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsPowers;
        }

        internal static bool ShouldShowOrbModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsOrbs;
        }

        internal static bool ShouldShowEnchantmentModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsEnchantments;
        }

        internal static bool ShouldShowAfflictionModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsAfflictions;
        }

        internal static bool ShouldShowKeywordModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsKeywords;
        }

        internal static bool ShouldShowEventModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsEvents;
        }

        internal static bool ShouldShowCreatureModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsCreatures;
        }

        internal static bool ShouldShowGameTermModSourceHoverTips()
        {
            Initialize();
            return GetSettings().ModSourceHoverTipsGameTerms;
        }

        internal static RitsuDebugLogViewerOptions GetDebugLogViewerOptions()
        {
            Initialize();
            var s = GetSettings();
            var commandLine = RitsuDebugLogViewerCommandLine.ParseCurrentProcess();
            var changed = false;
            if (string.IsNullOrWhiteSpace(s.DebugLogViewerAccessToken))
            {
                s.DebugLogViewerAccessToken =
                    Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
                changed = true;
            }

            if (changed)
                Store.Save(Const.SettingsKey);

            foreach (var warning in commandLine.Warnings)
                RitsuLibFramework.Logger.Warn($"[DebugLogViewer] {warning}");

            var port = Math.Clamp(s.DebugLogViewerPort, 1, 65535);
            var portFallbackCount = Math.Clamp(s.DebugLogViewerPortFallbackCount, 0, 100);
            if (commandLine.Port is { } commandLinePort)
            {
                port = commandLinePort;
                portFallbackCount = commandLine.PortFallbackCount ?? 0;
                RitsuLibFramework.Logger.Info(
                    $"[DebugLogViewer] Command line override applied: port={port}, fallbackCount={portFallbackCount}.");
            }
            else if (commandLine.PortFallbackCount is { } commandLinePortFallbackCount)
            {
                portFallbackCount = commandLinePortFallbackCount;
                RitsuLibFramework.Logger.Info(
                    $"[DebugLogViewer] Command line override applied: fallbackCount={portFallbackCount}.");
            }

            return new(
                s.DebugLogViewerEnabled,
                s.DebugLogViewerAutoOpen,
                s.DebugLogViewerLanAccessEnabled,
                port,
                portFallbackCount,
                s.DebugLogViewerAccessToken,
                s.DebugLogViewerRingBufferCapacity,
                s.DebugLogViewerQueueCapacity);
        }

        internal static bool IsDevConsoleHistoryNavigationPatchEnabled()
        {
            Initialize();
            return GetSettings().DevConsoleHistoryNavigationPatchEnabled;
        }

        internal static bool IsDevConsoleAutocompleteEnhancementsEnabled()
        {
            Initialize();
            return GetSettings().DevConsoleAutocompleteEnhancementsEnabled;
        }

        internal static bool ShouldClearDevConsoleInputOnVisibilityChange()
        {
            Initialize();
            return GetSettings().DevConsoleClearInputOnVisibilityChange;
        }

        internal static bool AreDeveloperToolsEnabled()
        {
            Initialize();
            return GetSettings().DeveloperToolsEnabled;
        }

        internal static bool AreDeveloperToolClientRequestsAllowed()
        {
            Initialize();
            return GetSettings().DeveloperToolsAllowClientRequests;
        }

        internal static string GetDebugToolsOpenHotkey()
        {
            Initialize();
            return RuntimeHotkeyService.NormalizeOrDefault(
                GetSettings().DebugToolsOpenHotkey,
                RitsuLibSettings.DefaultDebugToolsOpenHotkey);
        }

        internal static string GetCreaturePickerHotkey()
        {
            Initialize();
            return RuntimeHotkeyService.NormalizeOrDefault(
                GetSettings().CreaturePickerHotkey,
                RitsuLibSettings.DefaultCreaturePickerHotkey);
        }

        internal static string GetSettingsOpenHotkey()
        {
            Initialize();
            return RuntimeHotkeyService.NormalizeOrDefault(
                GetSettings().SettingsOpenHotkey,
                RitsuLibSettings.DefaultSettingsOpenHotkey);
        }

        private static RitsuLibSettings GetSettings()
        {
            return Store.Get<RitsuLibSettings>(Const.SettingsKey);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the Harmony patch-dump path and first-main-menu option.</para>
        ///     <para xml:lang="zh-CN">获取 Harmony 补丁转储路径和首次进入主菜单时执行的选项。</para>
        /// </summary>
        internal static (string OutputPath, bool DumpOnFirstMainMenu) GetHarmonyPatchDumpOptions()
        {
            Initialize();
            var s = GetSettings();
            return (s.HarmonyPatchDumpOutputPath, s.HarmonyPatchDumpOnFirstMainMenu);
        }

        internal static (string OutputFolder, bool RunOnFirstMainMenu) GetSelfCheckOptions()
        {
            Initialize();
            var s = GetSettings();
            return (s.SelfCheckOutputFolderPath, s.SelfCheckOnFirstMainMenu);
        }

        internal static bool IsSyncModDataToCloudEnabled()
        {
            if (_initializing && !_initialized)
                return false;

            Initialize();
            return GetSettings().SyncModDataToSteamCloud;
        }

        internal static bool IsUpdateCheckEnabled()
        {
            Initialize();
            return GetSettings().UpdateCheckEnabled;
        }

        internal static TimeSpan GetUpdateCheckInterval()
        {
            Initialize();
            var minutes = Math.Clamp(GetSettings().UpdateCheckIntervalMinutes, 5d, 1440d);
            return TimeSpan.FromMinutes(minutes);
        }

        internal static bool ShouldDeferUpdateChecksInCombat()
        {
            Initialize();
            return GetSettings().UpdateCheckSkipInCombat;
        }

        internal static bool IsSteamWorkshopUpdateCheckEnabled()
        {
            Initialize();
            return GetSettings().SteamWorkshopAutoUpdateCheckEnabled;
        }

        internal static bool IsMainMenuModSettingsButtonEnabled()
        {
            Initialize();
            return GetSettings().MainMenuModSettingsButtonEnabled;
        }

        internal static bool IsMainMenuScrollingEnabled()
        {
            Initialize();
            return GetSettings().MainMenuScrollingEnabled;
        }

        internal static string GetCanvasTextureFilterMode()
        {
            Initialize();
            return GetSettings().CanvasTextureFilterMode;
        }

        internal static ModelDbDeterministicSortMode GetModelDbDeterministicSortMode()
        {
            Initialize();
            return ParseModelDbDeterministicSortMode(GetSettings().ModelDbDeterministicSortMode);
        }

        internal static string NormalizeModelDbDeterministicSortMode(string? value)
        {
            return ParseModelDbDeterministicSortMode(value) switch
            {
                ModelDbDeterministicSortMode.Disabled => "off",
                ModelDbDeterministicSortMode.Force => "force",
                _ => "auto",
            };
        }

        internal static RitsuToastSettings GetToastSettings()
        {
            Initialize();
            var s = GetSettings();
            var anchor = ParseAnchor(s.ToastAnchor);
            var animation = ParseAnimation(s.ToastAnimation);
            var maxVisible = Math.Clamp(s.ToastMaxVisible, 1, 8);
            var duration = Math.Clamp(s.ToastDurationSeconds, 0.5d, 30d);
            return new(
                s.ToastEnabled,
                new(anchor, new((float)s.ToastOffsetX, (float)s.ToastOffsetY)),
                new(maxVisible, 12f),
                duration,
                animation);
        }

        private static RitsuToastAnchor ParseAnchor(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "topleft" => RitsuToastAnchor.TopLeft,
                "topcenter" => RitsuToastAnchor.TopCenter,
                "topright" => RitsuToastAnchor.TopRight,
                "middleleft" => RitsuToastAnchor.MiddleLeft,
                "middlecenter" => RitsuToastAnchor.MiddleCenter,
                "middleright" => RitsuToastAnchor.MiddleRight,
                "bottomleft" => RitsuToastAnchor.BottomLeft,
                "bottomcenter" => RitsuToastAnchor.BottomCenter,
                "bottomright" => RitsuToastAnchor.BottomRight,
                _ => RitsuToastAnchor.TopRight,
            };
        }

        private static RitsuToastAnimationPreset ParseAnimation(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "fade" => RitsuToastAnimationPreset.Fade,
                "fadescale" => RitsuToastAnimationPreset.FadeScale,
                _ => RitsuToastAnimationPreset.FadeSlide,
            };
        }

        private static ModelDbDeterministicSortMode ParseModelDbDeterministicSortMode(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "off" or "disabled" => ModelDbDeterministicSortMode.Disabled,
                "force" or "forced" => ModelDbDeterministicSortMode.Force,
                _ => ModelDbDeterministicSortMode.Auto,
            };
        }

        private static ContentSourceDisplayStyle ParseContentSourceDisplayStyle(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "name" => ContentSourceDisplayStyle.Name,
                "id" => ContentSourceDisplayStyle.Id,
                _ => ContentSourceDisplayStyle.NameAndId,
            };
        }

        private static ContentSourcePlacement ParseContentSourcePlacement(string? value)
        {
            return value?.Trim().ToLowerInvariant() == "bottom"
                ? ContentSourcePlacement.Bottom
                : ContentSourcePlacement.Top;
        }
    }

    internal enum ContentSourceDisplayStyle
    {
        NameAndId,
        Name,
        Id,
    }

    internal enum ContentSourcePlacement
    {
        Top,
        Bottom,
    }
}
