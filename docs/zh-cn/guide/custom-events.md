---
title: 自定义事件
description: 基于 RitsuLib 模板构建普通事件与先古之民事件，生成稳定选项键，为既有先古之民追加选项、扩展垃圾堆候选池，并编写先古之民对话。
---

# 自定义事件

RitsuLib 为普通地图事件与先古之民（Ancient）事件提供现成模板，同时提供非侵入式扩展接口，用于向已有先古之民追加选项，以及向原版“垃圾堆”事件扩充候选卡牌与遗物。

## 事件与先古之民模型

普通事件继承 `ModEventTemplate`，先古之民事件继承 `ModAncientEventTemplate`：

```csharp
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

[RegisterActEvent(typeof(MyAct))]
public sealed class QuietDoorEvent : ModEventTemplate
{
    public override EventAssetProfile AssetProfile => new()
    {
        LayoutScenePath = "res://MyMod/scenes/events/quiet_door.tscn",
        BackgroundScenePath = "res://MyMod/scenes/events/quiet_door_bg.tscn",
    };
}
```

`ModAncientEventTemplate` 还额外提供 `AncientPresentationAssetProfile`（地图图标与历史记录图标覆写）以及 `IsValidForAct(ActModel)`，便于共享先古之民精细控制可出现的章节。

#### CLR 特性

```csharp
[RegisterActEvent(typeof(MyAct))]
public sealed class QuietDoorEvent : ModEventTemplate { }

[RegisterSharedEvent]
public sealed class WanderingLanternEvent : ModEventTemplate { }

[RegisterSharedAncient]
public sealed class MirrorAncient : ModAncientEventTemplate { }

[RegisterActAncient(typeof(MyAct))]
public sealed class ActAncient : ModAncientEventTemplate { }
```

#### 内容包（Content Pack）

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .ActEvent<MyAct, QuietDoorEvent>()
    .SharedEvent<WanderingLanternEvent>()
    .SharedAncient<MirrorAncient>()
    .ActAncient<MyAct, ActAncient>()
    .Apply();
```

## 选项键与遗物选项

`ModEventTemplate` 和 `ModAncientEventTemplate` 均内置带命名空间的选项键辅助方法（格式为 `{Id.Entry}.pages.{pageName}.options.{optionName}`），防止多模组间本地化键名冲突：

```csharp
protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
[
    new EventOption(this, OpenDoorAsync, InitialOptionKey("OPEN")),
    CreateModRelicOption<MyRelic>(
        onChosen: async () => await GoToPage("REWARD_TAKEN")),
];
```

- 初始页使用 `InitialOptionKey("OPEN")`，自定义后续页使用 `ModOptionKey("SECOND_PAGE", "LEAVE")`。
- 在 `ModEventTemplate` 中可通过 `PageDescription("REWARD_TAKEN")` 直接查询 `{Id.Entry}.pages.REWARD_TAKEN.description`。
- 在 `ModAncientEventTemplate` 中，调用无回调重载 `CreateModRelicOption<MyRelic>()` 默认会自动将遗物可变副本授予 `Owner`，并调用 `Done()` 结束先古之民事件流程。

::: warning 发布后保持页面名与选项名稳定
页面名称与选项名称直接构成本地化 JSON（`events.json` / `ancients.json`）中的键名，发布后改动会导致现有翻译失效。
:::

## 给已有先古之民追加选项

如果只想给原版或其他模组的先古之民增加选项而不替换其事件类，通过 `.AncientOption<TAncient>(rule)` 注册 `ModAncientOptionRule`：

```csharp
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models.Events;
using STS2RitsuLib;
using STS2RitsuLib.Scaffolding.Ancients.Options;

RitsuLibFramework.CreateContentPack("MyMod")
    .AncientOption<TheArchitect>(ModAncientOptionRule.Single(
        ancient => new EventOption(
            ancient,
            async () => await HandleCustomChoiceAsync(ancient),
            "MY_MOD_ARCHITECT_OPTION"),
        condition: ancient => ancient.Owner?.Character is MyCharacter,
        priority: 10,
        skipDuplicateTextKeys: true))
    .Apply();
```

- **`Condition`**：可选前置条件，`null` 表示始终通过。
- **`Priority`**：数值越高越先执行，相同优先级按注册顺序排列。
- **`SkipDuplicateTextKeys`**：默认为 `true`，跳过非空 `EventOption.TextKey` 已出现过的重复选项。

## 扩展“垃圾堆”候选池

卡牌或遗物注册为 `ModelDb` 内容后，即可将其追加到原版垃圾堆事件的对应选项候选池中：

#### CLR 特性

```csharp
[RegisterCard(typeof(MyCardPool))]
[RegisterTrashHeapCard]
public sealed class ScrapBlade
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
}

[RegisterRelic(typeof(MyRelicPool))]
[RegisterTrashHeapRelic]
public sealed class RustyGear : ModRelicTemplate
{
}
```

#### 内容包 / 直接调用

```csharp
// 内容包写法
RitsuLibFramework.CreateContentPack("MyMod")
    .TrashHeapCard<ScrapBlade>()
    .TrashHeapRelic<RustyGear>()
    .Apply();

// 或直接通过框架入口注册
RitsuLibFramework.RegisterTrashHeapCard<ScrapBlade>("MyMod");
RitsuLibFramework.RegisterTrashHeapRelic<RustyGear>("MyMod");
```

- 注册的卡牌会追加到“随便拿点垃圾”（Grab）候选池，遗物会追加到“扎进垃圾堆”（Dive In）候选池。
- 垃圾堆事件从原版与模组共同组成的候选池中等概率抽取。RitsuLib 会按 `ModelId` 去重，但**不会**额外叠加稀有度或解锁状态过滤。

## 先古之民对话

`ModAncientEventTemplate` 默认扫描 `ancients` 本地化表中的 `talk` 键并自动组装对话集合；仅当对话结构无法用本地化 JSON 表达时，才覆写 `DefineDialogues()`。

```json
{
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-0.ancient": "你带来了一份未来。",
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-1.char": "那我应该谨慎地使用它。"
}
```

如需为**建筑师**（The Architect）补充自定义角色专属对话，将键写在 `THE_ARCHITECT.talk.<CHARACTER_ENTRY>.*` 下。完整键名规则请参阅 [本地化、关键词与图标令牌](/zh-cn/guide/localization-and-keywords)。
