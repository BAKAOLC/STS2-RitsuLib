---
title: "资源配置与回退链"
description: "通过 RitsuLib 的声明式 AssetProfile 配置贴图、材质、场景与音效，理解安全回退机制与运行时视觉重载。"
---

# 资源配置与回退链

只要 RitsuLib 的内容模板暴露了 `AssetProfile`，就应该把资源路径与材质写在配置里，而不是直接去补丁或魔改 UI 节点。RitsuLib 只会读取非空字段；未填写的字段会自动保留游戏原值或模板内置回退值。

## 卡牌资源、材质与先古布局

`CardAssetProfile` 覆盖 `NCard` 的全部可见槽位：主卡图、测试版卡图、边框、卡图描边、能量图标、标题横幅、覆盖层场景以及先古卡专用元素。对于每个支持材质的槽位，既可以通过 `*MaterialPath` 指定 `.tres` 路径，也可以通过 `*Material` 直接传入代码中创建的 Godot `Material` 实例。

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Scaffolding.Content;

public sealed class FlameSlashCard()
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://my_mod/images/cards/flame_slash.png",
        BetaPortraitPath = "res://my_mod/images/cards/beta/flame_slash.png",
        EnergyIconPath = "res://my_mod/images/ui/energy_ember.png",
        FrameMaterialPath = "res://my_mod/materials/card_frame_ember.tres",
        OverlayScenePath = "res://my_mod/scenes/cards/flame_overlay.tscn",
    };
}
```

### 控制先古卡牌布局

通过 `CardAssetProfile.VisualStyle`（`CardVisualStyle`），可以在不改动游戏逻辑稀有度的前提下独立控制卡面布局：

| 枚举值 | 行为说明 |
| :--- | :--- |
| `CardVisualStyle.Default` | 沿用游戏本体的稀有度判定（仅 `CardRarity.Ancient` 使用先古布局）。 |
| `CardVisualStyle.Standard` | 即使稀有度为 `CardRarity.Ancient`，也强制使用普通卡面布局。 |
| `CardVisualStyle.Ancient` | 在不改变玩法稀有度的情况下，强制使用先古卡面布局。 |

如果要复用原版先古卡边框资源，直接调用 `ContentAssetProfiles.AncientCard(poolEntry, cardEntry, cardType)` 即可自动填充先古边框、标题横幅、文本背景路径，并将 `VisualStyle` 设为 `CardVisualStyle.Ancient`。

::: info 卡图内置占位回退
继承 `ModCardTemplate` 且未填写 `PortraitPath` 时，RitsuLib 会自动回退到框架内嵌的占位图 PNG，保证开发期卡牌在图鉴与战斗中仍清晰可见。发布前请替换为自己的 `res://` 贴图。
:::

### 按卡池定制牌组查看界面

`CardPoolAssetProfile` 提供了 `DeckViewStyle`（`CardPoolDeckViewStyle`），可针对自定义卡池替换牌组查看界面（`NDeckViewScreen`）的排序工具栏背景、排序按钮贴图与 HSV 着色材质，以及升级预览标签颜色；材质类字段还支持传入 `Func<CardPoolDeckViewStyleContext, Material?>` 动态回调。

## 支持的 Profile 一览

| 内容类型 | Profile 类型 | 主要可替换槽位 |
| :--- | :--- | :--- |
| 卡牌 | `CardAssetProfile` | 卡图、测试版卡图、边框、肖像框、能量图标、标题横幅、覆盖层场景、先古专用元素、路径与 `Material` 实例、`VisualStyle` |
| 卡池 | `CardPoolAssetProfile` | `DeckViewStyle`（`CardPoolDeckViewStyle`），用于定制牌组查看界面工具栏与排序按钮 |
| 遗物 | `RelicAssetProfile` | `IconPath`、`IconOutlinePath`、`BigIconPath` |
| 能力 | `PowerAssetProfile` | `IconPath`、`BigIconPath` |
| 充能球 | `OrbAssetProfile` | `IconPath`、`VisualsScenePath` |
| 药水 | `PotionAssetProfile` | `ImagePath`、`OutlinePath` |
| 侵蚀（Affliction） | `AfflictionAssetProfile` | `OverlayScenePath` |
| 附魔（Enchantment） | `EnchantmentAssetProfile` | `IconPath` |
| 局内修正项（Modifier） | `ModifierAssetProfile` | `IconPath` |
| 章节（Act） | `ActAssetProfile` | `BackgroundScenePath`、`RestSiteBackgroundPath`、`MapTopBgPath`、`MapMidBgPath`、`MapBotBgPath`、`ChestSpineResourcePath`、`BackgroundLayersDirectoryPath` |
| 怪物 | `MonsterAssetProfile` | `VisualsScenePath` |
| 遭遇战（Encounter） | `EncounterAssetProfile` | `EncounterScenePath`、`BackgroundScenePath`、`BackgroundLayersDirectoryPath`、`BossNodeSpinePath`、`ExtraAssetPaths`、`MapNodeAssetPaths`、`RunHistoryIconPath`、`RunHistoryIconOutlinePath` |
| 事件 | `EventAssetProfile` | `LayoutScenePath`、`InitialPortraitPath`、`BackgroundScenePath`、`VfxScenePath` |
| 先古事件表现 | `AncientEventPresentationAssetProfile` | `MapIconPath`、`MapIconOutlinePath`、`RunHistoryIconPath`、`RunHistoryIconOutlinePath`、`StageProcedural`（`AncientEventStageProceduralVisualSet`） |
| 休息处选项 | `RestSiteOptionAssetProfile` | `IconPath` |
| 时间线历史节点（Epoch） | `EpochAssetProfile` | `PackedPortraitPath`、`BigPortraitPath` |
| 角色 | `CharacterAssetProfile` | 按用途分组的 `Scenes`、`Ui`、`Vfx`、`Spine`、`Audio`、`Multiplayer`、`VisualCues`、`WorldProceduralVisuals`，以及原版遗物/药水/卡牌专属覆盖 |

::: tip 显式 Mod 路径与 ContentAssetProfiles 工厂的取舍
`ContentAssetProfiles.*(...)`（例如 `ContentAssetProfiles.FromVanillaActId("hive")`）仅用于明确借用原版目录和图集约定的场景，不会根据 Mod 模型 ID 推导路径。Mod 自有美术资源请直接书写显式 `res://<modid>/...` 路径，更直观也更便于排查。
:::

## 角色 Profile 与占位回退合并

`CharacterAssetProfile` 按职责对角色资源进行分组，即使只覆盖部分资源也能保持结构清晰：

```csharp
using Godot;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Content;

public sealed class PyromancerCharacter
    : ModCharacterTemplate<PyromancerCardPool, PyromancerRelicPool, PyromancerPotionPool>
{
    // 开发期从铁甲战士借用缺失槽位；美术补齐后建议改为 null 进行验收。
    public override string? PlaceholderCharacterId => CharacterAssetProfiles.DefaultPlaceholderCharacterId;

    public override CharacterAssetProfile AssetProfile => new()
    {
        Scenes = new()
        {
            VisualsPath = "res://my_mod/scenes/characters/pyromancer_visuals.tscn",
            EnergyCounterPath = "res://my_mod/scenes/ui/pyromancer_energy_counter.tscn",
        },
        Ui = new()
        {
            IconTexturePath = "res://my_mod/images/character/top_icon.png",
            CharacterSelectIconPath = "res://my_mod/images/character/select_icon.png",
            CharacterSelectBgPath = "res://my_mod/images/character/select_bg.png",
            MapMarkerPath = "res://my_mod/images/character/map_marker.png",
        },
        Vfx = new(
            TrailStyle: new(
                OuterTrailModulate: Colors.OrangeRed,
                InnerTrailModulate: Colors.Gold)),
        Audio = new()
        {
            AttackSfx = "event:/my_mod/pyromancer_attack",
            CastSfx = "event:/my_mod/pyromancer_cast",
        },
        VanillaRelicVisualOverrides =
        [
            new(CharacterOwnedVanillaRelicModelId.YummyCookie, new RelicAssetProfile(
                IconPath: "res://my_mod/images/relics/pyromancer_cookie.png")),
        ],
    };
}
```

### 占位角色合并机制

`ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>` 通过 `CharacterAssetProfiles.Resolve(AssetProfile, PlaceholderCharacterId)` 解析最终配置：

1. `PlaceholderCharacterId` 默认值为 `CharacterAssetProfiles.DefaultPlaceholderCharacterId`（`"ironclad"`）；`CharacterAssetProfiles` 同时内置了 `Ironclad()`、`Silent()`、`Defect()`、`Regent()` 与 `Necrobinder()` 预设工厂。
2. `CharacterAssetProfiles.Merge(fallback, profile)` 按字段逐项合并，仅用回退配置补齐为 `null` 的字段，保留所有已显式填写的分组字段及按条目合并的原版遗物/药水/卡牌专属外观。
3. `Scenes.VisualsPath`、`Scenes.MerchantAnimPath`、`Scenes.RestSiteAnimPath`、`Ui.IconPath` 与 `Ui.CharacterSelectBgPath` 不仅接受 `PackedScene`（`.tscn`），也直接支持 `Texture2D`（`.png`）。

## 外部覆盖注册表与运行时视觉重载

如果需要为原版内容或其他 Mod 的模型更换外观（无法直接继承 RitsuLib 模板），可以使用外部覆盖注册表：

#### 非卡牌与牌组界面覆盖

```csharp
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

// 无需继承原版类即可替换原版遗物图标
ExternalAssetOverrideRegistry.RegisterRelicIconPathProvider(
    "my_mod:burning_blood_alt",
    relic => relic.Id.Entry == "BURNING_BLOOD"
        ? "res://my_mod/images/relics/burning_blood_alt.png"
        : null);

// 定制原版卡池的牌组查看界面样式
CardPoolDeckViewStyleRegistry.RegisterProvider(
    "my_mod:ironclad_deck_style",
    pool => pool.Id.Entry == "IRONCLAD"
        ? new CardPoolDeckViewStyle { UpgradePreviewLabelColor = Godot.Colors.Gold }
        : null);
```

#### 卡牌材质与运行时刷新

```csharp
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

// 为任意符合条件的卡牌或卡池挂载动态材质提供器
ExternalCardMaterialOverrideRegistry.RegisterFrameProvider(
    "my_mod:foil_cards",
    card => ShouldUseFoil(card) ? foilMaterial : null);

// 当模型自身的 AssetProfile 在运行时动态变化后，主动触发活跃节点刷新
cardModel.RequestVisualReload();
relicModel.RequestVisualReload();
```

`RuntimeAssetReloadExtensions.RequestVisualReload()` 支持 `CardModel`、`RelicModel`、`PotionModel`、`PowerModel` 与 `OrbModel`，会请求刷新当前界面与战斗中匹配引用或 `ModelId` 的活跃节点。若要整套替换原版或第三方角色资源，可通过内容包注册 `CharacterAssetReplacementRegistrationEntry`。

## 缺失路径处理与发布前验收

在应用任何路径类替换前，RitsuLib 都会先检查资源是否存在且类型匹配（`Texture2D`、`CompressedTexture2D`、`PackedScene`、`Material` 或 `Resource`）：

- **路径不存在或类型不匹配**：RitsuLib 会输出包含模型名、属性名与路径的警告日志，跳过本次覆盖并安全保留游戏原值或回退资源。
- **直接传入的 `Material` 无效**：如果代码中创建的材质抛出异常或未通过 `GodotObject.IsInstanceValid(...)` 检查，框架会记录警告并回退。

::: warning 将角色资源警告视为发布阻断问题
卡牌和遗物在缺图时通常还能回退到占位图或原版图标，但角色视觉与世界场景几乎没有通用的安全回退。正式发布前，建议暂时将 `PlaceholderCharacterId` 设为 `null`（或逐项核对关键可见资源），并检查 `godot.log` 确保没有任何 `[Assets]` 缺失警告。
:::
