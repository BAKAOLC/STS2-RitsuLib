using System.Diagnostics.CodeAnalysis;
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
            if (!PatchInliningGuard.IsProtectionRequired)
            {
                RitsuLibFramework.Logger.Debug(
                    $"[ModelAssetInliningProtection] Skipped shared accessor inlining protection on non-JIT runtime ({PatchInliningGuard.FormatRuntimeSummary()}).");
                return;
            }

            if (PatchInliningGuard.IsGloballyUnavailable)
            {
                PatchInliningGuard.ReportGlobalDegradationIfNeeded(
                    $"{nameof(ModelAssetInliningProtection)}.{nameof(PrepareSharedAccessors)}");
                return;
            }

            foreach (var type in GetSharedModelTypes())
            {
                if (PatchInliningGuard.IsGloballyUnavailable)
                    return;

                foreach (var property in type.GetProperties(DeclaredMembers))
                {
                    if (PatchInliningGuard.IsGloballyUnavailable)
                        return;

                    if ((property.PropertyType == typeof(string) ||
                         typeof(Resource).IsAssignableFrom(property.PropertyType) ||
                         typeof(IEnumerable<string>).IsAssignableFrom(property.PropertyType) ||
                         property.Name.StartsWith("Has", StringComparison.Ordinal)) &&
                        property.GetGetMethod(true) is { IsAbstract: false, ContainsGenericParameters: false } getter &&
                        getter.GetMethodBody() != null)
                        PatchInliningGuard.Prepare(getter);
                }
            }
        }

        private static IEnumerable<Type> GetSharedModelTypes()
        {
            var assembly = typeof(AbstractModel).Assembly;
            foreach (var assemblyPath in EnumerateCandidateAssemblyPaths(assembly))
                if (TryReadSharedModelTypesFromMetadata(assembly, assemblyPath, out var types))
                    return types;

            return GetSharedModelTypesFromReflection(assembly);
        }

        private static bool TryReadSharedModelTypesFromMetadata(
            Assembly assembly,
            string assemblyPath,
            out List<Type> types)
        {
            types = [];
            if (!File.Exists(assemblyPath))
                return false;

            try
            {
                using var stream = File.OpenRead(assemblyPath);
                using var image = new PEReader(stream);
                if (!image.HasMetadata)
                    return false;

                var metadata = image.GetMetadataReader();
                if (metadata.GetGuid(metadata.GetModuleDefinition().Mvid) != assembly.ManifestModule.ModuleVersionId)
                    return false;

                var modelNamespace = typeof(AbstractModel).Namespace;
                foreach (var handle in metadata.TypeDefinitions)
                {
                    var definition = metadata.GetTypeDefinition(handle);
                    if (!definition.GetDeclaringType().IsNil)
                        continue;
                    var scope = metadata.GetString(definition.Namespace);
                    var name = metadata.GetString(definition.Name);
                    if (scope != modelNamespace &&
                        (scope != "MegaCrit.Sts2.Core.Timeline" || name != "EpochModel"))
                        continue;

                    if (assembly.GetType($"{scope}.{name}", false) is { } type)
                        types.Add(type);
                }

                return types.Count > 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or BadImageFormatException
                                           or NotSupportedException)
            {
                types.Clear();
                return false;
            }
        }

        private static IEnumerable<string> EnumerateCandidateAssemblyPaths(Assembly assembly)
        {
            var seen = new HashSet<string>(
                OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            var location = TryGetAssemblyLocation(assembly);
            if (IsFullyQualifiedPath(location) && seen.Add(location))
                yield return location;

            var manifestPath = TryGetManifestModulePath(assembly);
            if (IsFullyQualifiedPath(manifestPath) && seen.Add(manifestPath))
                yield return manifestPath;

            var fileName = !string.IsNullOrWhiteSpace(location)
                ? Path.GetFileName(location)
                : assembly.GetName().Name is { Length: > 0 } assemblyName
                    ? $"{assemblyName}.dll"
                    : null;

            if (!string.IsNullOrWhiteSpace(AppContext.BaseDirectory))
            {
                if (!string.IsNullOrWhiteSpace(location) && !IsFullyQualifiedPath(location))
                {
                    var relativeToBase = Path.Combine(AppContext.BaseDirectory, location);
                    if (seen.Add(relativeToBase))
                        yield return relativeToBase;
                }

                if (!string.IsNullOrWhiteSpace(fileName))
                {
                    var fileInBase = Path.Combine(AppContext.BaseDirectory, fileName);
                    if (seen.Add(fileInBase))
                        yield return fileInBase;
                }
            }

            if (!string.IsNullOrWhiteSpace(fileName) &&
                AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string trustedAssemblies &&
                !string.IsNullOrWhiteSpace(trustedAssemblies))
            {
                foreach (var entry in trustedAssemblies.Split(Path.PathSeparator,
                             StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    if (IsFullyQualifiedPath(entry) &&
                        string.Equals(Path.GetFileName(entry), fileName, StringComparison.OrdinalIgnoreCase) &&
                        seen.Add(entry))
                        yield return entry;
            }

            if (!string.IsNullOrWhiteSpace(fileName))
            {
                Assembly?[] anchorAssemblies = [typeof(GodotObject).Assembly, Assembly.GetEntryAssembly()];
                foreach (var anchorAssembly in anchorAssemblies)
                {
                    var anchorLocation = anchorAssembly == null ? null : TryGetAssemblyLocation(anchorAssembly);
                    if (!IsFullyQualifiedPath(anchorLocation))
                        continue;

                    var anchorDir = Path.GetDirectoryName(anchorLocation);
                    if (string.IsNullOrWhiteSpace(anchorDir))
                        continue;

                    var siblingPath = Path.Combine(anchorDir, fileName);
                    if (seen.Add(siblingPath))
                        yield return siblingPath;
                }

                foreach (var publishedPath in EnumerateGodotPublishedAssemblyPaths(fileName))
                    if (seen.Add(publishedPath))
                        yield return publishedPath;
            }

            if (!string.IsNullOrWhiteSpace(location) && !IsFullyQualifiedPath(location) && seen.Add(location))
                yield return location;
        }

        private static IEnumerable<string> EnumerateGodotPublishedAssemblyPaths(string fileName)
        {
            string? dataDir;
            try
            {
                dataDir = OS.GetDataDir();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                yield break;
            }

            if (!IsFullyQualifiedPath(dataDir))
                yield break;

            var publishRoot = Path.Combine(dataDir, ".godot", "mono", "publish");
            if (!Directory.Exists(publishRoot))
                yield break;

            string[] archDirs;
            try
            {
                archDirs = Directory.GetDirectories(publishRoot);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                yield break;
            }

            foreach (var archDir in archDirs)
                yield return Path.Combine(archDir, fileName);
        }

        private static IEnumerable<Type> GetSharedModelTypesFromReflection(Assembly assembly)
        {
            Type[] allTypes;
            try
            {
                allTypes = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                allTypes = [.. ex.Types.OfType<Type>()];
            }

            var modelNamespace = typeof(AbstractModel).Namespace;
            foreach (var type in allTypes)
                if (!type.IsNested &&
                    (type.Namespace == modelNamespace ||
                     type.FullName == "MegaCrit.Sts2.Core.Timeline.EpochModel"))
                    yield return type;
        }

        private static string? TryGetAssemblyLocation(Assembly assembly)
        {
            if (assembly.IsDynamic)
                return null;

            try
            {
                return assembly.Location;
            }
            catch (NotSupportedException)
            {
                return null;
            }
        }

        private static string? TryGetManifestModulePath(Assembly assembly)
        {
            try
            {
                return assembly.ManifestModule.FullyQualifiedName;
            }
            catch (NotSupportedException)
            {
                return null;
            }
        }

        private static bool IsFullyQualifiedPath([NotNullWhen(true)] string? path)
        {
            return !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path);
        }

        internal static void RegisterCallSiteRepairs(ModPatcher patcher)
        {
            if (!PatchInliningGuard.IsProtectionRequired)
            {
                RitsuLibFramework.Logger.Debug(
                    $"[ModelAssetInliningProtection] Skipped model call-site rebuild patches on non-JIT runtime ({PatchInliningGuard.FormatRuntimeSummary()}).");
                return;
            }

            if (PatchInliningGuard.IsGloballyUnavailable)
            {
                PatchInliningGuard.ReportGlobalDegradationIfNeeded(
                    $"{nameof(ModelAssetInliningProtection)}.{nameof(RegisterCallSiteRepairs)}");
                RitsuLibFramework.Logger.Debug(
                    $"[ModelAssetInliningProtection] Skipped model call-site rebuild patches because DisableInlining is globally unavailable ({PatchInliningGuard.FormatRuntimeSummary()}).");
                return;
            }

            var candidateRoots = patcher.RegisteredPatches.Select(PatchTargetMethodResolver.Resolve)
                .OfType<MethodInfo>()
                .Where(method => method.DeclaringType is { } type &&
                                 (typeof(AbstractModel).IsAssignableFrom(type) ||
                                  type.FullName == "MegaCrit.Sts2.Core.Timeline.EpochModel"))
                .ToHashSet();
            var roots = new HashSet<MethodInfo>();
            foreach (var root in candidateRoots)
            {
                if (PatchInliningGuard.IsGloballyUnavailable)
                    return;

                if (!PatchInliningGuard.TryGetProtectionRecord(root, out var record))
                    PatchInliningGuard.TryPrepareCandidate(root, InliningProtectionOrigin.Explicit, out record);

                if (record.State is InliningBoundaryState.DisabledBeforeCompilation
                    or InliningBoundaryState.NoInliningMetadata)
                    roots.Add(root);
            }

            if (PatchInliningGuard.IsGloballyUnavailable || roots.Count == 0)
                return;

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
