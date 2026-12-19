---
title: "Scoped Persistence"
description: "Store global, profile, run-embedded, and per-model mod data safely with ModDataStore, Steam Cloud sync, JSON migrations, RunSavedData, and AttachedState."
---

# Scoped Persistence

RitsuLib provides dedicated storage layers depending on whether data belongs to the player's installation, a game profile, a single run, or an individual live model instance. Picking the right layer upfront avoids broken profile switches, stale caches, and lost multiplayer run state.

## Choosing the Right Storage Layer

| API | Lifetime & Scope | Cloud Sync / Multiplayer | Best for |
| --- | --- | --- | --- |
| `ModDataStore` (`SaveScope.Global`) | JSON file shared by all profiles | Opt-in Steam Cloud sync (enabled by default) | Mod settings, UI preferences, cross-profile stats. |
| `ModDataStore` (`SaveScope.Profile`) | JSON file tied to active game profile | Opt-in Steam Cloud sync (enabled by default); auto-reloads on profile switch | Profile progression, custom unlocks, profile-scoped records. |
| `ModDataStore` (`SaveScope.InMemory`) | Process memory only (never written to disk) | Local process only | Ephemeral caches reusing the `ModDataStore` API. |
| `RunSavedDataStore` | Embedded inside the run snapshot | Persists across save/load and syncs in multiplayer runs/lobbies | Challenge rules, run counters, lobby drafts, per-player run state. |
| `ModelSavedDataStore` | Attached to mutable `AbstractModel` instances | Serialized with the model through run saves | Structured JSON state attached to individual cards, relics, or powers. |
| `SavedAttachedState<TKey, TValue>` | Attached to models participating in `SavedProperties` | Serialized in vanilla `SavedProperties` & net serialization | Lightweight primitive/card fields on vanilla models. |
| `AttachedState<TKey, TValue>` | `ConditionalWeakTable` tied to object GC lifetime | Runtime-only, never persisted | Transient runtime metadata attached to reference objects. |

## Registering Data in `ModDataStore`

Define each persisted concept as a plain JSON-serializable class (`class, new()`) rather than a bare primitive so you can add fields later without breaking existing files. Batch registrations inside `BeginModDataRegistration(...)` so initialization runs once all slots are registered:

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Utils.Persistence;

public sealed class MySettings
{
    public bool Enabled { get; set; } = true;
    public int Volume { get; set; } = 80;
}

public sealed class MyProfileProgress
{
    public int CustomBossesDefeated { get; set; }
}

public static void RegisterData()
{
    using (RitsuLibFramework.BeginModDataRegistration("MyMod"))
    {
        var store = RitsuLibFramework.GetDataStore("MyMod");

        store.Register(
            key: "settings",
            fileName: "settings.json",
            scope: SaveScope.Global,
            defaultFactory: () => new MySettings(),
            autoCreateIfMissing: true);

        store.Register(
            key: "progress",
            fileName: "progress.json",
            scope: SaveScope.Profile,
            defaultFactory: () => new MyProfileProgress(),
            autoCreateIfMissing: true);
    }
}
```

### Steam Cloud Sync Policy

`SaveScope.Global` and `SaveScope.Profile` slots participate in RitsuLib's mod-data Steam Cloud sync by default (`syncToCloud: true`) whenever the player enables mod-data cloud sync. For machine-local caches or logs that should stay on disk locally without syncing to the cloud, pass `syncToCloud: false`:

```csharp
store.Register(
    key: "local_cache",
    fileName: "local_cache.json",
    scope: SaveScope.Global,
    syncToCloud: false,
    defaultFactory: () => new LocalCache(),
    autoCreateIfMissing: true);
```

## Reading, Writing, and Cache-Aware Access

`Get<T>` returns the live backing object and `Modify<T>` mutates it in place. Persisting to disk is explicit via `Save(key)` or `SaveAll()` (unless a higher-level binding such as Mod Settings saves automatically).

```csharp
var store = RitsuLibFramework.GetDataStore("MyMod");

var settings = store.Get<MySettings>("settings");

store.Modify<MySettings>("settings", data =>
{
    data.Volume = 60;
});

store.Save("settings");
```

::: warning Do not cache Get`<T>` results across profile switches
When the player switches or deletes a game profile, `ModDataStore` reloads profile-scoped files and replaces the backing root instances. Holding onto a `Get<T>` reference directly will silently read or mutate a stale object.
:::

Use `CreateCache<T>` for reusable accessors. `ModDataStoreCache<T>` automatically invalidates itself when its entry reloads or `ProfileDataInvalidatedEvent` fires:

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Data;

private static readonly ModDataStoreCache<MyProfileProgress> ProgressCache =
    RitsuLibFramework.GetDataStore("MyMod").CreateCache<MyProfileProgress>("progress");

public static void RecordBossDefeated()
{
    ProgressCache.Modify(data => data.CustomBossesDefeated++);
    ProgressCache.Save();
}

public static int GetBossesDefeated() => ProgressCache.Value.CustomBossesDefeated;
```

When you need to react explicitly to profile data readiness or switches, subscribe to `ProfileDataReadyEvent`, `ProfileDataChangedEvent`, and `ProfileDataInvalidatedEvent` in `STS2RitsuLib.Utils.Persistence`.

## Schema Versioning and Migrations

Keep `key` and `fileName` stable once released. When a breaking JSON layout change cannot be solved by adding nullable or defaulted properties, configure `ModDataMigrationConfig` and supply `IMigration` steps:

```csharp
using System.Text.Json.Nodes;
using STS2RitsuLib.Utils.Persistence;
using STS2RitsuLib.Utils.Persistence.Migration;

public sealed class SettingsV1ToV2Migration : IMigration
{
    public int FromVersion => 1;
    public int ToVersion => 2;

    public bool Migrate(JsonObject data)
    {
        if (data.TryGetPropertyValue("Mute", out var muteNode) && muteNode?.GetValue<bool>() == true)
            data["Volume"] = 0;

        data.Remove("Mute");
        return true;
    }
}

store.Register<MySettings>(
    key: "settings",
    fileName: "settings.json",
    scope: SaveScope.Global,
    defaultFactory: () => new MySettings(),
    autoCreateIfMissing: true,
    migrationConfig: new ModDataMigrationConfig
    {
        CurrentDataVersion = 2,
        MinimumSupportedDataVersion = 1,
    },
    migrations:
    [
        new SettingsV1ToV2Migration(),
    ]);
```

`ModDataMigrationConfig` also accepts an optional `SchemaVersionProperty` override if you need a custom JSON property name for the schema version integer.

## Run-Embedded Data (`RunSavedDataStore`)

Use `RitsuLibFramework.GetRunSavedDataStore(modId)` for state that belongs to a single run: challenge modifiers selected in the start-run lobby, run-scoped counters, draft pools, or per-player state that must survive save/load and multiplayer rejoin.

Register slots early during initialization and store the returned typed handles (`RunSavedData<T>` for run-wide data, `PlayerRunSavedData<T>` for per-player data keyed by `ulong netId` or `Player`):

```csharp
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;
using STS2RitsuLib.RunData;

public sealed class ChallengeRunState
{
    public string? ChallengeId { get; set; }
    public int ElitesKilled { get; set; }
}

public sealed class PlayerRunState
{
    public string? LoadoutId { get; set; }
}

public static class MyRunData
{
    public static RunSavedData<ChallengeRunState> Challenge { get; private set; } = null!;
    public static PlayerRunSavedData<PlayerRunState> PlayerState { get; private set; } = null!;

    public static void Register()
    {
        var runStore = RitsuLibFramework.GetRunSavedDataStore("MyMod");

        Challenge = runStore.Register(
            key: "challenge",
            defaultFactory: () => new ChallengeRunState(),
            options: new RunSavedDataOptions
            {
                SchemaVersion = 1,
                WritePolicy = RunSavedDataWritePolicy.WhenNonDefault,
                SyncLobbyOnChange = true,
            });

        PlayerState = runStore.RegisterPerPlayer(
            key: "player",
            defaultFactory: () => new PlayerRunState(),
            options: new RunSavedDataOptions
            {
                SyncLobbyOnChange = true,
            });
    }
}
```

### Reading, Mutating, Lobby Staging, and Preparing

#### In-run read & mutate

```csharp
public static void RecordEliteKilled(RunState runState)
{
    MyRunData.Challenge.Modify(runState, data =>
    {
        data.ElitesKilled++;
    });
}

public static string? GetPlayerLoadout(RunState runState, ulong netId)
{
    return MyRunData.PlayerState.TryGet(runState, netId, out var data)
        ? data.LoadoutId
        : null;
}
```

#### Start-run lobby staging

```csharp
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;

// Values staged on .Lobby are committed into the run snapshot when the run starts.
// With SyncLobbyOnChange = true, Set/Modify also pushes the local contribution in multiplayer.
public static void SetLobbyChallenge(StartRunLobby lobby, string challengeId)
{
    MyRunData.Challenge.Lobby.Modify(lobby, data =>
    {
        data.ChallengeId = challengeId;
    });
}

public static void SetLocalLoadout(StartRunLobby lobby, string loadoutId)
{
    MyRunData.PlayerState.Lobby.Modify(lobby, lobby.NetService.NetId, data =>
    {
        data.LoadoutId = loadoutId;
    });
}
```

#### Finalize before export

```csharp
using STS2RitsuLib;
using STS2RitsuLib.RunData;

// Subscribe to RunSavedDataPreparingEvent to fill defaults right before the
// authoritative new-run snapshot is exported.
RitsuLibFramework.SubscribeLifecycle<RunSavedDataPreparingEvent>(evt =>
{
    MyRunData.Challenge.Modify(evt.RunState, data =>
    {
        data.ChallengeId ??= "standard";
    });
});
```

`RunSavedDataOptions` supports three write policies via `RunSavedDataWritePolicy`:
- `WhenSet` (default): writes only values explicitly set or modified through the API.
- `WhenNonDefault`: writes values that differ from a newly created default instance.
- `AlwaysWhenRegistered`: writes the slot whenever registered and resolvable for the run.

`RunSavedDataOptions.Migrations` also accepts the same `IMigration` implementations as `ModDataStore` for evolving run-snapshot payloads across versions.

When Slay the Spire 2 writes `.mcr` combat replays via `CombatReplay.Anonymized()`, RitsuLib also propagates an anonymized copy of the run's `RunSavedData` snapshot (remapping per-player `PlayerRunSavedData<T>` keys and scrubbing Steam64 IDs) so combat replays restore run-embedded state accurately without leaking player Steam IDs.

## Per-Model & Attached State

### `AttachedState<TKey, TValue>` (Runtime Only)

Backed by a `ConditionalWeakTable`, `AttachedState<TKey, TValue>` attaches strongly typed runtime state to any reference object without subclassing or boxing. Entries are collected when the key object is garbage-collected, but remember to clear entries manually if a live key object is reused across combats or screens.

### `SavedAttachedState<TKey, TValue>` (Vanilla `SavedProperties` Bridge)

Use `SavedAttachedState<TKey, TValue>` only on models that already serialize through vanilla `SavedProperties` (such as `CardModel` or `RelicModel`):

```csharp
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils;

private static readonly SavedAttachedState<CardModel, int> BonusDamage =
    new("bonus_damage", () => 0);

public static void AddBonus(CardModel card, int delta)
{
    BonusDamage.Update(card, current => current + delta);
}
```

::: warning Registration timing and supported value types
- `SavedAttachedState<TKey, TValue>` must be instantiated **during mod initialization or type discovery**, before RitsuLib finalizes the saved-property net-id cache.
- Supported `TValue` types are strictly `SavedProperties`-compatible types: `int`, `bool`, `string`, `Enum`, `ModelId`, `int[]`, `Enum[]`, `SerializableCard`, `SerializableCard[]`, and `List<SerializableCard>`.
- For structured JSON payloads on mutable `AbstractModel` instances, use `RitsuLibFramework.GetModelSavedDataStore(modId)` (`ModelSavedDataStore`) instead.
:::

### Unknown-Mod Progress Preservation

RitsuLib's save-safety layer (`STS2RitsuLib.Saves.PreservedProgressRecords` and raw progress preservation) automatically captures progress-save records whose model IDs or epochs belong to temporarily disabled mods, keeps them out of runtime logic while suppressing noisy validation warnings, and merges them back cleanly on save so player progression is never lost when toggling mods.
