using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Reflection.Emit;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Patching.Core
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Protects shared model accessors before wrapper compilation and rebuilds their model-local consumers.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在包装器编译前保护共享模型访问器，并重建模型层内依赖这些访问器的方法。
    ///     </para>
    /// </summary>
    internal static class ModelAssetInliningProtection
    {
        private const BindingFlags DeclaredMembers = BindingFlags.Instance | BindingFlags.Static |
                                                     BindingFlags.Public | BindingFlags.NonPublic |
                                                     BindingFlags.DeclaredOnly;

        internal static void PrepareSharedAccessors()
        {
            foreach (var type in GetSharedModelTypes())
            {
                foreach (var property in type.GetProperties(DeclaredMembers))
                    if ((property.PropertyType == typeof(string) ||
                         typeof(Resource).IsAssignableFrom(property.PropertyType) ||
                         typeof(IEnumerable<string>).IsAssignableFrom(property.PropertyType) ||
                         property.Name.StartsWith("Has", StringComparison.Ordinal)) &&
                        property.GetGetMethod(true) is { IsAbstract: false, ContainsGenericParameters: false } getter &&
                        getter.GetMethodBody() != null)
                        PatchInliningGuard.Prepare(getter);
            }
        }

        private static IEnumerable<Type> GetSharedModelTypes()
        {
            var assembly = typeof(AbstractModel).Assembly;
            if (string.IsNullOrEmpty(assembly.Location))
            {
                foreach (var type in assembly.GetTypes())
                    if (type.Namespace == typeof(AbstractModel).Namespace ||
                        type.FullName == "MegaCrit.Sts2.Core.Timeline.EpochModel")
                        yield return type;
                yield break;
            }

            using var stream = File.OpenRead(assembly.Location);
            using var image = new PEReader(stream);
            var metadata = image.GetMetadataReader();
            foreach (var handle in metadata.TypeDefinitions)
            {
                var definition = metadata.GetTypeDefinition(handle);
                if (!definition.GetDeclaringType().IsNil)
                    continue;
                var scope = metadata.GetString(definition.Namespace);
                var name = metadata.GetString(definition.Name);
                if (scope == typeof(AbstractModel).Namespace ||
                    (scope == "MegaCrit.Sts2.Core.Timeline" && name == "EpochModel"))
                    yield return assembly.GetType($"{scope}.{name}", true)!;
            }
        }

        internal static void RegisterCallSiteRepairs(ModPatcher patcher)
        {
            var roots = patcher.RegisteredPatches.Select(PatchTargetMethodResolver.Resolve)
                .OfType<MethodInfo>()
                .Where(method => method.DeclaringType is { } type &&
                                 (typeof(AbstractModel).IsAssignableFrom(type) ||
                                  type.FullName == "MegaCrit.Sts2.Core.Timeline.EpochModel"))
                .ToHashSet();
            var candidates = roots.Select(method => method.DeclaringType!).Distinct()
                .SelectMany(GetMethodsIncludingNestedTypes)
                .Where(method =>
                    method is { ContainsGenericParameters: false, IsAbstract: false } && method.GetMethodBody() != null)
                .Distinct().ToArray();
            var dependencies = new Dictionary<MethodInfo, HashSet<MethodInfo>>();
            foreach (var method in candidates)
                dependencies.Add(method,
                [
                    .. HarmonyIlMethodReader.Read(method)
                        .Where(instruction =>
                            instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
                        .Select(instruction => instruction.operand).OfType<MethodInfo>(),
                ]);

            var affected = new HashSet<MethodInfo>(roots);
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var (method, calls) in dependencies)
                    if (!affected.Contains(method) && calls.Overlaps(affected))
                        changed |= affected.Add(method);
            }

            foreach (var method in candidates.Where(method => affected.Contains(method) && !roots.Contains(method)))
                patcher.RegisterPatch(new(
                    $"asset_model_inline_callsite_{method.MetadataToken:X8}",
                    method.DeclaringType!, method.Name, typeof(CallSitePatch),
                    description: "Rebuild a shared model asset consumer to discard stale inlined accessors",
                    parameterTypes: [.. method.GetParameters().Select(parameter => parameter.ParameterType)]));
        }

        private static IEnumerable<MethodInfo> GetMethodsIncludingNestedTypes(Type type)
        {
            foreach (var method in type.GetMethods(DeclaredMembers))
                yield return method;
            foreach (var nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
            foreach (var method in GetMethodsIncludingNestedTypes(nested))
                yield return method;
        }

        private sealed class CallSitePatch : IPatchMethod
        {
            public static string PatchId => "asset_model_inline_callsite";
            public static string Description => "Rebuild model asset call sites after accessor protection";
            public static bool IsCritical => true;

            public static ModPatchTarget[] GetTargets()
            {
                return [];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return instructions;
            }
        }
    }
}
