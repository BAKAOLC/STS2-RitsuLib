---
title: "联机自定义校验和"
description: "通过严格对等协商、状态分歧诊断与可选回放校验，将确定性模组状态折叠进原版联机战斗校验和。"
---

# 联机自定义校验和

在《杀戮尖塔 2》多人联机中，原版 `ChecksumTracker` 会在动作完成后对 `NetFullCombatState` 计算校验和，一旦两端不一致就会触发状态分歧（`StateDivergence`）断线。如果模组在 `NetFullCombatState` 之外维护了影响玩法的战斗状态（例如自定义战斗计数、架势状态机或独立资源表），可以通过 `RitsuLibNetChecksums` 将确定性自定义状态统一折叠进原版战斗校验和，而无需修改原版网络消息结构。

## 核心设计保证

1. **无第三方注册时零干扰**：`STS2-RitsuLib`（`"affects_gameplay": false`）自身不注册任何校验和贡献项。当没有第三方影响玩法的模组注册贡献项时，RitsuLib 对入局请求和 `.mcr` 回放文件追加 **0 额外比特/字节**，不拦截任何原版联机，且 `ChecksumTracker.GenerateChecksum` 保持原版行为不变。
2. **严格对等协商**：在进入对局之前（完整覆盖新建联机 `StartRunLobby`、读档联机 `LoadRunLobby` 与重连 `RunLobby`），房主与客户端会严格核对协议版本以及按规范顺序排列的 `(modId, contributionId, schemaVersion)` 清单。任何版本不匹配、清单不一致、载荷畸形或本地能力降级都会在入局阶段 fail-closed 断开（`NetError.ModMismatch`），并在入局失败诊断界面中展示逐项差异。
3. **触发原版断线与分歧定位**：启用后，RitsuLib 会将全部生效贡献项的 64 位规范摘要折叠进原版 32 位校验和，自定义状态分歧将直接触发原版 `StateDivergence` 断线，并在分歧诊断界面、`.zip` 日志包与用户授权的 `StateDivergence` 遥测中呈现逐贡献项、逐字段对比。
4. **与 `.mcr` 战斗回放安全共存**：从不改动 `NetFullCombatState` 的序列化格式；可选自定义回放摘要通过 `CombatReplay` 顶部尾随数据与 `RunSavedData` 统一协调写入，保持与原版及旧版 `.mcr` 回放文件的兼容。

## 注册校验和贡献项

请在自身影响玩法模组（清单中 `"affects_gameplay": true`）的程序集内，于 `[ModInitializer]` 或 `ModsLoadedEvent` 阶段完成注册：

```csharp
using STS2RitsuLib.Networking.Checksums;

public static class MyModChecksums
{
    public static void Register()
    {
        RitsuLibNetChecksums.Register(
            modId: "MyGameplayMod",
            contributionId: "combat_state",
            schemaVersion: 1,
            capture: static (context, writer) =>
            {
                var combatTracker = MyCombatState.TryGet(context.RunState);
                if (combatTracker == null)
                    return;

                writer.WriteInt32("combo_count", combatTracker.ComboCount);
                writer.WriteBool("stance_armed", combatTracker.IsStanceArmed);
                writer.WriteModelId("active_stance", combatTracker.ActiveStance?.Id);

                foreach (var player in context.RunState.Players)
                {
                    var slot = context.FindPlayerIndex(player);
                    writer.WritePlayerIndex($"owner_{slot}", player);
                    writer.WriteInt32($"charges_{slot}", combatTracker.GetCharges(player));
                }
            },
            isReplaySafe: true);
    }
}
```

### 归属校验、冻结时机与结构版本

- **归属校验**：`modId` 必须与已成功加载且声明 `"affects_gameplay": true` 的模组清单 ID 完全一致，且调用程序集必须独占归属于该模组。RitsuLib 保留 ID（`STS2-RitsuLib` 与 `com.ritsukage.sts2-RitsuLib`）不可用于注册。
- **冻结边界**：在模组加载完成（`ModsLoaded`）后、首次联机握手或开局时清单会冻结（`RitsuLibNetChecksums.IsFrozen`）。冻结后调用 `Register` 会抛出 `InvalidOperationException`。仅读取 `IsFrozen`、`HasRegisteredContributions` 或 `GetRegisteredContributions()` 不会触发冻结。
- **`schemaVersion`**：每当增删字段、改名或改变字段语义时，均应递增 `schemaVersion`，确保运行不同模组版本的玩家在大厅握手阶段即被明确拦下，而不是进入战斗后才出现莫名分歧。

## `NetChecksumWriter` 规则与上限

`NetChecksumWriter` 为跨平台与跨对等端的一致性提供严格约束：

- **键序无关**：字段键区分大小写且在同一贡献项内唯一，计算摘要前会按序数排序，因此写入顺序不影响摘要；重复键会抛出 `ArgumentException`。
- **支持的字段类型**：`WriteBool`、`WriteInt32`、`WriteUInt32`、`WriteInt64`、`WriteUInt64`、`WriteString`、`WriteModelId`、`WritePlayerIndex`、`WriteBytes`。有意排除 `float`/`double` 浮点类型，避免跨平台精度或格式差异（请改为整型定点量化）。
- **回调作用域与线程约束**：回调返回后禁止继续使用写入器（抛出 `ObjectDisposedException`），禁止跨线程写入（抛出 `InvalidOperationException`），也禁止在回调内重入调用 `ChecksumTracker`。
- **默认隐私保护**：
  - `WriteString(key, value)` 与 `WriteBytes(key, value)` 默认在分歧诊断中仅保留长度与哈希摘要（`includeValueInDiagnostics: false` / `includePreviewInDiagnostics: false`）。
  - 显式开启预览后，快照在离开本机前就会完成 Steam64 ID、本机路径与控制字符脱敏。
  - `WriteUInt64` 在诊断显示中会自动匿名化 Steam64 范围整数；表示玩家身份时优先使用 `WritePlayerIndex`。

| 上限常量 | 数值 | 说明 |
| :--- | :--- | :--- |
| `RitsuLibNetChecksums.MaxContributions` | `128` | 单次会话允许生效的最大贡献项数量。 |
| `RitsuLibNetChecksums.MaxIdentifierBytes` | `128` | `modId`、`contributionId` 与字段键的最大 UTF-8 字节数。 |
| `RitsuLibNetChecksums.MaxFieldsPerContribution` | `128` | 单个贡献项每次校验最多写入的字段数。 |
| `RitsuLibNetChecksums.MaxStringBytes` | `1024` | 单次 `WriteString` 值的最大 UTF-8 字节数。 |
| `RitsuLibNetChecksums.MaxByteValueLength` | `1024` | 单次 `WriteBytes` 值的最大字节数。 |
| `RitsuLibNetChecksums.MaxBytesPerContribution` | `8192` | 单个贡献项每次校验的规范编码字节上限。 |
| `RitsuLibNetChecksums.MaxTotalBytesPerChecksum` | `65536` | 每次校验中全部贡献项累计的规范编码字节上限。 |

## 回调故障隔离

若某个贡献项回调在捕获期间抛出异常、超出写入上限或触发重入：

- RitsuLib 会记录限流日志与归因到所属模组的诊断条目，并回滚该贡献项已占用的部分字节预算。
- RitsuLib 不会静默跳过该贡献项，而是按 `(modId, contributionId, schemaVersion, faultKind)` 折叠一个确定性故障哨兵摘要，防止出错端与正常端静默分叉。
- 发生分歧时，诊断界面与 `.zip` 诊断包会直接标明该贡献项失败及其故障类型与异常类型。

## 战斗回放（`.mcr`）安全性（`isReplaySafe`）

《杀戮尖塔 2》写入 `replays/latest.mcr` 时会执行 `CombatReplay.Anonymized()`，将玩家 `NetId` 替换为匿名化 ID。RitsuLib 会在 `CombatReplay.Anonymized()` 中传播匿名化后的 `RunSavedData` 快照——将按玩家分槽的 `RunSavedData`（`PlayerRunSavedData<T>`）与内置模组对局 RNG 的玩家键重映射到匿名化 `NetId`，同时对载荷中的 Steam64 ID 执行脱敏——从而让回放保留所需的 `RunSavedData`。但由于玩家 `NetId` 仍会变化，因此：

- `isReplaySafe` 默认为 **`false`**。
- 仅当**全部**生效贡献项都显式声明 `isReplaySafe: true` 且 100% 覆盖 `replay.checksumData` 条目时，RitsuLib 才会在 `.mcr` 回放中写入并校验自定义校验和元数据。
- 仅当你的回调在匿名化 `.mcr` 回放中也能稳定复现完全一致的结果时，才应设置 `isReplaySafe: true`：
  - 使用 `context.FindPlayerIndex(...)` 与 `writer.WritePlayerIndex(...)`，不要写入原始 `Player.NetId`。
  - 如果回调会读取 `RunSavedData`，请使用 `PlayerRunSavedData<T>` 保存按玩家区分的状态（或避免在自定义字段中直接依赖未重映射的非 Steam64 原始 `NetId`），且不要依赖系统时间或进程本地状态。

## 相关文档

- [诊断与版本兼容](/zh-cn/guide/diagnostics-and-compatibility) — 入局失败诊断、状态分歧报告与 `.zip` 诊断包说明。
- [遥测与公开看板](/zh-cn/guide/telemetry-backend) — 用户授权后的 `StateDivergence` 遥测上报说明。
- [联机与网络消息 API 参考](/zh-cn/api/modules/networking) — `RitsuLibNetChecksums`、`NetChecksumContext`、`NetChecksumWriter` 与 `NetChecksumContributionDescriptor` 的完整 XML 文档。
