using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Connection;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game.Checksums;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Networking.Checksums.Patches;
using STS2RitsuLib.Networking.JoinDiagnostics;
using STS2RitsuLib.Networking.MessageExtensions;
using STS2RitsuLib.Networking.Sidecar;
using STS2RitsuLib.Networking.StateDivergence.Patches;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.RunData.Patches;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Networking.Checksums
{
    internal static class NetChecksumPatchIds
    {
        internal const string InitialGameInfoSerialize = "join_failure_diagnostics_initial_game_info_bus_serialize";
        internal const string ClientLobbyJoinRequestSerialize = "ritsulib_net_checksum_client_lobby_join_bus_serialize";
        internal const string ClientLoadJoinRequestSerialize = "ritsulib_net_checksum_client_load_join_bus_serialize";
        internal const string ClientRejoinRequestSerialize = "ritsulib_net_checksum_client_rejoin_bus_serialize";

        internal const string HostOnPacketReceived = "ritsulib_net_checksum_host_on_packet_received";
        internal const string ClientOnPacketReceived = "ritsulib_net_checksum_client_on_packet_received";
        internal const string HostOnPeerConnected = "ritsulib_net_checksum_host_on_peer_connected";
        internal const string HostOnPeerDisconnected = "ritsulib_net_checksum_host_on_peer_disconnected";
        internal const string ClientLifecycleReset = "ritsulib_net_checksum_client_lifecycle_reset";
        internal const string BusSendMessageToAllHandlers = "ritsulib_net_checksum_bus_send_to_all_handlers";
        internal const string JoinFlowHandleInitialGameInfo = "ritsulib_net_checksum_join_flow_initial_info";
        internal const string JoinFlowLifecycleTimeout = "ritsulib_net_checksum_join_flow_timeout";
        internal const string StartRunLobbyJoinRequest = "ritsulib_net_checksum_start_run_lobby_join_request";
        internal const string LoadRunLobbyJoinRequest = "ritsulib_net_checksum_load_run_lobby_join_request";
        internal const string RunLobbyRejoinRequest = "ritsulib_net_checksum_run_lobby_rejoin_request";
        internal const string HostInitialInfoFailClosed = "ritsulib_net_checksum_host_initial_info_fail_closed";
        internal const string LoadRunLobbyEarlyDisconnect = "ritsulib_net_checksum_load_run_lobby_early_disconnect";
        internal const string StartRunLobbyEarlyDisconnect = "ritsulib_net_checksum_start_run_lobby_early_disconnect";

        internal const string ChecksumTrackerCtor = "ritsulib_net_checksum_tracker_ctor";
        internal const string ChecksumTrackerPublicReentrancy = "ritsulib_net_checksum_tracker_reentrancy";
        internal const string ChecksumTrackerObtain = "ritsulib_net_checksum_tracker_obtain";
        internal const string ChecksumTrackerGenerate = "ritsulib_net_checksum_tracker_generate";
        internal const string NetFullCombatStateFromRun = "ritsulib_net_checksum_full_state_from_run";

        internal const string NetFullCombatStateAnonymized = "ritsulib_net_checksum_full_state_anonymized";
        internal const string CombatReplayAnonymized = "ritsulib_net_checksum_combat_replay_anonymized";
        internal const string ChecksumTrackerLoadReplay = "ritsulib_net_checksum_tracker_load_replay";
        internal const string ChecksumTrackerCheckReplay = "ritsulib_net_checksum_tracker_check_replay";

        internal const string ChecksumTrackerCompareChecksums = "ritsulib_net_checksum_compare_checksums_supplement";
    }

    internal static class NetChecksumSyncCapabilityAudit
    {
        private static CapabilitySnapshot _snapshot = CapabilitySnapshot.Unavailable("Not initialized.");
        private static readonly Lock ReportLock = new();
        private static readonly HashSet<string> ReportedKeys = new(StringComparer.Ordinal);

        internal static bool IsMultiplayerNegotiationReady =>
            !RitsuLibFramework.IsExecutionHalted && Volatile.Read(ref _snapshot).MultiplayerNegotiationReady;

        internal static bool IsCaptureFoldingReady =>
            !RitsuLibFramework.IsExecutionHalted && Volatile.Read(ref _snapshot).CaptureFoldingReady;

        internal static bool IsReplayTailReady =>
            !RitsuLibFramework.IsExecutionHalted && Volatile.Read(ref _snapshot).ReplayTailReady;

        internal static bool IsDiagnosticsReady =>
            !RitsuLibFramework.IsExecutionHalted && Volatile.Read(ref _snapshot).DiagnosticsReady;

        internal static string? MultiplayerMissingReason => Volatile.Read(ref _snapshot).MultiplayerReason;

        internal static void RefreshFromPatcher(ModPatcher corePatcher)
        {
            ArgumentNullException.ThrowIfNull(corePatcher);

            var missingCapture = new List<string>();
            CheckStatic<NetChecksumTrackerCtorPatch>(corePatcher, missingCapture);
            CheckStatic<NetChecksumTrackerPublicReentrancyPatch>(corePatcher, missingCapture);
            CheckStatic<NetChecksumTrackerObtainPatch>(corePatcher, missingCapture);
            CheckStatic<NetChecksumTrackerGeneratePatch>(corePatcher, missingCapture);
            CheckStatic<NetChecksumFullStateFromRunPatch>(corePatcher, missingCapture);

            var missingMultiplayer = new List<string>(missingCapture);
            if (!NetChecksumHandshakeService.AreManifestExtensionsRegistered)
                missingMultiplayer.Add("net_checksum_manifest_tail_registrations");
            CheckStatic<RitsuNetMessageBusTailDeserializePatch>(corePatcher, missingMultiplayer);
            if (!RitsuNetMessageBusTailPatches.IsMessageTailActive<InitialGameInfoMessage>())
                missingMultiplayer.Add(NetChecksumPatchIds.InitialGameInfoSerialize);
            if (!RitsuNetMessageBusTailPatches.IsMessageTailActive<ClientLobbyJoinRequestMessage>())
                missingMultiplayer.Add(NetChecksumPatchIds.ClientLobbyJoinRequestSerialize);
            if (!RitsuNetMessageBusTailPatches.IsMessageTailActive<ClientLoadJoinRequestMessage>())
                missingMultiplayer.Add(NetChecksumPatchIds.ClientLoadJoinRequestSerialize);
            if (!RitsuNetMessageBusTailPatches.IsMessageTailActive<ClientRejoinRequestMessage>())
                missingMultiplayer.Add(NetChecksumPatchIds.ClientRejoinRequestSerialize);

            CheckStatic<NetChecksumHostOnPacketReceivedPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumClientOnPacketReceivedPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumHostOnPeerConnectedPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumHostOnPeerDisconnectedPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumClientLifecycleResetPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumBusSendMessageToAllHandlersPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumJoinFlowInitialGameInfoPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumStartRunLobbyJoinRequestPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumLoadRunLobbyJoinRequestPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumRunLobbyRejoinRequestPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumHostInitialInfoFailClosedPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumLoadRunLobbyEarlyDisconnectPatch>(corePatcher, missingMultiplayer);
            CheckStatic<NetChecksumStartRunLobbyEarlyDisconnectPatch>(corePatcher, missingMultiplayer);

            var missingReplay = new List<string>(missingCapture);
            if (!CombatReplayTailCoordinator.AreBuiltInReplayExtensionsRegistered)
                missingReplay.Add("combat_replay_tail_registrations");
            if (!RunSavedDataSyncCapabilityAudit.IsCombatReplayPairActive)
                missingReplay.Add("combat_replay_serialize_deserialize_pair");
            CheckStatic<NetChecksumFullStateAnonymizedPatch>(corePatcher, missingReplay);
            CheckStatic<NetChecksumCombatReplayAnonymizedPatch>(corePatcher, missingReplay);
            CheckStatic<NetChecksumTrackerLoadReplayPatch>(corePatcher, missingReplay);
            CheckStatic<NetChecksumTrackerCheckReplayPatch>(corePatcher, missingReplay);

            var missingDiagnostics = new List<string>();
            if (!RitsuNetMessageBusTailPatches.IsMessageTailActive<StateDivergenceMessage>())
                missingDiagnostics.Add("state_divergence_supplement_bus_serialize");
            CheckStatic<NetChecksumCompareChecksumsSupplementPatch>(corePatcher, missingDiagnostics);
            CheckStatic<StateDivergenceDiagnosticsLogPatch>(corePatcher, missingDiagnostics);

            var next = new CapabilitySnapshot(
                missingMultiplayer.Count == 0,
                missingCapture.Count == 0,
                missingReplay.Count == 0,
                missingDiagnostics.Count == 0,
                missingMultiplayer.Count == 0
                    ? null
                    : $"Missing required net checksum negotiation patch(es): {string.Join(", ", missingMultiplayer)}",
                missingReplay.Count == 0
                    ? null
                    : $"Missing required net checksum replay patch(es): {string.Join(", ", missingReplay)}",
                missingDiagnostics.Count == 0
                    ? null
                    : $"Missing required net checksum divergence diagnostics patch(es): {string.Join(", ", missingDiagnostics)}");
            Volatile.Write(ref _snapshot, next);

            if (!next.MultiplayerNegotiationReady)
                ReportDegradedOnce("multiplayer_negotiation", next.MultiplayerReason!);
            if (!next.ReplayTailReady)
                ReportDegradedOnce("replay_tail", next.ReplayReason!);
            if (!next.DiagnosticsReady)
                ReportDegradedOnce("diagnostics", next.DiagnosticsReason!);
        }

        internal static void ClearOnHalt()
        {
            Volatile.Write(ref _snapshot, CapabilitySnapshot.Unavailable("Framework execution is halted."));
        }

        internal static void ReportActiveFeatureBlockedOnce(string reason)
        {
            lock (ReportLock)
            {
                if (!ReportedKeys.Add("active_blocked|" + reason))
                    return;
            }

            RitsuLibFramework.Logger.ErrorNoTrace($"[NetChecksums] {reason}");
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Error,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.High,
                false,
                "net_checksum_capability_degraded",
                "NetChecksumSyncCapabilityAudit",
                "Custom net checksums blocked: required capability unavailable",
                reason));
        }

        private static void CheckStatic<TPatch>(ModPatcher patcher, ICollection<string> missing)
            where TPatch : IPatchMethod
        {
            var patchInfos = IPatchMethod.CreatePatchInfos<TPatch>();
            if (patchInfos.Length == 0)
            {
                missing.Add(TPatch.PatchId);
                return;
            }

            foreach (var patchInfo in patchInfos)
            {
                if (patchInfo.IgnoreIfTargetMissing)
                    continue;

                if (!patcher.TryGetPatchApplyState(new(PatchRegistrationKind.Static, patchInfo.Id), out var state) ||
                    state != PatchApplyState.Applied)
                    missing.Add(patchInfo.Id);
            }
        }

        private static void ReportDegradedOnce(string key, string reason)
        {
            lock (ReportLock)
            {
                if (!ReportedKeys.Add(key))
                    return;
            }

            RitsuLibFramework.Logger.Warn($"[NetChecksums] {reason}");
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.Medium,
                false,
                $"net_checksum_capability_degraded|{key}",
                "NetChecksumSyncCapabilityAudit",
                "Net checksum capability degraded",
                reason));
        }

        private sealed record CapabilitySnapshot(
            bool MultiplayerNegotiationReady,
            bool CaptureFoldingReady,
            bool ReplayTailReady,
            bool DiagnosticsReady,
            string? MultiplayerReason,
            string? ReplayReason,
            string? DiagnosticsReason)
        {
            internal static CapabilitySnapshot Unavailable(string reason)
            {
                return new(false, false, false, false, reason, reason, reason);
            }
        }
    }

    internal enum PeerAdmissionState
    {
        Pending = 0,
        Negotiated = 1,
    }

    internal sealed class PeerConnectionToken(ulong peerId, long generation)
    {
        internal ulong PeerId { get; } = peerId;

        internal long Generation { get; } = generation;

        internal PeerAdmissionState State { get; set; } = PeerAdmissionState.Pending;
    }

    internal readonly record struct HostAdmissionCheckState(
        NetHostGameService? HostService,
        PeerConnectionToken? Token,
        ulong TransportSenderId);

    internal static class NetChecksumHandshakeService
    {
        internal const string ManifestExtensionId = "ritsulib.netChecksumManifest";
        internal const int MaxHandshakePacketBytes = 256 * 1024;
        internal const int StageTimeoutMs = 15_000;
        internal const int OverallJoinTimeoutMs = 30_000;

        private const string HostMismatchDebugReason =
            "Net checksum mismatch. Match RitsuLib and gameplay mods with host.";

        private static readonly FieldInfo? JoinFlowConnectCompletionField =
            AccessTools.DeclaredField(typeof(JoinFlow), "_connectCompletion");

        private static readonly FieldInfo? JoinFlowJoinCompletionField =
            AccessTools.DeclaredField(typeof(JoinFlow), "_joinCompletion");

        private static readonly FieldInfo? JoinFlowLoadJoinCompletionField =
            AccessTools.DeclaredField(typeof(JoinFlow), "_loadJoinCompletion");

        private static readonly FieldInfo? JoinFlowRejoinCompletionField =
            AccessTools.DeclaredField(typeof(JoinFlow), "_rejoinCompletion");

        private static readonly ConstructorInfo? NetErrorInfoFromFailureReasonCtor =
            typeof(NetErrorInfo).GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                null,
                [typeof(ConnectionFailureReason), typeof(ConnectionFailureExtraInfo)],
                null);

        private static readonly ConstructorInfo? NetErrorInfoFromNetErrorCtor =
            typeof(NetErrorInfo).GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                null,
                [typeof(NetError), typeof(bool)],
                null);

#if STS2_AT_LEAST_0_113_0
        private static readonly FieldInfo? JoinFlowInitializerField =
            AccessTools.DeclaredField(typeof(JoinFlow), "_initializer");
#endif

        private static readonly Lock RegistrationLock = new();
        private static int _registered;
        private static bool _allManifestExtensionsRegistered;

        private static readonly AttachedState<INetGameService, HostSessionState> HostSessions =
            new(static () => new());

        private static readonly AttachedState<INetGameService, ClientSessionState> ClientSessions =
            new(static () => new());

        private static readonly AttachedState<INetMessage, NetChecksumEnvelope> MessageEnvelopes = new();
        private static readonly AttachedState<INetGameService, WeakReference<JoinFlow>> ActiveJoinFlowByClient = new();

        [ThreadStatic] private static Stack<TransportReceiveFrame>? _transportFrames;
        [ThreadStatic] private static Stack<DispatchMessageFrame>? _dispatchFrames;
        [ThreadStatic] private static NetChecksumManifestReadOutcome? _pendingReadManifestOutcome;

        internal static bool AreManifestExtensionsRegistered =>
            Volatile.Read(ref _registered) != 0 && Volatile.Read(ref _allManifestExtensionsRegistered);

        internal static void EnsureRegistered()
        {
            if (Volatile.Read(ref _registered) != 0)
                return;

            lock (RegistrationLock)
            {
                if (_registered != 0)
                    return;

                var initialOk = RitsuNetMessageTailExtensions.TryRegisterRequiredResultBytes<InitialGameInfoMessage>(
                    ManifestExtensionId,
                    NetChecksumManifestCodec.WirePayloadVersion,
                    static _ => WriteLocalManifest(),
                    ReadManifestPayload,
                    static _ => HasPendingLocalManifest());
                var lobbyJoinOk =
                    RitsuNetMessageTailExtensions.TryRegisterRequiredResultBytes<ClientLobbyJoinRequestMessage>(
                        ManifestExtensionId,
                        NetChecksumManifestCodec.WirePayloadVersion,
                        static _ => WriteLocalManifest(),
                        ReadManifestPayload,
                        static _ => HasPendingLocalManifest());
                var loadJoinOk =
                    RitsuNetMessageTailExtensions.TryRegisterRequiredResultBytes<ClientLoadJoinRequestMessage>(
                        ManifestExtensionId,
                        NetChecksumManifestCodec.WirePayloadVersion,
                        static _ => WriteLocalManifest(),
                        ReadManifestPayload,
                        static _ => HasPendingLocalManifest());
                var rejoinOk =
                    RitsuNetMessageTailExtensions.TryRegisterRequiredResultBytes<ClientRejoinRequestMessage>(
                        ManifestExtensionId,
                        NetChecksumManifestCodec.WirePayloadVersion,
                        static _ => WriteLocalManifest(),
                        ReadManifestPayload,
                        static _ => HasPendingLocalManifest());

                Volatile.Write(ref _allManifestExtensionsRegistered,
                    initialOk && lobbyJoinOk && loadJoinOk && rejoinOk);
                Volatile.Write(ref _registered, 1);
            }
        }

        internal static bool HasPendingLocalManifest()
        {
            var snapshot = RitsuLibNetChecksums.DefaultRegistry.GetOrFreezeSnapshot();
            return snapshot.HasActiveContributions || snapshot.ManifestEncodeError != null;
        }

        internal static RequiredTailWriteResult WriteLocalManifest()
        {
            return BuildManifestWriteResult(RitsuLibNetChecksums.DefaultRegistry.GetOrFreezeSnapshot());
        }

        internal static RequiredTailWriteResult BuildManifestWriteResult(NetChecksumRegistrySnapshot snapshot)
        {
            if (!snapshot.HasActiveContributions)
                return RequiredTailWriteResult.Omit();

            if (snapshot.ManifestEncodeError != null || snapshot.Manifest.EncodedBytes is not { Length: > 0 } encoded)
                return RequiredTailWriteResult.Failed(
                    snapshot.ManifestEncodeError ?? "Active net checksum manifest bytes are unavailable.");

            return RequiredTailWriteResult.FromBytes(encoded);
        }

        internal static void OnBeforeMessageTailRead()
        {
            _pendingReadManifestOutcome = null;
        }

        internal static void ReadManifestPayload(int version, ReadOnlyMemory<byte> payload)
        {
            _pendingReadManifestOutcome = NetChecksumManifestCodec.Decode(version, payload.Span);
        }

        internal static void OnAfterMessageTailRead(
            INetMessage boxedMessage,
            ulong? overrideSenderId,
            TailContainerReadStatus containerStatus)
        {
            var manifestOutcome = containerStatus == TailContainerReadStatus.Invalid
                ? NetChecksumManifestReadOutcome.Invalid("Malformed message tail container.")
                : _pendingReadManifestOutcome ?? NetChecksumManifestReadOutcome.Absent;
            _pendingReadManifestOutcome = null;

            INetGameService? netService = null;
            ulong? transportSenderId = null;
            long generation = 0;
            if (_transportFrames is { Count: > 0 } frames)
            {
                var frame = frames.Peek();
                netService = frame.NetService;
                transportSenderId = frame.TransportSenderId;
                generation = frame.ConnectionGeneration;
            }

            var envelope = new NetChecksumEnvelope(
                netService,
                transportSenderId,
                overrideSenderId,
                generation,
                containerStatus,
                manifestOutcome);
            MessageEnvelopes.Remove(boxedMessage);
            MessageEnvelopes.Add(boxedMessage, envelope);
        }

        internal static bool TryGetEnvelope(INetMessage boxedMessage, out NetChecksumEnvelope? envelope)
        {
            return MessageEnvelopes.TryGetValue(boxedMessage, out envelope);
        }

        internal static bool TryGetCurrentDispatchMessage(
            out INetMessage? boxedMessage,
            out NetChecksumEnvelope? envelope)
        {
            if (_dispatchFrames is { Count: > 0 } frames)
            {
                var top = frames.Peek();
                boxedMessage = top.BoxedMessage;
                envelope = top.Envelope;
                return true;
            }

            boxedMessage = null;
            envelope = null;
            return false;
        }

        internal static void PushTransportReceiveFrame(INetGameService netService, ulong transportSenderId)
        {
            long generation = 0;
            if (netService is NetHostGameService hostService &&
                TryGetActivePeerToken(hostService, transportSenderId, out var token) &&
                token != null)
                generation = token.Generation;

            (_transportFrames ??= new()).Push(new(netService, transportSenderId, generation));
        }

        internal static void PopTransportReceiveFrame()
        {
            if (_transportFrames is { Count: > 0 } frames)
                frames.Pop();
        }

        internal static void OnHostPeerConnected(NetHostGameService hostService, ulong peerId)
        {
            var state = HostSessions.GetOrCreate(hostService);
            state.AllocateToken(peerId);
        }

        internal static void OnHostPeerDisconnected(NetHostGameService hostService, ulong peerId)
        {
            if (HostSessions.TryGetValue(hostService, out var state))
                state.RemoveToken(peerId);
        }

        internal static void OnClientConnectionReset(INetGameService clientService)
        {
            if (ClientSessions.TryGetValue(clientService, out var state))
                state.Reset();
        }

        internal static bool IsClientNegotiatedForManifest(INetGameService clientService, NetChecksumManifest manifest)
        {
            return ClientSessions.TryGetValue(clientService, out var state) &&
                   state.IsNegotiatedFor(manifest);
        }

        internal static bool OnBeforeDispatchMessage(
            INetMessage boxedMessage,
            ulong senderId,
            out DispatchMessageFrame? pushed)
        {
            MessageEnvelopes.TryGetValue(boxedMessage, out var envelope);
            pushed = new(boxedMessage, envelope);
            (_dispatchFrames ??= new()).Push(pushed);

            if (!IsClientJoinRequestMessage(boxedMessage))
                return true;

            if (envelope?.NetService is not NetHostGameService hostService)
                return true;

            if (!envelope.TransportSenderId.HasValue)
                return true;

            var transportSenderId = envelope.TransportSenderId.Value;
            if (!TryGetActivePeerToken(hostService, transportSenderId, out var activeToken) ||
                activeToken == null ||
                activeToken.Generation != envelope.ConnectionGeneration)
            {
                RitsuLibFramework.Logger.Info(
                    $"[NetChecksums] Dropped stale buffered {boxedMessage.GetType().Name} from peer {transportSenderId} (message generation {envelope.ConnectionGeneration}, active {activeToken?.Generation ?? 0}).");
                return false;
            }

            if (!envelope.OverrideSenderId.HasValue ||
                envelope.OverrideSenderId.Value != transportSenderId ||
                senderId != transportSenderId)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] Rejected {boxedMessage.GetType().Name} with mismatched sender ID (transport={transportSenderId}, header={envelope.OverrideSenderId}, dispatch={senderId}).");
                DisconnectHostPeerIfGenerationMatches(
                    hostService,
                    transportSenderId,
                    activeToken.Generation,
                    NetError.InvalidJoin,
                    null);
                return false;
            }

            return true;
        }

        internal static void OnAfterDispatchMessage(DispatchMessageFrame? pushed)
        {
            if (pushed == null || _dispatchFrames is not { Count: > 0 } frames)
                return;

            if (ReferenceEquals(frames.Peek(), pushed))
                frames.Pop();
        }

        internal static bool ValidateHostJoinRequestPrefix(
            INetGameService netService,
            ulong senderId,
            out HostAdmissionCheckState checkState)
        {
            checkState = default;
            if (netService.Type != NetGameType.Host)
                return true;

            var snapshot = RitsuLibNetChecksums.DefaultRegistry.GetOrFreezeSnapshot();
            TryGetCurrentDispatchMessage(out _, out var envelope);
            var outcome = envelope?.ManifestOutcome ?? NetChecksumManifestReadOutcome.Absent;

            if (netService is not NetHostGameService hostService)
            {
                if (!snapshot.HasActiveContributions)
                    return true;

                RitsuLibFramework.Logger.Warn(
                    "[NetChecksums] Rejecting join request on non-NetHostGameService while custom checksums are active.");
                if (netService is INetHostGameService hostInterface)
                    DisconnectHostInterface(hostInterface, senderId, NetError.ModMismatch, HostMismatchDebugReason);
                return false;
            }

            var transportSenderId = envelope?.TransportSenderId ?? senderId;
            if (!TryGetActivePeerToken(hostService, transportSenderId, out var token) || token == null)
            {
                RitsuLibFramework.Logger.Info(
                    $"[NetChecksums] Dropping join request from disconnected peer {transportSenderId}.");
                return false;
            }

            if (envelope != null && envelope.ConnectionGeneration != token.Generation)
            {
                RitsuLibFramework.Logger.Info(
                    $"[NetChecksums] Dropping stale join request from peer {transportSenderId} (generation {envelope.ConnectionGeneration} vs active {token.Generation}).");
                return false;
            }

            if (token.State != PeerAdmissionState.Pending)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] Ignoring duplicate join request for already-admitted peer {transportSenderId}.");
                return false;
            }

            if (!TryValidatePeerOutcome(
                    snapshot,
                    outcome,
                    NetChecksumSyncCapabilityAudit.IsMultiplayerNegotiationReady,
                    NetChecksumSyncCapabilityAudit.MultiplayerMissingReason,
                    out var rejectionDetail))
            {
                if (snapshot.HasActiveContributions && !NetChecksumSyncCapabilityAudit.IsMultiplayerNegotiationReady)
                    NetChecksumSyncCapabilityAudit.ReportActiveFeatureBlockedOnce(rejectionDetail!);

                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] Disconnecting peer {transportSenderId} due to checksum negotiation failure: {rejectionDetail}");
                DisconnectHostPeerIfGenerationMatches(
                    hostService,
                    transportSenderId,
                    token.Generation,
                    NetError.ModMismatch,
                    HostMismatchDebugReason);
                return false;
            }

            checkState = new(hostService, token, transportSenderId);
            return true;
        }

        internal static void CompleteHostJoinRequestPostfix(bool runOriginal, HostAdmissionCheckState checkState)
        {
            if (!runOriginal || checkState.HostService == null || checkState.Token == null)
                return;

            if (!IsPeerReadyForBroadcasting(checkState.HostService, checkState.TransportSenderId))
                return;

            if (!HostSessions.TryGetValue(checkState.HostService, out var session))
                return;

            session.MarkNegotiatedIfPending(checkState.TransportSenderId, checkState.Token.Generation);
        }

        internal static Exception? HandleHostInitialInfoSendFailure(
            INetGameService netService,
            ulong playerId,
            Exception? exception)
        {
            if (exception is not RequiredTailPayloadWriteException requiredEx)
                return exception;

            RitsuLibFramework.Logger.ErrorNoTrace(
                $"[NetChecksums] Failed to send required InitialGameInfoMessage tail to peer {playerId}: {requiredEx.Message}");
            switch (netService)
            {
                case NetHostGameService hostService
                    when TryGetActivePeerToken(hostService, playerId, out var token) && token != null:
                    ScheduleGenerationCheckedDisconnect(
                        hostService,
                        playerId,
                        token.Generation,
                        NetError.InternalError,
                        null);
                    break;
                case INetHostGameService hostInterface:
                    DisconnectHostInterface(hostInterface, playerId, NetError.InternalError, null);
                    break;
            }

            return null;
        }

        internal static bool ValidateClientInitialGameInfoPrefix(
            JoinFlow joinFlow,
            InitialGameInfoMessage message)
        {
#if STS2_AT_LEAST_0_111_0
            if (message.connectionFailureReason is { } hostFailureReason)
            {
                var errorInfo = CreateClientNetErrorInfo(hostFailureReason, joinFlow);
                TryFaultConnectCompletion(
                    joinFlow,
                    new ClientConnectionFailedException(
                        $"Host rejected connection before join: {hostFailureReason}",
                        errorInfo));
                return false;
            }
#else
            if (message.connectionFailureReason.HasValue)
                return true;
#endif

            var snapshot = RitsuLibNetChecksums.DefaultRegistry.GetOrFreezeSnapshot();
            TryGetCurrentDispatchMessage(out _, out var envelope);
            var hostOutcome = envelope?.ManifestOutcome ?? NetChecksumManifestReadOutcome.Absent;
            var clientService = joinFlow.NetService;
            var clientSession = clientService != null
                ? ClientSessions.GetOrCreate(clientService)
                : null;

            var mismatch = EvaluateClientHandshake(
                snapshot,
                hostOutcome,
                NetChecksumSyncCapabilityAudit.IsMultiplayerNegotiationReady,
                NetChecksumSyncCapabilityAudit.MultiplayerMissingReason);
            if (mismatch == null)
            {
                if (snapshot.HasActiveContributions)
                    clientSession?.MarkNegotiated(snapshot.Manifest);
                else
                    clientSession?.MarkVanilla();
                return true;
            }

            clientSession?.Reset();
            if (mismatch.Kind == NetChecksumManifestMismatchKind.LocalCapabilityDegraded &&
                !string.IsNullOrWhiteSpace(mismatch.Detail))
                NetChecksumSyncCapabilityAudit.ReportActiveFeatureBlockedOnce(mismatch.Detail);

            JoinFailureDiagnosticsService.ObserveNetChecksumMismatch(mismatch);
            RitsuLibFramework.Logger.Warn(
                $"[NetChecksums] Aborting multiplayer join before request due to checksum negotiation mismatch ({mismatch.Kind}): {mismatch.Detail}");
            var mismatchInfo = CreateClientNetErrorInfo(ConnectionFailureReason.ModMismatch, joinFlow);
            TryFaultConnectCompletion(
                joinFlow,
                new ClientConnectionFailedException(
                    $"Multiplayer net checksum mismatch ({mismatch.Kind}): {mismatch.Detail}",
                    mismatchInfo));
            return false;
        }

        internal static void RegisterJoinFlowBegin(JoinFlow joinFlow, Task<JoinResult>? beginTask)
        {
            var netService = joinFlow.NetService;
            if (netService != null)
            {
                ActiveJoinFlowByClient.Remove(netService);
                ActiveJoinFlowByClient.Add(netService, new(joinFlow));
                OnClientConnectionReset(netService);
            }

            if (beginTask == null)
                return;

            var overallTimerCts = CancellationTokenSource.CreateLinkedTokenSource(joinFlow.CancelToken.Token);
            _ = WatchOverallJoinTimeoutAsync(joinFlow, beginTask, overallTimerCts);
            _ = ObserveJoinFlowCompletionAsync(joinFlow, beginTask, overallTimerCts);
        }

        internal static void OnClientConnectedToHost(NetClientGameService clientService)
        {
            OnClientConnectionReset(clientService);
            if (ActiveJoinFlowByClient.TryGetValue(clientService, out var weakFlow) &&
                weakFlow.TryGetTarget(out var joinFlow))
                ArmStageTimeout(joinFlow, JoinFlowConnectCompletionField, "InitialGameInfoMessage");
        }

        internal static void ArmJoinRequestStageTimeout(JoinFlow joinFlow, string stageName)
        {
            var field = stageName switch
            {
                "AttemptJoin" => JoinFlowJoinCompletionField,
                "AttemptLoadJoin" => JoinFlowLoadJoinCompletionField,
                "AttemptRejoin" => JoinFlowRejoinCompletionField,
                _ => null,
            };
            ArmStageTimeout(joinFlow, field, stageName);
        }

        internal static void OnJoinFlowCancel(JoinFlow joinFlow)
        {
            if (joinFlow.NetService != null)
                OnClientConnectionReset(joinFlow.NetService);
            JoinFailureDiagnosticsService.ClearNetChecksumMismatch();
        }

        internal static bool TryValidatePeerOutcome(
            NetChecksumRegistrySnapshot localSnapshot,
            NetChecksumManifestReadOutcome remoteOutcome,
            bool capabilityReady,
            string? capabilityMissingReason,
            out string? rejectionDetail)
        {
            rejectionDetail = null;
            switch (remoteOutcome.Status)
            {
                case NetChecksumManifestReadStatus.Invalid:
                    rejectionDetail = $"Remote checksum manifest payload is invalid: {remoteOutcome.ErrorDetail}";
                    return false;
                case NetChecksumManifestReadStatus.UnsupportedProtocol:
                    rejectionDetail =
                        $"Remote checksum protocol version {remoteOutcome.UnsupportedProtocolVersion} is unsupported: {remoteOutcome.ErrorDetail}";
                    return false;
            }

            if (!localSnapshot.HasActiveContributions)
            {
                if (remoteOutcome.Status == NetChecksumManifestReadStatus.Absent)
                    return true;

                rejectionDetail =
                    $"Remote peer requires {remoteOutcome.Manifest?.Contributions.Count ?? 0} custom checksum contribution(s), but local host has none.";
                return false;
            }

            if (!capabilityReady)
            {
                rejectionDetail = capabilityMissingReason ??
                                  "Local RitsuLib net checksum negotiation capability is degraded.";
                return false;
            }

            if (localSnapshot.ManifestEncodeError != null)
            {
                rejectionDetail = localSnapshot.ManifestEncodeError;
                return false;
            }

            if (remoteOutcome.Status == NetChecksumManifestReadStatus.Absent || remoteOutcome.Manifest == null)
            {
                rejectionDetail =
                    $"Local host requires {localSnapshot.Manifest.Contributions.Count} custom checksum contribution(s), but remote peer did not advertise RitsuLib checksum support.";
                return false;
            }

            if (!localSnapshot.Manifest.Matches(remoteOutcome.Manifest))
            {
                rejectionDetail =
                    $"Custom checksum manifest mismatch (host digest 0x{localSnapshot.Manifest.ManifestDigest:x16}, remote digest 0x{remoteOutcome.Manifest.ManifestDigest:x16}).";
                return false;
            }

            return true;
        }

        internal static NetChecksumManifestMismatch? EvaluateClientHandshake(
            NetChecksumRegistrySnapshot localSnapshot,
            NetChecksumManifestReadOutcome hostOutcome,
            bool capabilityReady,
            string? capabilityMissingReason)
        {
            switch (hostOutcome.Status)
            {
                case NetChecksumManifestReadStatus.Invalid:
                    return new(
                        NetChecksumManifestMismatchKind.InvalidHostPayload,
                        null,
                        localSnapshot.HasActiveContributions ? localSnapshot.Manifest : null,
                        Detail: hostOutcome.ErrorDetail ?? "Malformed host checksum manifest.");
                case NetChecksumManifestReadStatus.UnsupportedProtocol:
                    return new(
                        NetChecksumManifestMismatchKind.ProtocolMismatch,
                        null,
                        localSnapshot.HasActiveContributions ? localSnapshot.Manifest : null,
                        hostOutcome.UnsupportedProtocolVersion,
                        hostOutcome.ErrorDetail);
            }

            if (!localSnapshot.HasActiveContributions)
                return hostOutcome.Status == NetChecksumManifestReadStatus.Absent
                    ? null
                    : new(
                        NetChecksumManifestMismatchKind.LocalUnsupported,
                        hostOutcome.Manifest,
                        null,
                        hostOutcome.Manifest?.ProtocolVersion,
                        $"Host requires {hostOutcome.Manifest?.Contributions.Count ?? 0} custom checksum contribution(s), but local has none.");

            if (!capabilityReady)
                return new(
                    NetChecksumManifestMismatchKind.LocalCapabilityDegraded,
                    hostOutcome.Manifest,
                    localSnapshot.Manifest,
                    hostOutcome.Manifest?.ProtocolVersion,
                    capabilityMissingReason ?? "Local RitsuLib net checksum capability is degraded.");

            if (localSnapshot.ManifestEncodeError != null)
                return new(
                    NetChecksumManifestMismatchKind.LocalCapabilityDegraded,
                    hostOutcome.Manifest,
                    localSnapshot.Manifest,
                    hostOutcome.Manifest?.ProtocolVersion,
                    localSnapshot.ManifestEncodeError);

            if (hostOutcome.Status == NetChecksumManifestReadStatus.Absent || hostOutcome.Manifest == null)
                return new(
                    NetChecksumManifestMismatchKind.HostUnsupported,
                    null,
                    localSnapshot.Manifest,
                    Detail:
                    $"Local requires {localSnapshot.Manifest.Contributions.Count} custom checksum contribution(s), but host did not advertise RitsuLib checksum support.");

            if (!localSnapshot.Manifest.Matches(hostOutcome.Manifest))
                return new(
                    NetChecksumManifestMismatchKind.ManifestDiff,
                    hostOutcome.Manifest,
                    localSnapshot.Manifest,
                    hostOutcome.Manifest.ProtocolVersion,
                    $"Host manifest digest 0x{hostOutcome.Manifest.ManifestDigest:x16} differs from local 0x{localSnapshot.Manifest.ManifestDigest:x16}.");

            return null;
        }

        private static bool IsClientJoinRequestMessage(INetMessage message)
        {
            return message is ClientLobbyJoinRequestMessage or ClientLoadJoinRequestMessage
                or ClientRejoinRequestMessage;
        }

        private static bool TryGetActivePeerToken(
            NetHostGameService hostService,
            ulong peerId,
            out PeerConnectionToken? token)
        {
            if (HostSessions.TryGetValue(hostService, out var state))
                return state.TryGetToken(peerId, out token);

            token = null;
            return false;
        }

        private static bool IsPeerReadyForBroadcasting(NetHostGameService hostService, ulong peerId)
        {
            foreach (var peer in hostService.ConnectedPeers)
                if (peer.peerId == peerId && peer.readyForBroadcasting)
                    return true;

            return false;
        }

        private static void ScheduleGenerationCheckedDisconnect(
            NetHostGameService hostService,
            ulong peerId,
            long expectedGeneration,
            NetError reason,
            string? debugReason)
        {
            if (!RitsuLibSidecarGodotMainLoopScheduling.TryPostToMainLoop(Execute))
                Execute();
            return;

            void Execute()
            {
                DisconnectHostPeerIfGenerationMatches(hostService, peerId, expectedGeneration, reason, debugReason);
            }
        }

        private static void DisconnectHostPeerIfGenerationMatches(
            NetHostGameService hostService,
            ulong peerId,
            long expectedGeneration,
            NetError reason,
            string? debugReason)
        {
            if (!TryGetActivePeerToken(hostService, peerId, out var currentToken) ||
                currentToken == null ||
                currentToken.Generation != expectedGeneration)
                return;

            DisconnectHostInterface(hostService, peerId, reason, debugReason);
        }

        private static void DisconnectHostInterface(
            INetHostGameService hostService,
            ulong peerId,
            NetError reason,
            string? debugReason)
        {
#if STS2_AT_LEAST_0_113_0
            hostService.DisconnectClient(peerId, reason, false, debugReason);
#else
            _ = debugReason;
            hostService.DisconnectClient(peerId, reason);
#endif
        }

        private static NetErrorInfo CreateClientNetErrorInfo(ConnectionFailureReason reason, JoinFlow joinFlow)
        {
            var info = NetErrorInfoFromFailureReasonCtor != null
                ? (NetErrorInfo)NetErrorInfoFromFailureReasonCtor.Invoke([reason, null])
                : default;
#if STS2_AT_LEAST_0_113_0
            if (JoinFlowInitializerField?.GetValue(joinFlow) is IClientConnectionInitializer initializer)
                info.JoinExtraInfo = new(initializer);
#else
            _ = joinFlow;
#endif
            return info;
        }

        private static NetErrorInfo CreateClientTimeoutErrorInfo(JoinFlow joinFlow)
        {
            var info = NetErrorInfoFromNetErrorCtor != null
                ? (NetErrorInfo)NetErrorInfoFromNetErrorCtor.Invoke([NetError.Timeout, false])
                : default;
#if STS2_AT_LEAST_0_113_0
            if (JoinFlowInitializerField?.GetValue(joinFlow) is IClientConnectionInitializer initializer)
                info.JoinExtraInfo = new(initializer);
#else
            _ = joinFlow;
#endif
            return info;
        }

        private static void TryFaultConnectCompletion(JoinFlow joinFlow, Exception exception)
        {
            if (JoinFlowConnectCompletionField?.GetValue(joinFlow) is TaskCompletionSource<InitialGameInfoMessage>
                {
                    Task.IsCompleted: false,
                } tcs)
                tcs.TrySetException(exception);
        }

        private static void ArmStageTimeout(JoinFlow joinFlow, FieldInfo? tcsField, string stageName)
        {
            var tcsObject = tcsField?.GetValue(joinFlow);
            if (tcsObject?.GetType().GetProperty("Task")?.GetValue(tcsObject) is not Task stageTask ||
                stageTask.IsCompleted)
                return;

            var trySetException = tcsObject.GetType().GetMethod("TrySetException", [typeof(Exception)]);
            if (trySetException == null)
                return;

            _ = WatchStageTimeoutAsync(joinFlow, stageTask, tcsObject, trySetException, stageName);
        }

        private static async Task WatchStageTimeoutAsync(
            JoinFlow joinFlow,
            Task stageTask,
            object tcsObject,
            MethodInfo trySetException,
            string stageName)
        {
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(joinFlow.CancelToken.Token);
            try
            {
                var delayTask = Task.Delay(StageTimeoutMs, linkedCts.Token);
                var finished = await Task.WhenAny(stageTask, delayTask).ConfigureAwait(false);
                if (finished != delayTask || stageTask.IsCompleted || linkedCts.IsCancellationRequested)
                    return;

                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] JoinFlow stage '{stageName}' timed out after {StageTimeoutMs}ms without a response.");
                var timeoutEx = new ClientConnectionFailedException(
                    $"Timed out waiting for host response during {stageName}.",
                    CreateClientTimeoutErrorInfo(joinFlow));
                trySetException.Invoke(tcsObject, [timeoutEx]);
            }
            catch (OperationCanceledException)
            {
                // JoinFlow was cancelled or completed normally.
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[NetChecksums] JoinFlow stage timeout watcher failed: {ex.Message}");
            }
            finally
            {
                await linkedCts.CancelAsync().ConfigureAwait(false);
            }
        }

        private static async Task WatchOverallJoinTimeoutAsync(
            JoinFlow joinFlow,
            Task<JoinResult> beginTask,
            CancellationTokenSource timerCts)
        {
            try
            {
                var delayTask = Task.Delay(OverallJoinTimeoutMs, timerCts.Token);
                var finished = await Task.WhenAny(beginTask, delayTask).ConfigureAwait(false);
                if (finished != delayTask || beginTask.IsCompleted || timerCts.IsCancellationRequested)
                    return;

                RitsuLibFramework.Logger.Warn(
                    $"[NetChecksums] JoinFlow.Begin exceeded {OverallJoinTimeoutMs}ms overall timeout; cancelling join attempt.");
                if (!joinFlow.CancelToken.IsCancellationRequested)
                    await joinFlow.CancelToken.CancelAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected when join completes before timeout.
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[NetChecksums] JoinFlow overall timeout watcher failed: {ex.Message}");
            }
        }

        private static async Task ObserveJoinFlowCompletionAsync(
            JoinFlow joinFlow,
            Task<JoinResult> beginTask,
            CancellationTokenSource timerCts)
        {
            try
            {
                _ = await beginTask.ConfigureAwait(false);
                // Only clear diagnostics on successful join completion; faulted joins keep diagnostics until NErrorPopup consumes them.
                JoinFailureDiagnosticsService.ClearNetChecksumMismatch();
            }
            catch (OperationCanceledException)
            {
                JoinFailureDiagnosticsService.ClearNetChecksumMismatch();
            }
            catch
            {
                // Preserve diagnostic mismatch details for NErrorPopup.Create.
            }
            finally
            {
                if (joinFlow.NetService != null)
                    ActiveJoinFlowByClient.Remove(joinFlow.NetService);

                await timerCts.CancelAsync().ConfigureAwait(false);
                timerCts.Dispose();
            }
        }

        private sealed class HostSessionState
        {
            private readonly Lock _syncRoot = new();
            private readonly Dictionary<ulong, PeerConnectionToken> _tokensByPeer = [];
            private long _nextGeneration;

            internal void AllocateToken(ulong peerId)
            {
                lock (_syncRoot)
                {
                    var token = new PeerConnectionToken(peerId, ++_nextGeneration);
                    _tokensByPeer[peerId] = token;
                }
            }

            internal bool TryGetToken(ulong peerId, out PeerConnectionToken? token)
            {
                lock (_syncRoot)
                {
                    return _tokensByPeer.TryGetValue(peerId, out token);
                }
            }

            internal void RemoveToken(ulong peerId)
            {
                lock (_syncRoot)
                {
                    _tokensByPeer.Remove(peerId);
                }
            }

            internal void MarkNegotiatedIfPending(ulong peerId, long expectedGeneration)
            {
                lock (_syncRoot)
                {
                    if (!_tokensByPeer.TryGetValue(peerId, out var current) ||
                        current.Generation != expectedGeneration ||
                        current.State != PeerAdmissionState.Pending)
                        return;

                    current.State = PeerAdmissionState.Negotiated;
                }
            }
        }

        private sealed class ClientSessionState
        {
            private readonly Lock _syncRoot = new();
            private NetChecksumManifest? _negotiatedManifest;

            internal void Reset()
            {
                lock (_syncRoot)
                {
                    _negotiatedManifest = null;
                }
            }

            internal void MarkVanilla()
            {
                lock (_syncRoot)
                {
                    _negotiatedManifest = null;
                }
            }

            internal void MarkNegotiated(NetChecksumManifest manifest)
            {
                lock (_syncRoot)
                {
                    _negotiatedManifest = manifest;
                }
            }

            internal bool IsNegotiatedFor(NetChecksumManifest manifest)
            {
                lock (_syncRoot)
                {
                    return _negotiatedManifest != null && _negotiatedManifest.Matches(manifest);
                }
            }
        }

        private readonly record struct TransportReceiveFrame(
            INetGameService NetService,
            ulong TransportSenderId,
            long ConnectionGeneration);

        internal sealed record DispatchMessageFrame(
            INetMessage BoxedMessage,
            NetChecksumEnvelope? Envelope);
    }
}
