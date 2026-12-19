using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Networking.Checksums;

namespace STS2RitsuLib.Networking.JoinDiagnostics
{
    internal static class JoinFailureDiagnosticsService
    {
        private static readonly Lock SyncRoot = new();
        private static DateTimeOffset? _joinAttemptStartedAt;
        private static InitialGameInfoMessage? _lastInitialMessage;
        private static JoinDiagnosticsPayload? _lastHostPayload;
        private static NetChecksumManifestMismatch? _lastChecksumMismatch;

        public static void BeginJoinAttempt()
        {
            lock (SyncRoot)
            {
                _joinAttemptStartedAt = DateTimeOffset.UtcNow;
                _lastInitialMessage = null;
                _lastHostPayload = null;
                _lastChecksumMismatch = null;
            }
        }

        public static void ClearJoinAttempt()
        {
            lock (SyncRoot)
            {
                _joinAttemptStartedAt = null;
                _lastInitialMessage = null;
                _lastHostPayload = null;
                _lastChecksumMismatch = null;
            }
        }

        public static void ObserveInitialGameInfo(InitialGameInfoMessage message)
        {
            lock (SyncRoot)
            {
                _lastInitialMessage = message;
            }
        }

        public static void ObserveHostPayload(JoinDiagnosticsPayload? payload)
        {
            lock (SyncRoot)
            {
                _lastHostPayload = payload;
            }
        }

        public static void ObserveNetChecksumMismatch(NetChecksumManifestMismatch? mismatch)
        {
            lock (SyncRoot)
            {
                _lastChecksumMismatch = mismatch;
            }
        }

        public static void ClearNetChecksumMismatch()
        {
            lock (SyncRoot)
            {
                _lastChecksumMismatch = null;
            }
        }

        public static bool TryCreateReport(NetErrorInfo info, out JoinFailureDiagnosticReport report)
        {
            InitialGameInfoMessage? initialMessage;
            JoinDiagnosticsPayload? hostPayload;
            NetChecksumManifestMismatch? checksumMismatch;
            lock (SyncRoot)
            {
                var recentJoinAttempt = _joinAttemptStartedAt.HasValue
                                        && DateTimeOffset.UtcNow - _joinAttemptStartedAt.Value <
                                        TimeSpan.FromMinutes(3);
                if (!recentJoinAttempt)
                {
                    report = null!;
                    return false;
                }

                initialMessage = _lastInitialMessage;
                hostPayload = _lastHostPayload;
                checksumMismatch = _lastChecksumMismatch;
                _joinAttemptStartedAt = null;
                _lastChecksumMismatch = null;
            }

            report = BuildReport(info, initialMessage, hostPayload, checksumMismatch);
            return true;
        }

        private static JoinFailureDiagnosticReport BuildReport(
            NetErrorInfo info,
            InitialGameInfoMessage? initialMessage,
            JoinDiagnosticsPayload? hostPayload,
            NetChecksumManifestMismatch? checksumMismatch)
        {
            var local = JoinDiagnosticsPayloadCodec.CreateLocalSnapshot();
            var hostVersionInfo = CreateHostVersionSnapshot(info);
            var host = initialMessage.HasValue || hostVersionInfo != null
                ? JoinDiagnosticsPayloadCodec.CreateHostSnapshot(
                    initialMessage,
                    hostPayload,
                    hostVersionInfo)
                : null;
            var issues = new List<JoinFailureIssue>();
            var reason = info.GetReason();

            if (host == null && checksumMismatch == null)
            {
                issues.Add(new(
                    JoinFailureIssueKind.Transport,
                    T("issue.transport.title", "No game-info handshake"),
                    F("issue.transport.body",
                        "The connection failed before the host sent game-info data. Network reason: {0}.",
                        LocalizeReason(reason)),
                    []));
            }
            else if (initialMessage?.connectionFailureReason is { } hostReason)
            {
                issues.Add(new(
                    JoinFailureIssueKind.HostRejected,
                    T("issue.hostRejected.title", "Host rejected the join"),
                    F("issue.hostRejected.body", "The host explicitly rejected the join request: {0}.",
                        LocalizeConnectionReason(hostReason)),
                    []));
            }
            else
            {
                if (host != null)
                {
                    var modelDbMismatch = host.ModelDbHash != local.ModelDbHash;
                    var modelDbHashModeMismatch =
                        host.ModelDbHashUsesDeterministicCache != local.ModelDbHashUsesDeterministicCache;
                    var deterministicModelDbHash =
                        host.ModelDbHashUsesDeterministicCache && local.ModelDbHashUsesDeterministicCache;
                    AddModIssues(issues, host, local, modelDbMismatch && deterministicModelDbHash,
                        deterministicModelDbHash);
                    AddVersionIssue(issues, host, local);
                    if (!modelDbMismatch && modelDbHashModeMismatch)
                        AddModelDbHashModeIssue(issues, host, local);
                    AddModelDbIssue(issues, host, local, deterministicModelDbHash, modelDbHashModeMismatch,
                        IsOnlyVisibleModelDbHashDifferent(issues, host, local));
                }

                if (checksumMismatch != null)
                    AddNetChecksumMismatchIssue(issues, checksumMismatch);
            }

            if (issues.Count == 0)
                issues.Add(new(
                    JoinFailureIssueKind.Network,
                    T("issue.network.title", "Network failure"),
                    F("issue.network.body", "The join failed with network reason: {0}.", LocalizeReason(reason)),
                    []));

            var summary = issues[0].Description;
            var suggestedSolutions = BuildSuggestedSolutions(host, local, issues, hostPayload);
            return new(
                T("panel.title", "Join Failure Details"),
                summary,
                issues,
                suggestedSolutions,
                host,
                local,
                LocalizeReason(reason),
                info.GetErrorString().Trim());
        }

        private static JoinHostVersionSnapshot? CreateHostVersionSnapshot(NetErrorInfo info)
        {
#if STS2_AT_LEAST_0_111_0
            if (info.ConnectionExtraInfo?.remoteInfo is not { } remote)
                return null;

            return new(
                remote.version,
                remote.idDatabaseHash,
                remote.gameplayAffectingMods,
                remote.otherMods);
#else
            return null;
#endif
        }

        private static void AddModelDbHashModeIssue(
            ICollection<JoinFailureIssue> issues,
            JoinPeerSnapshot host,
            JoinPeerSnapshot local)
        {
            if (host.ModelDbHashUsesDeterministicCache == local.ModelDbHashUsesDeterministicCache)
                return;

            issues.Add(new(
                JoinFailureIssueKind.ModelDbHashMode,
                T("issue.modelDbHashMode.title", "ModelDb hashing mode differs"),
                T("issue.modelDbHashMode.body",
                    "One side reports stable ModelDb sorting, but the other side does not. The other side may have this setting disabled, may be missing the capability, or may be using an older RitsuLib version."),
                [
                    new(T("row.modelDbHashMode", "ModelDb hash mode"),
                        FormatModelDbHashMode(host.ModelDbHashUsesDeterministicCache),
                        FormatModelDbHashMode(local.ModelDbHashUsesDeterministicCache)),
                    new(T("row.modelDbHash", "ModelDb hash"), host.ModelDbHash.ToString(),
                        local.ModelDbHash.ToString()),
                    .. BuildModelDbHashModeDetailRows(host, local),
                    .. BuildSavedPropertyNetIdSortRows(host, local),
                ]));
        }

        private static void AddVersionIssue(
            ICollection<JoinFailureIssue> issues,
            JoinPeerSnapshot host,
            JoinPeerSnapshot local)
        {
            if (string.Equals(host.GameVersion, local.GameVersion, StringComparison.Ordinal))
                return;

            issues.Add(new(
                JoinFailureIssueKind.GameVersion,
                T("issue.version.title", "Game version mismatch"),
                T("issue.version.body", "The host and local game versions are different."),
                [new(T("row.gameVersion", "Game version"), host.GameVersion, local.GameVersion)]));
        }

        private static void AddModIssues(
            ICollection<JoinFailureIssue> issues,
            JoinPeerSnapshot host,
            JoinPeerSnapshot local,
            bool suppressOrderIssueForModelDbMismatch,
            bool deterministicModelDbHash)
        {
            if (host.HasProcessedContentMods &&
                local.HasProcessedContentMods &&
                (host.ContentMods.Count > 0 || local.ContentMods.Count > 0))
            {
                AddContentModIssues(
                    issues,
                    host.ContentMods,
                    local.ContentMods,
                    suppressOrderIssueForModelDbMismatch,
                    deterministicModelDbHash);
                return;
            }

            AddGameplayModIssues(
                issues,
                host.GameplayMods,
                local.GameplayMods,
                suppressOrderIssueForModelDbMismatch,
                deterministicModelDbHash);
        }

        private static void AddGameplayModIssues(
            ICollection<JoinFailureIssue> issues,
            IReadOnlyList<JoinDiagnosticsModEntry> hostMods,
            IReadOnlyList<JoinDiagnosticsModEntry> localMods,
            bool suppressOrderIssueForModelDbMismatch,
            bool deterministicModelDbHash)
        {
            var hostKeys = hostMods.Select(m => m.Key).ToHashSet(StringComparer.Ordinal);
            var localKeys = localMods.Select(m => m.Key).ToHashSet(StringComparer.Ordinal);
            var missingOnLocal = hostMods.Where(m => !localKeys.Contains(m.Key)).ToList();
            var missingOnHost = localMods.Where(m => !hostKeys.Contains(m.Key)).ToList();
            var versionRows = ExtractVersionRows(missingOnLocal, missingOnHost);

            if (missingOnLocal.Count > 0 || missingOnHost.Count > 0 || versionRows.Count > 0)
            {
                var rows = new List<JoinFailureDetailRow>();
                rows.AddRange(versionRows);
                rows.AddRange(missingOnLocal.Select(m => new JoinFailureDetailRow(
                    FormatModLabel(m),
                    FormatModValue(m),
                    T("value.missing", "Missing"))));
                rows.AddRange(missingOnHost.Select(m => new JoinFailureDetailRow(
                    FormatModLabel(m),
                    T("value.missing", "Missing"),
                    FormatModValue(m))));

                issues.Add(new(
                    JoinFailureIssueKind.ModSet,
                    T("issue.modSet.title", "Gameplay mod mismatch"),
                    T("issue.modSet.body", "The host and local gameplay mod lists are not the same."),
                    LimitRows(rows)));
                return;
            }

            if (hostMods.Count != localMods.Count ||
                hostMods.Select(m => m.Key).SequenceEqual(localMods.Select(m => m.Key),
                    StringComparer.Ordinal))
                return;

            if (suppressOrderIssueForModelDbMismatch)
                return;

            var firstDifferentIndex = -1;
            var differentPositions = 0;
            for (var i = 0; i < hostMods.Count; i++)
            {
                if (string.Equals(hostMods[i].Key, localMods[i].Key, StringComparison.Ordinal))
                    continue;

                if (firstDifferentIndex < 0)
                    firstDifferentIndex = i;
                differentPositions++;
            }

            issues.Add(new(
                JoinFailureIssueKind.ModOrder,
                T("issue.modOrder.title", "Gameplay mod order differs"),
                GetModOrderBody(deterministicModelDbHash),
                [
                    new(T("row.orderMismatchCount", "Different positions"), differentPositions.ToString(),
                        differentPositions.ToString()),
                    new(F("row.firstDifferentPosition", "First different position: {0}", firstDifferentIndex + 1),
                        FormatModValue(hostMods[firstDifferentIndex]),
                        FormatModValue(localMods[firstDifferentIndex])),
                ]));
        }

        private static void AddContentModIssues(
            ICollection<JoinFailureIssue> issues,
            IReadOnlyList<ContentModInventoryEntry> hostMods,
            IReadOnlyList<ContentModInventoryEntry> localMods,
            bool suppressOrderIssueForModelDbMismatch,
            bool deterministicModelDbHash)
        {
            var hostByKey = BuildContentModIdentityMap(hostMods);
            var localByKey = BuildContentModIdentityMap(localMods);
            var missingOnLocal = hostMods.Where(m => !localByKey.ContainsKey(ContentModIdentityKey(m))).ToList();
            var missingOnHost = localMods.Where(m => !hostByKey.ContainsKey(ContentModIdentityKey(m))).ToList();
            var versionRows = ExtractContentVersionRows(missingOnLocal, missingOnHost);

            if (missingOnLocal.Count > 0 || missingOnHost.Count > 0 || versionRows.Count > 0)
            {
                var rows = new List<JoinFailureDetailRow>();
                rows.AddRange(versionRows);
                rows.AddRange(missingOnLocal.Select(m => new JoinFailureDetailRow(
                    FormatContentModLabel(m),
                    FormatContentModValue(m),
                    T("value.missing", "Missing"))));
                rows.AddRange(missingOnHost.Select(m => new JoinFailureDetailRow(
                    FormatContentModLabel(m),
                    T("value.missing", "Missing"),
                    FormatContentModValue(m))));

                issues.Add(new(
                    JoinFailureIssueKind.ModSet,
                    T("issue.modSet.title", "Gameplay mod mismatch"),
                    T("issue.modSet.body", "The host and local gameplay mod lists are not the same."),
                    LimitRows(rows)));
                return;
            }

            if (hostMods.Count != localMods.Count ||
                hostMods.Select(ContentModIdentityKey)
                    .SequenceEqual(localMods.Select(ContentModIdentityKey), StringComparer.Ordinal))
                return;

            if (suppressOrderIssueForModelDbMismatch)
                return;

            var firstDifferentIndex = -1;
            var differentPositions = 0;
            for (var i = 0; i < hostMods.Count; i++)
            {
                if (string.Equals(
                        ContentModIdentityKey(hostMods[i]),
                        ContentModIdentityKey(localMods[i]),
                        StringComparison.Ordinal))
                    continue;

                if (firstDifferentIndex < 0)
                    firstDifferentIndex = i;
                differentPositions++;
            }

            issues.Add(new(
                JoinFailureIssueKind.ModOrder,
                T("issue.modOrder.title", "Gameplay mod order differs"),
                GetModOrderBody(deterministicModelDbHash),
                [
                    new(T("row.orderMismatchCount", "Different positions"), differentPositions.ToString(),
                        differentPositions.ToString()),
                    new(F("row.firstDifferentPosition", "First different position: {0}", firstDifferentIndex + 1),
                        FormatContentModValue(hostMods[firstDifferentIndex]),
                        FormatContentModValue(localMods[firstDifferentIndex])),
                ]));
        }

        private static void AddModelDbIssue(
            ICollection<JoinFailureIssue> issues,
            JoinPeerSnapshot host,
            JoinPeerSnapshot local,
            bool deterministicModelDbHash,
            bool modelDbHashModeMismatch,
            bool onlyVisibleModelDbHashDifferent)
        {
            if (host.ModelDbHash == local.ModelDbHash)
                return;

            issues.Add(new(
                JoinFailureIssueKind.ModelDb,
                GetModelDbMismatchTitle(onlyVisibleModelDbHashDifferent),
                GetModelDbMismatchBody(deterministicModelDbHash, modelDbHashModeMismatch,
                    onlyVisibleModelDbHashDifferent),
                [
                    new(T("row.modelDbHash", "ModelDb hash"), host.ModelDbHash.ToString(),
                        local.ModelDbHash.ToString()),
                    new(T("row.modelDbHashMode", "ModelDb hash mode"),
                        FormatModelDbHashMode(host.ModelDbHashUsesDeterministicCache),
                        FormatModelDbHashMode(local.ModelDbHashUsesDeterministicCache)),
                    .. BuildModelDbHashModeDetailRows(host, local),
                    .. BuildSavedPropertyNetIdSortRows(host, local),
                ]));
        }

        private static void AddNetChecksumMismatchIssue(
            ICollection<JoinFailureIssue> issues,
            NetChecksumManifestMismatch mismatch)
        {
            var rows = new List<JoinFailureDetailRow>();
            var missingLabel = T("value.missing", "Missing");
            var noneLabel = T("value.netChecksum.none", "None / unsupported");

            switch (mismatch.Kind)
            {
                case NetChecksumManifestMismatchKind.ProtocolMismatch:
                    rows.Add(new(
                        T("row.netChecksum.protocol", "Checksum protocol"),
                        mismatch.HostProtocolVersion?.ToString() ?? missingLabel,
                        RitsuLibNetChecksums.ProtocolVersion.ToString()));
                    break;
                case NetChecksumManifestMismatchKind.InvalidHostPayload
                    when !string.IsNullOrWhiteSpace(mismatch.Detail):
                    rows.Add(new(
                        T("row.netChecksum.detail", "Checksum detail"),
                        mismatch.Detail,
                        FormatManifestSummary(mismatch.LocalManifest, noneLabel)));
                    break;
                case NetChecksumManifestMismatchKind.LocalCapabilityDegraded
                    when !string.IsNullOrWhiteSpace(mismatch.Detail):
                    rows.Add(new(
                        T("row.netChecksum.detail", "Checksum detail"),
                        FormatManifestSummary(mismatch.HostManifest, noneLabel),
                        mismatch.Detail));
                    break;
            }

            var hostEntries = mismatch.HostManifest?.Contributions ?? [];
            var localEntries = mismatch.LocalManifest?.Contributions ?? [];
            if (hostEntries.Count > 0 || localEntries.Count > 0)
            {
                var hostByKey = hostEntries.ToDictionary(
                    static e => $"{e.ModId}/{e.ContributionId}",
                    StringComparer.Ordinal);
                var localByKey = localEntries.ToDictionary(
                    static e => $"{e.ModId}/{e.ContributionId}",
                    StringComparer.Ordinal);

                foreach (var key in hostByKey.Keys.Union(localByKey.Keys, StringComparer.Ordinal)
                             .OrderBy(static k => k, StringComparer.Ordinal))
                {
                    var hasHost = hostByKey.TryGetValue(key, out var hostEntry);
                    var hasLocal = localByKey.TryGetValue(key, out var localEntry);
                    if (hasHost && hasLocal && hostEntry!.SchemaVersion == localEntry!.SchemaVersion)
                        continue;

                    rows.Add(new(
                        key,
                        hasHost ? $"v{hostEntry!.SchemaVersion}" : missingLabel,
                        hasLocal ? $"v{localEntry!.SchemaVersion}" : missingLabel));
                }
            }

            if (rows.Count == 0)
                rows.Add(new(
                    T("row.netChecksum.manifest", "Custom checksums"),
                    FormatManifestSummary(mismatch.HostManifest, noneLabel),
                    FormatManifestSummary(mismatch.LocalManifest, noneLabel)));

            var (title, body) = mismatch.Kind switch
            {
                NetChecksumManifestMismatchKind.HostUnsupported => (
                    T("issue.netChecksumMismatch.title", "Custom checksum mismatch"),
                    T("issue.netChecksumMismatch.body.hostUnsupported",
                        "Local gameplay mods registered custom multiplayer checksums, but the host did not advertise matching RitsuLib checksum support. Install matching mod and RitsuLib versions on both sides.")),
                NetChecksumManifestMismatchKind.LocalUnsupported => (
                    T("issue.netChecksumMismatch.title", "Custom checksum mismatch"),
                    T("issue.netChecksumMismatch.body.localUnsupported",
                        "The host requires custom multiplayer checksum contributions that are not active locally. Install matching gameplay mods and RitsuLib versions on both sides.")),
                NetChecksumManifestMismatchKind.ProtocolMismatch => (
                    T("issue.netChecksumMismatch.title", "Custom checksum protocol mismatch"),
                    T("issue.netChecksumMismatch.body.protocolMismatch",
                        "The host and local game use incompatible RitsuLib custom checksum protocol versions. Update RitsuLib on both sides.")),
                NetChecksumManifestMismatchKind.InvalidHostPayload => (
                    T("issue.netChecksumMismatch.title", "Invalid host checksum manifest"),
                    T("issue.netChecksumMismatch.body.invalidHost",
                        "The host sent an invalid or corrupted custom checksum manifest.")),
                NetChecksumManifestMismatchKind.LocalCapabilityDegraded => (
                    T("issue.netChecksumMismatch.title", "Custom checksum support degraded"),
                    T("issue.netChecksumMismatch.body.degraded",
                        "Local custom checksum negotiation capability is degraded, so joining was blocked to prevent mid-combat desync.")),
                _ => (
                    T("issue.netChecksumMismatch.title", "Custom checksum mismatch"),
                    T("issue.netChecksumMismatch.body.diff",
                        "The host and local custom multiplayer checksum contribution sets or schema versions do not match. Make sure both sides use identical gameplay mod versions.")),
            };

            issues.Add(new(
                JoinFailureIssueKind.NetChecksumMismatch,
                title,
                body,
                LimitRows(rows)));
        }

        private static string FormatManifestSummary(NetChecksumManifest? manifest, string noneLabel)
        {
            return manifest == null || manifest.IsEmpty
                ? noneLabel
                : F("value.netChecksum.count", "{0} contribution(s) (0x{1})",
                    manifest.Contributions.Count,
                    manifest.ManifestDigest.ToString("x16"));
        }

        private static bool IsOnlyVisibleModelDbHashDifferent(
            IReadOnlyCollection<JoinFailureIssue> issues,
            JoinPeerSnapshot host,
            JoinPeerSnapshot local)
        {
            return issues.Count == 0 &&
                   host.ModelDbHash != local.ModelDbHash &&
                   host.ModelDbHashUsesDeterministicCache == local.ModelDbHashUsesDeterministicCache &&
                   host.SavedPropertyNetIdUsesDeterministicSort == local.SavedPropertyNetIdUsesDeterministicSort &&
                   string.Equals(
                       NormalizeVisibleModeDetail(host.ModelDbHashModeDetail),
                       NormalizeVisibleModeDetail(local.ModelDbHashModeDetail),
                       StringComparison.Ordinal);
        }

        private static string GetModOrderBody(bool deterministicModelDbHash)
        {
            return deterministicModelDbHash
                ? T("issue.modOrder.body.deterministic",
                    "Both sides have the same gameplay mods, but their load order is different. ModelDb hash is based on deterministic final content on both sides, so order alone should not change it.")
                : T("issue.modOrder.body.existing",
                    "Both sides have the same gameplay mods, but their load order is different. Deterministic final-content hashing is not active on at least one side, so load order can still affect diagnostics through the existing initialization path.");
        }

        private static string GetModelDbMismatchTitle(bool onlyVisibleModelDbHashDifferent)
        {
            return onlyVisibleModelDbHashDifferent
                ? T("issue.modelDbHashOnly.title", "Only ModelDb hash differs")
                : T("issue.modelDb.title", "ModelDb hash mismatch");
        }

        private static string GetModelDbMismatchBody(
            bool deterministicModelDbHash,
            bool modelDbHashModeMismatch,
            bool onlyVisibleModelDbHashDifferent)
        {
            if (onlyVisibleModelDbHashDifferent)
                return T("issue.modelDbHashOnly.body",
                    "The visible game version, mod list, load order, and hash modes match, but the ModelDb hash is different. This suggests a non-content mod may have registered a model it should not add, or another mod may have changed the ModelDb hash calculation or result.");

            if (modelDbHashModeMismatch)
                return T("issue.modelDb.body.modeMismatch",
                    "The gameplay model database is different between host and local, and only one side reports stable ModelDb sorting. Enable the same ModelDb deterministic sorting setting and use a RitsuLib version that supports reporting this mode on both sides.");

            return deterministicModelDbHash
                ? T("issue.modelDb.body.deterministic",
                    "The gameplay model database is different between host and local even though both sides use deterministic ModelDb hashing. If mod lists match, check runtime model registration, direct ModelDb patches, or different local mod files.")
                : T("issue.modelDb.body.existing",
                    "The gameplay model database is different between host and local. Deterministic final-content hashing is not active on at least one side, so also compare mod load order and any library, patch, or runtime registration differences.");
        }

        private static string NormalizeVisibleModeDetail(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? "" : value.Trim();
        }

        private static string FormatModelDbHashMode(bool deterministic)
        {
            return deterministic
                ? T("value.modelDbHashMode.deterministic", "Stable sorting")
                : T("value.modelDbHashMode.notReported", "Stable sorting not reported");
        }

        private static string FormatSortMode(bool deterministic)
        {
            return deterministic
                ? T("value.sortMode.deterministic", "Stable sorting")
                : T("value.sortMode.existing", "Existing order");
        }

        private static string FormatModelDbHashModeDetail(JoinPeerSnapshot snapshot)
        {
            return string.IsNullOrWhiteSpace(snapshot.ModelDbHashModeDetail)
                ? FormatModelDbHashMode(snapshot.ModelDbHashUsesDeterministicCache)
                : snapshot.ModelDbHashModeDetail.Trim();
        }

        private static IReadOnlyList<JoinFailureDetailRow> BuildModelDbHashModeDetailRows(
            JoinPeerSnapshot host,
            JoinPeerSnapshot local)
        {
            var hostDetail = GetAdditionalModelDbHashModeDetail(host);
            var localDetail = GetAdditionalModelDbHashModeDetail(local);
            return hostDetail == null && localDetail == null
                ? []
                :
                [
                    new(T("row.modelDbHashModeDetail", "ModelDb hash mode detail"),
                        hostDetail ?? T("value.none", "None"),
                        localDetail ?? T("value.none", "None")),
                ];
        }

        private static string? GetAdditionalModelDbHashModeDetail(JoinPeerSnapshot snapshot)
        {
            var detail = snapshot.ModelDbHashModeDetail?.Trim();
            if (string.IsNullOrWhiteSpace(detail) ||
                string.Equals(detail, FormatModelDbHashMode(snapshot.ModelDbHashUsesDeterministicCache),
                    StringComparison.Ordinal))
                return null;

            return detail;
        }

        private static IReadOnlyList<JoinFailureDetailRow> BuildSavedPropertyNetIdSortRows(
            JoinPeerSnapshot host,
            JoinPeerSnapshot local)
        {
            if (!host.SavedPropertyNetIdUsesDeterministicSort.HasValue &&
                !local.SavedPropertyNetIdUsesDeterministicSort.HasValue)
                return [];

            return
            [
                new(T("row.savedPropertyNetIdSortMode", "SavedProperty net-id sort"),
                    FormatOptionalSortMode(host.SavedPropertyNetIdUsesDeterministicSort),
                    FormatOptionalSortMode(local.SavedPropertyNetIdUsesDeterministicSort)),
            ];
        }

        private static string FormatOptionalSortMode(bool? deterministic)
        {
            return deterministic.HasValue
                ? FormatSortMode(deterministic.Value)
                : T("value.sortMode.notReported", "Not reported");
        }

        private static List<JoinFailureDetailRow> ExtractVersionRows(
            List<JoinDiagnosticsModEntry> missingOnLocal,
            List<JoinDiagnosticsModEntry> missingOnHost)
        {
            var rows = new List<JoinFailureDetailRow>();
            for (var i = missingOnLocal.Count - 1; i >= 0; i--)
            {
                var hostMod = missingOnLocal[i];
                var localIndex = missingOnHost.FindIndex(m => !string.IsNullOrEmpty(m.Id) &&
                                                              string.Equals(m.Id, hostMod.Id,
                                                                  StringComparison.Ordinal));
                if (localIndex < 0)
                    continue;

                var localMod = missingOnHost[localIndex];
                rows.Add(new(
                    FormatModLabel(hostMod),
                    FormatModValue(hostMod),
                    FormatModValue(localMod)));
                missingOnLocal.RemoveAt(i);
                missingOnHost.RemoveAt(localIndex);
            }

            return rows;
        }

        private static List<JoinFailureDetailRow> ExtractContentVersionRows(
            List<ContentModInventoryEntry> missingOnLocal,
            List<ContentModInventoryEntry> missingOnHost)
        {
            var rows = new List<JoinFailureDetailRow>();
            for (var i = missingOnLocal.Count - 1; i >= 0; i--)
            {
                var hostMod = missingOnLocal[i];
                var localIndex = missingOnHost.FindIndex(m =>
                    !string.IsNullOrEmpty(m.Id) &&
                    string.Equals(m.Id, hostMod.Id, StringComparison.Ordinal) &&
                    string.Equals(m.Id, hostMod.Id, StringComparison.Ordinal));
                if (localIndex < 0)
                    continue;

                var localMod = missingOnHost[localIndex];
                rows.Add(new(
                    FormatContentModLabel(hostMod),
                    FormatContentModValue(hostMod),
                    FormatContentModValue(localMod)));
                missingOnLocal.RemoveAt(i);
                missingOnHost.RemoveAt(localIndex);
            }

            return rows;
        }

        private static IReadOnlyList<JoinFailureDetailRow> LimitRows(IReadOnlyList<JoinFailureDetailRow> rows)
        {
            const int maxRows = 24;
            if (rows.Count <= maxRows)
                return rows;

            var limited = rows.Take(maxRows).ToList();
            limited.Add(new(
                F("row.more", "{0} more", rows.Count - maxRows),
                T("value.omitted", "Omitted"),
                T("value.omitted", "Omitted")));
            return limited;
        }

        private static string FormatModLabel(JoinDiagnosticsModEntry mod)
        {
            if (!string.IsNullOrWhiteSpace(mod.Name) &&
                !string.Equals(mod.Name, mod.Id, StringComparison.Ordinal))
                return mod.Name + " (" + mod.Id + ")";

            return string.IsNullOrWhiteSpace(mod.Id) ? mod.Key : mod.Id;
        }

        private static string FormatModValue(JoinDiagnosticsModEntry mod)
        {
            var version = string.IsNullOrWhiteSpace(mod.Version)
                ? T("value.noVersion", "No version")
                : mod.Version;
            var id = string.IsNullOrWhiteSpace(mod.Id) ? mod.Key : mod.Id;
            var workshop = mod.WorkshopItemId.HasValue ? "  workshop=" + mod.WorkshopItemId.Value : "";
            return "#" + (mod.Index + 1) + "  " + id + "  version=" + version + workshop;
        }

        private static string FormatContentModLabel(ContentModInventoryEntry mod)
        {
            if (!string.IsNullOrWhiteSpace(mod.Name) &&
                !string.Equals(mod.Name, mod.Id, StringComparison.Ordinal))
                return mod.Name + " (" + mod.Id + ")";

            return string.IsNullOrWhiteSpace(mod.Id) ? ContentModIdentityKey(mod) : mod.Id;
        }

        private static string FormatContentModValue(ContentModInventoryEntry mod)
        {
            var version = string.IsNullOrWhiteSpace(mod.Version)
                ? T("value.noVersion", "No version")
                : mod.Version;
            var source = string.IsNullOrWhiteSpace(mod.Source) ? "" : "  source=" + mod.Source;
            var workshop = mod.WorkshopItemId.HasValue ? "  workshop=" + mod.WorkshopItemId.Value : "";
            return "#" + (mod.Index + 1) + "  " + mod.Id + "  version=" + version + source + workshop;
        }

        private static IReadOnlyDictionary<string, ContentModInventoryEntry> BuildContentModIdentityMap(
            IEnumerable<ContentModInventoryEntry> mods)
        {
            return mods
                .GroupBy(ContentModIdentityKey, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        }

        private static string ContentModIdentityKey(ContentModInventoryEntry mod)
        {
            return mod.Id + "\0" + mod.Version;
        }

        private static IReadOnlyList<JoinFailureSuggestedSolution> BuildSuggestedSolutions(
            JoinPeerSnapshot? host,
            JoinPeerSnapshot local,
            IReadOnlyList<JoinFailureIssue> issues,
            JoinDiagnosticsPayload? hostPayload)
        {
            var result = new List<JoinFailureSuggestedSolution>();
            AddMissingWorkshopModSolutions(result, host, local, hostPayload);

            if (!IsOrderOnlyModelDbMismatch(host, local, issues, hostPayload)) return result;
            result.Add(new(
                T("solution.sortMods.title", "Sort mod load order"),
                T("solution.sortMods.description",
                    "Open content mod load order sorting. This rewrites the saved relevant mod order; restart the game before joining again."),
                T("solution.sortMods.button", "Open mod order sort"),
                JoinFailureSuggestedSolutionAction.OpenSettings,
                Const.ModId,
                "content-mod-load-order",
                "content_mod_load_order_actions",
                "content_mod_load_order_sort"));
            result.Add(new(
                T("solution.sortModelDb.title", "Sort ModelDb for this session"),
                T("solution.sortModelDb.description",
                    "Open manual ModelDb deterministic sorting. This only rebuilds the current session's ModelDb network cache and does not persist after restart."),
                T("solution.sortModelDb.button", "Open ModelDb sort"),
                JoinFailureSuggestedSolutionAction.OpenSettings,
                Const.ModId,
                "core",
                "core",
                "modeldb_deterministic_sort_now"));

            return result;
        }

        private static void AddMissingWorkshopModSolutions(
            ICollection<JoinFailureSuggestedSolution> result,
            JoinPeerSnapshot? host,
            JoinPeerSnapshot local,
            JoinDiagnosticsPayload? hostPayload)
        {
            if (hostPayload == null || host == null)
                return;

            var addedWorkshopItemIds = new HashSet<ulong>();
            if (host.HasProcessedContentMods && local.HasProcessedContentMods)
            {
                var localByKey = BuildContentModIdentityMap(local.ContentMods);
                foreach (var mod in host.ContentMods)
                {
                    if (localByKey.ContainsKey(ContentModIdentityKey(mod)) ||
                        mod.WorkshopItemId is not { } workshopItemId ||
                        !addedWorkshopItemIds.Add(workshopItemId))
                        continue;

                    result.Add(BuildWorkshopSubscribeSolution(
                        workshopItemId,
                        FormatContentModLabel(mod),
                        FormatWorkshopSubscribeModIdentity(mod)));
                }

                return;
            }

            var localGameplayKeys = local.GameplayMods.Select(m => m.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var mod in host.GameplayMods)
            {
                if (localGameplayKeys.Contains(mod.Key) ||
                    mod.WorkshopItemId is not { } workshopItemId ||
                    !addedWorkshopItemIds.Add(workshopItemId))
                    continue;

                result.Add(BuildWorkshopSubscribeSolution(
                    workshopItemId,
                    FormatModLabel(mod),
                    FormatWorkshopSubscribeModIdentity(mod)));
            }
        }

        private static JoinFailureSuggestedSolution BuildWorkshopSubscribeSolution(
            ulong workshopItemId,
            string modLabel,
            string modIdentity)
        {
            return new(
                F("solution.subscribeWorkshopMod.title", "Subscribe missing Workshop mod: {0}", modLabel),
                F("solution.subscribeWorkshopMod.description",
                    "The host has {0} from Steam Workshop item {1}, but local does not. Ask Steam to subscribe, then wait for the download and restart before joining again.",
                    modIdentity,
                    workshopItemId),
                T("solution.subscribeWorkshopMod.button", "Subscribe"),
                JoinFailureSuggestedSolutionAction.SubscribeWorkshopItem,
                WorkshopItemId: workshopItemId);
        }

        private static string FormatWorkshopSubscribeModIdentity(JoinDiagnosticsModEntry mod)
        {
            return F(
                "solution.subscribeWorkshopMod.modIdentity",
                "{0}, version={1}",
                FormatModLabel(mod),
                FormatVersionForDisplay(mod.Version));
        }

        private static string FormatWorkshopSubscribeModIdentity(ContentModInventoryEntry mod)
        {
            return F(
                "solution.subscribeWorkshopMod.modIdentity",
                "{0}, version={1}",
                FormatContentModLabel(mod),
                FormatVersionForDisplay(mod.Version));
        }

        private static string FormatVersionForDisplay(string? version)
        {
            return string.IsNullOrWhiteSpace(version)
                ? T("value.noVersion", "No version")
                : version;
        }

        private static bool IsOrderOnlyModelDbMismatch(
            JoinPeerSnapshot? host,
            JoinPeerSnapshot local,
            IReadOnlyList<JoinFailureIssue> issues,
            JoinDiagnosticsPayload? hostPayload)
        {
            if (hostPayload == null ||
                host == null ||
                host.ModelDbHash == local.ModelDbHash ||
                host.ModelDbHashUsesDeterministicCache ||
                local.ModelDbHashUsesDeterministicCache)
                return false;

            return issues.Count == 2 &&
                   issues.Any(static issue => issue.Kind == JoinFailureIssueKind.ModOrder) &&
                   issues.Any(static issue => issue.Kind == JoinFailureIssueKind.ModelDb);
        }

        private static string LocalizeReason(NetError reason)
        {
            return T("reason." + reason, reason.ToString());
        }

        private static string LocalizeConnectionReason(ConnectionFailureReason reason)
        {
            return T("connection." + reason, reason.ToString());
        }

        private static string T(string key, string fallback)
        {
            return JoinFailureDiagnosticsLocalization.Get(key, fallback);
        }

        private static string F(string key, string fallback, params object?[] args)
        {
            return JoinFailureDiagnosticsLocalization.Format(key, fallback, args);
        }
    }
}
