---
title: 内容包与注册表
description: 系统掌握 ModContentPackBuilder 流式构建器、声明式 CLR 特性、按模组隔离的直接注册表、批量清单以及 ModelDb 冻结窗口。
---

# 内容包与注册表

RitsuLib 的所有注册入口最终都汇聚到按模组隔离的注册表上。你可以按需组合**声明式 CLR 特性**、**流式内容包（`ModContentPackBuilder`）**、**强类型批量清单（Manifest）**或**直接注册表调用**。

## 内容包构建器（`ModContentPackBuilder`）

调用 `RitsuLibFramework.CreateContentPack(modId)` 会返回可链式调用的 `ModContentPackBuilder`。排入全部步骤后调用一次 `.Apply()` 即可按顺序执行：

| 分类 | 核心构建器方法 |
| --- | --- |
| **核心模型** | `.Card<TPool, TCard>()`、`.Relic<TPool, TRelic>()`、`.Potion<TPool, TPotion>()`、`.Power<TPower>()`、`.Orb<TOrb>()` |
| **占位内容** | `.PlaceholderCard<TPool>(stem)`、`.PlaceholderRelic<TPool>(stem)`、`.PlaceholderPotion<TPool>(stem)` |
| **角色与初始配置** | `.Character<TCharacter>()`、`.Character<TCharacter>(entry => ...)`、`.CharacterStarterCard/Relic/Potion<TCharacter, TModel>(count, order)`、`.CharacterAssetReplacement(...)` |
| **世界与章节准入** | `.Act<TAct>()`、`.ActEnterForce<TAct>(...)`、`.ActEnterForcePool(...)`、`.ActEnterUniformPool(...)`、`.ActEnterWeightedPool(...)`、`.Monster<TMonster>()`、`.ActEncounter<TAct, TEncounter>()`、`.GlobalEncounter<TEncounter>()` |
| **事件与先古之民** | `.SharedEvent<TEvent>()`、`.ActEvent<TAct, TEvent>()`、`.SharedAncient<TAncient>()`、`.ActAncient<TAct, TAncient>()`、`.AncientOption<TAncient>(rule)`、`.TrashHeapCard<TCard>()`、`.TrashHeapRelic<TRelic>()` |
| **共享池与图鉴筛选** | `.SharedCardPool<TPool>()`、`.SharedRelicPool<TPool>()`、`.SharedPotionPool<TPool>()`、`.CardLibraryCompendiumSharedPoolFilter<TPool>(...)` |
| **元数据与每日特效** | `.Achievement<T>()`、`.Enchantment<T>()`、`.Affliction<T>()`、`.Badge<T>()`、`.Singleton<T>()`、`.GoodModifier<T>()`、`.BadModifier<T>()`、`.MutuallyExclusiveModifierGroup(...)` |
| **文本、标签与 SmartFormat** | `.CardKeywordOwnedByLocNamespace(...)`、`.KeywordOwned(...)`、`.CardTagOwned(...)`、`.DynamicEnumValue<TEnum>(...)`、`.SmartFormatter<T>()`、`.SmartFormatSource<T>()` |
| **UI、牌堆与战斗表现** | `.CardPileOwned(...)`、`.TopBarButtonOwned(...)`、`.CardHandGlow<TCard>(...)`、`.CardHandOutline<TCard>(...)`、`.HealthBarForecast<TSource>()` |
| **时间线** | `.Story<TStory>()`、`.Epoch<TEpoch>()`、`.StoryEpoch<TStory, TEpoch>()`、`.TimelineColumn<TStory>(...)`、`.ModEpochTimelineSlot<TEpoch>(...)`、`.ModEpochAutoTimelineSlot*` |
| **解锁规则** | `.RequireEpoch<TModel, TEpoch>()`、`.BindCardUnlockEpoch<TEpoch>()`、`.BindRelicUnlockEpoch<TEpoch>()`、`.EpochCards/Relics/Potions<TEpoch>(...)`、`.RequireAllCardsInPool<TEpoch, TPool>()`、`.UnlockEpochAfter*`、`.UnlockCharacterAfterRunAs<TCharacter, TEpoch>()` |
| **原版升级桥接** | `.ArchaicToothTranscendence<TStarter, TAncient>()`、`.DustyTomeCard<TCharacter, TAncient>()`、`.TouchOfOrobasRefinement<TStarter, TUpgraded>()` |
| **批量清单** | `.ContentManifest(...)`、`.KeywordManifest(...)`、`.CardTagManifest(...)`、`.CardPileManifest(...)`、`.TopBarButtonManifest(...)`、`.PackManifest(...)`、`.Manifest(...)` |
| **逃生口** | `.Custom(ctx => ...)` |

构建器严格按添加顺序执行。任何引用模型的解锁规则都应排在对应模型与历史节点注册之后。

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
    .CardTagOwned("echo_blade")
    .CardKeywordOwnedByLocNamespace("resonance")
    .Story<MyStory>()
    .Epoch<MyFirstEpoch>()
    .StoryEpoch<MyStory, MyFirstEpoch>()
    .Custom(ctx =>
    {
        // 直接访问 ctx.Content、ctx.Keywords、ctx.Timeline、ctx.Unlocks、
        // ctx.CardTags、ctx.CardPiles、ctx.SmartFormat、ctx.TopBarButtons
    })
    .Apply();
```

## 声明式特性清单

当注册元数据适合紧贴模型类声明时，先调用一次 `ModTypeDiscoveryHub.RegisterModAssembly(modId, assembly)`，再在具体类上添加对应特性：

| 分类 | 可用特性 |
| --- | --- |
| **池内容** | `RegisterCard`、`RegisterRelic`、`RegisterPotion` |
| **独立模型** | `RegisterCharacter`、`RegisterPower`、`RegisterOrb`、`RegisterEnchantment`、`RegisterAffliction`、`RegisterAchievement`、`RegisterSingleton` |
| **模型能力** | `RegisterModelCapability`、`RegisterDefaultModelCapability` |
| **世界内容** | `RegisterAct`、`RegisterMonster`、`RegisterGlobalEncounter`、`RegisterActEncounter` |
| **事件与先古之民** | `RegisterSharedEvent`、`RegisterActEvent`、`RegisterSharedAncient`、`RegisterActAncient`、`RegisterTrashHeapCard`、`RegisterTrashHeapRelic` |
| **共享池与每日特效** | `RegisterSharedCardPool`、`RegisterSharedRelicPool`、`RegisterSharedPotionPool`、`RegisterGoodModifier`、`RegisterBadModifier`、`RegisterMutuallyExclusiveModifierGroup` |
| **角色初始内容** | `RegisterCharacterStarterCard`、`RegisterCharacterStarterRelic`、`RegisterCharacterStarterPotion` |
| **关键词、标签与格式化** | `RegisterOwnedKeyword`、`RegisterOwnedCardKeyword`、`RegisterOwnedCardTag`、`RegisterSmartFormatter`、`RegisterSmartFormatSource` |
| **时间线** | `RegisterStory`、`RegisterEpoch`、`RegisterStoryEpoch`、`AutoTimelineSlot`、`AutoTimelineSlotBeforeColumn`、`AutoTimelineSlotAfterColumn`、`AutoTimelineSlotInColumn`、`AutoTimelineSlotBeforeEpochColumn`、`AutoTimelineSlotAfterEpochColumn`、`AutoTimelineSlotInEpochColumn` |
| **解锁规则** | `RequireEpoch`、`RequireAllCardsInPool`、`RegisterEpochCards`、`RegisterEpochRelicsFromPool`、`UnlockEpochAfterRunAs`、`UnlockEpochAfterWinAs`、`UnlockEpochAfterAscensionWin`、`UnlockEpochAfterEliteVictories`、`UnlockEpochAfterBossVictories`、`UnlockEpochAfterAscensionOneWin`、`RevealAscensionAfterEpoch`、`UnlockCharacterAfterRunAs` |
| **UI、牌堆与节点挂载** | `RegisterOwnedCardPile`、`RegisterOwnedTopBarButton`、`RegisterNodeAttachment` |
| **原版升级桥接** | `RegisterArchaicToothTranscendence`、`RegisterDustyTomeCard`、`RegisterTouchOfOrobasRefinement` |

### 逻辑槽位继承与排序规则

- **`Order`**：控制同一发现阶段内的执行先后（数值越小越早执行）。在初始卡牌、遗物、药水特性上，`Order` 同时决定最终角色初始列表的排序。
- **`StableEntryStem` / `FullPublicEntry`**：适用于池类模型特性（`RegisterCard`、`RegisterRelic`、`RegisterPotion`）与 `RegisterModelCapability`。
- **`Inherit = true`**：允许抽象基类上的特性向下传递给具体派生类，按逻辑注册槽位**最近声明优先**解析：
  - 具体子类声明的 `[RegisterCard(typeof(PoolB))]` 会替换继承来的 `[RegisterCard(typeof(PoolA), Inherit = true)]`，不会将卡牌同时加入两个卡池。
  - 只修改初始份数、节点挂载路径、时间线槽位或解锁阈值时，同样覆盖同一逻辑槽位的继承配置。
  - 不同目标 ID 或作用域的注册继续累加（例如针对不同历史节点的多个 `[RequireEpoch]`）。
  - 同一个类上重复声明同一逻辑槽位会直接抛出错误。

## 直接使用注册表

所有构建器步骤底层都映射到按模组隔离的注册表。共享辅助库、条件注册或按功能模块拆分初始化时，可直接从 `RitsuLibFramework` 获取：

```csharp
using STS2RitsuLib;

var content = RitsuLibFramework.GetContentRegistry("MyMod");
content.RegisterCard<MyCardPool, MyStrike>();

var keywords = RitsuLibFramework.GetKeywordRegistry("MyMod");
keywords.RegisterCardKeywordOwnedByLocNamespace("bleeding");

var cardTags = RitsuLibFramework.GetCardTagRegistry("MyMod");
var bladeTag = cardTags.RegisterOwned("echo_blade");
```

| 领域 | `RitsuLibFramework` 获取入口 |
| --- | --- |
| **模型与内容池** | `GetContentRegistry(modId)` |
| **关键词** | `GetKeywordRegistry(modId)` |
| **时间线（故事与历史节点）** | `GetTimelineRegistry(modId)` |
| **解锁规则** | `GetUnlockRegistry(modId)` |
| **自定义卡牌标签** | `GetCardTagRegistry(modId)` |
| **自定义卡牌牌堆** | `GetCardPileRegistry(modId)` |
| **战斗次级资源** | `GetSecondaryResourceRegistry(modId)` |
| **顶部栏按钮** | `GetTopBarButtonRegistry(modId)` |
| **Godot 节点挂载** | `GetNodeAttachmentRegistry(modId)` |
| **SmartFormat 扩展** | `GetSmartFormatRegistry(modId)` |
| **卡牌转化监听** | `GetCardTransformRegistry(modId)` |
| **模型克隆处理** | `GetModelCloneRegistry(modId)` |

## 强类型批量清单（Manifest）

当内容由生成器产出或按模块拆分到不同文件时，可将强类型条目数组直接传入内容包构建器：

#### 按领域拆分（推荐）

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Scaffolding.Content;

IContentRegistrationEntry[] contentEntries =
[
    new CardRegistrationEntry<MyCardPool, MyStrike>(),
    new RelicRegistrationEntry<MyRelicPool, MyStarterRelic>(),
];

RitsuLibFramework.CreateContentPack("MyMod")
    .ContentManifest(contentEntries)
    .KeywordManifest(keywordEntries)
    .CardTagManifest(cardTagEntries)
    .CardPileManifest(cardPileEntries)
    .PackManifest(timelineAndUnlockEntries)
    .Apply();
```

#### 合并入口

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Scaffolding.Content;

RitsuLibFramework.CreateContentPack("MyMod")
    .Manifest(contentEntries, keywordEntries, timelineAndUnlockEntries)
    .Apply();
```

按领域拆分（`ContentManifest`、`KeywordManifest`、`CardTagManifest`、`CardPileManifest`、`PackManifest`）能让 `ModelDb` 模型、本地化 ID 与时间线解锁规则在代码审查中边界清晰、一目了然。

## 注册时机与冻结窗口

RitsuLib 会在游戏完成 `ModelDb` 初始化前冻结内容、关键词、卡牌标签、牌堆、时间线和解锁注册表。

::: warning 必须在模组初始化入口内完成注册
务必在模组的 `[ModInitializer]` 入口中完成程序集注册、内容包 `.Apply()` 或直接注册表调用。冻结后继续注册任何模型、标签、牌堆、历史节点或解锁规则都会抛出 `InvalidOperationException`。
:::

如需在冻结后输出诊断日志，可以订阅 `ContentRegistrationClosedEvent`——但**切勿**等到该事件触发后再执行注册：

```csharp
using STS2RitsuLib;

RitsuLibFramework.SubscribeLifecycle<ContentRegistrationClosedEvent>(evt =>
{
    RitsuLibFramework.Logger.Info($"[MyMod] 注册窗口已冻结：{evt.Reason}");
});
```
