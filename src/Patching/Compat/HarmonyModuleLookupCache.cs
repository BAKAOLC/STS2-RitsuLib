using System.Reflection;
using STS2RitsuLib.Compat;

namespace STS2RitsuLib.Patching.Compat
{
    /// <summary>
    ///     <para xml:lang="en">Caches unambiguous module lookups without retaining collectible loading contexts.</para>
    ///     <para xml:lang="zh-CN">缓存无歧义的模块查找，同时避免持有可回收的加载上下文。</para>
    /// </summary>
    internal static class HarmonyModuleLookupCache
    {
        private static readonly Lock Gate = new();
        private static Dictionary<Guid, WeakReference<Module>?> _modules = [];
        private static int _assemblyVersion = -1;

        internal static bool TryResolve(string moduleGuid, int token, out MethodInfo? method)
        {
            method = null;
            if (!Guid.TryParse(moduleGuid, out var id))
                return false;

            lock (Gate)
            {
                var version = ExternalFrameworkRegistry.AssemblyVersion;
                if (_assemblyVersion != version)
                    Refresh(version);
                if (!_modules.TryGetValue(id, out var reference))
                    return true;
                if (reference == null || !reference.TryGetTarget(out var module))
                    return false;
                method = (MethodInfo?)module.ResolveMethod(token);
                return true;
            }
        }

        private static void Refresh(int version)
        {
            Dictionary<Guid, WeakReference<Module>?> modules = [];
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            foreach (var module in assembly.GetModules())
            {
                var id = module.ModuleVersionId;
                if (!modules.TryAdd(id, new(module)))
                    modules[id] = null;
            }

            _modules = modules;
            _assemblyVersion = version;
        }
    }
}
