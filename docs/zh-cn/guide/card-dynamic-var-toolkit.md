---
title: 卡牌、动态变量与牌堆
description: 编写计算型卡牌动态变量与悬停提示，使用出牌、转化与本回合免费钩子、自定义卡牌标签，以及可交互的自定义牌堆与额外手牌区。
---

# 卡牌、动态变量与牌堆

RitsuLib 在卡牌系统上提供了三大核心能力：**计算型动态变量与悬停提示**、**卡牌玩法与表现钩子**，以及**一等公民级的自定义牌堆**（含可直接打出的额外手牌区）。

## 动态变量（`ModCardVars`）

当卡牌描述中的数值会在运行时变化、依赖目标/战斗状态，或需要专属预览计算时，使用 `STS2RitsuLib.Cards.DynamicVars` 中的 `ModCardVars`：

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

public sealed class MyStrike
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
    public override DynamicVarSet DynamicVars => new()
    {
        ModCardVars.Damage(6),
        ModCardVars.Computed("BonusBlock", 3, static card => card?.IsUpgraded == true ? 5 : 3),
    };
}
```

随后在 `cards.json` 中直接引用变量名，例如 `"造成 {Damage:diff()} 点伤害。获得 {BonusBlock} 点格挡。"`。

`ModCardVars` 还为常见原版变量提供强类型工厂（含默认名与具名重载）：`Int`、`String`、`Bool`、`Cards`、`Damage`、`OstyDamage`、`Block`、`Gold`、`Heal`、`HpLoss`、`MaxHp`、`Repeat`、`Forge`、`Summon`、`Energy`、`Stars` 和 `Power<T>`。

### 上下文感知工厂（`ComputedDynamicVarContext`）

当数值同时依赖卡牌、拥有者、单局、战斗、预览模式或目标状态时，使用上下文重载。`Computed`、`ComputedEnergy`、`ComputedStars`、`ComputedPower<T>`、`ComputedPowerAmountGiven<T>`、`ComputedDamage`、`ComputedOstyDamage` 和 `ComputedBlock` 均直接支持该重载：

```csharp
public override DynamicVarSet DynamicVars => new()
{
    ModCardVars.Int("Heat", 2),
    ModCardVars.ComputedDamage(
        "Damage",
        static ctx =>
        {
            var heat = ctx.GetCardIntOrDefault("Heat");
            var targetBonus = ctx.HasTarget && ctx.IsInCombat
                ? ResolveTargetBonus(ctx.CombatState, ctx.Target)
                : 0m;

            return ctx.BaseValue + heat + targetBonus + (ctx.IsUpgraded ? 3m : 0m);
        },
        baseValue: 6),
};
```

实时计算与卡牌预览共用同一个 `ComputedDynamicVarContext`，内置丰富的空值安全快捷属性：

| 分组 | 常用成员 |
| --- | --- |
| **求值模式** | `IsCurrentValue`、`IsPreview`、`IsNormalPreview`、`IsUpgradePreview`、`IsMultiTargetPreview`、`ShouldRunGlobalHooks` |
| **卡牌状态** | `Card`、`ModelOwner`、`IsMutableCard`、`IsCanonicalCard`、`IsUpgraded`、`IsEnchantmentPreview` |
| **拥有者与作用域** | `Player`、`SourceCreature`、`RunState`、`CombatState`、`CardScope`（及对应 `Has...` 属性） |
| **所处环境** | `IsInRun`、`IsInCombat`（可回退到拥有者当前战斗）、`IsCardInCombat`（仅卡牌自身处于战斗作用域时为真） |
| **卡牌变量** | `TryGetCardVar<T>`、`GetRequiredCardVar<T>`、`GetCardBaseValueOrDefault`、`GetCardIntOrDefault`、`EvaluateCardVarOrDefault` |

::: tip 强烈推荐使用 static 工厂委托
动态变量会随卡牌克隆一并复制。使用 `static ctx => ...` 或 `static card => ...` 可以彻底避免委托意外闭包捕获原始卡牌实例。
:::

### 伤害、格挡与预览包装

- **`ComputedDamage` / `ComputedBlock`**：计算出的基础数值会继续经过原版力量、敏捷、易伤、脆弱及附魔预览修正。
- **`ComputedOstyDamage`**：将奥斯蒂视为伤害来源执行预览修正。
- **普通 `Computed`**：不走伤害/格挡钩子，适合计数、倍率或其他独立数值。
- **独立预览委托**：当预览基础值与实卡当前值公式不同、且不想改写为上下文重载时，可传入独立的 preview factory：

```csharp
ModCardVars.ComputedDamage(
    "Damage",
    6,
    static (card, target) => ResolveDamage(card, target),
    static (card, mode, target, runGlobalHooks) => ResolvePreviewDamageBase(card, mode, target));
```

### 能量、辉星与能力层数图标变量

需要借助游戏原生图标格式化器动态渲染数量时，使用对应的计算型图标变量：

```csharp
public override DynamicVarSet DynamicVars => new()
{
    ModCardVars.ComputedEnergy("EnergyGain", 1, static card => ResolveEnergyGain(card)),
    ModCardVars.ComputedStars("StarGain", 1, static card => ResolveStarGain(card)),
    ModCardVars.ComputedPower<StrengthPower>("StrengthPower", 2, static card => ResolveStrength(card)),
};
```

```json
{
  "MY_MOD_CARD_STAR_SURGE.description": "获得{EnergyGain:energyIcons()}。\n获得{StarGain:starIcons()}。\n获得{StrengthPower:diff()}点力量。\n下一张牌耗能变为0{energyPrefix:energyIcons(1)}。"
}
```

`ComputedPower<T>` 保留类型化的 `PowerVar<T>` 结构用于命名与显示，默认不执行能力层数修正钩子；如果该数值表示卡牌即将施加的能力层数并需要与原版 `PowerVar<T>` 一致的预览修正，改用 `ComputedPowerAmountGiven<T>`。

### 动态变量悬停提示与自动图标令牌注入

你可以直接把悬停提示挂在任意 `DynamicVar` 上：

```csharp
ModCardVars.Int("Heat", 2)
    .WithSharedTooltip("MY_MOD_HEAT", "res://MyMod/images/ui/heat.png");
```

`.WithSharedTooltip("MY_MOD_HEAT", ...)` 会从 `static_hover_tips` 读取 `MY_MOD_HEAT.title` 和 `MY_MOD_HEAT.description`，并自动把该变量绑定到两个 `LocString`；如需完全自定义结构，可改用 `.WithTooltip(var => new HoverTip(...))`。

::: tip 悬停提示自动注入原版图标令牌
RitsuLib 会自动为 `.WithTooltip(...)` / `.WithSharedTooltip(...)` 生成的动态变量悬停提示、自定义牌堆悬停提示以及卡牌类型牌匾文本注入原版标准图标令牌——包括 `{singleStarIcon}` 和 `{energyPrefix}`（支持 `{energyPrefix:energyIcons(1)}`）。你可以直接在 `static_hover_tips.json` 中书写这些占位符，无需手工补加变量。
:::

### 安全读取动态变量

当卡牌、遗物或能力需要读取另一张牌的动态变量时，使用 `DynamicVarSet` 扩展方法：

```csharp
var amount = card.DynamicVars.GetIntOrDefault("Damage");
var hasHeat = card.DynamicVars.HasPositiveValue("Heat");
var damageVar = card.DynamicVars.GetRequired<DamageVar>("Damage");
var evaluated = card.DynamicVars.EvaluateValueOrDefault("ComputedDamage", target: target);
```

- `TryGet<T>`、`GetIntOrDefault`、`GetValueOrDefault`、`HasPositiveValue`、`TryComputeValue` 和 `EvaluateValueOrDefault` 在键缺失时不会抛异常。
- `GetRequired<T>` 与 `GetComputedValue` 在缺失或类型不匹配时抛出信息明确的 `KeyNotFoundException`，适合校验必需内容。
- `EvaluateValueOrDefault` 会自动兼容任意 RitsuLib 计算型变量和普通固定变量。

## 卡牌钩子、标签与视觉规则

除动态变量外，RitsuLib 还提供一套围绕卡牌全生命周期的扩展接口：

| 能力 | 入口 API | 说明 |
| --- | --- | --- |
| **出牌前后钩子** | `ICardOnPlayHookListener` / `CardOnPlayHook` | 在模型或能力上直接实现（进程级可使用 `RitsuLibFramework.RegisterCardOnPlayHookListener`）。`BeforeCardOnPlay` 返回 `true` 可跳过卡牌自身的 `OnPlay`，但保留 `OnPlayWrapper`、附魔与 `AfterCardOnPlay` 流程。 |
| **本回合剩余时间免费** | `card.SetToFreeForRestOfTurn()` | 将卡牌的固定能量、辉星和已注册次级资源费用在本回合**后续每次打出**时均置为 `0`（区别于原版打出一次即失效的 `SetToFreeThisTurn`）；X 费用保持原版行为。 |
| **卡牌转化监听** | `RitsuLibFramework.GetCardTransformRegistry(modId)` | 按原牌/目标牌类型对（`.Register<TOriginal, TReplacement>(...)`）或谓词监听 `CardCmd.Transform` 完成事件。 |
| **手牌发光与描边** | `ModCardHandGlowRegistry`、`ModCardHandOutlineRegistry` | 配置金色/红色手牌发光谓词或任意颜色的手牌描边切换规则（也可通过内容包 `.CardHandGlow<T>(...)` / `.CardHandOutline<T>(...)` 注册）。 |
| **自定义卡牌标签** | `ModCardTagRegistry`、`[RegisterOwnedCardTag]`、`.CardTagOwned(...)` | 分配确定性动态 `CardTag` 枚举值并支持安全存档序列化；运行时使用 `card.HasModCardTag(tag)`、`card.AddModCardTag(tag)` 与 `card.RemoveModCardTag(tag)` 操作。 |

## 自定义卡牌牌堆与额外手牌区

RitsuLib 允许模组声明完整的自定义 `CardPile`，自动分配确定性 `PileType`、接入存档持久化、挂载按钮 UI，甚至创建可直接拖曳打出的**额外手牌区（Extra Hand）**。

#### 内容包 / 直接注册表

```csharp
using STS2RitsuLib;
using STS2RitsuLib.CardPiles;

var piles = RitsuLibFramework.GetCardPileRegistry("MyMod");

var archive = piles.RegisterOwned("archive", new ModCardPileSpec
{
    Scope = ModCardPileScope.CombatOnly,
    Style = ModCardPileUiStyle.BottomLeft,
    IconPath = "res://MyMod/images/ui/archive_pile.png",
});

var sideHand = piles.RegisterOwned("side_hand", new ModCardPileSpec
{
    Scope = ModCardPileScope.CombatOnly,
    Style = ModCardPileUiStyle.ExtraHand,
    ExtraHand = new ModCardPileExtraHandSpec
    {
        Direction = ModExtraHandLayoutDirection.Horizontal,
        AllowCardPlay = true,
        Behaviors = ModExtraHandBehavior.ApplyHandTurnEndRules,
    },
});
```

#### CLR 特性

```csharp
using STS2RitsuLib.CardPiles;
using STS2RitsuLib.Interop.AutoRegistration;

[RegisterOwnedCardPile(
    "archive",
    Scope = ModCardPileScope.CombatOnly,
    Style = ModCardPileUiStyle.BottomLeft,
    IconPath = "res://MyMod/images/ui/archive_pile.png")]
public sealed class ArchivePileHandler : IModCardPileHandler
{
    public void OnOpen(ModCardPileOpenContext context)
    {
        // 可选的自定义查看界面；不实现 IModCardPileHandler 时默认打开原版牌堆界面
    }
}
```

### 作用域、界面样式与额外手牌语义

- **生命周期作用域（`ModCardPileScope`）**：
  - `CombatOnly`：附着在 `PlayerCombatState` 上，参与 `AllPiles` 与 `IsCombatPile`，战斗结束后销毁。
  - `RunPersistent`：附着在 `Player` 上，参与 `Player.Piles`，并经由 RitsuLib 单局持久化自动随存档保存。
- **展示样式（`ModCardPileUiStyle`）**：支持 `Headless`（无 UI 控件）、`TopBarDeck`（顶栏牌组按钮旁）、`BottomLeft`（抽牌堆旁）、`BottomRight`（消耗堆旁）以及 `ExtraHand`（可交互额外手牌容器）。
- **额外手牌配置（`ModCardPileExtraHandSpec`）**：
  - `AllowCardPlay = true` 时，牌堆中的卡牌直接接入原版目标选择、行动队列、费用显示、资源支付与目标去向流程。
  - 通过 `Behaviors` 标志位（`ModExtraHandBehavior.ApplyHandTurnEndRules`、`FlushWithHand` 或 `FullHand`）按需启用回合结束手牌效果、虚无处理与弃牌清理。
  - 额外手牌中的卡牌**永远不会**占用原版最大手牌上限，也不会压缩正常抽牌容量。
- **悬停提示与本地化**：标题、说明和空牌堆提示从 `static_hover_tips.json` 按 `"{id}.title"`、`"{id}.description"` 和 `"{id}.empty"` 读取（`{id}` 为限定后的牌堆 ID）。RitsuLib 会自动向牌堆悬停提示注入 `{singleStarIcon}` 和 `{energyPrefix}` 标准图标令牌。
- **运行时互转**：使用 `pileId.GetModCardPileType()` 与 `pileType.GetModCardPileId()` 在限定 ID 与 `PileType` 之间转换。
