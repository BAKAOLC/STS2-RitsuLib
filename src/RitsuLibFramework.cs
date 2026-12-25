using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using STS2RitsuLib.CardPiles;
using STS2RitsuLib.Cards;
using STS2RitsuLib.Cards.FreePlay;
using STS2RitsuLib.Cards.Transforms;
using STS2RitsuLib.CardTags;
using STS2RitsuLib.Combat.CardTargeting;
using STS2RitsuLib.Combat.HandSize;
using STS2RitsuLib.Combat.Healing;
using STS2RitsuLib.Combat.HealthBars;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Content;
using STS2RitsuLib.Data;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Diagnostics.CardExport;
using STS2RitsuLib.Diagnostics.CompendiumExport;
using STS2RitsuLib.Diagnostics.Logging;
using STS2RitsuLib.Diagnostics.Ui;
using STS2RitsuLib.Graphics;
using STS2RitsuLib.Interop;
using STS2RitsuLib.Keywords;
using STS2RitsuLib.Lifecycle.Patches;
using STS2RitsuLib.Localization;
using STS2RitsuLib.Localization.SmartFormat;
using STS2RitsuLib.Models;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Models.Capabilities.Patches;
using STS2RitsuLib.Networking.Checksums;
using STS2RitsuLib.Networking.MessageExtensions;
using STS2RitsuLib.Patching.Compat;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Inlining;
using STS2RitsuLib.Platform;
using STS2RitsuLib.Platform.Steam;
using STS2RitsuLib.RunData;
using STS2RitsuLib.RunData.Patches;
using STS2RitsuLib.RuntimeInput;
using STS2RitsuLib.Scaffolding.Ancients.Options;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Godot;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;
using STS2RitsuLib.Search;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Settings.Patches;
using STS2RitsuLib.Telemetry;
using STS2RitsuLib.Telemetry.Diagnostics;
using STS2RitsuLib.Timeline;
using STS2RitsuLib.TopBar;
using STS2RitsuLib.Ui.Overlay;
using STS2RitsuLib.Ui.Toast;
using STS2RitsuLib.Unlocks;
using STS2RitsuLib.Updates;
using STS2RitsuLib.Utils;
using STS2RitsuLib.Utils.Persistence;
using Logger = MegaCrit.Sts2.Core.Logging.Logger;

namespace STS2RitsuLib
{
    internal enum FrameworkExecutionState
    {
        Initializing = 0,
        Active = 1,
        Failed = 2,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides shared runtime bootstrap and public integration entry points for RitsuLib and the mods that use it.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 RitsuLib 及其使用的模组提供共享的运行时启动和公共集成入口。
    ///     </para>
    /// </summary>
    [ModInitializer(nameof(Initialize))]
    public static partial class RitsuLibFramework
    {
        private static readonly Lock SyncRoot = new();
        private static readonly Dictionary<FrameworkPatcherArea, ModPatcher> FrameworkPatchersByArea = [];
        private static bool _initializing;
        private static bool _frameworkPatchesApplied;
        private static bool _frameworkInteropBootstrapRegistered;
        private static bool _initializationFailed;
        private static int _executionState = (int)FrameworkExecutionState.Initializing;
        private static int _modFailureReporterRegistered;

        private static bool _profileServicesInitialized;
        private static bool _profileServicesInitializing;
        private static ILifecycleObserver[] _lifecycleObservers = [];
        private static readonly ConcurrentDictionary<Type, object> LifecycleTopics = new();
        private static readonly Dictionary<Type, ReplayableLifecycleEntry> ReplayableLifecycleEvents = [];
        private static long _nextReplaySequence;
        private static readonly HashSet<string> RegisteredScriptAssemblies = [];
        private static readonly HashSet<string> RegisteringScriptAssemblies = [];

        private static readonly Lock DeferredContentPackSync = new();
        private static readonly List<DeferredContentPackRegistration> DeferredContentPackRegistrations = [];
        private static bool _deferredContentPacksFlushed;

        static RitsuLibFramework()
        {
            RitsuModuleRuntime.Attach(RitsuLibModuleHost.Instance);
            RitsuSettingsRuntime.Attach(RitsuLibModuleHost.Instance);
            RitsuToastService.AttachSettingsProvider(RitsuLibSettingsStore.GetToastSettings);
            Logger = CreateLogger(Const.ModId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the framework logger.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取框架的日志记录器。
        ///     </para>
        /// </summary>
        public static Logger Logger { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether required framework patches completed successfully and initialization progressed to runtime
        ///         services.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取必需的框架补丁是否已成功完成且初始化是否已进入运行时服务阶段。
        ///     </para>
        /// </summary>
        public static bool IsInitialized { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether framework initialization finished without an exception after required patches succeeded.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取必需补丁成功后，框架初始化是否在未发生异常的情况下完成。
        ///     </para>
        /// </summary>
        public static bool IsActive { get; private set; }

        internal static Exception? InitializationFailure { get; private set; }

        internal static FrameworkExecutionState ExecutionState =>
            (FrameworkExecutionState)Volatile.Read(ref _executionState);

        internal static bool IsExecutionHalted => ExecutionState == FrameworkExecutionState.Failed;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether at least one mod has registered a settings page through <see cref="RegisterModSettings" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取是否至少有一个模组通过 <see cref="RegisterModSettings" /> 注册了设置页。
        ///     </para>
        /// </summary>
        public static bool HasRegisteredModSettings => ModSettingsRegistry.HasPages;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Subscribes an observer to framework lifecycle events, optionally replaying the current replayable state.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         订阅框架生命周期事件观察者，并可选择回放当前可回放状态。
        ///     </para>
        /// </summary>
        /// <param name="observer">
        ///     <para xml:lang="en">
        ///         Observer that receives lifecycle notifications via <see cref="ILifecycleObserver.OnEvent" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="ILifecycleObserver.OnEvent" /> 接收生命周期通知的观察者。
        ///     </para>
        /// </param>
        /// <param name="replayCurrentState">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, dispatches replayable events that already occurred.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，派发已经发生过的可回放事件。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A subscription handle whose disposal unsubscribes <paramref name="observer" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         订阅句柄；释放后将取消 <paramref name="observer" /> 的订阅。
        ///     </para>
        /// </returns>
        public static IDisposable SubscribeLifecycle(ILifecycleObserver observer, bool replayCurrentState = true)
        {
            ArgumentNullException.ThrowIfNull(observer);

            IFrameworkLifecycleEvent[] lifecycleSnapshot;
            FrameworkLifecycleSubscription subscription;
            ReplayBufferedObserver? bufferedObserver = null;
            var registeredObserver = observer;

            lock (SyncRoot)
            {
                lifecycleSnapshot = replayCurrentState
                    ?
                    [
                        .. ReplayableLifecycleEvents.Values
                            .OrderBy(static entry => entry.Sequence)
                            .Select(static entry => entry.Event),
                    ]
                    : [];

                if (lifecycleSnapshot.Length > 0)
                {
                    bufferedObserver = new(observer);
                    registeredObserver = bufferedObserver;
                }

                _lifecycleObservers = AppendItem(_lifecycleObservers, registeredObserver);
                subscription = new(() =>
                {
                    lock (SyncRoot)
                    {
                        _lifecycleObservers = RemoveItem(_lifecycleObservers, registeredObserver);
                    }
                });
                bufferedObserver?.BindSubscription(subscription);
            }

            bufferedObserver?.ReplayAndDrain(lifecycleSnapshot);

            return subscription;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Subscribes a typed callback for a specific <typeparamref name="TEvent" /> lifecycle event.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为特定 <typeparamref name="TEvent" /> 生命周期事件订阅类型化回调。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEvent">
        ///     <para xml:lang="en">
        ///         Concrete lifecycle event type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         具体的生命周期事件类型。
        ///     </para>
        /// </typeparam>
        /// <param name="handler">
        ///     <para xml:lang="en">
        ///         Callback invoked for each matching event.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每次匹配事件到达时调用的回调。
        ///     </para>
        /// </param>
        /// <param name="replayCurrentState">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, invokes <paramref name="handler" /> with the last replayable event if
        ///         present.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，若存在最近一次可回放事件，则先用该事件调用 <paramref name="handler" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A subscription handle whose disposal unsubscribes <paramref name="handler" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         订阅句柄；释放后将取消 <paramref name="handler" /> 的订阅。
        ///     </para>
        /// </returns>
        public static IDisposable SubscribeLifecycle<TEvent>(Action<TEvent> handler, bool replayCurrentState = true)
            where TEvent : IFrameworkLifecycleEvent
        {
            ArgumentNullException.ThrowIfNull(handler);

            if (!LifecycleEventTypeCache<TEvent>.SupportsTypedDispatch)
                return SubscribeLifecycle(new DelegateLifecycleObserver<TEvent>(handler), replayCurrentState);

            IFrameworkLifecycleEvent? replayEvent = null;
            var topic = GetLifecycleTopic<TEvent>();
            FrameworkLifecycleSubscription subscription;
            ReplayBufferedHandler<TEvent>? bufferedHandler = null;
            var registeredHandler = handler;

            lock (SyncRoot)
            {
                if (replayCurrentState &&
                    ReplayableLifecycleEvents.TryGetValue(LifecycleEventTypeCache<TEvent>.EventType,
                        out var replayEntry))
                    replayEvent = replayEntry.Event;

                if (replayEvent is TEvent)
                {
                    bufferedHandler = new(handler);
                    registeredHandler = bufferedHandler.OnLiveEvent;
                }

                topic.Add(registeredHandler);
                subscription = new(() =>
                {
                    lock (SyncRoot)
                    {
                        topic.Remove(registeredHandler);
                    }
                });
                bufferedHandler?.BindSubscription(subscription);
            }

            if (bufferedHandler != null && replayEvent is TEvent typedReplayEvent)
                bufferedHandler.ReplayAndDrain(typedReplayEvent);

            return subscription;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Subscribes a typed callback for a specific <typeparamref name="TEvent" />, passing the same
        ///         <see cref="IDisposable" /> subscription instance on every invocation (including synchronous replay).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为特定 <typeparamref name="TEvent" /> 订阅类型化回调，并在每次调用时传入同一个
        ///         <see cref="IDisposable" /> 订阅实例（包括同步回放）。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEvent">
        ///     <para xml:lang="en">
        ///         Concrete lifecycle event type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         具体的生命周期事件类型。
        ///     </para>
        /// </typeparam>
        /// <param name="handler">
        ///     <para xml:lang="en">
        ///         Callback invoked for each matching event. The <see cref="IDisposable" /> argument is the subscription;
        ///         disposing it unsubscribes the handler.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每次匹配事件到达时调用的回调；<see cref="IDisposable" /> 参数即该订阅本身，释放它会取消订阅。
        ///     </para>
        /// </param>
        /// <param name="replayCurrentState">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, invokes <paramref name="handler" /> with the last replayable event if
        ///         present.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，若存在最近一次可回放事件，则先用该事件调用 <paramref name="handler" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A subscription handle whose disposal unsubscribes <paramref name="handler" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         订阅句柄；释放后将取消 <paramref name="handler" /> 的订阅。
        ///     </para>
        /// </returns>
        public static IDisposable SubscribeLifecycle<TEvent>(
            Action<TEvent, IDisposable> handler,
            bool replayCurrentState = true
        )
            where TEvent : IFrameworkLifecycleEvent
        {
            ArgumentNullException.ThrowIfNull(handler);

            if (!LifecycleEventTypeCache<TEvent>.SupportsTypedDispatch)
            {
                var holder = new LifecycleSubscriptionHolder();
                var observer = new DelegateLifecycleObserverWithSubscription<TEvent>(handler, holder);
                IFrameworkLifecycleEvent[] lifecycleSnapshot;
                ReplayBufferedObserver? bufferedObserver = null;
                ILifecycleObserver registeredObserver = observer;

                lock (SyncRoot)
                {
                    lifecycleSnapshot = replayCurrentState
                        ?
                        [
                            .. ReplayableLifecycleEvents.Values
                                .OrderBy(static entry => entry.Sequence)
                                .Select(static entry => entry.Event),
                        ]
                        : [];

                    if (lifecycleSnapshot.Length > 0)
                    {
                        bufferedObserver = new(observer);
                        registeredObserver = bufferedObserver;
                    }

                    _lifecycleObservers = AppendItem(_lifecycleObservers, registeredObserver);
                    var observerSubscription = new FrameworkLifecycleSubscription(() =>
                    {
                        lock (SyncRoot)
                        {
                            _lifecycleObservers = RemoveItem(_lifecycleObservers, registeredObserver);
                        }
                    });
                    holder.Subscription = observerSubscription;
                    bufferedObserver?.BindSubscription(observerSubscription);
                }

                bufferedObserver?.ReplayAndDrain(lifecycleSnapshot);

                return holder.Subscription;
            }

            IFrameworkLifecycleEvent? replayEvent = null;
            var topic = GetLifecycleTopic<TEvent>();
            FrameworkLifecycleSubscription? subscription = null;
            ReplayBufferedHandler<TEvent>? bufferedHandler = null;
            var registeredHandler = Wrapped;

            lock (SyncRoot)
            {
                if (replayCurrentState &&
                    ReplayableLifecycleEvents.TryGetValue(LifecycleEventTypeCache<TEvent>.EventType,
                        out var replayEntry))
                    replayEvent = replayEntry.Event;

                if (replayEvent is TEvent)
                {
                    bufferedHandler = new(Wrapped);
                    registeredHandler = bufferedHandler.OnLiveEvent;
                }

                subscription = new(() =>
                {
                    lock (SyncRoot)
                    {
                        topic.Remove(registeredHandler);
                    }
                });

                topic.Add(registeredHandler);
                bufferedHandler?.BindSubscription(subscription);
            }

            if (bufferedHandler != null && replayEvent is TEvent typedReplayEvent)
                bufferedHandler.ReplayAndDrain(typedReplayEvent);

            return subscription;

            void Wrapped(TEvent evt)
            {
                try
                {
                    // The subscription is assigned before Wrapped can be published or invoked.
                    // ReSharper disable once AccessToModifiedClosure
                    handler(evt, subscription!);
                }
                catch (Exception ex)
                {
                    Logger.Warn(
                        $"[Lifecycle] Observer callback failed in {LifecycleEventTypeCache<TEvent>.EventName}: {ex.Message}"
                    );
                    DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(
                        ex,
                        "ritsulib_lifecycle_subscription");
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Initializes shared framework services, registers and applies required patches, and publishes lifecycle events.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         初始化共享框架服务，注册并应用必需补丁，然后发布生命周期事件。
        ///     </para>
        /// </summary>
        public static void Initialize()
        {
            lock (SyncRoot)
            {
                if (IsInitialized)
                {
                    Logger.Debug("Framework already initialized, skipping duplicate initialization.");
                    return;
                }

                if (_initializing)
                {
                    Logger.Debug("Framework initialization already in progress, skipping re-entrant call.");
                    return;
                }

                if (_initializationFailed)
                {
                    Logger.Warn("Framework initialization previously failed; skipping re-entry.");
                    throw new InvalidOperationException(
                        "RitsuLib framework initialization previously failed.",
                        InitializationFailure);
                }

                _initializing = true;
            }

            try
            {
                LinuxHarmonyNativePreloader.EnsureLoaded(
                    message => Logger.Info(message),
                    message => Logger.Warn(message)
                );

                StartupModListLogger.Initialize();
                RuntimeExceptionDiagnostics.Initialize();

                Logger.Info($"Framework ID: {Const.ModId}");
                Logger.Info($"Framework Name: {Const.Name}");
                Logger.Info(BuildVersionLogText());
                Logger.Info("Initializing shared framework...");
                RitsuLibStartupAudit.Measure("modelAssetInliningProtection",
                    ModelAssetInliningProtection.PrepareSharedAccessors);

#if !STS2_AT_LEAST_0_108_0
                RitsuLibStartupAudit.Measure("legacyInputMapCompat", LegacyInputMapCompat.EnsureRegistered);
#endif
                RitsuLibStartupAudit.Measure("harmonyPatchAllTypeLoadGuard",
                    () => HarmonyPatchAllTypeLoadGuard.Install(message => Logger.Warn(message)));
                HarmonyInliningProtectionService.RegisterInternalOwner(HarmonyPatchAllTypeLoadGuard.HarmonyId);
                RitsuLibStartupAudit.Measure("harmonyGenericPatchCompat", HarmonyGenericPatchCompat.Install);
                RitsuLibStartupAudit.Measure("harmonyInitSetterCompat", HarmonyInitSetterCompat.Install);
                RitsuLibStartupAudit.Measure("harmonyRuntimeCompat",
                    () => HarmonyRuntimeCompat.Install(message => Logger.Warn(message)));
                RitsuLibStartupAudit.Measure("settingsStore", RitsuLibSettingsStore.Initialize);
                RitsuLibStartupAudit.Measure("legacyGeneratedDataCleanup",
                    RitsuLibLegacyGeneratedDataCleanup.RunOnce);
                RitsuLibStartupAudit.Measure("searchExpansion", RitsuSearchService.Initialize);
                RitsuLibStartupAudit.Measure("debugLogViewer",
                    () => RitsuDebugLogPipeline.Initialize(RitsuLibSettingsStore.GetDebugLogViewerOptions()));
                RitsuLibStartupAudit.Measure("modSettingsBootstrap", RitsuLibModSettingsBootstrap.Initialize);
                RitsuLibStartupAudit.Measure("toastService", RitsuToastService.Initialize);
                RitsuLibStartupAudit.Measure("diagnosticAlertCoordinator",
                    RuntimeDiagnosticAlertCoordinator.Initialize);
                RitsuLibStartupAudit.Measure("telemetryBootstrap", RitsuLibTelemetryBootstrap.Initialize);
                RitsuLibStartupAudit.Measure("frameworkBuiltIns", () =>
                {
                    RitsuLibStartupAudit.Measure("mobileSteamRuntime",
                        RitsuLibMobileSteamRuntime.LogSuppressedSteamFeaturesAtStartup);
                    RitsuLibStartupAudit.Measure("imageResourceLoader",
                        RitsuLibEmbeddedPngResourceLoader.EnsureRegistered);
                    RitsuLibStartupAudit.Measure("godotNodeFactories",
                        RitsuGodotNodeFactoryBootstrap.EnsureRegistered);
                    RitsuLibStartupAudit.Measure("modTypeDiscoveryBuiltIns",
                        ModTypeDiscoveryHub.EnsureBuiltInContributorsRegistered);
                    RitsuLibStartupAudit.Measure("secondaryResourceLocalization",
                        SecondaryResourceLocalizationBootstrap.Initialize);
                    RitsuLibStartupAudit.Measure("standardLocStringTokens",
                        StandardLocStringTokensBootstrap.Initialize);
                    RitsuLibStartupAudit.Measure("secondaryResourceCloneBridge",
                        SecondaryResourceCloneBridge.Initialize);
                    RitsuLibStartupAudit.Measure("freePlayBindings", FreePlayBindingRegistry.Initialize);
                });

                PublishLifecycleEvent(
                    new FrameworkInitializingEvent(Const.ModId, Const.Version, DateTimeOffset.UtcNow),
                    nameof(FrameworkInitializingEvent)
                );

                if (!_frameworkPatchesApplied)
                {
                    lock (SyncRoot)
                    {
                        FrameworkPatchersByArea.Clear();
                    }

                    RitsuLibStartupAudit.Measure("registerPatches", () =>
                    {
                        RegisterLifecyclePatches();
                        RegisterSettingsUiPatches();
                        RegisterContentAssetPatches();
                        RegisterCharacterAssetPatches();
                        RegisterContentRegistryPatches();
                        RegisterPersistencePatches();
                        RegisterUnlockPatches();
                    });

                    lock (SyncRoot)
                    {
                        foreach (var patcher in FrameworkPatchersByArea.Values)
                            HarmonyInliningProtectionService.RegisterInternalOwner(patcher.PatcherId);
                    }

                    if (!RitsuLibStartupAudit.Measure("patchAll", PatchAllRequired))
                        throw new InvalidOperationException(
                            "Framework initialization failed: critical framework patches failed.");

                    HarmonyInliningProtectionService.DrainPendingRepairs("patchAll");
                    _frameworkPatchesApplied = true;
                }

                RitsuLibStartupAudit.Measure("runtimeServices", () =>
                {
                    EnsureFrameworkInteropBootstrapRegistered();
                    ModCardPilePersistence.Initialize();
                    SecondaryResourcePersistence.Initialize();
                    RuntimeHotkeyService.Initialize();
                    RitsuOverlayHostService.Initialize();
                    RitsuCanvasTextureFilterService.Initialize();
                    RuntimeDetourCompatibilityScanner.Initialize();
                    SteamWorkshopUpdateCoordinator.Initialize();
                    RitsuLibUpdateCheckService.Initialize();
                });
                GameNodeLifecyclePatch.ReconcileTreeEntered(NGame.Instance);
                SubscribeLifecycleOnce<ModsLoadedEvent>(_ =>
                    HarmonyInliningProtectionService.DrainPendingRepairs("modsLoaded"));
                SubscribeLifecycleOnce<ModelRegistryInitializedEvent>(_ =>
                    HarmonyInliningProtectionService.DrainPendingRepairs("modelDbInit"));
                SubscribeLifecycleOnce<MainMenuReadyEvent>(_ =>
                {
                    try
                    {
                        ModSettingsLocalization.Instance.EnsureLoaded();
                    }
                    catch (Exception locEx) when (RitsuLibExceptionPolicy.IsRecoverable(locEx))
                    {
                        Logger.Debug($"Skipped main-menu localization preload: {locEx.Message}");
                    }

                    HarmonyInliningProtectionService.DrainPendingRepairs("mainMenuReady");
                    HarmonyInliningProtectionService.PublishActiveAuditDiagnostics();
                    RuntimeExceptionDiagnostics.RefreshModAttributionSnapshot();
                    RitsuLibStartupAudit.LogReport("launch to main menu");
                    Callable.From(PrewarmModSettingsMirrorsForMainMenu).CallDeferred();
                    HarmonyPatchDumpCoordinator.TryAutoDumpOnFirstMainMenu();
                    SelfCheckBundleCoordinator.TryAutoRunOnFirstMainMenu();
                });

                lock (SyncRoot)
                {
                    IsInitialized = true;
                    IsActive = true;
                    _initializing = false;
                    Volatile.Write(ref _executionState, (int)FrameworkExecutionState.Active);
                }

                var frameworkInitializedEvent = new FrameworkInitializedEvent(
                    Const.ModId,
                    IsActive,
                    DateTimeOffset.UtcNow
                );

                PublishLifecycleEvent(frameworkInitializedEvent, nameof(FrameworkInitializedEvent));

                Logger.Info("Shared framework initialization complete.");
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                PublishExecutionFailedState(ex);
                TryLogInitializationFailure(ex);
                TryCaptureInitializationFailureTelemetry(ex);
                RollbackFailedInitialization(ex);
                throw;
            }
            catch
            {
                Volatile.Write(ref _executionState, (int)FrameworkExecutionState.Failed);
                lock (SyncRoot)
                {
                    IsInitialized = false;
                    IsActive = false;
                    _initializing = false;
                    _initializationFailed = true;
                }

                throw;
            }
        }

        private static void PublishExecutionFailedState(Exception ex)
        {
            Volatile.Write(ref _executionState, (int)FrameworkExecutionState.Failed);
            try
            {
                RitsuNetMessageBusTailPatches.ClearActiveRegistrationsOnHalt();
                RunSavedDataSyncCapabilityAudit.ClearOnHalt();
                NetChecksumSyncCapabilityAudit.ClearOnHalt();
                ModelCapabilityPatchAudit.ClearOnHalt();
                RunSavedDataLobbyBeginRunMessageState.ClearAllTransientPayloads();
            }
            catch (Exception cleanupEx) when (RitsuLibExceptionPolicy.IsRecoverable(cleanupEx))
            {
                _ = cleanupEx;
            }

            lock (SyncRoot)
            {
                IsInitialized = false;
                IsActive = false;
                _initializing = false;
                _initializationFailed = true;
                InitializationFailure = ex;
            }
        }

        private static void TryLogInitializationFailure(Exception ex)
        {
            try
            {
                Logger.ErrorNoTrace($"Framework initialization failed: {ex.Message}");
                Logger.ErrorNoTrace($"Stack trace: {ex.StackTrace}");
            }
            catch (Exception logEx) when (RitsuLibExceptionPolicy.IsRecoverable(logEx))
            {
                _ = logEx;
            }
        }

        private static void TryCaptureInitializationFailureTelemetry(Exception ex)
        {
            try
            {
                DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(
                    ex,
                    "ritsulib_framework_initialize");
            }
            catch (Exception telemetryEx) when (RitsuLibExceptionPolicy.IsRecoverable(telemetryEx))
            {
                Logger.Debug($"Skipped initialization failure telemetry capture: {telemetryEx.Message}");
            }
        }

        private static void RollbackFailedInitialization(Exception ex)
        {
            var rollbackSummary = RollbackFrameworkPatchers(out var failureDiagnostics);
            lock (SyncRoot)
            {
                IsInitialized = false;
                IsActive = false;
                _initializing = false;
                _initializationFailed = true;
                InitializationFailure = ex;
            }

            try
            {
                RitsuDiagnosticStore.RecordFrameworkLoadFailure(
                    ex.GetBaseException().Message,
                    rollbackSummary,
                    ex.ToString());

                const int maxCriticalPatchIssues = 16;
                var prioritizedCriticalFailures = failureDiagnostics
                    .Where(static failure => failure.IsCritical)
                    .OrderByDescending(static failure =>
                        !string.IsNullOrWhiteSpace(failure.Report.SuspectedModId) ||
                        !string.IsNullOrWhiteSpace(failure.Report.SuspectedModName) ||
                        !string.IsNullOrWhiteSpace(failure.Report.HarmonyOwner))
                    .ThenByDescending(static failure => failure.Report.Confidence)
                    .Take(maxCriticalPatchIssues);

                foreach (var (_, _, area, patchId, report) in prioritizedCriticalFailures)
                {
                    RitsuDiagnosticStore.RecordIssue(new(
                        RitsuDiagnosticSeverity.Error,
                        RitsuDiagnosticCategory.PatchConflict,
                        report.Confidence,
                        false,
                        $"critical_framework_patch_failure|{area}|{patchId}",
                        "FrameworkInit.PatchFailure",
                        $"Critical framework patch '{patchId}' failed",
                        report.Summary,
                        report.SuspectedModId,
                        report.SuspectedModName,
                        report.AssemblyName,
                        report.HarmonyOwner,
                        report.TargetSignature,
                        report.FormattedLog));
                }

                RitsuDiagnosticStore.TryEnqueueFrameworkFailureToastOnce(
                    "ritsulib|framework_load_failed_once",
                    ModSettingsLocalization.Get("ritsulib.diagnostics.toast.failedTitle",
                        "RitsuLib initialization failed"),
                    ModSettingsLocalization.Get("ritsulib.diagnostics.toast.failedBody",
                        "Critical framework patches could not be applied. Click to view diagnostics and copy a report."));
            }
            catch (Exception diagEx) when (RitsuLibExceptionPolicy.IsRecoverable(diagEx))
            {
                _ = diagEx;
            }

            ReportModLoadFailureToGame();
            MainMenuModSettingsButtonPatch.TryInstallFailureIndicator();
            try
            {
                RitsuLibStartupAudit.LogReport("initialization (failed)");
            }
            catch (Exception auditEx) when (RitsuLibExceptionPolicy.IsRecoverable(auditEx))
            {
                Logger.Debug($"Skipped failed initialization audit log: {auditEx.Message}");
            }
        }

        private static void ReportModLoadFailureToGame()
        {
            if (Interlocked.Exchange(ref _modFailureReporterRegistered, 1) != 0)
                return;

            try
            {
                var existing = ModManager.Mods.FirstOrDefault(static mod =>
                    string.Equals(mod.manifest?.id, "STS2-RitsuLib", StringComparison.Ordinal));
                if (existing is { state: ModLoadState.Loaded })
                {
                    ApplyModLoadFailureState(existing);
                    return;
                }

                PrependModDetectedHandler(MarkRitsuLibModFailedOnDetected);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                Logger.Warn($"Could not register mod load failure reporter: {ex.Message}");
            }
        }

        private static void PrependModDetectedHandler(Action<Mod> handler)
        {
            var field = typeof(ModManager).GetField("OnModDetected", BindingFlags.Static | BindingFlags.NonPublic);
            if (field != null && field.FieldType == typeof(Action<Mod>))
            {
                var current = (Action<Mod>?)field.GetValue(null);
                field.SetValue(null, (Action<Mod>?)Delegate.Combine(handler, current));
                return;
            }

            ModManager.OnModDetected += handler;
        }

        private static void MarkRitsuLibModFailedOnDetected(Mod mod)
        {
            if (!string.Equals(mod.manifest?.id, "STS2-RitsuLib", StringComparison.Ordinal))
                return;

            ModManager.OnModDetected -= MarkRitsuLibModFailedOnDetected;
            ApplyModLoadFailureState(mod);
        }

        private static void ApplyModLoadFailureState(Mod mod)
        {
            mod.state = ModLoadState.Failed;
            if (mod.errors is { Count: > 0 })
                return;

            var error = new LocString("main_menu_ui", "MOD_ERROR.ASSEMBLY_LOAD");
            error.Add("id", mod.manifest?.id ?? "STS2-RitsuLib");
            mod.errors = [error];
        }

        internal static string BuildVersionLogText()
        {
            var compatSummary = GetCompatBaselineExplanation();
            var devBuildText = RitsuLibBuildInfo.IsDevBuild
                ? $" [dev build: {RitsuLibBuildInfo.InformationalVersion}]"
                : "";
            return $"Version: {Const.Version}{devBuildText} [api-compat baseline: {compatSummary}]";
        }

        private static void EnsureFrameworkInteropBootstrapRegistered()
        {
            if (_frameworkInteropBootstrapRegistered)
                return;

            SubscribeLifecycle<DeferredInitializationCompletedEvent>(_ => ConfirmExternalFrameworkInterop());
            _frameworkInteropBootstrapRegistered = true;
        }

        private static void ConfirmExternalFrameworkInterop()
        {
            ExternalFrameworkRegistry.RefreshKnownFrameworkPresence("deferred initialization completed");
            BaseLibHealthBarForecastBridge.TryRegister();
            BaseLibVisualGraftBridge.TryRegister();
            BaseLibMaxHandSizeBridge.TryInitialize();
            MaxHandSizePatchInstaller.EnsurePatched();
        }

        private static void PrewarmModSettingsMirrorsForMainMenu()
        {
            try
            {
                RitsuLibModSettingsBootstrap.EnsureFrameworkPagesRegistered();
                var added = ModSettingsMirrorRegistrarBootstrap.PrewarmMirroredPagesForMainMenu();
                RitsuLibModSettingsBootstrap.RefreshDynamicPages();
                Logger.Debug($"Mod settings mirror prewarm complete. Added {added} mirrored page(s).");
            }
            catch (Exception ex)
            {
                Logger.Warn($"Mod settings mirror prewarm failed: {ex.Message}");
            }
        }

        internal static string GetCompatBranchLabel()
        {
            return RitsuLibBuildInfo.Sts2ApiCompat;
        }

        internal static string GetCompatBaselineDisplay()
        {
            var baseline = GetCompatBranchLabel();
            return string.Equals(baseline, "unknown", StringComparison.OrdinalIgnoreCase)
                ? "unknown"
                : $">={baseline}";
        }

        internal static string GetCompatBaselineExplanation()
        {
            var baseline = GetCompatBranchLabel();
            var host = Sts2HostVersion.ReleaseLabel ?? Sts2HostVersion.Numeric?.ToString() ?? "unknown";
            if (Sts2HostVersion.Numeric != null &&
                Version.TryParse(baseline, out var baselineVersion) &&
                Sts2HostVersion.Numeric > baselineVersion)
                return
                    $">={baseline} (host {host} uses highest compatible ABI baseline <= host; expected when no breaking game API change occurred since {baseline})";

            return string.Equals(baseline, "unknown", StringComparison.OrdinalIgnoreCase)
                ? $"unknown (host {host})"
                : $">={baseline} (host {host})";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Ensures profile-bound services (<see cref="ProfileManager" /> and profile-scoped
        ///         <see cref="ModDataStore" /> entries) are initialized once.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         确保与档案绑定的服务（<see cref="ProfileManager" /> 与档案作用域的 <see cref="ModDataStore" /> 条目）仅初始化一次。
        ///     </para>
        /// </summary>
        public static void EnsureProfileServicesInitialized()
        {
            lock (SyncRoot)
            {
                if (_profileServicesInitialized || _profileServicesInitializing)
                    return;

                _profileServicesInitializing = true;
            }

            var completed = false;
            try
            {
                PublishLifecycleEvent(
                    new ProfileServicesInitializingEvent(DateTimeOffset.UtcNow),
                    nameof(ProfileServicesInitializingEvent)
                );

                ModDataRuntimeInterop.EnsureProfileSwitchSyncHook();
                ProfileManager.Instance.Initialize();
                ModDataStore.InitializeAllProfileScoped();
                ModDataRuntimeInterop.PushLoadedDataToAllProviders();

                lock (SyncRoot)
                {
                    _profileServicesInitialized = true;
                    _profileServicesInitializing = false;
                }

                completed = true;

                var profileInitializedEvent = new ProfileServicesInitializedEvent(
                    ProfileManager.Instance.CurrentProfileId,
                    DateTimeOffset.UtcNow
                );

                PublishLifecycleEvent(profileInitializedEvent, nameof(ProfileServicesInitializedEvent));

                Logger.Debug("Profile-scoped framework services initialized.");
            }
            finally
            {
                if (!completed)
                    lock (SyncRoot)
                    {
                        _profileServicesInitializing = false;
                    }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Begins a registration scope for the specified mod's <see cref="ModDataStore" /> entries.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为指定模组的 <see cref="ModDataStore" /> 条目开启注册作用域。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">
        ///         Owning mod identifier.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         所属模组标识符。
        ///     </para>
        /// </param>
        /// <param name="initializeProfileIfReady">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, initializes newly registered profile entries at scope end if the profile is
        ///         already ready.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，若档案已经就绪，则在作用域结束时初始化新注册的档案条目。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A disposable scope token that flushes deferred initialization when the outermost scope ends.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可释放的作用域令牌；最外层作用域结束时会触发延迟的初始化。
        ///     </para>
        /// </returns>
        public static IDisposable BeginModDataRegistration(string modId, bool initializeProfileIfReady = true)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            return ModDataStore.For(modId).BeginRegistrationScope(initializeProfileIfReady);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the persistent-data store facade for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="modId" /> 的持久数据存储外观。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The process-wide <see cref="ModDataStore" /> for <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="modId" /> 对应的进程级 <see cref="ModDataStore" />。</para>
        /// </returns>
        public static ModDataStore GetDataStore(string modId)
        {
            return ModDataStore.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the run-saved data store facade for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="modId" /> 的本局存档数据外观。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The process-wide <see cref="RunSavedDataStore" /> for <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="modId" /> 对应的进程级 <see cref="RunSavedDataStore" />。</para>
        /// </returns>
        public static RunSavedDataStore GetRunSavedDataStore(string modId)
        {
            return RunSavedDataStore.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the content registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的内容注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModContentRegistry" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModContentRegistry" />。</para>
        /// </returns>
        public static ModContentRegistry GetContentRegistry(string modId)
        {
            return ModContentRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the secondary-resource registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的次级资源注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The <see cref="ModSecondaryResourceRegistry" /> associated with <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModSecondaryResourceRegistry" />。</para>
        /// </returns>
        public static ModSecondaryResourceRegistry GetSecondaryResourceRegistry(string modId)
        {
            return ModSecondaryResourceRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the ready-time Godot node attachment registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的就绪阶段 Godot 节点挂载注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The <see cref="ModNodeAttachmentRegistry" /> associated with <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModNodeAttachmentRegistry" />。</para>
        /// </returns>
        public static ModNodeAttachmentRegistry GetNodeAttachmentRegistry(string modId)
        {
            return ModNodeAttachmentRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Ensures all ready-time node attachments registered for <paramref name="parent" /> have been applied.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         确保已应用为 <paramref name="parent" /> 注册的所有就绪阶段节点挂载项。
        ///     </para>
        /// </summary>
        /// <param name="parent">
        ///     <para xml:lang="en">Parent Godot node whose registered attachments should be materialized.</para>
        ///     <para xml:lang="zh-CN">需要应用已注册挂载项的父级 Godot 节点。</para>
        /// </param>
        public static void EnsureReadyNodeAttachments(Node parent)
        {
            ModNodeAttachmentRegistry.EnsureReadyAttachments(parent);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the keyword registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的关键词注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModKeywordRegistry" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModKeywordRegistry" />。</para>
        /// </returns>
        public static ModKeywordRegistry GetKeywordRegistry(string modId)
        {
            return ModKeywordRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the SmartFormat extension registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的 SmartFormat 扩展注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The <see cref="ModSmartFormatExtensionRegistry" /> associated with <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         与 <paramref name="modId" /> 关联的 <see cref="ModSmartFormatExtensionRegistry" />。
        ///     </para>
        /// </returns>
        public static ModSmartFormatExtensionRegistry GetSmartFormatRegistry(string modId)
        {
            return ModSmartFormatExtensionRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the custom card-tag registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的自定义卡牌标签注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModCardTagRegistry" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModCardTagRegistry" />。</para>
        /// </returns>
        public static ModCardTagRegistry GetCardTagRegistry(string modId)
        {
            return ModCardTagRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the custom card-pile registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的自定义牌堆注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModCardPileRegistry" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModCardPileRegistry" />。</para>
        /// </returns>
        public static ModCardPileRegistry GetCardPileRegistry(string modId)
        {
            return ModCardPileRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the generic dynamic enum value registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的通用动态枚举值注册表。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEnum">
        ///     <para xml:lang="en">32-bit-backed enum type to extend.</para>
        ///     <para xml:lang="zh-CN">要扩展的 32 位底层枚举类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The <see cref="ModDynamicEnumValueRegistry{TEnum}" /> associated with <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         与 <paramref name="modId" /> 关联的 <see cref="ModDynamicEnumValueRegistry{TEnum}" />。
        ///     </para>
        /// </returns>
        public static ModDynamicEnumValueRegistry<TEnum> GetDynamicEnumValueRegistry<TEnum>(string modId)
            where TEnum : struct, Enum
        {
            return DynamicEnumValueRegistry<TEnum>.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod-scoped dynamic enum value and returns its deterministic value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个模组作用域的动态枚举值，并返回其确定性值。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEnum">
        ///     <para xml:lang="en">32-bit-backed enum type to extend.</para>
        ///     <para xml:lang="zh-CN">要扩展的 32 位底层枚举类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">Stable mod-local identifier stem used to derive the canonical ID.</para>
        ///     <para xml:lang="zh-CN">用于派生规范 ID 的稳定模组内标识符词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <typeparamref name="TEnum" /> value derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         由 <paramref name="modId" /> 与 <paramref name="localStem" /> 派生的确定性
        ///         <typeparamref name="TEnum" /> 值。
        ///     </para>
        /// </returns>
        public static TEnum RegisterDynamicEnumValue<TEnum>(string modId, string localStem)
            where TEnum : struct, Enum
        {
            return DynamicEnumValueRegistry<TEnum>.RegisterOwned(modId, localStem).Value;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the deterministic dynamic enum value for <paramref name="id" /> without failing on hash
        ///         collisions. Unknown IDs are computed without being registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="id" /> 对应的确定性动态枚举值，且不会因哈希碰撞失败。未知 ID 只计算值，不会注册。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEnum">
        ///     <para xml:lang="en">32-bit-backed enum type whose dynamic value is computed.</para>
        ///     <para xml:lang="zh-CN">要计算动态值的 32 位底层枚举类型。</para>
        /// </typeparam>
        /// <param name="id">
        ///     <para xml:lang="en">Qualified dynamic enum identifier to resolve or hash.</para>
        ///     <para xml:lang="zh-CN">要解析或计算哈希的限定动态枚举标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The registered or raw computed <typeparamref name="TEnum" /> value for <paramref name="id" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 对应的已注册或原始计算的 <typeparamref name="TEnum" /> 值。</para>
        /// </returns>
        public static TEnum GetDynamicEnumValueIgnoringCollisions<TEnum>(string id)
            where TEnum : struct, Enum
        {
            return DynamicEnumValueRegistry<TEnum>.GetValueIgnoringCollisions(id);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod-scoped single-target <see cref="TargetType" /> and returns its deterministic enum value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个模组作用域的单体目标 <see cref="TargetType" />，并返回其确定性的枚举值。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">Stable mod-local identifier stem.</para>
        ///     <para xml:lang="zh-CN">稳定的模组内标识符词干。</para>
        /// </param>
        /// <param name="canTarget">
        ///     <para xml:lang="en">Predicate that accepts or rejects each candidate creature.</para>
        ///     <para xml:lang="zh-CN">用于判断各候选生物是否可选中的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <see cref="TargetType" /> derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         由 <paramref name="modId" /> 与 <paramref name="localStem" /> 派生的确定性
        ///         <see cref="TargetType" /> 值。
        ///     </para>
        /// </returns>
        public static TargetType RegisterSingleTargetType(
            string modId,
            string localStem,
            Func<Creature, bool> canTarget)
        {
            return CustomTargetType.RegisterSingleTargetType(modId, localStem, canTarget);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod-scoped player-aware single-target <see cref="TargetType" /> and returns its deterministic
        ///         enum value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个感知出牌玩家的模组作用域单体目标 <see cref="TargetType" />，并返回其确定性的枚举值。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">Stable mod-local identifier stem.</para>
        ///     <para xml:lang="zh-CN">稳定的模组内标识符词干。</para>
        /// </param>
        /// <param name="canTarget">
        ///     <para xml:lang="en">Predicate receiving a candidate creature and the card or potion user.</para>
        ///     <para xml:lang="zh-CN">接收候选生物及卡牌或药水使用者的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <see cref="TargetType" /> derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         由 <paramref name="modId" /> 与 <paramref name="localStem" /> 派生的确定性
        ///         <see cref="TargetType" /> 值。
        ///     </para>
        /// </returns>
        public static TargetType RegisterSingleTargetType(
            string modId,
            string localStem,
            Func<Creature, Player, bool> canTarget)
        {
            return CustomTargetType.RegisterSingleTargetType(modId, localStem, canTarget);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod-scoped source-aware single-target <see cref="TargetType" /> and returns its deterministic
        ///         enum value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个感知来源上下文的模组作用域单体目标 <see cref="TargetType" />，并返回其确定性的枚举值。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">Stable mod-local identifier stem.</para>
        ///     <para xml:lang="zh-CN">稳定的模组内标识符词干。</para>
        /// </param>
        /// <param name="canTarget">
        ///     <para xml:lang="en">Predicate receiving a <see cref="CustomTargetContext" /> for each candidate creature.</para>
        ///     <para xml:lang="zh-CN">针对每个候选生物接收 <see cref="CustomTargetContext" /> 的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <see cref="TargetType" /> derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         由 <paramref name="modId" /> 与 <paramref name="localStem" /> 派生的确定性
        ///         <see cref="TargetType" /> 值。
        ///     </para>
        /// </returns>
        public static TargetType RegisterSingleTargetTypeWithContext(
            string modId,
            string localStem,
            Func<CustomTargetContext, bool> canTarget)
        {
            return CustomTargetType.RegisterSingleTargetTypeWithContext(modId, localStem, canTarget);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod-scoped multi-target <see cref="TargetType" /> and returns its deterministic enum value.
        ///         Cards and potions using the target type execute once with a <see langword="null" /> selected target; use
        ///         the target resolution extensions to obtain the affected creatures.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个模组作用域的群体目标 <see cref="TargetType" />，并返回其确定性的枚举值。
        ///         使用该目标类型的卡牌和药水会以 <see langword="null" /> 已选目标执行一次；可通过目标解析扩展取得实际影响的生物。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">Stable mod-local identifier stem.</para>
        ///     <para xml:lang="zh-CN">稳定的模组内标识符词干。</para>
        /// </param>
        /// <param name="includeTarget">
        ///     <para xml:lang="en">Predicate that determines whether a creature is included in the target set.</para>
        ///     <para xml:lang="zh-CN">用于判断生物是否纳入目标集合的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <see cref="TargetType" /> derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         由 <paramref name="modId" /> 与 <paramref name="localStem" /> 派生的确定性
        ///         <see cref="TargetType" /> 值。
        ///     </para>
        /// </returns>
        public static TargetType RegisterMultiTargetType(
            string modId,
            string localStem,
            Func<Creature, bool> includeTarget)
        {
            return CustomTargetType.RegisterMultiTargetType(modId, localStem, includeTarget);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod-scoped player-aware multi-target <see cref="TargetType" /> and returns its deterministic
        ///         enum value. Cards and potions using the target type execute once with a <see langword="null" /> selected
        ///         target; use the target resolution extensions to obtain the affected creatures.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个感知出牌玩家的模组作用域群体目标 <see cref="TargetType" />，并返回其确定性的枚举值。
        ///         使用该目标类型的卡牌和药水会以 <see langword="null" /> 已选目标执行一次；可通过目标解析扩展取得实际影响的生物。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">Stable mod-local identifier stem.</para>
        ///     <para xml:lang="zh-CN">稳定的模组内标识符词干。</para>
        /// </param>
        /// <param name="includeTarget">
        ///     <para xml:lang="en">Predicate receiving a candidate creature and the card or potion user.</para>
        ///     <para xml:lang="zh-CN">接收候选生物及卡牌或药水使用者的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <see cref="TargetType" /> derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         由 <paramref name="modId" /> 与 <paramref name="localStem" /> 派生的确定性
        ///         <see cref="TargetType" /> 值。
        ///     </para>
        /// </returns>
        public static TargetType RegisterMultiTargetType(
            string modId,
            string localStem,
            Func<Creature, Player, bool> includeTarget)
        {
            return CustomTargetType.RegisterMultiTargetType(modId, localStem, includeTarget);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the top-bar button registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的顶部栏按钮注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModTopBarButtonRegistry" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModTopBarButtonRegistry" />。</para>
        /// </returns>
        public static ModTopBarButtonRegistry GetTopBarButtonRegistry(string modId)
        {
            return ModTopBarButtonRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the timeline (epoch/story) registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的时间线（历史节点/故事）注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModTimelineRegistry" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModTimelineRegistry" />。</para>
        /// </returns>
        public static ModTimelineRegistry GetTimelineRegistry(string modId)
        {
            return ModTimelineRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the unlock rules registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的解锁规则注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModUnlockRegistry" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModUnlockRegistry" />。</para>
        /// </returns>
        public static ModUnlockRegistry GetUnlockRegistry(string modId)
        {
            return ModUnlockRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the model-clone listener registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的模型复制监听器注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModelCloneRegistry" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModelCloneRegistry" />。</para>
        /// </returns>
        public static ModelCloneRegistry GetModelCloneRegistry(string modId)
        {
            return ModelCloneRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the model-saved data store facade for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的模型保存数据存储外观。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModelSavedDataStore" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModelSavedDataStore" />。</para>
        /// </returns>
        public static ModelSavedDataStore GetModelSavedDataStore(string modId)
        {
            return ModelSavedDataStore.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the capability set attached to <paramref name="model" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取附加到 <paramref name="model" /> 的能力集合。
        ///     </para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance whose capability set should be retrieved.</para>
        ///     <para xml:lang="zh-CN">要获取能力集合的模型实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutable <see cref="ModelCapabilitySet" /> associated with <paramref name="model" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="model" /> 关联的可变 <see cref="ModelCapabilitySet" />。</para>
        /// </returns>
        public static ModelCapabilitySet GetModelCapabilities(AbstractModel model)
        {
            return ModelCapabilities.Get(model);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a model-backed capability in the specified mod's content registry.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在指定模组的内容注册表中注册一个基于模型的能力。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">Concrete <see cref="ModelCapability" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModelCapability" /> 类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        public static void RegisterModelCapability<TCapability>(string modId)
            where TCapability : ModelCapability
        {
            GetContentRegistry(modId).RegisterModelCapability<TCapability>();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a model-backed capability in the specified mod's content registry using
        ///         <paramref name="publicEntry" /> options.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="publicEntry" /> 选项在指定模组的内容注册表中注册一个基于模型的能力。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">Concrete <see cref="ModelCapability" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModelCapability" /> 类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the capability's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义该能力稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        public static void RegisterModelCapability<TCapability>(string modId, ModelPublicEntryOptions publicEntry)
            where TCapability : ModelCapability
        {
            GetContentRegistry(modId).RegisterModelCapability<TCapability>(publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Configures the default capability set for matching <typeparamref name="TModel" /> instances.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置匹配的 <typeparamref name="TModel" /> 实例的默认能力集合。
        ///     </para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">
        ///         Closed abstract or concrete <see cref="AbstractModel" /> type; applies to all assignable model instances.
        ///     </para>
        ///     <para xml:lang="zh-CN">封闭的抽象或具体 <see cref="AbstractModel" /> 类型；适用于所有可赋值的模型实例。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="modifierId">
        ///     <para xml:lang="en">Unique modifier identifier within <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="modId" /> 内唯一的修改器标识符。</para>
        /// </param>
        /// <param name="modifier">
        ///     <para xml:lang="en">
        ///         Callback that mutates the default <see cref="ModelCapabilityList" /> for each matching model instance.
        ///     </para>
        ///     <para xml:lang="zh-CN">为每个匹配模型实例修改默认 <see cref="ModelCapabilityList" /> 的回调。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending execution order; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">升序执行顺序；值相同时保留注册顺序。</para>
        /// </param>
        public static void ConfigureDefaultModelCapabilities<TModel>(
            string modId,
            string modifierId,
            Action<TModel, ModelCapabilityList> modifier,
            int order = 0)
            where TModel : AbstractModel
        {
            GetContentRegistry(modId).ConfigureDefaultModelCapabilities(modifierId, modifier, order);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Configures the default capability set for matching <paramref name="modelType" /> instances.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置匹配的 <paramref name="modelType" /> 实例的默认能力集合。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="modelType">
        ///     <para xml:lang="en">
        ///         Closed abstract or concrete <see cref="AbstractModel" /> type; applies to all assignable model instances.
        ///     </para>
        ///     <para xml:lang="zh-CN">封闭的抽象或具体 <see cref="AbstractModel" /> 类型；适用于所有可赋值的模型实例。</para>
        /// </param>
        /// <param name="modifierId">
        ///     <para xml:lang="en">Unique modifier identifier within <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="modId" /> 内唯一的修改器标识符。</para>
        /// </param>
        /// <param name="modifier">
        ///     <para xml:lang="en">
        ///         Callback that mutates the default <see cref="ModelCapabilityList" /> for each matching model instance.
        ///     </para>
        ///     <para xml:lang="zh-CN">为每个匹配模型实例修改默认 <see cref="ModelCapabilityList" /> 的回调。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending execution order; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">升序执行顺序；值相同时保留注册顺序。</para>
        /// </param>
        public static void ConfigureDefaultModelCapabilities(
            string modId,
            Type modelType,
            string modifierId,
            Action<AbstractModel, ModelCapabilityList> modifier,
            int order = 0)
        {
            GetContentRegistry(modId).ConfigureDefaultModelCapabilities(modelType, modifierId, modifier, order);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the card-transform listener registry for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的卡牌转换监听器注册表。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModCardTransformRegistry" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModCardTransformRegistry" />。</para>
        /// </returns>
        public static ModCardTransformRegistry GetCardTransformRegistry(string modId)
        {
            return ModCardTransformRegistry.For(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a non-power health bar forecast source type through the framework.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过框架注册非能力生命条预测来源类型。
        ///     </para>
        /// </summary>
        /// <typeparam name="TSource">
        ///     <para xml:lang="en">
        ///         Concrete <see cref="IHealthBarForecastSource" /> type with a parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">具有无参构造函数的具体 <see cref="IHealthBarForecastSource" /> 类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="sourceId">
        ///     <para xml:lang="en">Optional mod-local source identifier; defaults to the source type's full name.</para>
        ///     <para xml:lang="zh-CN">可选的模组内来源标识符；默认使用来源类型的完整名称。</para>
        /// </param>
        public static void RegisterHealthBarForecast<TSource>(string modId, string? sourceId = null)
            where TSource : IHealthBarForecastSource, new()
        {
            HealthBarForecastRegistry.Register<TSource>(modId, sourceId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a non-power health bar visual graft source type through the framework.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过框架注册非能力生命条视觉移植来源类型。
        ///     </para>
        /// </summary>
        /// <typeparam name="TSource">
        ///     <para xml:lang="en">
        ///         Concrete <see cref="IHealthBarVisualGraftSource" /> type with a parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">具有无参构造函数的具体 <see cref="IHealthBarVisualGraftSource" /> 类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="sourceId">
        ///     <para xml:lang="en">Optional mod-local source identifier; defaults to the source type's full name.</para>
        ///     <para xml:lang="zh-CN">可选的模组内来源标识符；默认使用来源类型的完整名称。</para>
        /// </param>
        public static void RegisterHealthBarVisualGraft<TSource>(string modId, string? sourceId = null)
            where TSource : IHealthBarVisualGraftSource, new()
        {
            HealthBarVisualGraftRegistry.Register<TSource>(modId, sourceId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a process-wide creature healing amount listener through the framework.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过框架注册进程级生物治疗数值监听器。
        ///     </para>
        /// </summary>
        /// <param name="listener">
        ///     <para xml:lang="en">Healing listener to register globally.</para>
        ///     <para xml:lang="zh-CN">要全局注册的治疗监听器。</para>
        /// </param>
        public static void RegisterHealHookListener(IHealHookListener listener)
        {
            HealHook.RegisterGlobalListener(listener);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a process-wide card OnPlay listener through the framework.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过框架注册进程级卡牌 OnPlay 监听器。
        ///     </para>
        /// </summary>
        /// <param name="listener">
        ///     <para xml:lang="en">Card OnPlay listener to register globally.</para>
        ///     <para xml:lang="zh-CN">要全局注册的卡牌 OnPlay 监听器。</para>
        /// </param>
        public static void RegisterCardOnPlayHookListener(ICardOnPlayHookListener listener)
        {
            CardOnPlayHook.RegisterGlobalListener(listener);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a process-wide BaseLib-compatible card type text modifier through the framework.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过框架注册进程级、与 BaseLib 兼容的卡牌类型文本修改器。
        ///     </para>
        /// </summary>
        /// <param name="modifier">
        ///     <para xml:lang="en">Card type text modifier to register globally.</para>
        ///     <para xml:lang="zh-CN">要全局注册的卡牌类型文本修改器。</para>
        /// </param>
        public static void RegisterCardTypeTextModifier(ICardTypeTextModifier modifier)
        {
            CardTypeTextHook.RegisterGlobalModifier(modifier);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves the current max-hand-size value for <paramref name="player" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析 <paramref name="player" /> 当前的最大手牌数值。
        ///     </para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">Player whose effective hand-size limit should be calculated.</para>
        ///     <para xml:lang="zh-CN">要计算当前手牌上限的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Effective maximum hand size for <paramref name="player" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="player" /> 当前的有效最大手牌数。</para>
        /// </returns>
        public static int GetMaxHandSize(Player player)
        {
            return MaxHandSizeCalculator.Calculate(player);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an additional free-play detector used by framework consumers (for example material logic).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个额外的免费打出检测器，供框架消费者使用（例如材质逻辑）。
        ///     </para>
        /// </summary>
        /// <param name="bindingId">
        ///     <para xml:lang="en">Stable unique identifier used for replacement and diagnostics.</para>
        ///     <para xml:lang="zh-CN">用于替换和诊断的稳定唯一标识符。</para>
        /// </param>
        /// <param name="detector">
        ///     <para xml:lang="en">
        ///         Predicate returning <see langword="true" /> when the specified <see cref="CardPlay" /> should be treated
        ///         as free.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于判断指定 <see cref="CardPlay" /> 是否应视为免费的谓词；免费时返回 <see langword="true" />。
        ///     </para>
        /// </param>
        public static void RegisterFreePlayBinding(string bindingId, Func<CardPlay, bool> detector)
        {
            FreePlayBindingRegistry.Register(bindingId, detector);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an initial-option injection rule for <typeparamref name="TAncient" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为先古之民 <typeparamref name="TAncient" /> 注册初始选项注入规则。
        ///     </para>
        /// </summary>
        /// <typeparam name="TAncient">
        ///     <para xml:lang="en">Concrete <see cref="AncientEventModel" /> type to extend.</para>
        ///     <para xml:lang="zh-CN">要扩展的具体先古之民事件模型 <see cref="AncientEventModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="rule">
        ///     <para xml:lang="en">Option rule defining the condition, priority, and generated initial options.</para>
        ///     <para xml:lang="zh-CN">定义触发条件、优先级及生成初始选项的规则。</para>
        /// </param>
        public static void RegisterAncientOption<TAncient>(string modId, ModAncientOptionRule rule)
            where TAncient : AncientEventModel
        {
            GetContentRegistry(modId).RegisterAncientOption<TAncient>(rule);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <typeparamref name="TCard" /> as a candidate for the Trash Heap event's Grab option.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <typeparamref name="TCard" /> 注册为“垃圾堆”事件“拿取”选项的候选卡牌。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to add to the Grab candidate pool.</para>
        ///     <para xml:lang="zh-CN">要加入“拿取”候选池的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        public static void RegisterTrashHeapCard<TCard>(string modId)
            where TCard : CardModel
        {
            GetContentRegistry(modId).RegisterTrashHeapCard<TCard>();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <typeparamref name="TRelic" /> as a candidate for the Trash Heap event's Dive In option.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <typeparamref name="TRelic" /> 注册为“垃圾堆”事件“深入翻找”选项的候选遗物。
        ///     </para>
        /// </summary>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to add to the Dive In candidate pool.</para>
        ///     <para xml:lang="zh-CN">要加入“深入翻找”候选池的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        public static void RegisterTrashHeapRelic<TRelic>(string modId)
            where TRelic : RelicModel
        {
            GetContentRegistry(modId).RegisterTrashHeapRelic<TRelic>();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a content pack builder for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="modId" /> 创建内容包构建器。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="ModContentPackBuilder" /> bound to <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="modId" /> 的 <see cref="ModContentPackBuilder" />。</para>
        /// </returns>
        public static ModContentPackBuilder CreateContentPack(string modId)
        {
            return ModContentPackBuilder.For(modId);
        }

        internal static void EnqueueDeferredContentPack(string modId, Action<ModContentPackContext> apply,
            string? description = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentNullException.ThrowIfNull(apply);

            lock (DeferredContentPackSync)
            {
                if (_deferredContentPacksFlushed)
                    throw new InvalidOperationException(
                        $"Content pack registration for mod '{modId}' is already closed for this run.");

                DeferredContentPackRegistrations.Add(new(modId, apply, description));
            }
        }

        internal static void FlushDeferredContentPacks()
        {
            List<DeferredContentPackRegistration> pending;
            lock (DeferredContentPackSync)
            {
                if (_deferredContentPacksFlushed)
                    return;

                _deferredContentPacksFlushed = true;
                pending = [.. DeferredContentPackRegistrations];
                DeferredContentPackRegistrations.Clear();
            }

            if (pending.Count == 0)
                return;

            pending.Sort(static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x.ModId, y.ModId));
            foreach (var registration in pending)
            {
                var context = new ModContentPackContext(
                    registration.ModId,
                    GetContentRegistry(registration.ModId),
                    GetKeywordRegistry(registration.ModId),
                    GetTimelineRegistry(registration.ModId),
                    GetUnlockRegistry(registration.ModId),
                    GetCardTagRegistry(registration.ModId),
                    GetCardPileRegistry(registration.ModId));
                try
                {
                    registration.Apply(context);
                }
                catch (Exception ex)
                {
                    RegistrationFreezeDiagnostics.RecordFailure(
                        "ContentPack",
                        registration.ModId,
                        registration.Description ?? "deferred content pack",
                        ex);
                    Logger.ErrorNoTrace(
                        $"[ContentPack] Failed to apply deferred content pack for mod '{registration.ModId}'" +
                        $"{(string.IsNullOrWhiteSpace(registration.Description) ? "" : $" ({registration.Description})")}: {ex.Message}");
                }
            }

            Logger.Info($"[ContentPack] Flushed {pending.Count} deferred content pack(s).");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Starts a batch PNG export of registered cards (see <see cref="CardPngExporter" />).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         开始批量导出已注册卡牌的 PNG（见 <see cref="CardPngExporter" />）。
        ///     </para>
        /// </summary>
        /// <param name="request">
        ///     <para xml:lang="en">
        ///         Export options specifying output directory, scale, hover-tip panel, and filters.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         指定输出目录、缩放比例、悬停提示面板与筛选条件的导出参数。
        ///     </para>
        /// </param>
        /// <param name="issuingPlayer">
        ///     <para xml:lang="en">
        ///         Optional player context; export does not require an active run or player.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的玩家上下文；导出不要求存在进行中的一局游戏或玩家。
        ///     </para>
        /// </param>
        public static void BeginCardPngExport(CardPngExportRequest request, Player? issuingPlayer = null)
        {
            CardPngExporter.BeginExport(request, issuingPlayer, msg => Logger.Info(msg));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Starts a batch PNG export of compendium-style detail panels (see
        ///         <see cref="CompendiumDetailPngExporter" />): relic <c>inspect_relic_screen</c> popups and potion-lab
        ///         focus panels (scaled <c>NPotion</c> with hover tips). Does not apply save or unlock gating; exported
        ///         entries appear in their seen, unlocked form.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         开始批量导出百科大全风格的详情面板 PNG（见 <see cref="CompendiumDetailPngExporter" />）：包含遗物
        ///         <c>inspect_relic_screen</c> 弹窗与药水实验室聚焦面板（缩放后的 <c>NPotion</c> 与悬停提示）。
        ///         不受存档或解锁状态限制，内容均按“已发现且已解锁”形态渲染。
        ///     </para>
        /// </summary>
        /// <param name="request">
        ///     <para xml:lang="en">Export options specifying output directory, scale, filters, and target item types.</para>
        ///     <para xml:lang="zh-CN">指定输出目录、缩放比例、筛选条件与目标导出类别的导出选项。</para>
        /// </param>
        public static void BeginCompendiumDetailPngExport(CompendiumPngExportRequest request)
        {
            CompendiumDetailPngExporter.BeginExport(request, msg => Logger.Info(msg));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Declares a <c>mod_data</c> JSON path that may participate in RitsuLib Steam Cloud sync when the player enables
        ///         it and the session uses Steam Cloud. Prefer <c>ModDataStore.Register</c> when you already use
        ///         <see cref="ModDataStore" />; this call is for custom persistence that still resolves via
        ///         <see cref="ProfileManager" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         声明一个 <c>mod_data</c> JSON 路径；当玩家启用云同步且会话使用 Steam Cloud 时，该路径可参与 RitsuLib 的
        ///         Steam Cloud 同步。若已使用 <see cref="ModDataStore" />，应优先使用 <c>ModDataStore.Register</c>；此调用适用于仍通过
        ///         <see cref="ProfileManager" /> 解析路径的自定义持久化。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="fileName">
        ///     <para xml:lang="en">File name segment resolved under the mod's <c>mod_data</c> directory.</para>
        ///     <para xml:lang="zh-CN">在模组 <c>mod_data</c> 目录下解析的文件名片段。</para>
        /// </param>
        /// <param name="scope">
        ///     <para xml:lang="en">Persistence scope determining whether the file is global or profile-bound.</para>
        ///     <para xml:lang="zh-CN">决定文件归属全局还是绑定到档案的持久化作用域。</para>
        /// </param>
        public static void RegisterModCloudPersistedSlot(string modId, string fileName, SaveScope scope)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
            ModCloudSyncPathRegistry.RegisterModDataSlot(modId, fileName, scope);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a page in the RitsuLib mod settings submenu.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 RitsuLib 模组设置子菜单中注册一个页面。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Optional layout: <see cref="ModSettingsUiPresentation.ParagraphMaxBodyHeight" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选布局：<see cref="ModSettingsUiPresentation.ParagraphMaxBodyHeight" />。
        ///     </para>
        /// </remarks>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="configure">
        ///     <para xml:lang="en">Builder callback used to define the page metadata, sections, and entries.</para>
        ///     <para xml:lang="zh-CN">用于定义页面元数据、分区与设置项的构建器回调。</para>
        /// </param>
        /// <param name="pageId">
        ///     <para xml:lang="en">Optional page identifier within <paramref name="modId" />; defaults to the mod's root page ID.</para>
        ///     <para xml:lang="zh-CN"><paramref name="modId" /> 内的可选页面标识符；省略时使用该模组的默认主页面 ID。</para>
        /// </param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void RegisterModSettings(string modId, Action<ModSettingsPageBuilder> configure,
            string? pageId = null)
        {
            ModSettingsRegistry.RegisterWithSourceAssembly(modId, configure, pageId, Assembly.GetCallingAssembly());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a reflection-based settings provider type for attribute-driven settings pages.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个基于反射的设置提供器类型，用于属性驱动的设置页。
        ///     </para>
        /// </summary>
        /// <typeparam name="TProvider">
        ///     <para xml:lang="en">Annotated settings provider type to discover and mirror.</para>
        ///     <para xml:lang="zh-CN">要发现并镜像的带特性标注设置提供器类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <typeparamref name="TProvider" /> has a valid full name and was registered;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <typeparamref name="TProvider" /> 具有有效的完整类型名并成功注册则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool RegisterModSettingsReflectionProvider<TProvider>()
        {
            return RuntimeReflectionMirrorSource.RegisterProviderType<TProvider>();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a reflection-based settings provider type for attribute-driven settings pages.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个基于反射的设置提供器类型，用于属性驱动的设置页。
        ///     </para>
        /// </summary>
        /// <param name="providerType">
        ///     <para xml:lang="en">Annotated settings provider type to discover and mirror.</para>
        ///     <para xml:lang="zh-CN">要发现并镜像的带特性标注设置提供器类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="providerType" /> has a valid full name and was registered;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="providerType" /> 具有有效的完整类型名并成功注册则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool RegisterModSettingsReflectionProvider(Type providerType)
        {
            return RuntimeReflectionMirrorSource.RegisterProviderType(providerType);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a reflection provider and immediately attempts to mirror-register its pages.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个反射提供器，并立即尝试镜像注册其页面。
        ///     </para>
        /// </summary>
        /// <typeparam name="TProvider">
        ///     <para xml:lang="en">Annotated settings provider type to register and mirror immediately.</para>
        ///     <para xml:lang="zh-CN">要注册并立即镜像的带特性标注设置提供器类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">Number of mirrored settings pages newly registered from <typeparamref name="TProvider" />.</para>
        ///     <para xml:lang="zh-CN">从 <typeparamref name="TProvider" /> 新镜像注册的设置页数量。</para>
        /// </returns>
        public static int RegisterModSettingsReflectionProviderAndTryRegister<TProvider>()
        {
            return RuntimeReflectionMirrorSource.RegisterProviderTypeAndTryRegister<TProvider>();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a reflection provider and immediately attempts to mirror-register its pages.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个反射提供器，并立即尝试镜像注册其页面。
        ///     </para>
        /// </summary>
        /// <param name="providerType">
        ///     <para xml:lang="en">Annotated settings provider type to register and mirror immediately.</para>
        ///     <para xml:lang="zh-CN">要注册并立即镜像的带特性标注设置提供器类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Number of mirrored settings pages newly registered from <paramref name="providerType" />.</para>
        ///     <para xml:lang="zh-CN">从 <paramref name="providerType" /> 新镜像注册的设置页数量。</para>
        /// </returns>
        public static int RegisterModSettingsReflectionProviderAndTryRegister(Type providerType)
        {
            return RuntimeReflectionMirrorSource.RegisterProviderTypeAndTryRegister(providerType);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets ordering for this mod's group in the RitsuLib mod settings sidebar (lower values first). Mods
        ///         without a value use <c>0</c> and sort by display name. Prefer
        ///         <see cref="ModSettingsPageBuilder.WithModSidebarOrder" /> when registering pages.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置该模组分组在 RitsuLib 模组设置侧边栏中的排序（较小者在前）。未设置排序值的模组使用 <c>0</c>
        ///         并按显示名排序。注册页面时优先使用
        ///         <see cref="ModSettingsPageBuilder.WithModSidebarOrder" />。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Identifier of the mod whose sidebar group order is being set.</para>
        ///     <para xml:lang="zh-CN">要设置侧边栏分组排序的模组标识符。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending sidebar sort order; lower values appear earlier.</para>
        ///     <para xml:lang="zh-CN">升序侧边栏排序值；数值越小越靠前。</para>
        /// </param>
        public static void RegisterModSettingsSidebarOrder(string modId, int order)
        {
            ModSettingsRegistry.RegisterModSidebarOrder(modId, order);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Overrides sort order for a registered page among siblings (same mod and parent page).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         覆盖已注册页面在同级页面中的排序（同一模组且同一父页面）。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="pageId">
        ///     <para xml:lang="en">Identifier of the page whose sort order is overridden.</para>
        ///     <para xml:lang="zh-CN">要覆盖排序的页面标识符。</para>
        /// </param>
        /// <param name="sortOrder">
        ///     <para xml:lang="en">Ascending sibling sort order; lower values appear earlier.</para>
        ///     <para xml:lang="zh-CN">同级页面的升序排序值；数值越小越靠前。</para>
        /// </param>
        public static void RegisterModSettingsPageOrder(string modId, string pageId, int sortOrder)
        {
            ModSettingsRegistry.RegisterPageSortOrder(modId, pageId, sortOrder);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Places <paramref name="pageId" /> after <paramref name="afterPageId" /> in the sidebar for this mod.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <paramref name="pageId" /> 放在该模组的侧边栏中 <paramref name="afterPageId" /> 之后。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="pageId">
        ///     <para xml:lang="en">Identifier of the page to position.</para>
        ///     <para xml:lang="zh-CN">要定位的页面标识符。</para>
        /// </param>
        /// <param name="afterPageId">
        ///     <para xml:lang="en">Identifier of the already-registered reference page within the same mod.</para>
        ///     <para xml:lang="zh-CN">同一模组内已注册的参照页面标识符。</para>
        /// </param>
        /// <param name="gap">
        ///     <para xml:lang="en">Positive offset added to <paramref name="afterPageId" />'s effective sort order.</para>
        ///     <para xml:lang="zh-CN">叠加在 <paramref name="afterPageId" /> 有效排序值之后的正偏移量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="afterPageId" /> is registered and the override was applied;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="afterPageId" /> 已注册并成功设置排序覆盖则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryRegisterModSettingsPageOrderAfter(string modId, string pageId, string afterPageId,
            int gap = 1)
        {
            return ModSettingsRegistry.TryRegisterPageSortOrderAfter(modId, pageId, afterPageId, gap);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Places <paramref name="pageId" /> before <paramref name="beforePageId" /> in the sidebar for this mod.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <paramref name="pageId" /> 放在该模组的侧边栏中 <paramref name="beforePageId" /> 之前。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="pageId">
        ///     <para xml:lang="en">Identifier of the page to position.</para>
        ///     <para xml:lang="zh-CN">要定位的页面标识符。</para>
        /// </param>
        /// <param name="beforePageId">
        ///     <para xml:lang="en">Identifier of the already-registered reference page within the same mod.</para>
        ///     <para xml:lang="zh-CN">同一模组内已注册的参照页面标识符。</para>
        /// </param>
        /// <param name="gap">
        ///     <para xml:lang="en">Positive offset subtracted from <paramref name="beforePageId" />'s effective sort order.</para>
        ///     <para xml:lang="zh-CN">从 <paramref name="beforePageId" /> 有效排序值中减去的正偏移量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="beforePageId" /> is registered and the override was applied;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="beforePageId" /> 已注册并成功设置排序覆盖则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryRegisterModSettingsPageOrderBefore(string modId, string pageId, string beforePageId,
            int gap = 1)
        {
            return ModSettingsRegistry.TryRegisterPageSortOrderBefore(modId, pageId, beforePageId, gap);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns all registered mod settings pages (same snapshot as <see cref="ModSettingsRegistry.GetPages" />).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回所有已注册的模组设置页（与 <see cref="ModSettingsRegistry.GetPages" /> 相同的快照）。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Ordered immutable snapshot of all registered <see cref="ModSettingsPage" /> instances.</para>
        ///     <para xml:lang="zh-CN">所有已注册 <see cref="ModSettingsPage" /> 实例的有序不可变快照。</para>
        /// </returns>
        public static IReadOnlyList<ModSettingsPage> GetRegisteredModSettings()
        {
            return ModSettingsRegistry.GetPages();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Opens the Steam Workshop subscription import dialog for a text list of Workshop item IDs or links.
        ///         The dialog previews the items, defaults every item to selected, and lets the player choose which ones
        ///         to subscribe to.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用创意工坊项目 ID 或链接文本列表打开 Steam 创意工坊订阅导入弹窗。该弹窗会预览项目，默认全选，
        ///         并允许玩家选择要订阅的项目。
        ///     </para>
        /// </summary>
        /// <param name="workshopItemIds">
        ///     <para xml:lang="en">
        ///         Plain item IDs, Steam Workshop links, or a copied text list containing them.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         普通项目 ID、Steam 创意工坊链接，或包含它们的复制列表。
        ///     </para>
        /// </param>
        /// <param name="attachParent">
        ///     <para xml:lang="en">
        ///         Optional node used to find the active scene tree. Pass the current UI node when available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于寻找当前场景树的可选节点；有当前界面节点时传入它。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when a dialog was opened; <see langword="false" /> when no Workshop IDs were
        ///         found or no scene tree is available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         弹窗已打开时为 <see langword="true" />；未找到创意工坊 ID 或没有可用场景树时为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ShowSteamWorkshopImportDialog(string workshopItemIds, Node? attachParent = null)
        {
            return SteamWorkshopImportDialog.Show(workshopItemIds, attachParent);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a telemetry applicant with its own fixed adapter/endpoint and data requests.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个遥测申请方；该申请方拥有自己的固定适配器/端点和数据申请。
        ///     </para>
        /// </summary>
        /// <param name="applicant">
        ///     <para xml:lang="en">Telemetry applicant definition to register or replace.</para>
        ///     <para xml:lang="zh-CN">要注册或替换的遥测申请方定义。</para>
        /// </param>
        public static void RegisterTelemetryApplicant(TelemetryApplicant applicant)
        {
            TelemetryRegistry.RegisterApplicant(applicant);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a shared telemetry contribution provider.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个共享遥测贡献提供器。
        ///     </para>
        /// </summary>
        /// <param name="provider">
        ///     <para xml:lang="en">Contribution provider to register or replace.</para>
        ///     <para xml:lang="zh-CN">要注册或替换的遥测数据贡献提供器。</para>
        /// </param>
        public static void RegisterTelemetryContributionProvider(ITelemetryContributionProvider provider)
        {
            TelemetryRegistry.RegisterContributionProvider(provider);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the telemetry client for <paramref name="applicantId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="applicantId" /> 的遥测客户端。
        ///     </para>
        /// </summary>
        /// <param name="applicantId">
        ///     <para xml:lang="en">Registered telemetry applicant identifier.</para>
        ///     <para xml:lang="zh-CN">已注册的遥测申请方标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ITelemetryClient" /> bound to <paramref name="applicantId" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="applicantId" /> 的 <see cref="ITelemetryClient" />。</para>
        /// </returns>
        public static ITelemetryClient GetTelemetryClient(string applicantId)
        {
            return TelemetryApi.GetClient(applicantId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets consent for a telemetry applicant. Intended for settings UI integrations and explicit user actions.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置遥测申请方授权。用于设置界面集成和显式用户操作。
        ///     </para>
        /// </summary>
        /// <param name="applicantId">
        ///     <para xml:lang="en">Telemetry applicant identifier whose consent is updated.</para>
        ///     <para xml:lang="zh-CN">要更新授权状态的遥测申请方标识符。</para>
        /// </param>
        /// <param name="state">
        ///     <para xml:lang="en">New consent state for the applicant.</para>
        ///     <para xml:lang="zh-CN">申请方的新授权状态。</para>
        /// </param>
        /// <param name="grantedRequests">
        ///     <para xml:lang="en">
        ///         Optional request IDs authorized when <paramref name="state" /> grants consent; <see langword="null" />
        ///         clears granted request IDs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="state" /> 允许授权时授予的请求 ID 集合；传入 <see langword="null" /> 会清空已授权请求 ID。
        ///     </para>
        /// </param>
        public static void SetTelemetryApplicantConsent(
            string applicantId,
            TelemetryConsentState state,
            IEnumerable<string>? grantedRequests = null)
        {
            TelemetryConsentStore.SetApplicantConsent(applicantId, state, grantedRequests);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets whether one applicant may receive a shared contribution from another mod.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置某申请方是否可接收另一个模组的共享贡献。
        ///     </para>
        /// </summary>
        /// <param name="applicantId">
        ///     <para xml:lang="en">Telemetry applicant identifier receiving the contribution.</para>
        ///     <para xml:lang="zh-CN">接收共享贡献的遥测申请方标识符。</para>
        /// </param>
        /// <param name="contributorModId">
        ///     <para xml:lang="en">Identifier of the mod supplying the shared contribution.</para>
        ///     <para xml:lang="zh-CN">提供该共享贡献的模组标识符。</para>
        /// </param>
        /// <param name="contributionId">
        ///     <para xml:lang="en">Contribution identifier within <paramref name="contributorModId" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="contributorModId" /> 内的贡献标识符。</para>
        /// </param>
        /// <param name="granted">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to permit sharing this contribution with <paramref name="applicantId" />;
        ///         <see langword="false" /> to revoke permission.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时允许向 <paramref name="applicantId" /> 共享此贡献；为
        ///         <see langword="false" /> 时撤销许可。
        ///     </para>
        /// </param>
        public static void SetTelemetrySharedContributionConsent(
            string applicantId,
            string contributorModId,
            string contributionId,
            bool granted)
        {
            TelemetryConsentStore.SetSharedContributionConsent(
                applicantId,
                contributorModId,
                contributionId,
                granted);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns registered telemetry applicants.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回已注册的遥测申请方。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Ordered snapshot of all registered <see cref="TelemetryApplicant" /> instances.</para>
        ///     <para xml:lang="zh-CN">所有已注册 <see cref="TelemetryApplicant" /> 实例的有序快照。</para>
        /// </returns>
        public static IReadOnlyList<TelemetryApplicant> GetTelemetryApplicants()
        {
            return TelemetryRegistry.GetApplicants();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to flush queued telemetry for every registered applicant.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试发送所有已注册申请方排队的遥测。
        ///     </para>
        /// </summary>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel pending flush operations.</para>
        ///     <para xml:lang="zh-CN">用于取消待发送刷新操作的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes when flushing finishes for all registered applicants.</para>
        ///     <para xml:lang="zh-CN">在所有已注册申请方的遥测刷新完成时结束的任务。</para>
        /// </returns>
        public static Task FlushTelemetryAsync(CancellationToken cancellationToken = default)
        {
            return TelemetryQueue.FlushAllAsync(cancellationToken);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="MegaCrit.Sts2.Core.Logging.Logger" /> for <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="modId" /> 创建 <see cref="MegaCrit.Sts2.Core.Logging.Logger" />。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Mod identifier used as the logger context prefix.</para>
        ///     <para xml:lang="zh-CN">用作日志上下文前缀的模组标识符。</para>
        /// </param>
        /// <param name="logType">
        ///     <para xml:lang="en">Log category assigned to the logger. Defaults to <see cref="LogType.Generic" />.</para>
        ///     <para xml:lang="zh-CN">分配给该日志记录器的日志类别；默认为 <see cref="LogType.Generic" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="MegaCrit.Sts2.Core.Logging.Logger" /> scoped to <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">限定于 <paramref name="modId" /> 的新 <see cref="MegaCrit.Sts2.Core.Logging.Logger" />。</para>
        /// </returns>
        public static Logger CreateLogger(string modId, LogType logType = LogType.Generic)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            return new(modId, logType);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Writes an error message to Godot's standard-error output without automatically appending a stack trace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将错误消息写入 Godot 的标准错误输出，且不会自动附加堆栈跟踪。
        ///     </para>
        /// </summary>
        /// <param name="logger">
        ///     <para xml:lang="en">Logger whose level filter and context prefix are applied.</para>
        ///     <para xml:lang="zh-CN">提供日志级别过滤与上下文前缀的日志记录器。</para>
        /// </param>
        /// <param name="text">
        ///     <para xml:lang="en">Error message text to output.</para>
        ///     <para xml:lang="zh-CN">要输出的错误消息文本。</para>
        /// </param>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Include an explicit stack trace in <paramref name="text" /> if one is needed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如需堆栈信息，请由调用方将堆栈内容放入 <paramref name="text" />。
        ///     </para>
        /// </remarks>
        public static void ErrorNoTrace(this Logger logger, string text)
        {
            ArgumentNullException.ThrowIfNull(logger);

            if (!logger.WillLog(LogLevel.Error))
                return;

            var formattedText = logger.Context != null ? $"[{logger.Context}] {text}" : text;
            GD.PrintErr($"[ERROR] {formattedText}");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="STS2RitsuLib.Patching.Core.ModPatcher" /> with a dedicated logger for the owning mod.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用所属模组的专用日志记录器创建 <see cref="STS2RitsuLib.Patching.Core.ModPatcher" />。
        ///     </para>
        /// </summary>
        /// <param name="ownerModId">
        ///     <para xml:lang="en">Owning mod identifier used for the Harmony ID prefix and logger context.</para>
        ///     <para xml:lang="zh-CN">用作 Harmony ID 前缀与日志上下文的所属模组标识符。</para>
        /// </param>
        /// <param name="patcherName">
        ///     <para xml:lang="en">Logical patcher name appended to <paramref name="ownerModId" /> to form the Harmony ID.</para>
        ///     <para xml:lang="zh-CN">追加在 <paramref name="ownerModId" /> 之后构成 Harmony ID 的逻辑补丁器名称。</para>
        /// </param>
        /// <param name="patcherLabel">
        ///     <para xml:lang="en">Optional display label for log prefixes; defaults to <paramref name="patcherName" />.</para>
        ///     <para xml:lang="zh-CN">用于日志前缀的可选显示标签；默认为 <paramref name="patcherName" />。</para>
        /// </param>
        /// <param name="logType">
        ///     <para xml:lang="en">Log category for the patcher's dedicated logger. Defaults to <see cref="LogType.Generic" />.</para>
        ///     <para xml:lang="zh-CN">补丁器专用日志记录器的日志类别；默认为 <see cref="LogType.Generic" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A newly created <see cref="ModPatcher" /> configured for <paramref name="ownerModId" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="ownerModId" /> 配置的新 <see cref="ModPatcher" />。</para>
        /// </returns>
        public static ModPatcher CreatePatcher(
            string ownerModId,
            string patcherName,
            string? patcherLabel = null,
            LogType logType = LogType.Generic)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ownerModId);
            ArgumentException.ThrowIfNullOrWhiteSpace(patcherName);

            var logger = CreateLogger(ownerModId, logType);

            return new(
                $"{ownerModId}.{patcherName}",
                logger,
                patcherLabel ?? patcherName
            );
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="STS2RitsuLib.Utils.I18N" /> instance with optional file, embedded resource, and PCK
        ///         translation roots.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建 <see cref="STS2RitsuLib.Utils.I18N" /> 实例，可带可选的文件、嵌入资源和 PCK
        ///         翻译根目录。
        ///     </para>
        /// </summary>
        /// <param name="instanceName">
        ///     <para xml:lang="en">Display name used in localization diagnostic logs.</para>
        ///     <para xml:lang="zh-CN">用于本地化诊断日志的实例名称。</para>
        /// </param>
        /// <param name="fileSystemFolders">
        ///     <para xml:lang="en">Optional file-system or <c>user://</c> directories containing language JSON files.</para>
        ///     <para xml:lang="zh-CN">可选的包含语言 JSON 文件的文件系统或 <c>user://</c> 目录集合。</para>
        /// </param>
        /// <param name="resourceFolders">
        ///     <para xml:lang="en">Optional embedded-resource folder prefixes within <paramref name="resourceAssembly" />.</para>
        ///     <para xml:lang="zh-CN">可选的 <paramref name="resourceAssembly" /> 中嵌入资源目录前缀集合。</para>
        /// </param>
        /// <param name="pckFolders">
        ///     <para xml:lang="en">Optional Godot PCK (<c>res://</c>) directories containing language JSON files.</para>
        ///     <para xml:lang="zh-CN">可选的包含语言 JSON 文件的 Godot PCK（<c>res://</c>）目录集合。</para>
        /// </param>
        /// <param name="resourceAssembly">
        ///     <para xml:lang="en">
        ///         Assembly searched for <paramref name="resourceFolders" />; defaults to the calling assembly when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于查找 <paramref name="resourceFolders" /> 的程序集；为 <see langword="null" /> 时默认使用调用方程序集。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A configured <see cref="I18N" /> instance using default language fallback.</para>
        ///     <para xml:lang="zh-CN">采用默认语言回退策略的已配置 <see cref="I18N" /> 实例。</para>
        /// </returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static I18N CreateLocalization(
            string instanceName,
            IEnumerable<string>? fileSystemFolders = null,
            IEnumerable<string>? resourceFolders = null,
            IEnumerable<string>? pckFolders = null,
            Assembly? resourceAssembly = null)
        {
            var callerAssembly = resourceAssembly ?? Assembly.GetCallingAssembly();
            return CreateLocalizationCore(instanceName, fileSystemFolders, resourceFolders, pckFolders,
                callerAssembly,
                null);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="STS2RitsuLib.Utils.I18N" /> instance with an explicit fallback language.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用显式回退语言创建 <see cref="STS2RitsuLib.Utils.I18N" /> 实例。
        ///     </para>
        /// </summary>
        /// <param name="instanceName">
        ///     <para xml:lang="en">Display name used in localization diagnostic logs.</para>
        ///     <para xml:lang="zh-CN">用于本地化诊断日志的实例名称。</para>
        /// </param>
        /// <param name="fileSystemFolders">
        ///     <para xml:lang="en">Optional file-system or <c>user://</c> directories containing language JSON files.</para>
        ///     <para xml:lang="zh-CN">可选的包含语言 JSON 文件的文件系统或 <c>user://</c> 目录集合。</para>
        /// </param>
        /// <param name="resourceFolders">
        ///     <para xml:lang="en">Optional embedded-resource folder prefixes within <paramref name="resourceAssembly" />.</para>
        ///     <para xml:lang="zh-CN">可选的 <paramref name="resourceAssembly" /> 中嵌入资源目录前缀集合。</para>
        /// </param>
        /// <param name="pckFolders">
        ///     <para xml:lang="en">Optional Godot PCK (<c>res://</c>) directories containing language JSON files.</para>
        ///     <para xml:lang="zh-CN">可选的包含语言 JSON 文件的 Godot PCK（<c>res://</c>）目录集合。</para>
        /// </param>
        /// <param name="resourceAssembly">
        ///     <para xml:lang="en">
        ///         Assembly searched for <paramref name="resourceFolders" />; defaults to the calling assembly when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于查找 <paramref name="resourceFolders" /> 的程序集；为 <see langword="null" /> 时默认使用调用方程序集。
        ///     </para>
        /// </param>
        /// <param name="fallbackLanguage">
        ///     <para xml:lang="en">
        ///         Optional fallback language code used when a key is missing in the active language; defaults to
        ///         <c>eng</c> when blank or <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前语言缺少键时使用的可选回退语言代码；为空白或 <see langword="null" /> 时默认回退至 <c>eng</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A configured <see cref="I18N" /> instance using the requested fallback language.</para>
        ///     <para xml:lang="zh-CN">使用指定回退语言的已配置 <see cref="I18N" /> 实例。</para>
        /// </returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static I18N CreateLocalizationWithFallback(
            string instanceName,
            IEnumerable<string>? fileSystemFolders = null,
            IEnumerable<string>? resourceFolders = null,
            IEnumerable<string>? pckFolders = null,
            Assembly? resourceAssembly = null,
            string? fallbackLanguage = null)
        {
            var callerAssembly = resourceAssembly ?? Assembly.GetCallingAssembly();
            return CreateLocalizationCore(instanceName, fileSystemFolders, resourceFolders, pckFolders,
                callerAssembly,
                fallbackLanguage);
        }

        private static I18N CreateLocalizationCore(
            string instanceName,
            IEnumerable<string>? fileSystemFolders,
            IEnumerable<string>? resourceFolders,
            IEnumerable<string>? pckFolders,
            Assembly? resourceAssembly,
            string? fallbackLanguage)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(instanceName);

            return new(
                instanceName,
                fileSystemFolders?.ToArray() ?? [],
                resourceFolders?.ToArray() ?? [],
                pckFolders?.ToArray() ?? [],
                resourceAssembly,
                fallbackLanguage
            );
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an <see cref="STS2RitsuLib.Utils.I18N" /> instance for a mod. When no file-system folders are
        ///         supplied, it uses <c>user://&lt;platform&gt;/&lt;userId&gt;/mod_data/{modId}/localization</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为模组创建 <see cref="STS2RitsuLib.Utils.I18N" /> 实例。未提供文件系统目录时，默认使用
        ///         <c>user://&lt;platform&gt;/&lt;userId&gt;/mod_data/{modId}/localization</c>。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier used to derive the default override directory.</para>
        ///     <para xml:lang="zh-CN">用于推导默认本地化覆写目录的所属模组标识符。</para>
        /// </param>
        /// <param name="instanceName">
        ///     <para xml:lang="en">Display name used in localization diagnostic logs.</para>
        ///     <para xml:lang="zh-CN">用于本地化诊断日志的实例名称。</para>
        /// </param>
        /// <param name="fileSystemFolders">
        ///     <para xml:lang="en">
        ///         Optional file-system override directories; when <see langword="null" />, defaults to the mod's account
        ///         localization folder.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的文件系统覆写目录集合；为 <see langword="null" /> 时默认使用该模组的账号本地化目录。
        ///     </para>
        /// </param>
        /// <param name="resourceFolders">
        ///     <para xml:lang="en">Optional embedded-resource folder prefixes within <paramref name="resourceAssembly" />.</para>
        ///     <para xml:lang="zh-CN">可选的 <paramref name="resourceAssembly" /> 中嵌入资源目录前缀集合。</para>
        /// </param>
        /// <param name="pckFolders">
        ///     <para xml:lang="en">Optional Godot PCK (<c>res://</c>) directories containing language JSON files.</para>
        ///     <para xml:lang="zh-CN">可选的包含语言 JSON 文件的 Godot PCK（<c>res://</c>）目录集合。</para>
        /// </param>
        /// <param name="resourceAssembly">
        ///     <para xml:lang="en">
        ///         Assembly searched for <paramref name="resourceFolders" />; defaults to the calling assembly when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于查找 <paramref name="resourceFolders" /> 的程序集；为 <see langword="null" /> 时默认使用调用方程序集。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A configured <see cref="I18N" /> instance for <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="modId" /> 配置的 <see cref="I18N" /> 实例。</para>
        /// </returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static I18N CreateModLocalization(
            string modId,
            string instanceName,
            IEnumerable<string>? fileSystemFolders = null,
            IEnumerable<string>? resourceFolders = null,
            IEnumerable<string>? pckFolders = null,
            Assembly? resourceAssembly = null)
        {
            var callerAssembly = resourceAssembly ?? Assembly.GetCallingAssembly();
            return CreateModLocalizationCore(modId, instanceName, fileSystemFolders, resourceFolders, pckFolders,
                callerAssembly, null);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="STS2RitsuLib.Utils.I18N" /> instance for a mod with an explicit fallback language.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用显式回退语言为模组创建 <see cref="STS2RitsuLib.Utils.I18N" /> 实例。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier used to derive the default override directory.</para>
        ///     <para xml:lang="zh-CN">用于推导默认本地化覆写目录的所属模组标识符。</para>
        /// </param>
        /// <param name="instanceName">
        ///     <para xml:lang="en">Display name used in localization diagnostic logs.</para>
        ///     <para xml:lang="zh-CN">用于本地化诊断日志的实例名称。</para>
        /// </param>
        /// <param name="fileSystemFolders">
        ///     <para xml:lang="en">
        ///         Optional file-system override directories; when <see langword="null" />, defaults to the mod's account
        ///         localization folder.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的文件系统覆写目录集合；为 <see langword="null" /> 时默认使用该模组的账号本地化目录。
        ///     </para>
        /// </param>
        /// <param name="resourceFolders">
        ///     <para xml:lang="en">Optional embedded-resource folder prefixes within <paramref name="resourceAssembly" />.</para>
        ///     <para xml:lang="zh-CN">可选的 <paramref name="resourceAssembly" /> 中嵌入资源目录前缀集合。</para>
        /// </param>
        /// <param name="pckFolders">
        ///     <para xml:lang="en">Optional Godot PCK (<c>res://</c>) directories containing language JSON files.</para>
        ///     <para xml:lang="zh-CN">可选的包含语言 JSON 文件的 Godot PCK（<c>res://</c>）目录集合。</para>
        /// </param>
        /// <param name="resourceAssembly">
        ///     <para xml:lang="en">
        ///         Assembly searched for <paramref name="resourceFolders" />; defaults to the calling assembly when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于查找 <paramref name="resourceFolders" /> 的程序集；为 <see langword="null" /> 时默认使用调用方程序集。
        ///     </para>
        /// </param>
        /// <param name="fallbackLanguage">
        ///     <para xml:lang="en">
        ///         Optional fallback language code used when a key is missing in the active language; defaults to
        ///         <c>eng</c> when blank or <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前语言缺少键时使用的可选回退语言代码；为空白或 <see langword="null" /> 时默认回退至 <c>eng</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A configured <see cref="I18N" /> instance for <paramref name="modId" /> using the requested fallback
        ///         language.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <paramref name="modId" /> 配置并使用指定回退语言的 <see cref="I18N" /> 实例。</para>
        /// </returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static I18N CreateModLocalizationWithFallback(
            string modId,
            string instanceName,
            IEnumerable<string>? fileSystemFolders = null,
            IEnumerable<string>? resourceFolders = null,
            IEnumerable<string>? pckFolders = null,
            Assembly? resourceAssembly = null,
            string? fallbackLanguage = null)
        {
            var callerAssembly = resourceAssembly ?? Assembly.GetCallingAssembly();
            return CreateModLocalizationCore(modId, instanceName, fileSystemFolders, resourceFolders, pckFolders,
                callerAssembly, fallbackLanguage);
        }

        private static I18N CreateModLocalizationCore(
            string modId,
            string instanceName,
            IEnumerable<string>? fileSystemFolders,
            IEnumerable<string>? resourceFolders,
            IEnumerable<string>? pckFolders,
            Assembly? resourceAssembly,
            string? fallbackLanguage)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(instanceName);

            var folders = fileSystemFolders?.ToArray() ?? [$"{ProfileManager.GetAccountBasePath(modId)}/localization"];
            return CreateLocalizationCore(instanceName, folders, resourceFolders, pckFolders, resourceAssembly,
                fallbackLanguage);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the virtual <see cref="LocTable" /> ID for an <see cref="I18N" /> bridge table, using the standard
        ///         <c>MODID_I18N_STEM</c> convention.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <see cref="I18N" /> 桥接表的虚拟 <see cref="LocTable" /> ID，采用标准的
        ///         <c>MODID_I18N_STEM</c> 命名约定。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="stem">
        ///     <para xml:lang="en">Table stem distinguishing multiple tables within the same mod. Defaults to <c>DEFAULT</c>.</para>
        ///     <para xml:lang="zh-CN">用于区分同一模组下多张表的词干；默认为 <c>DEFAULT</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Compound virtual localization-table ID for use with <see cref="LocString" />.</para>
        ///     <para xml:lang="zh-CN">可供 <see cref="LocString" /> 使用的复合虚拟本地化表 ID。</para>
        /// </returns>
        public static string GetI18NLocTableId(string modId, string stem = "DEFAULT")
        {
            return I18NLocTableBridge.GetTableId(modId, stem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an <see cref="I18N" /> instance as a virtual <see cref="LocTable" /> so the game-native
        ///         <see cref="LocString" /> pipeline can resolve raw templates from it.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="I18N" /> 实例注册为虚拟 <see cref="LocTable" />，使游戏原生
        ///         <see cref="LocString" /> 管线可以从中解析原始模板。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="i18N">
        ///     <para xml:lang="en">Active <see cref="I18N" /> instance supplying translations for the virtual table.</para>
        ///     <para xml:lang="zh-CN">为该虚拟表提供翻译内容的活动 <see cref="I18N" /> 实例。</para>
        /// </param>
        /// <param name="stem">
        ///     <para xml:lang="en">Table stem distinguishing multiple tables within the same mod. Defaults to <c>DEFAULT</c>.</para>
        ///     <para xml:lang="zh-CN">用于区分同一模组下多张表的词干；默认为 <c>DEFAULT</c>。</para>
        /// </param>
        /// <param name="replaceExisting">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to replace an existing registration for the same table ID;
        ///         <see langword="false" /> to leave it intact. Defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时替换同表 ID 的已有注册；为 <see langword="false" /> 时保留已有注册；默认为
        ///         <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the bridge was registered or replaced; <see langword="false" /> if the table
        ///         ID already existed and <paramref name="replaceExisting" /> was <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功注册或替换桥接时返回 <see langword="true" />；若表 ID 已存在且 <paramref name="replaceExisting" /> 为
        ///         <see langword="false" /> 则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         The virtual table stays outside the game's table collection. Its snapshot is refreshed when
        ///         <paramref name="i18N" /> changes and is unregistered automatically when that instance is disposed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         虚拟表不会加入游戏的表集合；<paramref name="i18N" /> 变化时会刷新其快照，并在该实例释放时自动注销。
        ///     </para>
        /// </remarks>
        /// <exception cref="ObjectDisposedException">
        ///     <para xml:lang="en"><paramref name="i18N" /> has already been disposed.</para>
        ///     <para xml:lang="zh-CN"><paramref name="i18N" /> 已被释放。</para>
        /// </exception>
        public static bool RegisterI18NLocTableBridge(string modId, I18N i18N, string stem = "DEFAULT",
            bool replaceExisting = false)
        {
            return I18NLocTableBridge.TryRegister(modId, i18N, stem, replaceExisting);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Unregisters a previously registered virtual <see cref="LocTable" /> for the given
        ///         <paramref name="modId" /> and <paramref name="stem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注销此前为给定 <paramref name="modId" /> 和
        ///         <paramref name="stem" /> 注册的虚拟 <see cref="LocTable" />。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="stem">
        ///     <para xml:lang="en">Table stem registered with <paramref name="modId" />. Defaults to <c>DEFAULT</c>.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 一同注册的表词干；默认为 <c>DEFAULT</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the virtual table was removed; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">成功移除虚拟表时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool UnregisterI18NLocTableBridge(string modId, string stem = "DEFAULT")
        {
            return I18NLocTableBridge.TryUnregister(modId, stem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers C# scripts from <paramref name="assembly" /> with Godot (once per assembly).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <paramref name="assembly" /> 中的 C# 脚本注册到 Godot（每个程序集一次）。
        ///     </para>
        /// </summary>
        /// <param name="assembly">
        ///     <para xml:lang="en">Assembly whose Godot C# scripts should be registered.</para>
        ///     <para xml:lang="zh-CN">要注册 Godot C# 脚本的程序集。</para>
        /// </param>
        /// <param name="logger">
        ///     <para xml:lang="en">Optional logger receiving diagnostic messages during registration.</para>
        ///     <para xml:lang="zh-CN">用于在注册期间输出诊断信息的可选日志记录器。</para>
        /// </param>
        public static void EnsureGodotScriptsRegistered(Assembly assembly, Logger? logger = null)
        {
            ArgumentNullException.ThrowIfNull(assembly);

            var assemblyName = assembly.FullName ?? assembly.GetName().Name ?? assembly.ToString();

            lock (SyncRoot)
            {
                if (RegisteredScriptAssemblies.Contains(assemblyName) ||
                    !RegisteringScriptAssemblies.Add(assemblyName))
                    return;
            }

            try
            {
                var bridgeType = typeof(GodotObject).Assembly.GetType("Godot.Bridge.ScriptManagerBridge");
                var lookupMethod = bridgeType?.GetMethod(
                    "LookupScriptsInAssembly",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    [typeof(Assembly)],
                    null);

                if (bridgeType == null || lookupMethod == null)
                {
                    logger?.Warn($"Godot script registration bridge not found for assembly {assemblyName}.");
                    return;
                }

                if (AreGodotScriptPathsAlreadyRegistered(assembly, bridgeType, logger))
                {
                    lock (SyncRoot)
                    {
                        RegisteredScriptAssemblies.Add(assemblyName);
                    }

                    logger?.Debug($"Godot C# scripts already registered for assembly: {assemblyName}");
                    return;
                }

                var lookup = lookupMethod.CreateDelegate<Action<Assembly>>();
                lookup(assembly);
                lock (SyncRoot)
                {
                    RegisteredScriptAssemblies.Add(assemblyName);
                }

                logger?.Debug($"Registered Godot C# scripts for assembly: {assemblyName}");
            }
            catch (Exception ex)
            {
                logger?.ErrorNoTrace($"Failed to register Godot C# scripts for assembly {assemblyName}: {ex.Message}");
                logger?.ErrorNoTrace($"Stack trace: {ex.StackTrace}");
                DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(
                    ex,
                    "ritsulib_godot_script_registration");
            }
            finally
            {
                lock (SyncRoot)
                {
                    RegisteringScriptAssemblies.Remove(assemblyName);
                }
            }
        }

        private static bool AreGodotScriptPathsAlreadyRegistered(Assembly assembly, Type bridgeType, Logger? logger)
        {
            try
            {
                var scriptPaths = EnumerateGodotScriptPaths(assembly).ToArray();
                if (scriptPaths.Length == 0)
                    return true;

                var pathTypeBiMap = bridgeType.GetField(
                    "_pathTypeBiMap",
                    BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
                if (pathTypeBiMap == null)
                    return false;

                var tryGetScriptType = pathTypeBiMap.GetType().GetMethod(
                    "TryGetScriptType",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    [typeof(string), typeof(Type).MakeByRefType()],
                    null);
                if (tryGetScriptType == null)
                    return false;

                var scriptTypeBiMap = bridgeType.GetField(
                    "_scriptTypeBiMap",
                    BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
                var readWriteLock = scriptTypeBiMap?.GetType()
                    .GetField("ReadWriteLock", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    ?.GetValue(scriptTypeBiMap) as ReaderWriterLockSlim;

                readWriteLock?.EnterReadLock();
                try
                {
                    if (scriptPaths.Select(scriptPath => (object?[])[scriptPath, null]).Any(args =>
                            tryGetScriptType.Invoke(pathTypeBiMap, args) is not true)) return false;
                }
                finally
                {
                    readWriteLock?.ExitReadLock();
                }

                return true;
            }
            catch (Exception ex)
            {
                logger?.Debug($"Could not inspect Godot script registration cache: {ex.Message}");
                return false;
            }
        }

        private static IEnumerable<string> EnumerateGodotScriptPaths(Assembly assembly)
        {
            var scriptsAttribute = assembly.GetCustomAttributes(false)
                .OfType<AssemblyHasScriptsAttribute>()
                .FirstOrDefault();
            if (scriptsAttribute == null)
                yield break;

            var candidateTypes = scriptsAttribute.RequiresLookup
                ? assembly.GetTypes().Where(type => !type.IsNested && typeof(GodotObject).IsAssignableFrom(type))
                : scriptsAttribute.ScriptTypes ?? [];

            foreach (var type in candidateTypes)
            {
                var scriptPath = type.GetCustomAttributes(false)
                    .OfType<ScriptPathAttribute>()
                    .FirstOrDefault()
                    ?.Path;
                if (!string.IsNullOrWhiteSpace(scriptPath))
                    yield return scriptPath;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies all patches on <paramref name="patcher" />; on failure logs, invokes <paramref name="disableMod" />,
        ///         and returns <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         应用 <paramref name="patcher" /> 上的所有补丁；失败时记录日志，调用 <paramref name="disableMod" />，并
        ///         返回 <see langword="false" />。
        ///     </para>
        /// </summary>
        /// <param name="patcher">
        ///     <para xml:lang="en">Required <see cref="ModPatcher" /> whose patches must all succeed.</para>
        ///     <para xml:lang="zh-CN">要求全部补丁必须成功的 <see cref="ModPatcher" />。</para>
        /// </param>
        /// <param name="disableMod">
        ///     <para xml:lang="en">Callback invoked to disable the owning mod if patching fails.</para>
        ///     <para xml:lang="zh-CN">补丁应用失败时用于禁用所属模组的回调。</para>
        /// </param>
        /// <param name="failureMessage">
        ///     <para xml:lang="en">
        ///         Optional custom error message logged on failure; a default message referencing the patcher name is used
        ///         when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         失败时记录的可选自定义错误消息；为 <see langword="null" /> 时使用包含补丁器名称的默认消息。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if all patches succeeded; otherwise, <see langword="false" /> after invoking
        ///         <paramref name="disableMod" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         所有补丁成功时返回 <see langword="true" />；否则在调用 <paramref name="disableMod" /> 后返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ApplyRequiredPatcher(ModPatcher patcher, Action disableMod, string? failureMessage = null)
        {
            ArgumentNullException.ThrowIfNull(patcher);
            ArgumentNullException.ThrowIfNull(disableMod);

            var success = patcher.PatchAll();
            if (success)
                return true;

            patcher.Logger.ErrorNoTrace(
                failureMessage ?? $"Required patcher '{patcher.PatcherName}' failed. The mod will be disabled.");
            disableMod();
            return false;
        }

        internal static bool HasLifecycleListeners<TEvent>()
            where TEvent : IFrameworkLifecycleEvent
        {
            if (LifecycleEventTypeCache<TEvent>.IsReplayable ||
                LifecycleEventTypeCache<TEvent>.InvalidatesProfileDataReady)
                return true;

            if (Volatile.Read(ref _lifecycleObservers).Length > 0)
                return true;

            if (!LifecycleEventTypeCache<TEvent>.SupportsTypedDispatch)
                return false;

            return LifecycleTopics.TryGetValue(LifecycleEventTypeCache<TEvent>.EventType, out var rawTopic) &&
                   ((LifecycleTopic<TEvent>)rawTopic).ReadSnapshot().Length > 0;
        }

        internal static void PublishLifecycleEvent<TEvent>(TEvent evt, string phase)
            where TEvent : IFrameworkLifecycleEvent
        {
            if (!HasLifecycleListeners<TEvent>())
                return;

            var typedHandlers = Array.Empty<Action<TEvent>>();
            ILifecycleObserver[] observers;

            lock (SyncRoot)
            {
                if (LifecycleEventTypeCache<TEvent>.InvalidatesProfileDataReady)
                {
                    ReplayableLifecycleEvents.Remove(typeof(ProfileDataReadyEvent));
                    ReplayableLifecycleEvents.Remove(typeof(ProfileIdInitializedEvent));
                    ReplayableLifecycleEvents.Remove(typeof(ProfileSwitchedEvent));
                }

                if (LifecycleEventTypeCache<TEvent>.IsReplayable)
                    ReplayableLifecycleEvents[LifecycleEventTypeCache<TEvent>.EventType] =
                        new(++_nextReplaySequence, evt);

                observers = _lifecycleObservers;

                if (LifecycleEventTypeCache<TEvent>.SupportsTypedDispatch)
                    typedHandlers = GetLifecycleTopic<TEvent>().ReadSnapshot();
            }

            foreach (var handler in typedHandlers)
                SafeNotify(handler, evt, phase);

            foreach (var observer in observers)
                SafeNotify(observer, evt, phase);
        }

        private static T[] AppendItem<T>(T[] source, T item)
        {
            var result = new T[source.Length + 1];
            Array.Copy(source, result, source.Length);
            result[^1] = item;
            return result;
        }

        private static T[] RemoveItem<T>(T[] source, T item)
        {
            var index = Array.IndexOf(source, item);
            if (index < 0)
                return source;

            if (source.Length == 1)
                return [];

            var result = new T[source.Length - 1];
            if (index > 0)
                Array.Copy(source, 0, result, 0, index);

            if (index < source.Length - 1)
                Array.Copy(source, index + 1, result, index, source.Length - index - 1);

            return result;
        }

        private static void SafeNotify<TEvent>(Action<TEvent> handler, TEvent evt, string phase)
            where TEvent : IFrameworkLifecycleEvent
        {
            try
            {
                handler(evt);
            }
            catch (Exception ex)
            {
                Logger.Warn($"[Lifecycle] Observer callback failed in {phase}: {ex.Message}");
                DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(
                    ex,
                    "ritsulib_lifecycle_handler");
            }
        }

        private static void SafeNotify<TEvent>(ILifecycleObserver observer, TEvent evt, string phase)
            where TEvent : IFrameworkLifecycleEvent
        {
            try
            {
                observer.OnEvent(evt);
            }
            catch (Exception ex)
            {
                Logger.Warn($"[Lifecycle] Observer callback failed in {phase}: {ex.Message}");
                DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(
                    ex,
                    "ritsulib_lifecycle_observer");
            }
        }

        private static LifecycleTopic<TEvent> GetLifecycleTopic<TEvent>()
            where TEvent : IFrameworkLifecycleEvent
        {
            return (LifecycleTopic<TEvent>)LifecycleTopics.GetOrAdd(
                LifecycleEventTypeCache<TEvent>.EventType,
                static _ => new LifecycleTopic<TEvent>()
            );
        }

        private sealed record DeferredContentPackRegistration(
            string ModId,
            Action<ModContentPackContext> Apply,
            string? Description);

        private readonly record struct ReplayableLifecycleEntry(long Sequence, IFrameworkLifecycleEvent Event);

        private sealed class ReplayBufferedHandler<TEvent>(Action<TEvent> inner)
            where TEvent : IFrameworkLifecycleEvent
        {
            private readonly Lock _gate = new();
            private List<TEvent>? _buffered;
            private bool _buffering = true;
            private FrameworkLifecycleSubscription? _subscription;

            public void BindSubscription(FrameworkLifecycleSubscription subscription)
            {
                _subscription = subscription;
            }

            public void OnLiveEvent(TEvent evt)
            {
                if (Volatile.Read(ref _buffering))
                    lock (_gate)
                    {
                        if (_buffering)
                        {
                            (_buffered ??= []).Add(evt);
                            return;
                        }
                    }

                if (_subscription?.IsDisposed == true)
                    return;

                inner(evt);
            }

            public void ReplayAndDrain(TEvent replayEvent)
            {
                if (_subscription?.IsDisposed != true)
                    SafeNotify(inner, replayEvent, LifecycleEventTypeCache<TEvent>.EventName);

                while (true)
                {
                    List<TEvent>? batch;
                    lock (_gate)
                    {
                        if (_subscription?.IsDisposed == true || _buffered is not { Count: > 0 })
                        {
                            _buffered = null;
                            Volatile.Write(ref _buffering, false);
                            return;
                        }

                        batch = _buffered;
                        _buffered = null;
                    }

                    foreach (var evt in batch)
                    {
                        if (_subscription?.IsDisposed == true)
                        {
                            lock (_gate)
                            {
                                _buffered = null;
                                Volatile.Write(ref _buffering, false);
                            }

                            return;
                        }

                        SafeNotify(inner, evt, LifecycleEventTypeCache<TEvent>.EventName);
                    }
                }
            }
        }

        private sealed class ReplayBufferedObserver(ILifecycleObserver inner) : ILifecycleObserver
        {
            private readonly Lock _gate = new();
            private List<IFrameworkLifecycleEvent>? _buffered;
            private bool _buffering = true;
            private FrameworkLifecycleSubscription? _subscription;

            public void BindSubscription(FrameworkLifecycleSubscription subscription)
            {
                _subscription = subscription;
            }

            public void OnEvent(IFrameworkLifecycleEvent evt)
            {
                if (Volatile.Read(ref _buffering))
                    lock (_gate)
                    {
                        if (_buffering)
                        {
                            (_buffered ??= []).Add(evt);
                            return;
                        }
                    }

                if (_subscription?.IsDisposed == true)
                    return;

                inner.OnEvent(evt);
            }

            public void ReplayAndDrain(IFrameworkLifecycleEvent[] replayEvents)
            {
                foreach (var evt in replayEvents)
                {
                    if (_subscription?.IsDisposed == true)
                        break;

                    SafeNotify(inner, evt, evt.GetType().Name);
                }

                while (true)
                {
                    List<IFrameworkLifecycleEvent>? batch;
                    lock (_gate)
                    {
                        if (_subscription?.IsDisposed == true || _buffered is not { Count: > 0 })
                        {
                            _buffered = null;
                            Volatile.Write(ref _buffering, false);
                            return;
                        }

                        batch = _buffered;
                        _buffered = null;
                    }

                    foreach (var evt in batch)
                    {
                        if (_subscription?.IsDisposed == true)
                        {
                            lock (_gate)
                            {
                                _buffered = null;
                                Volatile.Write(ref _buffering, false);
                            }

                            return;
                        }

                        SafeNotify(inner, evt, evt.GetType().Name);
                    }
                }
            }
        }

        private static class LifecycleEventTypeCache<TEvent>
            where TEvent : IFrameworkLifecycleEvent
        {
            // ReSharper disable StaticMemberInGenericType
            public static readonly Type EventType = typeof(TEvent);
            public static readonly string EventName = EventType.Name;
            public static readonly bool SupportsTypedDispatch = EventType.IsValueType || EventType.IsSealed;

            public static readonly bool IsReplayable =
                typeof(IReplayableFrameworkLifecycleEvent).IsAssignableFrom(EventType);

            public static readonly bool InvalidatesProfileDataReady = EventType == typeof(ProfileDataInvalidatedEvent);
            // ReSharper restore StaticMemberInGenericType
        }

        private sealed class LifecycleTopic<TEvent>
            where TEvent : IFrameworkLifecycleEvent
        {
            private Action<TEvent>[] _handlers = [];

            public Action<TEvent>[] ReadSnapshot()
            {
                return Volatile.Read(ref _handlers);
            }

            public void Add(Action<TEvent> handler)
            {
                while (true)
                {
                    var snapshot = Volatile.Read(ref _handlers);
                    var updated = AppendItem(snapshot, handler);

                    if (ReferenceEquals(Interlocked.CompareExchange(ref _handlers, updated, snapshot), snapshot))
                        return;
                }
            }

            public void Remove(Action<TEvent> handler)
            {
                while (true)
                {
                    var snapshot = Volatile.Read(ref _handlers);
                    var updated = RemoveItem(snapshot, handler);

                    if (ReferenceEquals(updated, snapshot))
                        return;

                    if (ReferenceEquals(Interlocked.CompareExchange(ref _handlers, updated, snapshot), snapshot))
                        return;
                }
            }
        }
    }
}
