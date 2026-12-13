using STS2RitsuLib.Utils;
#if STS2_AT_LEAST_0_110_0
using LobbyPlayerCompat = MegaCrit.Sts2.Core.Entities.Multiplayer.StartRunLobbyPlayer;
#else
using LobbyPlayerCompat = MegaCrit.Sts2.Core.Entities.Multiplayer.LobbyPlayer;
#endif
#if STS2_AT_LEAST_0_110_0 && !STS2_AT_LEAST_0_111_0
using MegaCrit.Sts2.Core.Multiplayer;
#endif
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using MegaCrit.Sts2.Core.Daily;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Saves.Test;
using MegaCrit.Sts2.Core.Unlocks;
using STS2RitsuLib.CardPiles;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Networking.MessageExtensions;
using STS2RitsuLib.Networking.Sidecar;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;
using GameMode = MegaCrit.Sts2.Core.Runs.GameMode;
#if STS2_AT_LEAST_0_113_0
using MegaCrit.Sts2.Core.Entities.Players;
#endif

namespace STS2RitsuLib.RunData.Patches
{
    internal enum NewRunPayloadPreparationOutcome
    {
        SucceededEmpty = 0,
        SucceededWithPayload = 1,
        PreparationFailed = 2,
    }

    internal readonly record struct NewRunPayloadPreparationResult(
        NewRunPayloadPreparationOutcome Outcome,
        string? Payload,
        string? ErrorMessage);

    internal sealed class SaveRunCaptureNode(RunSavedDataSaveRunCapture capture, SaveRunCaptureNode? previous)
    {
        internal RunSavedDataSaveRunCapture Capture { get; } = capture;

        internal SaveRunCaptureNode? Previous { get; } = previous;
    }

    internal enum SaveRunPatchOwnership
    {
        None = 0,
        AcquiredPendingTransfer = 1,
        TransferredToAsyncTask = 2,
        Consumed = 3,
    }

    internal struct SaveRunPatchState
    {
        internal SaveRunPatchOwnership Ownership;
        internal RunSavedDataSaveRunCapture? Capture;
        internal SaveRunCaptureNode? PreviousNode;
    }

    internal static class RunSavedDataSyncCapabilityAudit
    {
        internal const string LobbyBeginRunSerializePatchId = "ritsulib_run_saved_data_lobby_begin_run_bus_serialize";

        private static CapabilitySnapshot _snapshot = CapabilitySnapshot.Unavailable("Not initialized");
        private static readonly Lock ReportedDegradationLock = new();
        private static readonly HashSet<string> ReportedDegradations = new(StringComparer.Ordinal);

        internal static void RefreshFromPatcher(ModPatcher corePatcher)
        {
            ArgumentNullException.ThrowIfNull(corePatcher);

            var missingNewRun = new List<string>();
            if (!IsStaticApplied(corePatcher, RitsuNetMessageBusTailDeserializePatch.PatchId))
                missingNewRun.Add(RitsuNetMessageBusTailDeserializePatch.PatchId);
            if (!IsDynamicApplied(corePatcher, LobbyBeginRunSerializePatchId) ||
                !RitsuNetMessageBusTailPatches.IsMessageTailActive<LobbyBeginRunMessage>())
                missingNewRun.Add(LobbyBeginRunSerializePatchId);
            if (!IsStaticApplied(corePatcher, RunSavedDataPrepareNewRunPayloadPatch.PatchId))
                missingNewRun.Add(RunSavedDataPrepareNewRunPayloadPatch.PatchId);
            if (!IsStaticApplied(corePatcher, RunSavedDataInitializeNewRunPatch.PatchId))
                missingNewRun.Add(RunSavedDataInitializeNewRunPatch.PatchId);

            var lobbyReadyPair =
                IsStaticApplied(corePatcher, RunSavedDataLobbyPlayerSetReadySerializePatch.PatchId) &&
                IsStaticApplied(corePatcher, RunSavedDataLobbyPlayerSetReadyDeserializePatch.PatchId) &&
                IsStaticApplied(corePatcher, RunSavedDataLobbyPlayerSetReadyHandlerPatch.PatchId);
            var lobbyCharPair =
                IsStaticApplied(corePatcher, RunSavedDataLobbyPlayerChangedCharacterSerializePatch.PatchId) &&
                IsStaticApplied(corePatcher, RunSavedDataLobbyPlayerChangedCharacterDeserializePatch.PatchId) &&
                IsStaticApplied(corePatcher, RunSavedDataLobbyPlayerChangedCharacterHandlerPatch.PatchId);
            var loadJoinPair =
                IsStaticApplied(corePatcher, RunSavedDataClientLoadJoinResponseMessageSerializePatch.PatchId) &&
                IsStaticApplied(corePatcher, RunSavedDataClientLoadJoinResponseMessageDeserializePatch.PatchId);
            var rejoinPair =
                IsStaticApplied(corePatcher, RunSavedDataClientRejoinResponseMessageSerializePatch.PatchId) &&
                IsStaticApplied(corePatcher, RunSavedDataClientRejoinResponseMessageDeserializePatch.PatchId);
            var replayPair =
                IsStaticApplied(corePatcher, RunSavedDataCombatReplaySerializePatch.PatchId) &&
                IsStaticApplied(corePatcher, RunSavedDataCombatReplayDeserializePatch.PatchId);

            var next = new CapabilitySnapshot(
                missingNewRun.Count == 0,
                missingNewRun.Count == 0
                    ? null
                    : $"Missing required RunSavedData sync patch(es): {string.Join(", ", missingNewRun)}",
                lobbyReadyPair,
                lobbyCharPair,
                loadJoinPair,
                rejoinPair,
                replayPair);
            Volatile.Write(ref _snapshot, next);

            if (!next.NewRunMultiplayerSyncReady)
                ReportDegradedPairOnce("new_run_multiplayer_sync", next.NewRunMissingReason!);
            if (!lobbyReadyPair)
                ReportDegradedPairOnce("lobby_ready_pair",
                    "Disabled LobbyPlayerSetReady RunSavedData pair because one or more patches failed.");
            if (!lobbyCharPair)
                ReportDegradedPairOnce("lobby_character_change_pair",
                    "Disabled LobbyPlayerChangedCharacter RunSavedData pair because one or more patches failed.");
            if (!loadJoinPair)
                ReportDegradedPairOnce("client_load_join_pair",
                    "Disabled ClientLoadJoinResponseMessage RunSavedData pair because one or more patches failed.");
            if (!rejoinPair)
                ReportDegradedPairOnce("client_rejoin_pair",
                    "Disabled ClientRejoinResponseMessage RunSavedData pair because one or more patches failed.");
            if (!replayPair)
                ReportDegradedPairOnce("combat_replay_pair",
                    "Disabled CombatReplay RunSavedData pair because one or more patches failed.");
        }

        internal static void ClearOnHalt()
        {
            Volatile.Write(ref _snapshot, CapabilitySnapshot.Unavailable("Framework execution is halted."));
        }

        internal static bool IsNewRunMultiplayerSyncReady(out string? reason)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                reason = "Framework execution is halted.";
                return false;
            }

            var current = Volatile.Read(ref _snapshot);
            if (current.NewRunMultiplayerSyncReady &&
                RitsuNetMessageBusTailPatches.IsMessageTailActive<LobbyBeginRunMessage>())
            {
                reason = null;
                return true;
            }

            reason = current.NewRunMissingReason ?? "LobbyBeginRunMessage tail sync is not active.";
            return false;
        }

        internal static bool IsLobbyReadyPairActive =>
            !RitsuLibFramework.IsExecutionHalted && Volatile.Read(ref _snapshot).LobbyReadyPairReady;

        internal static bool IsLobbyCharacterChangePairActive =>
            !RitsuLibFramework.IsExecutionHalted && Volatile.Read(ref _snapshot).LobbyCharacterChangePairReady;

        internal static bool IsLoadJoinPairActive =>
            !RitsuLibFramework.IsExecutionHalted && Volatile.Read(ref _snapshot).LoadJoinPairReady;

        internal static bool IsRejoinPairActive =>
            !RitsuLibFramework.IsExecutionHalted && Volatile.Read(ref _snapshot).RejoinPairReady;

        internal static bool IsCombatReplayPairActive =>
            !RitsuLibFramework.IsExecutionHalted && Volatile.Read(ref _snapshot).CombatReplayPairReady;

        private static bool IsStaticApplied(ModPatcher patcher, string patchId)
        {
            return patcher.TryGetPatchApplyState(new(PatchRegistrationKind.Static, patchId), out var state) &&
                   state == PatchApplyState.Applied;
        }

        private static bool IsDynamicApplied(ModPatcher patcher, string patchId)
        {
            return patcher.TryGetPatchApplyState(new(PatchRegistrationKind.Dynamic, patchId), out var state) &&
                   state == PatchApplyState.Applied;
        }

        private static void ReportDegradedPairOnce(string key, string reason)
        {
            lock (ReportedDegradationLock)
            {
                if (!ReportedDegradations.Add(key))
                    return;
            }

            RitsuLibFramework.Logger.Warn($"[RunSavedData] {reason}");
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.Medium,
                false,
                $"run_saved_data_sync_pair_degraded|{key}",
                "RunSavedDataSyncCapabilityAudit",
                "RunSavedData multiplayer sync pair degraded",
                reason));
        }

        private sealed record CapabilitySnapshot(
            bool NewRunMultiplayerSyncReady,
            string? NewRunMissingReason,
            bool LobbyReadyPairReady,
            bool LobbyCharacterChangePairReady,
            bool LoadJoinPairReady,
            bool RejoinPairReady,
            bool CombatReplayPairReady)
        {
            internal static CapabilitySnapshot Unavailable(string reason)
            {
                return new(false, reason, false, false, false, false, false);
            }
        }
    }

    internal static class RunSavedDataPatchHelpers
    {
        internal const string TailExtensionId = "ritsulib.runSavedData";
        internal const int PayloadVersion = 2;
        private const int LegacyStringPayloadVersion = 1;
        private const int MaxPayloadBytes = (int)RitsuLibSidecarWire.MaxPayloadBytes;
        private static readonly AsyncLocal<SaveRunCaptureNode?> ActiveSaveRunCapture = new();
        private static readonly AsyncLocal<int> SaveRunCaptureSuppressionDepth = new();

        public static string GetRunSavePath(RunSaveManager manager, bool isMultiplayer)
        {
            var fileName = isMultiplayer
                ? RunSaveManager.multiplayerRunSaveFileName
                : RunSaveManager.runSaveFileName;
            return RunSaveManager.GetRunSavePath(
                RunSavedDataRunSaveManagerAccess.ProfileIdProvider(manager).CurrentProfileId,
                fileName);
        }

        public static void AttachDocumentFromCurrentFile(RunSaveManager manager, SerializableRun? save,
            bool isMultiplayer)
        {
            if (save == null)
                return;

            try
            {
                var json = RunSavedDataRunSaveManagerAccess.SaveStore(manager)
                    .ReadFile(GetRunSavePath(manager, isMultiplayer));
                RunSavedDataRegistry.AttachDocumentFromJson(save, json);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[RunSavedData] Failed to read run extension data: {ex.Message}");
            }
        }

        public static RunSavedDataSaveRunCapture BeginSaveRunCapture(
            RunSaveManager manager,
            SerializableRun? save = null,
            bool? isMultiplayer = null)
        {
            BeginSaveRunCaptureNode(manager, save, isMultiplayer, out var capture);
            return capture;
        }

        internal static SaveRunCaptureNode? BeginSaveRunCaptureNode(
            RunSaveManager manager,
            SerializableRun? save,
            bool? isMultiplayer,
            out RunSavedDataSaveRunCapture capture)
        {
            capture = new(
                manager,
                isMultiplayer ?? TryGetCurrentRunIsMultiplayerHost())
            {
                Save = save,
            };
            var previous = ActiveSaveRunCapture.Value;
            ActiveSaveRunCapture.Value = new(capture, previous);
            return previous;
        }

        internal static void RestoreSaveRunCaptureNode(SaveRunCaptureNode? previousNode)
        {
            ActiveSaveRunCapture.Value = previousNode;
        }

        public static void CaptureCurrentSave(SerializableRun save)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;
            if (SaveRunCaptureSuppressionDepth.Value > 0)
                return;

            if (ActiveSaveRunCapture.Value is { Capture.IsCompleted: false } node)
                node.Capture.Save = save;
        }

        public static IDisposable SuppressSaveRunCapture()
        {
            SaveRunCaptureSuppressionDepth.Value++;
            return new SaveRunCaptureSuppressionScope();
        }

        public static Task EndSaveRunCaptureAfter(Task originalTask, RunSavedDataSaveRunCapture capture)
        {
            return EndSaveRunCaptureAfterAsync(originalTask, capture);
        }

        public static bool TryInjectCurrentSaveBytes(string path, byte[] bytes, out byte[] injectedBytes)
        {
            injectedBytes = bytes;
            if (RitsuLibFramework.IsExecutionHalted)
                return false;

            var capture = ActiveSaveRunCapture.Value?.Capture;
            if (capture is not { IsCompleted: false, Save: { } save } ||
                !RunSavedDataRegistry.HasDocument(save) ||
                !string.Equals(path, capture.SavePath, StringComparison.OrdinalIgnoreCase))
                return false;

            try
            {
                var result = RunSavedDataRegistry.InjectIntoUtf8Json(bytes, save);
                if (ReferenceEquals(result, bytes))
                    return false;

                injectedBytes = result;
                return true;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[RunSavedData] Failed to inject run extension data: {ex.Message}");
                return false;
            }
        }

        private static async Task EndSaveRunCaptureAfterAsync(Task originalTask, RunSavedDataSaveRunCapture capture)
        {
            ArgumentNullException.ThrowIfNull(originalTask);

            try
            {
                await originalTask;
            }
            finally
            {
                capture.TryComplete();
            }
        }

        private static bool TryGetCurrentRunIsMultiplayerHost()
        {
            try
            {
                return RunManager.Instance.ShouldSave && RunManager.Instance.NetService.Type == NetGameType.Host;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return false;
            }
        }

        public static void WritePayload(PacketWriter writer, string? payload)
        {
            RitsuNetMessageTailExtensions.WriteLegacySingleBytes(
                writer,
                TailExtensionId,
                PayloadVersion,
                EncodePayload(payload));
        }

        internal static byte[]? EncodePayload(string? payload)
        {
            return TryEncodePayloadStrict(payload, out var encoded, out _) ? encoded : null;
        }

        internal static bool TryEncodePayloadStrict(
            string? payload,
            out byte[]? encoded,
            out string? errorMessage)
        {
            encoded = null;
            errorMessage = null;
            if (string.IsNullOrWhiteSpace(payload))
                return true;

            try
            {
                var byteCount = Encoding.UTF8.GetByteCount(payload);
                if (byteCount > MaxPayloadBytes)
                {
                    errorMessage =
                        $"Synchronized payload is {byteCount} UTF-8 bytes; maximum is {MaxPayloadBytes} bytes.";
                    RitsuLibFramework.Logger.Warn($"[RunSavedData] {errorMessage}");
                    return false;
                }

                var compressed = RitsuLibSidecarCompression.BrotliCompress(Encoding.UTF8.GetBytes(payload));
                if (compressed is not { Length: > 0 } || compressed.Length > MaxPayloadBytes)
                {
                    errorMessage =
                        $"Compressed synchronized payload length ({compressed?.Length ?? 0} bytes) is invalid or exceeds {MaxPayloadBytes} bytes.";
                    RitsuLibFramework.Logger.Warn($"[RunSavedData] {errorMessage}");
                    return false;
                }

                encoded = compressed;
                return true;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                errorMessage = $"Failed to encode synchronized payload: {ex.GetBaseException().Message}";
                RitsuLibFramework.Logger.Warn($"[RunSavedData] {errorMessage}");
                return false;
            }
        }

        internal static string DecodePayload(ReadOnlySpan<byte> payload)
        {
            return Encoding.UTF8.GetString(Unbrotli(payload));
        }

        public static string? PrepareNewRunPayload(StartRunLobby lobby, string seed,
            IReadOnlyList<ModifierModel> modifiers)
        {
            var result = PrepareNewRunPayloadDetailed(lobby, seed, modifiers);
            return result.Outcome == NewRunPayloadPreparationOutcome.SucceededWithPayload ? result.Payload : null;
        }

        internal static NewRunPayloadPreparationResult PrepareNewRunPayloadDetailed(
            StartRunLobby lobby,
            string seed,
            IReadOnlyList<ModifierModel> modifiers)
        {
            try
            {
                _ = seed;
                _ = modifiers;
                RunSavedDataLobby.PublishStagingEvent(lobby, RunSavedDataLobbyStagingReason.Committing);
                var payload = RunSavedDataRegistry.BuildLobbyStagingPayload(lobby);
                return string.IsNullOrWhiteSpace(payload)
                    ? new(NewRunPayloadPreparationOutcome.SucceededEmpty, null, null)
                    : new(NewRunPayloadPreparationOutcome.SucceededWithPayload, payload, null);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                var message = ex.GetBaseException().Message;
                RitsuLibFramework.Logger.Warn($"[RunSavedData] Failed to prepare new-run payload: {message}");
                return new(NewRunPayloadPreparationOutcome.PreparationFailed, null, message);
            }
        }

        public static string? TryReadPayload(PacketReader reader)
        {
            try
            {
                var payload = RitsuNetMessageTailExtensions.TryReadLegacySingleBytes(
                    reader,
                    TailExtensionId,
                    PayloadVersion,
                    LegacyStringPayloadVersion,
                    out var wasLegacyString);
                if (payload == null)
                    return null;

                return wasLegacyString
                    ? Encoding.UTF8.GetString(payload)
                    : Encoding.UTF8.GetString(Unbrotli(payload));
            }
            catch (InvalidDataException ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[RunSavedData] Failed to read synchronized payload: {ex.Message}");
                return null;
            }
        }

        private static byte[] Unbrotli(ReadOnlySpan<byte> data)
        {
            if (RitsuLibSidecarCompression.TryBrotliDecompress(data, out var decompressed))
                return decompressed;

            throw new InvalidDataException(
                $"The synchronized payload is invalid or exceeds {MaxPayloadBytes} decompressed bytes.");
        }

        private sealed class SaveRunCaptureSuppressionScope : IDisposable
        {
            private int _disposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                    return;

                var nextDepth = SaveRunCaptureSuppressionDepth.Value - 1;
                SaveRunCaptureSuppressionDepth.Value = Math.Max(0, nextDepth);
            }
        }
    }

    internal sealed class RunSavedDataSaveRunCapture(RunSaveManager manager, bool isMultiplayer)
    {
        private int _completed;

        public RunSaveManager Manager { get; } = manager;

        public bool IsMultiplayer { get; } = isMultiplayer;

        public string SavePath => RunSavedDataPatchHelpers.GetRunSavePath(Manager, IsMultiplayer);

        public SerializableRun? Save { get; set; }

        internal bool IsCompleted => Volatile.Read(ref _completed) != 0;

        internal bool TryComplete()
        {
            return Interlocked.Exchange(ref _completed, 1) == 0;
        }
    }

    internal static class RunSavedDataRunSaveManagerAccess
    {
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_saveStore")]
        internal static extern ref readonly ISaveStore SaveStore(RunSaveManager manager);

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_forceSynchronous")]
        internal static extern ref readonly bool ForceSynchronous(RunSaveManager manager);

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_profileIdProvider")]
        internal static extern ref readonly IProfileIdProvider ProfileIdProvider(RunSaveManager manager);
    }

    internal static class RunSavedDataStartRunLobbyAccess
    {
        private static readonly AttachedState<INetGameService, StartRunLobby> LobbyByNetService = new();
        private static readonly Lock ActiveLobbySync = new();
        private static readonly List<WeakReference<StartRunLobby>> ActiveLobbies = [];

        private static readonly Func<string, ActModel?> GetActAccessor =
            AccessTools.MethodDelegate<Func<string, ActModel?>>(
                AccessTools.DeclaredMethod(typeof(StartRunLobby), "GetAct", [typeof(string)]));

        internal static void Track(StartRunLobby lobby)
        {
            LobbyByNetService.Remove(lobby.NetService);
            LobbyByNetService.Add(lobby.NetService, lobby);
            lock (ActiveLobbySync)
            {
                ActiveLobbies.RemoveAll(reference =>
                    !reference.TryGetTarget(out var tracked) || ReferenceEquals(tracked, lobby));
                ActiveLobbies.Add(new(lobby));
            }
        }

        internal static void Untrack(StartRunLobby lobby)
        {
            LobbyByNetService.Remove(lobby.NetService);
            lock (ActiveLobbySync)
            {
                ActiveLobbies.RemoveAll(reference =>
                    !reference.TryGetTarget(out var tracked) || ReferenceEquals(tracked, lobby));
            }

            RunSavedDataLobbyRuntime.RemoveSession(lobby);
        }

        internal static StartRunLobby? TryGetCurrentLobby()
        {
            var netService = RunManager.Instance.NetService;
            return netService != null && LobbyByNetService.TryGetValue(netService, out var lobby)
                ? lobby
                : null;
        }

        internal static StartRunLobby? TryFindSingleplayerLobby(CharacterModel character)
        {
            lock (ActiveLobbySync)
            {
                for (var i = ActiveLobbies.Count - 1; i >= 0; i--)
                {
                    if (!ActiveLobbies[i].TryGetTarget(out var lobby))
                    {
                        ActiveLobbies.RemoveAt(i);
                        continue;
                    }

                    if (lobby.NetService.Type != NetGameType.Singleplayer ||
                        lobby.Players.Count == 0 ||
                        !IsSameCharacter(lobby.LocalPlayer.character, character))
                        continue;

                    return lobby;
                }
            }

            return null;
        }

        private static bool IsSameCharacter(CharacterModel? left, CharacterModel right)
        {
            return left != null && (ReferenceEquals(left, right) || left.Id == right.Id);
        }

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetUnlockState")]
        internal static extern UnlockState GetUnlockState(StartRunLobby lobby);

        internal static ActModel? GetAct(string act1Key)
        {
            return GetActAccessor(act1Key);
        }
    }

    internal sealed class RunSavedDataStartRunLobbyCtorPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_start_run_lobby_ctor";
        public static string Description => "Track active start-run lobby sessions for RunSavedData staging";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(
                    typeof(StartRunLobby),
                    ".ctor",
                    [
                        typeof(GameMode),
#if STS2_AT_LEAST_0_113_0
                        typeof(bool),
#endif
                        typeof(INetGameService), typeof(IStartRunLobbyListener), typeof(int),
                    ],
                    MethodType.Constructor),
                new(
                    typeof(StartRunLobby),
                    ".ctor",
                    [
                        typeof(GameMode),
#if STS2_AT_LEAST_0_113_0
                        typeof(bool),
#endif
                        typeof(INetGameService),
                        typeof(IStartRunLobbyListener),
                        typeof(TimeServerResult),
                        typeof(int),
                    ],
                    MethodType.Constructor),
            ];
        }

        public static void Postfix(object __instance)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (__instance is StartRunLobby lobby)
                RunSavedDataStartRunLobbyAccess.Track(lobby);
        }
    }

    internal sealed class RunSavedDataStartRunLobbyCleanUpPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_start_run_lobby_cleanup";
        public static string Description => "Release start-run lobby RunSavedData staging sessions";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
#if !STS2_AT_LEAST_0_107_0
            return [new(typeof(StartRunLobby), nameof(StartRunLobby.CleanUp), [typeof(bool)])];
#else
            return [new(typeof(StartRunLobby), nameof(StartRunLobby.CleanUp), [typeof(bool), typeof(NetError)])];
#endif
        }

        public static void Postfix(StartRunLobby __instance)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            RunSavedDataStartRunLobbyAccess.Untrack(__instance);
        }
    }

    internal sealed class RunSavedDataLoadRunSavePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_load_run_save";
        public static string Description => "Attach RunSavedData document after loading single-player run saves";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(RunSaveManager), nameof(RunSaveManager.LoadRunSave), Type.EmptyTypes)];
        }

        public static void Postfix(RunSaveManager __instance, ReadSaveResult<SerializableRun> __result)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (__result.Success)
                RunSavedDataPatchHelpers.AttachDocumentFromCurrentFile(__instance, __result.SaveData, false);
        }
    }

    internal sealed class RunSavedDataLoadMultiplayerRunSavePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_load_multiplayer_run_save";
        public static string Description => "Attach RunSavedData document after loading multiplayer run saves";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(RunSaveManager), "LoadMultiplayerRunSave", Type.EmptyTypes)];
        }

        public static void Postfix(RunSaveManager __instance, ReadSaveResult<SerializableRun> __result)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (__result.Success)
                RunSavedDataPatchHelpers.AttachDocumentFromCurrentFile(__instance, __result.SaveData, true);
        }
    }

    internal sealed class RunSavedDataCanonicalizeSavePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_canonicalize_save";
        public static string Description => "Preserve RunSavedData document across multiplayer save canonicalization";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(RunManager), nameof(RunManager.CanonicalizeSave), [typeof(SerializableRun), typeof(ulong)]),
            ];
        }

        public static void Postfix(SerializableRun save, SerializableRun __result)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            RunSavedDataRegistry.MergeDocuments(__result, save);
        }
    }

    internal sealed class RunSavedDataFromSerializablePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_from_serializable";
        public static string Description => "Import RunSavedData after RunState deserialization";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(RunState), nameof(RunState.FromSerializable), [typeof(SerializableRun)])];
        }

        public static void Postfix(SerializableRun save, RunState __result)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            RunSavedDataRegistry.Import(save, __result);
            ModCardPilePersistence.RestoreFromSavedData(__result);
        }
    }

    internal sealed class RunSavedDataToSavePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_to_save";
        public static string Description => "Export RunSavedData after RunManager builds SerializableRun";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(RunManager), nameof(RunManager.ToSave), [typeof(AbstractRoom)])];
        }

        public static void Postfix(RunManager __instance, SerializableRun __result)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            RunSavedDataRegistry.AttachDocument(
                __result,
                RunSavedDataRegistry.BuildDocumentFromRun(__instance.State));
            RunSavedDataPatchHelpers.CaptureCurrentSave(__result);
        }
    }

    internal sealed class RunSavedDataSaveStoreWritePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_save_store_write";
        public static string Description => "Inject RunSavedData into run save bytes before save store writes";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(GodotFileIo), nameof(GodotFileIo.WriteFile), [typeof(string), typeof(byte[])]),
                new(typeof(GodotFileIo), nameof(GodotFileIo.WriteFileAsync), [typeof(string), typeof(byte[])]),
                new(typeof(CloudSaveStore), nameof(CloudSaveStore.WriteFile), [typeof(string), typeof(byte[])]),
                new(typeof(CloudSaveStore), nameof(CloudSaveStore.WriteFileAsync), [typeof(string), typeof(byte[])]),
                new(typeof(MockGodotFileIo), nameof(MockGodotFileIo.WriteFile), [typeof(string), typeof(byte[])]),
                new(typeof(MockGodotFileIo), nameof(MockGodotFileIo.WriteFileAsync), [typeof(string), typeof(byte[])]),
            ];
        }

        public static void Prefix(string path, ref byte[] bytes)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (RunSavedDataPatchHelpers.TryInjectCurrentSaveBytes(path, bytes, out var injectedBytes))
                bytes = injectedBytes;
        }
    }

#if STS2_AT_LEAST_0_104_0
    internal sealed class RunSavedDataSaveRunPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_save_run";
        public static string Description => "Write RunSavedData into current run JSON saves";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(RunSaveManager), nameof(RunSaveManager.SaveRun), [typeof(SerializableRun), typeof(bool)]),
            ];
        }

        public static void Prefix(RunSaveManager __instance, SerializableRun save, bool isMultiplayer,
            out SaveRunPatchState __state)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                __state = default;
                return;
            }

            var previous =
                RunSavedDataPatchHelpers.BeginSaveRunCaptureNode(__instance, save, isMultiplayer, out var capture);
            __state = new()
            {
                Ownership = SaveRunPatchOwnership.AcquiredPendingTransfer,
                Capture = capture,
                PreviousNode = previous,
            };
        }

        public static void Postfix(ref SaveRunPatchState __state, ref Task? __result)
        {
            if (__state.Ownership != SaveRunPatchOwnership.AcquiredPendingTransfer ||
                __state.Capture is not { } capture)
                return;

            RunSavedDataPatchHelpers.RestoreSaveRunCaptureNode(__state.PreviousNode);
            if (__result == null)
            {
                __state.Ownership = SaveRunPatchOwnership.Consumed;
                __state.Capture = null;
                __state.PreviousNode = null;
                capture.TryComplete();
                return;
            }

            var wrapped = RunSavedDataPatchHelpers.EndSaveRunCaptureAfter(__result, capture);
            _ = wrapped.ContinueWith(
                static task => { _ = task.Exception; },
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            __result = wrapped;
            __state.Ownership = SaveRunPatchOwnership.TransferredToAsyncTask;
            __state.Capture = null;
            __state.PreviousNode = null;
        }

        public static Exception? Finalizer(Exception? __exception, ref SaveRunPatchState __state, Task? __result)
        {
            if (__state.Ownership != SaveRunPatchOwnership.AcquiredPendingTransfer ||
                __state.Capture is not { } capture)
                return __exception;

            var previous = __state.PreviousNode;
            __state.Ownership = SaveRunPatchOwnership.Consumed;
            __state.Capture = null;
            __state.PreviousNode = null;

            RunSavedDataPatchHelpers.RestoreSaveRunCaptureNode(previous);
            if (__result is { IsCompleted: false })
            {
                var observeFault = __exception != null;
                _ = __result.ContinueWith(
                    static (task, state) =>
                    {
                        var (cap, observe) = ((RunSavedDataSaveRunCapture, bool))state!;
                        if (observe && task.IsFaulted)
                            _ = task.Exception;
                        cap.TryComplete();
                    },
                    (capture, observeFault),
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
            else
            {
                if (__exception != null && __result is { IsFaulted: true })
                    _ = __result.Exception;
                capture.TryComplete();
            }

            return __exception;
        }
    }
#else
    internal sealed class RunSavedDataLegacySaveRunPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_save_run_legacy";
        public static string Description => "Write RunSavedData into legacy current run JSON saves";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(RunSaveManager), nameof(RunSaveManager.SaveRun), [typeof(AbstractRoom)]),
            ];
        }

        public static void Prefix(RunSaveManager __instance, out SaveRunPatchState __state)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                __state = default;
                return;
            }

            var previous = RunSavedDataPatchHelpers.BeginSaveRunCaptureNode(__instance, null, null, out var capture);
            __state = new()
            {
                Ownership = SaveRunPatchOwnership.AcquiredPendingTransfer,
                Capture = capture,
                PreviousNode = previous,
            };
        }

        public static void Postfix(ref SaveRunPatchState __state, ref Task? __result)
        {
            if (__state.Ownership != SaveRunPatchOwnership.AcquiredPendingTransfer ||
                __state.Capture is not { } capture)
                return;

            RunSavedDataPatchHelpers.RestoreSaveRunCaptureNode(__state.PreviousNode);
            if (__result == null)
            {
                __state.Ownership = SaveRunPatchOwnership.Consumed;
                __state.Capture = null;
                __state.PreviousNode = null;
                capture.TryComplete();
                return;
            }

            var wrapped = RunSavedDataPatchHelpers.EndSaveRunCaptureAfter(__result, capture);
            _ = wrapped.ContinueWith(
                static task => { _ = task.Exception; },
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            __result = wrapped;
            __state.Ownership = SaveRunPatchOwnership.TransferredToAsyncTask;
            __state.Capture = null;
            __state.PreviousNode = null;
        }

        public static Exception? Finalizer(Exception? __exception, ref SaveRunPatchState __state, Task? __result)
        {
            if (__state.Ownership != SaveRunPatchOwnership.AcquiredPendingTransfer ||
                __state.Capture is not { } capture)
                return __exception;

            var previous = __state.PreviousNode;
            __state.Ownership = SaveRunPatchOwnership.Consumed;
            __state.Capture = null;
            __state.PreviousNode = null;

            RunSavedDataPatchHelpers.RestoreSaveRunCaptureNode(previous);
            if (__result is { IsCompleted: false })
            {
                var observeFault = __exception != null;
                _ = __result.ContinueWith(
                    static (task, state) =>
                    {
                        var (cap, observe) = ((RunSavedDataSaveRunCapture, bool))state!;
                        if (observe && task.IsFaulted)
                            _ = task.Exception;
                        cap.TryComplete();
                    },
                    (capture, observeFault),
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
            else
            {
                if (__exception != null && __result is { IsFaulted: true })
                    _ = __result.Exception;
                capture.TryComplete();
            }

            return __exception;
        }
    }
#endif

    internal static class RunSavedDataLobbyContributionState
    {
        internal static string? PendingPayload { get; private set; }

        internal static void SetPending(string? payload)
        {
            PendingPayload = payload;
        }

        internal static bool TryConsume(out string? payload)
        {
            payload = PendingPayload;
            PendingPayload = null;
            return !string.IsNullOrWhiteSpace(payload);
        }
    }

    internal static class RunSavedDataLobbyBeginRunMessageState
    {
        internal static string? PendingNewRunPayload { get; private set; }
        internal static string? PreparedNewRunPayload { get; set; }
        internal static byte[]? PreparedEncodedNewRunPayload { get; set; }

        internal static void SetPendingPayload(string? payload)
        {
            PendingNewRunPayload = payload;
        }

        internal static string? ConsumePendingPayload()
        {
            var payload = PendingNewRunPayload;
            PendingNewRunPayload = null;
            return payload;
        }

        internal static string? ConsumePreparedPayload()
        {
            var payload = PreparedNewRunPayload;
            PreparedNewRunPayload = null;
            PreparedEncodedNewRunPayload = null;
            return payload;
        }

        internal static void ClearAllTransientPayloads()
        {
            PendingNewRunPayload = null;
            PreparedNewRunPayload = null;
            PreparedEncodedNewRunPayload = null;
            RunSavedDataLobbyContributionState.SetPending(null);
        }
    }

    internal static class RunSavedDataLobbyBeginRunMessageTail
    {
        private static readonly Lock RegistrationLock = new();
        private static bool _registered;

        internal static void EnsureRegistered()
        {
            lock (RegistrationLock)
            {
                if (_registered)
                    return;

                RitsuNetMessageTailExtensions.RegisterRequiredBytes<LobbyBeginRunMessage>(
                    RunSavedDataPatchHelpers.TailExtensionId,
                    RunSavedDataPatchHelpers.PayloadVersion,
                    static _ => ResolveEncodedOutgoingPayload(),
                    static (version, payload) =>
                    {
                        if (version != RunSavedDataPatchHelpers.PayloadVersion)
                        {
                            RitsuLibFramework.Logger.Warn(
                                $"[RunSavedData] Unsupported lobby begin-run payload version {version}.");
                            return;
                        }

                        RunSavedDataLobbyBeginRunMessageState.SetPendingPayload(
                            RunSavedDataPatchHelpers.DecodePayload(payload.Span));
                    });
                _registered = true;
            }
        }

        private static byte[]? ResolveEncodedOutgoingPayload()
        {
            if (RunSavedDataLobbyBeginRunMessageState.PreparedEncodedNewRunPayload is { Length: > 0 } preEncoded)
                return preEncoded;

            var raw = RunSavedDataLobbyBeginRunMessageState.PreparedNewRunPayload;
            if (string.IsNullOrWhiteSpace(raw))
                return null;

            if (RunSavedDataPatchHelpers.TryEncodePayloadStrict(raw, out var encoded, out var error) &&
                encoded is { Length: > 0 })
                return encoded;

            throw new RequiredTailPayloadWriteException(
                RunSavedDataPatchHelpers.TailExtensionId,
                nameof(LobbyBeginRunMessage),
                error ?? "Failed to encode required new-run RunSavedData payload.");
        }
    }

    internal sealed class RunSavedDataLobbyPlayerSetReadySerializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_lobby_player_set_ready_serialize";
        public static string Description => "Attach lobby RunSavedData contributions to ready messages";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(LobbyPlayerSetReadyMessage), nameof(LobbyPlayerSetReadyMessage.Serialize),
                    [typeof(PacketWriter)]),
            ];
        }

        public static void Postfix(PacketWriter writer)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsLobbyReadyPairActive)
                return;

            RunSavedDataLobbySync.AppendVanillaTrailer(RunSavedDataStartRunLobbyAccess.TryGetCurrentLobby(), writer);
        }
    }

    internal sealed class RunSavedDataLobbyPlayerSetReadyDeserializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_lobby_player_set_ready_deserialize";
        public static string Description => "Read lobby RunSavedData contributions from ready messages";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(LobbyPlayerSetReadyMessage), nameof(LobbyPlayerSetReadyMessage.Deserialize),
                    [typeof(PacketReader)]),
            ];
        }

        public static void Postfix(PacketReader reader)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsLobbyReadyPairActive)
            {
                RunSavedDataLobbyContributionState.SetPending(null);
                return;
            }

            RunSavedDataLobbyContributionState.SetPending(RunSavedDataPatchHelpers.TryReadPayload(reader));
        }
    }

    internal sealed class RunSavedDataLobbyPlayerSetReadyHandlerPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_lobby_player_set_ready_handler";
        public static string Description => "Merge lobby RunSavedData contributions on the host";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(StartRunLobby), "HandlePlayerReadyMessage",
                    [typeof(LobbyPlayerSetReadyMessage), typeof(ulong)]),
            ];
        }

        public static void Prefix(StartRunLobby __instance, ulong senderId)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsLobbyReadyPairActive)
            {
                RunSavedDataLobbyContributionState.SetPending(null);
                return;
            }

            RunSavedDataLobbySync.TryMergeVanillaTrailer(__instance, senderId);
        }
    }

    internal sealed class RunSavedDataLobbyPlayerChangedCharacterSerializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_lobby_player_changed_character_serialize";
        public static string Description => "Attach lobby RunSavedData contributions to character change messages";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(LobbyPlayerChangedCharacterMessage), nameof(LobbyPlayerChangedCharacterMessage.Serialize),
                    [typeof(PacketWriter)]),
            ];
        }

        public static void Postfix(PacketWriter writer)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsLobbyCharacterChangePairActive)
                return;

            RunSavedDataLobbySync.AppendVanillaTrailer(RunSavedDataStartRunLobbyAccess.TryGetCurrentLobby(), writer);
        }
    }

    internal sealed class RunSavedDataLobbyPlayerChangedCharacterDeserializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_lobby_player_changed_character_deserialize";
        public static string Description => "Read lobby RunSavedData contributions from character change messages";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(LobbyPlayerChangedCharacterMessage), nameof(LobbyPlayerChangedCharacterMessage.Deserialize),
                    [typeof(PacketReader)]),
            ];
        }

        public static void Postfix(PacketReader reader)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsLobbyCharacterChangePairActive)
            {
                RunSavedDataLobbyContributionState.SetPending(null);
                return;
            }

            RunSavedDataLobbyContributionState.SetPending(RunSavedDataPatchHelpers.TryReadPayload(reader));
        }
    }

    internal sealed class RunSavedDataLobbyPlayerChangedCharacterHandlerPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_lobby_player_changed_character_handler";
        public static string Description => "Merge lobby RunSavedData contributions after character changes";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(StartRunLobby), "HandleLobbyPlayerChangedCharacterMessage",
                    [typeof(LobbyPlayerChangedCharacterMessage), typeof(ulong)]),
            ];
        }

        public static void Postfix(StartRunLobby __instance, ulong senderId)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsLobbyCharacterChangePairActive)
            {
                RunSavedDataLobbyContributionState.SetPending(null);
                return;
            }

            RunSavedDataLobbySync.TryMergeVanillaTrailer(__instance, senderId);
        }
    }

    internal sealed class RunSavedDataLobbyPlayerJoinedPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_lobby_player_joined";
        public static string Description => "Publish lobby staging events when players join";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
#if STS2_AT_LEAST_0_113_0
                new(typeof(StartRunLobby), "TryAddPlayerInFirstAvailableSlot",
                    [typeof(SerializableUnlockState), typeof(int), typeof(int), typeof(bool), typeof(ulong)]),
#elif STS2_AT_LEAST_0_111_0
                new(typeof(StartRunLobby), "TryAddPlayerInFirstAvailableSlot",
                    [typeof(SerializableUnlockState), typeof(int), typeof(bool), typeof(ulong)]),
#elif STS2_AT_LEAST_0_110_0
                new(typeof(StartRunLobby), "TryAddPlayerInFirstAvailableSlot",
                    [typeof(SerializableUnlockState), typeof(int), typeof(PeerVersionInfo), typeof(ulong)]),
#else
                new(typeof(StartRunLobby), "TryAddPlayerInFirstAvailableSlot",
                    [typeof(SerializableUnlockState), typeof(int), typeof(ulong)]),
#endif
            ];
        }

        public static void Postfix(StartRunLobby __instance, LobbyPlayerCompat? __result)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (__result == null || __instance.NetService.Type == NetGameType.Client)
                return;

            RunSavedDataLobby.PublishStagingEvent(__instance, RunSavedDataLobbyStagingReason.PlayerJoined);
        }
    }

    internal sealed class RunSavedDataLobbyPlayerLeftPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_lobby_player_left";
        public static string Description => "Remove lobby RunSavedData staging when a player leaves";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(StartRunLobby), "HandlePlayerLeftMessage", [typeof(PlayerLeftMessage), typeof(ulong)])];
        }

        public static void Prefix(StartRunLobby __instance, PlayerLeftMessage message)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            RunSavedDataLobby.RemovePlayer(__instance, message.playerId);
        }
    }

    internal sealed class RunSavedDataLobbyHostClientDisconnectedPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_lobby_host_client_disconnected";
        public static string Description => "Remove host lobby RunSavedData staging when a client disconnects";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
                [new(typeof(StartRunLobby), "OnDisconnectedFromClientAsHost", [typeof(ulong), typeof(NetErrorInfo)])];
        }

        public static void Prefix(StartRunLobby __instance, ulong playerId)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            RunSavedDataLobby.RemovePlayer(__instance, playerId);
        }
    }

    internal sealed class RunSavedDataStartRunLobbySetReadyPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_start_run_lobby_set_ready";
        public static string Description => "Flush local RunSavedData lobby contribution before ready can start a run";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(StartRunLobby), nameof(StartRunLobby.SetReady), [typeof(bool)])];
        }

        public static void Prefix(StartRunLobby __instance, bool ready, out IDisposable? __state)
        {
            __state = null;
            if (!ready || !RunSavedDataSyncCapabilityAudit.IsLobbyReadyPairActive)
                return;

            RunSavedDataLobbySync.TryPushContribution(__instance);
            __state = RunSavedDataLobbySync.PushOutboundContribution(__instance);
        }

        public static void Finalizer(ref IDisposable? __state)
        {
            var scope = __state;
            __state = null;
            scope?.Dispose();
        }
    }

    internal sealed class RunSavedDataPrepareNewRunPayloadPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_prepare_new_run_payload";
        public static string Description => "Prepare RunSavedData payload before new multiplayer runs begin";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(StartRunLobby), "BeginRunForAllPlayers", [typeof(string), typeof(List<ModifierModel>)])];
        }

        public static bool Prefix(StartRunLobby __instance, string seed, List<ModifierModel> modifiers)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads();
                return true;
            }

            var preparation = RunSavedDataPatchHelpers.PrepareNewRunPayloadDetailed(__instance, seed, modifiers);
            return EvaluatePreparedNewRunForMultiplayer(preparation);
        }

        internal static bool EvaluatePreparedNewRunForMultiplayer(NewRunPayloadPreparationResult preparation)
        {
            switch (preparation.Outcome)
            {
                case NewRunPayloadPreparationOutcome.SucceededEmpty:
                    RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads();
                    return true;

                case NewRunPayloadPreparationOutcome.PreparationFailed:
                    RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads();
                    var prepReason = preparation.ErrorMessage ?? "Unknown RunSavedData preparation error.";
                    RitsuLibFramework.Logger.ErrorNoTrace(
                        $"[RunSavedData] Blocked multiplayer run start because new-run payload preparation failed: {prepReason}");
                    RitsuDiagnosticStore.RecordIssue(new(
                        RitsuDiagnosticSeverity.Error,
                        RitsuDiagnosticCategory.FrameworkDegradedFeature,
                        RitsuDiagnosticConfidence.High,
                        false,
                        "run_saved_data_prepare_new_run_failed",
                        "RunSavedDataPrepareNewRunPayloadPatch",
                        "Multiplayer run start blocked: RunSavedData preparation failed",
                        prepReason));
                    return false;

                case NewRunPayloadPreparationOutcome.SucceededWithPayload:
                    if (!RunSavedDataSyncCapabilityAudit.IsNewRunMultiplayerSyncReady(out var missingReason))
                    {
                        RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads();
                        var reason = missingReason ?? "Required RunSavedData multiplayer sync patches are not active.";
                        RitsuLibFramework.Logger.ErrorNoTrace(
                            $"[RunSavedData] Blocked multiplayer run start because sync capability is unavailable: {reason}");
                        RitsuDiagnosticStore.RecordIssue(new(
                            RitsuDiagnosticSeverity.Error,
                            RitsuDiagnosticCategory.FrameworkDegradedFeature,
                            RitsuDiagnosticConfidence.High,
                            false,
                            "run_saved_data_sync_unavailable",
                            "RunSavedDataPrepareNewRunPayloadPatch",
                            "Multiplayer run start blocked: RunSavedData sync unavailable",
                            reason));
                        return false;
                    }

                    if (!RunSavedDataPatchHelpers.TryEncodePayloadStrict(
                            preparation.Payload,
                            out var encodedBytes,
                            out var encodeError) ||
                        encodedBytes is not { Length: > 0 })
                    {
                        RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads();
                        var reason = encodeError ?? "Failed to encode non-empty RunSavedData payload.";
                        RitsuLibFramework.Logger.ErrorNoTrace(
                            $"[RunSavedData] Blocked multiplayer run start because payload encoding failed: {reason}");
                        RitsuDiagnosticStore.RecordIssue(new(
                            RitsuDiagnosticSeverity.Error,
                            RitsuDiagnosticCategory.FrameworkDegradedFeature,
                            RitsuDiagnosticConfidence.High,
                            false,
                            "run_saved_data_encode_failed",
                            "RunSavedDataPrepareNewRunPayloadPatch",
                            "Multiplayer run start blocked: RunSavedData encoding failed",
                            reason));
                        return false;
                    }

                    RunSavedDataLobbyBeginRunMessageState.PreparedNewRunPayload = preparation.Payload;
                    RunSavedDataLobbyBeginRunMessageState.PreparedEncodedNewRunPayload = encodedBytes;
                    return true;

                default:
                    RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads();
                    return false;
            }
        }
    }

    internal sealed class RunSavedDataPrepareSingleplayerNewRunPayloadPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_prepare_singleplayer_new_run_payload";
        public static string Description => "Prepare lobby RunSavedData payload before new single-player runs begin";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(
                    typeof(NGame),
                    nameof(NGame.StartNewSingleplayerRun),
                    [
#if STS2_AT_LEAST_0_113_0
                        typeof(Player),
#else
                        typeof(CharacterModel),
#endif
                        typeof(bool),
                        typeof(IReadOnlyList<ActModel>),
                        typeof(IReadOnlyList<ModifierModel>),
                        typeof(string),
                        typeof(GameMode),
#if STS2_AT_LEAST_0_113_0
                        typeof(bool),
#endif
                        typeof(int),
                        typeof(DateTimeOffset?),
                    ]),
            ];
        }

#if STS2_AT_LEAST_0_113_0
        public static void Prefix(Player __0, string seed, IReadOnlyList<ModifierModel> modifiers)
#else
        public static void Prefix(CharacterModel character, string seed, IReadOnlyList<ModifierModel> modifiers)
#endif
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads();
                return;
            }

#if STS2_AT_LEAST_0_113_0
            var character = __0.Character;
#endif
            var lobby = RunSavedDataStartRunLobbyAccess.TryFindSingleplayerLobby(character);
            RunSavedDataLobbyBeginRunMessageState.PreparedNewRunPayload = lobby == null
                ? null
                : RunSavedDataPatchHelpers.PrepareNewRunPayload(lobby, seed, modifiers);
            RunSavedDataLobbyBeginRunMessageState.PreparedEncodedNewRunPayload = null;
        }
    }

    internal sealed class RunSavedDataInitializeNewRunPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_initialize_new_run";
        public static string Description => "Import new-run RunSavedData payload before run initialization";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(RunManager), "InitializeNewRun")];
        }

        public static void Prefix(RunManager __instance)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads();
                return;
            }

            var pendingPayload = RunSavedDataLobbyBeginRunMessageState.ConsumePendingPayload();
            var preparedPayload = RunSavedDataLobbyBeginRunMessageState.ConsumePreparedPayload();
            var payload = pendingPayload ?? preparedPayload;
            if (!string.IsNullOrWhiteSpace(payload) && __instance.State != null)
            {
                RunSavedDataRegistry.ImportPayloadIntoRun(__instance.State, payload);
                ModCardPilePersistence.RestoreFromSavedData(__instance.State);
                RitsuLibFramework.PublishLifecycleEvent(
                    new RunSavedDataPreparingEvent(
                        __instance.State,
                        __instance.NetService?.Type.IsMultiplayer() == true,
                        DateTimeOffset.UtcNow),
                    nameof(RunSavedDataPreparingEvent));

                return;
            }

            if (__instance.State == null || __instance.NetService?.Type != NetGameType.Singleplayer)
                return;

            RitsuLibFramework.PublishLifecycleEvent(
                new RunSavedDataPreparingEvent(__instance.State, false, DateTimeOffset.UtcNow),
                nameof(RunSavedDataPreparingEvent));
        }
    }

    internal sealed class RunSavedDataClientLoadJoinResponseMessageSerializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_client_load_join_response_serialize";
        public static string Description => "Synchronize RunSavedData in loaded-run lobby responses";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ClientLoadJoinResponseMessage), nameof(ClientLoadJoinResponseMessage.Serialize),
                    [typeof(PacketWriter)]),
            ];
        }

        public static void Postfix(ClientLoadJoinResponseMessage __instance, PacketWriter writer)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            var payload = RunSavedDataRegistry.BuildPayloadFromSerializable(__instance.serializableRun);
            if (!RunSavedDataSyncCapabilityAudit.IsLoadJoinPairActive)
            {
                if (!string.IsNullOrWhiteSpace(payload))
                {
                    const string message =
                        "Refusing silent partial multiplayer load-join restore because RunSavedData ClientLoadJoinResponseMessage sync pair is incomplete.";
                    RitsuLibFramework.Logger.ErrorNoTrace($"[RunSavedData] {message}");
                    RitsuDiagnosticStore.RecordIssue(new(
                        RitsuDiagnosticSeverity.Error,
                        RitsuDiagnosticCategory.FrameworkDegradedFeature,
                        RitsuDiagnosticConfidence.High,
                        false,
                        "run_saved_data_load_join_pair_incomplete",
                        "RunSavedDataClientLoadJoinResponseMessageSerializePatch",
                        "Multiplayer load-join blocked: RunSavedData sync pair incomplete",
                        message));
                    throw new InvalidOperationException(message);
                }

                return;
            }

            RunSavedDataPatchHelpers.WritePayload(writer, payload);
        }
    }

    internal sealed class RunSavedDataClientLoadJoinResponseMessageDeserializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_client_load_join_response_deserialize";
        public static string Description => "Synchronize RunSavedData in loaded-run lobby responses";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ClientLoadJoinResponseMessage), nameof(ClientLoadJoinResponseMessage.Deserialize),
                    [typeof(PacketReader)]),
            ];
        }

        public static void Postfix(ClientLoadJoinResponseMessage __instance, PacketReader reader)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsLoadJoinPairActive)
                return;

            var payload = RunSavedDataPatchHelpers.TryReadPayload(reader);
            if (!string.IsNullOrWhiteSpace(payload))
                RunSavedDataRegistry.AttachDocumentFromJson(__instance.serializableRun, payload);
        }
    }

    internal sealed class RunSavedDataClientRejoinResponseMessageSerializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_client_rejoin_response_serialize";
        public static string Description => "Synchronize RunSavedData in rejoin responses";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ClientRejoinResponseMessage), nameof(ClientRejoinResponseMessage.Serialize),
                    [typeof(PacketWriter)]),
            ];
        }

        public static void Postfix(ClientRejoinResponseMessage __instance, PacketWriter writer)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            var payload = RunSavedDataRegistry.BuildPayloadFromSerializable(__instance.serializableRun);
            if (!RunSavedDataSyncCapabilityAudit.IsRejoinPairActive)
            {
                if (!string.IsNullOrWhiteSpace(payload))
                {
                    const string message =
                        "Refusing silent partial multiplayer rejoin restore because RunSavedData ClientRejoinResponseMessage sync pair is incomplete.";
                    RitsuLibFramework.Logger.ErrorNoTrace($"[RunSavedData] {message}");
                    RitsuDiagnosticStore.RecordIssue(new(
                        RitsuDiagnosticSeverity.Error,
                        RitsuDiagnosticCategory.FrameworkDegradedFeature,
                        RitsuDiagnosticConfidence.High,
                        false,
                        "run_saved_data_rejoin_pair_incomplete",
                        "RunSavedDataClientRejoinResponseMessageSerializePatch",
                        "Multiplayer rejoin blocked: RunSavedData sync pair incomplete",
                        message));
                    throw new InvalidOperationException(message);
                }

                return;
            }

            RunSavedDataPatchHelpers.WritePayload(writer, payload);
        }
    }

    internal sealed class RunSavedDataClientRejoinResponseMessageDeserializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_client_rejoin_response_deserialize";
        public static string Description => "Synchronize RunSavedData in rejoin responses";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ClientRejoinResponseMessage), nameof(ClientRejoinResponseMessage.Deserialize),
                    [typeof(PacketReader)]),
            ];
        }

        public static void Postfix(ClientRejoinResponseMessage __instance, PacketReader reader)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsRejoinPairActive)
                return;

            var payload = RunSavedDataPatchHelpers.TryReadPayload(reader);
            if (!string.IsNullOrWhiteSpace(payload))
                RunSavedDataRegistry.AttachDocumentFromJson(__instance.serializableRun, payload);
        }
    }

    internal sealed class RunSavedDataCombatReplaySerializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_combat_replay_serialize";
        public static string Description => "Preserve RunSavedData in combat replay initial state";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(CombatReplay), nameof(CombatReplay.Serialize), [typeof(PacketWriter)])];
        }

        public static void Postfix(CombatReplay __instance, PacketWriter writer)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsCombatReplayPairActive)
                return;

            var payload = RunSavedDataRegistry.BuildPayloadFromSerializable(__instance.serializableRun);
            RunSavedDataPatchHelpers.WritePayload(writer, payload);
        }
    }

    internal sealed class RunSavedDataCombatReplayDeserializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_run_saved_data_combat_replay_deserialize";
        public static string Description => "Preserve RunSavedData in combat replay initial state";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(CombatReplay), nameof(CombatReplay.Deserialize), [typeof(PacketReader)])];
        }

        public static void Postfix(CombatReplay __instance, PacketReader reader)
        {
            if (!RunSavedDataSyncCapabilityAudit.IsCombatReplayPairActive)
                return;

            var payload = RunSavedDataPatchHelpers.TryReadPayload(reader);
            if (!string.IsNullOrWhiteSpace(payload))
                RunSavedDataRegistry.AttachDocumentFromJson(__instance.serializableRun, payload);
        }
    }
}
