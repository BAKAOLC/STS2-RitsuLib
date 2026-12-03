using System.Reflection;
using HarmonyLib;

namespace STS2RitsuLib.Patching.Core
{
    /// <summary>
    ///     <para xml:lang="en">Commits patches for one original method through one native Harmony wrapper rebuild.</para>
    ///     <para xml:lang="zh-CN">通过一次 Harmony 原生包装器重建，提交同一原方法的多个补丁。</para>
    /// </summary>
    internal static class HarmonyPatchBatch
    {
        private static readonly Lazy<NativeAccess> Access = new(CreateAccess);

        private static readonly MethodInfo[] PatchEntrypoints =
        [
            .. typeof(Harmony).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(method => method.Name == nameof(Harmony.Patch)),
            AccessTools.DeclaredMethod(typeof(PatchProcessor), nameof(PatchProcessor.Patch), Type.EmptyTypes),
        ];

        internal static bool Apply(Harmony harmony, MethodBase original, IReadOnlyList<Methods> patches)
        {
            if (PatchEntrypoints.Any(method => Harmony.GetPatchInfo(method)?.Owners.Count > 0))
                return false;

            if (!original.IsDeclaredMember())
                throw new ArgumentException("The patch target must be a declared implementation.", nameof(original));

            var access = Access.Value;
            lock (access.Gate)
            {
                var info = access.GetPatchInfo(original) ?? new PatchInfo();
                access.AddPrefixes(info, harmony.Id, [.. patches.Select(p => p.Prefix).OfType<HarmonyMethod>()]);
                access.AddPostfixes(info, harmony.Id, [.. patches.Select(p => p.Postfix).OfType<HarmonyMethod>()]);
                access.AddTranspilers(info, harmony.Id, [.. patches.Select(p => p.Transpiler).OfType<HarmonyMethod>()]);
                access.AddFinalizers(info, harmony.Id, [.. patches.Select(p => p.Finalizer).OfType<HarmonyMethod>()]);
                var replacement = access.UpdateWrapper(original, info);
                access.UpdatePatchInfo(original, replacement, info);
            }

            return true;
        }

        private static NativeAccess CreateAccess()
        {
            var assembly = typeof(Harmony).Assembly;
            var state = assembly.GetType("HarmonyLib.HarmonySharedState", true)!;
            var functions = assembly.GetType("HarmonyLib.PatchFunctions", true)!;
            var gate = AccessTools.Field(typeof(PatchProcessor), "locker")?.GetValue(null)
                       ?? throw new MissingFieldException(typeof(PatchProcessor).FullName, "locker");
            return new(gate,
                Bind<Func<MethodBase, PatchInfo?>>(state, "GetPatchInfo", [typeof(MethodBase)]),
                Bind<Action<PatchInfo, string, HarmonyMethod[]>>(typeof(PatchInfo), "AddPrefixes",
                    [typeof(string), typeof(HarmonyMethod[])]),
                Bind<Action<PatchInfo, string, HarmonyMethod[]>>(typeof(PatchInfo), "AddPostfixes",
                    [typeof(string), typeof(HarmonyMethod[])]),
                Bind<Action<PatchInfo, string, HarmonyMethod[]>>(typeof(PatchInfo), "AddTranspilers",
                    [typeof(string), typeof(HarmonyMethod[])]),
                Bind<Action<PatchInfo, string, HarmonyMethod[]>>(typeof(PatchInfo), "AddFinalizers",
                    [typeof(string), typeof(HarmonyMethod[])]),
                Bind<Func<MethodBase, PatchInfo, MethodInfo>>(functions, "UpdateWrapper",
                    [typeof(MethodBase), typeof(PatchInfo)]),
                Bind<Action<MethodBase, MethodInfo, PatchInfo>>(state, "UpdatePatchInfo",
                    [typeof(MethodBase), typeof(MethodInfo), typeof(PatchInfo)]));
        }

        private static T Bind<T>(Type type, string name, Type[] parameters) where T : Delegate
        {
            var method = AccessTools.DeclaredMethod(type, name, parameters)
                         ?? throw new MissingMethodException(type.FullName, name);
            return method.CreateDelegate<T>();
        }

        internal sealed record Methods(
            HarmonyMethod? Prefix,
            HarmonyMethod? Postfix,
            HarmonyMethod? Transpiler,
            HarmonyMethod? Finalizer)
        {
            internal bool HasPatchMethods =>
                Prefix != null || Postfix != null || Transpiler != null || Finalizer != null;
        }

        private sealed record NativeAccess(
            object Gate,
            Func<MethodBase, PatchInfo?> GetPatchInfo,
            Action<PatchInfo, string, HarmonyMethod[]> AddPrefixes,
            Action<PatchInfo, string, HarmonyMethod[]> AddPostfixes,
            Action<PatchInfo, string, HarmonyMethod[]> AddTranspilers,
            Action<PatchInfo, string, HarmonyMethod[]> AddFinalizers,
            Func<MethodBase, PatchInfo, MethodInfo> UpdateWrapper,
            Action<MethodBase, MethodInfo, PatchInfo> UpdatePatchInfo);
    }
}
