using System.Buffers.Binary;
using System.Text;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using STS2RitsuLib.Networking.MessageExtensions;
using STS2RitsuLib.Networking.Sidecar;
using STS2RitsuLib.RunData;
using STS2RitsuLib.RunData.Patches;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Networking.Checksums
{
    internal static class CombatReplayTailCoordinator
    {
        internal const string NetChecksumReplayExtensionId = "ritsulib.netChecksumReplay";
        internal const int NetChecksumReplayPayloadVersion = 1;
        private const int LegacyStringRunSavedDataVersion = 1;
        private const int MaxReplayChecksumEntries = 65536;
        private const int MaxPayloadBytes = (int)RitsuLibSidecarWire.MaxPayloadBytes;

        private static readonly Lock RegistrationLock = new();
        private static int _registered;
        private static bool _runSavedDataRegistered;
        private static bool _netChecksumReplayRegistered;

        private static readonly AttachedState<List<ReplayChecksumData>, NetChecksumReplayMetadata>
            ReplayMetadataByChecksumList = new();

        [ThreadStatic] private static Stack<CombatReplay>? _activeDeserializeTargets;

        internal static bool AreBuiltInReplayExtensionsRegistered =>
            Volatile.Read(ref _registered) != 0 &&
            Volatile.Read(ref _runSavedDataRegistered) &&
            Volatile.Read(ref _netChecksumReplayRegistered);

        internal static void EnsureRegistered()
        {
            if (Volatile.Read(ref _registered) != 0)
                return;

            lock (RegistrationLock)
            {
                if (_registered != 0)
                    return;

                var runSavedRegistered = RitsuNetMessageTailExtensions.TryRegisterBytes<CombatReplay>(
                    RunSavedDataPatchHelpers.TailExtensionId,
                    RunSavedDataPatchHelpers.PayloadVersion,
                    WriteRunSavedDataPayload,
                    ReadRunSavedDataPayload);
                var checksumRegistered = RitsuNetMessageTailExtensions.TryRegisterBytes<CombatReplay>(
                    NetChecksumReplayExtensionId,
                    NetChecksumReplayPayloadVersion,
                    WriteNetChecksumReplayPayload,
                    ReadNetChecksumReplayPayload);

                Volatile.Write(ref _runSavedDataRegistered, runSavedRegistered);
                Volatile.Write(ref _netChecksumReplayRegistered, checksumRegistered);
                Volatile.Write(ref _registered, 1);
            }
        }

        internal static void Serialize(CombatReplay replay, PacketWriter writer)
        {
            ArgumentNullException.ThrowIfNull(replay);
            ArgumentNullException.ThrowIfNull(writer);

            EnsureRegistered();
            var entries = RitsuNetMessageTailExtensions.CollectEntries(replay);
            switch (entries.Count)
            {
                case 0:
                    writer.ZeroByteRemainder();
                    return;
                case 1 when string.Equals(entries[0].ExtensionId, RunSavedDataPatchHelpers.TailExtensionId,
                    StringComparison.Ordinal):
                    RitsuNetMessageTailExtensions.WriteLegacySingleBytes(
                        writer,
                        entries[0].ExtensionId,
                        entries[0].Version,
                        entries[0].Payload);
                    return;
                default:
                    RitsuNetMessageTailExtensions.WriteCollectedEntries<CombatReplay>(writer, entries, true);
                    return;
            }
        }

        internal static void Deserialize(CombatReplay replay, PacketReader reader)
        {
            ArgumentNullException.ThrowIfNull(replay);
            ArgumentNullException.ThrowIfNull(reader);

            EnsureRegistered();
            var stack = _activeDeserializeTargets ??= new();
            stack.Push(replay);
            try
            {
                _ = RitsuNetMessageTailExtensions.ReadOrLegacySingleBytesCore<CombatReplay>(
                    reader,
                    RunSavedDataPatchHelpers.TailExtensionId,
                    RunSavedDataPatchHelpers.PayloadVersion,
                    LegacyStringRunSavedDataVersion,
                    (payload, wasLegacyString) => ApplyRunSavedData(replay, payload, wasLegacyString));
            }
            finally
            {
                stack.Pop();
            }
        }

        internal static bool TryGetReplayMetadata(
            List<ReplayChecksumData> checksumData,
            out NetChecksumReplayMetadata? metadata)
        {
            return ReplayMetadataByChecksumList.TryGetValue(checksumData, out metadata);
        }

        internal static void PropagateAnonymizedMetadata(CombatReplay original, CombatReplay anonymized)
        {
            if (original.serializableRun != null && anonymized.serializableRun != null)
                RunSavedDataRegistry.PropagateAnonymizedReplayDocument(
                    original.serializableRun,
                    anonymized.serializableRun);

            if (original.checksumData != null &&
                anonymized.checksumData != null &&
                ReplayMetadataByChecksumList.TryGetValue(original.checksumData, out var metadata))
            {
                ReplayMetadataByChecksumList.Remove(anonymized.checksumData);
                ReplayMetadataByChecksumList.Add(anonymized.checksumData, metadata);
            }
        }

        internal static byte[]? EncodeNetChecksumReplayPayload(
            CombatReplay replay,
            NetChecksumRegistrySnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(replay);
            ArgumentNullException.ThrowIfNull(snapshot);

            if (!snapshot.HasActiveContributions ||
                !snapshot.Manifest.AllContributionsReplaySafe ||
                snapshot.ManifestEncodeError != null ||
                snapshot.Manifest.EncodedBytes is not { Length: > 0 } manifestBytes)
                return null;

            var list = replay.checksumData;
            if (list is not { Count: > 0 })
                return null;

            if (list.Count > MaxReplayChecksumEntries)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] Omitting replay checksum metadata because replay has {list.Count} entries (max {MaxReplayChecksumEntries}).");
                return null;
            }

            var seenIds = new HashSet<uint>(list.Count);
            var entries = new List<(uint ChecksumId, ulong CombinedDigest)>(list.Count);
            var expectedManifestDigest = snapshot.Manifest.ManifestDigest;
            foreach (var item in list)
            {
                if (!seenIds.Add(item.checksumData.id))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetChecksums] Omitting replay checksum metadata because replay contains duplicate checksum ID {item.checksumData.id}.");
                    return null;
                }

                if (item.fullState == null ||
                    !NetChecksumRuntime.TryGetAttachedDigest(item.fullState, out var attached) ||
                    attached.ManifestDigest != expectedManifestDigest)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetChecksums] Omitting replay checksum metadata because checksum ID {item.checksumData.id} lacks a matching attached custom digest.");
                    return null;
                }

                entries.Add((item.checksumData.id, attached.CombinedDigest));
            }

            var rawSize = sizeof(int) + manifestBytes.Length + sizeof(int) +
                          entries.Count * (sizeof(uint) + sizeof(ulong));
            if (rawSize > MaxPayloadBytes)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] Omitting replay checksum metadata because uncompressed payload ({rawSize} bytes) exceeds {MaxPayloadBytes} bytes.");
                return null;
            }

            var raw = new byte[rawSize];
            var offset = 0;
            BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(offset, sizeof(int)), manifestBytes.Length);
            offset += sizeof(int);
            manifestBytes.CopyTo(raw.AsSpan(offset));
            offset += manifestBytes.Length;
            BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(offset, sizeof(int)), entries.Count);
            offset += sizeof(int);
            foreach (var (checksumId, combinedDigest) in entries)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(raw.AsSpan(offset, sizeof(uint)), checksumId);
                offset += sizeof(uint);
                BinaryPrimitives.WriteUInt64LittleEndian(raw.AsSpan(offset, sizeof(ulong)), combinedDigest);
                offset += sizeof(ulong);
            }

            var compressed = RitsuLibSidecarCompression.BrotliCompress(raw);
            if (compressed.Length is 0 or > MaxPayloadBytes)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] Omitting replay checksum metadata because compressed payload ({compressed.Length} bytes) is outside 1..{MaxPayloadBytes} bytes.");
                return null;
            }

            return compressed;
        }

        internal static NetChecksumReplayMetadata? DecodeNetChecksumReplayPayload(
            int version,
            ReadOnlySpan<byte> compressedPayload,
            IReadOnlyList<ReplayChecksumData> replayChecksumData)
        {
            if (version != NetChecksumReplayPayloadVersion)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] Unsupported replay checksum metadata version {version}.");
                return null;
            }

            if (!RitsuLibSidecarCompression.TryBrotliDecompress(compressedPayload, out var raw))
            {
                RitsuLibFramework.Logger.Warn(
                    "[NetChecksums] Failed to decompress replay checksum metadata.");
                return null;
            }

            try
            {
                var offset = 0;
                var manifestLength = ReadInt32(raw, ref offset, "manifestLength");
                if (manifestLength < 1 || manifestLength > NetChecksumManifestCodec.MaxEncodedManifestBytes ||
                    raw.Length - offset < manifestLength)
                    throw new InvalidDataException("Replay checksum manifest length is invalid.");

                var manifestOutcome = NetChecksumManifestCodec.Decode(
                    NetChecksumManifestCodec.WirePayloadVersion,
                    raw.AsSpan(offset, manifestLength));
                offset += manifestLength;
                if (manifestOutcome.Status != NetChecksumManifestReadStatus.Valid || manifestOutcome.Manifest == null)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetChecksums] Ignoring invalid replay checksum manifest: {manifestOutcome.ErrorDetail}");
                    return null;
                }

                var entryCount = ReadInt32(raw, ref offset, "entryCount");
                if (entryCount is < 1 or > MaxReplayChecksumEntries)
                    throw new InvalidDataException(
                        $"Replay checksum entry count {entryCount} is outside 1..{MaxReplayChecksumEntries}.");

                var remainingBytes = raw.Length - offset;
                var expectedBytes = (long)entryCount * (sizeof(uint) + sizeof(ulong));
                if (remainingBytes != expectedBytes)
                    throw new InvalidDataException(
                        $"Replay checksum entry table byte count mismatch (expected {expectedBytes}, got {remainingBytes}).");

                var digestsById = new Dictionary<uint, ulong>(entryCount);
                for (var i = 0; i < entryCount; i++)
                {
                    var checksumId = ReadUInt32(raw, ref offset, "checksumId");
                    var combinedDigest = ReadUInt64(raw, ref offset, "combinedDigest");
                    if (!digestsById.TryAdd(checksumId, combinedDigest))
                        throw new InvalidDataException(
                            $"Replay checksum metadata contains duplicate checksum ID {checksumId}.");
                }

                var isComplete = ValidateCompleteCoverage(replayChecksumData, digestsById);
                return new(manifestOutcome.Manifest, digestsById, isComplete);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] Failed to decode replay checksum metadata: {ex.Message}");
                return null;
            }
        }

        private static bool ValidateCompleteCoverage(
            IReadOnlyList<ReplayChecksumData> replayChecksumData,
            IReadOnlyDictionary<uint, ulong> digestsById)
        {
            if (replayChecksumData.Count == 0 || replayChecksumData.Count != digestsById.Count)
                return false;

            var seenReplayIds = new HashSet<uint>(replayChecksumData.Count);
            foreach (var entry in replayChecksumData)
            {
                if (!seenReplayIds.Add(entry.checksumData.id))
                    return false;
                if (!digestsById.ContainsKey(entry.checksumData.id))
                    return false;
            }

            return seenReplayIds.Count == digestsById.Count;
        }

        private static byte[]? WriteRunSavedDataPayload(CombatReplay replay)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsCombatReplayPairActive)
                return null;

            var payload = RunSavedDataRegistry.BuildPayloadFromSerializable(replay.serializableRun);
            return RunSavedDataPatchHelpers.EncodePayload(payload);
        }

        private static void ReadRunSavedDataPayload(int version, ReadOnlyMemory<byte> payload)
        {
            if (_activeDeserializeTargets is not { Count: > 0 } stack)
                return;

            var replay = stack.Peek();
            switch (version)
            {
                case RunSavedDataPatchHelpers.PayloadVersion:
                    ApplyRunSavedData(replay, payload.Span, false);
                    break;
                case LegacyStringRunSavedDataVersion:
                    ApplyRunSavedData(replay, payload.Span, true);
                    break;
                default:
                    RitsuLibFramework.Logger.Warn(
                        $"[RunSavedData] Unsupported CombatReplay RunSavedData payload version {version}.");
                    break;
            }
        }

        private static void ApplyRunSavedData(CombatReplay replay, ReadOnlySpan<byte> payload, bool wasLegacyString)
        {
            if (payload.IsEmpty)
                return;

            try
            {
                var json = wasLegacyString
                    ? Encoding.UTF8.GetString(payload)
                    : RunSavedDataPatchHelpers.DecodePayload(payload);
                if (!string.IsNullOrWhiteSpace(json))
                    RunSavedDataRegistry.AttachDocumentFromJson(replay.serializableRun, json);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[RunSavedData] Failed to read CombatReplay RunSavedData payload: {ex.Message}");
            }
        }

        private static byte[]? WriteNetChecksumReplayPayload(CombatReplay replay)
        {
            if (RitsuLibFramework.IsExecutionHalted || !NetChecksumSyncCapabilityAudit.IsReplayTailReady)
                return null;

            var snapshot = RitsuLibNetChecksums.DefaultRegistry.GetOrFreezeSnapshot();
            return EncodeNetChecksumReplayPayload(replay, snapshot);
        }

        private static void ReadNetChecksumReplayPayload(int version, ReadOnlyMemory<byte> payload)
        {
            if (RitsuLibFramework.IsExecutionHalted ||
                _activeDeserializeTargets is not { Count: > 0 } stack)
                return;

            var replay = stack.Peek();
            if (replay.checksumData == null)
                return;

            var metadata = DecodeNetChecksumReplayPayload(version, payload.Span, replay.checksumData);
            if (metadata == null)
                return;

            ReplayMetadataByChecksumList.Remove(replay.checksumData);
            ReplayMetadataByChecksumList.Add(replay.checksumData, metadata);
        }

        private static int ReadInt32(byte[] data, ref int offset, string fieldName)
        {
            if (data.Length - offset < sizeof(int))
                throw new InvalidDataException($"Missing {fieldName} in replay checksum metadata.");

            var value = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset, sizeof(int)));
            offset += sizeof(int);
            return value;
        }

        private static uint ReadUInt32(byte[] data, ref int offset, string fieldName)
        {
            if (data.Length - offset < sizeof(uint))
                throw new InvalidDataException($"Missing {fieldName} in replay checksum metadata.");

            var value = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, sizeof(uint)));
            offset += sizeof(uint);
            return value;
        }

        private static ulong ReadUInt64(byte[] data, ref int offset, string fieldName)
        {
            if (data.Length - offset < sizeof(ulong))
                throw new InvalidDataException($"Missing {fieldName} in replay checksum metadata.");

            var value = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(offset, sizeof(ulong)));
            offset += sizeof(ulong);
            return value;
        }
    }
}
