using System.Net;
using System.Text.Json;
using Godot;
using STS2RitsuLib.Platform.Steam;
using STS2RitsuLib.Ui.Toast;
using STS2RitsuLib.Utils;
using HttpClient = System.Net.Http.HttpClient;

namespace STS2RitsuLib.Updates
{
    /// <summary>
    ///     <para xml:lang="en">Checks self-hosted or mirrored release manifests for available mod updates.</para>
    ///     <para xml:lang="zh-CN">检查自托管或镜像发布清单中是否有可用的模组更新。</para>
    /// </summary>
    public static class ModUpdateChecker
    {
        private const string ExpectedSchema = "ritsulib.update.v1";
        private const int MaxManifestBytes = 512 * 1024;
        private static readonly HttpClient Client = new();
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
        private static readonly Lock SessionLock = new();
        private static readonly HashSet<string> ScheduledSessionChecks = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a periodic automatic update check. Checks start before essential game initialization, and
        ///         notifications are deferred until the main menu is active.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册周期性自动更新检查。检查会在游戏必要初始化之前开始，通知会延后到主菜单处于活动状态时显示。
        ///     </para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">Validated update-check configuration for the mod.</para>
        ///     <para xml:lang="zh-CN">模组的更新检查配置。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A disposable registration that stops future automatic checks for this mod when disposed, or a no-op
        ///         handle if a check for the same mod ID is already registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">释放后会停止该模组后续自动检查的可释放句柄；若相同模组 ID 已注册，则返回空操作句柄。</para>
        /// </returns>
        public static IDisposable RegisterOnFirstMainMenu(ModUpdateCheckOptions options)
        {
            ValidateOptions(options);

            var key = NormalizeSessionKey(options.ModId);
            lock (SessionLock)
            {
                if (!ScheduledSessionChecks.Add(key))
                    return new NoopDisposable();
            }

            try
            {
                var registration = AutomaticUpdateCheckScheduler.Register(
                    $"mod-update:{key}",
                    options.DisplayName,
                    static () => true,
                    cancellationToken => CheckAndToastAsync(
                        options,
                        false,
                        true,
                        $"mod-update:{key}",
                        cancellationToken));
                return new RegisteredSessionCheck(key, registration);
            }
            catch
            {
                lock (SessionLock)
                {
                    ScheduledSessionChecks.Remove(key);
                }

                throw;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a periodic update check using string URLs for the common call path.</para>
        ///     <para xml:lang="zh-CN">使用字符串 URL 为常见调用路径注册周期性更新检查。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Unique identifier of the mod being checked.</para>
        ///     <para xml:lang="zh-CN">要检查更新的模组唯一标识符。</para>
        /// </param>
        /// <param name="displayName">
        ///     <para xml:lang="en">Human-readable mod name displayed in update toast notifications.</para>
        ///     <para xml:lang="zh-CN">在更新浮动通知中显示的模组可读名称。</para>
        /// </param>
        /// <param name="currentVersion">
        ///     <para xml:lang="en">Currently installed semantic version string of the mod.</para>
        ///     <para xml:lang="zh-CN">模组当前安装的语义化版本号字符串。</para>
        /// </param>
        /// <param name="manifestUrl">
        ///     <para xml:lang="en">Absolute HTTP or HTTPS URL of the release manifest JSON.</para>
        ///     <para xml:lang="zh-CN">发布清单 JSON 的绝对 HTTP 或 HTTPS 地址。</para>
        /// </param>
        /// <param name="releasePageUrl">
        ///     <para xml:lang="en">
        ///         Optional fallback absolute HTTP or HTTPS release page URL opened when the manifest does not supply one.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的备用发布页绝对 HTTP 或 HTTPS 地址，在清单未提供地址时使用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A disposable registration that stops future automatic checks for this mod when disposed, or a no-op
        ///         handle if a check for the same mod ID is already registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">释放后会停止该模组后续自动检查的可释放句柄；若相同模组 ID 已注册，则返回空操作句柄。</para>
        /// </returns>
        public static IDisposable RegisterOnFirstMainMenu(
            string modId,
            string displayName,
            string currentVersion,
            string manifestUrl,
            string? releasePageUrl = null)
        {
            return RegisterOnFirstMainMenu(ModUpdateCheckOptions.Create(
                modId,
                displayName,
                currentVersion,
                manifestUrl,
                releasePageUrl));
        }

        /// <summary>
        ///     <para xml:lang="en">Runs the update check immediately without showing UI notifications.</para>
        ///     <para xml:lang="zh-CN">立即运行更新检查，但不显示界面通知。</para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">Update-check configuration specifying the mod version and manifest endpoint.</para>
        ///     <para xml:lang="zh-CN">指定模组版本与清单地址的更新检查配置。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel the HTTP request.</para>
        ///     <para xml:lang="zh-CN">用于取消 HTTP 请求的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task resolving to the structured <see cref="ModUpdateCheckResult" /> describing the outcome.</para>
        ///     <para xml:lang="zh-CN">返回描述检查结果的结构化 <see cref="ModUpdateCheckResult" /> 任务。</para>
        /// </returns>
        public static async Task<ModUpdateCheckResult> CheckAsync(
            ModUpdateCheckOptions options,
            CancellationToken cancellationToken = default)
        {
            ValidateOptions(options);

            if (TryGetManagedSteamWorkshopItemId(options, out var workshopItemId))
                return new(
                    ModUpdateCheckStatus.Skipped,
                    options.CurrentVersion,
                    Message:
                    $"External update check skipped because this install is managed by Steam Workshop item {workshopItemId}.");

            if (ShouldSkipForSteamWorkshop(options))
                return new(
                    ModUpdateCheckStatus.Skipped,
                    options.CurrentVersion,
                    Message: "External update check skipped because this install is managed by Steam Workshop.");

            if (!SimpleSemanticVersion.TryParse(options.CurrentVersion, out var currentVersion))
                return new(
                    ModUpdateCheckStatus.InvalidData,
                    options.CurrentVersion,
                    Message: $"Current version is not a supported semantic version: {options.CurrentVersion}");

            ModUpdateCheckManifest? manifest;
            try
            {
                manifest = await FetchManifestAsync(options, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when
                (ex is HttpRequestException or IOException or TaskCanceledException or OperationCanceledException)
            {
                return new(
                    ModUpdateCheckStatus.RequestFailed,
                    options.CurrentVersion,
                    Message: ex.Message);
            }
            catch (JsonException ex)
            {
                return new(
                    ModUpdateCheckStatus.InvalidData,
                    options.CurrentVersion,
                    Message: $"Update manifest JSON is invalid: {ex.Message}");
            }

            if (manifest == null)
                return new(
                    ModUpdateCheckStatus.InvalidData,
                    options.CurrentVersion,
                    Message: "Update manifest is empty.");

            if (!string.IsNullOrWhiteSpace(manifest.Schema) &&
                !string.Equals(manifest.Schema.Trim(), ExpectedSchema, StringComparison.Ordinal))
                return new(
                    ModUpdateCheckStatus.InvalidData,
                    options.CurrentVersion,
                    Message: $"Unsupported update manifest schema: {manifest.Schema}");

            if (string.IsNullOrWhiteSpace(manifest.LatestVersion) ||
                !SimpleSemanticVersion.TryParse(manifest.LatestVersion, out var latestVersion))
                return new(
                    ModUpdateCheckStatus.InvalidData,
                    options.CurrentVersion,
                    Message: "Update manifest latest_version is missing or invalid.");

            if (latestVersion.CompareTo(currentVersion) <= 0)
                return new(
                    ModUpdateCheckStatus.UpToDate,
                    options.CurrentVersion,
                    manifest.LatestVersion);

            var releasePageUri = ResolveReleasePageUri(options, manifest);
            if (releasePageUri == null)
                return new(
                    ModUpdateCheckStatus.InvalidData,
                    options.CurrentVersion,
                    manifest.LatestVersion,
                    Message: "Update is available, but no release page URL was provided.");

            return new(
                ModUpdateCheckStatus.UpdateAvailable,
                options.CurrentVersion,
                manifest.LatestVersion,
                releasePageUri,
                BuildToastTitle(options, manifest),
                BuildToastMessage(options, manifest));
        }

        /// <summary>
        ///     <para xml:lang="en">Runs the update check immediately from string URLs without showing UI notifications.</para>
        ///     <para xml:lang="zh-CN">使用字符串 URL 立即运行更新检查，但不显示界面通知。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Unique identifier of the mod being checked.</para>
        ///     <para xml:lang="zh-CN">要检查更新的模组唯一标识符。</para>
        /// </param>
        /// <param name="displayName">
        ///     <para xml:lang="en">Human-readable mod name used when building notification text.</para>
        ///     <para xml:lang="zh-CN">构建通知文本时使用的模组可读名称。</para>
        /// </param>
        /// <param name="currentVersion">
        ///     <para xml:lang="en">Currently installed semantic version string of the mod.</para>
        ///     <para xml:lang="zh-CN">模组当前安装的语义化版本号字符串。</para>
        /// </param>
        /// <param name="manifestUrl">
        ///     <para xml:lang="en">Absolute HTTP or HTTPS URL of the release manifest JSON.</para>
        ///     <para xml:lang="zh-CN">发布清单 JSON 的绝对 HTTP 或 HTTPS 地址。</para>
        /// </param>
        /// <param name="releasePageUrl">
        ///     <para xml:lang="en">
        ///         Optional fallback absolute HTTP or HTTPS release page URL used when the manifest does not supply one.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的备用发布页绝对 HTTP 或 HTTPS 地址，在清单未提供地址时使用。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel the HTTP request.</para>
        ///     <para xml:lang="zh-CN">用于取消 HTTP 请求的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task resolving to the structured <see cref="ModUpdateCheckResult" /> describing the outcome.</para>
        ///     <para xml:lang="zh-CN">返回描述检查结果的结构化 <see cref="ModUpdateCheckResult" /> 任务。</para>
        /// </returns>
        public static Task<ModUpdateCheckResult> CheckAsync(
            string modId,
            string displayName,
            string currentVersion,
            string manifestUrl,
            string? releasePageUrl = null,
            CancellationToken cancellationToken = default)
        {
            return CheckAsync(
                ModUpdateCheckOptions.Create(
                    modId,
                    displayName,
                    currentVersion,
                    manifestUrl,
                    releasePageUrl),
                cancellationToken);
        }

        /// <summary>
        ///     <para xml:lang="en">Runs the update check immediately and shows a toast when a newer version is available.</para>
        ///     <para xml:lang="zh-CN">立即运行更新检查；发现新版本时显示浮动通知。</para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">Update-check configuration specifying the mod version, manifest endpoint, and toast options.</para>
        ///     <para xml:lang="zh-CN">指定模组版本、清单地址及浮动通知选项的更新检查配置。</para>
        /// </param>
        /// <param name="showCompletionToast">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to also show a toast when the mod is already up to date or the check fails;
        ///         <see langword="false" /> to notify only when an update is available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，在模组已是最新或检查失败时也显示浮动通知；为 <see langword="false" /> 时仅在发现新版本时提示。
        ///     </para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel the HTTP request.</para>
        ///     <para xml:lang="zh-CN">用于取消 HTTP 请求的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task resolving to the structured <see cref="ModUpdateCheckResult" /> describing the outcome.</para>
        ///     <para xml:lang="zh-CN">返回描述检查结果的结构化 <see cref="ModUpdateCheckResult" /> 任务。</para>
        /// </returns>
        public static Task<ModUpdateCheckResult> CheckAndToastAsync(
            ModUpdateCheckOptions options,
            bool showCompletionToast = false,
            CancellationToken cancellationToken = default)
        {
            ValidateOptions(options);
            return CheckAndToastAsync(
                options,
                showCompletionToast,
                false,
                null,
                cancellationToken);
        }

        private static async Task<ModUpdateCheckResult> CheckAndToastAsync(
            ModUpdateCheckOptions options,
            bool showCompletionToast,
            bool deferToastToMainMenu,
            string? notificationKey,
            CancellationToken cancellationToken)
        {
            if (TryGetManagedSteamWorkshopItemId(options, out var workshopItemId))
            {
                var automatic = deferToastToMainMenu && !string.IsNullOrWhiteSpace(notificationKey);
                await SteamWorkshopUpdateCoordinator
                    .CheckItemAsync(workshopItemId, automatic, deferToastToMainMenu, cancellationToken)
                    .ConfigureAwait(false);
                return new(
                    ModUpdateCheckStatus.Skipped,
                    options.CurrentVersion,
                    Message:
                    $"External update check skipped because this install is managed by Steam Workshop item {workshopItemId}; checked that Workshop item instead.");
            }

            var result = await CheckAsync(options, cancellationToken).ConfigureAwait(false);
            var isAutomaticCheck = deferToastToMainMenu && !string.IsNullOrWhiteSpace(notificationKey);
            LogResult(options, result, isAutomaticCheck);
            if (result.Status != ModUpdateCheckStatus.UpdateAvailable || result.ReleasePageUri == null)
            {
                if (showCompletionToast)
                    ShowToast(deferToastToMainMenu, notificationKey, () => ShowCompletionToast(options, result));
                return result;
            }

            ShowToast(
                deferToastToMainMenu,
                notificationKey,
                () => ShowUpdateToastOnce(options, result, isAutomaticCheck));
            return result;
        }

        /// <summary>
        ///     <para xml:lang="en">Runs the update check from string URLs and shows a toast when a newer version is available.</para>
        ///     <para xml:lang="zh-CN">使用字符串 URL 运行更新检查；发现新版本时显示浮动通知。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Unique identifier of the mod being checked.</para>
        ///     <para xml:lang="zh-CN">要检查更新的模组唯一标识符。</para>
        /// </param>
        /// <param name="displayName">
        ///     <para xml:lang="en">Human-readable mod name displayed in toast notifications.</para>
        ///     <para xml:lang="zh-CN">在浮动通知中显示的模组可读名称。</para>
        /// </param>
        /// <param name="currentVersion">
        ///     <para xml:lang="en">Currently installed semantic version string of the mod.</para>
        ///     <para xml:lang="zh-CN">模组当前安装的语义化版本号字符串。</para>
        /// </param>
        /// <param name="manifestUrl">
        ///     <para xml:lang="en">Absolute HTTP or HTTPS URL of the release manifest JSON.</para>
        ///     <para xml:lang="zh-CN">发布清单 JSON 的绝对 HTTP 或 HTTPS 地址。</para>
        /// </param>
        /// <param name="releasePageUrl">
        ///     <para xml:lang="en">
        ///         Optional fallback absolute HTTP or HTTPS release page URL opened when the manifest does not supply one.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的备用发布页绝对 HTTP 或 HTTPS 地址，在清单未提供地址时使用。</para>
        /// </param>
        /// <param name="showCompletionToast">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to also show a toast when the mod is already up to date or the check fails;
        ///         <see langword="false" /> to notify only when an update is available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，在模组已是最新或检查失败时也显示浮动通知；为 <see langword="false" /> 时仅在发现新版本时提示。
        ///     </para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel the HTTP request.</para>
        ///     <para xml:lang="zh-CN">用于取消 HTTP 请求的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task resolving to the structured <see cref="ModUpdateCheckResult" /> describing the outcome.</para>
        ///     <para xml:lang="zh-CN">返回描述检查结果的结构化 <see cref="ModUpdateCheckResult" /> 任务。</para>
        /// </returns>
        public static Task<ModUpdateCheckResult> CheckAndToastAsync(
            string modId,
            string displayName,
            string currentVersion,
            string manifestUrl,
            string? releasePageUrl = null,
            bool showCompletionToast = false,
            CancellationToken cancellationToken = default)
        {
            return CheckAndToastAsync(
                ModUpdateCheckOptions.Create(
                    modId,
                    displayName,
                    currentVersion,
                    manifestUrl,
                    releasePageUrl),
                showCompletionToast,
                cancellationToken);
        }

        private static async Task<ModUpdateCheckManifest?> FetchManifestAsync(
            ModUpdateCheckOptions options,
            CancellationToken cancellationToken)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(options.Timeout);

            using var request = new HttpRequestMessage(HttpMethod.Get, options.ManifestUri);
            request.Headers.Accept.ParseAdd("application/json");
            request.Headers.UserAgent.ParseAdd($"STS2-RitsuLib/{Const.Version}");
            if (options.Headers != null)
                foreach (var header in options.Headers)
                    request.Headers.TryAddWithoutValidation(header.Key, header.Value);

            using var response = await Client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeout.Token)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotModified)
                return null;

            response.EnsureSuccessStatusCode();

            var contentLength = response.Content.Headers.ContentLength;
            if (contentLength is > MaxManifestBytes)
                throw new JsonException($"Update manifest is too large: {contentLength} bytes.");

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            var manifestBytes = await ReadManifestBytesAsync(stream, timeout.Token).ConfigureAwait(false);
            return JsonSerializer.Deserialize<ModUpdateCheckManifest>(manifestBytes, JsonOptions);
        }

        private static async Task<byte[]> ReadManifestBytesAsync(Stream stream, CancellationToken cancellationToken)
        {
            var buffer = new byte[8192];
            using var content = new MemoryStream();
            while (true)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                    break;

                if (content.Length + read > MaxManifestBytes)
                    throw new JsonException($"Update manifest is too large: more than {MaxManifestBytes} bytes.");

                content.Write(buffer, 0, read);
            }

            return content.ToArray();
        }

        private static Uri? ResolveReleasePageUri(ModUpdateCheckOptions options, ModUpdateCheckManifest manifest)
        {
            if (!string.IsNullOrWhiteSpace(manifest.ReleasePageUrl) &&
                Uri.TryCreate(manifest.ReleasePageUrl.Trim(), UriKind.Absolute, out var manifestUri) &&
                IsWebUri(manifestUri))
                return manifestUri;

            return options.ReleasePageUri;
        }

        private static string BuildToastMessage(ModUpdateCheckOptions options, ModUpdateCheckManifest manifest)
        {
            if (!string.IsNullOrWhiteSpace(options.ToastBody))
                return FormatTemplate(options.ToastBody.Trim(), options, manifest);
            var localized = ResolveLocalizedText(manifest);
            if (!string.IsNullOrWhiteSpace(localized?.Message))
                return FormatTemplate(localized.Message.Trim(), options, manifest);
            if (!string.IsNullOrWhiteSpace(manifest.Message))
                return FormatTemplate(manifest.Message.Trim(), options, manifest);

            var latest = string.IsNullOrWhiteSpace(manifest.LatestVersion)
                ? "a newer version"
                : $"version {manifest.LatestVersion.Trim()}";
            return $"{latest} of {options.DisplayName.Trim()} is available. Click to open the release page.";
        }

        private static string BuildToastTitle(ModUpdateCheckOptions options, ModUpdateCheckManifest manifest)
        {
            if (!string.IsNullOrWhiteSpace(options.ToastTitle))
                return FormatTemplate(options.ToastTitle.Trim(), options, manifest);
            var localized = ResolveLocalizedText(manifest);
            if (!string.IsNullOrWhiteSpace(localized?.Title))
                return FormatTemplate(localized.Title.Trim(), options, manifest);
            return !string.IsNullOrWhiteSpace(manifest.Title)
                ? FormatTemplate(manifest.Title.Trim(), options, manifest)
                : $"{options.DisplayName.Trim()} update available";
        }

        private static string FormatTemplate(
            string template,
            ModUpdateCheckOptions options,
            ModUpdateCheckManifest manifest)
        {
            return template
                .Replace("{display_name}", options.DisplayName.Trim(), StringComparison.OrdinalIgnoreCase)
                .Replace("{current_version}", options.CurrentVersion.Trim(), StringComparison.OrdinalIgnoreCase)
                .Replace("{latest_version}", manifest.LatestVersion?.Trim() ?? "", StringComparison.OrdinalIgnoreCase);
        }

        private static void ShowUpdateToast(ModUpdateCheckOptions options, ModUpdateCheckResult result)
        {
            if (result.ReleasePageUri == null)
                return;

            RitsuToastService.Show(new(
                result.Message ?? $"{options.DisplayName.Trim()} update available.",
                result.Title ?? $"{options.DisplayName.Trim()} update available",
                null,
                RitsuToastLevel.Info,
                options.ToastDurationSeconds,
                () => OpenReleasePage(result.ReleasePageUri))
            {
                IsPersistent = false,
            });
        }

        private static void ShowCompletionToast(ModUpdateCheckOptions options, ModUpdateCheckResult result)
        {
            switch (result.Status)
            {
                case ModUpdateCheckStatus.UpToDate:
                    RitsuToastService.ShowInfo(
                        $"{options.DisplayName.Trim()} is up to date ({result.CurrentVersion}).",
                        $"{options.DisplayName.Trim()} update check");
                    break;
                case ModUpdateCheckStatus.Skipped:
                    break;
                case ModUpdateCheckStatus.InvalidData:
                case ModUpdateCheckStatus.RequestFailed:
                    RitsuToastService.ShowWarning(
                        result.Message ?? "Update check failed.",
                        $"{options.DisplayName.Trim()} update check");
                    break;
            }
        }

        private static ModUpdateCheckLocalizedText? ResolveLocalizedText(ModUpdateCheckManifest manifest)
        {
            if (manifest.Localized is not { Count: > 0 })
                return null;

            var language = I18N.ResolveCurrentLanguageCode();
            if (TryGetLocalized(language, out var exact))
                return exact;

            return language switch
            {
                "zhs" when TryGetLocalized("zh-CN", out var zhCn) => zhCn,
                "zhs" when TryGetLocalized("zh", out var zh) => zh,
                "eng" when TryGetLocalized("en", out var en) => en,
                "eng" when TryGetLocalized("en-US", out var enUs) => enUs,
                _ => TryGetLocalized("eng", out var fallbackEng)
                    ? fallbackEng
                    : TryGetLocalized("en", out var fallbackEn)
                        ? fallbackEn
                        : null,
            };

            bool TryGetLocalized(string key, out ModUpdateCheckLocalizedText? text)
            {
                if (manifest.Localized.TryGetValue(key, out text))
                    return true;

                var normalized = I18N.NormalizeLanguageCode(key);
                foreach (var pair in manifest.Localized.Where(pair => string.Equals(
                             I18N.NormalizeLanguageCode(pair.Key), normalized,
                             StringComparison.OrdinalIgnoreCase)))
                {
                    text = pair.Value;
                    return true;
                }

                text = null;
                return false;
            }
        }

        private static void OpenReleasePage(Uri releasePageUri)
        {
            var error = OS.ShellOpen(releasePageUri.ToString());
            if (error != Error.Ok)
                RitsuLibFramework.Logger.Warn(
                    $"[UpdateCheck] Failed to open release page '{releasePageUri}': {error}");
        }

        private static void ShowUpdateToastOnce(
            ModUpdateCheckOptions options,
            ModUpdateCheckResult result,
            bool automatic)
        {
            if (automatic &&
                !UpdateCheckSessionHistory.TryRecordNotifiedVersion(options.ModId, result.LatestVersion))
                return;

            ShowUpdateToast(options, result);
        }

        private static void LogResult(
            ModUpdateCheckOptions options,
            ModUpdateCheckResult result,
            bool automatic)
        {
            switch (result.Status)
            {
                case ModUpdateCheckStatus.UpdateAvailable:
                    if (automatic &&
                        !UpdateCheckSessionHistory.TryRecordLoggedVersion(options.ModId, result.LatestVersion))
                        break;
                    RitsuLibFramework.Logger.Info(
                        $"[UpdateCheck] Update available for {options.ModId}: " +
                        $"{result.CurrentVersion} -> {result.LatestVersion ?? "<unknown>"}; " +
                        $"release={result.ReleasePageUri?.ToString() ?? "<none>"}.");
                    break;
                case ModUpdateCheckStatus.UpToDate:
                    RitsuLibFramework.Logger.Debug(
                        $"[UpdateCheck] {options.ModId} is up to date ({result.CurrentVersion}).");
                    break;
                case ModUpdateCheckStatus.Skipped:
                    RitsuLibFramework.Logger.Debug(
                        $"[UpdateCheck] {options.ModId} skipped: {result.Message ?? result.Status.ToString()}");
                    break;
                case ModUpdateCheckStatus.InvalidData:
                case ModUpdateCheckStatus.RequestFailed:
                    RitsuLibFramework.Logger.Warn(
                        $"[UpdateCheck] {options.ModId} check skipped: {result.Message ?? result.Status.ToString()}");
                    break;
            }
        }

        private static void PostToMainLoop(Action action)
        {
            if (Engine.GetMainLoop() is SceneTree)
            {
                Callable.From(action).CallDeferred();
                return;
            }

            action();
        }

        private static void ShowToast(bool deferToMainMenu, string? notificationKey, Action action)
        {
            if (deferToMainMenu)
            {
                UpdateCheckNotificationQueue.ShowWhenMainMenu(
                    string.IsNullOrWhiteSpace(notificationKey)
                        ? "mod-update:unknown"
                        : notificationKey,
                    action);
                return;
            }

            PostToMainLoop(action);
        }

        private static void ValidateOptions(ModUpdateCheckOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentException.ThrowIfNullOrWhiteSpace(options.ModId);
            ArgumentException.ThrowIfNullOrWhiteSpace(options.DisplayName);
            ArgumentException.ThrowIfNullOrWhiteSpace(options.CurrentVersion);
            ArgumentNullException.ThrowIfNull(options.ManifestUri);

            if (!options.ManifestUri.IsAbsoluteUri)
                throw new ArgumentException("ManifestUri must be absolute.", nameof(options));
            if (options.ManifestUri.Scheme is not ("http" or "https"))
                throw new ArgumentException("ManifestUri must use http or https.", nameof(options));
            if (options.ReleasePageUri is { IsAbsoluteUri: false })
                throw new ArgumentException("ReleasePageUri must be absolute when provided.", nameof(options));
            if (options.ReleasePageUri != null && !IsWebUri(options.ReleasePageUri))
                throw new ArgumentException("ReleasePageUri must use http or https when provided.", nameof(options));
            if (options.Timeout <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(options), "Timeout must be positive.");
            if (options.ToastDurationSeconds is { } duration &&
                (!double.IsFinite(duration) || duration <= 0))
                throw new ArgumentOutOfRangeException(nameof(options),
                    "ToastDurationSeconds must be finite and positive when provided.");
            if (options.SteamWorkshopItemId is 0)
                throw new ArgumentOutOfRangeException(nameof(options),
                    "SteamWorkshopItemId must be positive when provided.");
        }

        private static bool IsWebUri(Uri uri)
        {
            return uri is { IsAbsoluteUri: true, Scheme: "http" or "https" };
        }

        private static bool ShouldSkipForSteamWorkshop(ModUpdateCheckOptions options)
        {
            if (!options.SkipWhenLoadedFromSteamWorkshop)
                return false;

            if (TryGetManagedSteamWorkshopItemId(options, out _))
                return true;

            if (options.SteamWorkshopItemId is { } itemId)
            {
                if (!string.IsNullOrWhiteSpace(options.InstallSourcePath))
                    return SteamWorkshopInstallSource.IsPathLoadedFromSteamWorkshopItem(
                        options.InstallSourcePath,
                        itemId);

                return options.InstallSourceAssembly != null &&
                       SteamWorkshopInstallSource.IsAssemblyLoadedFromSteamWorkshopItem(
                           options.InstallSourceAssembly,
                           itemId);
            }

            if (!string.IsNullOrWhiteSpace(options.InstallSourcePath))
                return SteamWorkshopInstallSource.IsPathLoadedFromSteamWorkshop(options.InstallSourcePath);

            return options.InstallSourceAssembly != null &&
                   SteamWorkshopInstallSource.IsAssemblyLoadedFromSteamWorkshop(options.InstallSourceAssembly);
        }

        private static bool TryGetManagedSteamWorkshopItemId(ModUpdateCheckOptions options, out ulong itemId)
        {
            itemId = 0;
            if (!options.SkipWhenLoadedFromSteamWorkshop)
                return false;

            if (options.SteamWorkshopItemId is { } configuredItemId)
                return TryMatchConfiguredWorkshopItem(options, configuredItemId, out itemId);

            if (!string.IsNullOrWhiteSpace(options.InstallSourcePath))
                return SteamWorkshopInstallSource.TryGetWorkshopItemIdFromPath(options.InstallSourcePath, out itemId);

            return options.InstallSourceAssembly != null &&
                   SteamWorkshopInstallSource.TryGetWorkshopItemIdFromAssembly(
                       options.InstallSourceAssembly,
                       out itemId);
        }

        private static bool TryMatchConfiguredWorkshopItem(
            ModUpdateCheckOptions options,
            ulong configuredItemId,
            out ulong itemId)
        {
            itemId = 0;
            if (!string.IsNullOrWhiteSpace(options.InstallSourcePath))
            {
                if (!SteamWorkshopInstallSource.IsPathLoadedFromSteamWorkshopItem(
                        options.InstallSourcePath,
                        configuredItemId)) return false;
                itemId = configuredItemId;
                return true;
            }

            if (options.InstallSourceAssembly == null ||
                !SteamWorkshopInstallSource.IsAssemblyLoadedFromSteamWorkshopItem(
                    options.InstallSourceAssembly,
                    configuredItemId)) return false;
            itemId = configuredItemId;
            return true;
        }

        private static string NormalizeSessionKey(string modId)
        {
            return modId.Trim();
        }

        private sealed class NoopDisposable : IDisposable
        {
            public void Dispose()
            {
            }
        }

        private sealed class RegisteredSessionCheck(string key, IDisposable inner) : IDisposable
        {
            private bool _disposed;

            public void Dispose()
            {
                if (_disposed)
                    return;

                _disposed = true;
                inner.Dispose();
                lock (SessionLock)
                {
                    ScheduledSessionChecks.Remove(key);
                }
            }
        }
    }
}
