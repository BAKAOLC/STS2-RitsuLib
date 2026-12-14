---
title: 时间线与解锁
description: 编写自定义故事与历史节点，自动分配无冲突的时间线槽位，用历史节点锁定卡牌和遗物，并配置单局与战斗解锁触发规则。
---

# 时间线与解锁

《杀戮尖塔 2》使用**故事**（Story，时间线界面中的进度列）与**历史节点**（Epoch，单个可解锁节点）组织进度系统。RitsuLib 负责将自定义故事与历史节点安全注册到游戏字典、自动分配不冲突的时间线槽位坐标，并提供完整的声明式解锁规则集。

## 定义故事与历史节点

继承 `STS2RitsuLib.Timeline.Scaffolding` 中的 `ModStoryTemplate` 和 `ModEpochTemplate`。故事标题、历史节点标题、描述和解锁文案统一放在 `epochs.json` 本地化表中。

#### CLR 特性

```csharp
using MegaCrit.Sts2.Core.Timeline;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Timeline.Scaffolding;

[RegisterStory]
public sealed class MyStory : ModStoryTemplate
{
    protected override string StoryKey => "my_mod_story";
}

[RegisterEpoch]
[RegisterStoryEpoch(typeof(MyStory))]
[AutoTimelineSlotAfterColumn(EpochEra.Act1)]
public sealed class MyFirstEpoch : ModEpochTemplate
{
    public override string Id => "MY_MOD_FIRST_LESSON";
}
```

#### 内容包（Content Pack）

```csharp
using MegaCrit.Sts2.Core.Timeline;
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Story<MyStory>()
    .Epoch<MyFirstEpoch>()
    .StoryEpoch<MyStory, MyFirstEpoch>()
    .ModEpochAutoTimelineSlotAfterColumn<MyFirstEpoch>(EpochEra.Act1)
    .Apply();
```

### 专用解锁历史节点模板

大多数情况下无需手写 `UnlockText` 和 `QueueUnlocks()`，直接选用以下模板即可：

| 模板类 | 适用场景 |
| --- | --- |
| `CardUnlockEpochTemplate` | 在子类 `CardTypes` 中声明要解锁的卡牌，通过 `.BindCardUnlockEpoch<TEpoch>()` 一键绑定锁定要求。 |
| `RelicUnlockEpochTemplate` | 在子类声明要解锁的遗物，通过 `.BindRelicUnlockEpoch<TEpoch>()` 绑定锁定要求。 |
| `PotionUnlockEpochTemplate` | 按 CLR 类型声明并解锁一组药水。 |
| `CharacterUnlockEpochTemplate` | 表示可游玩角色的解锁历史节点。 |
| `PackDeclaredCardUnlockEpochTemplate` / `PackDeclaredRelicUnlockEpochTemplate` | 直接读取内容包中 `.EpochCards<TEpoch>(...)`、`.EpochRelics<TEpoch>(...)` 或 `.TimelineColumn<TStory>(...)` 声明的受限内容，一份声明同时驱动解锁表现与锁定校验。 |

::: warning 原版解锁文案至少需要三项内容
原版 STS2 内置的卡牌、遗物与药水解锁文案格式化逻辑会读取列表中的前**三**项，`ModEpochTemplate.RequireUnlockPresentationItems(...)` 会在运行时校验该前提。除非你自行覆写 `UnlockText` 和 `QueueUnlocks()`，否则请确保每个卡牌/遗物解锁历史节点至少关联 3 项内容。
:::

### 时间线自动排槽与时代图标

`ModEpochTemplate` 将 `Era` 与 `EraPosition` 委托给 RitsuLib 布局注册表解析，防止多模组挤占同一个时间线格子：

- **相对时代列排槽**：`[AutoTimelineSlot(era)]`、`[AutoTimelineSlotBeforeColumn(era)]`、`[AutoTimelineSlotAfterColumn(era)]`、`[AutoTimelineSlotInColumn(era)]`（内容包对应 `.ModEpochAutoTimelineSlot*`）。
- **相对参考历史节点排槽**：`[AutoTimelineSlotBeforeEpochColumn(typeof(TRef))]`、`[AutoTimelineSlotAfterEpochColumn(typeof(TRef))]`、`[AutoTimelineSlotInEpochColumn(typeof(TRef))]`。
- **流式整列声明**：`.TimelineColumn<MyStory>(col => ...)` 可在同一代码块中集中编排一个故事下的有序历史节点、槽位与受限内容。
- **时间轴时代图标**：通过 `ModTimelineEraIconRegistry.Configure(era, enabled: true, texturePath: "res://...")` 自定义或开关时间线坐标轴上的时代图标。

## 用历史节点锁定内容

通过历史节点依赖规则，让指定卡牌、遗物、药水或其他模型在获得对应历史节点前保持隐藏与锁定：

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Card<MyCardPool, MyRareCard>()
    .Epoch<MyFirstEpoch>()
    .RequireEpoch<MyRareCard, MyFirstEpoch>()
    .Apply();
```

| 场景 | 内容包方法 / 特性 |
| --- | --- |
| **单个模型** | `.RequireEpoch<TModel, TEpoch>()` 或 `[RequireEpoch(typeof(TEpoch))]` |
| **整个内容池** | `.RequireAllCardsInPool<TEpoch, TPool>()`、`.RequireAllRelicsInPool<TEpoch, TPool>()`、`.RequireAllPotionsInPool<TEpoch, TPool>()`，或 `[RequireAllCardsInPool(typeof(TPool))]` |
| **模板自声明项** | `.BindCardUnlockEpoch<TEpoch>()` / `.BindRelicUnlockEpoch<TEpoch>()` |
| **内容包声明解锁集** | `.EpochCards<TEpoch>(...)`、`.EpochCardsFromPool<TEpoch, TPool>()`、`.EpochRelics<TEpoch>(...)`、`.EpochRelicsFromPool<TEpoch, TPool>()`、`.EpochPotions<TEpoch>(...)`（或 `[RegisterEpochCards]` / `[RegisterEpochRelicsFromPool]`） |

::: tip 支持可选的“全解锁”设置开关
如果你的模组设置允许玩家跳过进度门槛直接体验全部内容，可在运行时调用 `ModUnlockRegistry.SetEpochRequirementsIgnoredForMod("MyMod", ignored)`。该模组角色的进阶显示规则也会自动遵循这一开关。
:::

## 解锁触发规则

按玩家行为选择匹配的解锁规则，并尽量把规则放在被锁定内容附近以便发布审查：

| 内容包方法 | 对应特性 | 触发条件 |
| --- | --- | --- |
| `.UnlockEpochAfterRunAs<TCharacter, TEpoch>()` | `[UnlockEpochAfterRunAs(typeof(TEpoch))]` | 使用 `TCharacter` 完成任意未放弃的单局。 |
| `.UnlockEpochAfterWinAs<TCharacter, TEpoch>()` | `[UnlockEpochAfterWinAs(typeof(TEpoch))]` | 使用 `TCharacter` 通关一次。 |
| `.UnlockEpochAfterAscensionWin<TCharacter, TEpoch>(level)` | `[UnlockEpochAfterAscensionWin(typeof(TEpoch), level)]` | 使用 `TCharacter` 在不低于 `level` 的进阶等级通关。 |
| `.UnlockEpochAfterRunCount<TEpoch>(count, requireVictory)` | — | 达到账号级全局单局或通关次数阈值。 |
| `.UnlockEpochAfterEliteVictories<TCharacter, TEpoch>(count)` | `[UnlockEpochAfterEliteVictories(typeof(TEpoch), count)]` | 使用 `TCharacter` 累计击败指定数量精英（默认 `15`）。 |
| `.UnlockEpochAfterBossVictories<TCharacter, TEpoch>(count)` | `[UnlockEpochAfterBossVictories(typeof(TEpoch), count)]` | 使用 `TCharacter` 累计击败指定数量 Boss（默认 `15`）。 |
| `.UnlockEpochAfterAscensionOneWin<TCharacter, TEpoch>()` | `[UnlockEpochAfterAscensionOneWin(typeof(TEpoch))]` | 使用 `TCharacter` 通关进阶 1。 |
| `.RevealAscensionAfterEpoch<TCharacter, TEpoch>()` | `[RevealAscensionAfterEpoch(typeof(TEpoch))]` | 揭示 `TEpoch` 后显示 `TCharacter` 的进阶选择界面。 |

## 角色解锁联动

若新角色需要通过前置角色的单局解锁，使用 `UnlockCharacterAfterRunAs`：

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Character<MyCharacter>()
    .Epoch<MyCharacterEpoch>()
    .UnlockCharacterAfterRunAs<MyPreviousCharacter, MyCharacterEpoch>()
    .Apply();
```

请保持角色类自身的 `RequiresEpochAndTimeline`、`UnlocksAfterRunAsType` 与注册的故事、历史节点规则完全一致。
