using MegaCrit.Sts2.Core.Multiplayer.Messages.Game.Checksums;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using STS2RitsuLib.Audio.Patches;
using STS2RitsuLib.CardPiles.Patches;
using STS2RitsuLib.Cards.FreePlay.Patches;
using STS2RitsuLib.Cards.Patches;
using STS2RitsuLib.Cards.Transforms.Patches;
using STS2RitsuLib.Combat.AttackHits.Patches;
using STS2RitsuLib.Combat.CardTargeting.Patches;
using STS2RitsuLib.Combat.Healing.Patches;
using STS2RitsuLib.Combat.HealthBars.Patches;
using STS2RitsuLib.Combat.PlayerResources.Patches;
using STS2RitsuLib.Combat.Rewards.Patches;
using STS2RitsuLib.Combat.SecondaryResources.Patches;
using STS2RitsuLib.Combat.Ui.Patches;
using STS2RitsuLib.Content.Patches;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Diagnostics.DebugTools;
using STS2RitsuLib.Diagnostics.Patches;
using STS2RitsuLib.Interop.Patches;
using STS2RitsuLib.Keywords.Patches;
using STS2RitsuLib.Lifecycle.Patches;
using STS2RitsuLib.Localization.Patches;
using STS2RitsuLib.Models.Capabilities.Patches;
using STS2RitsuLib.Models.Identity.Patches;
using STS2RitsuLib.Models.Patches;
using STS2RitsuLib.Networking.Checksums;
using STS2RitsuLib.Networking.Checksums.Patches;
using STS2RitsuLib.Networking.JoinDiagnostics;
using STS2RitsuLib.Networking.JoinDiagnostics.Patches;
using STS2RitsuLib.Networking.ManagedActions.Patches;
using STS2RitsuLib.Networking.MessageExtensions;
using STS2RitsuLib.Networking.Sidecar.Patches;
using STS2RitsuLib.Networking.StateDivergence;
using STS2RitsuLib.Networking.StateDivergence.Patches;
using STS2RitsuLib.Patching.Compat;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Performance.Patches;
using STS2RitsuLib.Platform;
using STS2RitsuLib.Platform.Patches;
using STS2RitsuLib.Relics.Patches;
using STS2RitsuLib.Relics.Visibility.Patches;
using STS2RitsuLib.RunData.Patches;
using STS2RitsuLib.RuntimeInput.Patches;
using STS2RitsuLib.Saves.Patches;
using STS2RitsuLib.Saves.RawProgress.Patches;
using STS2RitsuLib.Scaffolding.Cards.HandGlow.Patches;
using STS2RitsuLib.Scaffolding.Cards.HandOutline.Patches;
using STS2RitsuLib.Scaffolding.Characters.Patches;
using STS2RitsuLib.Scaffolding.Content.Patches;
using STS2RitsuLib.Settings.Patches;
using STS2RitsuLib.Timeline.Patches;
using STS2RitsuLib.TopBar.Patches;
using STS2RitsuLib.Ui.MainMenu;
using STS2RitsuLib.Ui.Overlay;
using STS2RitsuLib.Ui.RichTextEffects.Patches;
using STS2RitsuLib.Ui.Shell.Theme.Patches;
using STS2RitsuLib.Unlocks.Patches;
using STS2RitsuLib.Utils.Persistence.Patches;

namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        internal static ModPatcher GetFrameworkPatcher(FrameworkPatcherArea area)
        {
            lock (SyncRoot)
            {
                return FrameworkPatchersByArea.TryGetValue(area, out var patcher)
                    ? patcher
                    : throw new InvalidOperationException($"Framework patcher for area '{area}' is not available yet.");
            }
        }

        private static bool PatchAllRequired()
        {
            HarmonyGenericPatchCompat.EnsureInstalled();
            HarmonyInitSetterCompat.EnsureInstalled();

            KeyValuePair<FrameworkPatcherArea, ModPatcher>[] snapshot;
            lock (SyncRoot)
            {
                snapshot = [.. FrameworkPatchersByArea];
            }

            foreach (var (_, patcher) in snapshot)
                patcher.PrepareRegisteredPatchTargets();
            RitsuLibModelDbInitPostfixPatch.PrepareKnownSafeDeferredTargets();

            foreach (var area in Enum.GetValues<FrameworkPatcherArea>())
            {
                ModPatcher? patcher;
                lock (SyncRoot)
                {
                    FrameworkPatchersByArea.TryGetValue(area, out patcher);
                }

                if (patcher == null)
                    throw new InvalidOperationException($"Framework patcher for area '{area}' was not initialized.");

                if (!RitsuLibStartupAudit.Measure(
                        $"patchAll.{area}({patcher.RegisteredPatchCount})",
                        () => patcher.PatchAllInternal(false)))
                    return false;
            }

            var corePatcher = GetFrameworkPatcher(FrameworkPatcherArea.Core);
            var tailResult = RitsuLibStartupAudit.Measure(
                "patchAll.messageTailBus",
                () => RitsuNetMessageBusTailPatches.ApplySerializePatches(corePatcher));
            RunSavedDataSyncCapabilityAudit.RefreshFromPatcher(corePatcher);
            NetChecksumSyncCapabilityAudit.RefreshFromPatcher(corePatcher);
            ModelCapabilityPatchAudit.RefreshAndApplyFallbacks(corePatcher);
            return tailResult;
        }

        private static PatchRollbackSummary RollbackFrameworkPatchers(
            out IReadOnlyList<RecordedPatchFailureDiagnostic> recordedFailureDiagnostics)
        {
            List<(FrameworkPatcherArea Area, ModPatcher Patcher)> patchersToRollback = [];
            var capturedDetails = new List<PatchFailureDetail>();
            var capturedDiagnostics = new List<RecordedPatchFailureDiagnostic>();
            lock (SyncRoot)
            {
                foreach (var area in Enum.GetValues<FrameworkPatcherArea>().Reverse())
                    if (FrameworkPatchersByArea.TryGetValue(area, out var patcher))
                    {
                        patchersToRollback.Add((area, patcher));
                        capturedDetails.AddRange(patcher.GetRecordedFailureDetailsSnapshot());
                        capturedDiagnostics.AddRange(patcher.GetRecordedFailureDiagnosticsSnapshot());
                    }

                FrameworkPatchersByArea.Clear();
                _frameworkPatchesApplied = false;
            }

            recordedFailureDiagnostics = capturedDiagnostics;
            var removedTargets = 0;
            var failedTargets = 0;
            var uncertainTargets = 0;
            var retainedDynamicLeases = 0;
            var details = new List<PatchFailureDetail>(capturedDetails);

            foreach (var (area, patcher) in patchersToRollback)
                try
                {
                    var areaSummary = patcher.RollbackOwnedPatches(area.ToString());
                    removedTargets += areaSummary.RemovedTargets;
                    failedTargets += areaSummary.FailedTargets;
                    uncertainTargets += areaSummary.UncertainTargets;
                    retainedDynamicLeases += areaSummary.RetainedDynamicLeases;
                    details.AddRange(areaSummary.Details);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    failedTargets++;
                    details.Add(new(
                        area.ToString(),
                        patcher.PatcherId,
                        "<area rollback>",
                        "<area>",
                        "RollbackArea",
                        RitsuPatchRollbackOutcome.Failed,
                        ex.GetBaseException().Message));
                    Logger.Warn($"Failed to roll back framework patcher '{area}': {ex.Message}");
                }

            return new(
                removedTargets,
                failedTargets,
                uncertainTargets,
                retainedDynamicLeases,
                details);
        }

        private static void RegisterFrameworkPatcher(FrameworkPatcherArea area, ModPatcher patcher)
        {
            lock (SyncRoot)
            {
                if (!FrameworkPatchersByArea.TryAdd(area, patcher))
                    throw new InvalidOperationException($"Duplicate framework patcher registration for area '{area}'.");
            }
        }

        private static void RegisterMessageTailPatches(ModPatcher patcher)
        {
            JoinDiagnosticsPayloadCodec.EnsureRegistered();
            StateDivergenceSupplementPayloadCodec.EnsureRegistered();
            RunSavedDataLobbyBeginRunMessageTail.EnsureRegistered();
            NetChecksumHandshakeService.EnsureRegistered();
            CombatReplayTailCoordinator.EnsureRegistered();

            RitsuNetMessageBusTailPatches.Register<InitialGameInfoMessage>(
                NetChecksumPatchIds.InitialGameInfoSerialize,
                "Append registered RitsuLib join diagnostics and checksum manifest at the non-inlined message-bus boundary",
                beforeRead: NetChecksumHandshakeService.OnBeforeMessageTailRead,
                maxTotalPacketBytes: NetChecksumHandshakeService.MaxHandshakePacketBytes,
                afterRead: NetChecksumHandshakeService.OnAfterMessageTailRead);
            RitsuNetMessageBusTailPatches.Register<ClientLobbyJoinRequestMessage>(
                NetChecksumPatchIds.ClientLobbyJoinRequestSerialize,
                "Append registered RitsuLib checksum manifest to lobby join requests at the non-inlined message-bus boundary",
                beforeRead: NetChecksumHandshakeService.OnBeforeMessageTailRead,
                omitEmptyTail: true,
                maxTotalPacketBytes: NetChecksumHandshakeService.MaxHandshakePacketBytes,
                afterRead: NetChecksumHandshakeService.OnAfterMessageTailRead);
            RitsuNetMessageBusTailPatches.Register<ClientLoadJoinRequestMessage>(
                NetChecksumPatchIds.ClientLoadJoinRequestSerialize,
                "Append registered RitsuLib checksum manifest to loaded-run join requests at the non-inlined message-bus boundary",
                beforeRead: NetChecksumHandshakeService.OnBeforeMessageTailRead,
                omitEmptyTail: true,
                maxTotalPacketBytes: NetChecksumHandshakeService.MaxHandshakePacketBytes,
                afterRead: NetChecksumHandshakeService.OnAfterMessageTailRead);
            RitsuNetMessageBusTailPatches.Register<ClientRejoinRequestMessage>(
                NetChecksumPatchIds.ClientRejoinRequestSerialize,
                "Append registered RitsuLib checksum manifest to rejoin requests at the non-inlined message-bus boundary",
                beforeRead: NetChecksumHandshakeService.OnBeforeMessageTailRead,
                omitEmptyTail: true,
                maxTotalPacketBytes: NetChecksumHandshakeService.MaxHandshakePacketBytes,
                afterRead: NetChecksumHandshakeService.OnAfterMessageTailRead);
            RitsuNetMessageBusTailPatches.Register<StateDivergenceMessage>(
                "state_divergence_supplement_bus_serialize",
                "Append registered RitsuLib divergence diagnostics at the non-inlined message-bus boundary");
            RitsuNetMessageBusTailPatches.Register<LobbyBeginRunMessage>(
                "ritsulib_run_saved_data_lobby_begin_run_bus_serialize",
                "Append registered new-run data at the non-inlined message-bus boundary",
                static () => RunSavedDataLobbyBeginRunMessageState.SetPendingPayload(null),
                onRequiredWriteFailure: RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads);
            patcher.RegisterPatch<RitsuNetMessageBusTailDeserializePatch>();
        }

        private static void RegisterLifecyclePatches()
        {
            var patcher = CreatePatcher(Const.ModId, "framework-core", "framework core");
            patcher.RegisterPatch<ReflectionHelperModTypeCachePostModLoadPatch>();
            patcher.RegisterPatch<ModTypeDiscoveryPatch>();
            patcher.RegisterPatch<NAudioManagerGuidMappedStudioEventsPatches.PlayOneShot>();
            patcher.RegisterPatch<NAudioManagerGuidMappedStudioEventsPatches.PlayLoop>();
            patcher.RegisterPatch<NAudioManagerGuidMappedStudioEventsPatches.StopLoop>();
            patcher.RegisterPatch<NAudioManagerGuidMappedStudioEventsPatches.SetParam>();
            patcher.RegisterPatch<NAudioManagerGuidMappedStudioEventsPatches.StopAllLoops>();
            patcher.RegisterPatch<NAudioManagerGuidMappedStudioEventsPatches.PlayMusic>();
            patcher.RegisterPatch<NAudioManagerGuidMappedStudioEventsPatches.StopMusic>();
            patcher.RegisterPatch<NAudioManagerGuidMappedStudioEventsPatches.UpdateMusicParameter>();
            patcher.RegisterPatch<NRunMusicControllerGuidMappedStudioEventsPatches.UpdateMusic>();
            patcher.RegisterPatch<NRunMusicControllerGuidMappedStudioEventsPatches.PlayCustomMusic>();
            patcher.RegisterPatch<NRunMusicControllerGuidMappedStudioEventsPatches.StopCustomMusic>();
            patcher.RegisterPatch<NRunMusicControllerGuidMappedStudioEventsPatches.StopMusic>();
            patcher.RegisterPatch<NRunMusicControllerGuidMappedStudioEventsPatches.UpdateMusicParameter>();
            patcher.RegisterPatch<NRunMusicControllerGuidMappedStudioEventsPatches.UpdateAmbience>();
            patcher.RegisterPatch<NRunMusicControllerGuidMappedStudioEventsPatches.TriggerCampfireGoingOut>();
            patcher.RegisterPatch<SavedPropertiesTypeCacheInjectionPatch>();
            patcher.RegisterPatch<SavedAttachedStatePatches.SavedPropertiesFromInternalPatch>();
            patcher.RegisterPatch<SavedAttachedStatePatches.SavedPropertiesFillInternalPatch>();
            patcher.RegisterPatch<ModelSavedDataPatches.SavedPropertiesFromInternalPatch>();
            patcher.RegisterPatch<ModelSavedDataPatches.SavedPropertiesFillInternalPatch>();
            patcher.RegisterPatch<RunSavedDataLoadRunSavePatch>();
            patcher.RegisterPatch<RunSavedDataLoadMultiplayerRunSavePatch>();
            patcher.RegisterPatch<RunSavedDataCanonicalizeSavePatch>();
            patcher.RegisterPatch<RunSavedDataFromSerializablePatch>();
            patcher.RegisterPatch<RunSavedDataToSavePatch>();
            patcher.RegisterPatch<RunSavedDataSaveStoreWritePatch>();
            patcher.RegisterPatch<RunSavedDataSaveRunPatch>();
            patcher.RegisterPatch<RunSavedDataStartRunLobbyCtorPatch>();
            patcher.RegisterPatch<RunSavedDataStartRunLobbyCleanUpPatch>();
            patcher.RegisterPatch<RunSavedDataLobbyPlayerSetReadySerializePatch>();
            patcher.RegisterPatch<RunSavedDataLobbyPlayerSetReadyDeserializePatch>();
            patcher.RegisterPatch<RunSavedDataLobbyPlayerSetReadyHandlerPatch>();
            patcher.RegisterPatch<RunSavedDataLobbyPlayerChangedCharacterSerializePatch>();
            patcher.RegisterPatch<RunSavedDataLobbyPlayerChangedCharacterDeserializePatch>();
            patcher.RegisterPatch<RunSavedDataLobbyPlayerChangedCharacterHandlerPatch>();
            patcher.RegisterPatch<RunSavedDataLobbyPlayerJoinedPatch>();
            patcher.RegisterPatch<RunSavedDataLobbyPlayerLeftPatch>();
            patcher.RegisterPatch<RunSavedDataLobbyHostClientDisconnectedPatch>();
            patcher.RegisterPatch<RunSavedDataStartRunLobbySetReadyPatch>();
            patcher.RegisterPatch<RunSavedDataPrepareNewRunPayloadPatch>();
            patcher.RegisterPatch<RunSavedDataPrepareSingleplayerNewRunPayloadPatch>();
            patcher.RegisterPatch<RunSavedDataInitializeNewRunPatch>();
            patcher.RegisterPatch<RunSavedDataClientLoadJoinResponseMessageSerializePatch>();
            patcher.RegisterPatch<RunSavedDataClientLoadJoinResponseMessageDeserializePatch>();
            patcher.RegisterPatch<RunSavedDataClientRejoinResponseMessageSerializePatch>();
            patcher.RegisterPatch<RunSavedDataClientRejoinResponseMessageDeserializePatch>();
            patcher.RegisterPatch<RunSavedDataCombatReplaySerializePatch>();
            patcher.RegisterPatch<RunSavedDataCombatReplayDeserializePatch>();
            patcher.RegisterPatch<ProgressStatePreserveUnknownRecordsFromSerializablePatch>();
            patcher.RegisterPatch<ProgressStatePreserveUnknownRecordsToSerializablePatch>();
            patcher.RegisterPatch<ProgressStatePreserveUnknownRecordsLoadProgressPatch>();
            patcher.RegisterPatch<RawProgressOrdinarySavePatch>();
            patcher.RegisterPatch<RawProgressLoadPatch>();
            patcher.RegisterPatch<RawProgressProfileMutationPatch>();
            patcher.RegisterPatch<ModelCloneRegistryPatch>();
            patcher.RegisterPatch<CoreInitializationLifecyclePatch>();
            patcher.RegisterPatch<ModsLoadedLifecyclePatch>();
            patcher.RegisterPatch<DevConsoleAutocompleteEnhancementPatch>();
            patcher.RegisterPatch<DevConsoleAutocompleteUnlockArgumentPatch>();
            patcher.RegisterPatch<RitsuSteamInputManifestInstallPatch>();
            patcher.RegisterPatch<RitsuSteamInputBackendProcessPatch>();
            patcher.RegisterPatch<SteamWorkshopRuntimeInstallCallbackPatch>();
            patcher.RegisterPatch<DevConsoleAutocompleteApplyCandidatePatch>();
#if !STS2_AT_LEAST_0_109_0
            patcher.RegisterPatch<DevConsoleAutocompleteGhostTextPatch>();
#endif
            patcher.RegisterPatch<DevConsoleHistoryNavigationInputPatch>();
            patcher.RegisterPatch<DevConsoleHistoryNavigationProcessCommandPatch>();
            patcher.RegisterPatch<DevConsoleHistoryNavigationHideConsolePatch>();
            patcher.RegisterPatch<DevConsoleHistoryNavigationShowConsolePatch>();
            patcher.RegisterPatch<NMainMenuContinueRunMissingCharacterPatch>();
            patcher.RegisterPatch<NMainMenuReadyLifecyclePatch>();
            patcher.RegisterPatch<NGameStartupErrorUpdateCheckPatch>();
            patcher.RegisterPatch<NContinueRunInfoShowInfoModelNotFoundPatch>();
            patcher.RegisterPatch<NRunHistoryRefreshAndSelectRunSuppressRethrowPatch>();
            patcher.RegisterOptionalPatch<SentryDiagnosticsTelemetryPatch>();
            patcher.RegisterOptionalPatch<GodotExceptionDiagnosticsPatch>();
#if !STS2_AT_LEAST_0_110_0
            patcher.RegisterOptionalPatch<SentryGdExtensionShutdown1071WorkaroundPatch>();
#endif
            patcher.RegisterPatch<RunHistoryMissingModelDbGetByIdTranspilerPatch>();
            patcher.RegisterPatch<NRunHistoryDroppedFilePreviewPatch>();
            patcher.RegisterPatch<NMultiplayerLoadGameScreenBeginRunMissingCharacterPatch>();
            patcher.RegisterPatch<NMultiplayerTestCharacterPaginatorAllCharactersPatch>();
            patcher.RegisterPatch<NCustomRunLoadScreenBeginRunMissingCharacterPatch>();
            patcher.RegisterPatch<RitsuLibModelDbInitPostfixPatch>();
            patcher.RegisterPatch<LocManagerInitializeI18NBridgePatch>();
            patcher.RegisterPatch<LocManagerGetTableI18NBridgePatch>();
            patcher.RegisterPatch<LocStringGetRawTextI18NBridgePatch>();
            patcher.RegisterPatch<LocStringStaticExistsI18NBridgePatch>();
            patcher.RegisterPatch<LocStringExistsI18NBridgePatch>();
            patcher.RegisterPatch<LocStringGetRandomWithPrefixI18NBridgePatch>();
            patcher.RegisterPatch<LocTableGetLocStringCompatibilityPatch>();
            patcher.RegisterPatch<LocTableGetRawTextCompatibilityPatch>();
            patcher.RegisterPatch<LocManagerLoadLocFormattersPostfixPatch>();
            patcher.RegisterPatch<AncientDialoguePopulateLocKeysPatch>();
            patcher.RegisterPatch<AncientEventInitialOptionsRegistryPatch>();
            patcher.RegisterPatch<TrashHeapCardsRegistryPatch>();
            patcher.RegisterPatch<TrashHeapRelicsRegistryPatch>();
            patcher.RegisterPatch<ModAncientActValidityPatch>();
            patcher.RegisterPatch<ModEncounterActValidityPatch>();
            patcher.RegisterPatch<TheArchitectLoadDialogueMissingFallbackPatch>();
            patcher.RegisterPatch<ModelRegistryLifecyclePatch>();
            patcher.RegisterPatch<GameNodeLifecyclePatch>();
            patcher.RegisterPatch<GameReadyLifecyclePatch>();
            patcher.RegisterPatch<RunLifecyclePatch>();
            patcher.RegisterPatch<RunCleaningUpLifecyclePatch>();
            patcher.RegisterPatch<RitsuLibSidecarNetReceivePatch>();
            patcher.RegisterPatch<RitsuLibSidecarNativeTrailerSendPatch>();
            if (!RitsuLibMobileSteamRuntime.SuppressNativeSteamIntegration)
                patcher.RegisterPatch<RitsuLibSidecarNativeTrailerSteamSendPatch>();
            patcher.RegisterPatch<RitsuLibSidecarSyncNetBufferPatch>();
            patcher.RegisterPatch<RitsuLibSidecarSyncLocationChangedPatch>();
            patcher.RegisterPatch<RitsuLibManagedNetActionMessagePatches.RequestSerialize>();
            patcher.RegisterPatch<RitsuLibManagedNetActionMessagePatches.QueueSend>();
            patcher.RegisterPatch<RitsuLibManagedNetActionMessagePatches.BusDeserialize>();
            patcher.RegisterPatch<RitsuLibManagedNetActionMessagePatches.RequestDeserialize>();
            patcher.RegisterPatch<RitsuLibManagedNetActionMessagePatches.AnnouncementSerialize>();
            patcher.RegisterPatch<RitsuLibManagedNetActionMessagePatches.AnnouncementDeserialize>();
            patcher.RegisterPatch<RitsuLibManagedNetActionMessagePatches.ReplayEventSerialize>();
            patcher.RegisterPatch<RitsuLibManagedNetActionMessagePatches.ReplayEventDeserialize>();
            patcher.RegisterPatch<ModModelIdentityPlayerRunStatePatch>();
            patcher.RegisterPatch<Models.HookedSingletonCreatePatch>();
            patcher.RegisterPatch<Models.HookedSingletonCombatResetPatch>();
            patcher.RegisterPatch<Models.HookedSingletonReleasePatch>();
#if !STS2_AT_LEAST_0_113_0
            patcher.RegisterPatch<Models.HookedSingletonCombatContextPatch>();
            patcher.RegisterPatch<Models.HookedSingletonInitializePatch>();
            patcher.RegisterPatch<Models.HookedSingletonCombatEndPatch>();
#endif
            patcher.RegisterPatch<ModModelIdentityRunStateAddCardPatch>();
            patcher.RegisterPatch<ModModelIdentityRunStateRemoveCardPatch>();
            patcher.RegisterPatch<ModModelIdentityCombatStateAddCardPatch>();
            patcher.RegisterPatch<ModModelIdentityCombatStateRemoveCardPatch>();
            patcher.RegisterPatch<CardCmdTransformPatch>();
            patcher.RegisterPatch<ModModelIdentityPlayerAddRelicPatch>();
            patcher.RegisterPatch<ModModelIdentityPlayerRemoveRelicPatch>();
            patcher.RegisterPatch<ModModelIdentityPlayerAddPotionPatch>();
            patcher.RegisterPatch<ModModelIdentityPlayerRemovePotionPatch>();
            patcher.RegisterPatch<ModModelIdentityPowerApplyPatch>();
            patcher.RegisterPatch<ModModelIdentityPowerRemovePatch>();
            patcher.RegisterPatch<ModModelIdentityOrbEnqueuePatch>();
            patcher.RegisterPatch<ModModelIdentityOrbInsertPatch>();
            patcher.RegisterPatch<ModModelIdentityOrbRemovePatch>();
            patcher.RegisterPatch<ModModelIdentityOrbClearPatch>();
            patcher.RegisterPatch<ModModelIdentityEnchantmentPatch>();
            patcher.RegisterPatch<ModModelIdentityAfflictionPatch>();
            patcher.RegisterPatch<ModModelIdentityCardAttachmentRemovalPatch>();
            patcher.RegisterPatch<ModModelIdentityCombatStateAddCreaturePatch>();
            patcher.RegisterPatch<ModModelIdentityCombatStateRemoveCreaturePatch>();
            patcher.RegisterPatch<ModModelIdentityPlayerSyncPatch>();
            patcher.RegisterPatch<ModModelIdentityCombatResetPatch>();
            patcher.RegisterPatch<ModModelIdentityRunCleanUpPatch>();
            patcher.RegisterPatch<ModModelIdentityRunActivatePatch>();
            patcher.RegisterPatch<ModModelIdentityCloneCardScopePatch>();
            patcher.RegisterPatch<RitsuLibSidecarLobbyHelloPatch>();
            patcher.RegisterPatch<RitsuLibSidecarStartRunLobbyHostClientConnectedPatch>();
            patcher.RegisterPatch<RitsuLibSidecarStartRunLobbyHostClientDisconnectedPatch>();
            patcher.RegisterPatch<RitsuLibSidecarPreRunCapabilityGatePatch>();
            patcher.RegisterPatch<RitsuLibSidecarChecksumDivergenceRelayPatch>();
            RegisterMessageTailPatches(patcher);
            patcher.RegisterPatch<JoinFailureDiagnosticsBeginAttemptPatch>();
            patcher.RegisterPatch<JoinFailureDiagnosticsInitialInfoPatch>();
            patcher.RegisterPatch<JoinFailureDiagnosticsPopupCreatePatch>();
            patcher.RegisterPatch<JoinFailureDiagnosticsPopupReadyPatch>();
            patcher.RegisterPatch<StateDivergenceDiagnosticsLogPatch>();
            patcher.RegisterPatch<StateDivergenceDiagnosticsPopupCreatePatch>();
            patcher.RegisterPatch<StateDivergenceDiagnosticsPopupReadyPatch>();
            patcher.RegisterPatch<NetChecksumHostOnPacketReceivedPatch>();
            patcher.RegisterPatch<NetChecksumClientOnPacketReceivedPatch>();
            patcher.RegisterPatch<NetChecksumHostOnPeerConnectedPatch>();
            patcher.RegisterPatch<NetChecksumHostOnPeerDisconnectedPatch>();
            patcher.RegisterPatch<NetChecksumClientLifecycleResetPatch>();
            patcher.RegisterPatch<NetChecksumBusSendMessageToAllHandlersPatch>();
            patcher.RegisterPatch<NetChecksumJoinFlowInitialGameInfoPatch>();
            patcher.RegisterPatch<NetChecksumJoinFlowLifecycleTimeoutPatch>();
            patcher.RegisterPatch<NetChecksumJoinFlowCancelPatch>();
            patcher.RegisterPatch<NetChecksumStartRunLobbyJoinRequestPatch>();
            patcher.RegisterPatch<NetChecksumLoadRunLobbyJoinRequestPatch>();
            patcher.RegisterPatch<NetChecksumRunLobbyRejoinRequestPatch>();
            patcher.RegisterPatch<NetChecksumHostInitialInfoFailClosedPatch>();
            patcher.RegisterPatch<NetChecksumLoadRunLobbyEarlyDisconnectPatch>();
            patcher.RegisterPatch<NetChecksumStartRunLobbyEarlyDisconnectPatch>();
            patcher.RegisterPatch<NetChecksumTrackerCtorPatch>();
            patcher.RegisterPatch<NetChecksumTrackerPublicReentrancyPatch>();
            patcher.RegisterPatch<NetChecksumTrackerObtainPatch>();
            patcher.RegisterPatch<NetChecksumFullStateFromRunPatch>();
            patcher.RegisterPatch<NetChecksumTrackerGeneratePatch>();
            patcher.RegisterPatch<NetChecksumFullStateAnonymizedPatch>();
            patcher.RegisterPatch<NetChecksumCombatReplayAnonymizedPatch>();
            patcher.RegisterPatch<NetChecksumTrackerLoadReplayPatch>();
            patcher.RegisterPatch<NetChecksumTrackerCheckReplayPatch>();
            patcher.RegisterPatch<NetChecksumCompareChecksumsSupplementPatch>();
            patcher.RegisterPatch<RunEndedLifecyclePatch>();
            patcher.RegisterPatch<CombatSetUpLifecyclePatch>();
            patcher.RegisterPatch<BeforeCombatStartLifecyclePatch>();
            patcher.RegisterPatch<AfterCombatEndLifecyclePatch>();
            patcher.RegisterPatch<AfterCombatVictoryLifecyclePatch>();
            patcher.RegisterPatch<BeforeSideTurnStartLifecyclePatch>();
            patcher.RegisterPatch<AfterSideTurnStartLifecyclePatch>();
            patcher.RegisterPatch<BeforeCardPlayedLifecyclePatch>();
            patcher.RegisterPatch<AfterCardPlayedLifecyclePatch>();
            patcher.RegisterPatch<AfterCardChangedPilesLifecyclePatch>();
            patcher.RegisterPatch<AfterCardDrawnLifecyclePatch>();
            patcher.RegisterPatch<AfterCardDiscardedLifecyclePatch>();
            patcher.RegisterPatch<AfterCardExhaustedLifecyclePatch>();
            patcher.RegisterPatch<BeforeFlushLifecyclePatch>();
            patcher.RegisterPatch<AfterFlushLifecyclePatch>();
            patcher.RegisterPatch<BeforeDeathLifecyclePatch>();
            patcher.RegisterPatch<AfterDeathLifecyclePatch>();
            patcher.RegisterPatch<AfterGoldGainedLifecyclePatch>();
            patcher.RegisterPatch<AfterPotionProcuredLifecyclePatch>();
            patcher.RegisterPatch<AfterPotionDiscardedLifecyclePatch>();
            patcher.RegisterPatch<AfterRewardTakenLifecyclePatch>();
            patcher.RegisterPatch<GoldLossLifecyclePatch>();
            patcher.RegisterPatch<RelicObtainedLifecyclePatch>();
            patcher.RegisterPatch<RelicRemovedLifecyclePatch>();
            patcher.RegisterPatch<BeforeRoomEnteredLifecyclePatch>();
            patcher.RegisterPatch<AfterRoomEnteredLifecyclePatch>();
            patcher.RegisterPatch<ActHookLifecyclePatch>();
            patcher.RegisterPatch<AttackCommandExecuteHitHookPatch>();
            patcher.RegisterPatch<CreatureCmdHealHookPatch>();
            patcher.RegisterPatch<BeforeAttackLifecyclePatch>();
            patcher.RegisterPatch<AfterAttackLifecyclePatch>();
            patcher.RegisterPatch<AfterBlockBrokenLifecyclePatch>();
            patcher.RegisterPatch<AfterBlockClearedLifecyclePatch>();
            patcher.RegisterPatch<BeforeBlockGainedLifecyclePatch>();
            patcher.RegisterPatch<AfterBlockGainedLifecyclePatch>();
            patcher.RegisterPatch<PlayerCmdGainEnergyHookPatch>();
            patcher.RegisterPatch<PlayerCmdGainStarsHookPatch>();
            patcher.RegisterPatch<BeforeCardAutoPlayedLifecyclePatch>();
            patcher.RegisterPatch<AfterCardEnteredCombatLifecyclePatch>();
            patcher.RegisterPatch<AfterCardGeneratedForCombatLifecyclePatch>();
            patcher.RegisterPatch<BeforeCardRemovedLifecyclePatch>();
            patcher.RegisterPatch<AfterCreatureAddedToCombatLifecyclePatch>();
            patcher.RegisterPatch<AfterCurrentHpChangedLifecyclePatch>();
            patcher.RegisterPatch<AfterEnergyGainedLifecyclePatch>();
            patcher.RegisterPatch<AfterEnergyResetLifecyclePatch>();
            patcher.RegisterPatch<AfterEnergySpentLifecyclePatch>();
            patcher.RegisterPatch<BeforeHandDrawLifecyclePatch>();
            patcher.RegisterPatch<AfterHandEmptiedLifecyclePatch>();
            patcher.RegisterPatch<AfterItemPurchasedLifecyclePatch>();
            patcher.RegisterPatch<AfterMapGeneratedLifecyclePatch>();
            patcher.RegisterPatch<AfterPlayerTurnStartLifecyclePatch>();
            patcher.RegisterPatch<BeforePotionUsedLifecyclePatch>();
            patcher.RegisterPatch<AfterPotionUsedLifecyclePatch>();
            patcher.RegisterPatch<AfterRestSiteHealLifecyclePatch>();
            patcher.RegisterPatch<AfterRestSiteSmithLifecyclePatch>();
            patcher.RegisterPatch<AfterShuffleLifecyclePatch>();
            patcher.RegisterPatch<AfterStarsGainedLifecyclePatch>();
            patcher.RegisterPatch<AfterStarsSpentLifecyclePatch>();
            patcher.RegisterPatch<AfterSummonLifecyclePatch>();
            patcher.RegisterPatch<AfterTakingExtraTurnLifecyclePatch>();
            patcher.RegisterPatch<BeforeTurnEndLifecyclePatch>();
            patcher.RegisterPatch<AfterTurnEndLifecyclePatch>();
            patcher.RegisterPatch<RoomExitLifecyclePatch>();
            patcher.RegisterPatch<ActEnteringLifecyclePatch>();
            patcher.RegisterPatch<RewardsScreenContinuingLifecyclePatch>();
            patcher.RegisterPatch<ActEnterMapSelectionSyncPatch>();
            patcher.RegisterPatch<ProfileIdInitializedLifecyclePatch>();
            patcher.RegisterPatch<ProfileSwitchLifecyclePatch>();
            patcher.RegisterPatch<ProgressSaveLifecyclePatch>();
            patcher.RegisterPatch<ProfileDeleteLifecyclePatch>();
            patcher.RegisterPatch<ModDataCloudSyncPatches.AfterInitProfileId>();
            patcher.RegisterPatch<ModDataCloudSyncPatches.AfterSwitchProfileId>();
            patcher.RegisterPatch<RunSavingLifecyclePatch>();
            patcher.RegisterPatch<EpochObtainedLifecyclePatch>();
            patcher.RegisterPatch<EpochRevealedLifecyclePatch>();
            patcher.RegisterPatch<UnlockIncrementLifecyclePatch>();
            patcher.RegisterPatch<GameOverScreenLifecyclePatch>();
            patcher.RegisterPatch<NHealthBarReadyForecastPatch>();
            patcher.RegisterPatch<NHealthBarRefreshForegroundOrderedPatch>();
            patcher.RegisterPatch<NHealthBarContainerResizeForecastPatch>();
            patcher.RegisterPatch<CardModelShouldGlowGoldRegistryPatch>();
            patcher.RegisterPatch<CardModelShouldGlowRedRegistryPatch>();
            patcher.RegisterPatch<CardModelSetToFreeThisTurnBindingPatch>();
            patcher.RegisterPatch<CardModelFreeThisTurnEndCleanupPatch>();
            patcher.RegisterPatch<CardModelFreeAfterPlayedCleanupPatch>();
            patcher.RegisterPatch<CardModelSetToFreeThisCombatBindingPatch>();
            patcher.RegisterPatch<NHandCardHolderUpdateCardHandOutlinePatch>();
            patcher.RegisterPatch<NHandCardHolderFlashHandOutlinePatch>();
            patcher.RegisterPatch<NHandCardHolderDynamicOutlineTickPatch>();
            patcher.RegisterPatch<NHealthBarRefreshMiddlegroundForecastPatch>();
            patcher.RegisterPatch<NHealthBarRefreshTextForecastPatch>();
            patcher.RegisterPatch<NPowerExtraCornerAmountLabelsPatch>();
            patcher.RegisterPatch<NPowerExtraCornerAmountLabelsExitTreePatch>();
            patcher.RegisterPatch<NRelicInventoryHolderExtraCornerAmountLabelsPatch>();
            patcher.RegisterPatch<NRelicInventoryHolderExtraCornerAmountLabelsExitTreePatch>();
            patcher.RegisterPatch<NRelicInventoryAddVisibilityPatch>();
            patcher.RegisterPatch<NRelicInventoryRemoveVisibilityPatch>();
            patcher.RegisterPatch<NRelicInventoryAnimateVisibilityPatch>();
            patcher.RegisterPatch<RelicModelHoverTipsVisibilityPatch>();
            patcher.RegisterPatch<RelicModelHoverTipsExcludingRelicVisibilityPatch>();
            patcher.RegisterPatch<NRelicBasicHolderVisibilityPatch>();
            patcher.RegisterPatch<NMultiplayerPlayerStateRelicObtainedVisibilityPatch>();
            patcher.RegisterPatch<NMultiplayerPlayerStateRelicRemovedVisibilityPatch>();
            patcher.RegisterPatch<NMultiplayerPlayerExpandedStateRelicClickVisibilityPatch>();
            patcher.RegisterPatch<NMultiplayerPlayerExpandedStateReadyVisibilityPatch>();
            patcher.RegisterPatch<HoveredModelTrackerRelicVisibilityPatch>();
            patcher.RegisterPatch<NIntentExtraCornerAmountLabelsPatch>();
            patcher.RegisterPatch<NIntentExtraCornerAmountLabelsExitTreePatch>();
            patcher.RegisterPatch<ArchaicToothGetTranscendenceStarterCardPatch>();
            patcher.RegisterPatch<ArchaicToothGetTranscendenceTransformedCardPatch>();
            patcher.RegisterPatch<ArchaicToothTranscendenceCardsPatch>();
            patcher.RegisterPatch<DustyTomeSetupForPlayerPatch>();
            patcher.RegisterPatch<TouchOfOrobasGetUpgradedStarterRelicPatch>();
            patcher.RegisterPatch<CardModelIsValidTargetAnyPlayerPatch>();
            patcher.RegisterPatch<NCardPlayTryPlayCardAnyPlayerPatch>();
            patcher.RegisterPatch<NMouseCardPlayTargetSelectionAnyPlayerPatch>();
            patcher.RegisterPatch<NControllerCardPlayStartAnyPlayerPatch>();
            patcher.RegisterPatch<NControllerCardPlaySingleTargetingAnyPlayerPatch>();
            patcher.RegisterPatch<CardCmdAutoPlayAnyPlayerPatch>();
            patcher.RegisterPatch<ModelDbInitCustomTargetTypeRegistrationPatch>();
            patcher.RegisterPatch<CardCmdAutoPlayCustomSingleTargetPatch>();
            patcher.RegisterPatch<AttackCommandGetPossibleTargetsCustomTargetTypePatch>();
            patcher.RegisterPatch<NCardPlayShowMultiCreatureTargetingVisualsCustomTargetTypePatch>();
            patcher.RegisterPatch<ActionTargetExtensionsIsSingleTargetCustomTargetTypePatch>();
            patcher.RegisterPatch<NTargetManagerAllowedToTargetCreatureCustomTargetTypePatch>();
            patcher.RegisterPatch<CardModelCanPlayTargetingCustomTargetTypePatch>();
            patcher.RegisterPatch<CardModelIsValidTargetCustomTargetTypePatch>();
            patcher.RegisterPatch<PotionModelIsValidTargetCustomTargetTypePatch>();
            patcher.RegisterPatch<NCardPlayTryPlayCardCustomTargetTypePatch>();
            patcher.RegisterPatch<NMouseCardPlayTargetSelectionCustomTargetTypePatch>();
            patcher.RegisterPatch<NControllerCardPlayStartCustomTargetTypePatch>();
            patcher.RegisterPatch<NControllerCardPlaySingleTargetingCustomTargetTypePatch>();
            patcher.RegisterPatch<NPotionPopupCustomTargetLabelPatch>();
            patcher.RegisterPatch<NPotionHolderUsePotionCustomSingleTargetPatch>();
            patcher.RegisterPatch<PotionModelOnUseWrapperCustomMultiTargetVfxPatch>();
            patcher.RegisterPatch<CardKeywordGetTitleModRoutePatch>();
            patcher.RegisterPatch<CardKeywordGetDescriptionModRoutePatch>();
            patcher.RegisterPatch<CardKeywordGetCardTextModRoutePatch>();
            patcher.RegisterPatch<HoverTipFactoryFromKeywordPatch>();
            patcher.RegisterPatch<CardModelHoverTipsModKeywordPatch>();
            patcher.RegisterPatch<ModelCapabilityHookListenerPatches.RunStateHookListenersPatch>();
            patcher.RegisterPatch<HookListenerSnapshotPatches.SnapshotPatch>();
            patcher.RegisterPatch<HookListenerSnapshotPatches.DisposePatch>();
            patcher.RegisterPatch<EmptyModelHookDetourPatch>();
            patcher.RegisterPatch<EmptyModelHookDispatchPatch>();
            patcher.RegisterPatch<ModelCapabilityHookListenerPatches.CombatStateHookListenersPatch>();
            RegisterPerformancePatches(patcher);
            patcher.RegisterPatch<ModelCapabilityHookListenerPatches.HookPlayerChoiceContextConstructorPatch>();
            patcher.RegisterPatch<CombatHistoryClearSecondaryResourcesPatch>();
            patcher.RegisterPatch<CardModelCanPlaySecondaryResourcesPatch>();
            patcher.RegisterPatch<CardModelSpendResourcesSecondaryResourcesPatch>();
            patcher.RegisterPatch<CardCmdAutoPlaySecondaryResourceXCapturePatch>();
            patcher.RegisterPatch<CardModelOnPlayWrapperSecondaryResourcesPatch>();
            patcher.RegisterPatch<HookBeforeCardPlayedSecondaryResourcesPatch>();
            patcher.RegisterPatch<CardModelEndOfTurnSecondaryResourcesPatch>();
            patcher.RegisterPatch<HookAfterSideTurnStartSecondaryResourcesPatch>();
            patcher.RegisterPatch<NCombatUiActivateSecondaryResourcesPatch>();
            patcher.RegisterPatch<NCombatUiAnimOutSecondaryResourcesPatch>();
            patcher.RegisterPatch<NCombatUiDeactivateSecondaryResourcesPatch>();
            patcher.RegisterPatch<NMultiplayerPlayerStateCombatSetUpSecondaryResourcesPatch>();
            patcher.RegisterPatch<NMultiplayerPlayerStateCombatEndedSecondaryResourcesPatch>();
            patcher.RegisterPatch<NCardUpdateVisualsSecondaryResourceCardUiPatch>();
            patcher.RegisterPatch<OrbModelCapabilityPatches.OrbQueueBeforeTurnEndPatch>();
            patcher.RegisterPatch<OrbModelCapabilityPatches.OrbQueueAfterTurnStartPatch>();
            patcher.RegisterPatch<OrbModelCapabilityPatches.OrbCmdPassivePatch>();
#if STS2_AT_LEAST_0_108_0
            patcher.RegisterPatch<OrbModelCapabilityPatches.OrbModelTriggerPassivePatch>();
#endif
            patcher.RegisterPatch<OrbModelCapabilityPatches.AfterOrbEvokedHookPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.UpdateDynamicVarPreviewPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.TitlePatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.TypeTextPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.CardTypePatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.CardRarityPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.TargetTypePatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.TagsPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.EnergyCostPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.HasLocalEnergyCostModifierPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.StarCostPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.StarCostColorPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.IsPlayablePatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.HasTurnEndInHandEffectPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.ResultPileTypeForCardPlayPatch>();
            patcher.RegisterPatch<CardOnPlayHookPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.TransformCarryOverPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.FromSerializableUpgradeReplayPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.UpgradeInternalPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.FinalizeUpgradeInternalPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.DowngradeInternalPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.TransformPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.DescriptionPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.HoverTipsPatch>();
            patcher.RegisterPatch<CardOverlayCapabilityPatches.ReloadOverlayPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.ShouldGlowGoldPatch>();
            patcher.RegisterPatch<CardModelCapabilityPatches.ShouldGlowRedPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.RelicDynamicDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.RelicDynamicEventDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.PotionDynamicDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.EnchantmentDynamicDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.EnchantmentDynamicExtraCardTextPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.AfflictionDynamicDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.AfflictionDynamicExtraCardTextPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.PowerDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.PowerSmartDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.PowerRemoteDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.OrbDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.OrbSmartDescriptionPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.RelicHoverTipsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.RelicHoverTipsExcludingRelicPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.PowerHoverTipsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.OrbHoverTipsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.PotionHoverTipsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.AfflictionHoverTipsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.EnchantmentHoverTipsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.CardRunAssetPathsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.CharacterAssetPathsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.CharacterSelectAssetPathsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.OrbAssetPathsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.MonsterAssetPathsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.ActAssetPathsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.EncounterAssetPathsPatch>();
            patcher.RegisterPatch<ModelDisplayCapabilityPatches.EventAssetPathsPatch>();
            patcher.RegisterPatch<CardRewardToSerializablePatch>();
            patcher.RegisterPatch<LinkedRewardSetToSerializablePatch>();
            patcher.RegisterPatch<CombatRoomToSerializableRewardExtPatch>();
            patcher.RegisterPatch<CombatRoomFromSerializableRewardExtPatch>();
            patcher.RegisterPatch<BaseLibCombatRoomRewardRestorePatch>();
            patcher.RegisterPatch<RewardFromSerializableExtPatch>();
            patcher.RegisterPatch<LinkedRewardSetOnSelectPatch>();
            patcher.RegisterPatch<LinkedRewardSetSelectLocalRewardPatch>();
            patcher.RegisterPatch<LinkedRewardSetHandleSelectedMessagePatch>();
            patcher.RegisterPatch<ModCardPileGetPatch>();
            patcher.RegisterPatch<ModCardPileIsCombatPatch>();
            patcher.RegisterPatch<ModCardPileGetTargetPositionPatch>();
            patcher.RegisterPatch<ModCardPileShuffleVfxStartPositionPatch>();
            patcher.RegisterPatch<ModCardPileAllPilesPatch>();
            patcher.RegisterPatch<ModCardPilePlayerPilesPatch>();
            patcher.RegisterPatch<ModCardPileFindOnTablePatch>();
            patcher.RegisterPatch<ModCardPileCombatPilesContainerReadyPatch>();
            patcher.RegisterPatch<ModCardPileCombatPilesContainerInitializePatch>();
            patcher.RegisterPatch<ModCardPileTopBarReadyPatch>();
            patcher.RegisterPatch<ModCardPileTopBarInitializePatch>();
            patcher.RegisterPatch<ModCardPileCombatUiReadyPatch>();
            patcher.RegisterPatch<ModCardPileCombatUiActivatePatch>();
            patcher.RegisterPatch<ModExtraHandCardPileSemanticPatch>();
            patcher.RegisterPatch<ModExtraHandCanPlaySemanticPatch>();
            patcher.RegisterPatch<ModExtraHandCardVisualSemanticPatch>();
            patcher.RegisterPatch<ModExtraHandHandViewPatch>();
            patcher.RegisterPatch<ModExtraHandQueryPatch>();
            patcher.RegisterPatch<ModExtraHandPlayableFlashPatch>();
            patcher.RegisterPatch<ModExtraHandVanillaCardPlaySwitchPatch>();
            patcher.RegisterPatch<ModExtraHandCardPlayCancelPatch>();
#if STS2_AT_LEAST_0_110_0
            patcher.RegisterPatch<ModExtraHandCardEntryPreparationPatch>();
#endif
            patcher.RegisterPatch<ModExtraHandCardEntryPatch>();
            patcher.RegisterPatch<ModExtraHandCardAddPatch>();
            patcher.RegisterPatch<ModExtraHandCardMovePatch>();
            patcher.RegisterPatch<ModCardPileScreenViewPatch>();
            patcher.RegisterPatch<ModTopBarActionButtonReadyPatch>();
            patcher.RegisterPatch<ModTopBarActionButtonInitializePatch>();
            patcher.RegisterPatch<FontManagerClearCacheShellThemePatch>();
            patcher.RegisterPatch<MegaRichTextLabelReadyModRichTextEffectPatch>();
            patcher.RegisterPatch<MegaRichTextLabelSetTextAutoSizeModRichTextEffectPatch>();
            RegisterFrameworkPatcher(FrameworkPatcherArea.Core, patcher);
        }

        private static void RegisterContentAssetPatches()
        {
            var patcher = CreatePatcher(Const.ModId, "framework-content-assets", "content assets");
            patcher.RegisterPatch<EpochPortraitPathPatch>();
            patcher.RegisterPatch<EpochBigPortraitPathPatch>();
#if !STS2_AT_LEAST_0_108_0
            patcher.RegisterPatch<EpochArtPlaceholderPatch>();
#endif
            patcher.RegisterPatch<CardPortraitPathPatch>();
#if STS2_AT_LEAST_0_113_0
            patcher.RegisterPatch<CardBigPortraitPatch>();
#endif
            patcher.RegisterPatch<CardBetaPortraitPathPatch>();
            patcher.RegisterPatch<CardPortraitAvailabilityPatch>();
            patcher.RegisterPatch<CardBetaPortraitAvailabilityPatch>();
            patcher.RegisterPatch<CardTextureOverridePatch>();
            patcher.RegisterPatch<HoverTipCardVisualContextPatch>();
            patcher.RegisterPatch<CardPortraitBorderTexturePatch>();
            patcher.RegisterPatch<CardEnergyIconTexturePatch>();
            patcher.RegisterPatch<CardAncientBorderTexturePatch>();
            patcher.RegisterPatch<CardAncientTextBgTexturePatch>();
            patcher.RegisterPatch<CardFrameMaterialPatch>();
            patcher.RegisterPatch<CardPoolFrameMaterialPatch>();
            patcher.RegisterPatch<CardPoolDeckViewStylePatch>();
            patcher.RegisterPatch<CardVisualRefreshPatch>();
            patcher.RegisterPatch<CardVisualPoolResetPatch>();
            patcher.RegisterPatch<CardAllPortraitPathsPatch>();
            patcher.RegisterPatch<CardOverlayPathPatch>();
            patcher.RegisterPatch<CardOverlayAvailabilityPatch>();
            patcher.RegisterPatch<CardOverlayCreatePatch>();
            patcher.RegisterPatch<CardBannerTexturePatch>();
            patcher.RegisterPatch<CardBannerMaterialPatch>();
            patcher.RegisterPatch<CardDynamicVarTooltipPatch>();
            patcher.RegisterPatch<DynamicVarTooltipClonePatch>();
            patcher.RegisterPatch<ContentSourceKeywordHoverTipPatch>();
            patcher.RegisterPatch<ContentSourceStaticHoverTipPatch>();
            patcher.RegisterPatch<ContentSourceEnergyHoverTipPatch>();
            patcher.RegisterPatch<ContentSourceCardHoverTipsPatch>();
            patcher.RegisterPatch<ContentSourceModelHoverTipPatch>();
            patcher.RegisterPatch<ContentSourcePotionFactoryHoverTipPatch>();
            patcher.RegisterPatch<ContentSourcePowerHoverTipsPatch>();
            patcher.RegisterPatch<ContentSourceNHoverTipSetShowPatch>();
            patcher.RegisterPatch<ContentSourceCreatureHoverTipsPatch>();
            patcher.RegisterPatch<ContentSourceEventLayoutBadgePatch>();
            patcher.RegisterPatch<ModKeywordCardDescriptionPatches>();
            patcher.RegisterPatch<EnergyIconHelperPathPatch>();
            patcher.RegisterPatch<EnergyIconFormatterPatch>();

            patcher.RegisterPatch<RelicIconPathPatch>();
            patcher.RegisterPatch<RelicPackedIconOutlinePathPatch>();
            patcher.RegisterPatch<RelicTexturePatch>();
            patcher.RegisterPatch<RelicIconOutlineTexturePatch>();
            patcher.RegisterPatch<RelicBigIconTexturePatch>();

            patcher.RegisterPatch<PowerIconPathPatch>();
            patcher.RegisterPatch<PowerTexturePatch>();
            patcher.RegisterPatch<PowerBigIconTexturePatch>();
            patcher.RegisterPatch<PowerResolvedBigIconPathPatch>();

            patcher.RegisterPatch<OrbIconPatch>();
            patcher.RegisterPatch<OrbSpritePathPatch>();
            patcher.RegisterPatch<OrbAssetPathsPatch>();
            patcher.RegisterPatch<NOrbValueDisplayPolicyPatch>();

            patcher.RegisterPatch<PotionImagePathPatch>();
            patcher.RegisterPatch<PotionOutlinePathPatch>();
            patcher.RegisterPatch<PotionTexturePatch>();
            patcher.RegisterPatch<PotionOutlineTexturePatch>();

            patcher.RegisterPatch<AfflictionOverlayPathPatch>();
            patcher.RegisterPatch<AfflictionHasOverlayPatch>();
            patcher.RegisterPatch<AfflictionCreateOverlayPatch>();

            patcher.RegisterPatch<EnchantmentIntendedIconPathPatch>();
            patcher.RegisterPatch<ModifierIconPathPatch>();

            patcher.RegisterPatch<ActBackgroundScenePathPatch>();
            patcher.RegisterPatch<ActRestSiteBackgroundPathPatch>();
            patcher.RegisterPatch<ActMapBackgroundPathPatch>();
            patcher.RegisterPatch<ActMapMidBackgroundPathPatch>();
            patcher.RegisterPatch<ActMapBottomBackgroundPathPatch>();
            patcher.RegisterPatch<ActGenerateBackgroundAssetsPatch>();
            patcher.RegisterPatch<ActAssetPathsBackgroundLayersPatch>();

            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.MonsterCreatureVisualsRuntimeFactoryPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.MonsterCreatureAnimatorRuntimeFactoryPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.EncounterCombatSceneRuntimeFactoryPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.EventLayoutPackedSceneRuntimeFactoryPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.EventBackgroundPackedSceneRuntimeFactoryPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.EventHasVfxRuntimeFactoryPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.EventCreateVfxRuntimeFactoryPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.OrbSpriteRuntimeFactoryPatch>();
            patcher.RegisterPatch<EncounterCreateScenePatch>();
            patcher.RegisterPatch<EncounterGetBackgroundAssetsProgrammaticPrepPatch>();
            patcher.RegisterPatch<EncounterCreateBackgroundAssetsForCustomPatch>();
            patcher.RegisterPatch<EncounterBossNodePathPatch>();
            patcher.RegisterPatch<EncounterMapNodeAssetPathsPatch>();
            patcher.RegisterPatch<EncounterGetAssetPathsPatch>();

            patcher.RegisterPatch<MonsterVisualsPathPatch>();

            patcher.RegisterPatch<RestSiteOptionIconPatch>();
            patcher.RegisterPatch<RestSiteOptionTitlePatch>();

            patcher.RegisterPatch<EventLayoutScenePatch>();
            patcher.RegisterPatch<EventInitialPortraitPatch>();
            patcher.RegisterPatch<EventBackgroundScenePathGetterPatch>();
            patcher.RegisterPatch<EventBackgroundScenePatch>();
            patcher.RegisterPatch<EventHasVfxPatch>();
            patcher.RegisterPatch<EventCreateVfxPatch>();
            patcher.RegisterPatch<EventGetAssetPathsPatch>();
            patcher.RegisterPatch<AncientMapIconTexturePatch>();
            patcher.RegisterPatch<AncientMapIconOutlineTexturePatch>();
            patcher.RegisterPatch<AncientRunHistoryIconTexturePatch>();
            patcher.RegisterPatch<AncientRunHistoryIconOutlineTexturePatch>();
            patcher.RegisterPatch<ImageHelperAncientModRunHistoryIconPathPatch>();
            patcher.RegisterPatch<ImageHelperModEncounterRunHistoryIconPathPatch>();
            patcher.RegisterPatch<AncientMapNodeAssetPathsPatch>();
            patcher.RegisterPatch<AncientEventProceduralBackgroundScenePatch>();
            patcher.RegisterPatch<NAncientEventLayoutProceduralStagePatch>();
            patcher.RegisterPatch<BadgePoolCreateAllPatch>();
            patcher.RegisterPatch<AssetCacheLoadBadgeFallbackPatch>();
            patcher.RegisterPatch<NBadgeCreateIconPatch>();
            patcher.RegisterPatch<BadgeIconGetterPatch>();
            RegisterFrameworkPatcher(FrameworkPatcherArea.ContentAssets, patcher);
            ModelAssetInliningProtection.RegisterCallSiteRepairs(patcher);
        }

        private static void RegisterSettingsUiPatches()
        {
            var patcher = CreatePatcher(Const.ModId, "framework-settings-ui", "settings ui");
            patcher.RegisterPatch<ModSettingsSubmenuPatch>();
            patcher.RegisterPatch<ModSettingsRunSubmenuStackPatch>();
#if !STS2_AT_LEAST_0_108_0
            patcher.RegisterPatch<SettingsSaveDuplicateWorkshopModListPatch>();
#endif
            patcher.RegisterPatch<SettingsScreenModSettingsButtonPatch>();
            patcher.RegisterOptionalPatch<MainMenuModSettingsButtonPatch>();
            patcher.RegisterPatch<MainMenuScrollCreatePatch>();
            patcher.RegisterPatch<MainMenuScrollReadyPatch>();
            patcher.RegisterPatch<MainMenuScrollFocusConnectionsPatch>();
            patcher.RegisterPatch<MainMenuScrollDefaultFocusPatch>();
            patcher.RegisterPatch<MainMenuScrollButtonInputPatch>();
            patcher.RegisterPatch<MainMenuScrollRunInfoPatch>();
            patcher.RegisterPatch<RitsuOverlayActiveScreenPatch>();
            patcher.RegisterPatch<RitsuOverlayHoverTipLayerPatch>();
            patcher.RegisterPatch<RitsuDebugCardHolderSmallScalePatch>();
            patcher.RegisterPatch<RitsuDebugCardHolderHoverScalePatch>();
            patcher.RegisterPatch<RitsuDebugCardPreviewClonePatch>();
            RegisterFrameworkPatcher(FrameworkPatcherArea.SettingsUi, patcher);
        }

        private static void RegisterCharacterAssetPatches()
        {
            var patcher = CreatePatcher(Const.ModId, "framework-character-assets", "character assets");
            patcher.RegisterPatch<CharacterIconOutlineTexturePathPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.CharacterCreatureVisualsRuntimeFactoryPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.CharacterCreatureAnimatorRuntimeFactoryPatch>();
            patcher.RegisterPatch<CharacterVisualsPathPatch>();
            patcher.RegisterPatch<CharacterEnergyCounterRuntimeFactoryPatch>();
            patcher.RegisterPatch<CharacterEnergyCounterStarAnchorPatch>();
            patcher.RegisterPatch<CharacterEnergyCounterPathPatch>();
            patcher.RegisterPatch<CharacterMerchantAnimPathPatch>();
            patcher.RegisterPatch<CharacterRestSiteAnimPathPatch>();
            patcher.RegisterPatch<CharacterIconTexturePathPatch>();
            patcher.RegisterPatch<CharacterIconPathPatch>();
            patcher.RegisterPatch<ModModelRuntimeGodotFactoryPatches.CharacterIconRuntimeFactoryPatch>();
            patcher.RegisterPatch<CharacterSelectBgPathPatch>();
            patcher.RegisterPatch<CharacterSelectBackgroundRuntimeFactoryPatch>();
            patcher.RegisterPatch<CharacterSelectIconPathPatch>();
            patcher.RegisterPatch<CharacterSelectLockedIconPathPatch>();
            patcher.RegisterPatch<CharacterSelectTransitionPathPatch>();
            patcher.RegisterPatch<CharacterMapMarkerPathPatch>();
            patcher.RegisterPatch<CharacterTrailPathPatch>();
            patcher.RegisterPatch<CharacterTrailStyleOverridePatch>();
            patcher.RegisterPatch<CharacterAttackSfxPatch>();
            patcher.RegisterPatch<CharacterCastSfxPatch>();
            patcher.RegisterPatch<CharacterDeathSfxPatch>();
            patcher.RegisterPatch<ColorfulPhilosophersCardPoolColorOrderPatch>();
            patcher.RegisterPatch<CrystalSphereCardPoolCardBackPatch>();
            patcher.RegisterPatch<CharacterArmPointingTexturePathPatch>();
            patcher.RegisterPatch<CharacterArmRockTexturePathPatch>();
            patcher.RegisterPatch<CharacterArmPaperTexturePathPatch>();
            patcher.RegisterPatch<CharacterArmScissorsTexturePathPatch>();
            patcher.RegisterPatch<CharacterCombatSpineOverridePatch>();
            patcher.RegisterPatch<CharacterGameOverScreenCompatibilityPatch>();
            patcher.RegisterPatch<CharacterVanillaSelectionPolicyPatches>();
            patcher.RegisterPatch<CharacterVanillaSelectionPolicyAllCharactersPatch>();
            patcher.RegisterPatch<CharacterSelectButtonScrollPatch>();
#if STS2_AT_LEAST_0_113_0
            patcher.RegisterPatch<CharacterShortTitlePatch>();
            patcher.RegisterPatch<SpecialModeCharacterSelectButtonScrollPatch>();
#endif
            patcher.RegisterPatch<CustomRunCharacterSelectButtonScrollPatch>();
            patcher.RegisterPatch<ModCreatureCombatAnimationPlaybackPatch>();
            patcher.RegisterPatch<NCreatureCombatAnimationInitialBootstrapPatch>();
            patcher.RegisterPatch<NCreatureNonSpineDeathAnimationTriggerPatch>();
            patcher.RegisterPatch<NCombatUiNonSpineDeathAnimationRewardDelayPatch>();
            patcher.RegisterPatch<NCreatureNonSpineReviveAnimationTriggerPatch>();
            patcher.RegisterPatch<ModMerchantCharacterReadyPlaybackPatch>();
            patcher.RegisterPatch<ModMerchantCharacterVisualPlaybackPatch>();
            patcher.RegisterPatch<NMerchantRoomProceduralCharacterInstantiationPatch>();
            patcher.RegisterPatch<NFakeMerchantProceduralCharacterInstantiationPatch>();
            patcher.RegisterPatch<NRestSiteCharacterCreateProceduralPatch>();
            patcher.RegisterPatch<NRestSiteRoomProceduralVisualPlaybackPatch>();
            patcher.RegisterPatch<CardLibraryCompendiumPatch>();
            patcher.RegisterPatch<StatsScreenCharacterStatsPatch>();
            RegisterFrameworkPatcher(FrameworkPatcherArea.CharacterAssets, patcher);
            ModelAssetInliningProtection.RegisterCallSiteRepairs(patcher);
        }

        private static void RegisterContentRegistryPatches()
        {
            var patcher = CreatePatcher(Const.ModId, "framework-content-registry", "content registry");
            patcher.RegisterPatch<AllCharactersPatch>();
            patcher.RegisterPatch<AllMonstersPatch>();
            patcher.RegisterPatch<ActsPatch>();
            patcher.RegisterPatch<ActsByIndexPatch>();
            patcher.RegisterPatch<AllPowersPatch>();
            patcher.RegisterPatch<AllOrbsPatch>();
            patcher.RegisterPatch<OrbModelRandomPoolPolicyPatch>();
            patcher.RegisterPatch<AllSharedCardPoolsPatch>();
            patcher.RegisterPatch<AllSharedEventsPatch>();
            patcher.RegisterPatch<AllEventsPatch>();
            patcher.RegisterPatch<AllSharedAncientsPatch>();
            patcher.RegisterPatch<AllAncientsPatch>();
            patcher.RegisterPatch<DebugEnchantmentsPatch>();
            patcher.RegisterPatch<DebugAfflictionsPatch>();
            patcher.RegisterPatch<AchievementsPatch>();
            patcher.RegisterPatch<GoodModifiersPatch>();
            patcher.RegisterPatch<BadModifiersPatch>();
            patcher.RegisterPatch<MutuallyExclusiveModifiersPatch>();
            patcher.RegisterPatch<AllRelicPoolsPatch>();
            patcher.RegisterPatch<AllRelicsPatch>();
            patcher.RegisterPatch<AllPotionPoolsPatch>();
            patcher.RegisterPatch<ModelDbModdedEntryPatch>();
            patcher.RegisterPatch<ModelDbModdedIdPatch>();
            patcher.RegisterPatch<ModelDbIdentityCallSitePatch>();
            patcher.RegisterPatch<StartupPoolCachePatch>();
            patcher.RegisterPatch<StartupPoolRegistrationPatch>();
#if !STS2_AT_LEAST_0_108_0
            patcher.RegisterPatch<ModelIdSerializationCacheDynamicContentPatch>();
            patcher.RegisterPatch<LocalOnlyModelIdSortingPatch>();
#endif
            patcher.RegisterPatch<DynamicActContentPatchBootstrap>();
            patcher.RegisterPatch<DynamicCharacterStarterContentPatchBootstrap>();
            RegisterFrameworkPatcher(FrameworkPatcherArea.ContentRegistry, patcher);
        }

        private static void RegisterPersistencePatches()
        {
            var patcher = CreatePatcher(Const.ModId, "framework-persistence", "persistence");
            patcher.RegisterPatch<ProfilePathInitializedPatch>();
            patcher.RegisterPatch<ProfileDeletePatch>();
            RegisterFrameworkPatcher(FrameworkPatcherArea.Persistence, patcher);
        }

        private static void RegisterUnlockPatches()
        {
            var patcher = CreatePatcher(Const.ModId, "framework-unlocks", "unlocks");
            patcher.RegisterPatch<CharacterUnlockEpochRuntimeCompatibilityPatch>();
            patcher.RegisterPatch<CardUnlockFilterPatch>();
            patcher.RegisterPatch<RelicUnlockFilterPatch>();
            patcher.RegisterPatch<PotionUnlockFilterPatch>();
            patcher.RegisterPatch<GeneratedRoomEventUnlockFilterPatch>();
            patcher.RegisterPatch<EliteEpochCompatibilityPatch>();
            patcher.RegisterPatch<BossEpochCompatibilityPatch>();
            patcher.RegisterPatch<AscensionOneEpochCompatibilityPatch>();
            patcher.RegisterPatch<PostRunCharacterUnlockEpochCompatibilityPatch>();
            patcher.RegisterPatch<AscensionEpochRevealCompatibilityPatch>();
            patcher.RegisterPatch<ModCharacterRootEpochBackfillPatch>();
            patcher.RegisterPatch<ModRequiredEpochUnlockStatePatch>();
            patcher.RegisterPatch<StartRunLobbyLocalHostUnlockStatePatch>();
            patcher.RegisterPatch<ProgressSaveManagerGetRevealableEpochsModTemplatePatch>();
            patcher.RegisterPatch<QueueTimelineExpansionSyncEpochIdListPatch>();
            patcher.RegisterPatch<NeowEpochQueueUnlocksCoExpansionScopePatch>();
            patcher.RegisterPatch<QueueTimelineExpansionUnlockModSlotsAfterNeowPatch>();
            patcher.RegisterPatch<NUnlockTimelineScreenExpansionSlotSortPatch>();
            patcher.RegisterPatch<NTimelineScreenAddEpochSlotsMergeModTemplatesPatch>();
            patcher.RegisterPatch<NTimelineScreenGetEraIconPolicyPatch>();
            patcher.RegisterPatch<NEraColumnHideEmptyIconPatch>();
            RegisterFrameworkPatcher(FrameworkPatcherArea.Unlocks, patcher);
        }

        private static void RegisterPerformancePatches(ModPatcher patcher)
        {
            patcher.RegisterPatch<CardContainerIndexPatches.CardPileAddInternalPatch>();
            patcher.RegisterPatch<CardContainerIndexPatches.CardPileRemoveInternalPatch>();
            patcher.RegisterPatch<CardContainerIndexPatches.CardPileMoveInternalPatch>();
            patcher.RegisterPatch<CardContainerIndexPatches.CardModelPileLookupPatch>();
            patcher.RegisterPatch<CardContainerIndexPatches.CardScopeContainsCardPatch>();
            patcher.RegisterPatch<CardContainerIndexPatches.CardScopeMutationIndexPatch>();
            patcher.RegisterPatch<CardCloneAndSerializationPatches.DynamicVarSetClonePatch>();
            patcher.RegisterPatch<CardCloneAndSerializationPatches.CardEnergyCostClonePatch>();
            patcher.RegisterPatch<CardCloneAndSerializationPatches.CardModelEndOfTurnCleanupPatch>();
            patcher.RegisterPatch<CardCloneAndSerializationPatches.SavedPropertiesFromInternalEmptyFastPathPatch>();
            patcher.RegisterPatch<CardCloneAndSerializationPatches.ModelIdSlugifyCategoryCachePatch>();
            patcher.RegisterPatch<CardCloneAndSerializationPatches.PacketReaderFullModelIdListPreallocPatch>();
            patcher.RegisterPatch<CardCloneAndSerializationPatches.NetFullCombatStateCardStateFromPatch>();
            patcher.RegisterPatch<CombatDiagnosticsAndSortPatches.NetCombatCardDbLogGuardPatch>();
#if STS2_AT_LEAST_0_113_0
            patcher.RegisterPatch<CombatDiagnosticsAndSortPatches.CardModelCompareToVarOrderPatch>();
#endif
            patcher.RegisterPatch<CombatDiagnosticsAndSortPatches.NCardGridSortingAlgorithmsPatch>();
            patcher.RegisterPatch<CombatDiagnosticsAndSortPatches.NCardGridSetCardsIndexScopePatch>();
            patcher.RegisterPatch<CombatDiagnosticsAndSortPatches.CombatStateTrackerDelegateCachePatch>();
            patcher.RegisterPatch<CombatDiagnosticsAndSortPatches.CardSelectCmdFromDeckForRemovalIndexPatch>();
            patcher.RegisterPatch<CombatDiagnosticsAndSortPatches.CardSelectCmdFromDeckForEnchantmentIndexMapPatch>();
            patcher.RegisterPatch<CombatDiagnosticsAndSortPatches.PlayerPopulateCombatStatePreallocPatch>();
            patcher.RegisterPatch<HookListenerIndexPatches.IterateHookListenersCardsPatch>();
            patcher.RegisterPatch<HookListenerIndexPatches.HookMethodQueryScopePatch>();
            patcher.RegisterPatch<HookListenerIndexPatches.ExecutionFinishedAddPatch>();
            patcher.RegisterPatch<HookListenerIndexPatches.ExecutionFinishedRemovePatch>();
            patcher.RegisterPatch<HookListenerIndexPatches.CardDerivedStateInvalidationPatch>();
            patcher.RegisterPatch<HookListenerIndexPatches.PlayerCombatStateRecalculateCardValuesPatch>();
            patcher.RegisterPatch<PlayerCombatStateAfterCombatEndScopePatch>();
            patcher.RegisterPatch<CardPileClearBulkPatch>();
            patcher.RegisterPatch<NetCombatCardDbStartCombatPatch>();
            patcher.RegisterPatch<NetCombatCardDbResetPatch>();
            patcher.RegisterPatch<NetCombatCardDbOnPileContentsChangedPatch>();
            patcher.RegisterPatch<CardModelKeywordsFastPathPatch>();
            patcher.RegisterPatch<SetupPlayerTurnInnateBottomOrderPatch>();
            patcher.RegisterPatch<CardCmdPreviewCardPileAddCapPatch>();
            patcher.RegisterPatch<PlayerSyncWithSerializedPlayerCleanupPatch>();
            patcher.RegisterPatch<NetHostGameServiceBroadcastSingleSerializePatch>();
#if STS2_AT_LEAST_0_111_0
            patcher.RegisterPatch<CardPileCmdShuffleBulkAndVfxGuardPatch>();
#endif
            patcher.RegisterPatch<ChecksumTrackerExtremeScaleGuardPatch>();
            patcher.RegisterPatch<CombatReplayWriterExtremeScaleGuardPatch>();
            patcher.RegisterPatch<CombatReplayWriterStopRecordingGuardPatch>();
            patcher.RegisterPatch<RunManagerCleanUpPoolTrimPatch>();
        }

        internal enum FrameworkPatcherArea
        {
            Core,
            SettingsUi,
            ContentAssets,
            CharacterAssets,
            ContentRegistry,
            Persistence,
            Unlocks,
        }
    }
}
