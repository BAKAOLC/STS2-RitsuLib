using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace STS2RitsuLib
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Raised once after <c>ModManager</c> finishes loading all startup mods, before essential game
    ///         initialization (<c>LocManager</c> and <c>ModelDb</c>) begins, and replayed to late subscribers.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <c>ModManager</c> 完成全部启动模组加载后、游戏必要初始化（<c>LocManager</c> 与 <c>ModelDb</c>）
    ///         开始前触发一次，并向后订阅者重放。
    ///     </para>
    /// </summary>
    /// <param name="LoadedModCount">
    ///     <para xml:lang="en">Number of mods currently in the loaded state.</para>
    ///     <para xml:lang="zh-CN">当前处于已加载状态的模组数量。</para>
    /// </param>
    /// <param name="TotalModCount">
    ///     <para xml:lang="en">Total number of discovered mods tracked by <c>ModManager</c>.</para>
    ///     <para xml:lang="zh-CN"><c>ModManager</c> 跟踪到的已发现模组总数。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct ModsLoadedEvent(
        int LoadedModCount,
        int TotalModCount,
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised before essential blocking initialization begins.</para>
    ///     <para xml:lang="zh-CN">在必要的阻塞初始化开始前引发。</para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct EssentialInitializationStartingEvent(
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised after essential initialization completes and replayed to new subscribers.</para>
    ///     <para xml:lang="zh-CN">在必要初始化完成后引发，并向新订阅者重放。</para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct EssentialInitializationCompletedEvent(
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised before deferred initialization starts.</para>
    ///     <para xml:lang="zh-CN">在延迟初始化开始前引发。</para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct DeferredInitializationStartingEvent(
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised after deferred initialization finishes and replayed to new subscribers.</para>
    ///     <para xml:lang="zh-CN">在延迟初始化完成后引发，并向新订阅者重放。</para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct DeferredInitializationCompletedEvent(
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised when content registration closes and no further registrations are expected.</para>
    ///     <para xml:lang="zh-CN">在内容注册关闭且预期不再接受后续注册时引发。</para>
    /// </summary>
    /// <param name="Reason">
    ///     <para xml:lang="en">Human-readable or diagnostic reason token.</para>
    ///     <para xml:lang="zh-CN">供人阅读或用于诊断的原因标记。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct ContentRegistrationClosedEvent(
        string Reason,
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised before the model registry is populated.</para>
    ///     <para xml:lang="zh-CN">在填充模型注册表前引发。</para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct ModelRegistryInitializingEvent(
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised after model-type registration completes, including its diagnostic count.</para>
    ///     <para xml:lang="zh-CN">在模型类型注册完成后引发，并包含用于诊断的数量。</para>
    /// </summary>
    /// <param name="RegisteredModelTypeCount">
    ///     <para xml:lang="en">Number of registered model types.</para>
    ///     <para xml:lang="zh-CN">已注册的模型类型数量。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct ModelRegistryInitializedEvent(
        int RegisteredModelTypeCount,
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised when the model-ID assignment phase starts.</para>
    ///     <para xml:lang="zh-CN">在模型 ID 分配阶段开始时引发。</para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct ModelIdsInitializingEvent(
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised after model IDs are assigned and replayed to new subscribers.</para>
    ///     <para xml:lang="zh-CN">在模型 ID 分配后引发，并向新订阅者重放。</para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct ModelIdsInitializedEvent(
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised before heavy model preloading starts.</para>
    ///     <para xml:lang="zh-CN">在耗时的模型预加载开始前引发。</para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct ModelPreloadingStartingEvent(
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised after model preloading finishes and replayed to new subscribers.</para>
    ///     <para xml:lang="zh-CN">在模型预加载完成后引发，并向新订阅者重放。</para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct ModelPreloadingCompletedEvent(
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised after the root game node enters the scene tree.</para>
    ///     <para xml:lang="zh-CN">在根游戏节点进入场景树后引发。</para>
    /// </summary>
    /// <param name="Game">
    ///     <para xml:lang="en">Root game node instance.</para>
    ///     <para xml:lang="zh-CN">根游戏节点实例。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct GameTreeEnteredEvent(
        NGame Game,
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">
    ///         Raised once per <see cref="NGame" /> startup after all startup mods, essential initialization
    ///         (<c>LocManager</c> / <c>ModelDb</c>), node readiness, and initial profile/progress/preferences loading
    ///         have completed, immediately before entering the main menu or command-line startup target. Replayed to
    ///         late subscribers.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在每次 <see cref="NGame" /> 启动完成全部启动模组加载、必要初始化（<c>LocManager</c> / <c>ModelDb</c>）、
    ///         节点就绪及初始档案/进度/偏好加载后、即将进入主菜单或命令行启动目标之前统一触发一次，并向后订阅者重放。
    ///     </para>
    /// </summary>
    /// <param name="Game">
    ///     <para xml:lang="en">Root game node instance.</para>
    ///     <para xml:lang="zh-CN">根游戏节点实例。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct GameReadyEvent(
        NGame Game,
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">
    ///         Raised after the main-menu node finishes its ready callback and replayed with the most recent occurrence
    ///         to new subscribers. Subscribers that reset active run state on returning to the main menu should pass
    ///         <c>replayCurrentState: false</c>.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在主菜单节点完成其就绪回调后引发，并向新订阅者重放最近一次发生记录。用于在返回主菜单时重置活动本局状态的
    ///         订阅者应传入 <c>replayCurrentState: false</c>。
    ///     </para>
    /// </summary>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct MainMenuReadyEvent(
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised after startup telemetry facts are sampled once and ready to replay following consent.</para>
    ///     <para xml:lang="zh-CN">在启动遥测信息完成一次采样且可在获得授权后重放时引发。</para>
    /// </summary>
    /// <param name="SnapshotAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the persistent startup snapshot was captured.</para>
    ///     <para xml:lang="zh-CN">持久启动快照采样的 UTC 时间戳。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct TelemetryStartupSnapshotReadyEvent(
        DateTimeOffset SnapshotAtUtc,
        DateTimeOffset OccurredAtUtc
    ) : IReplayableFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised when a new run starts.</para>
    ///     <para xml:lang="zh-CN">在新的一局游戏开始时引发。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Active run state.</para>
    ///     <para xml:lang="zh-CN">当前活动的本局状态。</para>
    /// </param>
    /// <param name="IsMultiplayer">
    ///     <para xml:lang="en">Whether the run is multiplayer.</para>
    ///     <para xml:lang="zh-CN">本局是否为多人模式。</para>
    /// </param>
    /// <param name="IsDaily">
    ///     <para xml:lang="en">Whether the run is a daily challenge.</para>
    ///     <para xml:lang="zh-CN">本局是否为每日挑战。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct RunStartedEvent(
        RunState RunState,
        bool IsMultiplayer,
        bool IsDaily,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised after an existing run is loaded from a save.</para>
    ///     <para xml:lang="zh-CN">在从存档加载既有的一局游戏后引发。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Active run state after loading.</para>
    ///     <para xml:lang="zh-CN">加载后的当前活动本局状态。</para>
    /// </param>
    /// <param name="IsMultiplayer">
    ///     <para xml:lang="en">Whether the run is multiplayer.</para>
    ///     <para xml:lang="zh-CN">本局是否为多人模式。</para>
    /// </param>
    /// <param name="IsDaily">
    ///     <para xml:lang="en">Whether the run is a daily challenge.</para>
    ///     <para xml:lang="zh-CN">本局是否为每日挑战。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct RunLoadedEvent(
        RunState RunState,
        bool IsMultiplayer,
        bool IsDaily,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Raised when a run ends through victory, defeat, or abandonment.</para>
    ///     <para xml:lang="zh-CN">在一局游戏因胜利、失败或放弃而结束时引发。</para>
    /// </summary>
    /// <param name="Run">
    ///     <para xml:lang="en">Serializable snapshot of the ended run.</para>
    ///     <para xml:lang="zh-CN">已结束单局的可序列化快照。</para>
    /// </param>
    /// <param name="IsVictory">
    ///     <para xml:lang="en"><see langword="true" /> if the player won.</para>
    ///     <para xml:lang="zh-CN">玩家获胜时为 <see langword="true" />。</para>
    /// </param>
    /// <param name="IsAbandoned">
    ///     <para xml:lang="en"><see langword="true" /> if the run was abandoned.</para>
    ///     <para xml:lang="zh-CN">本局被放弃时为 <see langword="true" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct RunEndedEvent(
        SerializableRun Run,
        bool IsVictory,
        bool IsAbandoned,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">
    ///         Raised immediately before <see cref="RunManager.CleanUp" /> tears down an active run (including
    ///         save-and-quit, disconnect, and post-game-over return to menu). <paramref name="RunState" /> is still
    ///         readable during the callback; subscribers must not re-enter <see cref="RunManager.CleanUp" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <see cref="RunManager.CleanUp" /> 清理活动本局之前立即引发（包含保存并退出、断线退出及结算后返回主菜单）。
    ///         回调期间 <paramref name="RunState" /> 仍可读；订阅者不得重入调用 <see cref="RunManager.CleanUp" />。
    ///     </para>
    /// </summary>
    /// <param name="RunManager">
    ///     <para xml:lang="en">Active run manager performing cleanup.</para>
    ///     <para xml:lang="zh-CN">正在执行清理的当前本局管理器。</para>
    /// </param>
    /// <param name="RunState">
    ///     <para xml:lang="en">Active run state about to be torn down.</para>
    ///     <para xml:lang="zh-CN">即将被清理的当前本局状态。</para>
    /// </param>
    /// <param name="Graceful">
    ///     <para xml:lang="en">Whether cleanup allows graceful multiplayer teardown messages.</para>
    ///     <para xml:lang="zh-CN">此次清理是否允许发送优雅的联机断开消息。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">引发事件时的 UTC 时间戳。</para>
    /// </param>
    public readonly record struct RunCleaningUpEvent(
        RunManager RunManager,
        RunState RunState,
        bool Graceful,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;
}
