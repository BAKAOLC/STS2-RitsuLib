---
title: 角色与解锁脚手架
description: 基于 ModCharacterTemplate 快速搭建可游玩角色，配置追加式初始牌组与遗物、控制原版界面可见性，并接入角色进度与解锁规则。
---

# 角色与解锁脚手架

`ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>` 将自定义角色与专属卡池、遗物池、药水池、结构化 `CharacterAssetProfile`、追加式初始内容以及时间线解锁策略打包在一起，既减少样板代码，又与原版界面和跨模组扩展保持良好兼容。

## 角色模板与初始内容

当角色拥有独立卡池、遗物池与药水池时，继承 `ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>`。未显式填写的资源字段会通过 `PlaceholderCharacterId` 自动回退到指定的原版角色资源。

```csharp
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Characters;

[RegisterCharacter]
public sealed class MyCharacter
    : ModCharacterTemplate<MyCardPool, MyRelicPool, MyPotionPool>
{
    public override CharacterAssetProfile AssetProfile => new()
    {
        Ui = new()
        {
            CharacterSelectIconPath = "res://MyMod/images/character/select_icon.png",
        },
    };

    public override bool RequiresEpochAndTimeline => true;
}
```

角色名称、描述和代词应写在本地化表 `characters.json` 中，而不要在 C# 类里硬编码展示文案。

### 追加式初始内容注册（Additive Starter Registration）

推荐通过追加式接口注册初始卡牌、遗物和药水，方便模组内部按功能拆分，也允许扩展模组无侵入地补充初始配置：

#### CLR 特性

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

[RegisterCard(typeof(MyCardPool))]
[RegisterCharacterStarterCard(typeof(MyCharacter), 4, Order = 10)]
public sealed class MyStrike
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
}

[RegisterCard(typeof(MyCardPool))]
[RegisterCharacterStarterCard(typeof(MyCharacter), 4, Order = 20)]
public sealed class MyDefend
    : ModCardTemplate(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
}

[RegisterRelic(typeof(MyRelicPool))]
[RegisterCharacterStarterRelic(typeof(MyCharacter), Order = 0)]
public sealed class MyStarterRelic : ModRelicTemplate
{
}
```

#### 内容包（Content Pack）

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Character<MyCharacter>(c => c
        .AddStartingRelic<MyStarterRelic>(1, order: 0)
        .AddStartingCard<MyStrike>(4, order: 10)
        .AddStartingCard<MyDefend>(4, order: 20))
    .Card<MyCardPool, MyStrike>()
    .Card<MyCardPool, MyDefend>()
    .Relic<MyRelicPool, MyStarterRelic>()
    .Apply();
```

- **`Order`**：控制每类初始列表中的排序，数值越小越靠前，同值按注册先后顺序排列。
- **`count`**：在同一排序位置插入多份副本（例如 4 张打击、4 张防御）。初始遗物与初始药水遵循完全一致的 `count` 与 `order` 规则。

::: warning 不要再覆写已弃用的旧版初始列表属性
新项目切勿覆写带 `[Obsolete]` 的旧接口（`StartingDeckTypes`、`StartingDeckEntries`、`StartingRelicTypes`、`StartingPotionTypes`），请统一使用 `[RegisterCharacterStarter*]` 或 `.Character<T>(c => c.AddStarting*(...))`。
:::

## 可见性、图鉴排布与原版进度策略

当角色不应完全按原版默认规则出现在选人界面或图鉴中时，覆写以下属性：

| 属性 | 用途 |
| --- | --- |
| `RequiresEpochAndTimeline` | 不参与原版 `*_EPOCH` / 时间线进度体系的角色设为 `false`；常规可游玩角色请保持 `true` 并注册对应故事与历史节点。 |
| `UnlocksAfterRunAsType` | 可选的前置 `CharacterModel` 类型，供原版解锁说明与角色解锁历史节点引用。 |
| `HideFromVanillaCharacterSelect` | 将角色从原版选人条中隐藏。 |
| `AllowInVanillaRandomCharacterSelect` | 控制随机角色选择是否允许抽中该角色。 |
| `HideInCardLibraryCompendium` | 在卡牌总览（图鉴）中隐藏该角色的卡池筛选页签。 |
| `CardLibraryCompendiumPlacementRules` | 返回 `CardLibraryCompendiumPlacementRule` 规则列表，控制卡池筛选相对原版或其他模组池的排列位置。 |

### 原版遗物与事件桥接

RitsuLib 为常见的原版角色专属机制提供了声明式桥接（特性、`ModContentPackBuilder` 与 `RitsuLibFramework` 均支持）：

- **古老牙齿（Archaic Tooth）超越映射**：`[RegisterArchaicToothTranscendence(typeof(MyAncientCard))]` 或 `.ArchaicToothTranscendence<MyStarterCard, MyAncientCard>()`
- **欧洛巴斯之触（Touch of Orobas）精炼映射**：`[RegisterTouchOfOrobasRefinement(typeof(MyUpgradedRelic))]` 或 `.TouchOfOrobasRefinement<MyStarterRelic, MyUpgradedRelic>()`
- **尘封魔典（Dusty Tome）优先候选**：`[RegisterDustyTomeCard(typeof(MyCharacter))]` 或 `.DustyTomeCard<MyCharacter, MyAncientCard>()`

## 解锁规则快速上手

用 `ModEpochTemplate` 表示进度门槛，再通过特性或内容包绑定内容锁定与解锁触发条件：

```csharp
using STS2RitsuLib.Timeline.Scaffolding;

public sealed class MyFirstEpoch : ModEpochTemplate
{
    public override string Id => "MY_MOD_FIRST_EPOCH";
}
```

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Epoch<MyFirstEpoch>()
    .RequireEpoch<MyRareCard, MyFirstEpoch>()
    .UnlockEpochAfterWinAs<MyCharacter, MyFirstEpoch>()
    .Apply();
```

| 辅助方法 | 触发条件 |
| --- | --- |
| `.RequireEpoch<TModel, TEpoch>()` | 在获得或揭示指定历史节点前保持目标模型锁定。 |
| `.UnlockEpochAfterRunAs<TCharacter, TEpoch>()` | 使用该角色完成任意未放弃的单局后授予。 |
| `.UnlockEpochAfterWinAs<TCharacter, TEpoch>()` | 使用该角色通关后授予。 |
| `.UnlockEpochAfterAscensionWin<TCharacter, TEpoch>(level)` | 在指定进阶等级或更高等级通关后授予。 |
| `.UnlockEpochAfterRunCount<TEpoch>(count, requireVictory)` | 达到账号级全局单局/通关次数后授予。 |
| `.UnlockEpochAfterEliteVictories<TCharacter, TEpoch>(count)` | 使用该角色击败指定数量精英后授予。 |
| `.UnlockEpochAfterBossVictories<TCharacter, TEpoch>(count)` | 使用该角色击败指定数量 Boss 后授予。 |
| `.UnlockCharacterAfterRunAs<TCharacter, TEpoch>()` | 通过局后角色解锁检查授予角色解锁历史节点。 |

::: tip 保持 RequiresEpochAndTimeline 与解锁规则一致
当 `RequiresEpochAndTimeline` 为 `true` 时，请确保已为角色配套注册故事、历史节点与解锁规则。若角色声明依赖时间线却缺少对应注册，RitsuLib 会记录时间线诊断警告。
:::
