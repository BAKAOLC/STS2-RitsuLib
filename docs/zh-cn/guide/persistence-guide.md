---
title: "持久化与数据迁移"
description: "使用 ModDataStore、Steam 云同步、JSON 架构迁移、RunSavedData 与 AttachedState 安全地持久化全局、档案、单局及模型级模组数据。"
---

# 持久化与数据迁移

RitsuLib 按照数据的生命周期与归属范围（全局设置、档案进度、单局、单个模型实例或纯内存状态）提供了分层的持久化方案。在设计初期选对存储层，可以从根源避免切换档案读到脏引用、多人重连丢数据或结构升级坏档。

## 存储层选型对比

| API | 作用域与生命周期 | 云同步 / 联机支持 | 适用场景 |
| --- | --- | --- | --- |
| `ModDataStore`（`SaveScope.Global`） | 所有游戏档位共享的 JSON 文件 | 默认参与 RitsuLib Steam 云同步（可关闭） | 模组设置、界面偏好、跨档位统计。 |
| `ModDataStore`（`SaveScope.Profile`） | 绑定当前游戏档位的 JSON 文件 | 默认参与云同步；切换档位时自动保存旧档并重载新档 | 档位进度、自定义解锁、分档位记录。 |
| `ModDataStore`（`SaveScope.InMemory`） | 仅驻留当前进程内存，不写盘 | 仅本进程 | 需要复用 `ModDataStore` API 的临时缓存。 |
| `RunSavedDataStore` | 嵌入单局存档快照 | 随单局读/写盘及多人大厅/局内同步一起流转 | 开局挑战参数、单局计数器、草稿状态、按玩家区分的局内数据。 |
| `ModelSavedDataStore` | 挂载到可变 `AbstractModel` 实例 | 随模型参与单局存档序列化 | 挂载在单张卡牌、遗物或能力上的结构化 JSON 数据。 |
| `SavedAttachedState<TKey, TValue>` | 挂载到参与原版 `SavedProperties` 序列化的模型 | 直接写入原版 `SavedProperties` 与联机属性表 | 轻量基础类型或卡牌字段附加到原版模型。 |
| `AttachedState<TKey, TValue>` | 基于 `ConditionalWeakTable`，随对象 GC 回收 | 纯运行时，不持久化 | 挂在任意引用对象上的临时运行时状态。 |

## 在 `ModDataStore` 中注册数据

每个持久化概念都应定义为一个普通可 JSON 序列化的 `class`（满足 `class, new()` 约束），不要直接保存裸基础类型，方便未来无痛新增字段。建议把同一模组的注册集中放进 `BeginModDataRegistration(...)` 作用域中，待整批注册完成后统一初始化：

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

### Steam 云同步策略

当玩家启用 RitsuLib 的模组数据 Steam Cloud 同步时，`SaveScope.Global` 与 `SaveScope.Profile` 槽位默认会参与云同步（`syncToCloud: true`）。如果某个文件只需要保存在本地磁盘而不应上传到云端（例如机器本地缓存），显式传入 `syncToCloud: false`：

```csharp
store.Register(
    key: "local_cache",
    fileName: "local_cache.json",
    scope: SaveScope.Global,
    syncToCloud: false,
    defaultFactory: () => new LocalCache(),
    autoCreateIfMissing: true);
```

## 读写操作与缓存感知访问

`Get<T>` 返回当前活动的底层对象，`Modify<T>` 在原地修改该对象。落盘默认是显式的，需要调用 `Save(key)` 或 `SaveAll()`（设置页等上层绑定会自动替你调用保存）。

```csharp
var store = RitsuLibFramework.GetDataStore("MyMod");

var settings = store.Get<MySettings>("settings");

store.Modify<MySettings>("settings", data =>
{
    data.Volume = 60;
});

store.Save("settings");
```

::: warning 切勿把 Get`<T>` 返回值长期缓存为静态字段
玩家切换或删除游戏档位时，`ModDataStore` 会重新加载档位文件并替换根对象实例。长期持有 `Get<T>` 的裸引用会导致静默读写已过期的旧对象。
:::

需要复用访问器时，请通过 `CreateCache<T>` 创建 `ModDataStoreCache<T>`。它会在底层条目重载或 `ProfileDataInvalidatedEvent` 触发时自动失效，并在下次访问 `.Value` 时重新拉取最新实例：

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

若模组需要显式响应档案数据的就绪、切换或失效，可订阅 `STS2RitsuLib.Utils.Persistence` 命名空间下的 `ProfileDataReadyEvent`、`ProfileDataChangedEvent` 与 `ProfileDataInvalidatedEvent`。

## 架构版本控制与数据迁移

发布后应保持 `key` 和 `fileName` 稳定。当 JSON 结构发生破坏性变更、无法靠新增可空或带默认值的属性兼容旧文件时，配置 `ModDataMigrationConfig` 并提供 `IMigration` 迁移步骤：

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

如需自定义存储整数版本号的 JSON 字段名，可在 `ModDataMigrationConfig` 中指定 `SchemaVersionProperty`。

## 单局嵌入数据（`RunSavedDataStore`）

对于隶属于某一局游戏的状态——如开局大厅选定的挑战参数、单局计数器、草稿状态，或需要在保存/读档与多人重连后保持一致的玩家数据——使用 `RitsuLibFramework.GetRunSavedDataStore(modId)`。

尽早注册槽位并保存好返回的强类型句柄：`RunSavedData<T>` 表示整局共享值，`PlayerRunSavedData<T>` 表示按玩家 `ulong netId`（或 `Player`）分别存储的值：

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

### 局内读写、大厅暂存与快照前补全

#### 局内读写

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

#### 开局大厅暂存

```csharp
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;

// 通过 .Lobby 写入的暂存值会在新对局开始时提交进单局快照。
// 开启 SyncLobbyOnChange = true 后，Set / Modify 还会自动在多人模式推送本机贡献。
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

#### 快照导出前定稿

```csharp
using STS2RitsuLib;
using STS2RitsuLib.RunData;

// 在权威端导出新对局快照前补齐默认值或最终计算值。
RitsuLibFramework.SubscribeLifecycle<RunSavedDataPreparingEvent>(evt =>
{
    MyRunData.Challenge.Modify(evt.RunState, data =>
    {
        data.ChallengeId ??= "standard";
    });
});
```

`RunSavedDataOptions.WritePolicy` 支持三种写入策略（`RunSavedDataWritePolicy`）：
- `WhenSet`（默认）：仅写入通过 API 显式设置或修改过的值。
- `WhenNonDefault`：仅当值与新建默认实例不同时写入。
- `AlwaysWhenRegistered`：只要槽位已注册且可解析就始终写入。

`RunSavedDataOptions.Migrations` 同样复用 `IMigration` 接口，支持单局存档载荷的跨版本演进。

当《杀戮尖塔 2》通过 `CombatReplay.Anonymized()` 写入 `.mcr` 战斗回放时，RitsuLib 也会随回放传播匿名化后的 `RunSavedData` 快照（自动重映射 `PlayerRunSavedData<T>` 玩家键并对 Steam64 ID 脱敏），使战斗回放能够在不泄露玩家 Steam ID 的前提下正确恢复单局嵌入数据。

## 模型级与附加状态

### `AttachedState<TKey, TValue>`（纯运行时）

基于 `ConditionalWeakTable` 实现，可在不继承、不装箱的前提下为任意引用对象挂载强类型运行时状态。条目会随键对象的 GC 自动回收；但如果存活中的键对象会被复用于新一局、新战斗或新界面绑定，调用方需手动清理。

### `SavedAttachedState<TKey, TValue>`（接入原版 `SavedProperties`）

仅适用于原本就经过原版 `SavedProperties` 序列化的模型（如 `CardModel`、`RelicModel`）：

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

::: warning 注册时机与支持的值类型限制
- `SavedAttachedState<TKey, TValue>` 必须在**模组初始化或类型发现阶段**创建，早于原版保存属性联机 ID 缓存定稿；过晚注册会抛出 `InvalidOperationException`。
- 允许的 `TValue` 仅限于 `SavedProperties` 兼容类型：`int`、`bool`、`string`、`Enum`、`ModelId`、`int[]`、`Enum[]`、`SerializableCard`、`SerializableCard[]` 与 `List<SerializableCard>`。
- 若需在可变 `AbstractModel` 实例上存储复杂 JSON 载荷，请改用 `RitsuLibFramework.GetModelSavedDataStore(modId)`（`ModelSavedDataStore`）。
:::

### 停用模组时的进度存档保护

RitsuLib 的存档保护层（`STS2RitsuLib.Saves.PreservedProgressRecords` 与原始进度保留机制）会自动捕获当前未加载模组遗留在进度存档中的角色、卡牌、遭遇、历史节点与成就记录：既避免它们干扰运行时逻辑和产生大量反序列化警告，又在保存进度时原样写回，防止玩家临时开关模组导致旧进度丢失。
