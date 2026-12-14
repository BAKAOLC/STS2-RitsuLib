---
title: 战斗扩展与次级资源
description: 构建带卡牌支付规划、缺口替代、钩子、战斗 UI 计数器与 SmartFormat 图标的自定义次级战斗资源，并一览 RitsuLib 全部战斗扩展接口。
---

# 战斗扩展与次级资源

`STS2RitsuLib.Combat` 提供了一套完整的**次级战斗资源**（Secondary Resources）框架——适用于模组自定义能量、弹药、充能计数或姿态点数等卡牌支付状态；同时还包含内置玩家资源、攻击命中、治疗、手牌上限、自定义目标、生命条预测与战斗奖励等模块化战斗扩展。

## 注册次级战斗资源

在模组初始化阶段通过 `RitsuLibFramework.GetSecondaryResourceRegistry(modId)` 声明资源定义：

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Combat.SecondaryResources;

var resources = RitsuLibFramework.GetSecondaryResourceRegistry("MyMod");

var charge = resources.Register("charge", new SecondaryResourceDefinition(
    defaultAmount: 0,
    baseMaxAmount: 3,
    turnStartPolicy: SecondaryResourceTurnStartPolicy.ResetToMax,
    persistencePolicy: SecondaryResourcePersistencePolicy.Combat,
    smallIconPath: "res://MyMod/assets/ui/charge_small.png",
    largeIconPath: "res://MyMod/assets/ui/charge_large.png")
{
    ClampToMaxAmount = true,
});
```

- 注册表会把模组内本地 ID（`"charge"`）扩展为稳定的完整资源 ID（`charge.Id`）。后续调用其他 API 时统一传入 `charge.Id`。同一模组重复注册同一 ID 会直接返回首次注册的定义。
- `baseMaxAmount` 可选；没有上限概念的资源保持 `null` 即可。
- 启用 `ClampToMaxAmount` 后，每次写入数量都会受当前经钩子修正后的最大值限制。启用该选项必须提供 `baseMaxAmount`，且 `defaultAmount` 不得高于未修正的最大值。
- 默认本地化约定为 `static_hover_tips` 表中的 `{resourceId}.title` 与 `{resourceId}.description`；仅在需要覆盖默认位置时填写 `locTable`、`titleKey` 或 `descriptionKey`。

## 运行时状态读写（`SecondaryResourceCmd`）

战斗中统一通过 `SecondaryResourceCmd` 查询和修改资源：

```csharp
var current = SecondaryResourceCmd.Get(player, charge.Id);
var max = SecondaryResourceCmd.GetMax(player, charge.Id);

await SecondaryResourceCmd.Gain(player, charge.Id, 1, source: card);
await SecondaryResourceCmd.Lose(player, charge.Id, 1, source: relic);
await SecondaryResourceCmd.Set(player, charge.Id, 2, source: power);
await SecondaryResourceCmd.ClampToMax(player, charge.Id, source: relic);

var spent = await SecondaryResourceCmd.Spend(player, charge.Id, 2, card, source: card);
await SecondaryResourceCmd.Reset(player, charge.Id, toMax: true);
```

::: warning 降低动态上限后应立即调用 ClampToMax
最大值计算（`ModifyMaxSecondaryResource`）本身无副作用，RitsuLib 无法被动监听外部遗物或能力何时修改了上限依赖项。只要某效果可能导致资源上限降低，就应紧接着调用 `SecondaryResourceCmd.ClampToMax(...)`。开启 `ClampToMaxAmount = true` 后，后续的增加、设置、重置及持久化恢复都会在统一的状态写入边界自动钳制。
:::

### 回合开始策略与持久化策略

| `SecondaryResourceTurnStartPolicy` | 回合开始行为 |
| --- | --- |
| `None` | 保持当前数量不变。 |
| `ResetToMax` | 重置为经钩子修正后的最大值（受 `ShouldResetSecondaryResource` 约束）。 |
| `AddMaxToCurrent` | 将经钩子修正后的最大值累加到当前数量。 |
| `Clear` | 设为 `MinAmount` 下限。 |

| `SecondaryResourcePersistencePolicy` | 保存范围 |
| --- | --- |
| `None` | 仅运行时有效，不落盘。 |
| `Combat` | 仅包含在显式请求的战斗快照中，不参与常规单局存档同步。 |
| `Run` | 在同一局游戏中跨战斗持久化保留。 |

## 卡牌费用、可选支付与缺口替代

次级资源已无缝接入 `CardModel.CanPlay`、`SpendResources`、自动出牌记录及回合结束清理流程。

#### 固定费用与 X 费用

通过 `card.SecondaryCosts()` 附加常规固定费用或 X 费用：

```csharp
card.SecondaryCosts()
    .Set(charge.Id, 1)
    .Set(
        charge.Id,
        SecondaryResourceCost.X(),
        SecondaryResourceCostDuration.UntilPlayed);
```

| `SecondaryResourceCostDuration` | 清除时机 |
| --- | --- |
| `Permanent` | 显式替换或清除时 |
| `UntilPlayed` | 卡牌下一次成功打出后 |
| `ThisTurn` | 回合结束清理时 |
| `ThisCombat` | 卡牌战斗实例销毁时 |

#### 具名必需 / 额外 / 可选支付

当一张牌包含多个支付条款、可重复叠加的额外支付或可选加费效果时，使用 `card.SecondaryResourceUses()`：

```csharp
card.SecondaryResourceUses()
    .Require("seven_stars", stars.Id, 7)
    .SpendExtra("seven_stars_bonus", stars.Id, perStackAmount: 2, maxStacks: null)
    .SpendIfAvailable("bonus_charge", charge.Id, 2);
```

在 `OnPlay` 中从本次出牌账本（Ledger）读取结算结果：

```csharp
var ledger = cardPlay.SecondaryResources();

var extraSpent = ledger.ExtraSpentByUse("seven_stars_bonus");
var stacks = ledger.ExtraStacksByUse("seven_stars_bonus");
var totalStarsSpent = ledger.Spent(stars.Id);

if (ledger.Activated("bonus_charge"))
{
    // 触发可选额外效果
}
```

#### 缺口放行与替代支付

必需支付默认在资源不足时阻止出牌；使用 `RequireAllowingShortfall` 可显式允许留下缺口，或使用其他资源补足缺口：

```csharp
card.SecondaryResourceUses()
    .RequireAllowingShortfall(
        "seven_stars",
        stars.Id,
        7,
        resolveShortfall: ctx =>
        {
            var backup = SecondaryResourceCmd.Get(ctx.Player, backupStars.Id);
            if (backup < ctx.Shortfall)
                return SecondaryResourceShortfallResolution.None;

            return SecondaryResourceShortfallResolution.Cover(
                ctx.Shortfall,
                async commit =>
                {
                    await SecondaryResourceCmd.Spend(
                        commit.Player,
                        backupStars.Id,
                        commit.CoveredShortfall,
                        commit.Card,
                        commit.Source);
                });
        },
        onShortfall: async ctx =>
        {
            // 仅对未被替代支付覆盖的剩余缺口执行惩罚
            await ApplyShortfallPenalty(ctx.Card, ctx.Shortfall);
        });
```

从出牌账本读取原始缺口、已补足量与剩余缺口：

```csharp
var ledger = cardPlay.SecondaryResources();
var original = ledger.OriginalShortfallByUse("seven_stars");
var covered = ledger.CoveredShortfallByUse("seven_stars");
var remaining = ledger.ShortfallByUse("seven_stars");
```

### 支付规划不变量

- **优先级与预留顺序**：先结算所有必需条款（含缺口替代），再结算可重复的 `SpendExtra(...)` 完整份数（`perStackAmount` 须为正数且不可为 X，不足一份的余数不会扣除），最后结算 `SpendIfAvailable(...)` 可选条款。
- **条目 ID 唯一性**：同一张牌上的 `SecondaryCosts()`、`SecondaryResourceUses()` 与能力贡献的条目 ID 不得重复（每个 `SecondaryCosts()` 条目等价于以资源 ID 为条目 ID 的必需支付）；若检测到冲突，RitsuLib 会在扣除任何资源前拒绝执行。
- **`CanPlay` 阶段严禁副作用**：`resolveShortfall`、`ResolveSecondaryResourceShortfall(...)` 与 `ModifySecondaryResourceInsufficientPayment(...)` 都会在 `CanPlay` 阶段被反复调用。它们只能只读检查状态并返回非空结果，实际扣除替代资源的逻辑必须写在返回方案的提交回调中。

## 玩法钩子（`ISecondaryResourceHookListener`）

在模型或模型能力上实现 `ISecondaryResourceHookListener`，或通过 `SecondaryResourceHook.RegisterGlobalListener(...)` 注册进程级监听器：

- **数值修正**：`ModifySecondaryResourceGain`、`ModifyMaxSecondaryResource`、`ModifySecondaryResourceCost`、`ModifySecondaryResourceCostLate`（对应原版后置能量费用修正阶段）以及 `ModifySecondaryResourceXValue`。
- **拦截与动态策略**：`ShouldGainSecondaryResource`、`ShouldSpendSecondaryResource`（对必需费用阻止 `CanPlay`，对可选条目使其不激活）、`ShouldResetSecondaryResource`（适用于 `Reset` 与 `ResetToMax`，不适用于 `AddMaxToCurrent` 和 `Clear`）、`ModifySecondaryResourceInsufficientPayment`（例如仅在某遗物生效时返回 `SecondaryResourceInsufficientPayment.AllowPlayWithReplacement(...)`）以及 `ResolveSecondaryResourceShortfall`。
- **提交后回调**：`AfterSecondaryResourceChanged`、`AfterSecondaryResourceSpent`、`AfterSecondaryResourceShortfallPayment` 与 `AfterSecondaryResourceReset`。

## 战斗 UI、悬停提示与图标令牌

### 界面挂载与反馈

- **提前显示**：调用 `AlwaysShowInCombatUi(...)` 或 `AlwaysShowInCombatUiForCharacter(...)` 让资源在尚未获得前即显示在战斗界面。自定义 `RegisterCombatUi(...)` 更新逻辑应通过 `ctx.VisibleDefinitions` 或 `definition.IsVisibleInCombatUi(ctx.Player)` 控制显隐。
- **节点挂载**：`RegisterCombatUi(...)`、`RegisterCardUi(...)` 和 `RegisterMultiplayerPlayerStateUi(...)` 基于节点挂载系统附加自定义 Godot 节点。所有回调彼此隔离，单个回调异常仅记一次警告，不会打断其他 UI 刷新。
- **纯表现变更通知**：使用带 `SecondaryResourceCombatUiChangedHandler` 的 `RegisterCombatUi(...)` 重载，在 UI 刷新后驱动粒子、缩放脉冲等表现反馈：

```csharp
resources.RegisterCombatUi(
    "charge_feedback",
    parent => new MyChargeFeedbackNode(),
    update: ctx => ctx.Node.Refresh(ctx.Player, ctx.VisibleDefinitions),
    changed: ctx =>
    {
        if (ctx.Definition.Id == charge.Id && ctx.Delta > 0)
            ctx.Node.PlayGainFeedback(ctx.Delta, ctx.Source);
    });
```

- **卡牌费用 UI**：在 `RegisterCardUi(...)` 中使用 `NSecondaryResourceCardCostUi`（每个节点绑定一种资源或一个具名条款并显式定位）。如果费用节点刻意摆放在游戏的辉星费用槽中，请设置 `SecondaryResourceCardCostUiStyle.ReserveVanillaStarCostSlot = true`（自定义聚合费用容器则调用 `SecondaryResourceCardUiLayout.ReserveVanillaStarCostSlot(ctx.Parent)`），以保证附魔卡牌保留原版辉星费用附魔标签布局。
- **内置计数器悬停提示**：`NSecondaryResourceIcon` 与 `NSecondaryResourceCounter` 始终使用资源的标题和说明，并向 `LocString` 注入 `Amount`、`HasMaxAmount` 和 `MaxAmount` 变量；自定义位置可传入 `SecondaryResourceIconStyle` 搭配 `HoverTip = SecondaryResourceHoverTipStyle.Default with { ResolveGlobalPosition = ... }`。

::: tip 次级资源悬停提示自动注入原版图标令牌
RitsuLib 会自动为次级资源标题与说明的 `LocString`（驱动 `NSecondaryResourceIcon`、`NSecondaryResourceCounter` 悬停提示，以及 `ModCustomReward` 奖励说明）注入原版标准图标令牌——包括 `{singleStarIcon}` 和 `{energyPrefix}`（支持 `{energyPrefix:energyIcons(1)}`）。你可以在 `static_hover_tips.json` 中自由混用 `{Amount}`、`{MaxAmount}`、`{singleStarIcon}` 与 `{energyPrefix:energyIcons(1)}`。
:::

### 富文本图标与 SmartFormat

| API / 令牌 | 用途 |
| --- | --- |
| `SecondaryResourceText.GetIconTag(resourceId)` | 返回已注册资源的富文本 `[img]...[/img]` 图标标签。 |
| `SecondaryResourceVars.For(name, resourceId, value)` / `ForLocal(...)` | 创建适配 SmartFormat 的 `SecondaryResourceVar` 动态变量。 |
| `{secondaryResource:secondaryResourceIcons(charge,1)}` | 使用完整资源 ID 或无歧义模组内 ID 渲染固定数量的图标。 |
| `{Cost:secondaryResourceIcons(charge)}` | 使用完整资源 ID 或无歧义模组内 ID 按动态变量数值渲染图标。 |

## 其他战斗扩展能力一览

除次级资源外，`STS2RitsuLib.Combat` 还围绕战斗全链路提供了多组轻量扩展点：

| 模块 | 公开入口 | 能力说明 |
| --- | --- | --- |
| **原版能量与辉星** | `IPlayerResourceHookListener`、`PlayerResourceHook.RegisterGlobalListener(...)` | 通过 `AfterPlayerEnergyGained(...)` 与 `AfterPlayerStarsGained(...)` 监听真实获得量及变化前后总量。 |
| **单次攻击命中** | `IAttackHitHookListener`、`AttackHitHook` | 在每次独立命中前后执行异步 `BeforeAttackHit`（可改写单次命中输入）与 `AfterAttackHit`。 |
| **治疗修正** | `IHealHookListener`、`HealHook`、`RitsuLibFramework.RegisterHealHookListener(...)` | 按加法、乘法、终值三阶段修正生物治疗量。 |
| **手牌上限修正** | `IMaxHandSizeModifier` | 通过 `ModifyMaxHandSize` 与 `ModifyMaxHandSizeLate` 调整玩家最大手牌数量。 |
| **自定义目标类型** | `RitsuLibFramework.RegisterSingleTargetType(...)`、`RegisterSingleTargetTypeWithContext(...)`、`RegisterMultiTargetType(...)` | 为卡牌和药水注册自定义 `TargetType` 及其单体/群体目标筛选谓词。 |
| **生命条预测段** | `IHealthBarForecastSource`、`HealthBarForecastRegistry`、`.HealthBarForecast<TSource>()` | 在血条上渲染自定义伤害/效果预测片段（能力模型实现后自动发现，也可全局注册）。 |
| **临时能力模板** | `ModTemporaryPowerTemplate` | 封装在 `LastForXExtraTurns` 个回合后自动撤销的内部能力（暴露 `{ExtraTurns}`），支持增/减益与敌方回合到期。 |
| **自定义与关联奖励** | `ModRewardRegistry`、`ModCustomReward`、`LinkedRewardSets.Create(...)` | 支持安全序列化与多人同步的自定义战斗奖励及关联奖励选择集（如 `ChooseOne`）。 |
| **图标四角额外数字标签** | `IPowerExtraIconAmountLabelsProvider`、`IRelicExtraIconAmountLabelsProvider`、`IIntentExtraCornerAmountLabelsProvider` | 在能力、遗物和敌人意图图标的额外角落显示副计数或富文本标签。 |
