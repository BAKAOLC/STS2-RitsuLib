---
title: "本地化、关键词与图标令牌"
description: "编写原版游戏本地化表、事件与先古之民对话、确定性模组关键词、标准图标令牌以及桥接至 LocString 的 I18N 文本。"
---

# 本地化、关键词与图标令牌

在《杀戮尖塔 2》模组开发中，卡牌、遗物、事件等游戏内容应写入原版游戏本地化表（`LocTable` / `LocString`），而模组自身的设置页、调试面板与自绘 UI 则适合使用 RitsuLib 的 `I18N`。RitsuLib 既能把 `I18N` 无缝桥接为虚拟 `LocTable`，又在全部扩展显示面上补齐了与原版一致的标准图标令牌解析。

## 两套文本系统的分工

| 场景需求 | 推荐方案 |
| --- | --- |
| 卡牌、遗物、药水、能力、角色、章节、遭遇、事件、先古之民、历史节点文本 | 游戏原生本地化表（`cards`、`relics`、`events`、`ancients`、`epochs` 等） |
| 关键词标题与描述 | 卡牌关键词写入 `card_keywords`；通用悬停提示写入 `static_hover_tips` |
| 模组设置界面、调试面板、自定义覆盖层 UI | 通过 `RitsuLibFramework.CreateModLocalization(...)` 创建 `I18N` |
| 某个游戏 API 要求传入 `LocString`，但文案放在模组自有 JSON 中 | 通过 `RitsuLibFramework.RegisterI18NLocTableBridge(...)` 注册虚拟 `LocTable` |

本地化文件使用游戏语言代码命名，例如 `eng.json`、`zhs.json`、`jpn.json`。

## 模型 Entry 与标准本地化表

对于经由 RitsuLib 注册的内容，其公开 Entry（例如 `MY_MOD_CARD_MY_STRIKE`）就是对应表里的本地化前缀：

| 模型 / 内容类型 | 所属表 | 常用键名格式 |
| --- | --- | --- |
| 卡牌 | `cards` | `{ENTRY}.title`、`{ENTRY}.description`、`{ENTRY}.selectionScreenPrompt` |
| 遗物 | `relics` | `{ENTRY}.title`、`{ENTRY}.description`、`{ENTRY}.flavor`、`{ENTRY}.selectionScreenPrompt` |
| 药水 | `potions` | `{ENTRY}.title`、`{ENTRY}.description`、`{ENTRY}.selectionScreenPrompt` |
| 能力 | `powers` | `{ENTRY}.title`、`{ENTRY}.description` |
| 角色 | `characters` | `{ENTRY}.title`、代词 key、卡牌修饰文本、解锁文案 |
| 章节（Act） | `acts` | `{ENTRY}.title` |
| 遭遇（Encounter） | `encounters` | `{ENTRY}.title`、`{ENTRY}.loss`、`{ENTRY}.customRewardDescription` |
| 事件 | `events` | `{ENTRY}.pages.<PAGE>.description`、`{ENTRY}.pages.<PAGE>.options.<OPTION>` |
| 先古之民事件 | `ancients` | 事件页面 key 加上 `talk` 对话 key |
| 历史节点（Epoch） | `epochs` | `{ID}.title`、`{ID}.description`、`{ID}.unlockInfo`、`{ID}.unlockText` |
| 牌堆 / 顶栏 / 通用提示 | `static_hover_tips` | `{ID}.title`、`{ID}.description`（自定义牌堆还使用 `{ID}.empty`） |

#### cards/zhs.json

```json
{
  "MY_MOD_CARD_MY_STRIKE.title": "精准打击",
  "MY_MOD_CARD_MY_STRIKE.description": "造成 {Damage:diff()} 点伤害。\n获得 {singleStarIcon} 与 {energyPrefix:energyIcons(1)}。"
}
```

#### cards/eng.json

```json
{
  "MY_MOD_CARD_MY_STRIKE.title": "Measured Strike",
  "MY_MOD_CARD_MY_STRIKE.description": "Deal {Damage:diff()} damage.\nGain {singleStarIcon} and {energyPrefix:energyIcons(1)}."
}
```

## 事件与先古之民对话键规范

### 普通事件（`ModEventTemplate`）

`ModEventTemplate` 与 `ModAncientEventTemplate` 提供 `ModOptionKey(pageName, optionName)`、`InitialOptionKey(optionName)` 与 `PageDescription(pageName)`，按统一规则拼装页面与选项键：

```json
{
  "MY_MOD_EVENT_QUIET_DOOR.pages.INITIAL.description": "墙上静静伫立着一扇门。",
  "MY_MOD_EVENT_QUIET_DOOR.pages.INITIAL.options.OPEN": "[打开] 走进去。",
  "MY_MOD_EVENT_QUIET_DOOR.pages.DONE.description": "房间重新归于沉寂。"
}
```

模组发布后请保持页面名与选项名稳定，它们既是本地化契约的一部分，也可能写入历史记录。

### 先古之民与建筑师对话（`ancients`）

先古之民（Ancient）对话统一写在 `ancients` 表中，键名格式如下：

```text
<ANCIENT_ENTRY>.talk.<CHARACTER_ENTRY>.<DIALOGUE_INDEX>-<LINE_INDEX>.<speaker>
```

- `speaker` 取值为 `ancient` 或 `char`。
- 在 `<LINE_INDEX>` 后追加 `r` 表示可重复对话（同一段对话内的每一行必须统一带 `r` 或统一不带 `r`）。
- 对话序号与行号都必须从 `0` 开始且连续编号；`AncientDialogueLocalization` 遇到第一个空缺索引即停止扫描。
- 可使用 `.next` 自定义继续按钮文本，或在某一行键名后追加 `.sfx` 指定该行播放的 FMOD 音效事件。

`ModAncientEventTemplate`（底层调用 `AncientDialogueLocalization.BuildDialogueSetForModAncient(...)`）会按以下范围加载对话：
- `{ancient}.talk.firstVisitEver.*`：首次遭遇对话
- `{ancient}.talk.<CHARACTER_ENTRY>.*`：特定角色专属对话
- `{ancient}.talk.ANY.*`：不区分角色的通用回退对话

```json
{
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-0.ancient": "你带来了一份未来。",
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-0.next": "继续",
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-1.char": "那我应当谨慎地支配它。",

  "MY_MOD_ANCIENT_MIRROR.talk.ANY.0-0r.ancient": "又一次，镜中映出一张面孔。",
  "MY_MOD_ANCIENT_MIRROR.talk.ANY.0-0r.ancient.sfx": "event:/sfx/ui/enchant_simple",
  "MY_MOD_ANCIENT_MIRROR.talk.ANY.0-1r.char": "又一次，一个抉择。",

  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.0-0.char": "出口属于你，但代价由我承担。",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.0-1.ancient": "那就精确地支付。",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.0-attack": "Both",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.1-startattack": "Player",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.1-endattack": "Both",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.1-visit": "3"
}
```

建筑师（`THE_ARCHITECT`）对话额外支持 `-attack`、`-startattack`（对应 `StartAttackers`）和 `-endattack`（对应 `EndAttackers`），可选值为 `None`、`Player`、`Architect` 或 `Both`；`-visit` 用于覆写访问序号（非负整数）。

## 模组关键词（`ModKeywordRegistry`）

RitsuLib 会为每个注册的模组关键词在原版枚举范围之上铸造确定性的 `CardKeyword` 枚举值。该值直接存入原版 `CardModel.Keywords` 集合，因此原版的卡牌克隆、初始关键词填充、悬停提示查询与单局存档都能原生携带模组关键词，无需额外维护并行状态。

### 注册归属模组的关键词

在模型初始化冻结 `ModKeywordRegistry` 之前，通过自动注册注解或 `ModContentPackBuilder` 完成注册：

#### 注解注册

```csharp
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Keywords;

[RegisterOwnedCardKeyword(
    "bleeding",
    IconPath = "res://MyMod/images/keywords/bleeding.png",
    CardDescriptionPlacement = ModKeywordCardDescriptionPlacement.AfterCardDescription,
    IncludeInCardHoverTip = true)]
public sealed class MyKeywordRegistrations;
```

#### 内容包注册

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Keywords;

RitsuLibFramework.CreateContentPack("MyMod")
    .CardKeywordOwnedByLocNamespace(
        localKeywordStem: "bleeding",
        iconPath: "res://MyMod/images/keywords/bleeding.png",
        cardDescriptionPlacement: ModKeywordCardDescriptionPlacement.AfterCardDescription,
        includeInCardHoverTip: true)
    .Apply();
```

两种方式都会生成限定 ID `MY_MOD_KEYWORD_BLEEDING`，并对应 `card_keywords` 表中的键：

```json
{
  "MY_MOD_KEYWORD_BLEEDING.title": "流血",
  "MY_MOD_KEYWORD_BLEEDING.description": "回合结束时失去生命。消耗 {energyPrefix:energyIcons(1)} 或 {singleStarIcon} 可净化。"
}
```

### 在卡牌与其他模板中使用关键词

在 `CardModel` / `ModCardTemplate` 上，通过重写原版 `CanonicalKeywords` 并传入 `ModKeywordRegistry.GetCardKeyword(...)`（或 `.GetModCardKeyword()` 扩展）来声明初始关键词；运行时使用 `ModKeywordExtensions` 增删查询：

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Keywords;
using STS2RitsuLib.Scaffolding.Content;

public sealed class CrimsonSlashCard : ModCardTemplate
{
    public const string BleedingKeywordId = "MY_MOD_KEYWORD_BLEEDING";

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        ModKeywordRegistry.GetCardKeyword(BleedingKeywordId),
    ];
}

// 任意 CardModel 上的运行时扩展：
card.AddModKeyword(CrimsonSlashCard.BleedingKeywordId);
if (card.HasModKeyword(CrimsonSlashCard.BleedingKeywordId))
{
    card.RemoveModKeyword(ModKeywordRegistry.GetCardKeyword(CrimsonSlashCard.BleedingKeywordId));
}
```

- **自动注入卡面描述**：将 `CardDescriptionPlacement` 设为 `ModKeywordCardDescriptionPlacement.BeforeCardDescription` 或 `AfterCardDescription`，即可在卡牌描述前/后自动插入 `[gold]<标题>[/gold]。`（默认为 `None`）。
- **隐藏悬停提示**：将 `IncludeInCardHoverTip` 设为 `false`，可在保留 `CardModel.Keywords` 语义的同时不生成对应悬停提示。
- **遗物、药水、能力、充能球与负面状态模板**：`ModRelicTemplate`、`ModPotionTemplate`、`ModPowerTemplate`、`ModOrbTemplate` 和 `ModAfflictionTemplate` 提供 `protected override IEnumerable<string> RegisteredKeywordIds` 用于追加展示型悬停提示；实际玩法逻辑仍写在对应模型代码中。

## 原版标准图标与卡牌令牌对齐

RitsuLib 在所有模组文本表面上实现了与原版 `LocString` 一致的标准图标及卡牌上下文令牌支持，包括 `{singleStarIcon}`、`{energyPrefix}`、`{energyPrefix:energyIcons(N)}`、`EnergyVar.ColorPrefix` 以及 `{IsOstyAlive}`：

1. **框架显式注入（`StandardLocStringTokens.AddStandardIconTokens(...)`）**：RitsuLib 内部令牌辅助器会在以下所有显示表面自动注入 `{singleStarIcon}`、按所属模型/角色牌池解析 `{energyPrefix}`（借助 `EnergyIconHelper.GetPrefix(...)`），并将该前缀同步写入 `EnergyVar.ColorPrefix`：
   - 模组关键词（`ModKeywordRegistry.CreateHoverTip`、`GetTitle`、`GetDescription` 及 `CardKeywordExtensions` 路由补丁）
   - 动态变量悬停提示（`DynamicVar.WithTooltip(...)` 与 `WithSharedTooltip(...)`）
   - 自定义牌堆提示（`ModCardPileHoverTipFactory`）
   - 次级资源（Secondary Resource）标题与提示
   - 自定义奖励描述（`ModCustomReward.Description`）
   - 卡牌类型文本钩子、卡牌描述/标题能力贡献者（`ICardDescriptionContributor`、`ICardTitleContributor`，同时自动提供 `{IsOstyAlive}`、`IfUpgraded`、`OnTable`、`InCombat`、`IsTargeting`、`TargetType` 与 `GainsBlock`）
   - 非卡牌模型描述（`RelicModel`、`PotionModel`、`PowerModel`、`EnchantmentModel`、`AfflictionModel` 与 `OrbModel`）
2. **全局 SmartFormat 自动回退（`StandardIconLocStringSource`）**：框架启动时自动向 `LocManager` 的 `SmartFormatter` 注入 `StandardIconLocStringSource`，即使你在上述场景之外构造独立的 `LocString`，`{singleStarIcon}` 与 `{energyPrefix}` 也能安全解析而不报错。

::: info 关键词描述中的卡牌变量限制
关键词悬停提示自动支持 `{singleStarIcon}` 和跟随当前角色的 `{energyPrefix}`（例如 `{energyPrefix:energyIcons(1)}`），但关键词提示并不绑定某一张具体卡牌实例，因此不能在 `card_keywords` 描述中使用 `{Damage}`、`{Block}` 等卡牌动态变量。
:::

完整解析优先级与自定义 `IFormatter` / `ISource` 扩展请继续阅读 [SmartFormat 与占位符解析](/zh-cn/guide/loc-string-placeholder-resolution)。

## 模组 UI 本地化（`I18N` 与 `I18NLocTableBridge`）

对于模组设置页、调试面板等原版模型表之外的简单键值文本，创建 `I18N`（`STS2RitsuLib.Utils`）实例：

```csharp
using STS2RitsuLib;

var i18n = RitsuLibFramework.CreateModLocalization(
    modId: "MyMod",
    instanceName: "settings",
    pckFolders: ["res://MyMod/localization/settings"]);

var label = i18n.Get("settings.enabled", "启用");
```

`I18N` 默认沿用游戏自身的回退策略：非英语环境下优先加载当前语言文件，缺失键自动用 `eng.json` 补齐。如需指定其他回退语言，调用 `CreateModLocalizationWithFallback(...)`；若翻译放在 `ResourcePack` 中，可使用 `I18N.FromResourcePack(...)`。

### 将 `I18N` 桥接为虚拟 `LocTable`

当原版或框架 API 明确要求 `LocString`、而文本又维护在你的 `I18N` JSON 中时，可注册虚拟表桥接：

```csharp
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib;

var uiLoc = RitsuLibFramework.CreateModLocalization(
    modId: "MyMod",
    instanceName: "ui",
    pckFolders: ["res://MyMod/localization/ui"]);

RitsuLibFramework.RegisterI18NLocTableBridge("MyMod", uiLoc, stem: "UI");

var tableId = RitsuLibFramework.GetI18NLocTableId("MyMod", stem: "UI"); // MY_MOD_I18N_UI
var title = new LocString(tableId, "panel.header");
```

该桥接不会向原版游戏的本地化表集合插入条目：每当 `I18N.Changed` 触发时，RitsuLib 会自动刷新虚拟表快照；当 `uiLoc.Dispose()` 被调用时，虚拟表也会自动注销。
