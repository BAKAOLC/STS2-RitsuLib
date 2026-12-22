using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Orbs;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Models.Identity.Patches
{
    internal sealed class ModModelIdentityPlayerRunStatePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_player_run_state";
        public static bool IsCritical => false;
        public static string Description => "Register player inventory identities after RunState assignment";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(Player), "set_RunState", [typeof(IRunState)], true)];
        }

        public static void Postfix(Player __instance, IRunState value)
        {
            if (value is not NullRunState)
                ModModelIdentityRegistry.RegisterPlayerInventory(value, __instance);
        }
    }

    internal sealed class ModModelIdentityRunStateAddCardPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_run_state_add_card";
        public static bool IsCritical => false;
        public static string Description => "Register card identities when cards enter RunState";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(RunState), nameof(RunState.AddCard), [typeof(CardModel), typeof(Player)], true),
                new(typeof(RunState), "AddCard", [typeof(CardModel)], true),
            ];
        }

        public static void Postfix(RunState __instance, CardModel card)
        {
            ModModelIdentityRegistry.RegisterRunCardTree(__instance, card);
        }
    }

    internal sealed class ModModelIdentityRunStateRemoveCardPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_run_state_remove_card";
        public static bool IsCritical => false;
        public static string Description => "Unregister card identities when cards leave RunState";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(RunState), nameof(RunState.RemoveCard), [typeof(CardModel)], true)];
        }

        public static void Postfix(RunState __instance, CardModel card)
        {
            ModModelIdentityRegistry.UnregisterCardTree(__instance, card, removeRunOwnership: true);
        }
    }

    internal sealed class ModModelIdentityCombatStateAddCardPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_combat_state_add_card";
        public static bool IsCritical => false;
        public static string Description => "Register card identities when cards enter CombatState";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(CombatState), nameof(CombatState.AddCard), [typeof(CardModel), typeof(Player)], true),
                new(typeof(CombatState), "AddCard", [typeof(CardModel)], true),
            ];
        }

        public static void Postfix(CombatState __instance, CardModel card)
        {
            ModModelIdentityRegistry.RegisterCombatCardTree(__instance, card);
        }
    }

    internal sealed class ModModelIdentityCombatStateRemoveCardPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_combat_state_remove_card";
        public static bool IsCritical => false;
        public static string Description => "Unregister combat card identities when cards leave CombatState";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(CombatState), nameof(CombatState.RemoveCard), [typeof(CardModel)], true)];
        }

        public static void Postfix(CombatState __instance, CardModel card)
        {
            ModModelIdentityRegistry.UnregisterCombatCardTree(__instance, card, removeRunOwnership: false);
        }
    }

    internal sealed class ModModelIdentityPlayerAddRelicPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_player_add_relic";
        public static bool IsCritical => false;
        public static string Description => "Register relic identities through player relic ownership";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(Player), nameof(Player.AddRelicInternal),
                    [typeof(RelicModel), typeof(int), typeof(bool)], true),
            ];
        }

        public static void Postfix(Player __instance, RelicModel relic)
        {
            if (__instance.RunState is not NullRunState)
                ModModelIdentityRegistry.RegisterRunModel(__instance.RunState, relic);
        }
    }

    internal sealed class ModModelIdentityPlayerRemoveRelicPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_player_remove_relic";
        public static bool IsCritical => false;
        public static string Description => "Unregister relic identities when relic ownership is removed";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(Player), nameof(Player.RemoveRelicInternal), [typeof(RelicModel), typeof(bool)], true)];
        }

        public static void Postfix(Player __instance, RelicModel relic)
        {
            ModModelIdentityRegistry.Unregister(__instance.RunState, relic);
        }
    }

    internal sealed class ModModelIdentityPlayerAddPotionPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_player_add_potion";
        public static bool IsCritical => false;
        public static string Description => "Register potion identities through player potion ownership";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(Player), nameof(Player.AddPotionInternal),
                    [typeof(PotionModel), typeof(int), typeof(bool)], true),
            ];
        }

        public static void Postfix(Player __instance, PotionModel potion, PotionProcureResult __result)
        {
            if (__result.success && __instance.RunState is not NullRunState)
                ModModelIdentityRegistry.RegisterRunModel(__instance.RunState, potion);
        }
    }

    internal sealed class ModModelIdentityPlayerRemovePotionPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_player_remove_potion";
        public static bool IsCritical => false;
        public static string Description => "Unregister potion identities when potion ownership is removed";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(Player), "RemovePotionInternal", [typeof(PotionModel)], true)];
        }

        public static void Postfix(Player __instance, PotionModel potion)
        {
            ModModelIdentityRegistry.Unregister(__instance.RunState, potion);
        }
    }

    internal sealed class ModModelIdentityPowerApplyPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_power_apply";
        public static bool IsCritical => false;
        public static string Description => "Register power identities through power ownership";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(PowerModel), nameof(PowerModel.ApplyInternal),
                    [typeof(Creature), typeof(decimal), typeof(bool)], true),
            ];
        }

        public static void Postfix(PowerModel __instance, Creature owner, decimal amount)
        {
            if (amount == 0)
                return;

            if (owner.CombatState is CombatState combatState)
                ModModelIdentityRegistry.RegisterCombatModel(combatState, __instance);
            else
                ModModelIdentityRegistry.EnsureRegistered(owner.Player?.RunState, __instance);
        }
    }

    internal sealed class ModModelIdentityPowerRemovePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_power_remove";
        public static bool IsCritical => false;
        public static string Description => "Unregister power identities when power ownership is removed";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(PowerModel), nameof(PowerModel.RemoveInternal), [], true)];
        }

        public static void Prefix(PowerModel __instance, out ModModelIdentityRegistry.ModelRemovalScope __state)
        {
            __state = ModModelIdentityRegistry.CaptureRemovalScope(__instance);
        }

        public static void Postfix(PowerModel __instance, ModModelIdentityRegistry.ModelRemovalScope __state)
        {
            ModModelIdentityRegistry.Unregister(__state, __instance);
        }
    }

    internal sealed class ModModelIdentityOrbEnqueuePatch : IPatchMethod
    {
        internal static readonly AccessTools.FieldRef<OrbQueue, Player> OrbQueueOwnerRef =
            AccessTools.FieldRefAccess<OrbQueue, Player>("_owner");

        public static string PatchId => "ritsulib_model_identity_orb_enqueue";
        public static bool IsCritical => false;
        public static string Description => "Register orb identities after successful orb queue insertion";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(OrbQueue), nameof(OrbQueue.TryEnqueue), [typeof(OrbModel)], true)];
        }

        public static void Postfix(OrbQueue __instance, OrbModel orb)
        {
            // OrbQueue.TryEnqueue inserts into _orbs synchronously before awaiting SmallWait(),
            // so registering here is deterministic across host/client and scopes the orb to combat.
            if (!__instance.Orbs.Contains(orb))
                return;

            var owner = OrbQueueOwnerRef(__instance);
            if (owner.Creature.CombatState is CombatState combatState)
                ModModelIdentityRegistry.RegisterCombatModel(combatState, orb);
            else
                ModModelIdentityRegistry.EnsureRegistered(owner.RunState, orb);
        }
    }

    internal sealed class ModModelIdentityOrbInsertPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_orb_insert";
        public static bool IsCritical => false;
        public static string Description => "Register orb identities after direct orb queue insertion";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(OrbQueue), nameof(OrbQueue.Insert), [typeof(int), typeof(OrbModel)], true)];
        }

        public static void Postfix(OrbQueue __instance, OrbModel orb)
        {
            var owner = ModModelIdentityOrbEnqueuePatch.OrbQueueOwnerRef(__instance);
            if (owner.Creature.CombatState is CombatState combatState)
                ModModelIdentityRegistry.RegisterCombatModel(combatState, orb);
            else
                ModModelIdentityRegistry.EnsureRegistered(owner.RunState, orb);
        }
    }

    internal sealed class ModModelIdentityOrbRemovePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_orb_remove";
        public static bool IsCritical => false;
        public static string Description => "Unregister orb identities after orb queue removal";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(OrbQueue), nameof(OrbQueue.Remove), [typeof(OrbModel)], true)];
        }

        public static void Postfix(OrbQueue __instance, OrbModel orb, bool __result)
        {
            if (!__result)
                return;

            var owner = ModModelIdentityOrbEnqueuePatch.OrbQueueOwnerRef(__instance);
            ModModelIdentityRegistry.Unregister(
                ModModelIdentityRegistry.AsCombatState(owner.Creature.CombatState), owner.RunState, orb);
        }
    }

    internal sealed class ModModelIdentityOrbClearPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_orb_clear";
        public static bool IsCritical => false;
        public static string Description => "Unregister orb identities when an orb queue is cleared";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(OrbQueue), nameof(OrbQueue.Clear), [], true)];
        }

        public static void Prefix(OrbQueue __instance, out OrbModel[] __state)
        {
            __state = [.. __instance.Orbs];
        }

        public static void Postfix(OrbQueue __instance, OrbModel[] __state)
        {
            var owner = ModModelIdentityOrbEnqueuePatch.OrbQueueOwnerRef(__instance);
            var combatState = ModModelIdentityRegistry.AsCombatState(owner.Creature.CombatState);
            var runState = owner.RunState;
            foreach (var orb in __state)
                ModModelIdentityRegistry.Unregister(combatState, runState, orb);
        }
    }

    internal sealed class ModModelIdentityEnchantmentPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_enchantment";
        public static bool IsCritical => false;
        public static string Description => "Register enchantment identities when enchantments are applied";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(EnchantmentModel), nameof(EnchantmentModel.ApplyInternal),
                    [typeof(CardModel), typeof(decimal)], true),
            ];
        }

        public static void Postfix(EnchantmentModel __instance)
        {
            // Only register attachments whose owning card already belongs to a live registered Run/Combat scope.
            // Preview clones (e.g. NGridCardHolder / RandomForeseer) remain unregistered and never pollute
            // _nextIdentity; genuine cloned cards register card -> affliction -> enchantment when added to state.
            if (__instance.HasCard)
                ModModelIdentityRegistry.RegisterCardAttachmentIfCardRegistered(__instance.Card, __instance);
        }
    }

    internal sealed class ModModelIdentityAfflictionPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_affliction";
        public static bool IsCritical => false;
        public static string Description => "Register affliction identities when afflictions are attached to cards";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(AfflictionModel), "set_Card", [typeof(CardModel)], true)];
        }

        public static void Postfix(AfflictionModel __instance)
        {
            if (__instance.HasCard)
                ModModelIdentityRegistry.RegisterCardAttachmentIfCardRegistered(__instance.Card, __instance);
        }
    }

    internal sealed class ModModelIdentityCardAttachmentRemovalPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_card_attachment_removal";
        public static bool IsCritical => false;

        public static string Description =>
            "Unregister replaced or cleared card enchantments and afflictions from runtime model identities";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(CardModel), nameof(CardModel.EnchantInternal),
                    [typeof(EnchantmentModel), typeof(decimal)], true),
                new(typeof(CardModel), nameof(CardModel.ClearEnchantmentInternal), [], true),
                new(typeof(CardModel), nameof(CardModel.AfflictInternal),
                    [typeof(AfflictionModel), typeof(decimal)], true),
                new(typeof(CardModel), nameof(CardModel.ClearAfflictionInternal), [], true),
            ];
        }

        public static void Prefix(CardModel __instance, MethodBase __originalMethod,
            out ModModelIdentityRegistry.CardAttachmentRemovalState __state)
        {
            AbstractModel? previous = __originalMethod.Name is nameof(CardModel.EnchantInternal) or
                nameof(CardModel.ClearEnchantmentInternal)
                ? __instance.Enchantment
                : __instance.Affliction;
            __state = ModModelIdentityRegistry.CaptureCardAttachmentRemoval(__instance, previous);
        }

        public static void Postfix(CardModel __instance, MethodBase __originalMethod,
            ModModelIdentityRegistry.CardAttachmentRemovalState __state)
        {
            var removedAttachment = __state.Attachment;
            if (removedAttachment == null)
                return;

            AbstractModel? current = __originalMethod.Name is nameof(CardModel.EnchantInternal) or
                nameof(CardModel.ClearEnchantmentInternal)
                ? __instance.Enchantment
                : __instance.Affliction;
            if (ReferenceEquals(current, removedAttachment))
                return;

            // Guard against re-entrant EnchantmentChanged/AfflictionChanged handlers that already
            // re-attached the previous attachment onto a different live card before this postfix ran.
            switch (removedAttachment)
            {
                case EnchantmentModel { HasCard: true } oldEnchantment
                    when !ReferenceEquals(oldEnchantment.Card, __instance):
                case AfflictionModel { HasCard: true } oldAffliction
                    when !ReferenceEquals(oldAffliction.Card, __instance):
                    return;
            }

            ModModelIdentityRegistry.UnregisterCardAttachment(__state);
        }
    }

    internal sealed class ModModelIdentityCombatStateAddCreaturePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_combat_state_add_creature";
        public static bool IsCritical => false;
        public static string Description => "Register monster identities when creatures enter combat";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(CombatState), nameof(CombatState.AddCreature), [typeof(Creature)], true)];
        }

        public static void Postfix(CombatState __instance, Creature creature)
        {
            ModModelIdentityRegistry.RegisterCombatModel(__instance, creature.Monster);
        }
    }

    internal sealed class ModModelIdentityCombatStateRemoveCreaturePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_combat_state_remove_creature";
        public static bool IsCritical => false;
        public static string Description => "Unregister monster identities when creatures leave combat";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(CombatState), nameof(CombatState.RemoveCreature), [typeof(Creature), typeof(bool)], true),
            ];
        }

        public static void Prefix(CombatState __instance, Creature creature, out bool __state)
        {
            __state = ReferenceEquals(creature.CombatState, __instance) && __instance.ContainsCreature(creature);
        }

        public static void Postfix(CombatState __instance, Creature creature, bool __state)
        {
            if (__state)
                ModModelIdentityRegistry.Unregister(__instance, __instance.RunState, creature.Monster);
        }
    }

    internal sealed class ModModelIdentityPlayerSyncPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_player_sync";
        public static bool IsCritical => false;
        public static string Description => "Transfer runtime model identities across serialized player replacement";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(Player), nameof(Player.SyncWithSerializedPlayer), [typeof(SerializablePlayer)], true)];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(Player __instance,
            out ModModelIdentityRegistry.PlayerInventorySyncState __state)
        {
            __state = ModModelIdentityRegistry.BeginPlayerSync(__instance);
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer(Player __instance, Exception? __exception,
            ModModelIdentityRegistry.PlayerInventorySyncState __state)
        {
            ModModelIdentityRegistry.EndPlayerSyncAndRestore(__instance, __exception, __state);
        }
    }

    internal sealed class ModModelIdentityCombatResetPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_combat_reset";
        public static bool IsCritical => false;
        public static string Description => "Release combat-scoped runtime model identities when CombatManager resets";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(CombatManager), nameof(CombatManager.Reset), [typeof(bool)], true)];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(CombatManager __instance, out CombatState? __state)
        {
            __state = __instance.DebugOnlyGetState();
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer(CombatState? __state)
        {
            ModModelIdentityRegistry.ReleaseCombatScope(__state);
        }
    }

    internal sealed class ModModelIdentityRunCleanUpPatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_run_cleanup";
        public static bool IsCritical => false;
        public static string Description => "Clear runtime model identities when RunManager cleans up";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(RunManager), nameof(RunManager.CleanUp), [typeof(bool)], true)];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(RunManager __instance, out RunCleanUpState __state)
        {
            var runState = __instance.DebugOnlyGetState();
            var releaseToken = ModModelIdentityRegistry.BeginReleaseRunScope(runState);
            __state = new(runState, releaseToken);
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer(RunCleanUpState __state)
        {
            ModModelIdentityRegistry.ReleaseRunScope(__state.RunState, __state.ReleaseToken);
        }

        internal readonly record struct RunCleanUpState(RunState? RunState, long ReleaseToken);
    }

    internal sealed class ModModelIdentityCloneCardScopePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_clone_card_scope";
        public static bool IsCritical => false;

        public static string Description =>
            "Establish explicit target scope during CombatState.CloneCard and RunState.CloneCard";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(CombatState), nameof(CombatState.CloneCard), [typeof(CardModel)], true),
                new(typeof(RunState), nameof(RunState.CloneCard), [typeof(CardModel)], true),
                new(typeof(CardModel), "DeepCloneFields", [], true),
                new(typeof(AbstractModel), nameof(AbstractModel.MutableClone), [], true),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(object __instance, out bool __state)
        {
            __state = false;
            if (__instance is not (CombatState or RunState))
                return;

            ModModelIdentityRegistry.BeginCloneCardScope((ICardScope)__instance);
            __state = true;
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            MethodBase original)
        {
            var capture = original.DeclaringType == typeof(AbstractModel);
            var target = AccessTools.Method(typeof(AbstractModel),
                capture ? "DeepCloneFields" : nameof(AbstractModel.ClonePreservingMutability));
            var observer = AccessTools.Method(typeof(ModModelIdentityRegistry),
                capture ? nameof(ModModelIdentityRegistry.CaptureClone) : nameof(ModModelIdentityRegistry.ExpectClone));

            // Observe the receiver and the enclosing instance without consuming the original call's receiver.
            var rewriter = HarmonyIlRewriter.From(instructions);
            rewriter.TryInsertBeforeAll(
                    "Track card and attachment clone instances before clone callbacks",
                    HarmonyIlPattern.Sequence(HarmonyIl.IsCall(target)),
                    [HarmonyIl.Dup(), HarmonyIl.Ldarg(0), HarmonyIl.Call(observer)],
                    moveLabelsAndBlocksToInserted: true)
                .RequireExactSitesOrAlreadySatisfied(original.DeclaringType == typeof(CardModel) ? 2 : 1);
            return rewriter.InstructionsChecked();
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer(bool __state)
        {
            if (__state)
                ModModelIdentityRegistry.EndCloneCardScope();
        }
    }

    internal sealed class ModModelIdentityRunActivatePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_model_identity_run_activate";
        public static bool IsCritical => false;

        public static string Description =>
            "Ensure reused RunState inventories have an initialized runtime identity scope on activation";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(RunManager), "InitializeNewRun", [], true),
                new(typeof(RunManager), "InitializeSavedRun", [typeof(SerializableRun)], true),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(RunManager __instance, out bool __state)
        {
            ModModelIdentityRegistry.BeginRunActivation(__instance.DebugOnlyGetState(), out __state);
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer(bool __state)
        {
            if (__state)
                ModModelIdentityRegistry.EndRunActivation();
        }
    }
}
