---
title: "Godot 场景编写"
description: "规范组织 Mod 的 .tscn 场景与 PCK 目录，正确注册 C# Godot 脚本，使用 RitsuGodotNodeFactories 与 _Ready 节点附加。"
---

# Godot 场景编写

《杀戮尖塔 2》基于 Godot 4 与 C# 运行。当 Mod 需要在 `.pck` 中随包发布 `.tscn` 场景、自定义控件或着色器时，RitsuLib 提供了 C# 脚本桥接注册、基于 Profile 的场景加载、强类型节点转换工厂以及 `_Ready` 子节点附加注册表，让你的场景能与游戏本体和其他 Mod 稳定共存。

## Godot 工程基线与模组资源目录

在 Godot 4 中，执行 `--export-pack` 导出 `.pck` 时，**`project.godot` 所在目录就是 `res://` 根目录**。推荐参考 [Alchyr/ModTemplate-StS2](https://github.com/Alchyr/ModTemplate-StS2) 的结构，将**资源**（`MyMod/`）与 **C# 代码**（`MyModCode/`）分别归入带模组前缀的独立目录中——这样多个模组的 `.pck` 同时挂载到虚拟 `res://` 文件系统时，不仅资源不会与原版或其他模组撞路径，挂载在 `.tscn` 节点上的 C# 脚本路径（`res://MyModCode/...`）也不会彼此冲突：

<FileTree title="Godot 工程源码目录（project.godot 所在目录 = res://）" :lines='["- MyMod/ # Godot 工程根目录（= res://）","  - **project.godot** # 确立 res:// 根目录基线","  - **export_presets.cfg** # Godot --export-pack 导出预设（排除 local.props 与构建中间产物）","  - **MyMod.csproj** # C# 模组工程","  - **MyMod.json** # 模组清单（has_pck: true）","  - MyModCode/ # 模组专属 C# 源码目录（隔离 res://MyModCode/ 脚本路径）","    - MainFile.cs # [ModInitializer] 初始化入口","    - Cards/","    - Scenes/ # 挂载在 .tscn 节点上的 C# 脚本","  - MyMod/ # 模组专属资源目录（打入 .pck 后对应 res://MyMod/）","    - mod_image.png # 可选模组图标","    - localization/ # 游戏本地化表（eng/、zhs/ 等）","    - scenes/","      - characters/","        - pyromancer_visuals.tscn","      - events/","        - ember_shrine.tscn","      - ui/","        - pyromancer_energy_counter.tscn","    - images/","      - cards/","      - character/","    - materials/","      - card_frame_ember.tres","    - audio/","      - my_mod.bank","      - GUIDs.txt"]' />

实际部署到游戏目录 `<Sts2Dir>/mods/MyMod/` 时，磁盘上只需放编译产物，游戏启动时由 Godot 自动将 `MyMod.pck` 挂载到虚拟 `res://` 文件系统中：

<FileTree title="游戏运行时部署目录（<Sts2Dir>/mods/MyMod/）" :lines='["- mods/","  - MyMod/","    - **MyMod.dll** # 编译输出的模组程序集","    - **MyMod.json** # 模组清单（has_pck: true）","    - **MyMod.pck** # Godot 导出的资源包（运行时挂载为 res://MyMod/...）"]' />

## 启动时注册 C# 场景脚本

只要 `.pck` 中有任何 `.tscn` 节点挂载了 C# 脚本，就必须在 Mod 初始化入口调用一次脚本注册，且时机必须早于任何模型或 UI 实例化该场景。

1. 确保挂载到场景节点上的 C# 脚本类为 `public`，并已编译进 Mod 程序集。
2. 在 `[ModInitializer]` 初始化入口调用一次 `RitsuLibFramework.EnsureGodotScriptsRegistered(...)`。
3. 随后再注册内容包与各类模型，保证 Profile 引用的场景在进入游戏前就能正确解析脚本类型。

```csharp
using System.Reflection;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public static readonly Logger Logger = RitsuLibFramework.CreateLogger("MyMod");

    public static void Initialize()
    {
        // 通过 ScriptManagerBridge 注册当前程序集中的 C# Godot 脚本（按程序集幂等去重）
        RitsuLibFramework.EnsureGodotScriptsRegistered(
            Assembly.GetExecutingAssembly(),
            Logger);

        // 脚本注册完成后再注册内容包
        MyContentPack.Register();
    }
}
```

::: warning 漏掉脚本注册的典型症状
未调用 `EnsureGodotScriptsRegistered` 时，Godot 往往仍能读取 `.tscn` 文件本身，但无法解析挂在节点上的 C# 脚本类型——结果节点会退化成普通基类（如 `Node2D` 或 `Control`），自定义字段与 `_Ready` 逻辑完全不会执行。
:::

## 场景加载原则：优先 Profile，按需 Factory

对于静态视觉资源，优先通过模型的 `AssetProfile` 指定 `.tscn` 路径，不要到处手写 `ResourceLoader.Load<PackedScene>`：

```csharp
using STS2RitsuLib.Scaffolding.Content;

public sealed class EmberShrineEvent : ModEventTemplate
{
    public override EventAssetProfile AssetProfile => new()
    {
        LayoutScenePath = "res://MyMod/scenes/events/ember_shrine.tscn",
        BackgroundScenePath = "res://MyMod/scenes/events/ember_shrine_bg.tscn",
    };
}
```

只有当场景结构依赖运行时状态（例如当前进阶等级、当前角色或程序化拼接），或者你刻意不想维护 `.tscn` 文件时，再覆写模板提供的运行时 Factory 钩子：

| 模板 / 接口 | 工厂方法 | 返回 `null` 时的行为 |
| :--- | :--- | :--- |
| `ModEventTemplate` / `IModEventLayoutPackedSceneFactory` | `TryCreateLayoutPackedScene()` | 回退到 `AssetProfile.LayoutScenePath` |
| `ModEventTemplate` / `IModEventBackgroundPackedSceneFactory` | `TryCreateBackgroundPackedScene()` | 回退到 `AssetProfile.BackgroundScenePath` |
| `ModEventTemplate` / `IModEventVfxFactory` | `TryCreateEventVfx()`（需开启 `SuppliesCustomEventVfx => true`） | 回退到 `AssetProfile.VfxScenePath` |
| `ModEncounterTemplate` / `IModEncounterCombatSceneFactory` | `TryCreateEncounterCombatScene()`（需开启 `SuppliesEncounterCombatSceneFromFactory => true`） | 回退到 `AssetProfile.EncounterScenePath` |
| `ModEncounterTemplate` | `BuildProgrammaticCombatBackground(ActModel, Rng)`（需开启 `UseProgrammaticCombatBackground => true`） | 回退到章节或磁盘默认背景布局 |
| `ModOrbTemplate` / `IModOrbSpriteFactory` | `TryCreateOrbSprite()` | 回退到 `AssetProfile.VisualsScenePath` |
| `ModCharacterTemplate` / `ModMonsterTemplate` / `IModCreatureVisualsFactory` | `TryCreateCreatureVisuals()` | 回退到 `VisualsPath` / `VisualsScenePath` |

### 运行时打包场景与程序化战斗背景

对于要求返回 `PackedScene` 的接口（例如 `TryCreateLayoutPackedScene()`），可用 `RitsuGodotNodeExtensions.AddUniqueChild(...)` 搭建节点树，再通过 `RitsuGodotPackedSceneHelper.PackRootOrNull(root)` 打包。对于需要显式指定背景图层、不想受限于原版固定目录 `res://scenes/backgrounds/<id>/layers` 的遭遇战，可以使用 `CombatBackgroundAssetsFactory.Create(...)`：

#### 运行时打包 PackedScene

```csharp
using Godot;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Godot;

public sealed class DynamicEventLayout : ModEventTemplate
{
    protected override PackedScene? TryCreateLayoutPackedScene()
    {
        var root = new Control { Name = "EmberDynamicLayout" };
        root.AddUniqueChild(new TextureRect { Texture = LoadBackdropForRun() }, "Backdrop");
        return RitsuGodotPackedSceneHelper.PackRootOrNull(root);
    }
}
```

#### 程序化战斗背景

```csharp
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using STS2RitsuLib.Scaffolding.Content;

public sealed class EmberBossEncounter : ModEncounterTemplate
{
    protected override bool UseProgrammaticCombatBackground => true;

    protected override BackgroundAssets? BuildProgrammaticCombatBackground(ActModel parentAct, Rng rng)
    {
        return CombatBackgroundAssetsFactory.Create(
            backgroundScenePath: "res://MyMod/scenes/backgrounds/ember_arena.tscn",
            bgLayers: ["res://MyMod/scenes/backgrounds/layers/ember_bg_01.tscn"],
            fgLayer: "res://MyMod/scenes/backgrounds/layers/ember_fg_01.tscn");
    }
}
```

## 场景槽位约定与 `RitsuGodotNodeFactories`

在 Godot 编辑器里制作角色或 UI 场景时，你并不需要强行挂载 STS2 内部 C# 节点脚本。`RitsuGodotNodeFactories` 内置了显式节点转换工厂，可以把标准 Godot 场景或贴图转换成游戏可直接使用的运行时节点，并自动补齐缺失的必要槽位：

- **`NCreatureVisuals`**：识别 `%Visuals`（`Node2D`）、可选 `%PhobiaModeVisuals`、`Bounds`（`Control`）、`%CenterPos`（`Marker2D`）、`IntentPos`（`Marker2D`）以及可选 `%OrbPos` / `%TalkPos`。缺失的 `Bounds`、`%CenterPos`、`IntentPos` 以及 `%FormVfx`（STS2 0.110.0+）会自动生成。
- **`NEnergyCounter`**：转换 `%Layers`、`%RotationLayers`、`%EnergyVfxBack`、`%EnergyVfxFront`、`Label`（自动将普通 Godot `Label` 转换为带主题覆盖的 `MegaLabel`）与 `%StarAnchor`。
- **其他内置工厂**：`NMerchantCharacter`、`NRestSiteCharacter`、`NCardTrailVfx`、`Node2D` 与 `TextureRect`。

下面是一份纯 Godot 节点构成的生物场景示例，无需任何自定义脚本即可被 RitsuLib 正确转换为 `NCreatureVisuals`：

```ini
[gd_scene load_steps=2 format=3]

[ext_resource type="Texture2D" path="res://MyMod/images/character/idle.png" id="1_idle"]

[node name="PyromancerVisuals" type="Node2D"]

[node name="Visuals" type="Sprite2D" parent="."]
unique_name_in_owner = true
position = Vector2(0, -140)
texture = ExtResource("1_idle")

[node name="Bounds" type="Control" parent="."]
offset_left = -120.0
offset_top = -280.0
offset_right = 120.0
offset_bottom = 0.0

[node name="CenterPos" type="Marker2D" parent="."]
unique_name_in_owner = true
position = Vector2(0, -140)

[node name="IntentPos" type="Marker2D" parent="."]
position = Vector2(0, -340)
```

::: info 显式转换与 BaseLib 兼容
`RitsuGodotNodeFactories` **不会**全局修补 `PackedScene.Instantiate`，从而让 BaseLib 的场景转换与游戏本体加载保持各自独立的控制权。需要手动转换时请显式调用 `CreateFromScene<TNode>`、`CreateFromScenePath<TNode>` 或 `CreateFromResource<TNode>`，也可通过 `RegisterFactory<TNode>(IRitsuGodotNodeFactory<TNode>)` 注册自定义转换器。
:::

## 在 `_Ready` 阶段声明式附加子节点

如果要往游戏已有节点（如战斗界面、顶部栏、房间节点）下挂载自定义控件或特效层，优先使用 `ModNodeAttachmentRegistry`，避免直接编写脆弱的 Harmony `_Ready` 补丁：

```csharp
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

var attachments = ModNodeAttachmentRegistry.For("my_mod");

attachments.RegisterReadyChildFromScene<NCombatUi, Control>(
    localId: "ember_meter",
    scenePath: "res://MyMod/scenes/ui/ember_meter.tscn",
    setup: (combatUi, meter) =>
    {
        meter.Position = new Vector2(48f, 180f);
    },
    options: new NodeAttachmentOptions
    {
        Name = "MyModEmberMeter",
        Order = 10,
        UniqueNameInOwner = true,
        DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName,
        AddMode = NodeAttachmentAddMode.AddChildSafely,
        SetupTiming = NodeAttachmentSetupTiming.AfterAdd,
    });
```

`NodeAttachmentOptions` 的常用控制项：
- **`DuplicatePolicy`**：支持 `AllowDuplicateName`、`ReuseExistingByName`、`SkipIfExistingByName`、`ReplaceExistingByName` 与 `ThrowIfExistingByName`（选择除默认项外的策略时必须同时设置 `Name`）。
- **插入位置**：`ChildIndex`、`InsertBeforeName`、`InsertAfterName` 最多同时指定一项；需要挂载到深层子容器时可配合 `AttachParentSelector`。
- **需经工厂转换的场景**：如果子节点场景需要先走 `RitsuGodotNodeFactories` 转换，改用 `RegisterReadyChildFromConvertedScene<TParent, TNode>(...)`。

## 场景打包与发布检查清单

- 确认 `<modid>.json` 中 `has_pck` 为 `true`，每次修改 `.tscn`、`.tres` 或导入资源后都重新导出 `<modid>.pck`。
- 所有路径必须指向打包后实际存在于 `.pck` 中的 `res://` 资源，切勿引用 `res://.godot/` 内部文件或编辑器专用插件资源。
- 挂载到 `.tscn` 的 C# 脚本类必须为 `public`，且其所属程序集已在场景实例化前调用 `EnsureGodotScriptsRegistered(...)`。
- 战斗、商店与事件场景务必同时测试正常进入与读档恢复两条路径。
