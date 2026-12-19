using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO.Hashing;
using System.Reflection;
using System.Text;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Networking.StateDivergence;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Networking.Checksums
{
    internal sealed class NetChecksumReentrancyException(string message) : InvalidOperationException(message);

    internal enum NetChecksumTrackerMode
    {
        VanillaOnly = 0,
        ActiveCustom = 1,
        ReplayVerified = 2,
    }

    internal sealed class NetChecksumTrackerRuntimeState
    {
        internal const int RingBufferCapacity = 24;

        private readonly Lock _syncRoot = new();
        private readonly List<RingEntry> _ring = new(RingBufferCapacity);
        private long _nextSequence;
        private bool _hasCapturedCustomChecksums;
        private bool _hasEvictedEntries;
        private uint _minRetainedChecksumId = uint.MaxValue;

        internal NetChecksumTrackerMode Mode { get; private set; }

        internal NetChecksumManifest? ActiveManifest { get; private set; }

        internal IReadOnlyDictionary<uint, ulong>? ReplayDigestsByChecksumId { get; private set; }

        internal void SetMode(
            NetChecksumTrackerMode mode,
            NetChecksumManifest? manifest = null,
            IReadOnlyDictionary<uint, ulong>? replayDigests = null)
        {
            lock (_syncRoot)
            {
                Mode = mode;
                ActiveManifest = manifest;
                ReplayDigestsByChecksumId = replayDigests;
            }
        }

        internal void GetModeSnapshot(
            out NetChecksumTrackerMode mode,
            out NetChecksumManifest? manifest,
            out IReadOnlyDictionary<uint, ulong>? replayDigests)
        {
            lock (_syncRoot)
            {
                mode = Mode;
                manifest = ActiveManifest;
                replayDigests = ReplayDigestsByChecksumId;
            }
        }

        internal long AddCapturedSnapshot(NetChecksumDiagnosticSnapshot snapshot)
        {
            lock (_syncRoot)
            {
                var sequence = ++_nextSequence;
                _hasCapturedCustomChecksums = true;
                if (_ring.Count >= RingBufferCapacity)
                {
                    _ring.RemoveAt(0);
                    _hasEvictedEntries = true;
                }

                _ring.Add(new(sequence, snapshot));
                _minRetainedChecksumId = _ring.Count > 0 ? _ring[0].Snapshot.ChecksumId : uint.MaxValue;
                return sequence;
            }
        }

        internal void UpdateFoldedChecksums(long sequence, uint vanillaChecksum, uint foldedChecksum)
        {
            lock (_syncRoot)
            {
                for (var i = _ring.Count - 1; i >= 0; i--)
                {
                    if (_ring[i].Sequence != sequence)
                        continue;

                    _ring[i] = _ring[i] with
                    {
                        Snapshot = _ring[i].Snapshot with
                        {
                            VanillaChecksum = vanillaChecksum,
                            FoldedChecksum = foldedChecksum,
                        },
                    };
                    return;
                }
            }
        }

        internal bool TryGetSnapshot(
            uint checksumId,
            uint foldedChecksum,
            out NetChecksumDiagnosticSnapshot? snapshot,
            out bool wasEvicted)
        {
            lock (_syncRoot)
            {
                for (var i = _ring.Count - 1; i >= 0; i--)
                {
                    var candidate = _ring[i].Snapshot;
                    if (candidate.ChecksumId != checksumId || candidate.FoldedChecksum != foldedChecksum)
                        continue;

                    snapshot = candidate;
                    wasEvicted = false;
                    return true;
                }

                snapshot = null;
                wasEvicted = _hasCapturedCustomChecksums && _hasEvictedEntries && checksumId < _minRetainedChecksumId;
                return false;
            }
        }

        private readonly record struct RingEntry(long Sequence, NetChecksumDiagnosticSnapshot Snapshot);
    }

    internal static class NetChecksumRuntime
    {
        private const BindingFlags InstanceFieldFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly byte[] CombinedDigestDomain = [.. "ritsulib.net.checksum.v1"u8];
        private static readonly byte[] FoldDomain = [.. "RLCS"u8];
        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private static readonly FieldInfo? TrackerNetServiceField =
            AccessTools.DeclaredField(typeof(ChecksumTracker), "_netService");

        private static readonly FieldInfo? TrackerRunStateField =
            AccessTools.DeclaredField(typeof(ChecksumTracker), "_runState");

        private static readonly FieldInfo? TrackerReplayChecksumsField =
            AccessTools.DeclaredField(typeof(ChecksumTracker), "_replayChecksums");

        private static readonly AttachedState<ChecksumTracker, NetChecksumTrackerRuntimeState> TrackerStates =
            new(static () => new());

        private static readonly AttachedState<NetFullCombatState, NetChecksumAttachedDigest> AttachedDigests = new();

        private static readonly ConcurrentDictionary<string, long> LastFaultReportTickByKey =
            new(StringComparer.Ordinal);

        private static readonly long FaultLogCooldownTicks = TimeSpan.FromSeconds(10).Ticks;

        [ThreadStatic] private static int _captureDepth;
        [ThreadStatic] private static Stack<CaptureExpectation>? _captureExpectationStack;
        [ThreadStatic] private static Stack<ReplayVerifyExpectation>? _replayVerifyStack;
        [ThreadStatic] private static Stack<ActiveFoldScope>? _activeFoldStack;

        internal static bool IsCapturingOnCurrentThread => _captureDepth > 0;

        internal static void InitializeTracker(ChecksumTracker tracker, INetGameService? netService)
        {
            ArgumentNullException.ThrowIfNull(tracker);
            var state = TrackerStates.GetOrCreate(tracker);
            if (RitsuLibFramework.IsExecutionHalted)
            {
                state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                return;
            }

            var snapshot = RitsuLibNetChecksums.DefaultRegistry.GetOrFreezeSnapshot();
            if (!snapshot.HasActiveContributions || snapshot.ManifestEncodeError != null)
            {
                state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                return;
            }

            var gameType = netService?.Type ?? NetGameType.None;
            switch (gameType)
            {
                case NetGameType.Host:
                    if (NetChecksumSyncCapabilityAudit.IsMultiplayerNegotiationReady)
                        state.SetMode(NetChecksumTrackerMode.ActiveCustom, snapshot.Manifest);
                    else
                        state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                    break;

                case NetGameType.Client:
                    if (netService != null &&
                        NetChecksumSyncCapabilityAudit.IsMultiplayerNegotiationReady &&
                        NetChecksumHandshakeService.IsClientNegotiatedForManifest(netService, snapshot.Manifest))
                        state.SetMode(NetChecksumTrackerMode.ActiveCustom, snapshot.Manifest);
                    else
                        state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                    break;

                case NetGameType.Singleplayer:
                    if (NetChecksumSyncCapabilityAudit.IsCaptureFoldingReady)
                        state.SetMode(NetChecksumTrackerMode.ActiveCustom, snapshot.Manifest);
                    else
                        state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                    break;

                default:
                    state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                    break;
            }
        }

        internal static void ConfigureReplayTracker(
            ChecksumTracker tracker,
            List<ReplayChecksumData>? replayChecksums)
        {
            ArgumentNullException.ThrowIfNull(tracker);
            var state = TrackerStates.GetOrCreate(tracker);
            if (RitsuLibFramework.IsExecutionHalted || replayChecksums == null)
            {
                state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                return;
            }

            var snapshot = RitsuLibNetChecksums.DefaultRegistry.GetOrFreezeSnapshot();
            if (!CombatReplayTailCoordinator.TryGetReplayMetadata(replayChecksums, out var metadata) ||
                metadata == null)
            {
                state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                return;
            }

            if (!NetChecksumSyncCapabilityAudit.IsReplayTailReady)
            {
                RitsuLibFramework.Logger.Warn(
                    "[NetChecksums] Replay contains custom checksum metadata, but replay tail capability is degraded; falling back to vanilla replay verification.");
                state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                return;
            }

            if (!metadata.IsComplete)
            {
                RitsuLibFramework.Logger.Warn(
                    "[NetChecksums] Replay custom checksum metadata is incomplete; falling back to vanilla replay verification.");
                state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                return;
            }

            if (!snapshot.HasActiveContributions)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] Replay recorded {metadata.Manifest.Contributions.Count} custom checksum contribution(s), but none are active locally; falling back to vanilla replay verification.");
                state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                return;
            }

            if (!snapshot.Manifest.AllContributionsReplaySafe)
            {
                RitsuLibFramework.Logger.Warn(
                    "[NetChecksums] One or more active custom checksum contributions are not marked replay-safe; falling back to vanilla replay verification.");
                state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                return;
            }

            if (!snapshot.Manifest.Matches(metadata.Manifest))
            {
                RitsuLibFramework.Logger.Warn(
                    "[NetChecksums] Replay custom checksum manifest does not match the active local manifest; falling back to vanilla replay verification.");
                state.SetMode(NetChecksumTrackerMode.VanillaOnly);
                return;
            }

            state.SetMode(NetChecksumTrackerMode.ReplayVerified, snapshot.Manifest, metadata.DigestsByChecksumId);
        }

        internal static void GuardAgainstReentrancy()
        {
            if (_captureDepth > 0)
                throw new NetChecksumReentrancyException(
                    "ChecksumTracker.GenerateChecksum cannot be called recursively while a custom net checksum callback is executing.");
        }

        internal static bool TryPushObtainCaptureExpectation(
            ChecksumTracker tracker,
            GameAction? action,
            out CaptureExpectation? pushed)
        {
            pushed = null;
            if (RitsuLibFramework.IsExecutionHalted)
                return false;

            if (!TrackerStates.TryGetValue(tracker, out var state))
            {
                InitializeTracker(tracker, TryReadNetService(tracker));
                if (!TrackerStates.TryGetValue(tracker, out state))
                    return false;
            }

            state.GetModeSnapshot(out var mode, out var manifest, out _);
            if (mode == NetChecksumTrackerMode.VanillaOnly || manifest == null || manifest.IsEmpty)
                return false;

            var snapshot = RitsuLibNetChecksums.DefaultRegistry.GetOrFreezeSnapshot();
            if (!snapshot.HasActiveContributions || !snapshot.Manifest.Matches(manifest))
                return false;

            var runState = TryReadRunState(tracker);
            if (runState == null)
                return false;

            pushed = new(tracker, state, runState, action, tracker.NextId, snapshot);
            (_captureExpectationStack ??= new()).Push(pushed);
            return true;
        }

        internal static void PopObtainCaptureExpectation(CaptureExpectation? pushed)
        {
            if (pushed == null || _captureExpectationStack is not { Count: > 0 } stack)
                return;

            if (ReferenceEquals(stack.Peek(), pushed))
                stack.Pop();
        }

        internal static void OnFromRunPrefix()
        {
            if (_captureExpectationStack is { Count: > 0 } stack)
                stack.Peek().FromRunDepth++;
        }

        internal static void OnFromRunPostfix(
            IRunState runState,
            GameAction? justFinishedAction,
            NetFullCombatState? result)
        {
            if (result == null || _captureExpectationStack is not { Count: > 0 } stack)
                return;

            var top = stack.Peek();
            if (top is { FromRunDepth: 1, Consumed: false, ExpectedState: null } &&
                ReferenceEquals(runState, top.RunState) &&
                ReferenceEquals(justFinishedAction, top.Action))
                top.ExpectedState = result;
        }

        internal static void OnFromRunFinalizer()
        {
            if (_captureExpectationStack is { Count: > 0 } stack && stack.Peek().FromRunDepth > 0)
                stack.Peek().FromRunDepth--;
        }

        internal static bool TryPushReplayVerifyExpectation(
            ChecksumTracker tracker,
            NetChecksumData localData,
            out ReplayVerifyExpectation? pushed)
        {
            pushed = null;
            if (RitsuLibFramework.IsExecutionHalted ||
                !TrackerStates.TryGetValue(tracker, out var state))
                return false;

            state.GetModeSnapshot(out var mode, out var manifest, out var replayDigests);
            if (mode != NetChecksumTrackerMode.ReplayVerified ||
                manifest == null ||
                replayDigests == null ||
                !replayDigests.TryGetValue(localData.id, out var recordedCombinedDigest))
                return false;

            if (TrackerReplayChecksumsField?.GetValue(tracker) is not List<ReplayChecksumData> replayList)
                return false;

            var index = replayList.FindIndex(entry => entry.checksumData.id == localData.id);
            if (index < 0 || replayList[index].fullState == null)
                return false;

            pushed = new(
                tracker,
                replayList[index].fullState,
                manifest.ManifestDigest,
                recordedCombinedDigest);
            (_replayVerifyStack ??= new()).Push(pushed);
            return true;
        }

        internal static void PopReplayVerifyExpectation(ReplayVerifyExpectation? pushed)
        {
            if (pushed == null || _replayVerifyStack is not { Count: > 0 } stack)
                return;

            if (ReferenceEquals(stack.Peek(), pushed))
                stack.Pop();
        }

        internal static bool TryBeginGenerateChecksumFold(
            ChecksumTracker tracker,
            NetFullCombatState state,
            out ActiveFoldScope? pushed)
        {
            pushed = null;
            if (RitsuLibFramework.IsExecutionHalted)
                return false;

            if (_captureExpectationStack is { Count: > 0 } captureStack)
            {
                var expectation = captureStack.Peek();
                if (!expectation.Consumed &&
                    ReferenceEquals(expectation.Tracker, tracker) &&
                    expectation.ExpectedState != null &&
                    ReferenceEquals(expectation.ExpectedState, state))
                {
                    expectation.Consumed = true;
                    var capture = CaptureSnapshot(
                        expectation.Snapshot,
                        new(expectation.RunState, expectation.Action, expectation.ChecksumId));
                    AttachDigest(state, new(expectation.Snapshot.Manifest.ManifestDigest, capture.CombinedDigest));
                    var sequence = expectation.TrackerState.AddCapturedSnapshot(capture.DiagnosticSnapshot);
                    pushed = new(
                        tracker,
                        state,
                        expectation.Snapshot.Manifest.ManifestDigest,
                        capture.CombinedDigest,
                        expectation.TrackerState,
                        sequence);
                    (_activeFoldStack ??= new()).Push(pushed);
                    return true;
                }
            }

            if (_replayVerifyStack is { Count: > 0 } replayStack)
            {
                var replayExpectation = replayStack.Peek();
                if (!replayExpectation.Consumed &&
                    ReferenceEquals(replayExpectation.Tracker, tracker) &&
                    ReferenceEquals(replayExpectation.ExpectedState, state))
                {
                    replayExpectation.Consumed = true;
                    pushed = new(
                        tracker,
                        state,
                        replayExpectation.ManifestDigest,
                        replayExpectation.CombinedDigest,
                        null,
                        null);
                    (_activeFoldStack ??= new()).Push(pushed);
                    return true;
                }
            }

            return false;
        }

        internal static void ApplyGenerateChecksumFold(
            ChecksumTracker tracker,
            NetFullCombatState state,
            ActiveFoldScope? pushed,
            ref uint checksum)
        {
            if (pushed == null || _activeFoldStack is not { Count: > 0 } stack)
                return;

            var top = stack.Peek();
            if (!ReferenceEquals(top, pushed) ||
                !ReferenceEquals(top.Tracker, tracker) ||
                !ReferenceEquals(top.ExpectedState, state))
                return;

            var vanilla = checksum;
            var folded = FoldChecksum(vanilla, top.ManifestDigest, top.CombinedDigest);
            if (top is { TrackerState: not null, RingSequence: { } ringSequence })
                top.TrackerState.UpdateFoldedChecksums(ringSequence, vanilla, folded);

            checksum = folded;
        }

        internal static void PopGenerateChecksumFold(ActiveFoldScope? pushed)
        {
            if (pushed == null || _activeFoldStack is not { Count: > 0 } stack)
                return;

            if (ReferenceEquals(stack.Peek(), pushed))
                stack.Pop();
        }

        internal static CaptureExecutionResult CaptureSnapshot(
            NetChecksumRegistrySnapshot registrySnapshot,
            NetChecksumContext context)
        {
            var contributions = registrySnapshot.Contributions;
            var remainingTotalBytes = RitsuLibNetChecksums.MaxTotalBytesPerChecksum;
            var remainingDiagnosticChars = NetChecksumWriter.MaxTotalDiagnosticChars;
            var sanitizerSession = new StateDivergenceAnonymizationSession();
            var digestEntries = new List<ContributionDigestEntry>(contributions.Count);
            var diagnosticContributions = new List<NetChecksumContributionDiagnostic>(contributions.Count);

            _captureDepth++;
            try
            {
                foreach (var contribution in contributions)
                {
                    var writer = new NetChecksumWriter(context);
                    try
                    {
                        contribution.Capture(context, writer);
                        var result = writer.FinalizeContribution(
                            contribution.Descriptor,
                            remainingTotalBytes,
                            sanitizerSession,
                            ref remainingDiagnosticChars);
                        remainingTotalBytes -= result.ConsumedBytes;
                        digestEntries.Add(new(contribution.Descriptor, false, result.Digest));
                        diagnosticContributions.Add(result.Diagnostic);
                    }
                    catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                    {
                        var faultKind = ClassifyFaultKind(ex, writer);
                        var faultDigest = NetChecksumWriter.ComputeFaultDigest(contribution.Descriptor, faultKind);
                        var simpleExceptionType = FormatSimpleExceptionTypeName(ex);
                        ReportContributionFault(contribution.Descriptor, faultKind, simpleExceptionType, ex);
                        digestEntries.Add(new(contribution.Descriptor, true, faultDigest));
                        diagnosticContributions.Add(new(
                            contribution.Descriptor.ModId,
                            contribution.Descriptor.ContributionId,
                            contribution.Descriptor.SchemaVersion,
                            faultDigest,
                            true,
                            faultKind.ToString(),
                            simpleExceptionType,
                            []));
                    }
                    finally
                    {
                        writer.Deactivate();
                    }
                }
            }
            finally
            {
                _captureDepth--;
            }

            var combinedDigest = ComputeCombinedDigest(registrySnapshot.Manifest.ManifestDigest, digestEntries);
            var diagnosticSnapshot = new NetChecksumDiagnosticSnapshot(
                registrySnapshot.Manifest.ProtocolVersion,
                context.ChecksumId,
                0U,
                0U,
                registrySnapshot.Manifest.ManifestDigest,
                combinedDigest,
                diagnosticContributions);
            return new(combinedDigest, diagnosticSnapshot);
        }

        internal static uint FoldChecksum(uint vanillaChecksum, ulong manifestDigest, ulong combinedDigest)
        {
            Span<byte> buffer = stackalloc byte[24];
            FoldDomain.CopyTo(buffer[..4]);
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(4, 4), vanillaChecksum);
            BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(8, 8), manifestDigest);
            BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(16, 8), combinedDigest);
            return XxHash32.HashToUInt32(buffer);
        }

        internal static void AttachDigest(NetFullCombatState state, NetChecksumAttachedDigest digest)
        {
            AttachedDigests.Remove(state);
            AttachedDigests.Add(state, digest);
        }

        internal static bool TryGetAttachedDigest(NetFullCombatState state, out NetChecksumAttachedDigest digest)
        {
            return AttachedDigests.TryGetValue(state, out digest!);
        }

        internal static void PropagateAnonymizedDigest(NetFullCombatState original, NetFullCombatState anonymized)
        {
            if (AttachedDigests.TryGetValue(original, out var digest))
                AttachDigest(anonymized, digest);
        }

        internal static bool TryGetFrozenDiagnosticSnapshot(
            ChecksumTracker? tracker,
            uint checksumId,
            uint foldedChecksum,
            out NetChecksumDiagnosticSnapshot? snapshot,
            out bool wasEvicted)
        {
            snapshot = null;
            wasEvicted = false;
            var target = tracker ?? TryGetActiveRunChecksumTracker();
            if (target == null || !TrackerStates.TryGetValue(target, out var state))
                return false;

            return state.TryGetSnapshot(checksumId, foldedChecksum, out snapshot, out wasEvicted);
        }

        internal static bool IsTrackerUsingCustomChecksums(ChecksumTracker? tracker)
        {
            var target = tracker ?? TryGetActiveRunChecksumTracker();
            if (target == null || !TrackerStates.TryGetValue(target, out var state))
                return false;

            state.GetModeSnapshot(out var mode, out _, out _);
            return mode != NetChecksumTrackerMode.VanillaOnly;
        }

        private static ulong ComputeCombinedDigest(
            ulong manifestDigest,
            IReadOnlyList<ContributionDigestEntry> entries)
        {
            using var stream = new MemoryStream(128 + entries.Count * 48);
            stream.Write(CombinedDigestDomain);
            WriteUInt64(stream, manifestDigest);
            WriteInt32(stream, entries.Count);
            foreach (var entry in entries)
            {
                WriteLengthPrefixedUtf8(stream, entry.Descriptor.ModId);
                WriteLengthPrefixedUtf8(stream, entry.Descriptor.ContributionId);
                WriteUInt16(stream, entry.Descriptor.SchemaVersion);
                stream.WriteByte(entry.Failed ? (byte)0x01 : (byte)0x00);
                WriteUInt64(stream, entry.Digest);
            }

            return XxHash64.HashToUInt64(stream.GetBuffer().AsSpan(0, (int)stream.Length));
        }

        private static NetChecksumFaultKind ClassifyFaultKind(Exception exception, NetChecksumWriter writer)
        {
            return exception switch
            {
                NetChecksumReentrancyException => NetChecksumFaultKind.Reentrancy,
                _ when writer.LastFaultKind != NetChecksumFaultKind.None => writer.LastFaultKind,
                ArgumentOutOfRangeException => NetChecksumFaultKind.LimitExceeded,
                ArgumentException => NetChecksumFaultKind.InvalidArgument,
                _ => NetChecksumFaultKind.CallbackException,
            };
        }

        private static string FormatSimpleExceptionTypeName(Exception exception)
        {
            var type = exception.GetType();
            var name = type.Name;
            var genericTick = name.IndexOf('`');
            if (genericTick > 0)
                name = name[..genericTick];

            return string.IsNullOrWhiteSpace(type.Namespace) ? name : $"{type.Namespace}.{name}";
        }

        private static void ReportContributionFault(
            NetChecksumContributionDescriptor descriptor,
            NetChecksumFaultKind faultKind,
            string simpleExceptionType,
            Exception exception)
        {
            var throttleKey = $"{descriptor.ModId}|{descriptor.ContributionId}|{faultKind}|{simpleExceptionType}";
            var nowTicks = DateTime.UtcNow.Ticks;
            if (LastFaultReportTickByKey.TryGetValue(throttleKey, out var previousTicks) &&
                nowTicks - previousTicks < FaultLogCooldownTicks)
                return;

            LastFaultReportTickByKey[throttleKey] = nowTicks;
            var summary =
                $"Custom net checksum contribution '{descriptor.ModId}/{descriptor.ContributionId}' failed ({faultKind}, {simpleExceptionType}): {exception.GetBaseException().Message}";
            RitsuLibFramework.Logger.ErrorNoTrace($"[NetChecksums] {summary}");
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Error,
                RitsuDiagnosticCategory.RuntimeException,
                RitsuDiagnosticConfidence.High,
                false,
                $"net_checksum_contribution_fault|{descriptor.ModId}|{descriptor.ContributionId}|{faultKind}",
                "RitsuLibNetChecksums",
                $"Custom checksum contribution failed ({descriptor.ModId}/{descriptor.ContributionId})",
                summary,
                descriptor.ModId));
        }

        private static INetGameService? TryReadNetService(ChecksumTracker tracker)
        {
            return TrackerNetServiceField?.GetValue(tracker) as INetGameService;
        }

        private static IRunState? TryReadRunState(ChecksumTracker tracker)
        {
            return TrackerRunStateField?.GetValue(tracker) as IRunState;
        }

        private static ChecksumTracker? TryGetActiveRunChecksumTracker()
        {
            try
            {
                return RunManager.Instance?.ChecksumTracker;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static void WriteUInt16(Stream stream, ushort value)
        {
            Span<byte> buf = stackalloc byte[sizeof(ushort)];
            BinaryPrimitives.WriteUInt16LittleEndian(buf, value);
            stream.Write(buf);
        }

        private static void WriteInt32(Stream stream, int value)
        {
            Span<byte> buf = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(buf, value);
            stream.Write(buf);
        }

        private static void WriteUInt64(Stream stream, ulong value)
        {
            Span<byte> buf = stackalloc byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64LittleEndian(buf, value);
            stream.Write(buf);
        }

        private static void WriteLengthPrefixedUtf8(Stream stream, string value)
        {
            var bytes = StrictUtf8.GetBytes(value);
            WriteInt32(stream, bytes.Length);
            stream.Write(bytes);
        }

        internal sealed class CaptureExpectation(
            ChecksumTracker tracker,
            NetChecksumTrackerRuntimeState trackerState,
            IRunState runState,
            GameAction? action,
            uint checksumId,
            NetChecksumRegistrySnapshot snapshot)
        {
            internal ChecksumTracker Tracker { get; } = tracker;
            internal NetChecksumTrackerRuntimeState TrackerState { get; } = trackerState;
            internal IRunState RunState { get; } = runState;
            internal GameAction? Action { get; } = action;
            internal uint ChecksumId { get; } = checksumId;
            internal NetChecksumRegistrySnapshot Snapshot { get; } = snapshot;
            internal NetFullCombatState? ExpectedState { get; set; }
            internal int FromRunDepth { get; set; }
            internal bool Consumed { get; set; }
        }

        internal sealed class ReplayVerifyExpectation(
            ChecksumTracker tracker,
            NetFullCombatState expectedState,
            ulong manifestDigest,
            ulong combinedDigest)
        {
            internal ChecksumTracker Tracker { get; } = tracker;
            internal NetFullCombatState ExpectedState { get; } = expectedState;
            internal ulong ManifestDigest { get; } = manifestDigest;
            internal ulong CombinedDigest { get; } = combinedDigest;
            internal bool Consumed { get; set; }
        }

        internal sealed class ActiveFoldScope(
            ChecksumTracker tracker,
            NetFullCombatState expectedState,
            ulong manifestDigest,
            ulong combinedDigest,
            NetChecksumTrackerRuntimeState? trackerState,
            long? ringSequence)
        {
            internal ChecksumTracker Tracker { get; } = tracker;
            internal NetFullCombatState ExpectedState { get; } = expectedState;
            internal ulong ManifestDigest { get; } = manifestDigest;
            internal ulong CombinedDigest { get; } = combinedDigest;
            internal NetChecksumTrackerRuntimeState? TrackerState { get; } = trackerState;
            internal long? RingSequence { get; } = ringSequence;
        }

        internal readonly record struct CaptureExecutionResult(
            ulong CombinedDigest,
            NetChecksumDiagnosticSnapshot DiagnosticSnapshot);

        private readonly record struct ContributionDigestEntry(
            NetChecksumContributionDescriptor Descriptor,
            bool Failed,
            ulong Digest);
    }
}
