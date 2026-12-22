using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Content.Patches;
using ModelSortIds = STS2RitsuLib.Content.Patches.ModelIdSerializationCacheDynamicContentPatch.ModelSortIds;

namespace STS2RitsuLib.Models.Identity
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Tracks runtime model identities through deterministic base-game lifecycle entry points.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过确定的游戏原版生命周期入口跟踪运行时模型身份。
    ///     </para>
    /// </summary>
    internal static class ModModelIdentityRegistry
    {
        private const uint FirstIdentityValue = 1;
        private const int MinPruneThreshold = 256;
        private const int MinCombatBucketPruneThreshold = 64;
        private const int TrackedRunStatePruneThreshold = 8;

        private static readonly Lock RegistryGate = new();
        private static readonly ConditionalWeakTable<IRunState, RunIdentityScope> RunScopes = new();
        private static readonly ConditionalWeakTable<IRunState, RunLifecycleState> RunLifecycles = new();
        private static readonly ConditionalWeakTable<AbstractModel, RunIdentityScope> ModelToScope = new();
        private static readonly ConditionalWeakTable<CombatState, RunIdentityScope> CombatToScope = new();
        private static readonly List<WeakReference<IRunState>> TrackedRunStates = [];
        private static readonly List<WeakReference<CombatState>> TrackedStandaloneCombats = [];
        private static readonly RunIdentityScope FallbackScope = new(false);
        private static long _lifecycleGeneration;
        [ThreadStatic] private static Stack<RunOperationContext>? _runOperations;
        [ThreadStatic] private static Stack<CardCloneScopeContext>? _activeCloneContexts;

        public static void BeginRunActivation(IRunState? runState, out bool started)
        {
            started = false;
            var validRunState = NormalizeRunState(runState);
            if (validRunState == null)
                return;

            RunIdentityScope scope;
            lock (RegistryGate)
            {
                if (RunLifecycles.TryGetValue(validRunState, out var lifecycle))
                {
                    lifecycle.IsReleasing = false;
                    lifecycle.ActiveReleaseToken = 0;
                }

                var generation = Interlocked.Increment(ref _lifecycleGeneration);
                scope = GetOrCreateRunScopeLocked(validRunState);
                (_runOperations ??= new()).Push(new(validRunState, scope, null, generation));
                started = true;
                if (scope.IsRunInventoryInitialized)
                    return;
            }

            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            var players = validRunState.Players;
            var inventories = new PlayerInventoryModels[players.Count];
            for (var i = 0; i < players.Count; i++)
                inventories[i] = SnapshotPlayerInventoryModels(players[i]);

            lock (RegistryGate)
            {
                if (scope.IsDisposed || IsStaleRunOperationLocked(validRunState) ||
                    !ReferenceEquals(TryGetRunScopeLocked(validRunState), scope) ||
                    scope.IsRunInventoryInitialized)
                    return;

                var (_, activeScope) = ResolveActiveRunAndScopeLocked();
                foreach (var inventory in inventories)
                    RegisterPlayerInventoryLocked(scope, inventory, localOnly, activeScope ?? scope);

                scope.IsRunInventoryInitialized = true;
            }
        }

        public static void EndRunActivation()
        {
            _runOperations!.Pop();
        }

        public static long BeginReleaseRunScope(IRunState? runState)
        {
            var validRunState = NormalizeRunState(runState);
            if (validRunState == null)
                return 0;

            lock (RegistryGate)
            {
                var token = Interlocked.Increment(ref _lifecycleGeneration);
                var lifecycle = RunLifecycles.GetOrCreateValue(validRunState);
                lifecycle.IsReleasing = true;
                lifecycle.ActiveReleaseToken = token;
                lifecycle.LastReleaseGeneration = token;
                return token;
            }
        }

        public static void ReleaseRunScope(IRunState? runState, long releaseToken = 0)
        {
            var validRunState = NormalizeRunState(runState);
            lock (RegistryGate)
            {
                if (validRunState != null)
                {
                    var lifecycle = RunLifecycles.GetOrCreateValue(validRunState);
                    if (releaseToken != 0 && lifecycle.ActiveReleaseToken != releaseToken)
                        return;

                    var generation = Interlocked.Increment(ref _lifecycleGeneration);
                    lifecycle.IsReleasing = false;
                    lifecycle.ActiveReleaseToken = 0;
                    lifecycle.LastReleaseGeneration = generation;
                    if (RunScopes.TryGetValue(validRunState, out var scope))
                    {
                        RunScopes.Remove(validRunState);
                        scope.DisposeAndResetLocked();
                    }

                    RemoveTrackedRunStateLocked(validRunState);
                    return;
                }

                FallbackScope.ResetContentsLocked();
            }
        }

        public static void BeginCloneCardScope(ICardScope container)
        {
            (_activeCloneContexts ??= new()).Push(new(container, Volatile.Read(ref _lifecycleGeneration)));
        }

        public static void ExpectClone(AbstractModel source, object parent)
        {
            if (_activeCloneContexts is not { Count: > 0 } stack)
                return;

            var context = stack.Peek();
            if (ReferenceEquals(parent, context.Container) || ReferenceEquals(parent, context.Card))
                context.ExpectedSource = source;
        }

        public static void CaptureClone(AbstractModel clone, AbstractModel source)
        {
            if (_activeCloneContexts is not { Count: > 0 } stack)
                return;

            var context = stack.Peek();
            if (!ReferenceEquals(context.ExpectedSource, source))
                return;

            // Consume the call site before virtual callbacks can clone the same source again.
            context.ExpectedSource = null;
            switch (clone)
            {
                case CardModel card:
                    context.Card = card;
                    break;
                case EnchantmentModel enchantment:
                    context.Enchantment = enchantment;
                    break;
                case AfflictionModel affliction:
                    context.Affliction = affliction;
                    break;
            }
        }

        public static void EndCloneCardScope()
        {
            if (_activeCloneContexts is { Count: > 0 } stack)
                stack.Pop();
        }

        public static void EnsureCapacityForAdditional(int additionalEntries, IRunState? runState = null)
        {
            if (additionalEntries <= 0)
                return;

            var explicitRunState = NormalizeRunState(runState);
            lock (RegistryGate)
            {
                var (activeRunState, _) = ResolveActiveRunAndScopeLocked();
                var targetRunState = explicitRunState ?? activeRunState;
                if (targetRunState != null)
                {
                    if (TryGetRunScopeLocked(targetRunState) is { } existingScope)
                        existingScope.EnsureCapacityLocked(additionalEntries);
                }
                else if (TryGetSingleUnboundScopeLocked() is { } unboundScope)
                {
                    unboundScope.EnsureCapacityLocked(additionalEntries);
                }
            }
        }

        public static ModModelIdentity EnsureRegistered(AbstractModel? model)
        {
            return EnsureRegistered(null, model);
        }

        public static ModModelIdentity EnsureRegistered(IRunState? runState, AbstractModel? model)
        {
            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (model is not { IsMutable: true } || IsLocalOnly(model, localOnly))
                return ModModelIdentity.None;

            var explicitRunState = NormalizeRunState(runState);
            if (explicitRunState == null)
            {
                // Preserve any existing live scope binding before consulting Owner/RunState properties:
                // RunState.CloneCard keeps the source card's Owner while registering the clone in the
                // prediction RunState, so a subsequent EnsureModelIdentity(clone) must stay in that scope.
                lock (RegistryGate)
                {
                    if (TryGetLiveModelScopeLocked(model, out var existingScope))
                        return existingScope.TryGetIdentityLocked(model, out var existingIdentity)
                            ? existingIdentity
                            : ModModelIdentity.None;

                    if (_activeCloneContexts is { Count: > 0 } contexts)
                        return EnsureClonedModelLocked(contexts, model);
                }
            }

            var capturedGeneration = Volatile.Read(ref _lifecycleGeneration);
            var ownerPlayer = TryGetModelOwnerPlayer(model);
            var derivedRunState = explicitRunState == null ? TryGetModelRunState(model) : null;
            var derivedCombatState = explicitRunState == null && derivedRunState == null
                ? TryGetModelCombatState(model)
                : null;

            lock (RegistryGate)
            {
                var (_, activeScope) = ResolveActiveRunAndScopeLocked();

                if (explicitRunState != null)
                {
                    if (IsRunStateReleasedSinceLocked(explicitRunState, capturedGeneration))
                        return ModModelIdentity.None;

                    var targetScope = GetOrCreateRunScopeLocked(explicitRunState);
                    if (IsDeferringRegistrationFor(targetScope, ownerPlayer))
                        return ModModelIdentity.None;

                    return EnsureModelInScopeLocked(targetScope, model, activeScope);
                }

                if (TryGetLiveModelScopeLocked(model, out var existingScope))
                    return existingScope.TryGetIdentityLocked(model, out var existingIdentity)
                        ? existingIdentity
                        : ModModelIdentity.None;

                if (derivedRunState != null)
                {
                    if (IsRunStateReleasedSinceLocked(derivedRunState, capturedGeneration))
                        return ModModelIdentity.None;

                    var targetScope = GetOrCreateRunScopeLocked(derivedRunState);
                    if (IsDeferringRegistrationFor(targetScope, ownerPlayer))
                        return ModModelIdentity.None;

                    return EnsureModelInScopeLocked(targetScope, model, activeScope);
                }

                if (derivedCombatState != null)
                {
                    var combatScope = ResolveScopeForStandaloneCombatLocked(derivedCombatState);
                    if (IsDeferringRegistrationFor(combatScope, ownerPlayer))
                        return ModModelIdentity.None;

                    return EnsureModelInScopeLocked(combatScope, model, activeScope);
                }

                // Never fall back to TryGetActiveRunState() for unattached models (for example,
                // CardModel.FromSerializable calling AfterDeserialized before RunState.CreateShared
                // attaches players to a prediction RunState).
                return ModModelIdentity.None;
            }
        }

        private static ModModelIdentity EnsureClonedModelLocked(Stack<CardCloneScopeContext> contexts,
            AbstractModel model)
        {
            // The shallow copy still carries the source Owner. Only a confirmed clone has a destination
            // independent of that player's inventory sync. Other unbound models must wait for attachment.
            foreach (var context in contexts)
            {
                if (!ReferenceEquals(model, context.Card) && !ReferenceEquals(model, context.Enchantment) &&
                    !ReferenceEquals(model, context.Affliction))
                    continue;

                var combatState = context.Container as CombatState;
                var runState = NormalizeRunState(combatState?.RunState ?? context.Container as IRunState);
                if (IsRunStateReleasedSinceLocked(runState, context.CapturedGeneration))
                    return ModModelIdentity.None;

                var targetScope = ResolveScopeForCombatMutationLocked(combatState, runState);
                if (targetScope == null)
                    return ModModelIdentity.None;

                var (_, activeScope) = ResolveActiveRunAndScopeLocked();
                var identity = EnsureModelInScopeLocked(targetScope, model, activeScope);
                if (identity.IsValid && combatState != null)
                    targetScope.AttachToCombatScopeLocked(combatState, model, identity.Value);
                return identity;
            }

            return ModModelIdentity.None;
        }

        public static ModModelIdentity RegisterRunModel(IRunState? runState, AbstractModel? model)
        {
            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (model is not { IsMutable: true } || IsLocalOnly(model, localOnly))
                return ModModelIdentity.None;

            var capturedGeneration = Volatile.Read(ref _lifecycleGeneration);
            var ownerPlayer = TryGetModelOwnerPlayer(model);
            var targetRunState = NormalizeRunState(runState) ?? TryGetModelRunState(model);

            lock (RegistryGate)
            {
                if (IsRunStateReleasedSinceLocked(targetRunState, capturedGeneration))
                    return ModModelIdentity.None;

                var (_, activeScope) = ResolveActiveRunAndScopeLocked();
                var targetScope = GetOrCreateScopeLocked(targetRunState);
                if (IsDeferringRegistrationFor(targetScope, ownerPlayer))
                    return ModModelIdentity.None;

                var identity = EnsureModelInScopeLocked(targetScope, model, activeScope);
                if (identity.IsValid)
                    targetScope.MarkRunOwnedLocked(model);
                return identity;
            }
        }

        public static ModModelIdentity RegisterCombatModel(CombatState? combatState, AbstractModel? model)
        {
            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (model is not { IsMutable: true } || IsLocalOnly(model, localOnly))
                return ModModelIdentity.None;

            var capturedGeneration = Volatile.Read(ref _lifecycleGeneration);
            var ownerPlayer = TryGetModelOwnerPlayer(model);
            var combatRunState = NormalizeRunState(combatState?.RunState);
            // An explicit CombatState with NullRunState is an isolated standalone combat (e.g. a simulation);
            // never derive an active RunState from a cloned model's preserved Owner.
            var preferredRunState = combatState != null ? combatRunState : TryGetModelRunState(model);

            lock (RegistryGate)
            {
                if (IsRunStateReleasedSinceLocked(preferredRunState, capturedGeneration))
                    return ModModelIdentity.None;

                var (_, activeScope) = ResolveActiveRunAndScopeLocked();
                var targetScope = ResolveScopeForCombatMutationLocked(combatState, preferredRunState);
                if (targetScope == null || IsDeferringRegistrationFor(targetScope, ownerPlayer))
                    return ModModelIdentity.None;

                var identity = EnsureModelInScopeLocked(targetScope, model, activeScope);
                if (identity.IsValid && combatState != null)
                    targetScope.AttachToCombatScopeLocked(combatState, model, identity.Value);
                return identity;
            }
        }

        public static ModModelIdentity RegisterCardAttachmentIfCardRegistered(CardModel? card,
            AbstractModel? attachment)
        {
            if (card == null)
                return ModModelIdentity.None;

            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (attachment is not { IsMutable: true } || IsLocalOnly(attachment, localOnly))
                return ModModelIdentity.None;

            var ownerPlayer = card.Owner;
            lock (RegistryGate)
            {
                if (!TryGetLiveModelScopeLocked(card, out var scope) || IsStaleOperationForScopeLocked(scope) ||
                    IsDeferringRegistrationFor(scope, ownerPlayer))
                    return ModModelIdentity.None;

                var (_, activeScope) = ResolveActiveRunAndScopeLocked();
                return scope.AssignCardAttachmentLocked(card, attachment, activeScope);
            }
        }

        public static bool TryGetToken(AbstractModel? model, out ModModelIdentityToken token)
        {
            token = default;
            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (model == null || IsLocalOnly(model, localOnly))
                return false;

            lock (RegistryGate)
            {
                var (activeRunState, activeScope) = ResolveActiveRunAndScopeLocked();
                var lookupScope = activeRunState != null
                    ? activeScope
                    : TryGetSingleUnboundScopeLocked();
                return lookupScope != null && lookupScope.TryGetModelTokenLocked(model, out token);
            }
        }

        public static bool TryResolve(ModModelIdentityToken token, out AbstractModel model)
        {
            model = null!;
            if (!token.IsValid)
                return false;

            lock (RegistryGate)
            {
                var (activeRunState, activeScope) = ResolveActiveRunAndScopeLocked();
                var lookupScope = activeRunState != null
                    ? activeScope
                    : TryGetSingleUnboundScopeLocked();
                return lookupScope != null && lookupScope.TryResolveTokenLocked(token, out model);
            }
        }

        public static ModelRemovalScope CaptureRemovalScope(PowerModel? power)
        {
            if (power is not { IsMutable: true })
                return default;

            var owner = power.Owner;
            if (owner == null)
                return default;

            var combatState = AsCombatState(owner.CombatState);
            var runState = combatState != null
                ? NormalizeRunState(combatState.RunState)
                : TryGetPlayerRunState(owner.Player);
            return new(combatState, runState);
        }

        public static CardAttachmentRemovalState CaptureCardAttachmentRemoval(CardModel? card,
            AbstractModel? attachment)
        {
            if (card == null || attachment == null)
                return default;

            lock (RegistryGate)
            {
                return TryGetLiveModelScopeLocked(card, out var cardScope)
                    ? new(attachment, cardScope)
                    : default;
            }
        }

        public static void UnregisterCardAttachment(CardAttachmentRemovalState state)
        {
            if (state.Attachment == null || state.CardScope == null)
                return;

            lock (RegistryGate)
            {
                if (state.CardScope.IsDisposed || IsStaleOperationForScopeLocked(state.CardScope))
                    return;

                if (TryGetLiveModelScopeLocked(state.Attachment, out var attachmentScope) &&
                    ReferenceEquals(attachmentScope, state.CardScope))
                    state.CardScope.RemoveModelLocked(state.Attachment, removeRunOwnership: true);
            }
        }

        public static void Unregister(IRunState? runState, AbstractModel? model)
        {
            Unregister(null, runState, model);
        }

        public static void Unregister(ModelRemovalScope scope, AbstractModel? model)
        {
            Unregister(scope.CombatState, scope.RunState, model);
        }

        public static void Unregister(CombatState? combatState, IRunState? runState, AbstractModel? model)
        {
            if (model == null)
                return;

            var validRunState = NormalizeRunState(runState ?? combatState?.RunState);
            lock (RegistryGate)
            {
                if (IsStaleRunOperationLocked(validRunState))
                    return;

                if (combatState != null && TryGetLiveCombatScopeLocked(combatState, out var combatScope))
                {
                    combatScope.RemoveModelLocked(model, removeRunOwnership: true);
                    return;
                }

                if (validRunState != null)
                {
                    if (TryGetRunScopeLocked(validRunState) is { } scoped)
                        scoped.RemoveModelLocked(model, removeRunOwnership: true);
                    return;
                }

                // Without a combat or run context, only unregister FallbackScope entries so detached
                // or shallow-copied models cannot remove active-run identities.
                if (TryGetLiveModelScopeLocked(model, out var existingScope) &&
                    ReferenceEquals(existingScope, FallbackScope))
                    FallbackScope.RemoveModelLocked(model, removeRunOwnership: true);
            }
        }

        public static void UnregisterCardTree(IRunState? runState, CardModel? card, bool removeRunOwnership)
        {
            UnregisterCardTree(null, runState, card, removeRunOwnership);
        }

        public static void UnregisterCombatCardTree(CombatState? combatState, CardModel? card, bool removeRunOwnership)
        {
            UnregisterCardTree(combatState, combatState?.RunState, card, removeRunOwnership);
        }

        public static void ReleaseCombatScope(CombatState? combatState)
        {
            if (combatState == null)
                return;

            var combatRunState = NormalizeRunState(combatState.RunState);
            lock (RegistryGate)
            {
                if (CombatToScope.TryGetValue(combatState, out var boundScope))
                {
                    CombatToScope.Remove(combatState);
                    RemoveTrackedStandaloneCombatLocked(combatState);
                    if (!boundScope.IsDisposed)
                    {
                        if (boundScope.IsStandaloneCombatScope)
                            boundScope.DisposeAndResetLocked();
                        else
                            boundScope.ReleaseCombatLocked(combatState);
                    }

                    return;
                }

                if (combatRunState != null)
                {
                    if (TryGetRunScopeLocked(combatRunState) is { } scoped)
                        scoped.ReleaseCombatLocked(combatState);
                    return;
                }

                FallbackScope.ReleaseCombatLocked(combatState);
            }
        }

        public static void RegisterRunCardTree(IRunState? runState, CardModel? card)
        {
            if (card == null)
                return;

            var capturedGeneration = Volatile.Read(ref _lifecycleGeneration);
            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            var ownerPlayer = card.Owner;
            var targetRunState = NormalizeRunState(runState) ?? TryGetModelRunState(card);
            var snapshot = SnapshotCardTree(card);

            lock (RegistryGate)
            {
                if (IsRunStateReleasedSinceLocked(targetRunState, capturedGeneration))
                    return;

                var (_, activeScope) = ResolveActiveRunAndScopeLocked();
                var targetScope = GetOrCreateScopeLocked(targetRunState);
                if (IsDeferringRegistrationFor(targetScope, ownerPlayer))
                    return;

                RegisterCardTreeLocked(targetScope, snapshot, localOnly, null, markRunOwned: true, activeScope);
            }
        }

        public static void RegisterCombatCardTree(CombatState? combatState, CardModel? card)
        {
            if (card == null)
                return;

            var capturedGeneration = Volatile.Read(ref _lifecycleGeneration);
            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            var ownerPlayer = card.Owner;
            var combatRunState = NormalizeRunState(combatState?.RunState);
            // An explicit CombatState with NullRunState is an isolated standalone combat (e.g. a simulation);
            // never derive an active RunState from a cloned card's preserved Owner.
            var preferredRunState = combatState != null ? combatRunState : TryGetModelRunState(card);
            var snapshot = SnapshotCardTree(card);

            lock (RegistryGate)
            {
                if (IsRunStateReleasedSinceLocked(preferredRunState, capturedGeneration))
                    return;

                var (_, activeScope) = ResolveActiveRunAndScopeLocked();
                var targetScope = ResolveScopeForCombatMutationLocked(combatState, preferredRunState);
                if (targetScope == null || IsDeferringRegistrationFor(targetScope, ownerPlayer))
                    return;

                RegisterCardTreeLocked(targetScope, snapshot, localOnly, combatState, markRunOwned: false, activeScope);
            }
        }

        public static void RegisterPlayerInventory(IRunState? runState, Player? player)
        {
            if (player == null)
                return;

            var capturedGeneration = Volatile.Read(ref _lifecycleGeneration);
            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            var targetRunState = NormalizeRunState(runState) ?? TryGetPlayerRunState(player);
            var inventory = SnapshotPlayerInventoryModels(player);

            lock (RegistryGate)
            {
                if (IsRunStateReleasedSinceLocked(targetRunState, capturedGeneration))
                    return;

                var (_, activeScope) = ResolveActiveRunAndScopeLocked();
                var targetScope = GetOrCreateScopeLocked(targetRunState);
                if (IsDeferringRegistrationFor(targetScope, player))
                    return;

                RegisterPlayerInventoryLocked(targetScope, inventory, localOnly, activeScope);
            }
        }

        public static PlayerInventorySyncState BeginPlayerSync(Player player)
        {
            var capturedGeneration = Volatile.Read(ref _lifecycleGeneration);
            var playerRunState = TryGetPlayerRunState(player);
            var inventory = SnapshotPlayerInventoryModels(player);

            lock (RegistryGate)
            {
                var operations = _runOperations ??= new();
                if (IsRunStateReleasedSinceLocked(playerRunState, capturedGeneration))
                {
                    // The original sync still runs and may outlive the release that blocked its prefix.
                    operations.Push(new(playerRunState, null, player, capturedGeneration));
                    return new(true, default);
                }

                var scope = GetOrCreateScopeLocked(playerRunState);
                var snapshot = new PlayerInventoryIdentitySnapshot(
                    CaptureCardsLocked(scope, inventory.Cards),
                    CaptureModelsLocked(scope, inventory.Relics),
                    CaptureModelsLocked(scope, inventory.Potions));
                operations.Push(new(playerRunState, scope, player, capturedGeneration));
                return new(true, snapshot);
            }
        }

        public static void EndPlayerSyncAndRestore(Player player, Exception? exception, PlayerInventorySyncState state)
        {
            if (!state.Started)
                return;

            var context = _runOperations!.Pop();
            if (exception != null || context.Scope == null)
                return;

            var playerRunState = TryGetPlayerRunState(player);
            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            var inventory = SnapshotPlayerInventoryModels(player);
            var scopeMismatch = false;

            lock (RegistryGate)
            {
                if (IsRunStateReleasedSinceLocked(context.RunState, context.CapturedGeneration) ||
                    (!ReferenceEquals(context.RunState, playerRunState) &&
                     IsRunStateReleasedSinceLocked(playerRunState, context.CapturedGeneration)))
                    return;

                var (_, activeScope) = ResolveActiveRunAndScopeLocked();
                var currentScope = GetOrCreateScopeLocked(playerRunState);
                if (context.Scope.IsDisposed || !ReferenceEquals(context.Scope, currentScope))
                {
                    scopeMismatch = true;
                    if (!IsDeferringRegistrationFor(currentScope, player))
                        RegisterPlayerInventoryLocked(currentScope, inventory, localOnly, activeScope);
                }
                else
                {
                    RestoreCardsLocked(currentScope, localOnly, state.Snapshot.DeckCards, inventory.Cards, activeScope);
                    RestoreModelsLocked(currentScope, localOnly, state.Snapshot.Relics, inventory.Relics, activeScope);
                    RestoreModelsLocked(currentScope, localOnly, state.Snapshot.Potions, inventory.Potions,
                        activeScope);
                }
            }

            if (scopeMismatch)
                RitsuLibFramework.Logger.Warn(
                    $"[ModelIdentity] Player sync scope changed or was released for NetId={player.NetId}; " +
                    "skipped cross-scope identity rebinding and re-registered current inventory.");
        }

        private static void UnregisterCardTree(CombatState? combatState, IRunState? runState, CardModel? card,
            bool removeRunOwnership)
        {
            if (card == null)
                return;

            var snapshot = SnapshotCardTree(card);
            var validRunState = NormalizeRunState(runState ?? combatState?.RunState);

            lock (RegistryGate)
            {
                if (IsStaleRunOperationLocked(validRunState))
                    return;

                if (combatState != null && TryGetLiveCombatScopeLocked(combatState, out var combatScope))
                {
                    RemoveCardTreeLocked(combatScope, snapshot, removeRunOwnership);
                    return;
                }

                if (validRunState != null)
                {
                    if (TryGetRunScopeLocked(validRunState) is { } scoped)
                        RemoveCardTreeLocked(scoped, snapshot, removeRunOwnership);
                    return;
                }

                if (TryGetLiveModelScopeLocked(card, out var existingScope) &&
                    ReferenceEquals(existingScope, FallbackScope))
                    RemoveCardTreeLocked(FallbackScope, snapshot, removeRunOwnership);
            }
        }

        private static void RemoveCardTreeLocked(RunIdentityScope scope, CardTreeModels tree, bool removeRunOwnership)
        {
            scope.RemoveModelLocked(tree.Card, removeRunOwnership);
            if (tree.Affliction != null)
                scope.RemoveModelLocked(tree.Affliction, removeRunOwnership);
            if (tree.Enchantment != null)
                scope.RemoveModelLocked(tree.Enchantment, removeRunOwnership);
        }

        private static bool IsDeferringRegistrationFor(RunIdentityScope scope, Player? player)
        {
            if (scope.IsStandaloneCombatScope || player == null || _runOperations == null)
                return false;

            foreach (var context in _runOperations)
            {
                if (!ReferenceEquals(context.Scope, scope))
                    continue;
                if (context.Player == null)
                    return false;
                if (ReferenceEquals(context.Player, player))
                    return true;
            }

            return false;
        }

        private static bool IsStaleOperationForScopeLocked(RunIdentityScope scope)
        {
            if (scope.IsStandaloneCombatScope || _runOperations == null)
                return false;

            // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
            foreach (var context in _runOperations)
                if (ReferenceEquals(TryGetRunScopeLocked(context.RunState), scope))
                    return IsStaleRunOperationLocked(context.RunState);

            return false;
        }

        private static bool IsStaleRunOperationLocked(IRunState? runState)
        {
            if (runState == null || _runOperations == null)
                return false;

            // An explicit activation shadows an older sync only until its own finalizer returns.
            // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
            foreach (var context in _runOperations)
                if (ReferenceEquals(context.RunState, runState))
                    return context.Scope == null || WasReleasedLocked(runState, context.CapturedGeneration);

            return false;
        }

        private static bool IsLocalOnly(AbstractModel model,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnlySnapshot)
        {
            return localOnlySnapshot.Count > 0 && localOnlySnapshot.ContainsKey(model.Id);
        }

        private static IRunState? NormalizeRunState(IRunState? runState)
        {
            return runState is not null and not NullRunState ? runState : null;
        }

        private static IRunState? TryGetActiveRunState()
        {
            try
            {
                return NormalizeRunState(RunManager.Instance?.DebugOnlyGetState());
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static (IRunState? ActiveRunState, RunIdentityScope? ActiveScope) ResolveActiveRunAndScopeLocked()
        {
            var liveRunState = TryGetActiveRunState();
            if (liveRunState == null ||
                (RunLifecycles.TryGetValue(liveRunState, out var lifecycle) && lifecycle.IsReleasing))
                return (null, null);

            return (liveRunState, TryGetRunScopeLocked(liveRunState));
        }

        private static bool IsRunStateReleasedSinceLocked(IRunState? runState, long capturedGeneration)
        {
            return runState != null && (WasReleasedLocked(runState, capturedGeneration) ||
                                        IsStaleRunOperationLocked(runState));
        }

        private static bool WasReleasedLocked(IRunState runState, long capturedGeneration)
        {
            return RunLifecycles.TryGetValue(runState, out var lifecycle) &&
                   (lifecycle.IsReleasing || lifecycle.LastReleaseGeneration > capturedGeneration);
        }

        private static RunIdentityScope? TryGetRunScopeLocked(IRunState? runState)
        {
            return runState != null &&
                   RunScopes.TryGetValue(runState, out var scope) &&
                   !scope.IsDisposed
                ? scope
                : null;
        }

        private static bool TryGetLiveModelScopeLocked(AbstractModel model, out RunIdentityScope scope)
        {
            if (ModelToScope.TryGetValue(model, out var candidate) && !candidate.IsDisposed)
            {
                scope = candidate;
                return true;
            }

            scope = null!;
            return false;
        }

        private static bool TryGetLiveCombatScopeLocked(CombatState combatState, out RunIdentityScope scope)
        {
            if (CombatToScope.TryGetValue(combatState, out var candidate) && !candidate.IsDisposed)
            {
                scope = candidate;
                return true;
            }

            scope = null!;
            return false;
        }

        private static RunIdentityScope GetOrCreateScopeLocked(IRunState? runState)
        {
            return runState != null ? GetOrCreateRunScopeLocked(runState) : FallbackScope;
        }

        private static RunIdentityScope GetOrCreateRunScopeLocked(IRunState validRunState)
        {
            if (RunScopes.TryGetValue(validRunState, out var existing) && !existing.IsDisposed)
                return existing;

            var created = new RunIdentityScope(false);
            RunScopes.AddOrUpdate(validRunState, created);
            PruneTrackedRunStatesIfNeededLocked();
            TrackedRunStates.Add(new(validRunState));
            return created;
        }

        private static RunIdentityScope ResolveScopeForStandaloneCombatLocked(CombatState combatState)
        {
            if (TryGetLiveCombatScopeLocked(combatState, out var existing))
                return existing;

            var created = new RunIdentityScope(true);
            CombatToScope.AddOrUpdate(combatState, created);
            PruneTrackedStandaloneCombatsIfNeededLocked();
            TrackedStandaloneCombats.Add(new(combatState));
            return created;
        }

        private static void PruneTrackedRunStatesIfNeededLocked()
        {
            if (TrackedRunStates.Count < TrackedRunStatePruneThreshold)
                return;

            for (var i = TrackedRunStates.Count - 1; i >= 0; i--)
                if (!TrackedRunStates[i].TryGetTarget(out var state) ||
                    !RunScopes.TryGetValue(state, out var scope) ||
                    scope.IsDisposed)
                    TrackedRunStates.RemoveAt(i);
        }

        private static void RemoveTrackedRunStateLocked(IRunState validRunState)
        {
            for (var i = TrackedRunStates.Count - 1; i >= 0; i--)
                if (!TrackedRunStates[i].TryGetTarget(out var state) || ReferenceEquals(state, validRunState))
                    TrackedRunStates.RemoveAt(i);
        }

        private static void PruneTrackedStandaloneCombatsIfNeededLocked()
        {
            if (TrackedStandaloneCombats.Count < TrackedRunStatePruneThreshold)
                return;

            for (var i = TrackedStandaloneCombats.Count - 1; i >= 0; i--)
                if (!TrackedStandaloneCombats[i].TryGetTarget(out var combatState) ||
                    !CombatToScope.TryGetValue(combatState, out var scope) ||
                    scope.IsDisposed)
                    TrackedStandaloneCombats.RemoveAt(i);
        }

        private static void RemoveTrackedStandaloneCombatLocked(CombatState combatState)
        {
            for (var i = TrackedStandaloneCombats.Count - 1; i >= 0; i--)
                if (!TrackedStandaloneCombats[i].TryGetTarget(out var tracked) || ReferenceEquals(tracked, combatState))
                    TrackedStandaloneCombats.RemoveAt(i);
        }

        private static RunIdentityScope? TryGetSingleUnboundScopeLocked()
        {
            var candidate = FallbackScope.HasLiveEntriesLocked() ? FallbackScope : null;

            for (var i = TrackedRunStates.Count - 1; i >= 0; i--)
            {
                if (!TrackedRunStates[i].TryGetTarget(out var runState) ||
                    !RunScopes.TryGetValue(runState, out var scope) ||
                    scope.IsDisposed)
                {
                    TrackedRunStates.RemoveAt(i);
                    continue;
                }

                if (!scope.HasLiveEntriesLocked())
                    continue;

                if (candidate != null && !ReferenceEquals(candidate, scope))
                    return null;

                candidate = scope;
            }

            for (var i = TrackedStandaloneCombats.Count - 1; i >= 0; i--)
            {
                if (!TrackedStandaloneCombats[i].TryGetTarget(out var combatState) ||
                    !CombatToScope.TryGetValue(combatState, out var scope) ||
                    scope.IsDisposed)
                {
                    TrackedStandaloneCombats.RemoveAt(i);
                    continue;
                }

                if (!scope.HasLiveEntriesLocked())
                    continue;

                if (candidate != null && !ReferenceEquals(candidate, scope))
                    return null;

                candidate = scope;
            }

            return candidate;
        }

        private static RunIdentityScope? ResolveScopeForCombatMutationLocked(
            CombatState? combatState,
            IRunState? preferredRunState)
        {
            if (combatState != null && TryGetLiveCombatScopeLocked(combatState, out var boundScope))
                return boundScope;

            RunIdentityScope scope;
            if (preferredRunState != null)
                scope = GetOrCreateRunScopeLocked(preferredRunState);
            else if (combatState != null)
                return ResolveScopeForStandaloneCombatLocked(combatState);
            else
                return null;

            if (combatState != null)
                CombatToScope.AddOrUpdate(combatState, scope);

            return scope;
        }

        private static ModModelIdentity EnsureModelInScopeLocked(
            RunIdentityScope targetScope,
            AbstractModel model,
            RunIdentityScope? activeScope)
        {
            if (targetScope.IsDisposed)
                return ModModelIdentity.None;

            if (TryGetLiveModelScopeLocked(model, out var existingScope))
            {
                if (ReferenceEquals(existingScope, targetScope))
                    return existingScope.EnsureRegisteredLocked(model);

                // Never steal or migrate a model already owned by the active RunManager run.
                if (activeScope != null && ReferenceEquals(existingScope, activeScope))
                    return ModModelIdentity.None;

                // Maintain strict single-scope ownership by atomically detaching from the old scope first.
                existingScope.RemoveModelLocked(model, removeRunOwnership: true);
            }

            return targetScope.EnsureRegisteredLocked(model);
        }

        private static void RegisterModelNodeLocked(
            RunIdentityScope targetScope,
            AbstractModel model,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnlySnapshot,
            CombatState? combatState,
            bool markRunOwned,
            RunIdentityScope? activeScope)
        {
            if (!model.IsMutable || IsLocalOnly(model, localOnlySnapshot))
                return;

            var identity = EnsureModelInScopeLocked(targetScope, model, activeScope);
            if (!identity.IsValid)
                return;

            if (markRunOwned)
                targetScope.MarkRunOwnedLocked(model);
            else if (combatState != null)
                targetScope.AttachToCombatScopeLocked(combatState, model, identity.Value);
        }

        private static void RegisterCardTreeLocked(
            RunIdentityScope targetScope,
            CardTreeModels tree,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnlySnapshot,
            CombatState? combatState,
            bool markRunOwned,
            RunIdentityScope? activeScope)
        {
            RegisterModelNodeLocked(targetScope, tree.Card, localOnlySnapshot, combatState, markRunOwned, activeScope);
            if (tree.Affliction != null)
                RegisterModelNodeLocked(targetScope, tree.Affliction, localOnlySnapshot, combatState, markRunOwned,
                    activeScope);
            if (tree.Enchantment != null)
                RegisterModelNodeLocked(targetScope, tree.Enchantment, localOnlySnapshot, combatState, markRunOwned,
                    activeScope);
        }

        private static void RegisterPlayerInventoryLocked(
            RunIdentityScope targetScope,
            PlayerInventoryModels inventory,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnlySnapshot,
            RunIdentityScope? activeScope)
        {
            foreach (var card in inventory.Cards)
                RegisterCardTreeLocked(targetScope, card, localOnlySnapshot, null, markRunOwned: true, activeScope);

            foreach (var relic in inventory.Relics)
                if (relic != null)
                    RegisterModelNodeLocked(targetScope, relic, localOnlySnapshot, null, markRunOwned: true,
                        activeScope);

            foreach (var potion in inventory.Potions)
                if (potion != null)
                    RegisterModelNodeLocked(targetScope, potion, localOnlySnapshot, null, markRunOwned: true,
                        activeScope);
        }

        private static CardTreeModels SnapshotCardTree(CardModel card)
        {
            return new(card, card.Affliction, card.Enchantment);
        }

        private static PlayerInventoryModels SnapshotPlayerInventoryModels(Player player)
        {
            var deckCards = player.Deck.Cards;
            var cards = new CardTreeModels[deckCards.Count];
            for (var i = 0; i < deckCards.Count; i++)
                cards[i] = SnapshotCardTree(deckCards[i]);

            var playerRelics = player.Relics;
            var relics = new AbstractModel?[playerRelics.Count];
            for (var i = 0; i < playerRelics.Count; i++)
                relics[i] = playerRelics[i];

            var potionSlots = player.PotionSlots;
            var potions = new AbstractModel?[potionSlots.Count];
            for (var i = 0; i < potionSlots.Count; i++)
                potions[i] = potionSlots[i];

            return new(cards, relics, potions);
        }

        private static IRunState? TryGetPlayerRunState(Player? player)
        {
            return player == null ? null : NormalizeRunState(player.RunState);
        }

        private static IRunState? TryGetCreatureRunState(Creature? creature)
        {
            if (creature == null)
                return null;

            if (creature.CombatState is { } combatState)
                return NormalizeRunState(combatState.RunState);

            return TryGetPlayerRunState(creature.Player);
        }

        private static IRunState? TryGetModelRunState(AbstractModel model)
        {
            if (!model.IsMutable)
                return null;

            return model switch
            {
                CardModel card => card.CombatState is { } cardCombat
                    ? NormalizeRunState(cardCombat.RunState)
                    : NormalizeRunState(card.RunState),
                RelicModel relic => TryGetPlayerRunState(relic.Owner),
                PotionModel potion => TryGetPlayerRunState(potion.Owner),
                PowerModel power => TryGetCreatureRunState(power.Owner),
                OrbModel orb => orb.Owner?.Creature.CombatState is { } orbCombat
                    ? NormalizeRunState(orbCombat.RunState)
                    : TryGetPlayerRunState(orb.Owner),
                EnchantmentModel { HasCard: true } enchantment => TryGetModelRunState(enchantment.Card),
                AfflictionModel { HasCard: true } affliction => TryGetModelRunState(affliction.Card),
                MonsterModel monster => TryGetMonsterRunState(monster),
                EventModel eventModel => TryGetPlayerRunState(eventModel.Owner),
                _ => null,
            };
        }

        private static Player? TryGetModelOwnerPlayer(AbstractModel? model)
        {
            return model switch
            {
                CardModel card => card.Owner,
                RelicModel relic => relic.Owner,
                PotionModel potion => potion.Owner,
                PowerModel power => power.Owner?.Player,
                OrbModel orb => orb.Owner,
                EnchantmentModel { HasCard: true } enchantment => enchantment.Card.Owner,
                AfflictionModel { HasCard: true } affliction => affliction.Card.Owner,
                EventModel eventModel => eventModel.Owner,
                _ => null,
            };
        }

        private static CombatState? TryGetModelCombatState(AbstractModel model)
        {
            if (!model.IsMutable)
                return null;

            return model switch
            {
                CardModel card => AsCombatState(card.CombatState),
                PowerModel power => AsCombatState(power.Owner?.CombatState),
                OrbModel orb => AsCombatState(orb.Owner?.Creature.CombatState),
                EnchantmentModel { HasCard: true } enchantment => AsCombatState(enchantment.Card.CombatState),
                AfflictionModel { HasCard: true } affliction => AsCombatState(affliction.Card.CombatState),
                MonsterModel monster => TryGetMonsterCombatState(monster),
                _ => null,
            };
        }

        private static IRunState? TryGetMonsterRunState(MonsterModel monster)
        {
            try
            {
                return TryGetCreatureRunState(monster.Creature);
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        private static CombatState? TryGetMonsterCombatState(MonsterModel monster)
        {
            try
            {
                return AsCombatState(monster.Creature.CombatState);
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        internal static CombatState? AsCombatState(ICombatState? combatState)
        {
            return combatState as CombatState;
        }

        private static CardIdentitySnapshot[] CaptureCardsLocked(RunIdentityScope scope, CardTreeModels[] cards)
        {
            var result = new CardIdentitySnapshot[cards.Length];
            for (var i = 0; i < cards.Length; i++)
                result[i] = new(
                    CaptureLocked(scope, cards[i].Card),
                    CaptureLocked(scope, cards[i].Affliction),
                    CaptureLocked(scope, cards[i].Enchantment));

            return result;
        }

        private static ModelIdentitySnapshot[] CaptureModelsLocked(RunIdentityScope scope, AbstractModel?[] models)
        {
            var result = new ModelIdentitySnapshot[models.Length];
            for (var i = 0; i < models.Length; i++)
                result[i] = CaptureLocked(scope, models[i]);

            return result;
        }

        private static ModelIdentitySnapshot CaptureLocked(RunIdentityScope scope, AbstractModel? model)
        {
            if (model == null || !scope.TryGetModelTokenLocked(model, out var token))
                return default;

            return new(model, token);
        }

        private static void RestoreCardsLocked(
            RunIdentityScope scope,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnly,
            CardIdentitySnapshot[] previous,
            CardTreeModels[] current,
            RunIdentityScope? activeScope)
        {
            var count = Math.Min(previous.Length, current.Length);
            for (var i = 0; i < count; i++)
            {
                RestoreModelLocked(scope, localOnly, previous[i].Card, current[i].Card, activeScope);
                RestoreModelLocked(scope, localOnly, previous[i].Affliction, current[i].Affliction, activeScope);
                RestoreModelLocked(scope, localOnly, previous[i].Enchantment, current[i].Enchantment, activeScope);
            }

            for (var i = count; i < previous.Length; i++)
            {
                scope.RemoveModelLocked(previous[i].Card.Model, removeRunOwnership: true);
                scope.RemoveModelLocked(previous[i].Affliction.Model, removeRunOwnership: true);
                scope.RemoveModelLocked(previous[i].Enchantment.Model, removeRunOwnership: true);
            }

            for (var i = count; i < current.Length; i++)
                RegisterCardTreeLocked(scope, current[i], localOnly, null, markRunOwned: true, activeScope);
        }

        private static void RestoreModelsLocked(
            RunIdentityScope scope,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnly,
            ModelIdentitySnapshot[] previous,
            AbstractModel?[] current,
            RunIdentityScope? activeScope)
        {
            var count = Math.Min(previous.Length, current.Length);
            for (var i = 0; i < count; i++)
                RestoreModelLocked(scope, localOnly, previous[i], current[i], activeScope);

            for (var i = count; i < previous.Length; i++)
                scope.RemoveModelLocked(previous[i].Model, removeRunOwnership: true);

            for (var i = count; i < current.Length; i++)
                if (current[i] is { } model)
                    RegisterModelNodeLocked(scope, model, localOnly, null, markRunOwned: true, activeScope);
        }

        private static void RestoreModelLocked(
            RunIdentityScope scope,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnly,
            ModelIdentitySnapshot previous,
            AbstractModel? current,
            RunIdentityScope? activeScope)
        {
            if (current is not { IsMutable: true } || IsLocalOnly(current, localOnly))
            {
                scope.RemoveModelLocked(previous.Model, removeRunOwnership: true);
                return;
            }

            if (previous.Token.IsValid && previous.Token.ModelId == current.Id)
            {
                scope.BindModelIdentityLocked(current, previous.Token.Identity, activeScope);
                return;
            }

            scope.RemoveModelLocked(previous.Model, removeRunOwnership: true);
            RegisterModelNodeLocked(scope, current, localOnly, null, markRunOwned: true, activeScope);
        }

        private readonly record struct CardTreeModels(
            CardModel Card,
            AfflictionModel? Affliction,
            EnchantmentModel? Enchantment);

        private readonly record struct PlayerInventoryModels(
            CardTreeModels[] Cards,
            AbstractModel?[] Relics,
            AbstractModel?[] Potions);

        private readonly record struct CombatScopedEntry(
            uint Identity,
            WeakReference<AbstractModel> Model);

        private sealed class CombatScopeBucket
        {
            public readonly List<CombatScopedEntry> Entries = [];
            public int NextPruneCount = MinCombatBucketPruneThreshold;
        }

        private sealed class RunLifecycleState
        {
            public long ActiveReleaseToken;
            public bool IsReleasing;
            public long LastReleaseGeneration;
        }

        private sealed class CardCloneScopeContext(ICardScope container, long capturedGeneration)
        {
            public readonly ICardScope Container = container;
            public readonly long CapturedGeneration = capturedGeneration;
            public AbstractModel? ExpectedSource;
            public CardModel? Card;
            public EnchantmentModel? Enchantment;
            public AfflictionModel? Affliction;
        }

        private readonly record struct RunOperationContext(
            IRunState? RunState,
            RunIdentityScope? Scope,
            Player? Player,
            long CapturedGeneration);

        private sealed class IdentityRecord(uint identity, bool isRunOwned, CombatState? combatScope)
        {
            public readonly uint Identity = identity;
            public WeakReference<CombatState>? CombatScope = combatScope != null ? new(combatScope) : null;
            public bool IsRunOwned = isRunOwned;
        }

        internal sealed class RunIdentityScope(bool isStandaloneCombatScope)
        {
            private readonly ConditionalWeakTable<CombatState, CombatScopeBucket> _combatScopedModels = new();
            private readonly Dictionary<uint, WeakReference<AbstractModel>> _identityToObject = [];
            private readonly ConditionalWeakTable<AbstractModel, IdentityRecord> _objectToRecord = new();
            private uint _nextIdentity = FirstIdentityValue;
            private int _nextPruneCount = MinPruneThreshold;

            public bool IsStandaloneCombatScope { get; } = isStandaloneCombatScope;

            public bool IsRunInventoryInitialized { get; set; }

            public bool IsDisposed { get; private set; }

            public void DisposeAndResetLocked()
            {
                IsDisposed = true;
                IsRunInventoryInitialized = false;
                ResetContentsLocked();
            }

            public void ResetContentsLocked()
            {
                foreach (var weakRef in _identityToObject.Values)
                    if (weakRef.TryGetTarget(out var model))
                        RemoveScopeMappingIfOwnedLocked(model);

                _objectToRecord.Clear();
                _identityToObject.Clear();
                _combatScopedModels.Clear();
                _nextIdentity = FirstIdentityValue;
                _nextPruneCount = MinPruneThreshold;
            }

            public void EnsureCapacityLocked(int additionalEntries)
            {
                var target = checked(_identityToObject.Count + additionalEntries);
                _identityToObject.EnsureCapacity(target);
            }

            public bool HasLiveEntriesLocked()
            {
                if (_identityToObject.Count == 0)
                    return false;

                List<uint>? deadKeys = null;
                var foundLive = false;
                foreach (var (identity, weakRef) in _identityToObject)
                {
                    if (weakRef.TryGetTarget(out _))
                    {
                        foundLive = true;
                        break;
                    }

                    deadKeys ??= [];
                    deadKeys.Add(identity);
                }

                if (deadKeys != null)
                    foreach (var key in deadKeys)
                        _identityToObject.Remove(key);

                return foundLive;
            }

            public bool TryGetIdentityLocked(AbstractModel model, out ModModelIdentity identity)
            {
                if (_objectToRecord.TryGetValue(model, out var record) && record.Identity != 0)
                {
                    identity = new(record.Identity);
                    return true;
                }

                identity = ModModelIdentity.None;
                return false;
            }

            public bool TryGetModelTokenLocked(AbstractModel model, out ModModelIdentityToken token)
            {
                if (_objectToRecord.TryGetValue(model, out var record) && record.Identity != 0)
                {
                    token = new(new(record.Identity), model.Id);
                    return true;
                }

                token = default;
                return false;
            }

            public bool TryResolveTokenLocked(ModModelIdentityToken token, out AbstractModel model)
            {
                model = null!;
                if (!_identityToObject.TryGetValue(token.Identity.Value, out var weakRef))
                    return false;

                if (!weakRef.TryGetTarget(out var resolved))
                {
                    _identityToObject.Remove(token.Identity.Value);
                    return false;
                }

                if (resolved.Id != token.ModelId)
                    return false;

                model = resolved;
                return true;
            }

            public ModModelIdentity EnsureRegisteredLocked(AbstractModel model)
            {
                if (_objectToRecord.TryGetValue(model, out var existing))
                {
                    ModelToScope.AddOrUpdate(model, this);
                    return new(existing.Identity);
                }

                PruneDeadIdentitiesIfNeededLocked();
                var value = _nextIdentity++;
                _objectToRecord.AddOrUpdate(model, new(value, false, null));
                _identityToObject[value] = new(model);
                ModelToScope.AddOrUpdate(model, this);
                return new(value);
            }

            public ModModelIdentity AssignCardAttachmentLocked(CardModel card, AbstractModel attachment,
                RunIdentityScope? activeScope)
            {
                if (!_objectToRecord.TryGetValue(card, out var cardRecord))
                    return ModModelIdentity.None;

                var identity = EnsureModelInScopeLocked(this, attachment, activeScope);
                if (!identity.IsValid)
                    return ModModelIdentity.None;

                if (cardRecord.IsRunOwned)
                    MarkRunOwnedLocked(attachment);
                else if (cardRecord.CombatScope != null &&
                         cardRecord.CombatScope.TryGetTarget(out var combatState))
                    AttachToCombatScopeLocked(combatState, attachment, identity.Value);

                return identity;
            }

            public void MarkRunOwnedLocked(AbstractModel model)
            {
                if (!_objectToRecord.TryGetValue(model, out var record))
                    return;

                record.IsRunOwned = true;
                record.CombatScope = null;
            }

            public void AttachToCombatScopeLocked(CombatState combatState, AbstractModel model, uint identity)
            {
                if (!_objectToRecord.TryGetValue(model, out var record) || record.IsRunOwned)
                    return;

                if (record.CombatScope != null &&
                    record.CombatScope.TryGetTarget(out var previousScope) &&
                    ReferenceEquals(previousScope, combatState))
                    return;

                record.CombatScope = new(combatState);
                var bucket = _combatScopedModels.GetOrCreateValue(combatState);
                if (bucket.Entries.Count >= bucket.NextPruneCount)
                    PruneCombatBucketLocked(combatState, bucket);
                bucket.Entries.Add(new(identity, new(model)));
            }

            public void RemoveModelLocked(AbstractModel? model, bool removeRunOwnership)
            {
                if (model == null || !_objectToRecord.TryGetValue(model, out var record))
                    return;

                if (removeRunOwnership)
                    record.IsRunOwned = false;
                else if (record.IsRunOwned)
                    return;

                record.CombatScope = null;
                _objectToRecord.Remove(model);
                RemoveScopeMappingIfOwnedLocked(model);
                RemoveIdentityMappingIfMatchingLocked(record.Identity, model);
            }

            public void ReleaseCombatLocked(CombatState combatState)
            {
                if (!_combatScopedModels.TryGetValue(combatState, out var bucket))
                    return;

                _combatScopedModels.Remove(combatState);
                foreach (var entry in bucket.Entries)
                {
                    if (!entry.Model.TryGetTarget(out var model))
                    {
                        if (_identityToObject.TryGetValue(entry.Identity, out var existingRef) &&
                            !existingRef.TryGetTarget(out _))
                            _identityToObject.Remove(entry.Identity);
                        continue;
                    }

                    if (!_objectToRecord.TryGetValue(model, out var record))
                        continue;
                    if (record.CombatScope == null ||
                        !record.CombatScope.TryGetTarget(out var ownerScope) ||
                        !ReferenceEquals(ownerScope, combatState))
                        continue;

                    record.CombatScope = null;
                    if (record.IsRunOwned)
                        continue;

                    _objectToRecord.Remove(model);
                    RemoveScopeMappingIfOwnedLocked(model);
                    RemoveIdentityMappingIfMatchingLocked(record.Identity, model);
                }

                bucket.Entries.Clear();
            }

            public void BindModelIdentityLocked(AbstractModel model, ModModelIdentity identity,
                RunIdentityScope? activeScope)
            {
                if (IsDisposed || !identity.IsValid || !model.IsMutable)
                    return;

                if (TryGetLiveModelScopeLocked(model, out var existingScope) && !ReferenceEquals(existingScope, this))
                {
                    if (activeScope != null && ReferenceEquals(existingScope, activeScope))
                        return;

                    existingScope.RemoveModelLocked(model, removeRunOwnership: true);
                }

                if (_objectToRecord.TryGetValue(model, out var oldRecord))
                {
                    if (oldRecord.Identity == identity.Value)
                    {
                        oldRecord.IsRunOwned = true;
                        oldRecord.CombatScope = null;
                        _identityToObject[identity.Value] = new(model);
                        ModelToScope.AddOrUpdate(model, this);
                        AdvanceNextIdentityPastLocked(identity.Value);
                        return;
                    }

                    _objectToRecord.Remove(model);
                    RemoveIdentityMappingIfMatchingLocked(oldRecord.Identity, model);
                }

                if (_identityToObject.TryGetValue(identity.Value, out var previousRef) &&
                    previousRef.TryGetTarget(out var previous) &&
                    !ReferenceEquals(previous, model))
                {
                    _objectToRecord.Remove(previous);
                    RemoveScopeMappingIfOwnedLocked(previous);
                }

                _objectToRecord.AddOrUpdate(model, new(identity.Value, true, null));
                _identityToObject[identity.Value] = new(model);
                ModelToScope.AddOrUpdate(model, this);
                AdvanceNextIdentityPastLocked(identity.Value);
            }

            private void AdvanceNextIdentityPastLocked(uint identity)
            {
                if (identity >= _nextIdentity && identity < uint.MaxValue)
                    _nextIdentity = identity + 1;
            }

            private void PruneDeadIdentitiesIfNeededLocked()
            {
                if (_identityToObject.Count < _nextPruneCount)
                    return;

                List<uint>? deadKeys = null;
                foreach (var (identity, weakRef) in _identityToObject)
                {
                    if (weakRef.TryGetTarget(out _))
                        continue;

                    deadKeys ??= [];
                    deadKeys.Add(identity);
                }

                if (deadKeys != null)
                    foreach (var key in deadKeys)
                        _identityToObject.Remove(key);

                _nextPruneCount = _identityToObject.Count >= int.MaxValue / 2
                    ? int.MaxValue
                    : Math.Max(MinPruneThreshold, _identityToObject.Count * 2);
            }

            private void PruneCombatBucketLocked(CombatState combatState, CombatScopeBucket bucket)
            {
                var entries = bucket.Entries;
                var writeIndex = 0;
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (!entry.Model.TryGetTarget(out var model))
                    {
                        if (_identityToObject.TryGetValue(entry.Identity, out var existingRef) &&
                            !existingRef.TryGetTarget(out _))
                            _identityToObject.Remove(entry.Identity);
                        continue;
                    }

                    if (!_objectToRecord.TryGetValue(model, out var record) ||
                        record.IsRunOwned ||
                        record.CombatScope == null ||
                        !record.CombatScope.TryGetTarget(out var ownerCombat) ||
                        !ReferenceEquals(ownerCombat, combatState))
                        continue;

                    entries[writeIndex++] = entry;
                }

                if (writeIndex < entries.Count)
                    entries.RemoveRange(writeIndex, entries.Count - writeIndex);

                bucket.NextPruneCount = entries.Count >= int.MaxValue / 2
                    ? int.MaxValue
                    : Math.Max(MinCombatBucketPruneThreshold, entries.Count * 2);
            }

            private void RemoveScopeMappingIfOwnedLocked(AbstractModel model)
            {
                if (ModelToScope.TryGetValue(model, out var mapped) && ReferenceEquals(mapped, this))
                    ModelToScope.Remove(model);
            }

            private void RemoveIdentityMappingIfMatchingLocked(uint identity, AbstractModel model)
            {
                if (_identityToObject.TryGetValue(identity, out var currentRef) &&
                    (!currentRef.TryGetTarget(out var current) || ReferenceEquals(current, model)))
                    _identityToObject.Remove(identity);
            }
        }

        internal readonly record struct ModelRemovalScope(
            CombatState? CombatState,
            IRunState? RunState);

        internal readonly record struct CardAttachmentRemovalState(
            AbstractModel? Attachment,
            RunIdentityScope? CardScope);

        internal readonly record struct PlayerInventorySyncState(
            bool Started,
            PlayerInventoryIdentitySnapshot Snapshot);

        internal readonly record struct PlayerInventoryIdentitySnapshot(
            CardIdentitySnapshot[] DeckCards,
            ModelIdentitySnapshot[] Relics,
            ModelIdentitySnapshot[] Potions);

        internal readonly record struct CardIdentitySnapshot(
            ModelIdentitySnapshot Card,
            ModelIdentitySnapshot Affliction,
            ModelIdentitySnapshot Enchantment);

        internal readonly record struct ModelIdentitySnapshot(
            AbstractModel? Model,
            ModModelIdentityToken Token);
    }
}
