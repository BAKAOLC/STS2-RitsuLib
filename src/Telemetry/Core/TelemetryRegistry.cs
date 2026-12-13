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
        ///     <para xml:lang="en">Registers or replaces a telemetry applicant.</para>
        ///     <para xml:lang="zh-CN">注册或替换一个遥测申请方。</para>
        /// </summary>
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
        ///     <para xml:lang="en">Registers or replaces a telemetry contribution provider.</para>
        ///     <para xml:lang="zh-CN">注册或替换一个遥测数据贡献提供程序。</para>
        /// </summary>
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
