---
title: 内容编写工具链
description: 使用 CLR 特性或内容包注册自定义模型，借助 RitsuLib 模板搭建内容类，定制卡牌类型牌匾文本，并维护稳定的公开 Entry ID。
---

# 内容编写工具链

RitsuLib 为《杀戮尖塔 2》的各类内容模型——卡牌、遗物、药水、角色、能力、充能球、章节、遭遇、怪物、事件、先古之民、每日特效与进度元数据——提供统一编写工具链，让你无需手写脆弱的 `ModelDb` 补丁即可安全接入游戏。

## 选择注册风格

RitsuLib 提供两种平级的一等注册方式，建议按内容家族选定单一真源（Single Source of Truth）：

| 风格 | 适用场景 |
| --- | --- |
| **CLR 特性（Attributes）** | 模组自有具体模型类，注册关系与模型定义就近放在一起，便于阅读与重构。 |
| **内容包（`ModContentPackBuilder`）** | 代码生成内容、条件注册、占位内容，或希望在初始化入口集中审查全部注册顺序的场景。 |

使用特性注册前，需在模组初始化阶段注册一次模组程序集：

```csharp
using System.Reflection;
using STS2RitsuLib.Interop;

ModTypeDiscoveryHub.RegisterModAssembly("MyMod", Assembly.GetExecutingAssembly());
```

在提供游戏侧程序集关联 API 的 STS2 版本中，`RegisterModAssembly` 还会同步将程序集关联到你的模组清单，供游戏本体进行内容归类。

::: tip 辅助程序集与跨程序集归属
如果带注册特性的模型位于游戏无法自动映射到你 manifest ID 的共享辅助程序集，请在该类上标注 `[RitsuLibOwnedBy("MyMod")]`，或显式为该程序集调用 `ModTypeDiscoveryHub.RegisterModAssembly("MyMod", helperAssembly)`。
:::

## 特性式注册

将注册特性直接标注在具体模型类上。抽象基类默认会被跳过，除非显式开启 `Inherit = true`。

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Content;

[RegisterCard(typeof(MyCardPool))]
[RegisterCharacterStarterCard(typeof(MyCharacter), 4, Order = 10)]
public sealed class MyStrike
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
}

[RegisterRelic(typeof(MyRelicPool))]
[RegisterCharacterStarterRelic(typeof(MyCharacter), Order = 0)]
public sealed class MyStarterRelic : ModRelicTemplate
{
}

[RegisterCharacter]
public sealed class MyCharacter
    : ModCharacterTemplate<MyCardPool, MyRelicPool, MyPotionPool>
{
}
```

### 常用内容特性一览

| 特性 | 注册目标 |
| --- | --- |
| `[RegisterCard(typeof(TPool))]` | 将卡牌注册到指定卡池 |
| `[RegisterRelic(typeof(TPool))]` | 将遗物注册到指定遗物池 |
| `[RegisterPotion(typeof(TPool))]` | 将药水注册到指定药水池 |
| `[RegisterCharacter]` | 可游玩角色模型 |
| `[RegisterCharacterStarterCard/Relic/Potion]` | 为角色追加初始卡牌、遗物或药水 |
| `[RegisterPower]`、`[RegisterOrb]` | 战斗能力与充能球模型 |
| `[RegisterAct]`、`[RegisterMonster]`、`[RegisterGlobalEncounter]` | 章节、怪物与全局遭遇 |
| `[RegisterActEncounter(typeof(TAct))]` | 限定于指定章节的遭遇 |
| `[RegisterSharedEvent]`、`[RegisterActEvent(typeof(TAct))]` | 共享事件或章节专属事件 |
| `[RegisterSharedAncient]`、`[RegisterActAncient(typeof(TAct))]` | 共享先古之民事件或章节专属先古之民事件 |
| `[RegisterTrashHeapCard]`、`[RegisterTrashHeapRelic]` | 追加到“垃圾堆”事件候选池的卡牌与遗物 |
| `[RegisterAchievement]`、`[RegisterEnchantment]`、`[RegisterAffliction]`、`[RegisterSingleton]` | 成就、附魔、侵蚀及局内/单例模型 |
| `[RegisterModelCapability]`、`[RegisterDefaultModelCapability(typeof(TModel))]` | 模型能力与默认能力绑定 |
| `[RegisterGoodModifier]`、`[RegisterBadModifier]`、`[RegisterMutuallyExclusiveModifierGroup]` | 正/负面每日特效与互斥分组 |
| `[RegisterSharedCardPool]`、`[RegisterSharedRelicPool]`、`[RegisterSharedPotionPool]` | 共享卡池、遗物池与药水池 |

### 排序与抽象基类继承

所有自动注册特性都支持 `Order` 和 `Inherit`：

- **`Order`**：同一注册阶段内数值越小越早执行。对于初始卡牌、遗物和药水，该 `Order` 同时控制最终初始列表中的排列顺序（同值按注册先后顺序）。
- **`Inherit = true`**：标注在抽象基类上时，会把注册传播给每个具体派生类，并遵循按逻辑注册槽位**最近声明优先**原则。例如具体子类重新声明 `[RegisterCard]` 会替换继承来的卡池注册，而不会把卡牌同时加入两个卡池；不同目标 ID 或作用域的注册（如指向不同历史节点的多个 `[RequireEpoch]`）则继续累加。

```csharp
[RegisterCard(typeof(MyCardPool), Inherit = true)]
public abstract class MySkillCardBase
    : ModCardTemplate(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
}

// 自动继承 MyCardPool 注册
public sealed class MyBlock : MySkillCardBase
{
}

// 覆盖卡池槽位：仅注册到 MyOtherCardPool，不会重复进入 MyCardPool
[RegisterCard(typeof(MyOtherCardPool))]
public sealed class MyOtherBlock : MySkillCardBase
{
}
```

::: warning 不要在继承基类特性上固定 Entry
切勿在带 `Inherit = true` 的基类特性上填写 `StableEntryStem` 或 `FullPublicEntry`，除非你刻意要让所有派生类共享同一个公开 Entry（这几乎总是错误配置）。稳定 Entry 覆写应始终写在具体叶子类型上；在同一类上重复声明同一个逻辑注册槽位会被直接报错拒绝。
:::

## 内容包（Content Pack）

当你需要在一个入口集中审阅注册清单，或涉及代码生成、条件分支和占位内容时，使用 `RitsuLibFramework.CreateContentPack(modId)`：

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Card<MyCardPool, MyStrike>()
    .Relic<MyRelicPool, MyStarterRelic>()
    .Potion<MyPotionPool, MyPotion>()
    .Power<MyPower>()
    .ActEvent<MyAct, MyEvent>()
    .CardKeywordOwnedByLocNamespace("bleeding")
    .Apply();
```

| 分类 | 核心 Builder 方法 |
| --- | --- |
| **池内容** | `.Card<TPool, TCard>()`、`.Relic<TPool, TRelic>()`、`.Potion<TPool, TPotion>()` |
| **稳定 Entry** | 接收 `ModelPublicEntryOptions.FromStem(...)` 或 `ModelPublicEntryOptions.FromFullPublicEntry(...)` 的重载 |
| **占位内容** | `.PlaceholderCard<TPool>(stem)`、`.PlaceholderRelic<TPool>(stem)`、`.PlaceholderPotion<TPool>(stem)` |
| **角色** | `.Character<T>()`、`.Character<T>(entry => ...)`、`.CharacterStarterCard/Relic/Potion<TCharacter, TModel>()` |
| **世界内容** | `.Act<T>()`、`.Monster<T>()`、`.GlobalEncounter<T>()`、`.ActEncounter<TAct, TEncounter>()`、`.SharedEvent<T>()`、`.ActEvent<TAct, TEvent>()` |
| **先古之民与事件** | `.SharedAncient<T>()`、`.ActAncient<TAct, TAncient>()`、`.AncientOption<TAncient>(rule)`、`.TrashHeapCard<T>()`、`.TrashHeapRelic<T>()` |
| **关键词与标签** | `.CardKeywordOwnedByLocNamespace(...)`、`.KeywordOwned(...)`、`.CardTagOwned(...)` |
| **UI 与牌堆** | `.CardPileOwned(...)`、`.TopBarButtonOwned(...)`、`.CardHandGlow<T>(...)`、`.CardHandOutline<T>(...)` |
| **时间线与解锁** | `.Story<T>()`、`.Epoch<T>()`、`.StoryEpoch<TStory, TEpoch>()`、`.RequireEpoch<TModel, TEpoch>()`、`.UnlockEpochAfter*` |
| **批量清单** | `.ContentManifest(...)`、`.KeywordManifest(...)`、`.CardTagManifest(...)`、`.CardPileManifest(...)`、`.PackManifest(...)`、`.Manifest(...)` |
| **逃生口** | `.Custom(ctx => ...)` |

完整 Builder、直接注册表、清单与冻结时机说明请参阅 [内容包与注册表](/zh-cn/guide/content-packs-and-registries)。

::: info 保持单一注册真源
不要让同一个模型同时经由特性和内容包注册，除非你明确接受幂等去重跳过。每类内容维持清晰一致的注册来源能显著降低排查成本。
:::

## 模型模板

RitsuLib 提供的模板都是可选基类，内置了资源配置档案（Asset Profile）、悬停提示接入与版本兼容脚手架：

| 内容分类 | 模板基类 |
| --- | --- |
| **卡牌** | `ModCardTemplate` |
| **遗物与药水** | `ModRelicTemplate`、`ModPotionTemplate` |
| **能力与充能球** | `ModPowerTemplate`、`ModTemporaryPowerTemplate`、`ModOrbTemplate` |
| **角色** | `ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>` |
| **事件与先古之民** | `ModEventTemplate`、`ModAncientEventTemplate` |
| **章节、遭遇、怪物** | `ModActTemplate`、`ModEncounterTemplate`、`ModMonsterTemplate` |
| **卡牌状态与局内元数据** | `ModEnchantmentTemplate`、`ModAfflictionTemplate`、`ModModifierTemplate`、`ModBadgeTemplate`、`ModRestSiteOptionTemplate` |
| **时间线进度** | `ModStoryTemplate`、`ModEpochTemplate`（及其解锁历史节点子类） |

::: tip 显示文本仍应放在本地化 JSON
名称、描述和背景文案仍应编写在对应本地化 JSON 表（`cards.json`、`relics.json`、`characters.json`、`events.json` 等）中。游戏基类已经按模型 ID 查询 `LocString` 时，不要在 C# 子类上凭空杜撰 `Title` 或 `Description` 覆写。
:::

## 卡牌类型牌匾文本

RitsuLib 完整镜像了 BaseLib 的卡牌类型文本契约与组合语义，支持由卡牌自身、模型能力、遗物、能力或全局修改器包装或替换卡牌牌匾上的类型文字。

#### 卡牌自有（ICustomTypeTextCard）

当卡牌需要修改自身的类型牌匾时，实现 `STS2RitsuLib.Models.Capabilities` 下的 `ICustomTypeTextCard`：

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Scaffolding.Content;

public sealed class CursedSlash
    : ModCardTemplate(1, CardType.Attack, CardRarity.Uncommon, TargetType.SingleEnemy),
      ICustomTypeTextCard
{
    IEnumerable<LocString> ICustomTypeTextCard.GetTypeModifiers() =>
    [
        new LocString("my_mod_ui", "card_type.cursed"),
    ];
}
```

#### 模型 / 能力 / 全局（ICardTypeTextModifier）

由卡牌能力、遗物、能力或其他模型持有的效果应直接实现 `ICardTypeTextModifier.GetTypeModifiers(CardModel)`，RitsuLib 会沿常规单局/战斗监听链自动发现。仅真正的进程级效果才调用 `RitsuLibFramework.RegisterCardTypeTextModifier(...)`：

```csharp
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Scaffolding.Content;

public sealed class CurseSealRelic : ModRelicTemplate, ICardTypeTextModifier
{
    public IEnumerable<LocString> GetTypeModifiers(CardModel card) =>
        card.Type == CardType.Attack
            ? [new LocString("my_mod_ui", "card_type.cursed")]
            : [];
}
```

### 组合规则

- **包裹器（含 `{Type}`）**：本地化文本包含 `{Type}` 时，会包裹当前选定的基础文本（例如 `"诅咒{Type}"` 会将 `攻击` 组合为 `诅咒攻击`）。
- **替换器（不含 `{Type}`）**：不包含 `{Type}` 时替换基础文本；多个替换器以最后一个为准。
- **求值顺序**：先结算所有替换器，再按原始来源顺序依次应用包裹器。若同时安装了 BaseLib，BaseLib 修改器先组合，RitsuLib 修改器后组合，最终 `LocString` 只格式化一次。
- **自动图标令牌**：RitsuLib 会自动为组合后的类型文本 `LocString` 注入 `{singleStarIcon}` 及该卡牌解析出的 `{energyPrefix}`。

## 公开 Entry ID 与稳定性

通过 RitsuLib 注册的池内容会获得固定格式的公开 Entry：`<MODID>_<CATEGORY>_<TYPENAME>`。例如 `MyMod` 下的 `MyStrike` 会生成：

```text
MY_MOD_CARD_MY_STRIKE
```

该 Entry 同时贯穿存档序列化、`ModelId`、本地化键名、默认资源路径、解锁规则与跨模组引用，**发布后必须视为稳定契约**。

若后续需要重命名 C# 类型但保持已发布 ID 不变，使用 `StableEntryStem`（或 `ModelPublicEntryOptions.FromStem(...)`）：

```csharp
[RegisterCard(typeof(MyCardPool), StableEntryStem = "my_strike")]
public sealed class RenamedStrike
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
}
```

`FullPublicEntry`（或 `ModelPublicEntryOptions.FromFullPublicEntry(...)`）仅用于兼容历史已发布的完整 Entry，切勿与 `StableEntryStem` 同时指定。

::: warning 避免全大写 CLR 类名
不要把模型类命名为 `TESTCARD` 这类全大写名称，也避免 `URLParser` 这类连续大写缩写。原版 STS2 的 Entry 分词逻辑可能会把连续大写错误切分（例如把 `TESTCARD` 拆成 `T_ES_TC_AR_D`）。请统一使用标准 PascalCase，如 `TestCard`、`UrlParser`。
:::
