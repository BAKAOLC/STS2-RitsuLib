using System.Collections;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Networking.StateDivergence;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Networking.Checksums.Patches
{
    internal sealed class NetChecksumHostOnPacketReceivedPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.HostOnPacketReceived;
        public static bool IsCritical => false;
        public static string Description => "Track transport-verified host peer identity during packet receive";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(
                    typeof(NetHostGameService),
                    nameof(NetHostGameService.OnPacketReceived),
                    [typeof(ulong), typeof(byte[]), typeof(NetTransferMode), typeof(int)]),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(NetHostGameService __instance, ulong senderId, out bool __state)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                __state = false;
                return;
            }

            NetChecksumHandshakeService.PushTransportReceiveFrame(__instance, senderId);
            __state = true;
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer(bool __state)
        {
            if (__state)
                NetChecksumHandshakeService.PopTransportReceiveFrame();
        }
    }

    internal sealed class NetChecksumClientOnPacketReceivedPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.ClientOnPacketReceived;
        public static bool IsCritical => false;
        public static string Description => "Track transport-verified client receive context during packet receive";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(
                    typeof(NetClientGameService),
                    nameof(NetClientGameService.OnPacketReceived),
                    [typeof(ulong), typeof(byte[]), typeof(NetTransferMode), typeof(int)]),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(NetClientGameService __instance, ulong senderId, out bool __state)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                __state = false;
                return;
            }

            NetChecksumHandshakeService.PushTransportReceiveFrame(__instance, senderId);
            __state = true;
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer(bool __state)
        {
            if (__state)
                NetChecksumHandshakeService.PopTransportReceiveFrame();
        }
    }

    internal sealed class NetChecksumHostOnPeerConnectedPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.HostOnPeerConnected;
        public static bool IsCritical => false;
        public static string Description => "Allocate per-connection generation token when a host peer connects";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NetHostGameService), nameof(NetHostGameService.OnPeerConnected), [typeof(ulong)]),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(NetHostGameService __instance, ulong peerId)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            NetChecksumHandshakeService.OnHostPeerConnected(__instance, peerId);
        }
    }

    internal sealed class NetChecksumHostOnPeerDisconnectedPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.HostOnPeerDisconnected;
        public static bool IsCritical => false;
        public static string Description => "Clear host peer connection generation token on disconnect";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NetHostGameService), nameof(NetHostGameService.OnPeerDisconnected),
                    [typeof(ulong), typeof(NetErrorInfo)]),
            ];
        }

        public static void Postfix(NetHostGameService __instance, ulong peerId)
        {
            NetChecksumHandshakeService.OnHostPeerDisconnected(__instance, peerId);
        }
    }

    internal sealed class NetChecksumClientLifecycleResetPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.ClientLifecycleReset;
        public static bool IsCritical => false;
        public static string Description => "Reset client net checksum negotiation state across connections";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NetClientGameService), nameof(NetClientGameService.OnConnectedToHost), Type.EmptyTypes),
                new(typeof(NetClientGameService), nameof(NetClientGameService.OnDisconnectedFromHost),
                    [typeof(ulong), typeof(NetErrorInfo)]),
                new(typeof(NetClientGameService), nameof(NetClientGameService.Disconnect),
                    [typeof(NetError), typeof(bool)]),
            ];
        }

        public static void Postfix(NetClientGameService __instance, MethodBase __originalMethod)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (__originalMethod.Name == nameof(NetClientGameService.OnConnectedToHost))
                NetChecksumHandshakeService.OnClientConnectedToHost(__instance);
            else
                NetChecksumHandshakeService.OnClientConnectionReset(__instance);
        }
    }

    internal sealed class NetChecksumBusSendMessageToAllHandlersPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.BusSendMessageToAllHandlers;
        public static bool IsCritical => false;

        public static string Description =>
            "Expose boxed INetMessage envelope and enforce peer generation and sender identity across all join-request handlers";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NetMessageBus), nameof(NetMessageBus.SendMessageToAllHandlers),
                    [typeof(INetMessage), typeof(ulong)]),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static bool Prefix(
            INetMessage message,
            ulong senderId,
            out NetChecksumHandshakeService.DispatchMessageFrame? __state)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                __state = null;
                return true;
            }

            return NetChecksumHandshakeService.OnBeforeDispatchMessage(message, senderId, out __state);
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer(NetChecksumHandshakeService.DispatchMessageFrame? __state)
        {
            NetChecksumHandshakeService.OnAfterDispatchMessage(__state);
        }
    }

    internal sealed class NetChecksumJoinFlowInitialGameInfoPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.JoinFlowHandleInitialGameInfo;
        public static bool IsCritical => false;
        public static string Description => "Validate host custom checksum manifest before sending client join request";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(JoinFlow), "HandleInitialGameInfoMessage", [typeof(InitialGameInfoMessage), typeof(ulong)]),
            ];
        }

        [HarmonyPriority(Priority.Low)]
        public static bool Prefix(JoinFlow __instance, InitialGameInfoMessage message)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return true;

            return NetChecksumHandshakeService.ValidateClientInitialGameInfoPrefix(__instance, message);
        }
    }

    internal sealed class NetChecksumJoinFlowLifecycleTimeoutPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.JoinFlowLifecycleTimeout;
        public static bool IsCritical => false;
        public static string Description => "Guard JoinFlow handshake stages against silent transport drops";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(JoinFlow), nameof(JoinFlow.Begin)),
                new(typeof(JoinFlow), "AttemptJoin"),
                new(typeof(JoinFlow), "AttemptLoadJoin"),
                new(typeof(JoinFlow), "AttemptRejoin"),
            ];
        }

        public static void Postfix(JoinFlow __instance, MethodBase __originalMethod, object? __result)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (__originalMethod.Name == nameof(JoinFlow.Begin))
                NetChecksumHandshakeService.RegisterJoinFlowBegin(__instance, __result as Task<JoinResult>);
            else
                NetChecksumHandshakeService.ArmJoinRequestStageTimeout(__instance, __originalMethod.Name);
        }
    }

    internal sealed class NetChecksumJoinFlowCancelPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_net_checksum_join_flow_cancel";
        public static bool IsCritical => false;
        public static string Description => "Clear pending net checksum negotiation state when JoinFlow is cancelled";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(JoinFlow), "Cancel", Type.EmptyTypes)];
        }

        public static void Prefix(JoinFlow __instance)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            NetChecksumHandshakeService.OnJoinFlowCancel(__instance);
        }
    }

    internal sealed class NetChecksumStartRunLobbyJoinRequestPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.StartRunLobbyJoinRequest;
        public static bool IsCritical => false;
        public static string Description => "Enforce symmetric custom checksum manifest on StartRunLobby admission";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(StartRunLobby), "HandleClientLobbyJoinRequestMessage",
                    [typeof(ClientLobbyJoinRequestMessage), typeof(ulong)]),
            ];
        }

        public static bool Prefix(
            StartRunLobby __instance,
            ulong senderId,
            out HostAdmissionCheckState __state)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                __state = default;
                return true;
            }

            return NetChecksumHandshakeService.ValidateHostJoinRequestPrefix(__instance.NetService, senderId,
                out __state);
        }

        public static void Postfix(bool __runOriginal, HostAdmissionCheckState __state)
        {
            NetChecksumHandshakeService.CompleteHostJoinRequestPostfix(__runOriginal, __state);
        }
    }

    internal sealed class NetChecksumLoadRunLobbyJoinRequestPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.LoadRunLobbyJoinRequest;
        public static bool IsCritical => false;
        public static string Description => "Enforce symmetric custom checksum manifest on LoadRunLobby admission";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(LoadRunLobby), "HandleClientLoadJoinRequestMessage",
                    [typeof(ClientLoadJoinRequestMessage), typeof(ulong)]),
            ];
        }

        public static bool Prefix(
            LoadRunLobby __instance,
            ulong senderId,
            out HostAdmissionCheckState __state)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                __state = default;
                return true;
            }

            return NetChecksumHandshakeService.ValidateHostJoinRequestPrefix(__instance.NetService, senderId,
                out __state);
        }

        public static void Postfix(bool __runOriginal, HostAdmissionCheckState __state)
        {
            NetChecksumHandshakeService.CompleteHostJoinRequestPostfix(__runOriginal, __state);
        }
    }

    internal sealed class NetChecksumRunLobbyRejoinRequestPatch : IPatchMethod
    {
        private static readonly FieldInfo? RunLobbyNetServiceField =
            AccessTools.DeclaredField(typeof(RunLobby), "_netService");

        public static string PatchId => NetChecksumPatchIds.RunLobbyRejoinRequest;
        public static bool IsCritical => false;
        public static string Description => "Enforce symmetric custom checksum manifest on RunLobby rejoin admission";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(RunLobby), "HandleClientRejoinRequestMessage",
                    [typeof(ClientRejoinRequestMessage), typeof(ulong)]),
            ];
        }

        public static bool Prefix(
            RunLobby __instance,
            ulong senderId,
            out HostAdmissionCheckState __state)
        {
            __state = default;
            if (RitsuLibFramework.IsExecutionHalted ||
                RunLobbyNetServiceField?.GetValue(__instance) is not INetGameService netService)
                return true;

            return NetChecksumHandshakeService.ValidateHostJoinRequestPrefix(netService, senderId, out __state);
        }

        public static void Postfix(bool __runOriginal, HostAdmissionCheckState __state)
        {
            NetChecksumHandshakeService.CompleteHostJoinRequestPostfix(__runOriginal, __state);
        }
    }

    internal sealed class NetChecksumHostInitialInfoFailClosedPatch : IPatchMethod
    {
        private static readonly FieldInfo? RunLobbyNetServiceField =
            AccessTools.DeclaredField(typeof(RunLobby), "_netService");

        public static string PatchId => NetChecksumPatchIds.HostInitialInfoFailClosed;
        public static bool IsCritical => false;

        public static string Description =>
            "Disconnect target peer safely if required InitialGameInfoMessage checksum manifest write fails";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(StartRunLobby), "OnConnectedToClientAsHost", [typeof(ulong)]),
                new(typeof(LoadRunLobby), "OnConnectedToClientAsHost", [typeof(ulong)]),
                new(typeof(RunLobby), "OnConnectedToClientAsHost", [typeof(ulong)]),
            ];
        }

        public static Exception? Finalizer(object __instance, ulong playerId, Exception? __exception)
        {
            if (__exception == null)
                return null;

            var netService = __instance switch
            {
                StartRunLobby startLobby => startLobby.NetService,
                LoadRunLobby loadLobby => loadLobby.NetService,
                RunLobby runLobby => RunLobbyNetServiceField?.GetValue(runLobby) as INetGameService,
                _ => null,
            };
            return netService == null
                ? __exception
                : NetChecksumHandshakeService.HandleHostInitialInfoSendFailure(netService, playerId, __exception);
        }
    }

    internal sealed class NetChecksumLoadRunLobbyEarlyDisconnectPatch : IPatchMethod
    {
        private static readonly FieldInfo? ConnectingPlayersField =
            AccessTools.DeclaredField(typeof(LoadRunLobby), "_connectingPlayers");

        private static readonly MethodInfo? RemoveConnectingPlayerMethod =
            AccessTools.DeclaredMethod(typeof(LoadRunLobby), "RemoveConnectingPlayer", [typeof(ulong)]);

        private static readonly MethodInfo? BeginRunIfAllReadyMethod =
            AccessTools.DeclaredMethod(typeof(LoadRunLobby), "BeginRunForAllPlayersIfAllReady", Type.EmptyTypes);

        public static string PatchId => NetChecksumPatchIds.LoadRunLobbyEarlyDisconnect;
        public static bool IsCritical => false;

        public static string Description =>
            "Clean up LoadRunLobby connecting-player entry when a peer disconnects before lobby admission";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(LoadRunLobby), "OnDisconnectedFromClientAsHost", [typeof(ulong), typeof(NetErrorInfo)]),
            ];
        }

        public static void Prefix(LoadRunLobby __instance, ulong playerId, out bool __state)
        {
            __state = LobbyConnectingPlayerHelper.HasConnectingPlayer(ConnectingPlayersField, __instance, playerId);
        }

        public static void Postfix(LoadRunLobby __instance, ulong playerId, bool __state)
        {
            if (!__state ||
                !LobbyConnectingPlayerHelper.HasConnectingPlayer(ConnectingPlayersField, __instance, playerId))
                return;

            RemoveConnectingPlayerMethod?.Invoke(__instance, [playerId]);
            BeginRunIfAllReadyMethod?.Invoke(__instance, null);
        }
    }

    internal sealed class NetChecksumStartRunLobbyEarlyDisconnectPatch : IPatchMethod
    {
        private static readonly FieldInfo? ConnectingPlayersField =
            AccessTools.DeclaredField(typeof(StartRunLobby), "_connectingPlayers");

        private static readonly FieldInfo? IsBeginningRunField =
            AccessTools.DeclaredField(typeof(StartRunLobby), "_isBeginningRun");

        private static readonly MethodInfo? BeginRunIfAllReadyMethod =
            AccessTools.DeclaredMethod(typeof(StartRunLobby), "BeginRunForAllPlayersIfAllReady", Type.EmptyTypes);

        public static string PatchId => NetChecksumPatchIds.StartRunLobbyEarlyDisconnect;
        public static bool IsCritical => false;

        public static string Description =>
            "Re-evaluate StartRunLobby readiness when a pending peer disconnects before lobby admission";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(StartRunLobby), "OnDisconnectedFromClientAsHost", [typeof(ulong), typeof(NetErrorInfo)]),
            ];
        }

        public static void Prefix(StartRunLobby __instance, ulong playerId, out bool __state)
        {
            __state = LobbyConnectingPlayerHelper.HasConnectingPlayer(ConnectingPlayersField, __instance, playerId);
        }

        public static void Postfix(StartRunLobby __instance, bool __state)
        {
            if (!__state)
                return;
            if (IsBeginningRunField?.GetValue(__instance) is true)
                return;

            BeginRunIfAllReadyMethod?.Invoke(__instance, null);
        }
    }

    internal static class LobbyConnectingPlayerHelper
    {
        private const BindingFlags FieldFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static bool HasConnectingPlayer(FieldInfo? field, object lobby, ulong playerId)
        {
            if (field?.GetValue(lobby) is not IList list || list.Count == 0)
                return false;

            foreach (var item in list)
            {
                var idField = item?.GetType().GetField("id", FieldFlags);
                if (idField?.GetValue(item) is ulong id && id == playerId)
                    return true;
            }

            return false;
        }
    }

    internal sealed class NetChecksumTrackerCtorPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.ChecksumTrackerCtor;
        public static bool IsCritical => false;
        public static string Description => "Initialize custom net checksum mode for ChecksumTracker instances";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(
                    typeof(ChecksumTracker),
                    ".ctor",
                    [typeof(INetGameService), typeof(IRunState)],
                    false,
                    MethodType.Constructor),
            ];
        }

        public static void Postfix(ChecksumTracker __instance, INetGameService netService)
        {
            NetChecksumRuntime.InitializeTracker(__instance, netService);
        }
    }

    internal sealed class NetChecksumTrackerPublicReentrancyPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.ChecksumTrackerPublicReentrancy;
        public static bool IsCritical => false;

        public static string Description =>
            "Reject recursive ChecksumTracker.GenerateChecksum calls during custom capture";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ChecksumTracker), nameof(ChecksumTracker.GenerateChecksum),
                    [typeof(string), typeof(GameAction)]),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            NetChecksumRuntime.GuardAgainstReentrancy();
        }
    }

    internal sealed class NetChecksumTrackerObtainPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.ChecksumTrackerObtain;
        public static bool IsCritical => false;
        public static string Description => "Scope custom checksum capture to ChecksumTracker.ObtainAndTrackChecksum";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ChecksumTracker), "ObtainAndTrackChecksum", [typeof(string), typeof(GameAction)]),
            ];
        }

        public static void Prefix(
            ChecksumTracker __instance,
            GameAction? action,
            out NetChecksumRuntime.CaptureExpectation? __state)
        {
            NetChecksumRuntime.TryPushObtainCaptureExpectation(__instance, action, out __state);
        }

        public static void Finalizer(NetChecksumRuntime.CaptureExpectation? __state)
        {
            NetChecksumRuntime.PopObtainCaptureExpectation(__state);
        }
    }

    internal sealed class NetChecksumFullStateFromRunPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.NetFullCombatStateFromRun;
        public static bool IsCritical => false;

        public static string Description =>
            "Bind the exact NetFullCombatState instance created by ObtainAndTrackChecksum for single-use folding";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NetFullCombatState), nameof(NetFullCombatState.FromRun),
                    [typeof(IRunState), typeof(GameAction)]),
            ];
        }

        public static void Prefix()
        {
            NetChecksumRuntime.OnFromRunPrefix();
        }

        public static void Postfix(IRunState runState, GameAction? justFinishedAction, NetFullCombatState? __result)
        {
            NetChecksumRuntime.OnFromRunPostfix(runState, justFinishedAction, __result);
        }

        public static void Finalizer()
        {
            NetChecksumRuntime.OnFromRunFinalizer();
        }
    }

    internal sealed class NetChecksumTrackerGeneratePatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.ChecksumTrackerGenerate;
        public static bool IsCritical => false;
        public static string Description => "Fold custom checksum contributions into ChecksumTracker.GenerateChecksum";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ChecksumTracker), nameof(ChecksumTracker.GenerateChecksum), [typeof(NetFullCombatState)]),
            ];
        }

        public static void Prefix(
            ChecksumTracker __instance,
            NetFullCombatState state,
            out NetChecksumRuntime.ActiveFoldScope? __state)
        {
            NetChecksumRuntime.TryBeginGenerateChecksumFold(__instance, state, out __state);
        }

        public static void Postfix(
            ChecksumTracker __instance,
            NetFullCombatState state,
            NetChecksumRuntime.ActiveFoldScope? __state,
            ref uint __result)
        {
            NetChecksumRuntime.ApplyGenerateChecksumFold(__instance, state, __state, ref __result);
        }

        public static void Finalizer(NetChecksumRuntime.ActiveFoldScope? __state)
        {
            NetChecksumRuntime.PopGenerateChecksumFold(__state);
        }
    }

    internal sealed class NetChecksumFullStateAnonymizedPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.NetFullCombatStateAnonymized;
        public static bool IsCritical => false;

        public static string Description =>
            "Propagate compact attached custom checksum digests across NetFullCombatState.Anonymized";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NetFullCombatState), nameof(NetFullCombatState.Anonymized), Type.EmptyTypes)];
        }

        public static void Postfix(NetFullCombatState __instance, NetFullCombatState? __result)
        {
            if (__result != null)
                NetChecksumRuntime.PropagateAnonymizedDigest(__instance, __result);
        }
    }

    internal sealed class NetChecksumCombatReplayAnonymizedPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.CombatReplayAnonymized;
        public static bool IsCritical => false;

        public static string Description =>
            "Propagate anonymized RunSavedData and custom checksum replay metadata across CombatReplay.Anonymized";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(CombatReplay), nameof(CombatReplay.Anonymized), Type.EmptyTypes)];
        }

        public static void Postfix(CombatReplay __instance, CombatReplay? __result)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (__result != null)
                CombatReplayTailCoordinator.PropagateAnonymizedMetadata(__instance, __result);
        }
    }

    internal sealed class NetChecksumTrackerLoadReplayPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.ChecksumTrackerLoadReplay;
        public static bool IsCritical => false;

        public static string Description =>
            "Configure ChecksumTracker replay checksum mode from loaded replay metadata";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ChecksumTracker), nameof(ChecksumTracker.LoadReplayChecksums),
                    [typeof(List<ReplayChecksumData>), typeof(uint)]),
            ];
        }

        public static void Postfix(ChecksumTracker __instance, List<ReplayChecksumData> replayChecksums)
        {
            NetChecksumRuntime.ConfigureReplayTracker(__instance, replayChecksums);
        }
    }

    internal sealed class NetChecksumTrackerCheckReplayPatch : IPatchMethod
    {
        public static string PatchId => NetChecksumPatchIds.ChecksumTrackerCheckReplay;
        public static bool IsCritical => false;
        public static string Description => "Scope replay custom checksum folding to CheckAgainstReplayChecksum";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ChecksumTracker), "CheckAgainstReplayChecksum", [typeof(NetChecksumData), typeof(string)]),
            ];
        }

        public static void Prefix(
            ChecksumTracker __instance,
            NetChecksumData localData,
            out NetChecksumRuntime.ReplayVerifyExpectation? __state)
        {
            NetChecksumRuntime.TryPushReplayVerifyExpectation(__instance, localData, out __state);
        }

        public static void Finalizer(NetChecksumRuntime.ReplayVerifyExpectation? __state)
        {
            NetChecksumRuntime.PopReplayVerifyExpectation(__state);
        }
    }

    internal sealed class NetChecksumCompareChecksumsSupplementPatch : IPatchMethod
    {
        private const BindingFlags FieldFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static string PatchId => NetChecksumPatchIds.ChecksumTrackerCompareChecksums;
        public static bool IsCritical => false;

        public static string Description =>
            "Attach host's frozen state-divergence supplement to senderCombatState before first divergence message send";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(ChecksumTracker), "CompareChecksums")];
        }

        public static void Prefix(
            ChecksumTracker __instance,
            object localChecksum,
            NetChecksumData remoteChecksum,
            out NetFullCombatState? __state)
        {
            __state = null;
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            var type = localChecksum.GetType();
            if (type.GetField("data", FieldFlags)?.GetValue(localChecksum) is not NetChecksumData localData ||
                type.GetField("fullState", FieldFlags)?.GetValue(localChecksum) is not NetFullCombatState fullState)
                return;

            if (localData.checksum == remoteChecksum.checksum)
                return;

            var supplement = StateDivergenceSupplementPayloadCodec.CreateLocalSnapshot(localData, __instance);
            StateDivergenceSupplementPayloadCodec.PrepareOutgoingSnapshotForState(fullState, supplement);
            __state = fullState;
        }

        public static void Finalizer(NetFullCombatState? __state)
        {
            if (__state != null)
                StateDivergenceSupplementPayloadCodec.ClearOutgoingSnapshotForState(__state);
        }
    }
}
