using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using STS2RitsuLib.CardPiles;
using STS2RitsuLib.CardTags;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Content;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Keywords;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Relics;
using STS2RitsuLib.Timeline;
using STS2RitsuLib.Unlocks;
#if STS2_AT_LEAST_0_113_0
using MegaCrit.Sts2.Core.Entities.Save;
#endif

namespace STS2RitsuLib.Lifecycle.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Publishes <see cref="EssentialInitializationStartingEvent" /> and
    ///         <see cref="DeferredInitializationStartingEvent" /> and their completed events around base-game one-time
    ///         initialization.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在原版游戏的一次性初始化前后发布 <see cref="EssentialInitializationStartingEvent" /> 与
    ///         <see cref="DeferredInitializationStartingEvent" /> 及其完成事件。
    ///     </para>
    /// </summary>
    internal class CoreInitializationLifecyclePatch : IPatchMethod
    {
        private static volatile bool _essentialCompleted;

        internal static bool IsEssentialCompleted => _essentialCompleted;

        public static string PatchId => "core_initialization_lifecycle";

        public static string Description =>
            "Publish framework lifecycle events around essential and deferred initialization";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(OneTimeInitialization), nameof(OneTimeInitialization.ExecuteEssential)),
                new(typeof(OneTimeInitialization), nameof(OneTimeInitialization.ExecuteDeferred)),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(MethodBase __originalMethod)
        {
            switch (__originalMethod.Name)
            {
                case nameof(OneTimeInitialization.ExecuteEssential):
                    ModsLoadedLifecycleCoordinator.EnsurePublished();
                    RitsuLibFramework.PublishLifecycleEvent(
                        new EssentialInitializationStartingEvent(DateTimeOffset.UtcNow),
                        nameof(EssentialInitializationStartingEvent)
                    );
                    break;
                case nameof(OneTimeInitialization.ExecuteDeferred):
                    RitsuLibFramework.PublishLifecycleEvent(
                        new DeferredInitializationStartingEvent(DateTimeOffset.UtcNow),
                        nameof(DeferredInitializationStartingEvent)
                    );
                    break;
            }
        }

        public static void Postfix(MethodBase __originalMethod)
        {
            switch (__originalMethod.Name)
            {
                case nameof(OneTimeInitialization.ExecuteEssential):
                    _essentialCompleted = true;
                    RitsuLibFramework.PublishLifecycleEvent(
                        new EssentialInitializationCompletedEvent(DateTimeOffset.UtcNow),
                        nameof(EssentialInitializationCompletedEvent)
                    );
                    break;
                case nameof(OneTimeInitialization.ExecuteDeferred):
                    RitsuLibFramework.PublishLifecycleEvent(
                        new DeferredInitializationCompletedEvent(DateTimeOffset.UtcNow),
                        nameof(DeferredInitializationCompletedEvent)
                    );
                    break;
            }
        }
    }

    internal static class ModsLoadedLifecycleCoordinator
    {
        private static int _published;
        private static int _dispatchCompleted;

        internal static bool IsDispatchCompleted => Volatile.Read(ref _dispatchCompleted) != 0;

        internal static void EnsurePublished()
        {
            if (ModManager.State != ModManagerState.Initialized)
                return;

            if (Interlocked.Exchange(ref _published, 1) != 0)
                return;

            try
            {
                var mods = ModManager.Mods;
                var loadedCount = mods.Count(static mod => mod.state == ModLoadState.Loaded);
                RitsuLibFramework.PublishLifecycleEvent(
                    new ModsLoadedEvent(loadedCount, mods.Count, DateTimeOffset.UtcNow),
                    nameof(ModsLoadedEvent));
            }
            finally
            {
                Volatile.Write(ref _dispatchCompleted, 1);
            }
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Publishes <see cref="ModsLoadedEvent" /> once <see cref="ModManager" /> finishes initializing all mods.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <see cref="ModManager" /> 完成所有模组加载后发布 <see cref="ModsLoadedEvent" />。
    ///     </para>
    /// </summary>
    internal sealed class ModsLoadedLifecyclePatch : IPatchMethod
    {
        public static string PatchId => "mods_loaded_lifecycle";
        public static string Description => "Publish lifecycle event once all mods finish loading";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(ModManager), nameof(ModManager.IsRunningModded))];
        }

        public static void Postfix()
        {
            ModsLoadedLifecycleCoordinator.EnsurePublished();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Hooks <see cref="ModelDb" /> and related initialization to freeze registries, inject models, and publish
    ///         model lifecycle events.
    ///     </para>
    ///     <para xml:lang="zh-CN">挂接 <see cref="ModelDb" /> 及相关初始化过程，以冻结注册表、注入模型并发布模型生命周期事件。</para>
    /// </summary>
    internal class ModelRegistryLifecyclePatch : IPatchMethod
    {
        public static string PatchId => "model_registry_lifecycle";
        public static string Description => "Publish lifecycle events around ModelDb initialization phases";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(ModelDb), nameof(ModelDb.Init)),
                new(typeof(ModelIdSerializationCache), nameof(ModelIdSerializationCache.Init)),
                new(typeof(ModelDb), nameof(ModelDb.InitIds)),
                new(typeof(ModelDb), nameof(ModelDb.Preload)),
            ];
        }

        public static void Prefix(MethodBase __originalMethod)
        {
            switch (__originalMethod.DeclaringType, __originalMethod.Name)
            {
                case ({ } declaringType, nameof(ModelDb.Init)) when declaringType == typeof(ModelDb):
                    ModContentRegistry.FreezeRegistrations(nameof(ModelDb.Init));
                    ModKeywordRegistry.FreezeRegistrations(nameof(ModelDb.Init));
                    ModCardTagRegistry.FreezeRegistrations(nameof(ModelDb.Init));
                    ModCardPileRegistry.FreezeRegistrations(nameof(ModelDb.Init));
                    ModTimelineRegistry.FreezeRegistrations(nameof(ModelDb.Init));
                    ModEpochGatedContentRegistry.FreezeRegistrations(nameof(ModelDb.Init));
                    ModUnlockRegistry.FreezeRegistrations(nameof(ModelDb.Init));
                    RitsuLibStartupAudit.Measure("modelDb.validateCollisions",
                        RegistrationConflictDetector.ValidateAndLogModelIdCollisions);
                    ReflectionHelperModTypeCache.Refresh("ModelDb.Init");
                    RitsuLibStartupAudit.Measure("modelDb.injectDynamicModels",
                        ModContentRegistry.InjectDynamicRegisteredModels);
                    RitsuLibFramework.PublishLifecycleEvent(
                        new ModelRegistryInitializingEvent(DateTimeOffset.UtcNow),
                        nameof(ModelRegistryInitializingEvent)
                    );
                    break;
                case ({ } declaringType, nameof(ModelIdSerializationCache.Init))
                    when declaringType == typeof(ModelIdSerializationCache):
                    ReflectionHelperModTypeCache.Refresh("ModelIdSerializationCache.Init");
                    break;
                case ({ } declaringType, nameof(ModelDb.InitIds)) when declaringType == typeof(ModelDb):
                    RitsuLibFramework.PublishLifecycleEvent(
                        new ModelIdsInitializingEvent(DateTimeOffset.UtcNow),
                        nameof(ModelIdsInitializingEvent)
                    );
                    break;
                case ({ } declaringType, nameof(ModelDb.Preload)) when declaringType == typeof(ModelDb):
                    RitsuLibFramework.PublishLifecycleEvent(
                        new ModelPreloadingStartingEvent(DateTimeOffset.UtcNow),
                        nameof(ModelPreloadingStartingEvent)
                    );
                    break;
            }
        }

        public static void Postfix(MethodBase __originalMethod)
        {
            switch (__originalMethod.Name)
            {
                case nameof(ModelDb.Init):
                    ValidateFrozenRegistrations(nameof(ModelDb.Init));
                    RitsuLibStartupAudit.Measure("modelDb.warmResolvedCaches",
                        ModContentRegistry.WarmResolvedModelCaches);
                    RitsuLibFramework.PublishLifecycleEvent(
                        new ModelRegistryInitializedEvent(ModelDb.AllAbstractModelSubtypes.Length,
                            DateTimeOffset.UtcNow),
                        nameof(ModelRegistryInitializedEvent)
                    );
                    break;
                case nameof(ModelDb.InitIds):
                    RitsuLibFramework.PublishLifecycleEvent(
                        new ModelIdsInitializedEvent(DateTimeOffset.UtcNow),
                        nameof(ModelIdsInitializedEvent)
                    );
                    break;
                case nameof(ModelDb.Preload):
                    RitsuLibFramework.PublishLifecycleEvent(
                        new ModelPreloadingCompletedEvent(DateTimeOffset.UtcNow),
                        nameof(ModelPreloadingCompletedEvent)
                    );
                    break;
            }
        }

        private static void ValidateFrozenRegistrations(string reason)
        {
            RegistrationFreezeDiagnostics.WarnRecordedFailures(reason);
            ModContentRegistry.ValidateFrozenModelReferences();
            ModEpochGatedContentRegistry.ValidateFrozenModelReferences();
            ModUnlockRegistry.ValidateFrozenModelReferences();
            OrobasAncientUpgradeRegistry.ValidateFrozenRegistrations();
            DustyTomeCardRegistry.ValidateFrozenRegistrations();
            TrashHeapContentRegistry.ValidateFrozenRegistrations();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Checks the base-game mod-type cache after mods load, before other mods such as BaseLib consume
    ///         <see cref="ReflectionHelper.ModTypes" />. Subsequent checks retain it while static assemblies are unchanged.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在模组加载后、BaseLib 等其他模组使用 <see cref="ReflectionHelper.ModTypes" /> 前检查原版类型缓存。
    ///         后续检查会在静态程序集未变化时保留缓存。
    ///     </para>
    /// </summary>
    internal sealed class ReflectionHelperModTypeCachePostModLoadPatch : IPatchMethod
    {
        public static string PatchId => "reflection_helper_mod_type_cache_post_mod_load_refresh";

        public static string Description =>
            "Refresh ReflectionHelper.ModTypes before post-mod-load initialization consumes it";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(LocManager), nameof(LocManager.Initialize))];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            ReflectionHelperModTypeCache.Refresh("LocManager.Initialize", true);
        }
    }

    internal static class ReflectionHelperModTypeCache
    {
        private static readonly FieldInfo? ModTypesField =
            typeof(ReflectionHelper).GetField("_modTypes", BindingFlags.Static | BindingFlags.NonPublic);

        private static readonly FieldInfo? ModelTypesField =
            typeof(ModelDb).GetField("_allAbstractModelSubtypes", BindingFlags.Static | BindingFlags.NonPublic);

        private static readonly Lock Gate = new();
        private static Assembly[]? _assemblies;

        public static void Refresh(string phase, bool warnIfCached = false)
        {
            if (ModTypesField is null)
                return;

            var assemblies = Sts2ModManagerCompat.EnumerateLoadedModsWithAssembly()
                .SelectMany(Sts2ModManagerCompat.GetAssemblies)
                .Distinct()
                .ToArray();
            lock (Gate)
            {
                if (_assemblies != null && _assemblies.AsSpan().SequenceEqual(assemblies) &&
                    !assemblies.Any(static assembly => assembly.IsDynamic))
                    return;
                _assemblies = assemblies;
                ModelTypesField?.SetValue(null, null);
                if (ModTypesField.GetValue(null) is not Type[] cachedTypes)
                    return;
                if (warnIfCached)
                    RitsuLibFramework.Logger.Debug(
                        $"[ModelDb] Refreshing the mod-type snapshot before {phase} ({cachedTypes.Length} cached types).");
                ModTypesField.SetValue(null, null);
            }
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Publishes <see cref="GameTreeEnteredEvent" /> for the active <see cref="NGame" /> instance.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为当前活动的 <see cref="NGame" /> 实例发布 <see cref="GameTreeEnteredEvent" />。
    ///     </para>
    /// </summary>
    internal class GameNodeLifecyclePatch : IPatchMethod
    {
        private static readonly ConditionalWeakTable<NGame, StrongBox<int>> PublishedTreeEntered = [];

        public static string PatchId => "game_node_lifecycle";
        public static string Description => "Publish lifecycle event when NGame enters the tree";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NGame), nameof(NGame._EnterTree)),
            ];
        }

        public static void Postfix(NGame __instance)
        {
            if (!ReferenceEquals(__instance, NGame.Instance))
                return;

            PublishTreeEnteredOnce(__instance);
        }

        internal static void ReconcileTreeEntered(NGame? game)
        {
            if (game == null || !GodotObject.IsInstanceValid(game) || !ReferenceEquals(game, NGame.Instance) ||
                !game.IsInsideTree())
                return;

            PublishTreeEnteredOnce(game);
        }

        private static void PublishTreeEnteredOnce(NGame game)
        {
            var gate = PublishedTreeEntered.GetOrCreateValue(game);
            if (Interlocked.Exchange(ref gate.Value, 1) != 0)
                return;

            RitsuLibFramework.PublishLifecycleEvent(
                new GameTreeEnteredEvent(game, DateTimeOffset.UtcNow),
                nameof(GameTreeEnteredEvent)
            );
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Publishes <see cref="GameReadyEvent" /> at a consistent pre-main-menu readiness point after essential
    ///         initialization, <see cref="NGame" /> node readiness, and profile preferences initialization have completed.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在核心初始化、<see cref="NGame" /> 节点就绪以及配置档偏好初始化完成后，于一致的主菜单前时机发布 <see cref="GameReadyEvent" />。
    ///     </para>
    /// </summary>
    internal sealed class GameReadyLifecyclePatch : IPatchMethod
    {
        private static readonly ConditionalWeakTable<NGame, StrongBox<int>> PublishedGameReady = [];

        public static string PatchId => "game_ready_lifecycle";

        public static string Description =>
            "Publish GameReadyEvent once game startup reaches the pre-main-menu ready point";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(SaveManager), nameof(SaveManager.InitPrefsData)),
                new(typeof(NGame), "LaunchMainMenu", [typeof(bool)]),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(MethodBase __originalMethod)
        {
            if (__originalMethod.Name == "LaunchMainMenu")
                EnsurePublishedIfReady();
        }

        public static void Postfix(MethodBase __originalMethod)
        {
            if (__originalMethod.Name == nameof(SaveManager.InitPrefsData))
                EnsurePublishedIfReady();
        }

        internal static void EnsurePublishedIfReady()
        {
            if (!CoreInitializationLifecyclePatch.IsEssentialCompleted)
                return;

            var game = NGame.Instance;
            if (game == null || !GodotObject.IsInstanceValid(game) || !game.IsInsideTree() || !game.IsNodeReady())
                return;

            var gate = PublishedGameReady.GetOrCreateValue(game);
            if (Interlocked.Exchange(ref gate.Value, 1) != 0)
                return;

            RitsuLibFramework.PublishLifecycleEvent(
                new GameReadyEvent(game, DateTimeOffset.UtcNow),
                nameof(GameReadyEvent));
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Publishes <see cref="RunStartedEvent" /> and <see cref="RunLoadedEvent" /> for
    ///         <see cref="RunManager" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="RunManager" /> 发布 <see cref="RunStartedEvent" /> 和
    ///         <see cref="RunLoadedEvent" />。
    ///     </para>
    /// </summary>
    internal class RunLifecyclePatch : IPatchMethod
    {
        public static string PatchId => "run_lifecycle";
        public static string Description => "Publish lifecycle events for run creation and loading";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(RunManager), "InitializeNewRun"),
                new(typeof(RunManager), "InitializeSavedRun", [typeof(SerializableRun)]),
            ];
        }

        public static void Postfix(
            MethodBase __originalMethod,
            RunManager __instance)
        {
            var state = __instance.State;
            var isMultiplayer = __instance.NetService?.Type.IsMultiplayer() == true;
            var isDaily = __instance.DailyTime.HasValue;

            switch (__originalMethod.Name)
            {
                case "InitializeNewRun" when state != null:
                    RitsuLibFramework.PublishLifecycleEvent(
                        new RunStartedEvent(state, isMultiplayer, isDaily, DateTimeOffset.UtcNow),
                        nameof(RunStartedEvent)
                    );
                    break;
                case "InitializeSavedRun" when state != null:
                    RitsuLibFramework.PublishLifecycleEvent(
                        new RunLoadedEvent(state, isMultiplayer, isDaily, DateTimeOffset.UtcNow),
                        nameof(RunLoadedEvent)
                    );
                    break;
            }
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Publishes <see cref="RunCleaningUpEvent" /> when <see cref="RunManager.CleanUp" /> begins tearing down an
    ///         active run.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当 <see cref="RunManager.CleanUp" /> 开始清理当前单局时发布 <see cref="RunCleaningUpEvent" />。
    ///     </para>
    /// </summary>
    internal sealed class RunCleaningUpLifecyclePatch : IPatchMethod
    {
        public static string PatchId => "run_cleaning_up_lifecycle";
        public static string Description => "Publish lifecycle event when RunManager begins cleaning up a run";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(RunManager), nameof(RunManager.CleanUp), [typeof(bool)]),
            ];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(RunManager __instance, bool graceful)
        {
            if (__instance.State is not { } state || __instance.IsCleaningUp)
                return;

            RitsuLibFramework.PublishLifecycleEvent(
                new RunCleaningUpEvent(__instance, state, graceful, DateTimeOffset.UtcNow),
                nameof(RunCleaningUpEvent));
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Publishes <see cref="RunEndedEvent" /> and forwards the end of the run to
    ///         <see cref="ModUnlockRegistry" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">发布 <see cref="RunEndedEvent" />，并将一局游戏结束转发给 <see cref="ModUnlockRegistry" />。</para>
    /// </summary>
    internal class RunEndedLifecyclePatch : IPatchMethod
    {
#if !STS2_AT_LEAST_0_113_0
        private static readonly FieldInfo? RunHistoryWasUploadedField =
            typeof(RunManager).GetField("_runHistoryWasUploaded", BindingFlags.Instance | BindingFlags.NonPublic);
#endif

        public static string PatchId => "run_ended_lifecycle";
        public static string Description => "Publish lifecycle events when a run ends";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(RunManager), nameof(RunManager.OnEnded), [typeof(bool)]),
            ];
        }

        public static void Prefix(RunManager __instance, out bool __state)
        {
#if STS2_AT_LEAST_0_113_0
            __state = __instance.HasRunEnded;
#else
            __state = RunHistoryWasUploadedField?.GetValue(__instance) is true;
#endif
        }

#if STS2_AT_LEAST_0_113_0
        public static void Postfix(RunManager __instance, bool isVictory, PostRunProgressUpdateResult __result,
            bool __state)
#else
        public static void Postfix(RunManager __instance, bool isVictory, SerializableRun __result, bool __state)
#endif
        {
            if (__state)
                return;

#if STS2_AT_LEAST_0_113_0
            var run = __result.run;
            if (run == null)
                return;
            PublishRunEnded(__instance, run, isVictory);
#else
            PublishRunEnded(__instance, __result, isVictory);
#endif
        }

        private static void PublishRunEnded(RunManager runManager, SerializableRun run, bool isVictory)
        {
            ModUnlockRegistry.ProcessRunEnded(runManager, run, isVictory, runManager.IsAbandoned);
            RitsuLibFramework.PublishLifecycleEvent(
                new RunEndedEvent(run, isVictory, runManager.IsAbandoned, DateTimeOffset.UtcNow),
                nameof(RunEndedEvent)
            );
        }
    }
}
