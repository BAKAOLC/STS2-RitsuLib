using System.Reflection;
using STS2RitsuLib.Platform.Steam;
using STS2RitsuLib.Updates;

namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        /// <summary>
        ///     <para xml:lang="en">Determines whether an assembly was loaded from a Steam Workshop content directory.</para>
        ///     <para xml:lang="zh-CN">判断指定程序集是否从 Steam 创意工坊内容目录加载。</para>
        /// </summary>
        /// <param name="assembly">
        ///     <para xml:lang="en">The assembly whose load path is inspected.</para>
        ///     <para xml:lang="zh-CN">要检查加载路径的程序集。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="assembly" /> was loaded from a Steam Workshop content
        ///         directory; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="assembly" /> 加载自 Steam 创意工坊内容目录，则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool IsAssemblyLoadedFromSteamWorkshop(Assembly assembly)
        {
            return SteamWorkshopInstallSource.IsAssemblyLoadedFromSteamWorkshop(assembly);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether an assembly was loaded from the specified Steam Workshop item.</para>
        ///     <para xml:lang="zh-CN">判断指定程序集是否从特定的 Steam 创意工坊物品加载。</para>
        /// </summary>
        /// <param name="assembly">
        ///     <para xml:lang="en">The assembly whose load path is inspected.</para>
        ///     <para xml:lang="zh-CN">要检查加载路径的程序集。</para>
        /// </param>
        /// <param name="workshopItemId">
        ///     <para xml:lang="en">The expected Steam Workshop published file ID.</para>
        ///     <para xml:lang="zh-CN">预期的 Steam 创意工坊物品 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="assembly" /> was loaded from the specified Steam Workshop
        ///         item; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="assembly" /> 加载自指定的 Steam 创意工坊物品，则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool IsAssemblyLoadedFromSteamWorkshopItem(Assembly assembly, ulong workshopItemId)
        {
            return SteamWorkshopInstallSource.IsAssemblyLoadedFromSteamWorkshopItem(assembly, workshopItemId);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to extract a Steam Workshop item ID from an assembly's load path.</para>
        ///     <para xml:lang="zh-CN">尝试从程序集的加载路径中解析 Steam 创意工坊物品 ID。</para>
        /// </summary>
        /// <param name="assembly">
        ///     <para xml:lang="en">The assembly whose load path is inspected.</para>
        ///     <para xml:lang="zh-CN">要检查加载路径的程序集。</para>
        /// </param>
        /// <param name="workshopItemId">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the parsed Steam Workshop item ID;
        ///         otherwise, <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收解析出的 Steam 创意工坊物品 ID；否则为 <c>0</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a Steam Workshop item ID was extracted; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若成功解析出 Steam 创意工坊物品 ID，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGetSteamWorkshopItemId(Assembly assembly, out ulong workshopItemId)
        {
            return SteamWorkshopInstallSource.TryGetWorkshopItemIdFromAssembly(assembly, out workshopItemId);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether a file or directory path is located under a Steam Workshop content directory.</para>
        ///     <para xml:lang="zh-CN">判断指定文件或目录路径是否位于 Steam 创意工坊内容目录下。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The file or directory path to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的文件或目录路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="path" /> points under a Steam Workshop content directory;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="path" /> 位于 Steam 创意工坊内容目录下，则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool IsPathLoadedFromSteamWorkshop(string path)
        {
            return SteamWorkshopInstallSource.IsPathLoadedFromSteamWorkshop(path);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether a file or directory path belongs to the specified Steam Workshop item.</para>
        ///     <para xml:lang="zh-CN">判断指定文件或目录路径是否属于特定的 Steam 创意工坊物品。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The file or directory path to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的文件或目录路径。</para>
        /// </param>
        /// <param name="workshopItemId">
        ///     <para xml:lang="en">The expected Steam Workshop published file ID.</para>
        ///     <para xml:lang="zh-CN">预期的 Steam 创意工坊物品 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="path" /> belongs to the specified Steam Workshop item;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="path" /> 属于指定的 Steam 创意工坊物品，则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool IsPathLoadedFromSteamWorkshopItem(string path, ulong workshopItemId)
        {
            return SteamWorkshopInstallSource.IsPathLoadedFromSteamWorkshopItem(path, workshopItemId);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to extract a Steam Workshop item ID from a file or directory path.</para>
        ///     <para xml:lang="zh-CN">尝试从文件或目录路径中解析 Steam 创意工坊物品 ID。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The file or directory path to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的文件或目录路径。</para>
        /// </param>
        /// <param name="workshopItemId">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the parsed Steam Workshop item ID;
        ///         otherwise, <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收解析出的 Steam 创意工坊物品 ID；否则为 <c>0</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a Steam Workshop item ID was extracted; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若成功解析出 Steam 创意工坊物品 ID，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGetSteamWorkshopItemId(string path, out ulong workshopItemId)
        {
            return SteamWorkshopInstallSource.TryGetWorkshopItemIdFromPath(path, out workshopItemId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a copy of <paramref name="options" /> configured to skip the external manifest check when
        ///         <paramref name="installSourceAssembly" /> is loaded from the specified Steam Workshop item.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="options" /> 的副本，将其配置为当 <paramref name="installSourceAssembly" />
        ///         加载自指定的 Steam 创意工坊物品时跳过外部清单检查。
        ///     </para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">The base update-check options to clone and update.</para>
        ///     <para xml:lang="zh-CN">要复制并修改的基础更新检查选项。</para>
        /// </param>
        /// <param name="installSourceAssembly">
        ///     <para xml:lang="en">The mod assembly whose load location identifies the installation source.</para>
        ///     <para xml:lang="zh-CN">用于识别安装来源的模组程序集。</para>
        /// </param>
        /// <param name="workshopItemId">
        ///     <para xml:lang="en">The Steam Workshop item ID that manages updates for the mod; must be non-zero.</para>
        ///     <para xml:lang="zh-CN">管理该模组更新的 Steam 创意工坊物品 ID，必须大于 <c>0</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A new <see cref="ModUpdateCheckOptions" /> configured for assembly-based Steam Workshop detection.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置为按程序集检测 Steam 创意工坊来源的新 <see cref="ModUpdateCheckOptions" /> 实例。
        ///     </para>
        /// </returns>
        public static ModUpdateCheckOptions SkipModUpdateCheckWhenLoadedFromSteamWorkshop(
            ModUpdateCheckOptions options,
            Assembly installSourceAssembly,
            ulong workshopItemId)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(installSourceAssembly);
            ArgumentOutOfRangeException.ThrowIfZero(workshopItemId);
            return options with
            {
                SkipWhenLoadedFromSteamWorkshop = true,
                InstallSourceAssembly = installSourceAssembly,
                InstallSourcePath = null,
                SteamWorkshopItemId = workshopItemId,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a copy of <paramref name="options" /> configured to skip the external manifest check when
        ///         <paramref name="installSourcePath" /> belongs to the specified Steam Workshop item.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="options" /> 的副本，将其配置为当 <paramref name="installSourcePath" />
        ///         属于指定的 Steam 创意工坊物品时跳过外部清单检查。
        ///     </para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">The base update-check options to clone and update.</para>
        ///     <para xml:lang="zh-CN">要复制并修改的基础更新检查选项。</para>
        /// </param>
        /// <param name="installSourcePath">
        ///     <para xml:lang="en">The file or directory path that identifies the mod's installation source.</para>
        ///     <para xml:lang="zh-CN">用于识别模组安装来源的文件或目录路径。</para>
        /// </param>
        /// <param name="workshopItemId">
        ///     <para xml:lang="en">The Steam Workshop item ID that manages updates for the mod; must be non-zero.</para>
        ///     <para xml:lang="zh-CN">管理该模组更新的 Steam 创意工坊物品 ID，必须大于 <c>0</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A new <see cref="ModUpdateCheckOptions" /> configured for path-based Steam Workshop detection.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置为按路径检测 Steam 创意工坊来源的新 <see cref="ModUpdateCheckOptions" /> 实例。
        ///     </para>
        /// </returns>
        public static ModUpdateCheckOptions SkipModUpdateCheckWhenLoadedFromSteamWorkshop(
            ModUpdateCheckOptions options,
            string installSourcePath,
            ulong workshopItemId)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentException.ThrowIfNullOrWhiteSpace(installSourcePath);
            ArgumentOutOfRangeException.ThrowIfZero(workshopItemId);
            return options with
            {
                SkipWhenLoadedFromSteamWorkshop = true,
                InstallSourcePath = installSourcePath,
                InstallSourceAssembly = null,
                SteamWorkshopItemId = workshopItemId,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a periodic non-blocking update check for a mod. Automatic checks begin before essential game
        ///         initialization, continue while the startup error dialog is active, and show update toasts only at the main
        ///         menu.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为模组注册周期性非阻塞更新检查。自动检查会在游戏必要初始化前开始，在启动错误对话框活动期间继续运行，
        ///         并且仅在主菜单显示更新通知。
        ///     </para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">Configuration describing the mod, installed version, and update manifest endpoint.</para>
        ///     <para xml:lang="zh-CN">描述模组信息、当前安装版本与更新清单端点的检查选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A disposable handle whose disposal cancels subsequent automatic checks.</para>
        ///     <para xml:lang="zh-CN">可释放的注册句柄；释放后将取消后续自动检查。</para>
        /// </returns>
        public static IDisposable RegisterModUpdateCheck(ModUpdateCheckOptions options)
        {
            return ModUpdateChecker.RegisterOnFirstMainMenu(options);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a periodic non-blocking update check using string URLs.</para>
        ///     <para xml:lang="zh-CN">使用字符串 URL 注册周期性非阻塞更新检查。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Stable identifier of the mod used for diagnostics and deduplication.</para>
        ///     <para xml:lang="zh-CN">用于诊断与去重的稳定模组标识符。</para>
        /// </param>
        /// <param name="displayName">
        ///     <para xml:lang="en">Human-readable mod name shown in default update notifications.</para>
        ///     <para xml:lang="zh-CN">在默认更新通知中显示的模组名称。</para>
        /// </param>
        /// <param name="currentVersion">
        ///     <para xml:lang="en">Currently installed semantic version string, such as <c>1.2.3</c>.</para>
        ///     <para xml:lang="zh-CN">当前安装的语义化版本字符串，例如 <c>1.2.3</c>。</para>
        /// </param>
        /// <param name="manifestUrl">
        ///     <para xml:lang="en">Absolute HTTP or HTTPS URL of the JSON update manifest.</para>
        ///     <para xml:lang="zh-CN">JSON 更新清单的绝对 HTTP 或 HTTPS URL。</para>
        /// </param>
        /// <param name="releasePageUrl">
        ///     <para xml:lang="en">
        ///         Optional fallback release page URL opened when the user clicks the update notification.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的默认发布页 URL，在玩家点击更新通知时打开。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A disposable handle whose disposal cancels subsequent automatic checks.</para>
        ///     <para xml:lang="zh-CN">可释放的注册句柄；释放后将取消后续自动检查。</para>
        /// </returns>
        public static IDisposable RegisterModUpdateCheck(
            string modId,
            string displayName,
            string currentVersion,
            string manifestUrl,
            string? releasePageUrl = null)
        {
            return RegisterModUpdateCheck(ModUpdateCheckOptions.Create(
                modId,
                displayName,
                currentVersion,
                manifestUrl,
                releasePageUrl));
        }

        /// <summary>
        ///     <para xml:lang="en">Runs a non-blocking update check immediately without showing UI.</para>
        ///     <para xml:lang="zh-CN">立即运行非阻塞更新检查，但不显示界面。</para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">Configuration describing the mod, installed version, and update manifest endpoint.</para>
        ///     <para xml:lang="zh-CN">描述模组信息、当前安装版本与更新清单端点的检查选项。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel the network request.</para>
        ///     <para xml:lang="zh-CN">用于取消网络请求的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that resolves to the completed <see cref="ModUpdateCheckResult" />.</para>
        ///     <para xml:lang="zh-CN">返回已完成检查结果 <see cref="ModUpdateCheckResult" /> 的任务。</para>
        /// </returns>
        public static Task<ModUpdateCheckResult> CheckForModUpdateAsync(
            ModUpdateCheckOptions options,
            CancellationToken cancellationToken = default)
        {
            return ModUpdateChecker.CheckAsync(options, cancellationToken);
        }

        /// <summary>
        ///     <para xml:lang="en">Runs a non-blocking update check immediately using string URLs without showing UI.</para>
        ///     <para xml:lang="zh-CN">使用字符串 URL 立即运行更新检查，但不显示界面。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Stable identifier of the mod used for diagnostics.</para>
        ///     <para xml:lang="zh-CN">用于诊断的稳定模组标识符。</para>
        /// </param>
        /// <param name="displayName">
        ///     <para xml:lang="en">Human-readable mod name included in diagnostic and notification templates.</para>
        ///     <para xml:lang="zh-CN">用于诊断与通知模板的模组显示名称。</para>
        /// </param>
        /// <param name="currentVersion">
        ///     <para xml:lang="en">Currently installed semantic version string, such as <c>1.2.3</c>.</para>
        ///     <para xml:lang="zh-CN">当前安装的语义化版本字符串，例如 <c>1.2.3</c>。</para>
        /// </param>
        /// <param name="manifestUrl">
        ///     <para xml:lang="en">Absolute HTTP or HTTPS URL of the JSON update manifest.</para>
        ///     <para xml:lang="zh-CN">JSON 更新清单的绝对 HTTP 或 HTTPS URL。</para>
        /// </param>
        /// <param name="releasePageUrl">
        ///     <para xml:lang="en">Optional fallback release page URL when the manifest does not supply one.</para>
        ///     <para xml:lang="zh-CN">清单未提供发布页地址时使用的可选默认发布页 URL。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel the network request.</para>
        ///     <para xml:lang="zh-CN">用于取消网络请求的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that resolves to the completed <see cref="ModUpdateCheckResult" />.</para>
        ///     <para xml:lang="zh-CN">返回已完成检查结果 <see cref="ModUpdateCheckResult" /> 的任务。</para>
        /// </returns>
        public static Task<ModUpdateCheckResult> CheckForModUpdateAsync(
            string modId,
            string displayName,
            string currentVersion,
            string manifestUrl,
            string? releasePageUrl = null,
            CancellationToken cancellationToken = default)
        {
            return CheckForModUpdateAsync(
                ModUpdateCheckOptions.Create(
                    modId,
                    displayName,
                    currentVersion,
                    manifestUrl,
                    releasePageUrl),
                cancellationToken);
        }

        /// <summary>
        ///     <para xml:lang="en">Runs an update check immediately and shows a toast when an update is available.</para>
        ///     <para xml:lang="zh-CN">立即运行更新检查；发现新版本时显示浮动通知。</para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">Configuration describing the mod, installed version, and update manifest endpoint.</para>
        ///     <para xml:lang="zh-CN">描述模组信息、当前安装版本与更新清单端点的检查选项。</para>
        /// </param>
        /// <param name="showCompletionToast">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, also shows a notification if the mod is already up to date or if the
        ///         check fails; skipped checks do not show a toast.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，即使模组已是最新版本或检查失败也显示结果通知；被跳过的检查不会显示通知。
        ///     </para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel the network request.</para>
        ///     <para xml:lang="zh-CN">用于取消网络请求的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that resolves to the completed <see cref="ModUpdateCheckResult" />.</para>
        ///     <para xml:lang="zh-CN">返回已完成检查结果 <see cref="ModUpdateCheckResult" /> 的任务。</para>
        /// </returns>
        public static Task<ModUpdateCheckResult> CheckForModUpdateAndToastAsync(
            ModUpdateCheckOptions options,
            bool showCompletionToast = false,
            CancellationToken cancellationToken = default)
        {
            return ModUpdateChecker.CheckAndToastAsync(options, showCompletionToast, cancellationToken);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs an update check immediately using string URLs and shows a toast when an update is
        ///         available.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用字符串 URL 立即运行更新检查；发现新版本时显示浮动通知。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Stable identifier of the mod used for diagnostics.</para>
        ///     <para xml:lang="zh-CN">用于诊断的稳定模组标识符。</para>
        /// </param>
        /// <param name="displayName">
        ///     <para xml:lang="en">Human-readable mod name shown in default update notifications.</para>
        ///     <para xml:lang="zh-CN">在默认更新通知中显示的模组名称。</para>
        /// </param>
        /// <param name="currentVersion">
        ///     <para xml:lang="en">Currently installed semantic version string, such as <c>1.2.3</c>.</para>
        ///     <para xml:lang="zh-CN">当前安装的语义化版本字符串，例如 <c>1.2.3</c>。</para>
        /// </param>
        /// <param name="manifestUrl">
        ///     <para xml:lang="en">Absolute HTTP or HTTPS URL of the JSON update manifest.</para>
        ///     <para xml:lang="zh-CN">JSON 更新清单的绝对 HTTP 或 HTTPS URL。</para>
        /// </param>
        /// <param name="releasePageUrl">
        ///     <para xml:lang="en">
        ///         Optional fallback release page URL opened when the user clicks the update notification.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的默认发布页 URL，在玩家点击更新通知时打开。</para>
        /// </param>
        /// <param name="showCompletionToast">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, also shows a notification if the mod is already up to date or if the
        ///         check fails; skipped checks do not show a toast.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，即使模组已是最新版本或检查失败也显示结果通知；被跳过的检查不会显示通知。
        ///     </para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel the network request.</para>
        ///     <para xml:lang="zh-CN">用于取消网络请求的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that resolves to the completed <see cref="ModUpdateCheckResult" />.</para>
        ///     <para xml:lang="zh-CN">返回已完成检查结果 <see cref="ModUpdateCheckResult" /> 的任务。</para>
        /// </returns>
        public static Task<ModUpdateCheckResult> CheckForModUpdateAndToastAsync(
            string modId,
            string displayName,
            string currentVersion,
            string manifestUrl,
            string? releasePageUrl = null,
            bool showCompletionToast = false,
            CancellationToken cancellationToken = default)
        {
            return CheckForModUpdateAndToastAsync(
                ModUpdateCheckOptions.Create(
                    modId,
                    displayName,
                    currentVersion,
                    manifestUrl,
                    releasePageUrl),
                showCompletionToast,
                cancellationToken);
        }
    }
}
