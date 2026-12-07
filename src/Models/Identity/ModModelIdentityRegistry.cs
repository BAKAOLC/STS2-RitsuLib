using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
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

        private static readonly Lock Gate = new();

        private static readonly Dictionary<AbstractModel, uint> ObjectToIdentity =
            new(ReferenceComparer<AbstractModel>.Instance);

        private static readonly Dictionary<uint, AbstractModel> IdentityToObject = [];
        private static readonly HashSet<AbstractModel> RunOwnedModels = new(ReferenceComparer<AbstractModel>.Instance);

        private static readonly Dictionary<CombatState, HashSet<AbstractModel>> CombatScopedModels =
            new(ReferenceComparer<CombatState>.Instance);

        private static readonly Dictionary<AbstractModel, CombatState> ModelToCombatScope =
            new(ReferenceComparer<AbstractModel>.Instance);

        private static uint _nextIdentity = FirstIdentityValue;
        [ThreadStatic] private static int _deferredRegistrationDepth;

        private static bool IsDeferringRegistration => _deferredRegistrationDepth > 0;

        public static void BeginDeferredRegistration()
        {
            _deferredRegistrationDepth++;
        }

        public static void EndDeferredRegistration()
        {
            if (_deferredRegistrationDepth > 0)
                _deferredRegistrationDepth--;
        }

        public static void Clear()
        {
            lock (Gate)
            {
                ObjectToIdentity.Clear();
                IdentityToObject.Clear();
                RunOwnedModels.Clear();
                foreach (var models in CombatScopedModels.Values)
                    models.Clear();
                CombatScopedModels.Clear();
                ModelToCombatScope.Clear();
                _nextIdentity = FirstIdentityValue;
            }
        }

        public static void EnsureCapacityForAdditional(int additionalEntries)
        {
            if (additionalEntries <= 0)
                return;

            lock (Gate)
            {
                var target = checked(ObjectToIdentity.Count + additionalEntries);
                ObjectToIdentity.EnsureCapacity(target);
                IdentityToObject.EnsureCapacity(target);
            }
        }

        public static ModModelIdentity EnsureRegistered(AbstractModel? model)
        {
            if (IsDeferringRegistration)
                return ModModelIdentity.None;

            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (model is not { IsMutable: true } || IsLocalOnly(model, localOnly))
                return ModModelIdentity.None;

            lock (Gate)
            {
                return EnsureRegisteredLocked(model);
            }
        }

        public static ModModelIdentity RegisterRunModel(AbstractModel? model)
        {
            if (IsDeferringRegistration)
                return ModModelIdentity.None;

            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (model is not { IsMutable: true } || IsLocalOnly(model, localOnly))
                return ModModelIdentity.None;

            lock (Gate)
            {
                var identity = EnsureRegisteredLocked(model);
                MarkRunOwnedLocked(model);
                return identity;
            }
        }

        public static ModModelIdentity RegisterCombatModel(CombatState? combatState, AbstractModel? model)
        {
            if (IsDeferringRegistration)
                return ModModelIdentity.None;

            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (model is not { IsMutable: true } || IsLocalOnly(model, localOnly))
                return ModModelIdentity.None;

            lock (Gate)
            {
                var identity = EnsureRegisteredLocked(model);
                if (combatState != null)
                    AttachToCombatScopeLocked(combatState, model);
                return identity;
            }
        }

        public static ModModelIdentity RegisterCardAttachmentIfCardRegistered(CardModel? card,
            AbstractModel? attachment)
        {
            if (IsDeferringRegistration || card == null)
                return ModModelIdentity.None;

            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (attachment is not { IsMutable: true } || IsLocalOnly(attachment, localOnly))
                return ModModelIdentity.None;

            lock (Gate)
            {
                if (!ObjectToIdentity.ContainsKey(card))
                    return ModModelIdentity.None;

                var identity = EnsureRegisteredLocked(attachment);
                if (RunOwnedModels.Contains(card))
                    MarkRunOwnedLocked(attachment);
                else if (ModelToCombatScope.TryGetValue(card, out var combatState))
                    AttachToCombatScopeLocked(combatState, attachment);
                return identity;
            }
        }

        public static bool TryGetToken(AbstractModel? model, out ModModelIdentityToken token)
        {
            token = default;
            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            if (model == null || IsLocalOnly(model, localOnly))
                return false;

            lock (Gate)
            {
                if (!ObjectToIdentity.TryGetValue(model, out var identity) || identity == 0)
                    return false;

                token = new(new(identity), model.Id);
                return true;
            }
        }

        private static bool IsLocalOnly(AbstractModel model,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnlySnapshot)
        {
            return localOnlySnapshot.Count > 0 && localOnlySnapshot.ContainsKey(model.Id);
        }

        public static bool TryResolve(ModModelIdentityToken token, out AbstractModel model)
        {
            model = null!;
            if (!token.IsValid)
                return false;

            lock (Gate)
            {
                if (!IdentityToObject.TryGetValue(token.Identity.Value, out var resolved))
                    return false;
                if (resolved.Id != token.ModelId)
                    return false;

                model = resolved;
                return true;
            }
        }

        public static void Unregister(AbstractModel? model)
        {
            if (model == null)
                return;

            lock (Gate)
            {
                UnregisterLocked(model, removeRunOwnership: true);
            }
        }

        public static void UnregisterCardTree(CardModel? card, bool removeRunOwnership)
        {
            if (card == null)
                return;

            lock (Gate)
            {
                UnregisterLocked(card, removeRunOwnership);
                if (card.Affliction != null)
                    UnregisterLocked(card.Affliction, removeRunOwnership);
                if (card.Enchantment != null)
                    UnregisterLocked(card.Enchantment, removeRunOwnership);
            }
        }

        public static void ReleaseCombatScope(CombatState? combatState)
        {
            if (combatState == null)
                return;

            lock (Gate)
            {
                if (!CombatScopedModels.Remove(combatState, out var models))
                    return;

                foreach (var model in models)
                {
                    if (!ModelToCombatScope.TryGetValue(model, out var ownerScope) ||
                        !ReferenceEquals(ownerScope, combatState))
                        continue;

                    ModelToCombatScope.Remove(model);
                    if (RunOwnedModels.Contains(model))
                        continue;

                    if (!ObjectToIdentity.Remove(model, out var identity))
                        continue;

                    if (IdentityToObject.TryGetValue(identity, out var current) && ReferenceEquals(current, model))
                        IdentityToObject.Remove(identity);
                }

                models.Clear();
            }
        }

        public static void RegisterRunCardTree(CardModel? card)
        {
            if (IsDeferringRegistration || card == null)
                return;

            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            lock (Gate)
            {
                RegisterCardTreeLocked(card, localOnly, null, markRunOwned: true);
            }
        }

        public static void RegisterCombatCardTree(CombatState? combatState, CardModel? card)
        {
            if (IsDeferringRegistration || card == null)
                return;

            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            lock (Gate)
            {
                RegisterCardTreeLocked(card, localOnly, combatState, markRunOwned: false);
            }
        }

        public static void RegisterPlayerInventory(Player? player)
        {
            if (IsDeferringRegistration || player == null)
                return;

            var localOnly = ModelIdSerializationCacheDynamicContentPatch.GetLocalOnlyModelSortIdsSnapshot();
            lock (Gate)
            {
                foreach (var card in player.Deck.Cards)
                    RegisterCardTreeLocked(card, localOnly, null, markRunOwned: true);
                foreach (var relic in player.Relics)
                    if (relic is { IsMutable: true } && !IsLocalOnly(relic, localOnly))
                    {
                        EnsureRegisteredLocked(relic);
                        MarkRunOwnedLocked(relic);
                    }

                foreach (var potion in player.PotionSlots)
                    if (potion is { IsMutable: true } && !IsLocalOnly(potion, localOnly))
                    {
                        EnsureRegisteredLocked(potion);
                        MarkRunOwnedLocked(potion);
                    }
            }
        }

        public static PlayerInventoryIdentitySnapshot CapturePlayerInventory(Player player)
        {
            return new(
                CaptureCards(player.Deck.Cards),
                CaptureModels(player.Relics),
                CaptureModels(player.PotionSlots));
        }

        public static void RestorePlayerInventory(Player player, PlayerInventoryIdentitySnapshot snapshot)
        {
            RestoreCards(snapshot.DeckCards, player.Deck.Cards);
            RestoreModels(snapshot.Relics, player.Relics);
            RestoreModels(snapshot.Potions, player.PotionSlots);
        }

        private static CardIdentitySnapshot[] CaptureCards(IReadOnlyList<CardModel> cards)
        {
            var result = new CardIdentitySnapshot[cards.Count];
            for (var i = 0; i < cards.Count; i++)
                result[i] = CaptureCardTree(cards[i]);

            return result;
        }

        private static ModelIdentitySnapshot[] CaptureModels<TModel>(IReadOnlyList<TModel> models)
            where TModel : AbstractModel?
        {
            var result = new ModelIdentitySnapshot[models.Count];
            for (var i = 0; i < models.Count; i++)
                result[i] = Capture(models[i]);

            return result;
        }

        private static ModelIdentitySnapshot Capture(AbstractModel? model)
        {
            if (model == null || !TryGetToken(model, out var token))
                return default;

            return new(model, token);
        }

        private static CardIdentitySnapshot CaptureCardTree(CardModel? card)
        {
            if (card == null)
                return default;

            return new(
                Capture(card),
                Capture(card.Affliction),
                Capture(card.Enchantment));
        }

        private static void RestoreCards(
            IReadOnlyList<CardIdentitySnapshot> previous,
            IReadOnlyList<CardModel> current)
        {
            var count = Math.Min(previous.Count, current.Count);
            for (var i = 0; i < count; i++)
                RestoreCardTree(previous[i], current[i]);

            for (var i = count; i < previous.Count; i++)
                Unregister(previous[i]);
            for (var i = count; i < current.Count; i++)
                RegisterRunCardTree(current[i]);
        }

        private static void RestoreModels<TModel>(
            IReadOnlyList<ModelIdentitySnapshot> previous,
            IReadOnlyList<TModel> current)
            where TModel : AbstractModel?
        {
            var count = Math.Min(previous.Count, current.Count);
            for (var i = 0; i < count; i++)
                Restore(previous[i], current[i]);

            for (var i = count; i < previous.Count; i++)
                Unregister(previous[i].Model);
            for (var i = count; i < current.Count; i++)
                RegisterRunModel(current[i]);
        }

        private static void Restore(ModelIdentitySnapshot previous, AbstractModel? current,
            bool registerCardChildren = true)
        {
            if (current == null)
            {
                Unregister(previous.Model);
                return;
            }

            if (previous.Token.IsValid && previous.Token.ModelId == current.Id)
            {
                BindIdentity(current, previous.Token.Identity, registerCardChildren);
                return;
            }

            Unregister(previous.Model);
            RegisterRunModel(current);
        }

        private static void RestoreCardTree(CardIdentitySnapshot previous, CardModel? current)
        {
            if (current == null)
            {
                Unregister(previous);
                return;
            }

            Restore(previous.Card, current, registerCardChildren: false);
            Restore(previous.Affliction, current.Affliction, registerCardChildren: false);
            Restore(previous.Enchantment, current.Enchantment, registerCardChildren: false);
        }

        private static void Unregister(CardIdentitySnapshot snapshot)
        {
            Unregister(snapshot.Card.Model);
            Unregister(snapshot.Affliction.Model);
            Unregister(snapshot.Enchantment.Model);
        }

        private static void BindIdentity(AbstractModel model, ModModelIdentity identity,
            bool registerCardChildren = true)
        {
            if (!identity.IsValid || !model.IsMutable)
                return;

            lock (Gate)
            {
                if (ObjectToIdentity.Remove(model, out var oldIdentity) &&
                    IdentityToObject.TryGetValue(oldIdentity, out var oldCurrent) &&
                    ReferenceEquals(oldCurrent, model))
                    IdentityToObject.Remove(oldIdentity);

                if (IdentityToObject.TryGetValue(identity.Value, out var previous))
                {
                    ObjectToIdentity.Remove(previous);
                    RunOwnedModels.Remove(previous);
                    DetachFromCombatScopeLocked(previous);
                }

                ObjectToIdentity[model] = identity.Value;
                IdentityToObject[identity.Value] = model;
                MarkRunOwnedLocked(model);
            }

            if (registerCardChildren && model is CardModel card)
                RegisterRunCardTree(card);
        }

        private static ModModelIdentity EnsureRegisteredLocked(AbstractModel model)
        {
            if (ObjectToIdentity.TryGetValue(model, out var existing))
                return new(existing);

            var value = _nextIdentity++;
            ObjectToIdentity[model] = value;
            IdentityToObject[value] = model;
            return new(value);
        }

        private static void RegisterCardTreeLocked(
            CardModel card,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnlySnapshot,
            CombatState? combatState,
            bool markRunOwned)
        {
            RegisterModelNodeLocked(card, localOnlySnapshot, combatState, markRunOwned);
            if (card.Affliction != null)
                RegisterModelNodeLocked(card.Affliction, localOnlySnapshot, combatState, markRunOwned);
            if (card.Enchantment != null)
                RegisterModelNodeLocked(card.Enchantment, localOnlySnapshot, combatState, markRunOwned);
        }

        private static void RegisterModelNodeLocked(
            AbstractModel model,
            IReadOnlyDictionary<ModelId, ModelSortIds> localOnlySnapshot,
            CombatState? combatState,
            bool markRunOwned)
        {
            if (!model.IsMutable || IsLocalOnly(model, localOnlySnapshot))
                return;

            EnsureRegisteredLocked(model);
            if (markRunOwned)
                MarkRunOwnedLocked(model);
            else if (combatState != null)
                AttachToCombatScopeLocked(combatState, model);
        }

        private static void MarkRunOwnedLocked(AbstractModel model)
        {
            RunOwnedModels.Add(model);
            DetachFromCombatScopeLocked(model);
        }

        private static void AttachToCombatScopeLocked(CombatState combatState, AbstractModel model)
        {
            if (RunOwnedModels.Contains(model))
                return;

            if (ModelToCombatScope.TryGetValue(model, out var previousScope))
            {
                if (ReferenceEquals(previousScope, combatState))
                    return;

                if (CombatScopedModels.TryGetValue(previousScope, out var previousSet))
                    previousSet.Remove(model);
            }

            if (!CombatScopedModels.TryGetValue(combatState, out var scopeSet))
            {
                scopeSet = new(ReferenceComparer<AbstractModel>.Instance);
                CombatScopedModels[combatState] = scopeSet;
            }

            scopeSet.Add(model);
            ModelToCombatScope[model] = combatState;
        }

        private static void DetachFromCombatScopeLocked(AbstractModel model)
        {
            if (ModelToCombatScope.Remove(model, out var scope) &&
                CombatScopedModels.TryGetValue(scope, out var scopeSet))
                scopeSet.Remove(model);
        }

        private static void UnregisterLocked(AbstractModel model, bool removeRunOwnership)
        {
            if (removeRunOwnership)
                RunOwnedModels.Remove(model);
            else if (RunOwnedModels.Contains(model))
                return;

            DetachFromCombatScopeLocked(model);

            if (!ObjectToIdentity.Remove(model, out var identity))
                return;

            if (IdentityToObject.TryGetValue(identity, out var current) && ReferenceEquals(current, model))
                IdentityToObject.Remove(identity);
        }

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

        private sealed class ReferenceComparer<T> : IEqualityComparer<T>
            where T : class
        {
            internal static readonly ReferenceComparer<T> Instance = new();

            public bool Equals(T? x, T? y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(T obj)
            {
                return ReferenceEqualityComparer.Instance.GetHashCode(obj);
            }
        }
    }
}
