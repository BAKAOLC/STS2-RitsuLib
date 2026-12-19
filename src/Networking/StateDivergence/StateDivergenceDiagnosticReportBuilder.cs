using System.Collections;
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.Rngs;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game.Checksums;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Networking.Checksums;
#if STS2_AT_LEAST_0_109_0
using MegaCrit.Sts2.Core.Saves;
#endif

namespace STS2RitsuLib.Networking.StateDivergence
{
    internal static class StateDivergenceDiagnosticReportBuilder
    {
        private const int MaxNestedSavedCardDepth = 3;
        private const string MinionLibComponentBlobPropertyName = "MinionLibComponentStateBlob";

        public static StateDivergenceDiagnosticReport Build(
            StateDivergenceTrackedState local,
            StateDivergenceMessage remoteMessage,
            ulong remotePeerId,
            string role)
        {
            var localSupplement = StateDivergenceSupplementPayloadCodec.CreateLocalSnapshot(local.Checksum);
            var hasRemoteSupplement =
                StateDivergenceSupplementStore.TryTake(remoteMessage.senderChecksum, out var remoteSupplement);
            return Build(local, remoteMessage, remotePeerId, role, localSupplement,
                hasRemoteSupplement ? remoteSupplement : null);
        }

        public static StateDivergenceDiagnosticReport Build(
            StateDivergenceTrackedState local,
            StateDivergenceMessage remoteMessage,
            ulong remotePeerId,
            string role,
            StateDivergenceSupplementPayload localSupplement,
            StateDivergenceSupplementPayload? remoteSupplement)
        {
            var remote = new StateDivergenceTrackedState(
                remoteMessage.senderChecksum,
                L("value.remoteContext", "Remote divergence message"),
                remoteMessage.senderCombatState);
            var hasLocalLoadedMods =
                ContentModInventoryPayloadCodec.TryDecode(localSupplement.LoadedMods, out var localLoadedMods);
            IReadOnlyList<ContentModInventoryEntry> remoteLoadedMods = [];
            var hasRemoteLoadedMods = remoteSupplement != null &&
                                      ContentModInventoryPayloadCodec.TryDecode(remoteSupplement.LoadedMods,
                                          out remoteLoadedMods);
            var hasLocalContentMods =
                ContentModInventoryPayloadCodec.TryDecode(localSupplement.ContentMods, out var localContentMods);
            IReadOnlyList<ContentModInventoryEntry> remoteContentMods = [];
            var hasRemoteContentMods = remoteSupplement != null &&
                                       ContentModInventoryPayloadCodec.TryDecode(remoteSupplement.ContentMods,
                                           out remoteContentMods);

            var sections = BuildSections(local, remote, remotePeerId, role, localSupplement,
                remoteSupplement, hasLocalLoadedMods ? localLoadedMods : [], remoteLoadedMods,
                hasLocalLoadedMods, hasRemoteLoadedMods, false);
            var exportSections = BuildSections(local, remote, remotePeerId, role, localSupplement,
                remoteSupplement, hasLocalLoadedMods ? localLoadedMods : [], remoteLoadedMods,
                hasLocalLoadedMods, hasRemoteLoadedMods, true);
            var issueCount = sections
                .Where(static s => s.ContributesToIssueCount)
                .Sum(static s => s.Rows.Count(static r => r.ContributesToIssueCount));
            if (issueCount == 0)
                sections.Add(new(
                    L("section.hiddenState.title", "No visible state fields differ"),
                    L("section.hiddenState.description",
                        "The checksum differs, but the serialized combat state fields available to the diagnostic view match. This usually points to state outside NetFullCombatState, a serialization-only difference, or a mod-owned hidden state."),
                    false,
                    []));

            return new(
                L("title", "State divergence diagnostics"),
                F("summary", "{0} differing field(s) found for checksum #{1}.", issueCount, local.Checksum.id),
                role,
                remotePeerId,
                new(local.Checksum.id, local.Checksum.checksum, local.Context,
                    localSupplement.ModelDbHashUsesDeterministicCache,
                    localSupplement.SavedPropertyNetIdUsesDeterministicSort),
                new(remote.Checksum.id, remote.Checksum.checksum, remote.Context,
                    remoteSupplement?.ModelDbHashUsesDeterministicCache,
                    remoteSupplement?.SavedPropertyNetIdUsesDeterministicSort),
                sections,
                exportSections,
                hasLocalLoadedMods ? localLoadedMods : [],
                hasRemoteLoadedMods ? remoteLoadedMods : [],
                hasRemoteLoadedMods,
                hasLocalContentMods ? localContentMods : [],
                hasRemoteContentMods ? remoteContentMods : [],
                hasRemoteContentMods,
                localSupplement.Progress,
                remoteSupplement?.Progress,
                local.FullState.ToString(),
                remote.FullState.ToString());
        }

        private static List<StateDivergenceDiagnosticSection> BuildSections(
            StateDivergenceTrackedState local,
            StateDivergenceTrackedState remote,
            ulong remotePeerId,
            string role,
            StateDivergenceSupplementPayload localSupplement,
            StateDivergenceSupplementPayload? remoteSupplement,
            IReadOnlyList<ContentModInventoryEntry> localLoadedMods,
            IReadOnlyList<ContentModInventoryEntry> remoteLoadedMods,
            bool hasLocalLoadedMods,
            bool hasRemoteLoadedMods,
            bool includeMatching)
        {
            List<StateDivergenceDiagnosticSection> sections =
            [
                BuildOverview(local, remote, remotePeerId, role, includeMatching),
                BuildLoadedMods(localLoadedMods, remoteLoadedMods, hasLocalLoadedMods, hasRemoteLoadedMods,
                    includeMatching),
                BuildProtocolMaps(localSupplement, remoteSupplement, includeMatching),
                BuildSynchronizers(local.FullState, remote.FullState, includeMatching),
                BuildCreatures(local.FullState, remote.FullState, includeMatching),
                BuildPlayers(local.FullState, remote.FullState, includeMatching),
                BuildRng(local.FullState, remote.FullState, includeMatching),
                BuildRelicGrabBags(local.FullState, remote.FullState, includeMatching),
                BuildChecksumTimeline(local, localSupplement.OperationalContext,
                    remoteSupplement?.OperationalContext,
                    includeMatching),
                BuildCombatHistory(localSupplement.OperationalContext?.CombatHistory,
                    remoteSupplement?.OperationalContext?.CombatHistory, includeMatching),
                BuildCombatReplayAndSync(localSupplement.OperationalContext, remoteSupplement?.OperationalContext,
                    includeMatching),
            ];
            var customChecksumsSection = BuildCustomChecksums(localSupplement, remoteSupplement, includeMatching);
            if (customChecksumsSection != null)
                sections.Insert(3, customChecksumsSection);
            return sections;
        }

        private static StateDivergenceDiagnosticSection? BuildCustomChecksums(
            StateDivergenceSupplementPayload localSupplement,
            StateDivergenceSupplementPayload? remoteSupplement,
            bool includeMatching)
        {
            var local = localSupplement.CustomChecksums;
            var remote = remoteSupplement?.CustomChecksums;
            var localEvicted = localSupplement.CustomChecksumsEvicted == true;
            var remoteEvicted = remoteSupplement?.CustomChecksumsEvicted == true;
            if (local == null && remote == null && !localEvicted && !remoteEvicted)
                return null;

            var rows = new List<StateDivergenceDiagnosticRow>();
            if (local == null || remote == null)
            {
                var localStatus = FormatCustomChecksumAvailability(local, localEvicted, true);
                var remoteStatus = FormatCustomChecksumAvailability(remote, remoteEvicted, remoteSupplement != null);
                rows.Add(new(
                    "customChecksums.availability",
                    localStatus,
                    remoteStatus,
                    L("detail.customChecksums.unavailable",
                        "Custom mod checksum snapshot is unavailable on at least one peer (evicted from the bounded history buffer, trimmed by payload budget, or omitted by the remote peer)."),
                    ContributesToIssueCount: false));

                var available = local ?? remote;
                var isLocalAvailable = local != null;
                if (available != null)
                {
                    foreach (var entry in available.Contributions)
                    {
                        var prefix = $"customChecksums.{entry.ModId}.{entry.ContributionId}";
                        if (entry.Failed)
                            rows.Add(new(
                                prefix + ".status",
                                isLocalAvailable
                                    ? FormatContributionStatus(entry)
                                    : L("value.unavailable", "<unavailable>"),
                                isLocalAvailable
                                    ? L("value.unavailable", "<unavailable>")
                                    : FormatContributionStatus(entry),
                                L("detail.customChecksums.fault",
                                    "The custom checksum callback threw an error or violated writer limits."),
                                ContributesToIssueCount: true));
                        else if (includeMatching)
                            rows.Add(new(
                                prefix + ".digest",
                                isLocalAvailable
                                    ? FormatDigest64(entry.Digest)
                                    : L("value.unavailable", "<unavailable>"),
                                isLocalAvailable
                                    ? L("value.unavailable", "<unavailable>")
                                    : FormatDigest64(entry.Digest),
                                ContributesToIssueCount: false));
                    }
                }
            }
            else
            {
                AddIfDifferent(rows, "customChecksums.vanillaChecksum",
                    FormatHash(local.VanillaChecksum), FormatHash(remote.VanillaChecksum), includeMatching);
                AddIfDifferent(rows, "customChecksums.combinedDigest",
                    FormatDigest64(local.CombinedDigest), FormatDigest64(remote.CombinedDigest), includeMatching);
                AddIfDifferent(rows, "customChecksums.manifestDigest",
                    FormatDigest64(local.ManifestDigest), FormatDigest64(remote.ManifestDigest), includeMatching);

                if (local.FieldsTrimmed || remote.FieldsTrimmed)
                    rows.Add(new(
                        "customChecksums.fieldsBudget",
                        local.FieldsTrimmed
                            ? L("value.customChecksums.trimmed", "Trimmed by budget")
                            : L("value.customChecksums.complete", "Complete"),
                        remote.FieldsTrimmed
                            ? L("value.customChecksums.trimmed", "Trimmed by budget")
                            : L("value.customChecksums.complete", "Complete"),
                        L("detail.customChecksums.fieldsTrimmed",
                            "Detailed field values were trimmed to fit within the network diagnostic payload budget; per-contribution digests remain intact."),
                        ContributesToIssueCount: false));

                var localByKey = local.Contributions.ToDictionary(
                    static c => $"{c.ModId}/{c.ContributionId}",
                    StringComparer.Ordinal);
                var remoteByKey = remote.Contributions.ToDictionary(
                    static c => $"{c.ModId}/{c.ContributionId}",
                    StringComparer.Ordinal);

                foreach (var key in localByKey.Keys.Union(remoteByKey.Keys, StringComparer.Ordinal)
                             .OrderBy(static k => k, StringComparer.Ordinal))
                {
                    var hasLocal = localByKey.TryGetValue(key, out var localEntry);
                    var hasRemote = remoteByKey.TryGetValue(key, out var remoteEntry);
                    var prefix = "customChecksums." + key.Replace('/', '.');

                    if (!hasLocal || !hasRemote || localEntry == null || remoteEntry == null)
                    {
                        rows.Add(new(
                            prefix,
                            hasLocal && localEntry != null
                                ? FormatContributionSummary(localEntry)
                                : L("value.missing", "Missing"),
                            hasRemote && remoteEntry != null
                                ? FormatContributionSummary(remoteEntry)
                                : L("value.missing", "Missing")));
                        continue;
                    }

                    if (localEntry.Failed || remoteEntry.Failed)
                        rows.Add(new(
                            prefix + ".status",
                            FormatContributionStatus(localEntry),
                            FormatContributionStatus(remoteEntry),
                            L("detail.customChecksums.fault",
                                "The custom checksum callback threw an error or violated writer limits.")));

                    AddIfDifferent(rows, prefix + ".schemaVersion",
                        localEntry.SchemaVersion, remoteEntry.SchemaVersion, includeMatching);
                    AddIfDifferent(rows, prefix + ".digest",
                        FormatDigest64(localEntry.Digest), FormatDigest64(remoteEntry.Digest), includeMatching);

                    var contributionDiffers = localEntry.Digest != remoteEntry.Digest ||
                                              localEntry.Failed != remoteEntry.Failed;
                    if (!contributionDiffers && !includeMatching)
                        continue;

                    if (localEntry.FieldsTruncated || remoteEntry.FieldsTruncated)
                        rows.Add(new(
                            prefix + ".fieldsTruncated",
                            localEntry.FieldsTruncated
                                ? L("value.customChecksums.trimmed", "Trimmed by budget")
                                : L("value.customChecksums.complete", "Complete"),
                            remoteEntry.FieldsTruncated
                                ? L("value.customChecksums.trimmed", "Trimmed by budget")
                                : L("value.customChecksums.complete", "Complete"),
                            ContributesToIssueCount: false));

                    var localFields = localEntry.Fields.ToDictionary(static f => f.Key, StringComparer.Ordinal);
                    var remoteFields = remoteEntry.Fields.ToDictionary(static f => f.Key, StringComparer.Ordinal);
                    foreach (var fieldKey in localFields.Keys.Union(remoteFields.Keys, StringComparer.Ordinal)
                                 .OrderBy(static k => k, StringComparer.Ordinal))
                    {
                        var hasLocalField = localFields.TryGetValue(fieldKey, out var localField);
                        var hasRemoteField = remoteFields.TryGetValue(fieldKey, out var remoteField);
                        var localValue = hasLocalField
                            ? FormatFieldDiagnostic(localField!)
                            : localEntry.FieldsTruncated
                                ? L("value.unavailable", "<unavailable>")
                                : L("value.missing", "Missing");
                        var remoteValue = hasRemoteField
                            ? FormatFieldDiagnostic(remoteField!)
                            : remoteEntry.FieldsTruncated
                                ? L("value.unavailable", "<unavailable>")
                                : L("value.missing", "Missing");

                        var uncertainBecauseTruncated = (!hasLocalField && localEntry.FieldsTruncated) ||
                                                        (!hasRemoteField && remoteEntry.FieldsTruncated);
                        if (!includeMatching && string.Equals(localValue, remoteValue, StringComparison.Ordinal))
                            continue;

                        rows.Add(new(
                            $"{prefix}.{fieldKey}",
                            localValue,
                            remoteValue,
                            ContributesToIssueCount: !uncertainBecauseTruncated &&
                                                     !string.Equals(localValue, remoteValue,
                                                         StringComparison.Ordinal)));
                    }
                }
            }

            var hasCountingRows = rows.Any(static r => r.ContributesToIssueCount);
            return new(
                L("section.customChecksums.title", "Custom mod checksums"),
                L("section.customChecksums.description",
                    "Frozen custom multiplayer checksum contributions registered via RitsuLibNetChecksums, showing vanilla vs custom digests and field-level differences."),
                !hasCountingRows,
                rows);
        }

        private static string FormatCustomChecksumAvailability(
            NetChecksumDiagnosticSnapshot? snapshot,
            bool evicted,
            bool hasSupplement)
        {
            if (snapshot != null)
                return F("value.customChecksums.present", "{0} contribution(s) ({1})",
                    snapshot.Contributions.Count,
                    FormatDigest64(snapshot.CombinedDigest));
            if (evicted)
                return L("value.customChecksums.evicted", "Evicted from history buffer");
            return hasSupplement
                ? L("value.unavailable", "<unavailable>")
                : L("value.missing", "Missing");
        }

        private static string FormatContributionSummary(NetChecksumContributionDiagnostic entry)
        {
            return entry.Failed
                ? FormatContributionStatus(entry)
                : $"v{entry.SchemaVersion} ({FormatDigest64(entry.Digest)})";
        }

        private static string FormatContributionStatus(NetChecksumContributionDiagnostic entry)
        {
            if (!entry.Failed)
                return "OK";

            var kind = string.IsNullOrWhiteSpace(entry.FaultKind) ? "Fault" : entry.FaultKind;
            return string.IsNullOrWhiteSpace(entry.FailureExceptionType)
                ? $"Fault ({kind})"
                : $"Fault ({kind}: {entry.FailureExceptionType})";
        }

        private static string FormatFieldDiagnostic(NetChecksumFieldDiagnostic field)
        {
            return string.IsNullOrWhiteSpace(field.Kind)
                ? field.Value
                : $"{field.Kind}: {field.Value}";
        }

        private static string FormatDigest64(ulong digest)
        {
            return $"0x{digest:x16}";
        }

        private static StateDivergenceDiagnosticSection BuildProtocolMaps(
            StateDivergenceSupplementPayload local,
            StateDivergenceSupplementPayload? remote,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();

            if (remote == null)
            {
                rows.Add(new(
                    "savedProperties.supplement",
                    L("value.present", "Present"),
                    L("value.missing", "Missing"),
                    L("detail.missingSupplement",
                        "The remote peer did not include a RitsuLib state-divergence supplement payload.")));
            }
            else
            {
                AddOptionalSortMode(rows, "modelDb.deterministicSort",
                    local.ModelDbHashUsesDeterministicCache,
                    remote.ModelDbHashUsesDeterministicCache,
                    includeMatching);
                AddOptionalSortMode(rows, "savedProperties.deterministicSort",
                    local.SavedPropertyNetIdUsesDeterministicSort,
                    remote.SavedPropertyNetIdUsesDeterministicSort,
                    includeMatching);
                AddIfDifferent(rows, "savedProperties.netIdBitSize",
                    local.SavedPropertyNetIdBitSize, remote.SavedPropertyNetIdBitSize, includeMatching);
                AddIfDifferent(rows, "savedProperties.count",
                    local.SavedPropertyNames.Count, remote.SavedPropertyNames.Count, includeMatching);
                AddIfDifferent(rows, "savedProperties.mapHash",
                    FormatHash(local.SavedPropertyMapHash), FormatHash(remote.SavedPropertyMapHash), includeMatching);
                AddSavedPropertyMapRows(rows, local.SavedPropertyNames, remote.SavedPropertyNames, includeMatching);
                AddActionTypeMapRows(rows, local.OperationalContext?.ActionTypes,
                    remote.OperationalContext?.ActionTypes, includeMatching);
            }

            return new(
                L("section.protocolMaps.title", "Protocol maps"),
                L("section.protocolMaps.description",
                    "RitsuLib divergence supplement data that affects packet decoding, including SavedProperty and ActionTypes net-id maps."),
                rows.Count == 0,
                rows);
        }

        private static StateDivergenceDiagnosticSection BuildLoadedMods(
            IReadOnlyList<ContentModInventoryEntry> local,
            IReadOnlyList<ContentModInventoryEntry> remote,
            bool hasLocal,
            bool hasRemote,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();

            if (hasRemote)
            {
                AddIfDifferent(rows, "loadedMods.count", local.Count, remote.Count, includeMatching);
                AddLoadedModSetRows(rows, local, remote);
                AddLoadedModVersionRows(rows, local, remote, includeMatching);
                AddLoadedModOrderRows(rows, local, remote, includeMatching);
            }
            else
            {
                rows.Add(new(
                    "loadedMods.supplement",
                    hasLocal ? L("value.present", "Present") : L("value.missing", "Missing"),
                    L("value.missing", "Missing"),
                    L("detail.missingLoadedModInventory",
                        "The remote peer did not include the full loaded-mod inventory added by this RitsuLib version.")));
            }

            if (includeMatching)
                rows.Add(new(
                    "loadedMods.fullList",
                    FormatLoadedModInventory(local, hasLocal),
                    FormatLoadedModInventory(remote, hasRemote),
                    L("detail.loadedModsFullList",
                        "Complete mod inventory in the game's current runtime load order.")));

            return new(
                L("section.loadedMods.title", "Loaded mods"),
                L("section.loadedMods.description",
                    "Complete runtime mod inventory, plus set, version, source, and load-order differences."),
                true,
                rows,
                false);
        }

        private static void AddLoadedModSetRows(
            ICollection<StateDivergenceDiagnosticRow> rows,
            IReadOnlyList<ContentModInventoryEntry> local,
            IReadOnlyList<ContentModInventoryEntry> remote)
        {
            var remoteByKey = BuildLoadedModIdentityMap(remote);
            var localByKey = BuildLoadedModIdentityMap(local);
            var localOnly = local.Where(mod => !remoteByKey.ContainsKey(LoadedModIdentityKey(mod)))
                .Select(FormatLoadedModLine)
                .ToArray();
            var remoteOnly = remote.Where(mod => !localByKey.ContainsKey(LoadedModIdentityKey(mod)))
                .Select(FormatLoadedModLine)
                .ToArray();

            if (localOnly.Length == 0 && remoteOnly.Length == 0)
                return;

            rows.Add(new(
                "loadedMods.set",
                JoinLinesOrNone(localOnly),
                JoinLinesOrNone(remoteOnly),
                L("detail.loadedModSetMismatch",
                    "Entries shown in this row are present only on that side, compared by mod id and source.")));
        }

        private static void AddLoadedModVersionRows(
            ICollection<StateDivergenceDiagnosticRow> rows,
            IReadOnlyList<ContentModInventoryEntry> local,
            IReadOnlyList<ContentModInventoryEntry> remote,
            bool includeMatching)
        {
            var remoteByKey = BuildLoadedModIdentityMap(remote);
            foreach (var localMod in local)
            {
                if (!remoteByKey.TryGetValue(LoadedModIdentityKey(localMod), out var remoteMod))
                    continue;

                var path = "loadedMods." + FormatLoadedModPath(localMod);
                AddIfDifferent(rows, path + ".version", FormatVersion(localMod.Version),
                    FormatVersion(remoteMod.Version), includeMatching);
                AddIfDifferent(rows, path + ".name", localMod.Name, remoteMod.Name, includeMatching);
                AddIfDifferent(rows, path + ".workshopItemId", FormatWorkshopItemId(localMod.WorkshopItemId),
                    FormatWorkshopItemId(remoteMod.WorkshopItemId), includeMatching);
                AddIfDifferent(rows, path + ".affectsGameplay", localMod.AffectsGameplay,
                    remoteMod.AffectsGameplay, includeMatching);
            }
        }

        private static void AddLoadedModOrderRows(
            ICollection<StateDivergenceDiagnosticRow> rows,
            IReadOnlyList<ContentModInventoryEntry> local,
            IReadOnlyList<ContentModInventoryEntry> remote,
            bool includeMatching)
        {
            var localOrder = local.Select(LoadedModIdentityKey).ToArray();
            var remoteOrder = remote.Select(LoadedModIdentityKey).ToArray();
            var comparable = localOrder.Length == remoteOrder.Length &&
                             localOrder.OrderBy(key => key, StringComparer.Ordinal)
                                 .SequenceEqual(remoteOrder.OrderBy(key => key, StringComparer.Ordinal),
                                     StringComparer.Ordinal);
            if (!comparable)
                return;

            var firstDifferentIndex = -1;
            var differentPositions = 0;
            for (var i = 0; i < localOrder.Length; i++)
            {
                if (string.Equals(localOrder[i], remoteOrder[i], StringComparison.Ordinal))
                    continue;

                if (firstDifferentIndex < 0)
                    firstDifferentIndex = i;
                differentPositions++;
            }

            if (!includeMatching && differentPositions == 0)
                return;

            var detail = differentPositions == 0
                ? L("detail.loadedModOrderMatches", "Both sides report the same loaded-mod order.")
                : F("detail.loadedModOrderMismatch",
                    "{0} loaded-mod position(s) differ; first mismatch at #{1}. Load-order differences do not necessarily cause state divergence, but keeping the same order is recommended.",
                    differentPositions, firstDifferentIndex + 1);
            rows.Add(new(
                "loadedMods.order",
                FormatLoadedModOrder(local),
                FormatLoadedModOrder(remote),
                detail));
        }

        private static IReadOnlyDictionary<string, ContentModInventoryEntry> BuildLoadedModIdentityMap(
            IEnumerable<ContentModInventoryEntry> mods)
        {
            return mods
                .GroupBy(LoadedModIdentityKey, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        }

        private static string LoadedModIdentityKey(ContentModInventoryEntry mod)
        {
            return mod.Source + "\0" + mod.Id;
        }

        private static string FormatLoadedModInventory(
            IReadOnlyList<ContentModInventoryEntry> mods,
            bool available)
        {
            if (!available)
                return L("value.unavailable", "<unavailable>");

            return mods.Count == 0
                ? L("value.empty", "<empty>")
                : string.Join(Environment.NewLine, mods.Select(FormatLoadedModLine));
        }

        private static string FormatLoadedModOrder(IReadOnlyList<ContentModInventoryEntry> mods)
        {
            return mods.Count == 0
                ? L("value.empty", "<empty>")
                : string.Join(Environment.NewLine, mods.Select(mod => $"#{mod.Index + 1:00} {mod.Source}:{mod.Id}"));
        }

        private static string FormatLoadedModLine(ContentModInventoryEntry mod)
        {
            var name = string.IsNullOrWhiteSpace(mod.Name) || string.Equals(mod.Name, mod.Id, StringComparison.Ordinal)
                ? mod.Id
                : mod.Name + " (" + mod.Id + ")";
            var workshop = mod.WorkshopItemId.HasValue ? " workshop=" + mod.WorkshopItemId.Value : "";
            var gameplay = mod.AffectsGameplay
                ? L("value.affectsGameplay", "gameplay")
                : L("value.noGameplay", "non-gameplay");
            var dependency = mod.IsDependency ? ", " + L("value.dependency", "dependency") : "";
            return
                $"#{mod.Index + 1:00} [{gameplay}{dependency}] {name} version={FormatVersion(mod.Version)} source={mod.Source}{workshop}";
        }

        private static string FormatLoadedModPath(ContentModInventoryEntry mod)
        {
            return (mod.Source + "." + mod.Id).Replace(' ', '_');
        }

        private static string FormatVersion(string? version)
        {
            return string.IsNullOrWhiteSpace(version) ? L("value.noVersion", "No version") : version.Trim();
        }

        private static string FormatWorkshopItemId(ulong? itemId)
        {
            return itemId.HasValue ? itemId.Value.ToString() : L("value.none", "<none>");
        }

        private static string JoinLinesOrNone(IReadOnlyList<string> lines)
        {
            return lines.Count == 0 ? L("value.none", "<none>") : string.Join(Environment.NewLine, lines);
        }

        private static void AddOptionalSortMode(
            ICollection<StateDivergenceDiagnosticRow> rows,
            string path,
            bool? local,
            bool? remote,
            bool includeMatching)
        {
            if (!local.HasValue && !remote.HasValue)
                return;

            var l = FormatOptionalSortMode(local);
            var r = FormatOptionalSortMode(remote);
            if (includeMatching || !string.Equals(l, r, StringComparison.Ordinal))
                rows.Add(new(path, l, r));
        }

        private static void AddSavedPropertyMapRows(
            ICollection<StateDivergenceDiagnosticRow> rows,
            IReadOnlyList<string> local,
            IReadOnlyList<string> remote,
            bool includeMatching)
        {
            var count = Math.Max(local.Count, remote.Count);
            var localLines = new List<string>();
            var remoteLines = new List<string>();

            for (var i = 0; i < count; i++)
            {
                var l = i < local.Count ? local[i] : L("value.missing", "Missing");
                var r = i < remote.Count ? remote[i] : L("value.missing", "Missing");
                if (!includeMatching && string.Equals(l, r, StringComparison.Ordinal))
                    continue;

                localLines.Add($"{i:0000}  {l}");
                remoteLines.Add($"{i:0000}  {r}");
            }

            if (localLines.Count == 0)
                return;

            rows.Add(new(
                "savedProperties.netIdMap",
                string.Join(Environment.NewLine, localLines),
                string.Join(Environment.NewLine, remoteLines),
                F("detail.savedPropertyMapMismatch", "{0} SavedProperty net-id slot(s) differ.",
                    localLines.Count)));
        }

        private static void AddActionTypeMapRows(
            ICollection<StateDivergenceDiagnosticRow> rows,
            StateDivergenceActionTypesSnapshot? local,
            StateDivergenceActionTypesSnapshot? remote,
            bool includeMatching)
        {
            if (local == null && remote == null)
                return;

            if (local == null || remote == null)
            {
                if (includeMatching)
                    rows.Add(new(
                        "actionTypes.supplement",
                        local != null ? L("value.present", "Present") : L("value.missing", "Missing"),
                        remote != null ? L("value.present", "Present") : L("value.missing", "Missing"),
                        L("detail.missingActionTypes",
                            "One peer did not include an ActionTypes net-id table snapshot.")));
                return;
            }

            AddIfDifferent(rows, "actionTypes.count", local.Count, remote.Count, includeMatching);
            AddIfDifferent(rows, "actionTypes.mapHash", FormatHash(local.MapHash), FormatHash(remote.MapHash),
                includeMatching);

            var count = Math.Max(local.TypeNames.Count, remote.TypeNames.Count);
            var localLines = new List<string>();
            var remoteLines = new List<string>();
            for (var i = 0; i < count; i++)
            {
                var l = i < local.TypeNames.Count ? local.TypeNames[i] : L("value.missing", "Missing");
                var r = i < remote.TypeNames.Count ? remote.TypeNames[i] : L("value.missing", "Missing");
                if (!includeMatching && string.Equals(l, r, StringComparison.Ordinal))
                    continue;

                localLines.Add($"{i:0000}  {l}");
                remoteLines.Add($"{i:0000}  {r}");
            }

            if (localLines.Count == 0)
                return;

            rows.Add(new(
                "actionTypes.netIdMap",
                string.Join(Environment.NewLine, localLines),
                string.Join(Environment.NewLine, remoteLines),
                F("detail.actionTypesMapMismatch", "{0} ActionTypes net-id slot(s) differ.", localLines.Count)));
        }

        private static StateDivergenceDiagnosticSection BuildChecksumTimeline(
            StateDivergenceTrackedState local,
            StateDivergenceOperationalContext? localContext,
            StateDivergenceOperationalContext? remoteContext,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();
            var localTracker = localContext?.ChecksumTracker;
            var remoteTracker = remoteContext?.ChecksumTracker;
            var hasMismatch = false;

            if (localTracker != null || remoteTracker != null)
            {
                var localById = (localTracker?.RecentChecksums ?? [])
                    .GroupBy(static entry => entry.Id)
                    .ToDictionary(static group => group.Key, static group => group.Last());
                var remoteById = (remoteTracker?.RecentChecksums ?? [])
                    .GroupBy(static entry => entry.Id)
                    .ToDictionary(static group => group.Key, static group => group.Last());
                var allIds = localById.Keys.Union(remoteById.Keys).OrderBy(static id => id).ToArray();
                var localLines = new List<string>(allIds.Length);
                var remoteLines = new List<string>(allIds.Length);
                uint? firstDifferentId = null;

                foreach (var id in allIds)
                {
                    var hasL = localById.TryGetValue(id, out var lEntry);
                    var hasR = remoteById.TryGetValue(id, out var rEntry);
                    var differs = !hasL || !hasR || lEntry!.Checksum != rEntry!.Checksum;
                    if (differs && firstDifferentId == null)
                        firstDifferentId = id;

                    if (!includeMatching && !differs)
                        continue;

                    localLines.Add(hasL ? FormatChecksumTraceLine(lEntry!) : $"#{id}  {L("value.missing", "Missing")}");
                    remoteLines.Add(hasR
                        ? FormatChecksumTraceLine(rEntry!)
                        : $"#{id}  {L("value.missing", "Missing")}");
                }

                if (firstDifferentId.HasValue)
                    hasMismatch = true;

                if (localLines.Count > 0)
                {
                    var detail = firstDifferentId.HasValue
                        ? F("detail.checksumTimelineMismatch", "First differing tracked checksum at #{0}.",
                            firstDifferentId.Value)
                        : L("detail.checksumTimelineSummary", "Recent tracked checksum history on both peers.");
                    rows.Add(new(
                        "checksums.recentTimeline",
                        string.Join(Environment.NewLine, localLines),
                        string.Join(Environment.NewLine, remoteLines),
                        detail));
                }

                if (localTracker?.PreviousChecksum != null || remoteTracker?.PreviousChecksum != null)
                {
                    var lPrev = localTracker?.PreviousChecksum is { } lp
                        ? FormatChecksumTraceLine(lp)
                        : L("value.unavailable", "<unavailable>");
                    var rPrev = remoteTracker?.PreviousChecksum is { } rp
                        ? FormatChecksumTraceLine(rp)
                        : L("value.unavailable", "<unavailable>");
                    if (includeMatching || !string.Equals(lPrev, rPrev, StringComparison.Ordinal))
                        rows.Add(new("checksums.previousTracked", lPrev, rPrev));
                }
            }

            if (localContext?.PreviousFullState is { } previousState)
            {
                var localDeltaLines = BuildLocalStateDeltaLines(previousState, local.FullState);
                if (localDeltaLines.Count > 0)
                    rows.Add(new(
                        "checksums.localPreviousToCurrentDelta",
                        string.Join(Environment.NewLine, localDeltaLines),
                        L("value.unavailable", "<unavailable>"),
                        F("detail.localPreviousDelta",
                            "{0} local state field(s) changed between the previous tracked checksum and this checksum.",
                            localDeltaLines.Count)));
            }

            return new(
                L("section.checksumTimeline.title", "Recent checksums & previous state"),
                L("section.checksumTimeline.description",
                    "Tracked checksum trajectory and local state changes since the previous consistent checksum."),
                !hasMismatch,
                rows,
                false);
        }

        private static StateDivergenceDiagnosticSection BuildCombatHistory(
            StateDivergenceCombatHistorySnapshot? local,
            StateDivergenceCombatHistorySnapshot? remote,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();
            var hasMismatch = false;

            if (local != null || remote != null)
            {
                var localCount = local?.TotalEntryCount.ToString() ?? L("value.unavailable", "<unavailable>");
                var remoteCount = remote?.TotalEntryCount.ToString() ?? L("value.unavailable", "<unavailable>");
                if (includeMatching || !string.Equals(localCount, remoteCount, StringComparison.Ordinal))
                {
                    if (local != null && remote != null && local.TotalEntryCount != remote.TotalEntryCount)
                        hasMismatch = true;
                    rows.Add(new("combatHistory.totalCount", localCount, remoteCount));
                }

                if (local != null && remote != null)
                {
                    var localByIndex = local.Entries.ToDictionary(static entry => entry.Index);
                    var remoteByIndex = remote.Entries.ToDictionary(static entry => entry.Index);
                    var overlapStart = Math.Max(local.DroppedOldEntryCount, remote.DroppedOldEntryCount);
                    var overlapIndices = localByIndex.Keys
                        .Union(remoteByIndex.Keys)
                        .Where(index => index >= overlapStart)
                        .OrderBy(static index => index)
                        .ToArray();
                    var localDiffLines = new List<string>();
                    var remoteDiffLines = new List<string>();
                    int? firstMismatch = null;
                    foreach (var index in overlapIndices)
                    {
                        var hasL = localByIndex.TryGetValue(index, out var lEntry);
                        var hasR = remoteByIndex.TryGetValue(index, out var rEntry);
                        var lText = hasL
                            ? FormatCombatHistoryLine(lEntry!)
                            : $"#{index:000}  {L("value.missing", "Missing")}";
                        var rText = hasR
                            ? FormatCombatHistoryLine(rEntry!)
                            : $"#{index:000}  {L("value.missing", "Missing")}";
                        if (string.Equals(lText, rText, StringComparison.Ordinal))
                            continue;

                        firstMismatch ??= index;
                        localDiffLines.Add(lText);
                        remoteDiffLines.Add(rText);
                        if (localDiffLines.Count >= 32)
                            break;
                    }

                    if (firstMismatch.HasValue)
                    {
                        hasMismatch = true;
                        rows.Add(new(
                            "combatHistory.diff",
                            string.Join(Environment.NewLine, localDiffLines),
                            string.Join(Environment.NewLine, remoteDiffLines),
                            F("detail.combatHistoryMismatch",
                                "CombatHistory diverges starting at entry #{0} (showing up to 32 differing entries).",
                                firstMismatch.Value)));
                    }
                }

                if (includeMatching)
                    rows.Add(new(
                        "combatHistory.recentTail",
                        FormatCombatHistoryTail(local),
                        FormatCombatHistoryTail(remote),
                        L("detail.combatHistoryTail",
                            "Most recent CombatHistory entries (full history is written to local-combat-context.json).")));
            }

            return new(
                L("section.combatHistory.title", "Combat history"),
                L("section.combatHistory.description",
                    "Recent combat events (card plays, draws, damage, block, powers, monster moves) on each peer."),
                !hasMismatch,
                rows,
                false);
        }

        private static StateDivergenceDiagnosticSection BuildCombatReplayAndSync(
            StateDivergenceOperationalContext? localContext,
            StateDivergenceOperationalContext? remoteContext,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();
            var hasMismatch = false;
            var localReplay = localContext?.CombatReplay;
            var remoteReplay = remoteContext?.CombatReplay;

            if (localReplay != null || remoteReplay != null)
            {
                var lCount = localReplay?.TotalEventCount.ToString() ?? L("value.unavailable", "<unavailable>");
                var rCount = remoteReplay?.TotalEventCount.ToString() ?? L("value.unavailable", "<unavailable>");
                if (includeMatching || !string.Equals(lCount, rCount, StringComparison.Ordinal))
                {
                    if (localReplay != null && remoteReplay != null &&
                        localReplay.TotalEventCount != remoteReplay.TotalEventCount)
                        hasMismatch = true;
                    rows.Add(new("combatReplay.eventCount", lCount, rCount));
                }

                if (localReplay?.ModelIdHash != null || remoteReplay?.ModelIdHash != null)
                {
                    var lHash = localReplay?.ModelIdHash is { } lh
                        ? FormatHash(lh)
                        : L("value.unavailable", "<unavailable>");
                    var rHash = remoteReplay?.ModelIdHash is { } rh
                        ? FormatHash(rh)
                        : L("value.unavailable", "<unavailable>");
                    if (includeMatching || !string.Equals(lHash, rHash, StringComparison.Ordinal))
                    {
                        if (localReplay?.ModelIdHash != null && remoteReplay?.ModelIdHash != null &&
                            localReplay.ModelIdHash != remoteReplay.ModelIdHash)
                            hasMismatch = true;
                        rows.Add(new("combatReplay.modelIdHash", lHash, rHash));
                    }
                }

                if (localReplay != null && remoteReplay != null)
                {
                    var localByIndex = localReplay.Events.ToDictionary(static entry => entry.Index);
                    var remoteByIndex = remoteReplay.Events.ToDictionary(static entry => entry.Index);
                    var overlapStart = Math.Max(localReplay.DroppedOldEventCount, remoteReplay.DroppedOldEventCount);
                    var overlapIndices = localByIndex.Keys
                        .Union(remoteByIndex.Keys)
                        .Where(index => index >= overlapStart)
                        .OrderBy(static index => index)
                        .ToArray();
                    var localDiffLines = new List<string>();
                    var remoteDiffLines = new List<string>();
                    int? firstMismatch = null;
                    foreach (var index in overlapIndices)
                    {
                        var hasL = localByIndex.TryGetValue(index, out var lEvent);
                        var hasR = remoteByIndex.TryGetValue(index, out var rEvent);
                        var lText = hasL
                            ? FormatReplayEventLine(lEvent!)
                            : $"#{index:000}  {L("value.missing", "Missing")}";
                        var rText = hasR
                            ? FormatReplayEventLine(rEvent!)
                            : $"#{index:000}  {L("value.missing", "Missing")}";
                        if (string.Equals(lText, rText, StringComparison.Ordinal))
                            continue;

                        firstMismatch ??= index;
                        localDiffLines.Add(lText);
                        remoteDiffLines.Add(rText);
                        if (localDiffLines.Count >= 32)
                            break;
                    }

                    if (firstMismatch.HasValue)
                    {
                        hasMismatch = true;
                        rows.Add(new(
                            "combatReplay.eventsDiff",
                            string.Join(Environment.NewLine, localDiffLines),
                            string.Join(Environment.NewLine, remoteDiffLines),
                            F("detail.combatReplayMismatch",
                                "CombatReplay events diverge starting at index #{0} (showing up to 32 differing events).",
                                firstMismatch.Value)));
                    }
                }

                if (includeMatching)
                    rows.Add(new(
                        "combatReplay.recentEvents",
                        FormatReplayEventsTail(localReplay),
                        FormatReplayEventsTail(remoteReplay),
                        L("detail.combatReplayTail",
                            "Most recent CombatReplay actions, hooks, and player choices.")));
            }

            var localSync = localContext?.Synchronizers;
            var remoteSync = remoteContext?.Synchronizers;
            if (localSync != null || remoteSync != null)
            {
                var lSyncText = FormatSynchronizerSummary(localSync);
                var rSyncText = FormatSynchronizerSummary(remoteSync);
                if (includeMatching ||
                    (localSync != null && remoteSync != null &&
                     !string.Equals(lSyncText, rSyncText, StringComparison.Ordinal)))
                    rows.Add(new("synchronizers.runtime", lSyncText, rSyncText));
            }

            var localDiag = localContext?.RitsuDiagnostics;
            var remoteDiag = remoteContext?.RitsuDiagnostics;
            if (includeMatching ||
                (localDiag != null && (localDiag.IsFrameworkHalted || localDiag.TotalIssueCount > 0)) ||
                (remoteDiag != null && (remoteDiag.IsFrameworkHalted || remoteDiag.TotalIssueCount > 0)))
                rows.Add(new(
                    "ritsuDiagnostics.summary",
                    FormatRitsuDiagnosticsSummary(localDiag),
                    FormatRitsuDiagnosticsSummary(remoteDiag)));

            return new(
                L("section.combatReplay.title", "Combat replay, queues & runtime diagnostics"),
                L("section.combatReplay.description",
                    "Deterministic replay events (actions, hooks, player choices), live synchronizer queues, and RitsuLib diagnostic issues."),
                !hasMismatch,
                rows,
                false);
        }

        private static List<string> BuildLocalStateDeltaLines(
            NetFullCombatState previousState,
            NetFullCombatState currentState)
        {
            StateDivergenceDiagnosticSection[] deltaSections =
            [
                BuildSynchronizers(previousState, currentState, false),
                BuildCreatures(previousState, currentState, false),
                BuildPlayers(previousState, currentState, false),
                BuildRng(previousState, currentState, false),
                BuildRelicGrabBags(previousState, currentState, false),
            ];
            var lines = new List<string>();
            foreach (var section in deltaSections)
            foreach (var row in section.Rows)
            {
                var before = row.LocalValue.ReplaceLineEndings(" | ");
                var after = row.RemoteValue.ReplaceLineEndings(" | ");
                lines.Add($"{row.Path}: {before} -> {after}");
                if (lines.Count >= 40)
                    return lines;
            }

            return lines;
        }

        private static string FormatChecksumTraceLine(StateDivergenceChecksumTraceEntry entry)
        {
            var context = string.IsNullOrWhiteSpace(entry.Context) ? "<no context>" : entry.Context;
            return $"#{entry.Id}  {entry.ChecksumHex}  {context}";
        }

        private static string FormatCombatHistoryLine(StateDivergenceCombatHistoryEntry entry)
        {
            return $"#{entry.Index:000}  [{entry.EntryType}] {entry.Text}";
        }

        private static string FormatCombatHistoryTail(StateDivergenceCombatHistorySnapshot? snapshot)
        {
            if (snapshot == null)
                return L("value.unavailable", "<unavailable>");

            if (snapshot.Entries.Count == 0)
                return L("value.empty", "<empty>");

            return string.Join(Environment.NewLine, snapshot.Entries.TakeLast(48).Select(FormatCombatHistoryLine));
        }

        private static string FormatReplayEventLine(StateDivergenceReplayEventEntry entry)
        {
            var parts = new List<string> { $"#{entry.Index:000}", entry.EventType };
            if (entry.PlayerId.HasValue)
                parts.Add($"player={entry.PlayerId.Value}");
            if (!string.IsNullOrWhiteSpace(entry.ActionSummary))
                parts.Add(entry.ActionSummary);
            else if (!string.IsNullOrWhiteSpace(entry.ActionType))
                parts.Add(entry.ActionType);
            if (entry.HookId.HasValue)
                parts.Add($"hookId={entry.HookId.Value}");
            if (!string.IsNullOrWhiteSpace(entry.GameActionType))
                parts.Add($"actionType={entry.GameActionType}");
            if (entry.ActionId.HasValue)
                parts.Add($"actionId={entry.ActionId.Value}");
            if (entry.ChoiceId.HasValue)
                parts.Add($"choiceId={entry.ChoiceId.Value}");
            if (!string.IsNullOrWhiteSpace(entry.ChoiceSummary))
                parts.Add(entry.ChoiceSummary);
            return string.Join("  ", parts);
        }

        private static string FormatReplayEventsTail(StateDivergenceCombatReplaySnapshot? snapshot)
        {
            if (snapshot == null)
                return L("value.unavailable", "<unavailable>");

            if (snapshot.Events.Count == 0)
                return L("value.empty", "<empty>");

            return string.Join(Environment.NewLine, snapshot.Events.TakeLast(48).Select(FormatReplayEventLine));
        }

        private static string FormatSynchronizerSummary(StateDivergenceSynchronizerSnapshot? snapshot)
        {
            if (snapshot == null)
                return L("value.unavailable", "<unavailable>");

            var lines = new List<string>
            {
                $"combatState={snapshot.SynchronizerCombatState ?? "<null>"} nextActionId={snapshot.NextActionId?.ToString() ?? "<null>"} nextHookId={snapshot.NextHookId?.ToString() ?? "<null>"}",
                $"executor: paused={snapshot.ActionExecutorIsPaused} running={snapshot.ActionExecutorIsRunning} current={snapshot.CurrentlyRunningAction ?? "<none>"}",
                $"queueSet: empty={snapshot.ActionQueueIsEmpty} inCombat={snapshot.ActionQueueIsInCombat} holdingHooks={snapshot.ActionQueueIsHoldingHookActions} wasReset={snapshot.ActionQueueWasReset}",
                $"hookActions={snapshot.HookActions.Count} waitingTurn={snapshot.WaitingForPlayerTurn.Count} waitingCombatEnd={snapshot.WaitingForCombatEnd.Count} waitingResume={snapshot.WaitingForResumption.Count} pendingChoices={snapshot.PendingReceivedChoices.Count}",
            };
            foreach (var queue in snapshot.PlayerQueues)
                lines.Add(
                    $"queue[{queue.OwnerId}]: paused={queue.IsPaused} cancelCombat={queue.IsCancellingCombatActions} cancelPlayer={queue.IsCancellingPlayerDrivenCombatActions} cancelPlayCard={queue.IsCancellingPlayCardActions} actions=[{string.Join(", ", queue.Actions)}]");
            return string.Join(Environment.NewLine, lines);
        }

        private static string FormatRitsuDiagnosticsSummary(StateDivergenceRitsuDiagnosticsSnapshot? snapshot)
        {
            if (snapshot == null)
                return L("value.unavailable", "<unavailable>");

            var lines = new List<string>
            {
                $"halted={snapshot.IsFrameworkHalted} total={snapshot.TotalIssueCount} errors={snapshot.ErrorCount} warnings={snapshot.WarningCount} frameworkErrors={snapshot.FrameworkErrorCount} droppedExceptions={snapshot.DroppedExceptionEvents}",
            };
            foreach (var issue in snapshot.Issues.TakeLast(8))
                lines.Add(
                    $"#{issue.Sequence} [{issue.Severity}/{issue.Category}] {issue.Title} (x{issue.Count}) {issue.Summary}");
            return string.Join(Environment.NewLine, lines);
        }

        private static StateDivergenceDiagnosticSection BuildOverview(
            StateDivergenceTrackedState local,
            StateDivergenceTrackedState remote,
            ulong remotePeerId,
            string role,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();
            AddIfDifferent(rows, "checksum.id", local.Checksum.id, remote.Checksum.id, includeMatching);
            AddIfDifferent(rows, "checksum.value", local.Checksum.checksum, remote.Checksum.checksum,
                includeMatching);
            rows.Add(new("context.local", local.Context, remote.Context,
                L("detail.context",
                    "Local context is recorded by this peer; remote context is not carried by the vanilla divergence message.")));
            rows.Add(new("network.remotePeer", remotePeerId.ToString(), role));
            return new(
                L("section.overview.title", "Overview"),
                L("section.overview.description", "Checksum identity, checksum value, and network context."),
                false,
                rows);
        }

        private static StateDivergenceDiagnosticSection BuildSynchronizers(
            NetFullCombatState local,
            NetFullCombatState remote,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();
            AddIfDifferent(rows, "choices.nextChoiceIds", Join(local.nextChoiceIds), Join(remote.nextChoiceIds),
                includeMatching);
            AddIfDifferent(rows, "rewards.nextRewardIds", Join(local.nextRewardIds), Join(remote.nextRewardIds),
                includeMatching);
            AddIfDifferent(rows, "actions.lastExecutedActionId", Format(local.lastExecutedActionId),
                Format(remote.lastExecutedActionId), includeMatching);
            AddIfDifferent(rows, "actions.lastExecutedHookId", Format(local.lastExecutedHookId),
                Format(remote.lastExecutedHookId), includeMatching);
            return new(
                L("section.sync.title", "Sync markers"),
                L("section.sync.description", "Choice IDs, reward IDs, and the last executed action or hook."),
                rows.Count == 0,
                rows);
        }

        private static StateDivergenceDiagnosticSection BuildCreatures(
            NetFullCombatState local,
            NetFullCombatState remote,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();
            AddIfDifferent(rows, "creatures.count", local.Creatures.Count, remote.Creatures.Count, includeMatching);

            var count = Math.Max(local.Creatures.Count, remote.Creatures.Count);
            for (var i = 0; i < count; i++)
            {
                if (i >= local.Creatures.Count || i >= remote.Creatures.Count)
                {
                    rows.Add(new($"creatures[{i}]", DescribeAt(local.Creatures, i), DescribeAt(remote.Creatures, i)));
                    continue;
                }

                var l = local.Creatures[i];
                var r = remote.Creatures[i];
                var path = $"creatures[{i}]";
                AddIfDifferent(rows, path + ".identity", CreatureIdentity(l), CreatureIdentity(r), includeMatching);
                AddIfDifferent(rows, path + ".currentHp", l.currentHp, r.currentHp, includeMatching);
                AddIfDifferent(rows, path + ".maxHp", l.maxHp, r.maxHp, includeMatching);
                AddIfDifferent(rows, path + ".block", l.block, r.block, includeMatching);
                AddIfDifferent(rows, path + ".powers", FormatPowers(l.powers), FormatPowers(r.powers),
                    includeMatching);
            }

            return new(
                L("section.creatures.title", "Creatures"),
                L("section.creatures.description", "Monster/player combat HP, block, and powers."),
                rows.Count == 0,
                rows);
        }

        private static StateDivergenceDiagnosticSection BuildPlayers(
            NetFullCombatState local,
            NetFullCombatState remote,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();
            AddIfDifferent(rows, "players.count", local.Players.Count, remote.Players.Count, includeMatching);

            var count = Math.Max(local.Players.Count, remote.Players.Count);
            for (var i = 0; i < count; i++)
            {
                if (i >= local.Players.Count || i >= remote.Players.Count)
                {
                    rows.Add(new($"players[{i}]", DescribeAt(local.Players, i), DescribeAt(remote.Players, i)));
                    continue;
                }

                var l = local.Players[i];
                var r = remote.Players[i];
                var path = $"players[{i}]";
                AddIfDifferent(rows, path + ".playerId", l.playerId, r.playerId, includeMatching);
                AddIfDifferent(rows, path + ".character", Format(l.characterId), Format(r.characterId),
                    includeMatching);
                AddIfDifferent(rows, path + ".turnNumber", l.turnNumber, r.turnNumber, includeMatching);
                AddIfDifferent(rows, path + ".phase", l.phase, r.phase, includeMatching);
                AddIfDifferent(rows, path + ".energy", l.energy, r.energy, includeMatching);
                AddIfDifferent(rows, path + ".stars", l.stars, r.stars, includeMatching);
                AddIfDifferent(rows, path + ".maxPotionCount", l.maxPotionCount, r.maxPotionCount,
                    includeMatching);
                AddIfDifferent(rows, path + ".gold", l.gold, r.gold, includeMatching);
                AddIfDifferent(rows, path + ".potions", Join(l.potions.Select(p => Format(p.id))),
                    Join(r.potions.Select(p => Format(p.id))), includeMatching);
                CompareRelics(rows, path + ".relics", l.relics, r.relics, includeMatching);
                AddIfDifferent(rows, path + ".orbs", Join(l.orbs.Select(FormatOrb)),
                    Join(r.orbs.Select(FormatOrb)), includeMatching);
                ComparePiles(rows, path, l.piles, r.piles, includeMatching);
            }

            return new(
                L("section.players.title", "Players"),
                L("section.players.description", "Player combat resources, inventory, orbs, and card piles."),
                rows.Count == 0,
                rows);
        }

        private static void ComparePiles(
            ICollection<StateDivergenceDiagnosticRow> rows,
            string playerPath,
            IReadOnlyList<NetFullCombatState.CombatPileState> local,
            IReadOnlyList<NetFullCombatState.CombatPileState> remote,
            bool includeMatching)
        {
            AddIfDifferent(rows, playerPath + ".piles.count", local.Count, remote.Count, includeMatching);

            var pileTypes = local.Select(p => p.pileType)
                .Concat(remote.Select(p => p.pileType))
                .Distinct()
                .OrderBy(p => p.ToString());
            foreach (var pileType in pileTypes)
            {
                var l = local.FirstOrDefault(p => EqualityComparer<object>.Default.Equals(p.pileType, pileType));
                var r = remote.FirstOrDefault(p => EqualityComparer<object>.Default.Equals(p.pileType, pileType));
                var items = BuildCardListItems(l.cards ?? [], r.cards ?? [], includeMatching);
                if (!includeMatching && !HasVisibleModelListDifference(items))
                    continue;

                rows.Add(new(
                    $"{playerPath}.piles.{pileType}",
                    FormatModelListSide(items, true),
                    FormatModelListSide(items, false),
                    F("detail.pileSummary", "Local: {0}; remote: {1}; first mismatch: {2}.",
                        FormatCardCount(l.cards?.Count ?? 0),
                        FormatCardCount(r.cards?.Count ?? 0),
                        FormatFirstMismatch(items)),
                    StateDivergenceDiagnosticRowKind.ModelList,
                    items));
            }
        }

        private static void CompareRelics(
            ICollection<StateDivergenceDiagnosticRow> rows,
            string path,
            IReadOnlyList<NetFullCombatState.RelicState> local,
            IReadOnlyList<NetFullCombatState.RelicState> remote,
            bool includeMatching)
        {
            var items = BuildRelicListItems(local, remote, includeMatching);
            if (!includeMatching && !HasVisibleModelListDifference(items))
                return;

            rows.Add(new(
                path,
                FormatModelListSide(items, true),
                FormatModelListSide(items, false),
                F("detail.modelListSummary", "Local: {0}; remote: {1}; first mismatch: {2}.",
                    FormatItemCount(local.Count),
                    FormatItemCount(remote.Count),
                    FormatFirstMismatch(items)),
                StateDivergenceDiagnosticRowKind.ModelList,
                items));
        }

        private static StateDivergenceDiagnosticSection BuildRng(
            NetFullCombatState local,
            NetFullCombatState remote,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();
            AddIfDifferent(rows, "rng.run.seed", local.Rng.Seed ?? "", remote.Rng.Seed ?? "", includeMatching);
#if STS2_AT_LEAST_0_109_0
            CompareRngStates(rows, "rng.run.rngs", local.Rng.Rngs, remote.Rng.Rngs, includeMatching);
#else
            CompareCounters(rows, "rng.run.counters", local.Rng.Counters, remote.Rng.Counters, includeMatching);
#endif

            var count = Math.Max(local.Players.Count, remote.Players.Count);
            for (var i = 0; i < count; i++)
            {
                if (i >= local.Players.Count || i >= remote.Players.Count)
                    continue;

                AddIfDifferent(rows, $"players[{i}].rng.seed", local.Players[i].rngSet.Seed,
                    remote.Players[i].rngSet.Seed, includeMatching);
#if STS2_AT_LEAST_0_109_0
                CompareRngStates(rows, $"players[{i}].rng.rngs", local.Players[i].rngSet.Rngs,
                    remote.Players[i].rngSet.Rngs, includeMatching);
#else
                CompareCounters(rows, $"players[{i}].rng.counters", local.Players[i].rngSet.Counters,
                    remote.Players[i].rngSet.Counters, includeMatching);
#endif
            }

            return new(
                L("section.rng.title", "RNG"),
#if STS2_AT_LEAST_0_109_0
                L("section.rng.description", "Run and player RNG seeds and states."),
#else
                L("section.rng.description", "Run and player RNG seeds and counters."),
#endif
                rows.Count == 0,
                rows);
        }

        private static StateDivergenceDiagnosticSection BuildRelicGrabBags(
            NetFullCombatState local,
            NetFullCombatState remote,
            bool includeMatching)
        {
            var rows = new List<StateDivergenceDiagnosticRow>();
            var count = Math.Max(local.Players.Count, remote.Players.Count);
            for (var i = 0; i < count; i++)
            {
                if (i >= local.Players.Count || i >= remote.Players.Count)
                    continue;

                var l = local.Players[i].relicGrabBag.RelicIdLists;
                var r = remote.Players[i].relicGrabBag.RelicIdLists;
                foreach (var rarity in l.Keys.Concat(r.Keys).Distinct().OrderBy(k => k.ToString()))
                {
                    l.TryGetValue(rarity, out var lIds);
                    r.TryGetValue(rarity, out var rIds);
                    AddIfDifferent(rows, $"players[{i}].relicGrabBag.{rarity}",
                        Join((lIds ?? []).Select(Format)),
                        Join((rIds ?? []).Select(Format)),
                        includeMatching);
                }
            }

            return new(
                L("section.relicGrabBag.title", "Relic grab bags"),
                L("section.relicGrabBag.description", "Remaining relic pools by rarity."),
                true,
                rows);
        }

        private static void CompareCounters<TKey>(
            ICollection<StateDivergenceDiagnosticRow> rows,
            string path,
            IReadOnlyDictionary<TKey, int> local,
            IReadOnlyDictionary<TKey, int> remote,
            bool includeMatching)
            where TKey : notnull
        {
            foreach (var key in local.Keys.Concat(remote.Keys).Distinct().OrderBy(k => k.ToString()))
            {
                local.TryGetValue(key, out var l);
                remote.TryGetValue(key, out var r);
                AddIfDifferent(rows, $"{path}.{key}", l, r, includeMatching);
            }
        }

#if STS2_AT_LEAST_0_109_0
        private static void CompareRngStates<TKey>(
            ICollection<StateDivergenceDiagnosticRow> rows,
            string path,
            IReadOnlyDictionary<TKey, SerializableRng> local,
            IReadOnlyDictionary<TKey, SerializableRng> remote,
            bool includeMatching)
            where TKey : notnull
        {
            foreach (var key in local.Keys.Concat(remote.Keys).Distinct().OrderBy(k => k.ToString()))
            {
                local.TryGetValue(key, out var l);
                remote.TryGetValue(key, out var r);
                AddIfDifferent(rows, $"{path}.{key}.counter", l?.counter, r?.counter, includeMatching);
                AddIfDifferent(rows, $"{path}.{key}.state0", l?.state0, r?.state0, includeMatching);
                AddIfDifferent(rows, $"{path}.{key}.state1", l?.state1, r?.state1, includeMatching);
                AddIfDifferent(rows, $"{path}.{key}.state2", l?.state2, r?.state2, includeMatching);
                AddIfDifferent(rows, $"{path}.{key}.state3", l?.state3, r?.state3, includeMatching);
            }
        }
#endif

        private static void AddIfDifferent(
            ICollection<StateDivergenceDiagnosticRow> rows,
            string path,
            object? local,
            object? remote,
            bool includeMatching = false)
        {
            var l = Format(local);
            var r = Format(remote);
            if (includeMatching || !string.Equals(l, r, StringComparison.Ordinal))
                rows.Add(new(path, l, r));
        }

        private static string FormatPowers(IReadOnlyList<NetFullCombatState.PowerState>? powers)
        {
            return Join((powers ?? []).Select(p => $"{Format(p.id)}:{p.amount}"));
        }

        private static string CreatureIdentity(NetFullCombatState.CreatureState state)
        {
            if (state.monsterId != null)
                return Format(state.monsterId);
            if (state.playerId.HasValue)
                return "player:" + state.playerId.Value;
            return "<unknown>";
        }

        private static IReadOnlyList<StateDivergenceDiagnosticModelListItem> BuildCardListItems(
            IReadOnlyList<NetFullCombatState.CardState> local,
            IReadOnlyList<NetFullCombatState.CardState> remote,
            bool includeMatching)
        {
            var items = new List<StateDivergenceDiagnosticModelListItem>();
            var count = Math.Max(local.Count, remote.Count);
            for (var i = 0; i < count; i++)
            {
                var hasLocal = i < local.Count;
                var hasRemote = i < remote.Count;
                var localSummary = hasLocal ? FormatCardSummary(local[i]) : L("value.missing", "Missing");
                var remoteSummary = hasRemote ? FormatCardSummary(remote[i]) : L("value.missing", "Missing");
                var differences = hasLocal && hasRemote && ModelIdsEqual(local[i].card.Id, remote[i].card.Id)
                    ? CompareCardState(local[i], remote[i], "", includeMatching)
                    : [];

                items.Add(new(i.ToString("00"), localSummary, remoteSummary, differences));
            }

            return items;
        }

        private static IReadOnlyList<StateDivergenceDiagnosticModelListItem> BuildRelicListItems(
            IReadOnlyList<NetFullCombatState.RelicState> local,
            IReadOnlyList<NetFullCombatState.RelicState> remote,
            bool includeMatching)
        {
            var items = new List<StateDivergenceDiagnosticModelListItem>();
            var count = Math.Max(local.Count, remote.Count);
            for (var i = 0; i < count; i++)
            {
                var hasLocal = i < local.Count;
                var hasRemote = i < remote.Count;
                var localSummary = hasLocal ? FormatRelicSummary(local[i]) : L("value.missing", "Missing");
                var remoteSummary = hasRemote ? FormatRelicSummary(remote[i]) : L("value.missing", "Missing");
                var differences = hasLocal && hasRemote && ModelIdsEqual(local[i].relic.Id, remote[i].relic.Id)
                    ? CompareRelicState(local[i], remote[i], "", includeMatching)
                    : [];

                items.Add(new(i.ToString("00"), localSummary, remoteSummary, differences));
            }

            return items;
        }

        private static bool HasVisibleModelListDifference(
            IReadOnlyList<StateDivergenceDiagnosticModelListItem> items)
        {
            return items.Any(item =>
                item.Differences.Count > 0 ||
                !string.Equals(item.LocalSummary, item.RemoteSummary, StringComparison.Ordinal));
        }

        private static IReadOnlyList<StateDivergenceDiagnosticFieldDifference> CompareCardState(
            NetFullCombatState.CardState local,
            NetFullCombatState.CardState remote,
            string prefix,
            bool includeMatching,
            int savedPropertyDepth = 0)
        {
            var differences = new List<StateDivergenceDiagnosticFieldDifference>();
            AddFieldIfDifferent(differences, prefix + "upgrade",
                local.card.CurrentUpgradeLevel, remote.card.CurrentUpgradeLevel, includeMatching);
            AddFieldIfDifferent(differences, prefix + "floor",
                FormatNullableInt(local.card.FloorAddedToDeck), FormatNullableInt(remote.card.FloorAddedToDeck),
                includeMatching);
            AddFieldIfDifferent(differences, prefix + "energyCost",
                FormatNullableInt(local.energyCost), FormatNullableInt(remote.energyCost), includeMatching);
            AddFieldIfDifferent(differences, prefix + "affliction.id",
                Format(local.affliction), Format(remote.affliction), includeMatching);
            AddFieldIfDifferent(differences, prefix + "affliction.count",
                local.afflictionCount, remote.afflictionCount, includeMatching);
            AddFieldIfDifferent(differences, prefix + "keywords",
                Join(local.keywords), Join(remote.keywords), includeMatching);
            CompareEnchantment(differences, prefix + "enchantment", local.card.Enchantment, remote.card.Enchantment,
                includeMatching);
            CompareSavedProperties(differences, prefix + "props", local.card.Props, remote.card.Props,
                savedPropertyDepth, includeMatching);
            return differences;
        }

        private static IReadOnlyList<StateDivergenceDiagnosticFieldDifference> CompareRelicState(
            NetFullCombatState.RelicState local,
            NetFullCombatState.RelicState remote,
            string prefix,
            bool includeMatching)
        {
            var differences = new List<StateDivergenceDiagnosticFieldDifference>();
            AddFieldIfDifferent(differences, prefix + "floor",
                FormatNullableInt(local.relic.FloorAddedToDeck), FormatNullableInt(remote.relic.FloorAddedToDeck),
                includeMatching);
            CompareSavedProperties(differences, prefix + "props", local.relic.Props, remote.relic.Props, 0,
                includeMatching);
            return differences;
        }

        private static void CompareEnchantment(
            ICollection<StateDivergenceDiagnosticFieldDifference> differences,
            string path,
            SerializableEnchantment? local,
            SerializableEnchantment? remote,
            bool includeMatching)
        {
            if (local == null || remote == null || !ModelIdsEqual(local.Id, remote.Id))
            {
                AddFieldIfDifferent(differences, path, FormatEnchantment(local), FormatEnchantment(remote),
                    includeMatching);
                return;
            }

            AddFieldIfDifferent(differences, path + ".amount", local.Amount, remote.Amount, includeMatching);
            CompareSavedProperties(differences, path + ".props", local.Props, remote.Props, 0, includeMatching);
        }

        private static void CompareSavedProperties(
            ICollection<StateDivergenceDiagnosticFieldDifference> differences,
            string path,
            SavedProperties? local,
            SavedProperties? remote,
            int depth,
            bool includeMatching)
        {
            if (local == null || remote == null)
            {
                AddFieldIfDifferent(differences, path, FormatSavedProperties(local), FormatSavedProperties(remote),
                    includeMatching);
                return;
            }

            CompareSavedPropertyBucket(differences, path, local.ints, remote.ints, value => Format(value),
                includeMatching);
            CompareSavedPropertyBucket(differences, path, local.bools, remote.bools, value => Format(value),
                includeMatching);
            CompareSavedPropertyBucket(differences, path, local.strings, remote.strings, Format, includeMatching);
            CompareIntArrayProperties(differences, path, local.intArrays, remote.intArrays, includeMatching);
            CompareSavedPropertyBucket(differences, path, local.modelIds, remote.modelIds, Format, includeMatching);
            CompareSavedCardProperties(differences, path, local.cards, remote.cards, depth, includeMatching);
            CompareSavedCardArrayProperties(differences, path, local.cardArrays, remote.cardArrays, depth,
                includeMatching);
        }

        private static void CompareSavedPropertyBucket<T>(
            ICollection<StateDivergenceDiagnosticFieldDifference> differences,
            string path,
            IReadOnlyList<SavedProperties.SavedProperty<T>>? local,
            IReadOnlyList<SavedProperties.SavedProperty<T>>? remote,
            Func<T?, string> format,
            bool includeMatching)
        {
            var names = (local?.Select(p => p.name) ?? [])
                .Concat(remote?.Select(p => p.name) ?? [])
                .Distinct()
                .OrderBy(name => name, StringComparer.Ordinal);

            foreach (var name in names)
            {
                var hasLocal = TryGetSavedProperty(local, name, out var localValue);
                var hasRemote = TryGetSavedProperty(remote, name, out var remoteValue);
                AddFieldIfDifferent(differences, path + "." + name,
                    hasLocal ? format(localValue) : L("value.missing", "Missing"),
                    hasRemote ? format(remoteValue) : L("value.missing", "Missing"),
                    includeMatching);
            }
        }

        private static void CompareIntArrayProperties(
            ICollection<StateDivergenceDiagnosticFieldDifference> differences,
            string path,
            IReadOnlyList<SavedProperties.SavedProperty<int[]>>? local,
            IReadOnlyList<SavedProperties.SavedProperty<int[]>>? remote,
            bool includeMatching)
        {
            var names = (local?.Select(p => p.name) ?? [])
                .Concat(remote?.Select(p => p.name) ?? [])
                .Distinct()
                .OrderBy(name => name, StringComparer.Ordinal);

            foreach (var name in names)
            {
                var hasLocal = TryGetSavedProperty(local, name, out var localValue);
                var hasRemote = TryGetSavedProperty(remote, name, out var remoteValue);
                AddFieldIfDifferent(differences, path + "." + name,
                    hasLocal ? FormatIntArrayProperty(name, localValue) : L("value.missing", "Missing"),
                    hasRemote ? FormatIntArrayProperty(name, remoteValue) : L("value.missing", "Missing"),
                    includeMatching);
            }
        }

        private static void CompareSavedCardProperties(
            ICollection<StateDivergenceDiagnosticFieldDifference> differences,
            string path,
            IReadOnlyList<SavedProperties.SavedProperty<SerializableCard>>? local,
            IReadOnlyList<SavedProperties.SavedProperty<SerializableCard>>? remote,
            int depth,
            bool includeMatching)
        {
            var names = (local?.Select(p => p.name) ?? [])
                .Concat(remote?.Select(p => p.name) ?? [])
                .Distinct()
                .OrderBy(name => name, StringComparer.Ordinal);

            foreach (var name in names)
            {
                var hasLocal = TryGetSavedProperty(local, name, out var localCard);
                var hasRemote = TryGetSavedProperty(remote, name, out var remoteCard);
                CompareSavedCard(differences, path + "." + name,
                    hasLocal ? localCard : null,
                    hasRemote ? remoteCard : null,
                    depth,
                    includeMatching);
            }
        }

        private static void CompareSavedCardArrayProperties(
            ICollection<StateDivergenceDiagnosticFieldDifference> differences,
            string path,
            IReadOnlyList<SavedProperties.SavedProperty<SerializableCard[]>>? local,
            IReadOnlyList<SavedProperties.SavedProperty<SerializableCard[]>>? remote,
            int depth,
            bool includeMatching)
        {
            var names = (local?.Select(p => p.name) ?? [])
                .Concat(remote?.Select(p => p.name) ?? [])
                .Distinct()
                .OrderBy(name => name, StringComparer.Ordinal);

            foreach (var name in names)
            {
                var hasLocal = TryGetSavedProperty(local, name, out var localCards);
                var hasRemote = TryGetSavedProperty(remote, name, out var remoteCards);
                var l = hasLocal ? localCards : [];
                var r = hasRemote ? remoteCards : [];
                var count = Math.Max(l.Length, r.Length);
                for (var i = 0; i < count; i++)
                    CompareSavedCard(differences, $"{path}.{name}[{i}]",
                        i < l.Length ? l[i] : null,
                        i < r.Length ? r[i] : null,
                        depth,
                        includeMatching);
            }
        }

        private static void CompareSavedCard(
            ICollection<StateDivergenceDiagnosticFieldDifference> differences,
            string path,
            SerializableCard? local,
            SerializableCard? remote,
            int depth,
            bool includeMatching)
        {
            if (local == null || remote == null || !ModelIdsEqual(local.Id, remote.Id) ||
                depth >= MaxNestedSavedCardDepth)
            {
                AddFieldIfDifferent(differences, path, FormatSerializableCard(local), FormatSerializableCard(remote),
                    includeMatching);
                return;
            }

            var nestedLocal = new NetFullCombatState.CardState { card = local };
            var nestedRemote = new NetFullCombatState.CardState { card = remote };
            foreach (var difference in CompareCardState(nestedLocal, nestedRemote, path + ".", includeMatching,
                             depth + 1)
                         .Where(d => !d.Path.EndsWith(".energyCost", StringComparison.Ordinal) &&
                                     !d.Path.Contains(".affliction.", StringComparison.Ordinal) &&
                                     !d.Path.EndsWith(".keywords", StringComparison.Ordinal)))
                differences.Add(difference);
        }

        private static bool TryGetSavedProperty<T>(
            IReadOnlyList<SavedProperties.SavedProperty<T>>? properties,
            string name,
            out T value)
        {
            if (properties != null)
                foreach (var property in properties)
                {
                    if (!string.Equals(property.name, name, StringComparison.Ordinal))
                        continue;

                    value = property.value;
                    return true;
                }

            value = default!;
            return false;
        }

        private static void AddFieldIfDifferent(
            ICollection<StateDivergenceDiagnosticFieldDifference> differences,
            string path,
            object? local,
            object? remote,
            bool includeMatching = false)
        {
            var l = Format(local);
            var r = Format(remote);
            if (includeMatching || !string.Equals(l, r, StringComparison.Ordinal))
                differences.Add(new(path, l, r));
        }

        private static string FormatCardSummary(NetFullCombatState.CardState state)
        {
            var pieces = new List<string> { Format(state.card.Id) };
            if (state.card.CurrentUpgradeLevel != 0)
                pieces.Add("+" + state.card.CurrentUpgradeLevel);
            if (state.card.FloorAddedToDeck.HasValue)
                pieces.Add("floor=" + state.card.FloorAddedToDeck.Value);
            if (state.energyCost.HasValue)
                pieces.Add("cost=" + state.energyCost.Value);
            if (state.affliction != null)
                pieces.Add("affliction=" + Format(state.affliction) + ":" + state.afflictionCount);
            if (state.keywords is { Count: > 0 })
                pieces.Add("keywords=" + Join(state.keywords));
            if (state.card.Enchantment != null)
                pieces.Add("enchant=" + FormatEnchantment(state.card.Enchantment));
            return string.Join(" ", pieces);
        }

        private static string FormatModelListSide(
            IReadOnlyList<StateDivergenceDiagnosticModelListItem> items,
            bool local)
        {
            return items.Count == 0
                ? L("value.empty", "<empty>")
                : string.Join(Environment.NewLine,
                    items.Select(item => $"{item.Index}  {(local ? item.LocalSummary : item.RemoteSummary)}"));
        }

        private static string FormatCardCount(int count)
        {
            return F("value.cardCount", "{0} card(s)", count);
        }

        private static string FormatItemCount(int count)
        {
            return F("value.itemCount", "{0} item(s)", count);
        }

        private static string FormatFirstMismatch(
            IReadOnlyList<StateDivergenceDiagnosticModelListItem> items)
        {
            foreach (var item in items)
                if (item.Differences.Count > 0 ||
                    !string.Equals(item.LocalSummary, item.RemoteSummary, StringComparison.Ordinal))
                    return F("value.cardIndex", "index {0}", item.Index);

            return L("value.none", "<none>");
        }

        private static string FormatRelicSummary(NetFullCombatState.RelicState state)
        {
            var pieces = new List<string> { Format(state.relic.Id) };
            if (state.relic.FloorAddedToDeck.HasValue)
                pieces.Add("floor=" + state.relic.FloorAddedToDeck.Value);
            return string.Join(" ", pieces);
        }

        private static string FormatSerializableCard(SerializableCard? card)
        {
            return card == null ? L("value.missing", "Missing") : FormatCardSummary(new() { card = card });
        }

        private static string FormatEnchantment(SerializableEnchantment? enchantment)
        {
            return enchantment == null
                ? L("value.none", "<none>")
                : $"{Format(enchantment.Id)} amount={enchantment.Amount}";
        }

        private static string FormatSavedProperties(SavedProperties? properties)
        {
            return properties == null ? L("value.none", "<none>") : properties.ToString();
        }

        private static string FormatNullableInt(int? value)
        {
            return value.HasValue ? value.Value.ToString() : L("value.none", "<none>");
        }

        private static string FormatHash(uint value)
        {
            return "0x" + value.ToString("X8");
        }

        private static string FormatOptionalSortMode(bool? deterministic)
        {
            return deterministic switch
            {
                true => L("value.sortMode.deterministic", "Stable sorting"),
                false => L("value.sortMode.existing", "Existing order"),
                _ => L("value.sortMode.notReported", "Not reported"),
            };
        }

        private static string FormatIntArrayProperty(int[]? value)
        {
            return FormatIntArrayProperty("", value);
        }

        private static string FormatIntArrayProperty(string name, int[]? value)
        {
            if (value == null)
                return L("value.none", "<none>");

            if (string.Equals(name, MinionLibComponentBlobPropertyName, StringComparison.Ordinal))
                return TryFormatMinionLibComponents(value) ??
                       $"MinionLib components blob len={value.Length} hash=0x{StableHash(value):X8} raw={FormatIntArray(value)}";

            return FormatIntArray(value);
        }

        private static string FormatIntArray(int[] value)
        {
            return "[" + string.Join(", ", value) + "]";
        }

        private static string? TryFormatMinionLibComponents(int[] blob)
        {
            try
            {
                var serializerType = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(assembly => assembly.GetType("MinionLib.Component.Core.CardComponentStateSerializer"))
                    .FirstOrDefault(type => type != null);
                var deserialize = serializerType?.GetMethod("Deserialize",
                    BindingFlags.Public | BindingFlags.Static);
                if (deserialize == null)
                    return null;

                if (deserialize.Invoke(null, [blob, null]) is not IEnumerable components)
                    return null;

                var lines = new List<string> { "Components:" };
                var count = 0;
                foreach (var component in components)
                {
                    count++;
                    lines.AddRange(FormatMinionLibComponent(component));
                }

                if (count == 0)
                    lines.Add("  [Empty]");

                return string.Join(Environment.NewLine, lines);
            }
            catch
            {
                return null;
            }
        }

        private static IEnumerable<string> FormatMinionLibComponent(object component)
        {
            var type = component.GetType();
            var componentId = type.GetProperty("ComponentId", BindingFlags.Instance | BindingFlags.Public)
                ?.GetValue(component)
                ?.ToString();
            yield return "  - " + (string.IsNullOrWhiteSpace(componentId) ? type.Name : componentId);

            var stateProperties = type
                .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(prop => prop.CanRead &&
                               prop.GetIndexParameters().Length == 0 &&
                               prop.GetCustomAttributes(true).Any(IsMinionLibComponentStateAttribute))
                .OrderBy(prop => prop.Name, StringComparer.Ordinal);
            foreach (var property in stateProperties)
            {
                object? value;
                try
                {
                    value = property.GetValue(component);
                }
                catch
                {
                    value = "<unreadable>";
                }

                yield return $"    {property.Name}: {FormatReflectedValue(value)}";
            }
        }

        private static bool IsMinionLibComponentStateAttribute(object attribute)
        {
            return attribute.GetType().FullName
                ?.StartsWith("MinionLib.Component.Core.ComponentStateAttribute", StringComparison.Ordinal) == true;
        }

        private static string FormatReflectedValue(object? value)
        {
            return value switch
            {
                null => L("value.none", "<none>"),
                string text => text,
                IEnumerable enumerable => "[" +
                                          string.Join(", ", enumerable.Cast<object?>().Select(FormatReflectedValue)) +
                                          "]",
                _ => value.ToString() ?? "",
            };
        }

        private static uint StableHash(IEnumerable<int> values)
        {
            unchecked
            {
                var hash = 2166136261u;
                foreach (var value in values)
                {
                    hash ^= (uint)value;
                    hash *= 16777619u;
                }

                return hash;
            }
        }

        private static string FormatOrb(NetFullCombatState.OrbState state)
        {
            return $"{Format(state.id)} passive={state.passive} evoke={state.evoke}";
        }

        private static string DescribeAt<T>(IReadOnlyList<T> list, int index)
        {
            return index < list.Count ? Format(list[index]) : L("value.missing", "Missing");
        }

        private static string Join<T>(IEnumerable<T>? values)
        {
            if (values == null)
                return "";

            var text = string.Join(", ", values.Select(v => Format(v)));
            return text.Length == 0 ? L("value.empty", "<empty>") : text;
        }

        private static string Format(object? value)
        {
            return value switch
            {
                null => L("value.none", "<none>"),
                ModelId id => FormatModelId(id),
                RelicRarity rarity => rarity.ToString(),
                RunRngType rng => rng.ToString(),
                PlayerRngType rng => rng.ToString(),
                _ => value.ToString() ?? "",
            };
        }

        private static bool ModelIdsEqual(ModelId? local, ModelId? remote)
        {
            return string.Equals(local?.ToString(), remote?.ToString(), StringComparison.Ordinal);
        }

        private static string FormatModelId(ModelId id)
        {
            var idText = id.ToString();
            var name = TryGetLocalModelTitle(id);
            return string.IsNullOrWhiteSpace(name) ? idText : $"{idText} ({name})";
        }

        private static string? TryGetLocalModelTitle(ModelId id)
        {
            try
            {
                var model = ModelDb.GetByIdOrNull<AbstractModel>(id);
                if (model == null)
                    return null;

                var title = model.GetType().GetProperty("Title")?.GetValue(model);
                var text = title switch
                {
                    string s => s,
                    LocString loc => loc.GetFormattedText(),
                    _ => null,
                };

                return string.IsNullOrWhiteSpace(text) ? null : text;
            }
            catch
            {
                return null;
            }
        }

        private static string L(string key, string fallback)
        {
            return StateDivergenceDiagnosticsLocalization.Get(key, fallback);
        }

        private static string F(string key, string fallback, params object?[] args)
        {
            return StateDivergenceDiagnosticsLocalization.Format(key, fallback, args);
        }
    }
}
