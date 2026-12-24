using System.Collections.Frozen;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Telemetry
{
    internal static class TelemetryConsentStore
    {
        private static readonly Lock Sync = new();
        private static TelemetryConsentDocument? _document;
        private static FrozenSet<string> _grantedDiagnosticsApplicants = FrozenSet<string>.Empty;

        internal static TelemetryConsentDocument Snapshot()
        {
            lock (Sync)
            {
                EnsureLoaded();
                return Normalize(_document!);
            }
        }

        internal static TelemetryApplicantConsent GetApplicantConsent(string applicantId)
        {
            lock (Sync)
            {
                EnsureLoaded();
                return CloneConsent(GetOrCreate(applicantId));
            }
        }

        internal static bool IsRequestGranted(TelemetryApplicant applicant, TelemetryRequest request)
        {
            lock (Sync)
            {
                EnsureLoaded();
                var consent = GetOrCreate(applicant.ApplicantId);
                return consent.Consent == TelemetryConsentState.Granted &&
                       consent.GrantedRequests.Contains(request.RequestId);
            }
        }

        internal static bool IsDiagnosticsRequestGrantedSnapshot(string applicantId)
        {
            // ReSharper disable once InconsistentlySynchronizedField
            return !string.IsNullOrWhiteSpace(applicantId) &&
                   Volatile.Read(ref _grantedDiagnosticsApplicants).Contains(applicantId);
        }

        internal static void EnsureSnapshotLoaded()
        {
            lock (Sync)
            {
                EnsureLoaded();
            }
        }

        internal static void SetConsentDocumentForTesting(TelemetryConsentDocument? document)
        {
            lock (Sync)
            {
                _document = document == null ? null : Normalize(document);
                PublishDiagnosticsConsentSnapshotNoLock();
            }
        }

        internal static string[] GetLoadedDiagnosticsApplicantIds()
        {
            if (!Sync.TryEnter())
                return [];
            try
            {
                // ReSharper disable once InconsistentlySynchronizedField
                // Sync is held through TryEnter to keep logger callbacks nonblocking.
                return _document == null
                    ? []
                    :
                    [
                        .. _document.Applicants.Where(pair => pair.Value.Consent == TelemetryConsentState.Granted &&
                                                              pair.Value.GrantedRequests.Contains("diagnostics"))
                            .Select(pair => pair.Key),
                    ];
            }
            finally
            {
                Sync.Exit();
            }
        }

        internal static bool IsSharedContributionGranted(
            string applicantId,
            string contributorModId,
            string contributionId)
        {
            lock (Sync)
            {
                EnsureLoaded();
                var consent = GetOrCreate(applicantId);
                return consent.Consent == TelemetryConsentState.Granted &&
                       consent.SharedContributionSources.TryGetValue(contributorModId, out var ids) &&
                       ids.Contains(contributionId);
            }
        }

        public static void SetApplicantConsent(
            string applicantId,
            TelemetryConsentState state,
            IEnumerable<string>? grantedRequests = null)
        {
            lock (Sync)
            {
                EnsureLoaded();
                var previous = Normalize(_document!);
                var consent = GetOrCreate(applicantId);
                consent.Consent = state;
                consent.GrantedRequests = grantedRequests == null
                    ? []
                    : new(grantedRequests, StringComparer.OrdinalIgnoreCase);
                if (state != TelemetryConsentState.Granted)
                    consent.SharedContributionSources.Clear();
                try
                {
                    Save();
                }
                catch
                {
                    _document = previous;
                    throw;
                }

                PublishDiagnosticsConsentSnapshotNoLock();
                RitsuLibFramework.Logger.Info(
                    $"[Telemetry] Applicant consent updated: {applicantId} -> {state} ({consent.GrantedRequests.Count} granted request(s)).");
            }

            if (state != TelemetryConsentState.Granted)
            {
                TelemetryQueue.ClearApplicant(applicantId);
                return;
            }

            TelemetryQueue.PruneUnauthorized(applicantId);
            TelemetryRuntime.ReplayStartupSnapshotToApplicant(applicantId);
            TelemetryTaskRunner.Forget(
                TelemetryQueue.FlushApplicantAsync(applicantId),
                "flush_applicant_after_consent");
        }

        internal static void SetApplicantSelections(
            string applicantId,
            IEnumerable<string> grantedRequests,
            IEnumerable<(string ContributorModId, string ContributionId)> grantedSharedContributions)
        {
            var requestSet = new HashSet<string>(
                grantedRequests.Where(static id => !string.IsNullOrWhiteSpace(id)),
                StringComparer.OrdinalIgnoreCase);
            var state = requestSet.Count > 0 ? TelemetryConsentState.Granted : TelemetryConsentState.Denied;

            lock (Sync)
            {
                EnsureLoaded();
                var previous = Normalize(_document!);
                var consent = GetOrCreate(applicantId);
                consent.Consent = state;
                consent.GrantedRequests = requestSet;
                consent.SharedContributionSources.Clear();
                if (state == TelemetryConsentState.Granted)
                    foreach (var (contributorModId, contributionId) in grantedSharedContributions)
                    {
                        if (string.IsNullOrWhiteSpace(contributorModId) || string.IsNullOrWhiteSpace(contributionId))
                            continue;

                        if (!consent.SharedContributionSources.TryGetValue(contributorModId, out var ids))
                        {
                            ids = new(StringComparer.OrdinalIgnoreCase);
                            consent.SharedContributionSources[contributorModId] = ids;
                        }

                        ids.Add(contributionId);
                    }

                try
                {
                    Save();
                }
                catch
                {
                    _document = previous;
                    throw;
                }

                PublishDiagnosticsConsentSnapshotNoLock();
                RitsuLibFramework.Logger.Info(
                    $"[Telemetry] Applicant consent selections updated: {applicantId} -> {state} " +
                    $"({consent.GrantedRequests.Count} granted request(s), " +
                    $"{consent.SharedContributionSources.Values.Sum(static ids => ids.Count)} shared source(s)).");
            }

            if (state != TelemetryConsentState.Granted)
            {
                TelemetryQueue.ClearApplicant(applicantId);
                return;
            }

            TelemetryQueue.PruneUnauthorized(applicantId);
            TelemetryRuntime.ReplayStartupSnapshotToApplicant(applicantId);
            TelemetryTaskRunner.Forget(
                TelemetryQueue.FlushApplicantAsync(applicantId),
                "flush_applicant_after_selection");
        }

        internal static void SetRequestConsent(string applicantId, string requestId, bool granted)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(applicantId);
            ArgumentException.ThrowIfNullOrWhiteSpace(requestId);

            TelemetryConsentState resultingState;
            lock (Sync)
            {
                EnsureLoaded();
                var previous = Normalize(_document!);
                var consent = GetOrCreate(applicantId);

                if (granted)
                {
                    if (consent.Consent != TelemetryConsentState.Granted)
                    {
                        consent.GrantedRequests.Clear();
                        consent.SharedContributionSources.Clear();
                    }

                    consent.Consent = TelemetryConsentState.Granted;
                    consent.GrantedRequests.Add(requestId);
                }
                else
                {
                    consent.GrantedRequests.Remove(requestId);
                    if (consent.GrantedRequests.Count == 0)
                    {
                        consent.Consent = TelemetryConsentState.Denied;
                        consent.SharedContributionSources.Clear();
                    }
                }

                resultingState = consent.Consent;
                try
                {
                    Save();
                }
                catch
                {
                    _document = previous;
                    throw;
                }

                PublishDiagnosticsConsentSnapshotNoLock();
                RitsuLibFramework.Logger.Info(
                    $"[Telemetry] Request consent updated: applicant={applicantId}, request={requestId}, " +
                    $"granted={granted}, state={resultingState} ({consent.GrantedRequests.Count} granted request(s)).");
            }

            if (resultingState != TelemetryConsentState.Granted)
            {
                TelemetryQueue.ClearApplicant(applicantId);
                return;
            }

            if (!granted)
            {
                TelemetryQueue.PruneUnauthorized(applicantId);
                return;
            }

            TelemetryRuntime.ReplayStartupSnapshotToApplicant(applicantId);
            TelemetryTaskRunner.Forget(
                TelemetryQueue.FlushApplicantAsync(applicantId),
                "flush_applicant_after_request_consent");
        }

        public static void SetSharedContributionConsent(
            string applicantId,
            string contributorModId,
            string contributionId,
            bool granted)
        {
            lock (Sync)
            {
                EnsureLoaded();
                var previous = Normalize(_document!);
                var consent = GetOrCreate(applicantId);
                if (!consent.SharedContributionSources.TryGetValue(contributorModId, out var ids))
                {
                    ids = new(StringComparer.OrdinalIgnoreCase);
                    consent.SharedContributionSources[contributorModId] = ids;
                }

                if (granted)
                    ids.Add(contributionId);
                else
                    ids.Remove(contributionId);

                if (ids.Count == 0)
                    consent.SharedContributionSources.Remove(contributorModId);

                try
                {
                    Save();
                }
                catch
                {
                    _document = previous;
                    throw;
                }

                RitsuLibFramework.Logger.Info(
                    $"[Telemetry] Shared contribution consent updated: applicant={applicantId}, source={contributorModId}/{contributionId}, granted={granted}.");
            }
        }

        private static void EnsureLoaded()
        {
            if (_document != null)
                return;

            var result = FileOperations.ReadJson<TelemetryConsentDocument>(
                TelemetryPaths.ConsentPath,
                TelemetryJson.Options,
                "TelemetryConsent");
            _document = Normalize(result is { Success: true, Data: not null } ? result.Data : new());
            PublishDiagnosticsConsentSnapshotNoLock();
        }

        private static void PublishDiagnosticsConsentSnapshotNoLock()
        {
            if (_document == null)
            {
                Volatile.Write(ref _grantedDiagnosticsApplicants, FrozenSet<string>.Empty);
                return;
            }

            var granted = _document.Applicants
                .Where(static pair => pair.Value.Consent == TelemetryConsentState.Granted &&
                                      pair.Value.GrantedRequests.Contains("diagnostics"))
                .Select(static pair => pair.Key)
                .ToFrozenSet(StringComparer.OrdinalIgnoreCase);
            Volatile.Write(ref _grantedDiagnosticsApplicants, granted);
        }

        private static TelemetryApplicantConsent GetOrCreate(string applicantId)
        {
            if (_document!.Applicants.TryGetValue(applicantId, out var consent)) return consent;
            consent = new();
            _document.Applicants[applicantId] = consent;

            return consent;
        }

        private static void Save()
        {
            var result = FileOperations.WriteJson(
                TelemetryPaths.ConsentPath,
                _document,
                TelemetryJson.Options,
                "TelemetryConsent");
            if (!result.Success)
                throw new InvalidOperationException(
                    $"Failed to persist telemetry consent: {result.ErrorMessage}");
        }

        private static TelemetryConsentDocument Normalize(TelemetryConsentDocument document)
        {
            var applicants = new Dictionary<string, TelemetryApplicantConsent>(StringComparer.OrdinalIgnoreCase);
            foreach (var (applicantId, consent) in document.Applicants ?? [])
            {
                if (string.IsNullOrWhiteSpace(applicantId) || consent == null)
                    continue;

                var sharedSources =
                    new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var (contributorModId, contributionIds) in consent.SharedContributionSources ?? [])
                {
                    if (string.IsNullOrWhiteSpace(contributorModId))
                        continue;

                    sharedSources[contributorModId] = new(
                        (contributionIds ?? [])
                        .Where(id => !string.IsNullOrWhiteSpace(id)),
                        StringComparer.OrdinalIgnoreCase);
                }

                applicants[applicantId] = new()
                {
                    Consent = Enum.IsDefined(consent.Consent)
                        ? consent.Consent
                        : TelemetryConsentState.Unknown,
                    GrantedRequests = new(
                        (consent.GrantedRequests ?? [])
                        .Where(id => !string.IsNullOrWhiteSpace(id)),
                        StringComparer.OrdinalIgnoreCase),
                    SharedContributionSources = sharedSources,
                };
            }

            return new()
            {
                SchemaVersion = 1,
                Applicants = applicants,
            };
        }

        private static TelemetryApplicantConsent CloneConsent(TelemetryApplicantConsent consent)
        {
            var sharedSources =
                new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var (contributorModId, contributionIds) in consent.SharedContributionSources)
                sharedSources[contributorModId] = new(contributionIds, StringComparer.OrdinalIgnoreCase);

            return new()
            {
                Consent = consent.Consent,
                GrantedRequests = new(consent.GrantedRequests, StringComparer.OrdinalIgnoreCase),
                SharedContributionSources = sharedSources,
            };
        }
    }
}
