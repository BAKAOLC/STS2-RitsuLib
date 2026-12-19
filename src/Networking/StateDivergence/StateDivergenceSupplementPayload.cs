using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game.Checksums;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Content.Patches;
using STS2RitsuLib.Diagnostics.Logging;
using STS2RitsuLib.Interop.Patches;
using STS2RitsuLib.Networking.Checksums;
using STS2RitsuLib.Networking.MessageExtensions;
using STS2RitsuLib.Networking.Sidecar;
using STS2RitsuLib.Utils;
#if STS2_AT_LEAST_0_109_0
using SavedPropertyCache = MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache;

#else
using SavedPropertyCache = MegaCrit.Sts2.Core.Saves.Runs.SavedPropertiesTypeCache;
#endif

namespace STS2RitsuLib.Networking.StateDivergence
{
    internal sealed record StateDivergenceSupplementPayload(
        uint ChecksumId,
        uint ChecksumValue,
        int SavedPropertyNetIdBitSize,
        uint SavedPropertyMapHash,
        IReadOnlyList<string> SavedPropertyNames,
        bool? ModelDbHashUsesDeterministicCache,
        bool? SavedPropertyNetIdUsesDeterministicSort,
        string? LoadedMods,
        string? ContentMods,
        ProgressDiagnosticsSnapshot? Progress,
        StateDivergenceRecentLogSnapshot? RecentLogs,
        StateDivergenceOperationalContext? OperationalContext = null,
        NetChecksumDiagnosticSnapshot? CustomChecksums = null,
        bool? CustomChecksumsEvicted = null);

    internal sealed record StateDivergenceRecentLogSnapshot(
        DateTimeOffset CapturedAtUtc,
        int TotalRecordCount,
        int IncludedRecordCount,
        int DroppedOldRecordCount,
        IReadOnlyList<StateDivergenceLogRecord> Records);

    internal sealed record StateDivergenceLogRecord(
        long Id,
        DateTimeOffset Timestamp,
        string SeverityText,
        int SeverityNumber,
        string Body,
        string? Source,
        string? Category,
        string? LoggerName,
        string? CodeFilePath,
        string? CodeFunctionName,
        int? CodeLineNumber);

    internal sealed record StateDivergenceSupplementPayloadV6(
        uint ChecksumId,
        uint ChecksumValue,
        int SavedPropertyNetIdBitSize,
        uint SavedPropertyMapHash,
        IReadOnlyList<string> SavedPropertyNames,
        bool? ModelDbHashUsesDeterministicCache,
        bool? SavedPropertyNetIdUsesDeterministicSort,
        IReadOnlyList<ContentModInventoryPayloadCodec.CompactEntry> LoadedMods,
        IReadOnlyList<ContentModInventoryPayloadCodec.CompactEntry> ContentMods,
        ProgressDiagnosticsSnapshot? Progress,
        StateDivergenceRecentLogSnapshot? RecentLogs,
        StateDivergenceOperationalContext? OperationalContext = null,
        NetChecksumDiagnosticSnapshot? CustomChecksums = null,
        bool? CustomChecksumsEvicted = null);

    internal static class StateDivergenceSupplementPayloadCodec
    {
        private const string ExtensionId = "ritsulib.stateDivergence";
        private const int PayloadVersion = 6;
        private const int MaxRecentLogRecords = 5000;
        private const int MaxCompressedPayloadBytes = 64 * 1024;
        private static readonly Lock RegistrationLock = new();
        private static int _registered;
        private static readonly Lock PreparedOutgoingLock = new();

        private static readonly Dictionary<(uint Id, uint Checksum), Queue<StateDivergenceSupplementPayload>>
            PreparedOutgoingPayloads = [];

        private static readonly AttachedState<NetFullCombatState, StateDivergenceSupplementPayload>
            PreparedOutgoingByState = new();

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
        };

        public static void EnsureRegistered()
        {
            if (Volatile.Read(ref _registered) != 0)
                return;

            lock (RegistrationLock)
            {
                if (_registered != 0)
                    return;

                RitsuNetMessageTailExtensions.RegisterBytes<StateDivergenceMessage>(
                    ExtensionId,
                    PayloadVersion,
                    SerializePayload,
                    ReadPayload);
                Volatile.Write(ref _registered, 1);
            }
        }

        public static StateDivergenceSupplementPayload CreateLocalSnapshot(
            NetChecksumData checksum,
            ChecksumTracker? tracker = null)
        {
            var propertyNames = GetSavedPropertyNames();
            var modelDbCacheStatus = ModelIdSerializationCacheDynamicContentPatch.GetDeterministicCacheStatus();
            var operationalContext = StateDivergenceOperationalContextCapture.CaptureLocal(checksum.id, tracker);
            var hasCustomSnapshot = NetChecksumRuntime.TryGetFrozenDiagnosticSnapshot(
                tracker,
                checksum.id,
                checksum.checksum,
                out var customChecksums,
                out var wasEvicted);
            return new(
                checksum.id,
                checksum.checksum,
                GetSavedPropertyNetIdBitSize(),
                StableHash(propertyNames),
                propertyNames,
                modelDbCacheStatus.IsActive,
                SavedPropertiesTypeCacheInjectionPatch.UsesDeterministicNetIdTable,
                ContentModInventoryPayloadCodec.Encode(ContentModLoadOrderInventory.BuildRuntimeLoadedInventory()),
                ContentModInventoryPayloadCodec.Encode(ContentModLoadOrderInventory.BuildRuntimeRelevantInventory()),
                ProgressDiagnosticsSnapshot.CreateLocal(),
                CreateRecentLogSnapshot(RitsuDebugLogPipeline.Snapshot(MaxRecentLogRecords), 0),
                operationalContext,
                hasCustomSnapshot ? customChecksums : null,
                wasEvicted ? true : null);
        }

        public static void PrepareOutgoingSnapshot(StateDivergenceSupplementPayload payload)
        {
            lock (PreparedOutgoingLock)
            {
                var key = (payload.ChecksumId, payload.ChecksumValue);
                if (!PreparedOutgoingPayloads.TryGetValue(key, out var queue))
                {
                    queue = new();
                    PreparedOutgoingPayloads[key] = queue;
                }

                queue.Enqueue(payload);
            }
        }

        public static void PrepareOutgoingSnapshotForState(
            NetFullCombatState state,
            StateDivergenceSupplementPayload payload)
        {
            ArgumentNullException.ThrowIfNull(state);
            ArgumentNullException.ThrowIfNull(payload);
            PreparedOutgoingByState.Remove(state);
            PreparedOutgoingByState.Add(state, payload);
        }

        public static void ClearOutgoingSnapshotForState(NetFullCombatState state)
        {
            ArgumentNullException.ThrowIfNull(state);
            PreparedOutgoingByState.Remove(state);
        }

        private static byte[]? SerializePayload(StateDivergenceMessage message)
        {
            try
            {
                StateDivergenceSupplementPayload payload;
                if (message.senderCombatState != null &&
                    TryTakePreparedOutgoingForState(message.senderCombatState, out var statePrepared))
                    payload = statePrepared;
                else if (TryTakePreparedOutgoingSnapshot(message.senderChecksum, out var prepared))
                    payload = prepared;
                else
                    payload = CreateLocalSnapshot(message.senderChecksum);
                return EncodeWithinBudget(payload);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to create supplement payload: {ex.Message}");
                return null;
            }
        }

        private static bool TryTakePreparedOutgoingForState(
            NetFullCombatState state,
            out StateDivergenceSupplementPayload payload)
        {
            if (!PreparedOutgoingByState.TryGetValue(state, out var existing))
            {
                payload = null!;
                return false;
            }

            PreparedOutgoingByState.Remove(state);
            payload = existing;
            return true;
        }

        private static bool TryTakePreparedOutgoingSnapshot(
            NetChecksumData checksum,
            out StateDivergenceSupplementPayload payload)
        {
            lock (PreparedOutgoingLock)
            {
                var key = (checksum.id, checksum.checksum);
                if (!PreparedOutgoingPayloads.TryGetValue(key, out var queue) || queue.Count == 0)
                {
                    payload = null!;
                    return false;
                }

                payload = queue.Dequeue();
                if (queue.Count == 0)
                    PreparedOutgoingPayloads.Remove(key);
                return true;
            }
        }

        private static void ReadPayload(int version, ReadOnlyMemory<byte> encoded)
        {
            try
            {
                if (version != 1 && version != 2 && version != 3 && version != 4 && version != 5 &&
                    version != PayloadVersion)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[State divergence diagnostics] Unsupported supplement payload version: {version}");
                    return;
                }

                var json = version == PayloadVersion
                    ? Encoding.UTF8.GetString(Unbrotli(encoded.Span))
                    : Encoding.UTF8.GetString(Gunzip(Convert.FromBase64String(Encoding.UTF8.GetString(encoded.Span))));
                var payload = version switch
                {
                    1 => ConvertLegacyPayload(JsonSerializer.Deserialize<StateDivergenceSupplementPayloadV1>(
                        json,
                        JsonOptions)),
                    PayloadVersion => FromWirePayload(
                        JsonSerializer.Deserialize<StateDivergenceSupplementPayloadV6>(json, JsonOptions)),
                    _ => JsonSerializer.Deserialize<StateDivergenceSupplementPayload>(json, JsonOptions),
                };
                if (payload == null)
                    return;

                if (payload.CustomChecksums != null)
                    payload = payload with
                    {
                        CustomChecksums = SanitizeAndCapDecodedCustomChecksums(payload.CustomChecksums),
                    };

                if (RitsuNetMessageBusTailPatches.TryGetCurrentReadContext(out var readContext) &&
                    readContext.BoxedMessage is StateDivergenceMessage divergenceMessage)
                {
                    if (payload.ChecksumId != divergenceMessage.senderChecksum.id ||
                        payload.ChecksumValue != divergenceMessage.senderChecksum.checksum)
                    {
                        RitsuLibFramework.Logger.Warn(
                            $"[State divergence diagnostics] Discarded supplement whose checksum ({payload.ChecksumId}, {payload.ChecksumValue}) did not match message ({divergenceMessage.senderChecksum.id}, {divergenceMessage.senderChecksum.checksum}).");
                        return;
                    }

                    if (divergenceMessage.senderCombatState != null)
                    {
                        StateDivergenceSupplementStore.StoreForState(divergenceMessage.senderCombatState, payload);
                        return;
                    }
                }

                StateDivergenceSupplementStore.Store(payload);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to read supplement payload: {ex.Message}");
            }
        }

        private static IReadOnlyList<string> GetSavedPropertyNames()
        {
            return AccessTools.DeclaredField(typeof(SavedPropertyCache), "_netIdToPropertyNameMap")
                ?.GetValue(null) is List<string> names
                ? names.ToArray()
                : [];
        }

        private static int GetSavedPropertyNetIdBitSize()
        {
#if STS2_AT_LEAST_0_109_0
            return SavedPropertyCache.PropertyIdBitSize;
#else
            return SavedPropertyCache.NetIdBitSize;
#endif
        }

        private static byte[] Brotli(byte[] data)
        {
            using var output = new MemoryStream();
            using (var brotli = new BrotliStream(output, CompressionLevel.SmallestSize, true))
            {
                brotli.Write(data, 0, data.Length);
            }

            return output.ToArray();
        }

        internal static byte[]? EncodeWithinBudget(StateDivergenceSupplementPayload payload)
        {
            if (TryEncode(payload, out var encoded, out _))
                return encoded;

            var logs = payload.RecentLogs;
            if (logs is { Records.Count: > 0 })
            {
                byte[]? best = null;
                var low = 0;
                var high = logs.Records.Count;
                while (low <= high)
                {
                    var count = low + (high - low) / 2;
                    var candidate = payload with
                    {
                        RecentLogs = CreateRecentLogSnapshot([.. logs.Records.TakeLast(count)],
                            logs.TotalRecordCount - count),
                    };

                    if (TryEncode(candidate, out var candidateEncoded, out _))
                    {
                        best = candidateEncoded;
                        low = count + 1;
                    }
                    else
                    {
                        high = count - 1;
                    }
                }

                if (best != null)
                    return best;
            }

            var noLogs = logs == null
                ? payload
                : payload with
                {
                    RecentLogs = CreateRecentLogSnapshot(Array.Empty<StateDivergenceLogRecord>(),
                        logs.TotalRecordCount),
                };
            if (noLogs.OperationalContext != null)
            {
                var compactContext = noLogs with
                {
                    OperationalContext = noLogs.OperationalContext.ToWireSnapshot(16, 16, 12, 4),
                };
                if (TryEncode(compactContext, out encoded, out _))
                    return encoded;

                var minimalContext = noLogs with
                {
                    OperationalContext = noLogs.OperationalContext.ToWireSnapshot(0, 0, 12, 4),
                };
                if (TryEncode(minimalContext, out encoded, out _))
                    return encoded;

                noLogs = noLogs with { OperationalContext = null };
                if (TryEncode(noLogs, out encoded, out _))
                    return encoded;
            }

            if (noLogs.CustomChecksums != null)
            {
                var withoutFields = noLogs with
                {
                    CustomChecksums = noLogs.CustomChecksums.WithoutFields(),
                };
                if (TryEncode(withoutFields, out encoded, out _))
                    return encoded;

                var withoutCustom = noLogs with { CustomChecksums = null };
                if (TryEncode(withoutCustom, out encoded, out _))
                    return encoded;
            }

            return null;
        }

        internal static NetChecksumDiagnosticSnapshot SanitizeAndCapDecodedCustomChecksums(
            NetChecksumDiagnosticSnapshot source)
        {
            var sanitizer = new StateDivergenceAnonymizationSession();
            var remainingChars = NetChecksumWriter.MaxTotalDiagnosticChars;
            var contributions = new List<NetChecksumContributionDiagnostic>(
                Math.Min(source.Contributions.Count, RitsuLibNetChecksums.MaxContributions));
            var anyTrimmed = source.FieldsTrimmed;

            foreach (var entry in source.Contributions)
            {
                if (contributions.Count >= RitsuLibNetChecksums.MaxContributions)
                {
                    anyTrimmed = true;
                    break;
                }

                var modId = SanitizeBounded(entry.ModId, RitsuLibNetChecksums.MaxIdentifierBytes, sanitizer);
                var contributionId = SanitizeBounded(entry.ContributionId, RitsuLibNetChecksums.MaxIdentifierBytes,
                    sanitizer);
                var faultKind = string.IsNullOrWhiteSpace(entry.FaultKind)
                    ? null
                    : SanitizeBounded(entry.FaultKind, 64, sanitizer);
                var exceptionType = string.IsNullOrWhiteSpace(entry.FailureExceptionType)
                    ? null
                    : SanitizeBounded(entry.FailureExceptionType, 128, sanitizer);

                var fields = new List<NetChecksumFieldDiagnostic>(
                    Math.Min(entry.Fields.Count, NetChecksumWriter.MaxDiagnosticFieldsPerContribution));
                var entryTruncated = entry.FieldsTruncated;
                foreach (var field in entry.Fields)
                {
                    if (fields.Count >= NetChecksumWriter.MaxDiagnosticFieldsPerContribution)
                    {
                        entryTruncated = true;
                        break;
                    }

                    var key = SanitizeBounded(field.Key, RitsuLibNetChecksums.MaxIdentifierBytes, sanitizer);
                    var kind = SanitizeBounded(field.Kind, 32, sanitizer);
                    var value = SanitizeBounded(field.Value, NetChecksumWriter.MaxDiagnosticValueChars, sanitizer);
                    var cost = key.Length + kind.Length + value.Length;
                    if (cost > remainingChars)
                    {
                        entryTruncated = true;
                        anyTrimmed = true;
                        break;
                    }

                    remainingChars -= cost;
                    fields.Add(new(key, kind, value));
                }

                contributions.Add(new(
                    modId,
                    contributionId,
                    entry.SchemaVersion,
                    entry.Digest,
                    entry.Failed,
                    faultKind,
                    exceptionType,
                    fields,
                    entryTruncated));
            }

            return source with
            {
                Contributions = contributions,
                FieldsTrimmed = anyTrimmed,
            };
        }

        private static string SanitizeBounded(
            string? value,
            int maxChars,
            StateDivergenceAnonymizationSession sanitizer)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            var sanitized = StateDivergenceSanitizer.SanitizeText(value, sanitizer);
            var builder = new StringBuilder(Math.Min(sanitized.Length, maxChars));
            foreach (var ch in sanitized)
            {
                if (builder.Length >= maxChars)
                    break;

                builder.Append(char.IsControl(ch) ? ' ' : ch);
            }

            return builder.ToString();
        }

        private static bool TryEncode(
            StateDivergenceSupplementPayload payload,
            out byte[] encoded,
            out int compressedBytes)
        {
            var json = JsonSerializer.Serialize(ToWirePayload(payload), JsonOptions);
            var uncompressedBytes = Encoding.UTF8.GetByteCount(json);
            if ((uint)uncompressedBytes > RitsuLibSidecarWire.MaxPayloadBytes)
            {
                encoded = [];
                compressedBytes = 0;
                return false;
            }

            var compressed = Brotli(Encoding.UTF8.GetBytes(json));
            compressedBytes = compressed.Length;
            if (compressed.Length > MaxCompressedPayloadBytes)
            {
                encoded = [];
                return false;
            }

            encoded = compressed;
            return true;
        }

        private static StateDivergenceRecentLogSnapshot CreateRecentLogSnapshot(
            IReadOnlyList<RitsuDebugLogRecord> records,
            int droppedOldRecords)
        {
            return CreateRecentLogSnapshot([.. records.Select(CreateLogRecord)], droppedOldRecords);
        }

        private static StateDivergenceRecentLogSnapshot CreateRecentLogSnapshot(
            IReadOnlyList<StateDivergenceLogRecord> records,
            int droppedOldRecords)
        {
            return new(
                DateTimeOffset.UtcNow,
                records.Count + Math.Max(0, droppedOldRecords),
                records.Count,
                Math.Max(0, droppedOldRecords),
                records);
        }

        private static StateDivergenceLogRecord CreateLogRecord(RitsuDebugLogRecord record)
        {
            return new(
                record.Id,
                record.Timestamp,
                record.SeverityText,
                record.SeverityNumber,
                record.Body,
                EmptyToNull(record.Source),
                EmptyToNull(record.Category),
                EmptyToNull(record.LoggerName),
                EmptyToNull(record.CodeFilePath),
                EmptyToNull(record.CodeFunctionName),
                record.CodeLineNumber);
        }

        private static string? EmptyToNull(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private static byte[] Gunzip(byte[] data)
        {
            if (RitsuLibSidecarCompression.TryGunzip(data, out var decompressed))
                return decompressed;

            throw new InvalidDataException(
                $"The gzip supplement is invalid or exceeds {RitsuLibSidecarWire.MaxPayloadBytes} decompressed bytes.");
        }

        private static byte[] Unbrotli(ReadOnlySpan<byte> data)
        {
            if (RitsuLibSidecarCompression.TryBrotliDecompress(data, out var decompressed))
                return decompressed;

            throw new InvalidDataException(
                $"The Brotli supplement is invalid or exceeds {RitsuLibSidecarWire.MaxPayloadBytes} decompressed bytes.");
        }

        private static StateDivergenceSupplementPayloadV6 ToWirePayload(StateDivergenceSupplementPayload payload)
        {
            ContentModInventoryPayloadCodec.TryDecode(payload.LoadedMods, out var loadedMods);
            ContentModInventoryPayloadCodec.TryDecode(payload.ContentMods, out var contentMods);
            return new(
                payload.ChecksumId,
                payload.ChecksumValue,
                payload.SavedPropertyNetIdBitSize,
                payload.SavedPropertyMapHash,
                payload.SavedPropertyNames,
                payload.ModelDbHashUsesDeterministicCache,
                payload.SavedPropertyNetIdUsesDeterministicSort,
                ContentModInventoryPayloadCodec.Compact(loadedMods),
                ContentModInventoryPayloadCodec.Compact(contentMods),
                payload.Progress,
                payload.RecentLogs,
                payload.OperationalContext?.ToWireSnapshot(),
                payload.CustomChecksums,
                payload.CustomChecksumsEvicted);
        }

        private static StateDivergenceSupplementPayload? FromWirePayload(StateDivergenceSupplementPayloadV6? payload)
        {
            if (payload == null)
                return null;

            return new(
                payload.ChecksumId,
                payload.ChecksumValue,
                payload.SavedPropertyNetIdBitSize,
                payload.SavedPropertyMapHash,
                payload.SavedPropertyNames,
                payload.ModelDbHashUsesDeterministicCache,
                payload.SavedPropertyNetIdUsesDeterministicSort,
                ContentModInventoryPayloadCodec.Encode(ContentModInventoryPayloadCodec.Expand(payload.LoadedMods)),
                ContentModInventoryPayloadCodec.Encode(ContentModInventoryPayloadCodec.Expand(payload.ContentMods)),
                payload.Progress,
                payload.RecentLogs,
                payload.OperationalContext,
                payload.CustomChecksums,
                payload.CustomChecksumsEvicted);
        }

        private static uint StableHash(IEnumerable<string> values)
        {
            unchecked
            {
                var hash = 2166136261u;
                foreach (var value in values)
                {
                    foreach (var ch in value)
                    {
                        hash ^= ch;
                        hash *= 16777619u;
                    }

                    hash ^= 0xffu;
                    hash *= 16777619u;
                }

                return hash;
            }
        }

        private static StateDivergenceSupplementPayload? ConvertLegacyPayload(
            StateDivergenceSupplementPayloadV1? payload)
        {
            if (payload == null)
                return null;

            return new(
                payload.ChecksumId,
                payload.ChecksumValue,
                payload.SavedPropertyNetIdBitSize,
                payload.SavedPropertyMapHash,
                payload.SavedPropertyNames,
                null,
                null,
                null,
                payload.ContentMods == null ? null : ContentModInventoryPayloadCodec.Encode(payload.ContentMods),
                payload.Progress,
                null);
        }

        private sealed record StateDivergenceSupplementPayloadV1(
            uint ChecksumId,
            uint ChecksumValue,
            int SavedPropertyNetIdBitSize,
            uint SavedPropertyMapHash,
            IReadOnlyList<string> SavedPropertyNames,
            IReadOnlyList<ContentModInventoryEntry>? ContentMods,
            ProgressDiagnosticsSnapshot? Progress);
    }

    internal static class StateDivergenceSupplementStore
    {
        private const int MaxFallbackEntries = 16;
        private static readonly Lock SyncRoot = new();

        private static readonly AttachedState<NetFullCombatState, StateDivergenceSupplementPayload> PayloadsByState =
            new();

        private static readonly LinkedList<StateDivergenceSupplementPayload> FallbackPayloads = new();

        public static void StoreForState(NetFullCombatState state, StateDivergenceSupplementPayload payload)
        {
            ArgumentNullException.ThrowIfNull(state);
            ArgumentNullException.ThrowIfNull(payload);
            PayloadsByState.Remove(state);
            PayloadsByState.Add(state, payload);
        }

        public static void Store(StateDivergenceSupplementPayload payload)
        {
            ArgumentNullException.ThrowIfNull(payload);
            lock (SyncRoot)
            {
                while (FallbackPayloads.Count >= MaxFallbackEntries)
                    FallbackPayloads.RemoveFirst();

                FallbackPayloads.AddLast(payload);
            }
        }

        public static bool TryTakeForState(
            NetFullCombatState? state,
            NetChecksumData checksum,
            out StateDivergenceSupplementPayload payload)
        {
            if (state != null && PayloadsByState.TryGetValue(state, out var attached))
            {
                PayloadsByState.Remove(state);
                if (attached.ChecksumId == checksum.id && attached.ChecksumValue == checksum.checksum)
                {
                    payload = attached;
                    return true;
                }
            }

            return TryTake(checksum, out payload);
        }

        public static bool TryTake(NetChecksumData checksum, out StateDivergenceSupplementPayload payload)
        {
            lock (SyncRoot)
            {
                for (var node = FallbackPayloads.First; node != null; node = node.Next)
                {
                    if (node.Value.ChecksumId != checksum.id || node.Value.ChecksumValue != checksum.checksum)
                        continue;

                    payload = node.Value;
                    FallbackPayloads.Remove(node);
                    return true;
                }

                payload = null!;
                return false;
            }
        }
    }
}
