---
title: "Lifecycle Events"
description: "Subscribe to strongly typed RitsuLib boot, profile, run, combat, card, and unlock notifications without owning custom Harmony patches."
---

# Lifecycle Events

Use RitsuLib's typed lifecycle bus whenever your mod needs to react to game timing—startup, profile switching, run creation, combat turns, card movement, or unlocks—without maintaining your own Harmony patches.

## Subscribing to Events

Every lifecycle event implements `IFrameworkLifecycleEvent` (and exposes `OccurredAtUtc`). Subscribe through `RitsuLibFramework` using the pattern that best matches your handler's lifetime:

#### Persistent handler

```csharp
using STS2RitsuLib;

private static IDisposable? _gameReadySub;

public static void Initialize()
{
    _gameReadySub = RitsuLibFramework.SubscribeLifecycle<GameReadyEvent>(evt =>
    {
        Logger.Info($"Game ready: {evt.Game.Name}");
    });
}
```

#### One-shot handler

```csharp
using STS2RitsuLib;

// Runs at most once, then disposes itself automatically in a finally path.
// Requires a struct or sealed class event type (all built-in events qualify).
RitsuLibFramework.SubscribeLifecycleOnce<MainMenuReadyEvent>(_ =>
{
    Logger.Info("Reached the main menu for the first time.");
});
```

#### Self-disposing handler

```csharp
using STS2RitsuLib;

// Use the (evt, sub) overload when the handler decides when to stop listening.
RitsuLibFramework.SubscribeLifecycle<CombatStartingEvent>((evt, sub) =>
{
    if (!ShouldInspectRun(evt.RunState))
        return;

    PrepareForCombat(evt.RunState);
    sub.Dispose();
});
```

#### Multi-event observer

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

## Replayable State Events

Milestone events that represent persistent startup or profile state implement `IReplayableFrameworkLifecycleEvent`. By default (`replayCurrentState: true`), late subscribers immediately receive the most recent event synchronously before live events continue.

Pass `replayCurrentState: false` whenever you only care about **future** transitions.

```csharp
using STS2RitsuLib;

// Reset temporary run state only when the player returns to the main menu later—
// not immediately if the menu is already open when this feature initializes.
RitsuLibFramework.SubscribeLifecycle<MainMenuReadyEvent>(
    _ => ResetRunSessionCache(),
    replayCurrentState: false);
```

::: warning Watch replayCurrentState on MainMenuReadyEvent and ProfileDataReadyEvent
`MainMenuReadyEvent` and `ProfileDataReadyEvent` are both replayable. If you subscribe while already on the main menu or after profile data has loaded, a default subscription fires synchronously right away. Use `replayCurrentState: false` for reset hooks that should only react to subsequent menu returns or profile switches.
:::

### Built-in Replayable Events

- **Boot & model milestones**: `FrameworkInitializedEvent`, `ModsLoadedEvent`, `EssentialInitializationCompletedEvent`, `DeferredInitializationCompletedEvent`, `ContentRegistrationClosedEvent`, `ModelRegistryInitializedEvent`, `ModelIdsInitializedEvent`, `ModelPreloadingCompletedEvent`
- **Scene & menu milestones**: `GameTreeEnteredEvent`, `GameReadyEvent`, `MainMenuReadyEvent`, `TelemetryStartupSnapshotReadyEvent`
- **Profile & data milestones**: `ProfileServicesInitializedEvent`, `ProfileIdInitializedEvent`, `ProfileSwitchedEvent`, `ProfileDataReadyEvent`

## Event Reference by Stage

| Stage | Events | Notes |
| --- | --- | --- |
| Framework boot | `FrameworkInitializingEvent`, `FrameworkInitializedEvent`, `ModsLoadedEvent` | `ModsLoadedEvent` fires after `ModManager` loads startup mods and before `LocManager` / `ModelDb` init. |
| Initialization & models | `EssentialInitializationStartingEvent`, `EssentialInitializationCompletedEvent`, `DeferredInitializationStartingEvent`, `DeferredInitializationCompletedEvent`, `ContentRegistrationClosedEvent`, `ModelRegistryInitializingEvent`, `ModelRegistryInitializedEvent`, `ModelIdsInitializingEvent`, `ModelIdsInitializedEvent`, `ModelPreloadingStartingEvent`, `ModelPreloadingCompletedEvent` | Register content, keywords, and saved-property names before `ContentRegistrationClosedEvent`. |
| Root node & menu | `GameTreeEnteredEvent`, `GameReadyEvent`, `MainMenuReadyEvent` | `GameReadyEvent` fires once per `NGame` startup after essential init and initial profile/preferences loading. |
| Profiles, saves & data | `ProfileServicesInitializingEvent`, `ProfileServicesInitializedEvent`, `ProfileIdInitializedEvent`, `ProfileSwitchingEvent`, `ProfileSwitchedEvent`, `ProfileDataReadyEvent`, `ProfileDataChangedEvent`, `ProfileDataInvalidatedEvent`, `RunSavingEvent`, `RunSavedEvent`, `ProgressSavingEvent`, `ProgressSavedEvent`, `ProfileDeletingEvent`, `ProfileDeletedEvent` | `ProfileData*` events live in `STS2RitsuLib.Utils.Persistence`. |
| Run & room flow | `RunStartedEvent`, `RunLoadedEvent`, `RunEndedEvent`, `RunCleaningUpEvent`, `GameOverScreenCreatedEvent`, `RoomEnteringEvent`, `RoomEnteredEvent`, `RoomExitedEvent`, `ActEnteringEvent`, `ActEnteredEvent`, `MapGeneratedEvent`, `RewardsScreenContinuingEvent` | `RunCleaningUpEvent` fires immediately before `RunManager.CleanUp` tears down an active run. |
| Run saved data | `RunSavedDataLobbyStagingEvent`, `RunSavedDataPreparingEvent` | Lives in `STS2RitsuLib.RunData`; use `RunSavedDataPreparingEvent` to finalize defaults before snapshot export. |
| Combat & turns | `CombatSetUpEvent`, `CombatStartingEvent`, `CombatEndedEvent`, `CombatVictoryEvent`, `SideTurnStartingEvent`, `SideTurnStartedEvent`, `PlayerTurnStartedEvent`, `SideTurnEndingEvent`, `SideTurnEndedEvent`, `ExtraTurnTakenEvent`, `AttackStartingEvent`, `AttackEndedEvent`, `BlockGainingEvent`, `BlockGainedEvent`, `BlockBrokenEvent`, `BlockClearedEvent`, `CreatureAddedToCombatEvent`, `CurrentHpChangedEvent`, `CreatureDyingEvent`, `CreatureDiedEvent`, `SummonedEvent` | `CombatSetUpEvent` fires after `CombatManager.SetUpCombat` binds combat state and before room-entry relic hooks and `CombatStartingEvent`. |
| Combat resources | `EnergyGainedEvent`, `EnergyResetEvent`, `EnergySpentEvent`, `StarsGainedEvent`, `StarsSpentEvent` | Tracks both energy and star economy changes during combat. |
| Cards & hand flow | `CardPlayingEvent`, `CardPlayedEvent`, `CardAutoPlayingEvent`, `CardEnteredCombatEvent`, `CardGeneratedForCombatEvent`, `CardRemovingEvent`, `CardMovedBetweenPilesEvent`, `HandDrawingEvent`, `CardDrawnEvent`, `HandEmptiedEvent`, `CardDiscardedEvent`, `CardExhaustedEvent`, `ShuffledEvent`, `BeforeFlushEvent`, `CardsFlushedEvent` | `CardsFlushedEvent` provides both `FlushedCards` and `RetainedCards` together. |
| Rewards, shop & rest | `GoldGainedEvent`, `GoldLostEvent`, `PotionProcuredEvent`, `PotionUsingEvent`, `PotionUsedEvent`, `PotionDiscardedEvent`, `RelicObtainedEvent`, `RelicRemovedEvent`, `RewardTakenEvent`, `ItemPurchasedEvent`, `RestSiteHealedEvent`, `RestSiteSmithedEvent` | Covers run-level economy, merchant purchases, and rest-site actions. |
| Timeline & unlocks | `EpochObtainedEvent`, `EpochRevealedEvent`, `UnlockIncrementedEvent` | `EpochRevealedEvent.IsDebug` distinguishes debug reveals from normal progression. |

## Re-entrancy & Payload Notes

- **`CardsFlushedEvent`**: Raised from `Hook.AfterFlush`, carrying both `FlushedCards` and `RetainedCards`.
- **`CombatState`**: Combat lifecycle events expose `ICombatState`.
- **`UnlockIncrementedEvent.PendingEpochId`**: On `0.110.0`+ hosts, reports the score-based epoch granted (or `null` when none remains).

::: danger Do not re-enter RunManager.CleanUp
During `RunCleaningUpEvent`, `evt.RunState` is still readable for teardown and cache cleanup, but subscribers must **never** call `RunManager.CleanUp` re-entrantly from the callback.
:::
