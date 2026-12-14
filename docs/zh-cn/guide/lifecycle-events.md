---
title: "生命周期事件"
description: "通过强类型事件总线订阅启动、档案、单局、战斗、卡牌与解锁时机，避免为常见游戏节点维护自定义 Harmony 补丁。"
---

# 生命周期事件

当模组只需要响应游戏运行时机（启动完成、档案切换、新局开始、回合流转、出牌或解锁），而不需要改写原版方法实现时，应优先使用 RitsuLib 提供的强类型生命周期事件总线，而不是自行维护 Harmony 补丁。

## 订阅方式

所有生命周期事件都实现 `IFrameworkLifecycleEvent`（并携带 `OccurredAtUtc` 时间戳）。根据回调的生命周期，在 `RitsuLibFramework` 上选择合适的订阅方式：

#### 常驻订阅

```csharp
using STS2RitsuLib;

private static IDisposable? _gameReadySub;

public static void Initialize()
{
    _gameReadySub = RitsuLibFramework.SubscribeLifecycle<GameReadyEvent>(evt =>
    {
        Logger.Info($"游戏就绪：{evt.Game.Name}");
    });
}
```

#### 一次性订阅

```csharp
using STS2RitsuLib;

// 最多执行一次，并在 finally 路径自动释放订阅、移除回调。
// 要求事件类型为 struct 或 sealed class（所有内置事件均满足）。
RitsuLibFramework.SubscribeLifecycleOnce<MainMenuReadyEvent>(_ =>
{
    Logger.Info("首次进入主菜单。");
});
```

#### 按条件自退订

```csharp
using STS2RitsuLib;

// 需要由回调自行决定何时退订时，使用带 IDisposable 参数的重载。
RitsuLibFramework.SubscribeLifecycle<CombatStartingEvent>((evt, sub) =>
{
    if (!ShouldInspectRun(evt.RunState))
        return;

    PrepareForCombat(evt.RunState);
    sub.Dispose();
});
```

#### 多事件观察者

```csharp
using STS2RitsuLib;

public sealed class RunAuditObserver : ILifecycleObserver
{
    public void OnEvent(IFrameworkLifecycleEvent evt)
    {
        switch (evt)
        {
            case RunStartedEvent started:
                OnRunStarted(started);
                break;
            case RunCleaningUpEvent cleaningUp:
                OnRunCleaningUp(cleaningUp);
                break;
        }
    }
}

var subscription = RitsuLibFramework.SubscribeLifecycle(new RunAuditObserver());
```

## 可重放状态事件与 `replayCurrentState`

代表阶段性里程碑或当前状态的事件实现了 `IReplayableFrameworkLifecycleEvent`。在默认行为下（`replayCurrentState: true`），如果该事件已经发生过，后注册的订阅者会在订阅时**同步**收到最近一次事件，然后再继续接收后续实时事件。

如果回调只应响应**未来**的状态变化，务必显式传入 `replayCurrentState: false`：

```csharp
using STS2RitsuLib;

// 仅在玩家之后返回主菜单时清理局内缓存；如果注册时本就处于主菜单，则不立即触发。
RitsuLibFramework.SubscribeLifecycle<MainMenuReadyEvent>(
    _ => ResetRunSessionCache(),
    replayCurrentState: false);
```

::: warning 警惕 MainMenuReadyEvent 与 ProfileDataReadyEvent 的同步重放
`MainMenuReadyEvent` 和 `ProfileDataReadyEvent` 均为可重放事件。若你的功能在主菜单已打开或档案已就绪之后才订阅它们，默认 `replayCurrentState: true` 会导致回调立刻同步执行一次。用于“重置状态”或“仅响应下次切换”的处理器请明确指定 `replayCurrentState: false`。
:::

### 内置可重放事件一览

- **启动与模型阶段**：`FrameworkInitializedEvent`、`ModsLoadedEvent`、`EssentialInitializationCompletedEvent`、`DeferredInitializationCompletedEvent`、`ContentRegistrationClosedEvent`、`ModelRegistryInitializedEvent`、`ModelIdsInitializedEvent`、`ModelPreloadingCompletedEvent`
- **节点与主菜单**：`GameTreeEnteredEvent`、`GameReadyEvent`、`MainMenuReadyEvent`、`TelemetryStartupSnapshotReadyEvent`
- **档案与数据就绪**：`ProfileServicesInitializedEvent`、`ProfileIdInitializedEvent`、`ProfileSwitchedEvent`、`ProfileDataReadyEvent`

## 按阶段分类的事件参考

| 阶段 | 事件类型 | 说明 |
| --- | --- | --- |
| 框架启动 | `FrameworkInitializingEvent`、`FrameworkInitializedEvent`、`ModsLoadedEvent` | `ModsLoadedEvent` 在 `ModManager` 完成全部启动模组加载后、`LocManager` / `ModelDb` 初始化前触发。 |
| 初始化与模型 | `EssentialInitializationStartingEvent`、`EssentialInitializationCompletedEvent`、`DeferredInitializationStartingEvent`、`DeferredInitializationCompletedEvent`、`ContentRegistrationClosedEvent`、`ModelRegistryInitializingEvent`、`ModelRegistryInitializedEvent`、`ModelIdsInitializingEvent`、`ModelIdsInitializedEvent`、`ModelPreloadingStartingEvent`、`ModelPreloadingCompletedEvent` | 内容包、关键词与持久化属性名应在 `ContentRegistrationClosedEvent` 之前完成注册。 |
| 根游戏节点与菜单 | `GameTreeEnteredEvent`、`GameReadyEvent`、`MainMenuReadyEvent` | `GameReadyEvent` 在每次 `NGame` 启动完成必要初始化与初始档案/偏好加载后统一触发一次。 |
| 档案、存档与数据 | `ProfileServicesInitializingEvent`、`ProfileServicesInitializedEvent`、`ProfileIdInitializedEvent`、`ProfileSwitchingEvent`、`ProfileSwitchedEvent`、`ProfileDataReadyEvent`、`ProfileDataChangedEvent`、`ProfileDataInvalidatedEvent`、`RunSavingEvent`、`RunSavedEvent`、`ProgressSavingEvent`、`ProgressSavedEvent`、`ProfileDeletingEvent`、`ProfileDeletedEvent` | `ProfileData*` 事件位于 `STS2RitsuLib.Utils.Persistence` 命名空间。 |
| 单局与房间流转 | `RunStartedEvent`、`RunLoadedEvent`、`RunEndedEvent`、`RunCleaningUpEvent`、`GameOverScreenCreatedEvent`、`RoomEnteringEvent`、`RoomEnteredEvent`、`RoomExitedEvent`、`ActEnteringEvent`、`ActEnteredEvent`、`MapGeneratedEvent`、`RewardsScreenContinuingEvent` | `RunCleaningUpEvent` 在 `RunManager.CleanUp` 清理当前单局前立即触发（涵盖保存退出、断线及结算后返回菜单）。 |
| 单局保存数据 | `RunSavedDataLobbyStagingEvent`、`RunSavedDataPreparingEvent` | 位于 `STS2RitsuLib.RunData`；可在新局快照导出前通过 `RunSavedDataPreparingEvent` 补全默认值。 |
| 战斗与回合 | `CombatSetUpEvent`、`CombatStartingEvent`、`CombatEndedEvent`、`CombatVictoryEvent`、`SideTurnStartingEvent`、`SideTurnStartedEvent`、`PlayerTurnStartedEvent`、`SideTurnEndingEvent`、`SideTurnEndedEvent`、`ExtraTurnTakenEvent`、`AttackStartingEvent`、`AttackEndedEvent`、`BlockGainingEvent`、`BlockGainedEvent`、`BlockBrokenEvent`、`BlockClearedEvent`、`CreatureAddedToCombatEvent`、`CurrentHpChangedEvent`、`CreatureDyingEvent`、`CreatureDiedEvent`、`SummonedEvent` | `CombatSetUpEvent` 在 `CombatManager.SetUpCombat` 绑定战斗状态后、进房遗物钩子与 `CombatStartingEvent` 之前触发。 |
| 战斗资源 | `EnergyGainedEvent`、`EnergyResetEvent`、`EnergySpentEvent`、`StarsGainedEvent`、`StarsSpentEvent` | 追踪能量与辉星（Stars）的获得、重置与消耗。 |
| 卡牌与手牌流转 | `CardPlayingEvent`、`CardPlayedEvent`、`CardAutoPlayingEvent`、`CardEnteredCombatEvent`、`CardGeneratedForCombatEvent`、`CardRemovingEvent`、`CardMovedBetweenPilesEvent`、`HandDrawingEvent`、`CardDrawnEvent`、`HandEmptiedEvent`、`CardDiscardedEvent`、`CardExhaustedEvent`、`ShuffledEvent`、`BeforeFlushEvent`、`CardsFlushedEvent` | `CardsFlushedEvent` 会同时给出 `FlushedCards` 与 `RetainedCards`。 |
| 奖励、商店与营火 | `GoldGainedEvent`、`GoldLostEvent`、`PotionProcuredEvent`、`PotionUsingEvent`、`PotionUsedEvent`、`PotionDiscardedEvent`、`RelicObtainedEvent`、`RelicRemovedEvent`、`RewardTakenEvent`、`ItemPurchasedEvent`、`RestSiteHealedEvent`、`RestSiteSmithedEvent` | 覆盖局内经济、商人购买、药水使用与休息处锻造/治疗。 |
| 时间线与解锁 | `EpochObtainedEvent`、`EpochRevealedEvent`、`UnlockIncrementedEvent` | `EpochRevealedEvent.IsDebug` 可区分调试揭示与正常解锁流程。 |

## 载荷说明与重入约束

- **`CardsFlushedEvent`**：由 `Hook.AfterFlush` 触发，同时提供被清空的 `FlushedCards` 与被保留的 `RetainedCards`。
- **`CombatState`**：战斗生命周期事件中的状态字段为 `ICombatState`。
- **`UnlockIncrementedEvent.PendingEpochId`**：在 `0.110.0` 及以上宿主版本中表示本次按分数授予的历史节点 ID（无剩余时为 `null`）。

::: danger 禁止在 RunCleaningUpEvent 中重入 RunManager.CleanUp
`RunCleaningUpEvent` 回调执行时，`evt.RunState` 仍可安全读取以清理缓存或释放状态，但订阅者**绝不能**在回调内再次调用 `RunManager.CleanUp`，否则会引发重入清理错误。
:::
