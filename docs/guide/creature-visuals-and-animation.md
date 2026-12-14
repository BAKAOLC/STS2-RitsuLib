---
title: "Creature Visuals & Animation"
description: "Author Spine and non-Spine characters and monsters with VisualCueSet, procedural world visuals, ModAnimStateMachine, and multi-form animation backends."
---

# Creature Visuals & Animation

RitsuLib provides a layered visual pipeline for both player characters (`ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>`) and monsters (`ModMonsterTemplate`). Start from the lightest hook that fits your artwork and step up to factories or custom state machines only when static assets cannot express the behavior.

## Pick the Smallest Visual Hook

| Goal | Recommended Hook |
| :--- | :--- |
| Swap a packaged `.tscn` scene or single `.png` sprite | `CharacterAssetProfile.Scenes.VisualsPath` or `MonsterAssetProfile.VisualsScenePath` |
| Animate non-Spine stills, timed poses, or frame sequences | `VisualCueSet` on `CharacterAssetProfile.VisualCues` |
| Drive merchant & rest-site visuals without dedicated `.tscn` scenes | `CharacterAssetProfile.WorldProceduralVisuals` (`ModCharacterWorldSceneVisuals.Procedural()`) |
| Construct a custom `NCreatureVisuals` node tree in code | Override `TryCreateCreatureVisuals()` (`IModCreatureVisualsFactory`) |
| Replace the Spine `CreatureAnimator` | Override `SetupCustomCreatureAnimator(MegaSprite)` (`IModCreatureAnimatorFactory`) |
| Drive a custom combat animation graph (Spine or non-Spine) | Override `SetupCustomCombatAnimationStateMachine(...)` (`IModCreatureCombatAnimationStateMachineFactory`) |
| Drive custom merchant / rest-site state machines | Override `SetupCustomMerchantAnimationStateMachine(...)` / `SetupCustomRestSiteAnimationStateMachine(...)` |

Returning `null` from any factory or state-machine setup method cleanly defers to the default Spine animator or cue playback path.

## Visual Cues & Frame Sequences

`VisualCueSet` lets non-Spine characters map logical animation cues (`idle`, `attack`, `cast`, `hit`, `die`, `relaxed`) to static textures, timed one-shot poses, or multi-frame sequences—with optional per-cue or per-frame `VisualNodeStyle` transforms (offset, scale, rotation, flip, modulate).

```csharp
using Godot;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Visuals;
using STS2RitsuLib.Scaffolding.Visuals.Definition;

public override CharacterAssetProfile AssetProfile => new()
{
    Scenes = new(VisualsPath: "res://my_mod/images/character/idle.png"),
    VisualCues = ModVisualCues.CueSet()
        // Persistent still pose
        .Single("idle", "res://my_mod/images/character/idle.png")
        // Timed still: completes after 0.45s so state machines return to idle
        .Single("attack", "res://my_mod/images/character/attack.png", durationSeconds: 0.45f)
        // Multi-frame sequence with per-frame style overrides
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

::: info Cue Precedence & Case Sensitivity
`VisualCueSetBuilder` (and `ModVisualCues.CueSet()`) looks up cue keys case-insensitively. If both a frame sequence and a static texture exist for the same key on a manually constructed `VisualCueSet`, `FrameSequenceByCue` takes precedence over `TexturePathByCue`.
:::

## Procedural Merchant & Rest-Site Visuals

If you do not want to author separate `.tscn` scenes for the merchant rug and rest-site campfire, supply `CharacterAssetProfile.WorldProceduralVisuals` using `ModCharacterWorldSceneVisuals.Procedural()`:

```csharp
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Characters.Visuals.Definition;

public override CharacterAssetProfile AssetProfile => new()
{
    WorldProceduralVisuals = ModCharacterWorldSceneVisuals.Procedural()
        .Merchant(cues => cues
            .Single("relaxed_loop", "res://my_mod/images/character/merchant_idle.png"))
        .RestSite(cues => cues
            // Match base-game act-specific rest-site Spine loop names when desired
            .Single("overgrowth_loop", "res://my_mod/images/character/rest_overgrowth.png")
            .Single("hive_loop", "res://my_mod/images/character/rest_hive.png")
            .Single("glory_loop", "res://my_mod/images/character/rest_glory.png")
            // Fallback cue for modded acts or unrecognized loop names
            .Single("relaxed_loop", "res://my_mod/images/character/rest_default.png"))
        .Build(),
};
```

## Animation State Machines

Use `ModAnimStateMachines` for the standard combat/world trigger graph (`Idle`, `Dead`, `Hit`, `Attack`, `Cast`, `Relaxed`), or `ModAnimStateMachineBuilder` when you need conditional branches, custom triggers, or stance loops.

#### Non-Spine / Cue Combat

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

#### Spine Animator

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

#### Custom Builder Graph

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
        .AddState("die", loop: false).Done() // No WithNext: terminal state stays on death pose
        .AddBranch("idle", "Enrage", "enraged_idle")
        .AddAnyState("Attack", "slam")
        .AddAnyState("Dead", "die")
        .BuildForVisualsRoot(visualsRoot);
}
```

For world rooms backed by `WorldProceduralVisuals`, return `ModAnimStateMachines.StandardMerchantCue(...)` from `SetupCustomMerchantAnimationStateMachine(...)` and `ModAnimStateMachines.StandardRestSiteCue(...)` from `SetupCustomRestSiteAnimationStateMachine(...)`. Note that `SetupCustomRestSiteAnimationStateMachine` delegates to `SetupCustomMerchantAnimationStateMachine` by default if you only override the merchant hook.

## Backend Auto-Discovery & Multi-Form Creatures

When you call `ModAnimStateMachineBuilder.BuildForVisualsRoot(...)` or `CompositeBackendFactory.Build(visualsRoot, character, cueSet)`, RitsuLib inspects `visualsRoot` and builds backends in strict priority order:

1. `CueAnimationBackend` (`VisualCueSet` + primary `Sprite2D` at `%Visuals` / `Visuals`)
2. `SpineAnimationBackend` (`NCreatureVisuals` with `HasSpineAnimation == true`)
3. `AnimationTreeStateMachineBackend` (`AnimationTree` whose `TreeRoot` is an `AnimationNodeStateMachine`)
4. `GodotAnimationPlayerBackend` (`AnimationPlayer`)
5. `AnimatedSprite2DBackend` (`AnimatedSprite2D`)

If multiple backends exist beneath the same root, `CompositeBackendFactory` wraps them in a `CompositeAnimationBackend` that dispatches each animation ID to the first backend reporting `HasAnimation(id) == true`.

### Runtime Form Switching (`FormSwitchingAnimationBackend`)

For characters or bosses that transform mid-combat beneath a single persistent `NCreatureVisuals` root without destroying and recreating the creature node, multiplex per-form backends through `FormSwitchingAnimationBackend`:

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

// Later during combat: swaps active backend and replays the current animation ID.
formBackend.SwitchForm("phoenix", replayCurrent: true);
```

## Trigger Normalization & Verification

Combat and world-room hooks normalize vanilla animation names to consistent triggers before dispatching to your state machine:

| Incoming World / Combat Name | Normalized State-Machine Trigger | Default Cue Aliases Tried |
| :--- | :--- | :--- |
| `idle` | `Idle` | `idle`, `Idle`, `relaxed_loop` |
| `relaxed`, `relaxed_loop`, `overgrowth_loop`, `hive_loop`, `glory_loop` | `Relaxed` | Exact act loop name first, then `relaxed`, `Relaxed`, `relaxed_loop`, `idle`, `Idle` |
| `die`, `death`, `dead` | `Dead` | `die`, `death`, `dead`, `Dead` |
| `hurt`, `hit` | `Hit` | `hurt`, `hit`, `Hit` |
| `attack` | `Attack` | `attack`, `Attack` |
| `cast` | `Cast` | `cast`, `Cast` |
| `revive` | `Revive` | `revive`, `Revive` |
| `stun` | `Stun` | `stun`, `Stun` |

::: warning Pre-Release Animation Checklist
- Always provide at least one visible fallback pose (`idle`) for every non-Spine creature.
- Leave `NextState` unset on `Dead` so completed death animations do not bounce back to `idle`.
- If your creature can revive (e.g., Lizard Tail / Fairy / custom mechanic), wire a `Revive` branch returning to `idle`.
- Test `idle`, `attack`, `cast`, `hit`, `die`, and `relaxed` across both fresh room entry and save-reload paths.
:::
