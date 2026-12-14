---
title: "SmartFormat 与占位符解析"
description: "深入理解 STS2 LocString 占位符解析顺序、RitsuLib 原版图标与卡牌令牌对齐、StandardIconLocStringSource 自动回退以及自定义 SmartFormat 扩展。"
---

# SmartFormat 与占位符解析

《杀戮尖塔 2》的模型标题、描述、悬停提示和事件选项统一经由 `LocString` 与 SmartFormat 管线渲染。RitsuLib 在完全兼容原版语义的前提下，为各类模组扩展面补齐了标准图标与卡牌上下文令牌，同时开放了可复用的 SmartFormat `IFormatter` 与 `ISource` 注册能力。

## `LocString` 占位符解析链路

1. **模板查找（`LocTable`）**

   `LocString` 先从所属本地化表读取原始模板字符串——既可以是原版游戏表（`cards`、`relics`、`card_keywords`、`static_hover_tips` 等），也可以是通过 `I18NLocTableBridge` 注册的虚拟表；非英语环境下缺失键会自动回退至 `eng`。

2. **显式变量绑定（`LocString.Variables`）**

   所属模型或 RitsuLib 显示层将 `DynamicVars`、卡牌上下文变量（`IfUpgraded`、`IsOstyAlive`、`OnTable`、`InCombat`、`IsTargeting`、`TargetType`、`GainsBlock`）以及标准图标令牌（`singleStarIcon`、`energyPrefix`，并同步填充 `EnergyVar.ColorPrefix`）绑定到 `LocString.Variables`。

3. **SmartFormat `ISource` 选择器求值**

   `LocManager` 持有的 `SmartFormatter` 依次解析每个占位符名称。显式绑定在 `LocString.Variables` 中的变量始终优先匹配；若未显式提供，则交由已注册的 `ISource` 扩展处理——包括 RitsuLib 自动注入的 `StandardIconLocStringSource`（负责 `{singleStarIcon}` 与 `{energyPrefix}` 兜底）。

4. **SmartFormat `IFormatter` 与 BBCode 渲染**

   `diff()`、`energyIcons(...)`、`starIcons()`、`show:...` 等原版格式化器以及模组注册的自定义 `IFormatter` 将选中值格式化为最终文本，再由引擎渲染 `[gold]`、`[blue]`、`[green]`、`[red]`、`[img]` 等 BBCode 标签。

## 原版标准图标与卡牌上下文令牌对照

原版卡牌与模型广泛依赖一组共享令牌。过去模组在悬停提示、次级资源或自定义奖励里经常遇到图标丢失或格式化报错；现在 RitsuLib 已将其全面对齐原版行为：

| 令牌 / 属性 | 原版语义 | RitsuLib 提供的保障 |
| --- | --- | --- |
| `{singleStarIcon}` | 辉星图标精灵（`[img]res://images/packed/sprite_fonts/star_icon.png[/img]`） | 在全部 RitsuLib 显示面显式注入，同时由 `StandardIconLocStringSource` 提供全局回退。 |
| `{energyPrefix}` / `{energyPrefix:energyIcons(N)}` | 对应角色/牌池配色的能量图标前缀 | 在绑定模型的显示面上自动调用 `EnergyIconHelper.GetPrefix(...)` 解析；无模型上下文时由 `StandardIconLocStringSource` 回退为 `""`。 |
| `EnergyVar.ColorPrefix` | 决定 `{Energy:energyIcons()}` 的角色能量图标颜色 | RitsuLib 向模型 `LocString` 绑定 `DynamicVars` 或标准图标令牌时自动同步填充。 |
| `{IsOstyAlive:...|...}` | 根据持牌角色的奥斯蒂（Osty）是否存活分支显示文本 | 在 `ICardDescriptionContributor` 卡牌描述片段中自动注入（`card.IsMutable && (card.Owner?.IsOstyAlive ?? false)`）。 |
| `{IfUpgraded:show:...|...}` | 按普通 / 已升级 / 升级预览切换文案 | 在卡牌描述与标题贡献者中自动按 `UpgradeDisplay.Normal`、`Upgraded`、`UpgradePreview` 注入。 |
| `{OnTable}`、`{InCombat}`、`{IsTargeting}`、`{TargetType}`、`{GainsBlock}` | 卡牌实时出牌与预览状态标记 | 与卡牌 `DynamicVars` 一并自动注入卡牌描述贡献者。 |

### 双层保障：显示面显式注入 + SmartFormat 全局回退

RitsuLib 在启动阶段协同启用两层内部机制，确保图标与上下文令牌既准确又防漏：

1. **显示面显式注入（`StandardLocStringTokens.AddStandardIconTokens(...)`）**：当 RitsuLib 为模型或扩展 UI 构造/增强 `LocString` 时，自动补齐 `{singleStarIcon}`，依据所属模型或牌池（覆盖 `CardModel`、`RelicModel`、`PotionModel`、`PowerModel`、`EnchantmentModel`、`AfflictionModel`、`OrbModel` 与 `IPoolModel`）解析 `{energyPrefix}`，并将有效前缀写入 `locString.Variables` 中所有尚未设置颜色前缀的 `EnergyVar.ColorPrefix`。
2. **全局 SmartFormat 自动回退（`StandardIconLocStringSource`）**：由 `StandardLocStringTokensBootstrap` 在框架初始化时自动注册至 `ModSmartFormatExtensionRegistry`，负责处理顶层（`SelectorIndex == 0`）的 `singleStarIcon` 与 `energyPrefix` 查询。只要 `LocString.Variables` 里已有显式变量，显式值永远优先；否则回退源会兜底返回，避免独立 `LocString` 触发缺失变量异常。

### 覆盖表面一览

| 文本表面 | 标准图标对齐 | 按角色着色的 `{energyPrefix}` 与 `EnergyVar.ColorPrefix` | 卡牌上下文（`{IsOstyAlive}`、`{IfUpgraded}` 等） |
| --- | --- | --- | --- |
| 模组关键词（`ModKeywordRegistry` 与 `CardKeywordExtensions`） | 支持 | 跟随当前角色 / 默认回退 | 无（不绑定单张卡牌实例） |
| `DynamicVar` 悬停提示（`WithTooltip` / `WithSharedTooltip`） | 支持 | 默认回退 | 仅当前绑定的 `DynamicVar` |
| 自定义牌堆提示（`ModCardPileHoverTipFactory`） | 支持 | 默认回退 | 无 |
| 次级资源文本（`SecondaryResourceLocalization`） | 支持 | 上下文 / 默认回退 | 次级资源自身变量 |
| 自定义奖励描述（`ModCustomReward.Description`） | 支持 | 按 `Player.Character.CardPool` 自动解析 | 无 |
| 卡牌描述与标题贡献者（`ICardDescriptionContributor` / `ICardTitleContributor`） | 支持 | 按 `CardModel` 自动解析 | 支持（`{IsOstyAlive}`、`{IfUpgraded}`、`{OnTable}`、`{InCombat}`、`{IsTargeting}`、`{TargetType}`、`{GainsBlock}`） |
| 非卡牌模型描述（`RelicModel`、`PotionModel`、`PowerModel`、`EnchantmentModel`、`AfflictionModel`、`OrbModel`） | 支持 | 按所属模型自动解析 | 模型自身 `DynamicVars` + 能力变量 |
| 任意独立自定义 `LocString` | 支持（`StandardIconLocStringSource`） | 未显式绑定时回退为空前缀 | 仅你手动添加的变量 |

### 为独立 `LocString` 显式绑定角色配色能量图标

由于 `StandardIconLocStringSource` 不依赖具体模型上下文，`{singleStarIcon}` 无需任何额外代码即可在任意位置生效，而 `{energyPrefix}` 在独立字符串中会回退为默认无色前缀。如果你在上述表面之外手写了一个完全独立的 `LocString`，又希望能量图标带有**角色专属配色**，只需借助原版 `EnergyIconHelper` 显式绑定：

```csharp
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

public static LocString BuildCustomCardTip(CardModel card)
{
    var loc = new LocString("static_hover_tips", "MY_MOD_CUSTOM_TIP.description");
    var energyPrefix = EnergyIconHelper.GetPrefix(card);
    loc.Add("energyPrefix", energyPrefix);

    var energyVar = new EnergyVar(2) { ColorPrefix = energyPrefix };
    loc.Add(energyVar);

    // {singleStarIcon} 已由 StandardIconLocStringSource 自动兜底，无需手动添加。
    return loc;
}
```

## 模型能力中的作用域 `DynamicVars`

当模型能力实现 `IModelDynamicVarContributor` 时，RitsuLib 会以两种形式把能力提供的动态变量注入目标 `LocString`：

- **短变量名**（例如 `{BonusDamage}`）：仅在 `locString.Variables` 尚无同名键时写入，避免覆盖原卡牌或原遗物已有的 `DynamicVars`。
- **能力作用域变量**：按能力指定的 `LocStringVariableScope`（或能力 ID）分组存放，确保多个能力叠加在同一模型上时互不冲突，并同步保持 `EnergyVar.ColorPrefix` 与标准图标令牌一致。

## 自定义 SmartFormat 扩展（`IFormatter` 与 `ISource`）

当多处本地化文本需要复用同一套格式化规则或全局令牌来源时，可以注册自定义 SmartFormat `IFormatter` 或 `ISource`。若只是单张卡牌的数值展示，直接使用普通 `DynamicVar` 更直观，也更方便译者维护。

#### 内容包注册

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .SmartFormatter<PercentFormatter>(order: 0)
    .SmartFormatSource<GlobalModContextSource>(order: 0)
    .Apply();
```

#### 注册表直接注册

```csharp
using STS2RitsuLib;

var registry = RitsuLibFramework.GetSmartFormatRegistry("MyMod");
registry.Register<PercentFormatter>(order: 0);
registry.RegisterSource<GlobalModContextSource>(order: 0);

// 若扩展需要带参构造，也可直接传入实例：
registry.Register(new PercentFormatter(), order: 10);
```

### 编写 `IFormatter` 与 `ISource` 示例

```csharp
using System.Globalization;
using SmartFormat.Core.Extensions;

public sealed class PercentFormatter : IFormatter
{
    public string Name { get; set; } = "myModPct";
    public bool CanAutoDetect { get; set; }

    public bool TryEvaluateFormat(IFormattingInfo formattingInfo)
    {
        if (formattingInfo.CurrentValue is not IConvertible convertible)
            return false;

        var ratio = convertible.ToDouble(CultureInfo.InvariantCulture);
        formattingInfo.Write($"{Math.Round(ratio * 100):0}%");
        return true;
    }
}

public sealed class GlobalModContextSource : ISource
{
    public bool TryEvaluateSelector(ISelectorInfo selectorInfo)
    {
        if (selectorInfo.SelectorIndex != 0 ||
            !StringComparer.Ordinal.Equals(selectorInfo.SelectorText, "myModIcon"))
            return false;

        selectorInfo.Result = "[img]res://MyMod/images/ui/custom_icon.png[/img]";
        return true;
    }
}
```

### 注入顺序与冲突保护

- `LocManagerLoadLocFormattersPostfixPatch` 会在 `LocManager.LoadLocFormatters` 创建游戏 `SmartFormatter` 后立即调用 `SmartFormatExtensionInjector.InjectAll(...)`。
- **确定性排序**：先注入全部 `ISource`，再注入全部 `IFormatter`；各自按 `OwnerModId`（不区分大小写）、`Order`、`ImplementationType.FullName` 与注册序号稳定排序。
- **支持延迟注册**：即使在 `LocManager.LoadLocFormatters` 之后才调用注册方法，框架也会自动把扩展即时注入已初始化的 `SmartFormatter`。
- **重名格式化器隔离**：若两个模组注册了相同 `Name`（不区分大小写）的 `IFormatter`，后注入的重复项会被记录警告并安全跳过，而不会令整个本地化格式化崩溃。建议为自定义格式化器名称加上简短模组前缀（如 `myModPct`）。

## 编写检查清单

- 原版已有对应表的模型文案全部保留在游戏 `LocTable` 中，并基于稳定公开 Entry 命名键。
- 保持占位符简洁且语义清晰（如 `{Damage:diff()}`、`{singleStarIcon}`、`{energyPrefix:energyIcons(1)}`、`{IsOstyAlive:...|...}`），不要把 C# 类名或补丁名暴露进玩家可见文本。
- 在模组初始化阶段注册关键词与 SmartFormat 扩展，早于模型文本首次求值。
- 发布前在游戏内至少实测 `eng` 与 `zhs`（或全部随附语言）的占位符渲染结果。
