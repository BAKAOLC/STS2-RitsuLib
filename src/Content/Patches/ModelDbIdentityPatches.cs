using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Content.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Supplies the registered public model entry for RitsuLib-owned model types.
    ///     </para>
    ///     <para xml:lang="zh-CN">为 RitsuLib 所属模型类型提供已注册的公共模型条目。</para>
    /// </summary>
    internal class ModelDbModdedEntryPatch : IPatchMethod
    {
        public static string PatchId => "modeldb_modded_entry_identity";

        public static string Description =>
            "Force RitsuLib-registered models to use a fixed mod-scoped ModelDb entry format";

        public static bool IsCritical => true;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(ModelDb), nameof(ModelDb.GetEntry), [typeof(Type)])];
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces <paramref name="__result" /> with the registered public entry when
        ///         <paramref name="type" /> is owned by a mod.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="type" /> 由模组拥有时，将 <paramref name="__result" /> 替换为已注册公共条目。
        ///     </para>
        /// </summary>
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Type type, ref string __result)
        {
            if (!ModContentRegistry.TryGetFixedPublicEntry(type, out var fixedEntry))
                return;

            __result = fixedEntry;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Preserves registered model IDs even when GetEntry was inlined before patch installation.</para>
    ///     <para xml:lang="zh-CN">即使 GetEntry 在补丁安装前已被内联，也保持模型的注册身份。</para>
    /// </summary>
    internal sealed class ModelDbModdedIdPatch : IPatchMethod
    {
        public static string PatchId => "modeldb_modded_id_identity";
        public static string Description => "Keep ModelDb IDs consistent with registered public entries";
        public static bool IsCritical => true;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(ModelDb), nameof(ModelDb.GetId), [typeof(Type)])];
        }

        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Type type, ref ModelId __result)
        {
            if (ModContentRegistry.TryGetFixedPublicEntry(type, out var entry))
                __result = new(__result.Category, entry);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Rebuilds database and model-construction identity call sites that may already contain an inlined GetId.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         重建数据库及模型构造过程中的身份调用点，替换其中可能已被内联的 GetId。
    ///     </para>
    /// </summary>
    internal sealed class ModelDbIdentityCallSitePatch : IPatchMethod
    {
        public static string PatchId => "modeldb_identity_call_sites";
        public static string Description => "Use registered identities at database and canonical model boundaries";
        public static bool IsCritical => true;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ModelDb), nameof(ModelDb.Init)),
                new(typeof(ModelDb), nameof(ModelDb.Inject), [typeof(Type)]),
                new(typeof(ModelDb), nameof(ModelDb.Contains), [typeof(Type)]),
                new(typeof(ModelDb), nameof(ModelDb.Remove), [typeof(Type)]),
                new(typeof(ModelDb), "Get", [typeof(Type)]),
                new(typeof(AbstractModel), ".ctor", Type.EmptyTypes, MethodType.Constructor),
            ];
        }

        [HarmonyPriority(Priority.Last)]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            MethodBase __originalMethod)
        {
            var original = AccessTools.DeclaredMethod(typeof(ModelDb), nameof(ModelDb.GetId), [typeof(Type)]);
            var replacement = AccessTools.DeclaredMethod(typeof(ModelDbIdentityCallSitePatch), nameof(GetRegisteredId));
            var replaced = false;
            foreach (var instruction in instructions)
            {
                if (!instruction.Calls(original))
                {
                    yield return instruction;
                    continue;
                }

                replaced = true;
                yield return new(instruction) { opcode = OpCodes.Call, operand = replacement };
            }

            if (!replaced)
                throw new InvalidOperationException($"Model identity call site was not found in {__originalMethod}.");
        }

        private static ModelId GetRegisteredId(Type type)
        {
            return ModelDb.GetId(type);
        }
    }
}
