using STS2RitsuLib.Telemetry.Diagnostics;
using STS2RitsuLib.Telemetry.Integration;

namespace STS2RitsuLib.Telemetry
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Stores telemetry applicants and contribution providers for the current process.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         存储当前进程中的遥测申请方和数据贡献提供程序。
    ///     </para>
    /// </summary>
    public static class TelemetryRegistry
    {
        private static readonly Lock Sync = new();

        private static readonly Dictionary<string, TelemetryApplicant> Applicants =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, ITelemetryContributionProvider> ContributionProviders =
            new(StringComparer.OrdinalIgnoreCase);

        private static DiagnosticsApplicantSnapshotEntry[] _diagnosticsApplicantSnapshot = [];

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers or replaces a telemetry applicant keyed case-insensitively by
        ///         <see cref="TelemetryApplicant.ApplicantId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按不区分大小写的 <see cref="TelemetryApplicant.ApplicantId" /> 注册或替换一个遥测申请方。
        ///     </para>
        /// </summary>
        /// <param name="applicant">
        ///     <para xml:lang="en">Applicant declaration to validate, normalize, and register.</para>
        ///     <para xml:lang="zh-CN">要验证、规范化并注册的遥测申请方声明。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="applicant" />, its <see cref="TelemetryApplicant.Adapter" />, its
        ///         <see cref="TelemetryApplicant.Requests" /> collection, or a request's
        ///         <see cref="TelemetryRequest.Description" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="applicant" />、其 <see cref="TelemetryApplicant.Adapter" />、
        ///         <see cref="TelemetryApplicant.Requests" /> 集合，或任一申请项的
        ///         <see cref="TelemetryRequest.Description" /> 为 <see langword="null" />。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Required identifier or display-name fields are blank, or <see cref="TelemetryApplicant.Requests" />
        ///         contains a <see langword="null" /> entry, duplicate request IDs, or a <see langword="null" />
        ///         subscription collection.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         必需的标识符或显示名称字段为空白，或 <see cref="TelemetryApplicant.Requests" /> 包含
        ///         <see langword="null" /> 条目、重复的申请项 ID 或 <see langword="null" /> 订阅集合。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         A declared request specifies <see cref="TelemetryDataCategory.None" /> or an undefined
        ///         <see cref="TelemetryDataCategory" /> value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         声明的申请项指定了 <see cref="TelemetryDataCategory.None" /> 或未定义的
        ///         <see cref="TelemetryDataCategory" /> 值。
        ///     </para>
        /// </exception>
        public static void RegisterApplicant(TelemetryApplicant applicant)
        {
            ArgumentNullException.ThrowIfNull(applicant);
            applicant = NormalizeApplicant(applicant);

            lock (Sync)
            {
                Applicants[applicant.ApplicantId] = applicant;
                RebuildDiagnosticsApplicantSnapshotNoLock();
            }

            RitsuLibFramework.Logger.Info(
                $"[Telemetry] Registered applicant '{applicant.ApplicantId}' -> {applicant.Adapter.EndpointDescription} ({applicant.Requests.Count} request(s)).");
            try
            {
                TelemetrySettingsPages.RegisterApplicantPage(applicant);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Failed to refresh settings page for applicant '{applicant.ApplicantId}': {ex.Message}");
                DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(
                    ex,
                    "telemetry_settings_page_refresh");
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers or replaces a telemetry contribution provider keyed case-insensitively by
        ///         <see cref="ITelemetryContributionProvider.ContributorModId" /> and
        ///         <see cref="ITelemetryContributionProvider.ContributionId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按不区分大小写的 <see cref="ITelemetryContributionProvider.ContributorModId" /> 与
        ///         <see cref="ITelemetryContributionProvider.ContributionId" /> 注册或替换遥测数据贡献提供程序。
        ///     </para>
        /// </summary>
        /// <param name="provider">
        ///     <para xml:lang="en">Contribution provider to validate and register.</para>
        ///     <para xml:lang="zh-CN">要验证并注册的数据贡献提供程序。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="provider" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="provider" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <see cref="ITelemetryContributionProvider.ContributorModId" /> or
        ///         <see cref="ITelemetryContributionProvider.ContributionId" /> is <see langword="null" />, empty, or
        ///         whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <see cref="ITelemetryContributionProvider.ContributorModId" /> 或
        ///         <see cref="ITelemetryContributionProvider.ContributionId" /> 为 <see langword="null" />、空字符串或
        ///         仅含空白字符。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <see cref="ITelemetryContributionProvider.Category" /> is <see cref="TelemetryDataCategory.None" /> or
        ///         undefined, or <see cref="ITelemetryContributionProvider.Visibility" /> is not a defined
        ///         <see cref="TelemetryContributionVisibility" /> value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <see cref="ITelemetryContributionProvider.Category" /> 为 <see cref="TelemetryDataCategory.None" />
        ///         或未定义值，或 <see cref="ITelemetryContributionProvider.Visibility" /> 不是已定义的
        ///         <see cref="TelemetryContributionVisibility" /> 值。
        ///     </para>
        /// </exception>
        public static void RegisterContributionProvider(ITelemetryContributionProvider provider)
        {
            ArgumentNullException.ThrowIfNull(provider);

            ArgumentException.ThrowIfNullOrWhiteSpace(provider.ContributorModId);
            ArgumentException.ThrowIfNullOrWhiteSpace(provider.ContributionId);
            ValidateCategory(provider.Category, nameof(provider));
            if (!Enum.IsDefined(provider.Visibility))
                throw new ArgumentOutOfRangeException(nameof(provider), provider.Visibility,
                    "The contribution visibility is not supported.");

            lock (Sync)
            {
                ContributionProviders[BuildContributionKey(provider.ContributorModId, provider.ContributionId)] =
                    provider;
            }

            RitsuLibFramework.Logger.Info(
                $"[Telemetry] Registered contribution '{provider.ContributorModId}/{provider.ContributionId}' ({provider.Category}, {provider.Visibility}).");
            if (provider.Visibility != TelemetryContributionVisibility.SharedToAuthorizedSubscribers)
                return;

            try
            {
                TelemetrySettingsPages.RefreshPagesIfRegistered();
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Failed to refresh settings pages after contribution '{provider.ContributorModId}/{provider.ContributionId}': {ex.Message}");
                DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(
                    ex,
                    "telemetry_settings_page_refresh");
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a snapshot of the registered telemetry applicants.</para>
        ///     <para xml:lang="zh-CN">返回已注册遥测申请方的快照。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A read-only snapshot of registered <see cref="TelemetryApplicant" /> instances ordered
        ///         case-insensitively by <see cref="TelemetryApplicant.DisplayName" /> and then
        ///         <see cref="TelemetryApplicant.ApplicantId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已注册的 <see cref="TelemetryApplicant" /> 只读快照，按不区分大小写的
        ///         <see cref="TelemetryApplicant.DisplayName" /> 及 <see cref="TelemetryApplicant.ApplicantId" /> 排序。
        ///     </para>
        /// </returns>
        public static IReadOnlyList<TelemetryApplicant> GetApplicants()
        {
            lock (Sync)
            {
                return
                [
                    .. Applicants.Values
                        .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(x => x.ApplicantId, StringComparer.OrdinalIgnoreCase),
                ];
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a snapshot of the registered contribution providers.</para>
        ///     <para xml:lang="zh-CN">返回已注册数据贡献提供程序的快照。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A read-only snapshot of registered <see cref="ITelemetryContributionProvider" /> instances ordered
        ///         case-insensitively by <see cref="ITelemetryContributionProvider.ContributorModId" /> and then
        ///         <see cref="ITelemetryContributionProvider.ContributionId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已注册的 <see cref="ITelemetryContributionProvider" /> 只读快照，按不区分大小写的
        ///         <see cref="ITelemetryContributionProvider.ContributorModId" /> 及
        ///         <see cref="ITelemetryContributionProvider.ContributionId" /> 排序。
        ///     </para>
        /// </returns>
        public static IReadOnlyList<ITelemetryContributionProvider> GetContributionProviders()
        {
            lock (Sync)
            {
                return
                [
                    .. ContributionProviders.Values
                        .OrderBy(x => x.ContributorModId, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(x => x.ContributionId, StringComparer.OrdinalIgnoreCase),
                ];
            }
        }

        internal static bool TryGetApplicant(string applicantId, out TelemetryApplicant applicant)
        {
            lock (Sync)
            {
                return Applicants.TryGetValue(applicantId, out applicant!);
            }
        }

        internal static bool TryGetRequest(
            TelemetryApplicant applicant,
            string requestId,
            out TelemetryRequest request)
        {
            request = applicant.Requests.FirstOrDefault(r =>
                string.Equals(r.RequestId, requestId, StringComparison.OrdinalIgnoreCase))!;
            return request != null;
        }

        internal static DiagnosticsApplicantSnapshotEntry[] GetDiagnosticsApplicantSnapshot()
        {
            return Volatile.Read(ref _diagnosticsApplicantSnapshot);
        }

        private static void RebuildDiagnosticsApplicantSnapshotNoLock()
        {
            var list = new List<DiagnosticsApplicantSnapshotEntry>();
            foreach (var applicant in Applicants.Values
                         .OrderBy(static x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(static x => x.ApplicantId, StringComparer.OrdinalIgnoreCase))
                if (TryGetRequest(applicant, "diagnostics", out var request) &&
                    request.Category == TelemetryDataCategory.Diagnostics)
                    list.Add(new(applicant.ApplicantId, request));

            Volatile.Write(ref _diagnosticsApplicantSnapshot, [.. list]);
        }

        internal static IReadOnlyList<ITelemetryContributionProvider> ResolveSharedContributions(
            TelemetryApplicant applicant,
            TelemetryRequest request)
        {
            var subscriptions = request.ContributionSubscriptions;
            if (subscriptions.Count == 0)
                return [];

            lock (Sync)
            {
                return
                [
                    .. ContributionProviders.Values
                        .Where(provider =>
                            provider.Visibility == TelemetryContributionVisibility.SharedToAuthorizedSubscribers)
                        .Where(provider => provider.Category == request.Category)
                        .Where(provider => SubscriptionMatches(provider, applicant, subscriptions, false))
                        .Where(provider => TelemetryConsentStore.IsSharedContributionGranted(
                            applicant.ApplicantId,
                            provider.ContributorModId,
                            provider.ContributionId)),
                ];
            }
        }

        internal static IReadOnlyList<ITelemetryContributionProvider> ResolvePrivateContributions(
            TelemetryApplicant applicant,
            TelemetryRequest request)
        {
            var subscriptions = request.ContributionSubscriptions;
            if (subscriptions.Count == 0)
                return [];

            lock (Sync)
            {
                return
                [
                    .. ContributionProviders.Values
                        .Where(provider => provider.Visibility == TelemetryContributionVisibility.PrivateToApplicant)
                        .Where(provider => provider.Category == request.Category)
                        .Where(provider => SubscriptionMatches(provider, applicant, subscriptions, true))
                        .Where(provider => IsOwnedByApplicant(provider, applicant)),
                ];
            }
        }

        internal static IReadOnlyList<ITelemetryContributionProvider> GetRequestedSharedContributions(
            TelemetryApplicant applicant)
        {
            lock (Sync)
            {
                return
                [
                    .. ContributionProviders.Values
                        .Where(provider =>
                            provider.Visibility == TelemetryContributionVisibility.SharedToAuthorizedSubscribers)
                        .Where(provider => applicant.Requests.Any(request =>
                            request.Category == provider.Category &&
                            SubscriptionMatches(provider, applicant, request.ContributionSubscriptions, false)))
                        .OrderBy(provider => provider.ContributorModId, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(provider => provider.ContributionId, StringComparer.OrdinalIgnoreCase),
                ];
            }
        }

        internal static bool HasMatchingRequest(
            TelemetryApplicant applicant,
            ITelemetryContributionProvider provider,
            Func<TelemetryRequest, bool> requestPredicate)
        {
            return applicant.Requests.Any(request =>
                request.Category == provider.Category &&
                requestPredicate(request) &&
                SubscriptionMatches(provider, applicant, request.ContributionSubscriptions, false));
        }

        internal static bool HasGrantedRequestSubscribingTo(
            TelemetryApplicant applicant,
            ITelemetryContributionProvider provider)
        {
            return HasMatchingRequest(applicant, provider, request =>
                TelemetryConsentStore.IsRequestGranted(applicant, request));
        }

        private static bool IsOwnedByApplicant(
            ITelemetryContributionProvider provider,
            TelemetryApplicant applicant)
        {
            return string.Equals(provider.ContributorModId, applicant.OwnerModId, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(provider.ContributorModId, applicant.ApplicantId, StringComparison.OrdinalIgnoreCase);
        }

        private static bool SubscriptionMatches(
            ITelemetryContributionProvider provider,
            TelemetryApplicant applicant,
            IReadOnlyList<string> subscriptions,
            bool allowUnqualifiedOwnedContribution)
        {
            foreach (var subscription in subscriptions)
            {
                var value = subscription.Trim();
                if (string.IsNullOrEmpty(value))
                    continue;

                if (allowUnqualifiedOwnedContribution &&
                    IsOwnedByApplicant(provider, applicant) &&
                    string.Equals(value, provider.ContributionId, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (string.Equals(
                        value,
                        $"{provider.ContributorModId}/{provider.ContributionId}",
                        StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(
                        value,
                        $"{provider.ContributorModId}:{provider.ContributionId}",
                        StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static string BuildContributionKey(string contributorModId, string contributionId)
        {
            return $"{contributorModId.Length}:{contributorModId}{contributionId}";
        }

        private static TelemetryApplicant NormalizeApplicant(TelemetryApplicant applicant)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(applicant.ApplicantId);
            ArgumentException.ThrowIfNullOrWhiteSpace(applicant.OwnerModId);
            ArgumentException.ThrowIfNullOrWhiteSpace(applicant.DisplayName);
            ArgumentNullException.ThrowIfNull(applicant.Adapter);
            ArgumentNullException.ThrowIfNull(applicant.Requests);

            var requests = new List<TelemetryRequest>(applicant.Requests.Count);
            var requestIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var request in applicant.Requests)
            {
                if (request == null)
                    throw new ArgumentException("Telemetry request collections cannot contain null entries.",
                        nameof(applicant));

                ArgumentException.ThrowIfNullOrWhiteSpace(request.RequestId);
                ArgumentNullException.ThrowIfNull(request.Description);
                ValidateCategory(request.Category, nameof(applicant));
                if (!requestIds.Add(request.RequestId))
                    throw new ArgumentException(
                        $"Telemetry request id '{request.RequestId}' is registered more than once for applicant '{applicant.ApplicantId}'.",
                        nameof(applicant));

                var subscriptions = request.ContributionSubscriptions ??
                                    throw new ArgumentException(
                                        $"Telemetry request '{request.RequestId}' has a null contribution subscription collection.",
                                        nameof(applicant));
                requests.Add(new()
                {
                    RequestId = request.RequestId,
                    Category = request.Category,
                    Description = request.Description,
                    DescriptionText = request.DescriptionText,
                    ContributionSubscriptions =
                    [
                        .. subscriptions
                            .Where(subscription => !string.IsNullOrWhiteSpace(subscription))
                            .Select(subscription => subscription.Trim())
                            .Distinct(StringComparer.OrdinalIgnoreCase),
                    ],
                    CaptureFilter = request.CaptureFilter,
                });
            }

            return new()
            {
                ApplicantId = applicant.ApplicantId,
                OwnerModId = applicant.OwnerModId,
                DisplayName = applicant.DisplayName,
                DisplayNameText = applicant.DisplayNameText,
                Adapter = applicant.Adapter,
                Requests = requests,
            };
        }

        private static void ValidateCategory(TelemetryDataCategory category, string paramName)
        {
            if (category == TelemetryDataCategory.None || !Enum.IsDefined(category))
                throw new ArgumentOutOfRangeException(paramName, category,
                    "A telemetry request or contribution must use one supported data category.");
        }
    }

    internal sealed record DiagnosticsApplicantSnapshotEntry(
        string ApplicantId,
        TelemetryRequest Request);
}
