using System.Collections;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Inlining;

namespace STS2RitsuLib.Patching.Compat
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Preserves required and optional custom modifiers (such as init-only setter <c>modreq(IsExternalInit)</c>)
    ///         when Harmony or MonoMod imports reflected methods into Cecil wrappers.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 Harmony 或 MonoMod 将反射方法导入 Cecil 包装对象时，保留必需与可选自定义修饰符（例如仅初始化 setter 的
    ///         <c>modreq(IsExternalInit)</c>）。
    ///     </para>
    /// </summary>
    internal static class HarmonyInitSetterCompat
    {
        private const string HarmonyId = Const.ModId + ".harmony-init-setter-compat";
        private const int MaxFailedModifierWarnings = 32;
        private static readonly Lock InstallLock = new();
        private static readonly ConcurrentDictionary<Assembly, ImporterAccess?> AccessByAssembly = new();

        private static readonly ConcurrentDictionary<string, byte> FailedModifierWarnings =
            new(StringComparer.Ordinal);

        private static readonly List<MethodBase> PatchedTargets = [];
        private static readonly HashSet<Assembly> ScannedAssemblies = [];

        [ThreadStatic] private static bool _inPostfix;

        private static bool _installed;
        private static int _reportedPostfixFailure;
        private static int _failedModifierWarningCount;
        private static ImporterAccess? _primaryAccess;
        private static Assembly? _primaryCecilAssembly;
        private static string? _lastInstallError;
        private static long _preservedMethodCount;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Installs the reflection-importer compatibility patches if they have not yet been installed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在尚未安装时安装反射导入器兼容性补丁。
        ///     </para>
        /// </summary>
        public static void Install()
        {
            EnsureInstalled(false);
        }

        internal static void EnsureInstalled(bool verifyExisting = true)
        {
            lock (InstallLock)
            {
                var harmonyAssembly = typeof(Harmony).Assembly;
                var candidateAssemblies = CollectCandidateCecilAssemblies(harmonyAssembly);
                var hasUnscannedAssemblies = candidateAssemblies.Any(assembly => !ScannedAssemblies.Contains(assembly));
                if (_installed && !hasUnscannedAssemblies && (!verifyExisting || AreAllPatchedTargetsStillActive()))
                    return;

                var wasInstalled = _installed;
                _lastInstallError = null;

                try
                {
                    HarmonyInliningProtectionService.RegisterInternalOwner(HarmonyId);
                    var harmony = new Harmony(HarmonyId);
                    var patched = 0;
                    var failedTotal = 0;
                    var errors = new List<string>();

                    foreach (var candidateAssembly in candidateAssemblies)
                    {
                        var access = GetOrCreateAccess(candidateAssembly, out var accessError);
                        if (access == null)
                        {
                            ScannedAssemblies.Add(candidateAssembly);
                            if (!string.IsNullOrWhiteSpace(accessError))
                                errors.Add($"{candidateAssembly.GetName().Name}: {accessError}");
                            continue;
                        }

                        if (_primaryAccess == null && candidateAssembly == harmonyAssembly)
                        {
                            _primaryAccess = access;
                            _primaryCecilAssembly = access.MethodReferenceAssembly;
                        }

                        var (assemblyPatched, assemblyFailed) = TryPatchImporterTargetsForAssembly(
                            harmony,
                            access,
                            candidateAssembly,
                            errors);
                        patched += assemblyPatched;
                        failedTotal += assemblyFailed;
                        if (assemblyFailed == 0)
                            ScannedAssemblies.Add(candidateAssembly);
                    }

                    var activeCount = CountActiveTargetsNoLock();
                    _installed = activeCount > 0;
                    if (activeCount == 0)
                    {
                        _lastInstallError = errors.Count > 0
                            ? string.Join("; ", errors)
                            : "No reflection importer entry points are active.";
                        RitsuLibFramework.Logger.Warn($"[HarmonyInitSetterCompat] {_lastInstallError}");
                        RecordDegradedDiagnostic(_lastInstallError);
                        return;
                    }

                    if (failedTotal > 0 || activeCount < PatchedTargets.Count)
                    {
                        _lastInstallError = errors.Count > 0
                            ? string.Join("; ", errors)
                            : $"Some reflection importer entry points remain inactive (active={activeCount}/{PatchedTargets.Count}).";
                        RitsuLibFramework.Logger.Warn($"[HarmonyInitSetterCompat] {_lastInstallError}");
                    }

                    if (patched > 0)
                        RitsuLibFramework.Logger.Info(wasInstalled
                            ? $"[HarmonyInitSetterCompat] Re-verified and restored {patched} reflection importer entry point(s)."
                            : $"[HarmonyInitSetterCompat] Installed on {patched} reflection importer entry point(s).");
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    _installed = CountActiveTargetsNoLock() > 0;
                    _lastInstallError = ex.GetBaseException().Message;
                    RitsuLibFramework.Logger.Warn(
                        $"[HarmonyInitSetterCompat] Install failed; continuing without init-setter import compat: {_lastInstallError}");
                    RecordDegradedDiagnostic(_lastInstallError);
                }
            }
        }

        internal static string GetDiagnosticSummary()
        {
            int trackedCount;
            int activeCount;
            string? lastError;
            bool installed;

            lock (InstallLock)
            {
                installed = _installed;
                trackedCount = PatchedTargets.Count;
                activeCount = CountActiveTargetsNoLock();
                lastError = _lastInstallError;
            }

            var dmdStatus = DescribeDynamicMethodDefinitionState();
            var preserved = Interlocked.Read(ref _preservedMethodCount);
            return
                $"installed={installed}, activeTargets={activeCount}/{trackedCount}, preservedImports={preserved}, {dmdStatus}" +
                (string.IsNullOrWhiteSpace(lastError) ? string.Empty : $", lastError={lastError}");
        }

        private static bool AreAllPatchedTargetsStillActive()
        {
            return PatchedTargets.Count > 0 && CountActiveTargetsNoLock() == PatchedTargets.Count;
        }

        private static int CountActiveTargetsNoLock()
        {
            var active = 0;
            foreach (var target in PatchedTargets)
                try
                {
                    var info = Harmony.GetPatchInfo(target);
                    if (info?.Postfixes.Any(static p => p.owner == HarmonyId) == true)
                        active++;
                }
                catch
                {
                    // Ignore reflection inspection failures during health check.
                }

            return active;
        }

        private static List<Assembly> CollectCandidateCecilAssemblies(Assembly harmonyAssembly)
        {
            var result = new List<Assembly> { harmonyAssembly };
            var seen = new HashSet<Assembly> { harmonyAssembly };

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic || assembly.IsCollectible || !seen.Add(assembly))
                    continue;

                var name = assembly.GetName().Name;
                if (string.Equals(name, "0Harmony", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "MonoMod.Utils", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "Mono.Cecil", StringComparison.OrdinalIgnoreCase))
                    result.Add(assembly);
            }

            return result;
        }

        private static ImporterAccess? GetOrCreateAccess(Assembly candidateAssembly, out string error)
        {
            error = string.Empty;
            if (AccessByAssembly.TryGetValue(candidateAssembly, out var existing))
                return existing;

            var created = ImporterAccess.TryCreate(candidateAssembly, out error);
            AccessByAssembly[candidateAssembly] = created;
            if (created != null)
                AccessByAssembly.TryAdd(created.MethodReferenceAssembly, created);
            return created;
        }

        private static (int Patched, int Failed) TryPatchImporterTargetsForAssembly(
            Harmony harmony,
            ImporterAccess access,
            Assembly candidateAssembly,
            List<string> errors)
        {
            var patched = 0;
            var failed = 0;

            var moduleDefType = ResolveType(candidateAssembly, "Mono.Cecil", "Mono.Cecil.ModuleDefinition");
            PatchOne(
                harmony,
                moduleDefType?.GetMethod(
                    "ImportReference",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    [typeof(MethodBase), access.GenericParameterProviderType],
                    null),
                "Mono.Cecil.ModuleDefinition.ImportReference(MethodBase, IGenericParameterProvider)");

            var mmImporterType = ResolveType(candidateAssembly, "MonoMod.Utils", "MonoMod.Utils.MMReflectionImporter");
            PatchOne(
                harmony,
                mmImporterType?.GetMethod(
                    "ImportReference",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    [typeof(MethodBase), access.GenericParameterProviderType],
                    null),
                "MonoMod.Utils.MMReflectionImporter.ImportReference(MethodBase, IGenericParameterProvider)");

            var genericImportKindType = mmImporterType?.GetNestedType("GenericImportKind", BindingFlags.NonPublic);
            if (mmImporterType != null && genericImportKindType != null)
                PatchOne(
                    harmony,
                    mmImporterType.GetMethod(
                        "_ImportReference",
                        BindingFlags.Instance | BindingFlags.NonPublic,
                        null,
                        [typeof(MethodBase), access.GenericParameterProviderType, genericImportKindType],
                        null),
                    "MonoMod.Utils.MMReflectionImporter._ImportReference(MethodBase, IGenericParameterProvider, GenericImportKind)");

            var defaultImporterType =
                ResolveType(candidateAssembly, "Mono.Cecil", "Mono.Cecil.DefaultReflectionImporter");
            PatchOne(
                harmony,
                defaultImporterType?.GetMethod(
                    "ImportReference",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    [typeof(MethodBase), access.GenericParameterProviderType],
                    null),
                "Mono.Cecil.DefaultReflectionImporter.ImportReference(MethodBase, IGenericParameterProvider)");

            return (patched, failed);

            void PatchOne(Harmony h, MethodBase? method, string displayName)
            {
                patched += TryPatchMethod(h, method, displayName, out var error);
                if (error == null)
                    return;

                failed++;
                errors.Add(error);
            }
        }

        private static int TryPatchMethod(
            Harmony harmony,
            MethodBase? method,
            string displayName,
            out string? error)
        {
            error = null;
            if (method == null)
                return 0;

            try
            {
                if (Harmony.GetPatchInfo(method)?.Postfixes.Any(static p => p.owner == HarmonyId) == true)
                {
                    if (!PatchedTargets.Contains(method))
                        PatchedTargets.Add(method);
                    return 0;
                }

                PatchInliningGuard.Prepare(method);
                harmony.Patch(
                    method,
                    postfix: new(typeof(HarmonyInitSetterCompat), nameof(ImportReferencePostfix)));
                if (!PatchedTargets.Contains(method))
                    PatchedTargets.Add(method);
                return 1;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                var detail = ex.GetBaseException().Message;
                error = $"{displayName}: {detail}";
                RitsuLibFramework.Logger.Warn(
                    $"[HarmonyInitSetterCompat] Could not patch {displayName}: {detail}");
                return 0;
            }
        }

        private static void ImportReferencePostfix(object? __instance, MethodBase? __0, object? __result)
        {
            if (_inPostfix || __result == null || __0 == null)
                return;

            var access = ResolveAccessForResult(__result);
            if (access == null)
                return;

            _inPostfix = true;
            try
            {
                var targetReference = UnwrapMethodReference(access, __result);
                var preserved = false;

                if (__0 is MethodInfo methodInfo)
                {
                    var returnRequired = methodInfo.ReturnParameter.GetRequiredCustomModifiers();
                    var returnOptional = methodInfo.ReturnParameter.GetOptionalCustomModifiers();
                    if (returnRequired.Length > 0 || returnOptional.Length > 0)
                        preserved |= PreserveReturnModifiers(
                            access,
                            __instance,
                            targetReference,
                            returnRequired,
                            returnOptional);
                }

                var reflectionParameters = __0.GetParameters();
                if (reflectionParameters.Length > 0)
                    preserved |= PreserveParameterModifiers(
                        access,
                        __instance,
                        targetReference,
                        reflectionParameters);

                if (preserved)
                    Interlocked.Increment(ref _preservedMethodCount);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                if (Interlocked.Exchange(ref _reportedPostfixFailure, 1) != 0)
                    return;

                var message = ex.GetBaseException().Message;
                RitsuLibFramework.Logger.Warn(
                    $"[HarmonyInitSetterCompat] ImportReference postfix failed; continuing without preserving modifiers for this import: {message}");
                RecordDegradedDiagnostic($"ImportReference postfix failed: {message}");
            }
            finally
            {
                _inPostfix = false;
            }
        }

        private static ImporterAccess? ResolveAccessForResult(object result)
        {
            var asm = result.GetType().Assembly;
            if (_primaryAccess != null && asm == _primaryCecilAssembly)
                return _primaryAccess;

            return AccessByAssembly.GetValueOrDefault(asm, _primaryAccess);
        }

        private static object UnwrapMethodReference(ImporterAccess access, object methodReference)
        {
            return access.MethodSpecificationType.IsInstanceOfType(methodReference) &&
                   access.GetElementMethod(methodReference) is { } elementMethod
                ? elementMethod
                : methodReference;
        }

        private static bool PreserveReturnModifiers(
            ImporterAccess access,
            object? importerOrModule,
            object methodReference,
            IReadOnlyList<Type> requiredModifiers,
            IReadOnlyList<Type> optionalModifiers)
        {
            var methodReturnType = access.GetMethodReturnType(methodReference);
            if (methodReturnType == null)
                return false;

            var returnType = access.GetReturnType(methodReturnType);
            if (returnType == null)
                return false;

            var updatedType = ApplyModifiers(
                access,
                importerOrModule,
                methodReference,
                returnType,
                requiredModifiers,
                optionalModifiers,
                out var changed);
            if (!changed)
                return false;

            access.SetReturnType(methodReturnType, updatedType);
            return true;
        }

        private static bool PreserveParameterModifiers(
            ImporterAccess access,
            object? importerOrModule,
            object methodReference,
            ParameterInfo[] reflectionParameters)
        {
            var anyModifiers = false;
            foreach (var reflectionParameter in reflectionParameters)
                if (reflectionParameter.GetRequiredCustomModifiers().Length > 0 ||
                    reflectionParameter.GetOptionalCustomModifiers().Length > 0)
                {
                    anyModifiers = true;
                    break;
                }

            if (!anyModifiers)
                return false;

            if (access.GetParameters(methodReference) is not IList cecilParameters ||
                cecilParameters.Count != reflectionParameters.Length)
                return false;

            var changedAny = false;
            for (var i = 0; i < reflectionParameters.Length; i++)
            {
                var required = reflectionParameters[i].GetRequiredCustomModifiers();
                var optional = reflectionParameters[i].GetOptionalCustomModifiers();
                if (required.Length == 0 && optional.Length == 0)
                    continue;

                var parameterDefinition = cecilParameters[i];
                if (parameterDefinition == null)
                    continue;

                var parameterType = access.GetParameterType(parameterDefinition);
                if (parameterType == null)
                    continue;

                var updatedType = ApplyModifiers(
                    access,
                    importerOrModule,
                    methodReference,
                    parameterType,
                    required,
                    optional,
                    out var changed);
                if (!changed)
                    continue;

                access.SetParameterType(parameterDefinition, updatedType);
                changedAny = true;
            }

            return changedAny;
        }

        private static object ApplyModifiers(
            ImporterAccess access,
            object? importerOrModule,
            object methodReference,
            object typeReference,
            IReadOnlyList<Type> requiredModifiers,
            IReadOnlyList<Type> optionalModifiers,
            out bool changed)
        {
            changed = false;
            var currentType = typeReference;

            foreach (var modifier in optionalModifiers.Reverse())
                if (!string.IsNullOrWhiteSpace(modifier.FullName) &&
                    !HasModifier(access, currentType, modifier.FullName, false) &&
                    TryImportModifier(access, importerOrModule, methodReference, modifier, out var modifierType))
                {
                    currentType = access.CreateOptionalModifier(modifierType, currentType);
                    changed = true;
                }

            foreach (var modifier in requiredModifiers.Reverse())
                if (!string.IsNullOrWhiteSpace(modifier.FullName) &&
                    !HasModifier(access, currentType, modifier.FullName, true) &&
                    TryImportModifier(access, importerOrModule, methodReference, modifier, out var modifierType))
                {
                    currentType = access.CreateRequiredModifier(modifierType, currentType);
                    changed = true;
                }

            return currentType;
        }

        private static bool TryImportModifier(
            ImporterAccess access,
            object? importerOrModule,
            object methodReference,
            Type modifier,
            out object modifierType)
        {
            modifierType = null!;

            try
            {
                var module = access.GetModule(methodReference) ??
                             TryResolveModuleFromInstance(access, importerOrModule);
                modifierType = module == null ? null! : access.ImportType(module, modifier)!;
                return modifierType != null;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                var key = modifier.FullName ?? modifier.Name;
                if (TryReserveFailedModifierWarning(key))
                    RitsuLibFramework.Logger.Warn(
                        $"[HarmonyInitSetterCompat] Could not import modifier {key}: {ex.Message}");
                return false;
            }
        }

        private static bool TryReserveFailedModifierWarning(string key)
        {
            if (FailedModifierWarnings.ContainsKey(key))
                return false;

            if (Interlocked.Increment(ref _failedModifierWarningCount) > MaxFailedModifierWarnings)
            {
                Interlocked.Decrement(ref _failedModifierWarningCount);
                return false;
            }

            if (FailedModifierWarnings.TryAdd(key, 0))
                return true;

            Interlocked.Decrement(ref _failedModifierWarningCount);
            return false;
        }

        private static object? TryResolveModuleFromInstance(ImporterAccess access, object? importerOrModule)
        {
            if (importerOrModule == null)
                return null;

            if (access.ModuleDefinitionType.IsInstanceOfType(importerOrModule))
                return importerOrModule;

            var type = importerOrModule.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var field = type.GetField("Module", flags) ?? type.GetField("module", flags);
            var value = field?.GetValue(importerOrModule);
            return value != null && access.ModuleDefinitionType.IsInstanceOfType(value) ? value : null;
        }

        private static string DescribeDynamicMethodDefinitionState()
        {
            try
            {
                var harmonyAssembly = typeof(Harmony).Assembly;
                var dmdType = harmonyAssembly.GetType("MonoMod.Utils.DynamicMethodDefinition", false);
                var isDynamicIl = dmdType?.GetProperty("IsDynamicILAvailable",
                    BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
                var switchesType = harmonyAssembly.GetType("MonoMod.Switches", false);
                var tryGetValue = switchesType?.GetMethod("TryGetSwitchValue",
                    BindingFlags.Static | BindingFlags.Public);
                object? dmdSwitch = null;
                object? debugSwitch = null;
                if (tryGetValue != null)
                {
                    var args1 = new object?[] { "DMDType", null };
                    if (tryGetValue.Invoke(null, args1) is true)
                        dmdSwitch = args1[1];
                    var args2 = new object?[] { "DMDDebug", null };
                    if (tryGetValue.Invoke(null, args2) is true)
                        debugSwitch = args2[1];
                }

                return
                    $"DynamicILAvailable={isDynamicIl ?? "unknown"}, DMDType={dmdSwitch ?? "default"}, DMDDebug={debugSwitch ?? "default"}";
            }
            catch
            {
                return "DynamicILAvailable=unknown";
            }
        }

        private static void RecordDegradedDiagnostic(string errorSummary)
        {
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.Medium,
                false,
                "harmony_init_setter_compat_degraded",
                "HarmonyInitSetterCompat",
                "Harmony init-setter compatibility shim degraded",
                $"Init-only setter signature preservation is degraded: {errorSummary}",
                TechnicalDetails: GetDiagnosticSummary()));
        }

        private static bool HasModifier(ImporterAccess access, object type, string modifierFullName, bool required)
        {
            for (var current = type; current != null; current = access.GetElementType(current))
            {
                var currentTypeName = current.GetType().FullName;
                switch (currentTypeName)
                {
                    case "Mono.Cecil.RequiredModifierType"
                        when required && GetModifierFullName(current) == modifierFullName:
                        return true;
                    case "Mono.Cecil.RequiredModifierType":
                        continue;
                    case "Mono.Cecil.OptionalModifierType"
                        when !required && GetModifierFullName(current) == modifierFullName:
                        return true;
                    case "Mono.Cecil.OptionalModifierType":
                        continue;
                    default:
                        return false;
                }
            }

            return false;

            string? GetModifierFullName(object modifierType)
            {
                return access.GetModifierType(modifierType) is { } modifier
                    ? access.GetFullName(modifier)
                    : null;
            }
        }

        private static Type? ResolveType(Assembly fallbackAssembly, string assemblyName, string fullName)
        {
            var type = fallbackAssembly.GetType(fullName, false);
            if (type != null)
                return type;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!string.Equals(assembly.GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase))
                    continue;

                type = assembly.GetType(fullName, false);
                if (type != null)
                    return type;
            }

            type = Type.GetType(fullName + ", " + assemblyName, false);
            if (type != null)
                return type;

            try
            {
                return Assembly.Load(new AssemblyName(assemblyName)).GetType(fullName, false);
            }
            catch
            {
                return null;
            }
        }

        private sealed class ImporterAccess
        {
            private ImporterAccess(
                Assembly methodReferenceAssembly,
                Type moduleDefinitionType,
                Type genericParameterProviderType,
                Type methodSpecificationType,
                Func<object, object?> getMethodReturnType,
                Func<object, object?> getReturnType,
                Action<object, object> setReturnType,
                Func<object, object?> getElementMethod,
                Func<object, object?> getParameters,
                Func<object, object?> getParameterType,
                Action<object, object> setParameterType,
                Func<object, object?> getModule,
                Func<object, Type, object?> importType,
                Func<object, object?> getElementType,
                Func<object, object?> getModifierType,
                Func<object, string?> getFullName,
                Func<object, object, object> createRequiredModifier,
                Func<object, object, object> createOptionalModifier)
            {
                MethodReferenceAssembly = methodReferenceAssembly;
                ModuleDefinitionType = moduleDefinitionType;
                GenericParameterProviderType = genericParameterProviderType;
                MethodSpecificationType = methodSpecificationType;
                GetMethodReturnType = getMethodReturnType;
                GetReturnType = getReturnType;
                SetReturnType = setReturnType;
                GetElementMethod = getElementMethod;
                GetParameters = getParameters;
                GetParameterType = getParameterType;
                SetParameterType = setParameterType;
                GetModule = getModule;
                ImportType = importType;
                GetElementType = getElementType;
                GetModifierType = getModifierType;
                GetFullName = getFullName;
                CreateRequiredModifier = createRequiredModifier;
                CreateOptionalModifier = createOptionalModifier;
            }

            public Assembly MethodReferenceAssembly { get; }
            public Type ModuleDefinitionType { get; }
            public Type GenericParameterProviderType { get; }
            public Type MethodSpecificationType { get; }
            public Func<object, object?> GetMethodReturnType { get; }
            public Func<object, object?> GetReturnType { get; }
            public Action<object, object> SetReturnType { get; }
            public Func<object, object?> GetElementMethod { get; }
            public Func<object, object?> GetParameters { get; }
            public Func<object, object?> GetParameterType { get; }
            public Action<object, object> SetParameterType { get; }
            public Func<object, object?> GetModule { get; }
            public Func<object, Type, object?> ImportType { get; }
            public Func<object, object?> GetElementType { get; }
            public Func<object, object?> GetModifierType { get; }
            public Func<object, string?> GetFullName { get; }
            public Func<object, object, object> CreateRequiredModifier { get; }
            public Func<object, object, object> CreateOptionalModifier { get; }

            public static ImporterAccess? TryCreate(Assembly harmonyAssembly, out string error)
            {
                error = "";

                try
                {
                    var moduleDefinitionType = RequiredType(harmonyAssembly, "Mono.Cecil.ModuleDefinition");
                    var genericParameterProviderType =
                        RequiredType(harmonyAssembly, "Mono.Cecil.IGenericParameterProvider");
                    var methodReferenceType = RequiredType(harmonyAssembly, "Mono.Cecil.MethodReference");
                    var methodSpecificationType = RequiredType(harmonyAssembly, "Mono.Cecil.MethodSpecification");
                    var methodReturnTypeType = RequiredType(harmonyAssembly, "Mono.Cecil.MethodReturnType");
                    var parameterReferenceType = RequiredType(harmonyAssembly, "Mono.Cecil.ParameterReference");
                    var typeReferenceType = RequiredType(harmonyAssembly, "Mono.Cecil.TypeReference");
                    var typeSpecificationType = RequiredType(harmonyAssembly, "Mono.Cecil.TypeSpecification");
                    var requiredModifierType = RequiredType(harmonyAssembly, "Mono.Cecil.RequiredModifierType");
                    var optionalModifierType = RequiredType(harmonyAssembly, "Mono.Cecil.OptionalModifierType");
                    var modifierInterfaceType = RequiredType(harmonyAssembly, "Mono.Cecil.IModifierType");

                    var getMethodReturnType = CompileGetter<object?>(
                        RequiredProperty(methodReferenceType, "MethodReturnType"));
                    var getReturnType = CompileGetter<object?>(RequiredProperty(methodReturnTypeType, "ReturnType"));
                    var setReturnType = CompileSetter(RequiredProperty(methodReturnTypeType, "ReturnType"));
                    var getElementMethod = CompileGetter<object?>(
                        RequiredProperty(methodSpecificationType, "ElementMethod"));
                    var getParameters = CompileGetter<object?>(RequiredProperty(methodReferenceType, "Parameters"));
                    var getParameterType =
                        CompileGetter<object?>(RequiredProperty(parameterReferenceType, "ParameterType"));
                    var setParameterType = CompileSetter(RequiredProperty(parameterReferenceType, "ParameterType"));
                    var getModule = CompileGetter<object?>(RequiredProperty(methodReferenceType, "Module"));
                    var importType = CompileTypeInstanceMethod<object?>(
                        RequiredMethod(
                            moduleDefinitionType,
                            "ImportReference",
                            BindingFlags.Instance | BindingFlags.Public,
                            [typeof(Type)]),
                        moduleDefinitionType,
                        [typeof(Type)]);
                    var getElementType = CompileGetter<object?>(RequiredProperty(typeSpecificationType, "ElementType"));
                    var getModifierType =
                        CompileGetter<object?>(RequiredProperty(modifierInterfaceType, "ModifierType"));
                    var getFullName = CompileGetter<string?>(RequiredProperty(typeReferenceType, "FullName"));
                    var createRequiredModifier =
                        CompileTwoArgConstructor(
                            RequiredConstructor(requiredModifierType, [typeReferenceType, typeReferenceType]),
                            typeReferenceType,
                            typeReferenceType);
                    var createOptionalModifier =
                        CompileTwoArgConstructor(
                            RequiredConstructor(optionalModifierType, [typeReferenceType, typeReferenceType]),
                            typeReferenceType,
                            typeReferenceType);

                    return new(
                        methodReferenceType.Assembly,
                        moduleDefinitionType,
                        genericParameterProviderType,
                        methodSpecificationType,
                        getMethodReturnType,
                        getReturnType,
                        setReturnType,
                        getElementMethod,
                        getParameters,
                        getParameterType,
                        setParameterType,
                        getModule,
                        importType,
                        getElementType,
                        getModifierType,
                        getFullName,
                        createRequiredModifier,
                        createOptionalModifier);
                }
                catch (Exception ex)
                {
                    error = ex.GetBaseException().Message;
                    return null;
                }
            }

            private static Type RequiredType(Assembly assembly, string fullName)
            {
                var assemblyName = fullName.StartsWith("Mono.Cecil.", StringComparison.Ordinal)
                    ? "Mono.Cecil"
                    : assembly.GetName().Name!;
                return ResolveType(assembly, assemblyName, fullName) ??
                       throw new TypeLoadException(
                           $"{fullName} not found in {assembly.GetName().Name} or {assemblyName}.");
            }

            private static PropertyInfo RequiredProperty(Type type, string name)
            {
                return type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ??
                       throw new MissingMemberException(type.FullName, name);
            }

            private static MethodInfo RequiredMethod(
                Type type,
                string name,
                BindingFlags flags,
                Type[] parameters)
            {
                return type.GetMethod(name, flags, null, parameters, null) ??
                       throw new MissingMethodException(type.FullName, name);
            }

            private static ConstructorInfo RequiredConstructor(Type type, Type[] parameters)
            {
                return type.GetConstructor(
                           BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                           null,
                           parameters,
                           null) ??
                       throw new MissingMethodException(type.FullName, ".ctor");
            }

            private static Func<object, TResult> CompileGetter<TResult>(PropertyInfo property)
            {
                var instance = Expression.Parameter(typeof(object), "instance");
                var body = Expression.Convert(
                    Expression.Property(Expression.Convert(instance, property.DeclaringType!), property),
                    typeof(TResult));
                return Expression.Lambda<Func<object, TResult>>(body, instance).Compile();
            }

            private static Action<object, object> CompileSetter(PropertyInfo property)
            {
                var instance = Expression.Parameter(typeof(object), "instance");
                var value = Expression.Parameter(typeof(object), "value");
                var body = Expression.Assign(
                    Expression.Property(Expression.Convert(instance, property.DeclaringType!), property),
                    Expression.Convert(value, property.PropertyType));
                return Expression.Lambda<Action<object, object>>(body, instance, value).Compile();
            }

            private static Func<object, object, object> CompileTwoArgConstructor(
                ConstructorInfo constructor,
                Type firstParameterType,
                Type secondParameterType)
            {
                var first = Expression.Parameter(typeof(object), "first");
                var second = Expression.Parameter(typeof(object), "second");
                var body = Expression.Convert(
                    Expression.New(
                        constructor,
                        Expression.Convert(first, firstParameterType),
                        Expression.Convert(second, secondParameterType)),
                    typeof(object));
                return Expression.Lambda<Func<object, object, object>>(body, first, second).Compile();
            }

            private static Func<object, Type, object?> CompileTypeInstanceMethod<TResult>(
                MethodInfo method,
                Type instanceType,
                Type[] parameterTypes)
            {
                var instance = Expression.Parameter(typeof(object), "instance");
                var type = Expression.Parameter(typeof(Type), "type");
                var arguments = parameterTypes.Select<Type, Expression>(parameterType =>
                    parameterType == typeof(Type)
                        ? Expression.Convert(type, parameterType)
                        : Expression.Constant(null, parameterType));
                var body = Expression.Convert(
                    Expression.Call(Expression.Convert(instance, instanceType), method, arguments),
                    typeof(TResult));
                return Expression.Lambda<Func<object, Type, object?>>(body, instance, type).Compile();
            }
        }
    }
}
