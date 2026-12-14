---
title: "角色视觉与动画"
description: "通过 VisualCueSet、程序化世界视觉、ModAnimStateMachine 与多形态动画后端，驱动 Spine 与非 Spine 角色及怪物。"
---

# 角色视觉与动画

RitsuLib 为玩家角色（`ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>`）与怪物（`ModMonsterTemplate`）提供了分层的视觉与动画接入机制。建议从满足需求的最小接入点开始，只有在静态资源或 Cue 无法表达复杂行为时，再升级到节点工厂或自定义状态机。

## 按需选择最小接入点

| 需求场景 | 推荐使用的接入点 |
| :--- | :--- |
| 替换打包好的 `.tscn` 场景或单张 `.png` 静态图 | `CharacterAssetProfile.Scenes.VisualsPath` 或 `MonsterAssetProfile.VisualsScenePath` |
| 驱动非 Spine 静态图、定时姿势或逐帧序列 | `CharacterAssetProfile.VisualCues`（`VisualCueSet`） |
| 免 `.tscn` 配置商店与休息处角色形象 | `CharacterAssetProfile.WorldProceduralVisuals`（`ModCharacterWorldSceneVisuals.Procedural()`） |
| 在代码中动态构建 `NCreatureVisuals` 节点树 | 覆写 `TryCreateCreatureVisuals()`（`IModCreatureVisualsFactory`） |
| 替换原版 Spine `CreatureAnimator` | 覆写 `SetupCustomCreatureAnimator(MegaSprite)`（`IModCreatureAnimatorFactory`） |
| 自定义战斗动画状态图（支持 Spine 与非 Spine） | 覆写 `SetupCustomCombatAnimationStateMachine(...)`（`IModCreatureCombatAnimationStateMachineFactory`） |
| 自定义商店 / 休息处动画状态机 | 覆写 `SetupCustomMerchantAnimationStateMachine(...)` / `SetupCustomRestSiteAnimationStateMachine(...)` |

任意工厂或状态机创建方法返回 `null` 时，框架都会无缝回退到默认 Spine 动画器或单次 Cue 播放路径。

## 视觉提示（`VisualCueSet`）与帧序列

`VisualCueSet` 可将逻辑动画提示（如 `idle`、`attack`、`cast`、`hit`、`die`、`relaxed`）映射为常驻静态图、定时单帧姿势或逐帧动画序列，并支持按提示或按帧配置 `VisualNodeStyle`（偏移、缩放、旋转、翻转与颜色调制）。

```csharp
using Godot;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Visuals;
using STS2RitsuLib.Scaffolding.Visuals.Definition;

public override CharacterAssetProfile AssetProfile => new()
{
    Scenes = new(VisualsPath: "res://my_mod/images/character/idle.png"),
    VisualCues = ModVisualCues.CueSet()
        // 常驻待机静态图
        .Single("idle", "res://my_mod/images/character/idle.png")
        // 定时单帧：停留 0.45 秒后触发完成事件，让状态机自动回到 idle
        .Single("attack", "res://my_mod/images/character/attack.png", durationSeconds: 0.45f)
        // 多帧序列，支持默认样式与单帧样式覆盖
        .Sequence("cast", seq => seq
            .DefaultStyle(VisualNodeStyle.Create(scale: new Vector2(1.05f, 1.05f)))
            .Frame("res://my_mod/images/character/cast_01.png", 0.12f)
            .Frame("res://my_mod/images/character/cast_02.png", 0.18f,
                VisualNodeStyle.Create(modulate: new Color(1.2f, 1.0f, 0.9f)))
            .Frame("res://my_mod/images/character/cast_03.png", 0.15f)
            .Loop(false))
        .Single("hit", "res://my_mod/images/character/hit.png", durationSeconds: 0.3f)
        .Single("die", "res://my_mod/images/character/die.png")
        .Build(),
};
```

::: info Cue 查找优先级与大小写
`VisualCueSetBuilder`（以及入口 `ModVisualCues.CueSet()`）对 Cue 键名不区分大小写。如果手动构造 `VisualCueSet` 且同一键同时存在帧序列和静态贴图，`FrameSequenceByCue` 优先于 `TexturePathByCue`。
:::

## 程序化商店与休息处形象

不想为商店地毯和休息处篝火单独维护 `.tscn` 场景时，可以直接通过 `ModCharacterWorldSceneVisuals.Procedural()` 配置 `CharacterAssetProfile.WorldProceduralVisuals`：

```csharp
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Characters.Visuals.Definition;

public override CharacterAssetProfile AssetProfile => new()
{
    WorldProceduralVisuals = ModCharacterWorldSceneVisuals.Procedural()
        .Merchant(cues => cues
            .Single("relaxed_loop", "res://my_mod/images/character/merchant_idle.png"))
        .RestSite(cues => cues
            // 按原版章节对应的休息处 Spine 循环名分别配置
            .Single("overgrowth_loop", "res://my_mod/images/character/rest_overgrowth.png")
            .Single("hive_loop", "res://my_mod/images/character/rest_hive.png")
            .Single("glory_loop", "res://my_mod/images/character/rest_glory.png")
            // 作为自定义章节或未知循环名的回退姿势
            .Single("relaxed_loop", "res://my_mod/images/character/rest_default.png"))
        .Build(),
};
```

## 动画状态机

需要标准战斗 / 世界状态图（`Idle`、`Dead`、`Hit`、`Attack`、`Cast`、`Relaxed`）时，优先使用 `ModAnimStateMachines` 快捷工厂；需要条件守卫分支、自定义触发器或多阶段循环时，使用流式的 `ModAnimStateMachineBuilder`。

#### 非 Spine / Cue 战斗状态机

```csharp
using Godot;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

protected override ModAnimStateMachine? SetupCustomCombatAnimationStateMachine(
    Node visualsRoot,
    CharacterModel character)
{
    return ModAnimStateMachines.StandardCue(
        visualsRoot,
        character,
        idleName: "idle",
        deadName: "die",
        hitName: "hit",
        attackName: "attack",
        castName: "cast",
        relaxedName: "relaxed");
}
```

#### Spine 动画器

```csharp
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

protected override CreatureAnimator? SetupCustomCreatureAnimator(MegaSprite controller)
{
    return ModAnimStateMachines.Standard(
        controller,
        idleName: "idle_loop",
        deadName: "die",
        hitName: "hit",
        attackName: "attack",
        castName: "cast",
        relaxedName: "relaxed_loop");
}
```

#### 自定义状态图构建器

```csharp
using Godot;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

protected override ModAnimStateMachine? SetupCustomCombatAnimationStateMachine(
    Node visualsRoot,
    MonsterModel monster)
{
    return ModAnimStateMachineBuilder.Create()
        .AddState("idle", loop: true).AsInitial().Done()
        .AddState("enraged_idle", loop: true).Done()
        .AddState("slam", loop: false).WithNext("enraged_idle").Done()
        .AddState("die", loop: false).Done() // 不设置 WithNext：终止状态停留在死亡姿势
        .AddBranch("idle", "Enrage", "enraged_idle")
        .AddAnyState("Attack", "slam")
        .AddAnyState("Dead", "die")
        .BuildForVisualsRoot(visualsRoot);
}
```

若世界场景由 `WorldProceduralVisuals` 驱动，可在 `SetupCustomMerchantAnimationStateMachine(...)` 中返回 `ModAnimStateMachines.StandardMerchantCue(...)`，在 `SetupCustomRestSiteAnimationStateMachine(...)` 中返回 `ModAnimStateMachines.StandardRestSiteCue(...)`。另外，`SetupCustomRestSiteAnimationStateMachine` 在未单独覆写时会默认委托给 `SetupCustomMerchantAnimationStateMachine`。

## 后端自动发现与运行时形态切换

调用 `ModAnimStateMachineBuilder.BuildForVisualsRoot(...)` 或 `CompositeBackendFactory.Build(visualsRoot, character, cueSet)` 时，RitsuLib 会按固定优先级扫描 `visualsRoot` 下的可用动画后端：

1. `CueAnimationBackend`（`VisualCueSet` + `%Visuals` / `Visuals` 主 `Sprite2D`）
2. `SpineAnimationBackend`（启用 `HasSpineAnimation` 的 `NCreatureVisuals`）
3. `AnimationTreeStateMachineBackend`（根节点为 `AnimationNodeStateMachine` 的 `AnimationTree`）
4. `GodotAnimationPlayerBackend`（`AnimationPlayer`）
5. `AnimatedSprite2DBackend`（`AnimatedSprite2D`）

如果同一个根节点下检测到多个后端，`CompositeBackendFactory` 会自动组装为 `CompositeAnimationBackend`，将每个动画 ID 路由给第一个支持该动画（`HasAnimation(id) == true`）的子后端。

### 单根节点多形态切换（`FormSwitchingAnimationBackend`）

如果角色或 Boss 需要在战斗中切换形态，又不希望销毁重建 `NCreatureVisuals` 节点，可用 `FormSwitchingAnimationBackend` 在同一视觉根节点下复用多个子后端：

```csharp
using Godot;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine.Backends;

var formBackend = new FormSwitchingAnimationBackend(
    backendsByForm: new Dictionary<string, IAnimationBackend>
    {
        ["human"] = new AnimatedSprite2DBackend(humanSprite),
        ["phoenix"] = new AnimatedSprite2DBackend(phoenixSprite),
    },
    initialFormId: "human",
    ownerNode: visualsRoot);

var machine = ModAnimStateMachineBuilder.Create()
    .AddState("idle", loop: true).AsInitial().Done()
    .AddState("attack", loop: false).WithNext("idle").Done()
    .AddAnyState("Idle", "idle")
    .AddAnyState("Attack", "attack")
    .Build(formBackend);

// 战斗中切换形态，并在新形态支持当前逻辑动画时自动重播
formBackend.SwitchForm("phoenix", replayCurrent: true);
```

## 触发器规范化与发布前验证

战斗与世界房间在把动画请求交给状态机前，会先将原版动画名称规范化为统一的 Trigger：

| 传入的世界 / 战斗动画名 | 规范化后的状态机 Trigger | 默认尝试的 Cue 别名顺序 |
| :--- | :--- | :--- |
| `idle` | `Idle` | `idle`、`Idle`、`relaxed_loop` |
| `relaxed`、`relaxed_loop`、`overgrowth_loop`、`hive_loop`、`glory_loop` | `Relaxed` | 优先精确匹配章节循环名，随后回退至 `relaxed`、`Relaxed`、`relaxed_loop`、`idle`、`Idle` |
| `die`、`death`、`dead` | `Dead` | `die`、`death`、`dead`、`Dead` |
| `hurt`、`hit` | `Hit` | `hurt`、`hit`、`Hit` |
| `attack` | `Attack` | `attack`、`Attack` |
| `cast` | `Cast` | `cast`、`Cast` |
| `revive` | `Revive` | `revive`、`Revive` |
| `stun` | `Stun` | `stun`、`Stun` |

::: warning 动画发布前验收清单
- 每个非 Spine 生物都必须至少提供一个可见的回退姿势（`idle`）。
- `Dead` 等终止状态不要设置 `NextState`，避免死亡动画播完后弹回 `idle`。
- 如果角色或怪物存在复活流程，请确保状态图声明了回到 `idle` 的 `Revive` 分支。
- 在战斗、商店和休息处中分别验证 `idle`、`attack`、`cast`、`hit`、`die` 与 `relaxed`，并务必同时测试正常进入与读档恢复路径。
:::
