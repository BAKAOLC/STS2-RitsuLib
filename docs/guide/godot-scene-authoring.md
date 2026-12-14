---
title: "Godot Scene Authoring"
description: "Package .tscn scenes cleanly, register C# Godot scripts, use RitsuGodotNodeFactories, and attach custom child nodes at _Ready."
---

# Godot Scene Authoring

Slay the Spire 2 runs on Godot 4 with C#. When your mod ships `.tscn` scenes, custom controls, or shaders inside a `.pck` archive, RitsuLib provides script-bridge registration, asset-profile scene loading, typed node factories, and `_Ready`-time child node attachment so your scenes coexist safely with the base game and other mods.

## Godot Project Baseline & Mod Resource Layout

In Godot 4, the directory containing `project.godot` is the `res://` root when exporting a `.pck` (`godot --headless --path <project-dir> --export-pack <preset> <output.pck>`). Namespace **both** your packaged assets (`MyMod/`) and your C# source code (`MyModCode/`, following the `Alchyr/ModTemplate-StS2` convention) under mod-specific folders so neither assets nor scene-attached C# script paths (`res://MyModCode/...`) collide with vanilla `res://` paths or other mods when multiple `.pck` archives are mounted:

<FileTree title="Godot Project Source Layout (project.godot = res:// root)" :lines='["- MyMod/ # Godot project root (= res://)","  - **project.godot** # Establishes the res:// root baseline","  - **export_presets.cfg** # Godot --export-pack preset (exclude local.props / build outputs)","  - **MyMod.csproj** # C# mod project","  - **MyMod.json** # Mod manifest (has_pck: true)","  - MyModCode/ # Mod-namespaced C# source (isolates res://MyModCode/ script paths)","    - MainFile.cs # [ModInitializer] entry point","    - Cards/","    - Scenes/ # C# scripts attached to .tscn nodes","  - MyMod/ # Mod-namespaced assets (packed into res://MyMod/)","    - mod_image.png # Optional mod icon","    - localization/ # Game LocTable JSON files (eng/, zhs/, ...)","    - scenes/","      - characters/","        - pyromancer_visuals.tscn","      - events/","        - ember_shrine.tscn","      - ui/","        - pyromancer_energy_counter.tscn","    - images/","      - cards/","      - character/","    - materials/","      - card_frame_ember.tres","    - audio/","      - my_mod.bank","      - GUIDs.txt"]' />

When deployed to the game directory, only the compiled DLL, manifest, and exported `.pck` are placed under `<Sts2Dir>/mods/MyMod/`—Godot mounts `MyMod.pck` into the virtual `res://` filesystem at runtime:

<FileTree title="Deployed Runtime Directory (<Sts2Dir>/mods/MyMod/)" :lines='["- mods/","  - MyMod/","    - **MyMod.dll** # Compiled mod assembly","    - **MyMod.json** # Mod manifest (has_pck: true)","    - **MyMod.pck** # Exported Godot pack (mounted as res://MyMod/...)"]' />

## Registering C# Scripts Attached to Scenes

If any `.tscn` scene in your `.pck` attaches a C# `Node` script, register your mod assembly once during mod initialization—before any model, screen, or UI instantiates that scene.

1. Keep every scene-attached C# script class `public` and compiled inside your mod assembly (with `[GlobalClass]` or matching script path in the `.tscn`).
2. Call `RitsuLibFramework.EnsureGodotScriptsRegistered(...)` once from your `[ModInitializer]` entry point.
3. Register all mod content packs and models immediately afterward so scenes referenced by asset profiles are resolvable before gameplay starts.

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
        // Registers C# Godot script types via ScriptManagerBridge (idempotent per assembly).
        RitsuLibFramework.EnsureGodotScriptsRegistered(
            Assembly.GetExecutingAssembly(),
            Logger);

        // Register content packs after script registration completes.
        MyContentPack.Register();
    }
}
```

::: warning Why Missing Registration Fails Silently or Partially
Without `EnsureGodotScriptsRegistered`, Godot can often load the `.tscn` file itself, but fails to resolve the attached C# script type—leaving the instantiated node downgraded to its base Godot class (`Node2D` / `Control`) with none of your C# fields or `_Ready` logic running.
:::

## Loading Scenes: Profiles First, Factories Second

For static content visuals, always declare `.tscn` paths inside the model's `AssetProfile` instead of calling `ResourceLoader.Load<PackedScene>` manually:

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

Switch to protected runtime factory overrides only when the node tree depends on runtime state (such as current ascension, player character, or procedural composition) or when you intentionally build a lightweight node tree in code without authoring a `.tscn`:

| Template / Interface | Factory Method | Returns `null` Behavior |
| :--- | :--- | :--- |
| `ModEventTemplate` / `IModEventLayoutPackedSceneFactory` | `TryCreateLayoutPackedScene()` | Falls back to `AssetProfile.LayoutScenePath` |
| `ModEventTemplate` / `IModEventBackgroundPackedSceneFactory` | `TryCreateBackgroundPackedScene()` | Falls back to `AssetProfile.BackgroundScenePath` |
| `ModEventTemplate` / `IModEventVfxFactory` | `TryCreateEventVfx()` (with `SuppliesCustomEventVfx => true`) | Falls back to `AssetProfile.VfxScenePath` |
| `ModEncounterTemplate` / `IModEncounterCombatSceneFactory` | `TryCreateEncounterCombatScene()` (with `SuppliesEncounterCombatSceneFromFactory => true`) | Falls back to `AssetProfile.EncounterScenePath` |
| `ModEncounterTemplate` | `BuildProgrammaticCombatBackground(ActModel, Rng)` (with `UseProgrammaticCombatBackground => true`) | Falls back to act/disk background layout |
| `ModOrbTemplate` / `IModOrbSpriteFactory` | `TryCreateOrbSprite()` | Falls back to `AssetProfile.VisualsScenePath` |
| `ModCharacterTemplate` / `ModMonsterTemplate` / `IModCreatureVisualsFactory` | `TryCreateCreatureVisuals()` | Falls back to `VisualsPath` / `VisualsScenePath` |

### Packing Runtime Trees & Custom Combat Backgrounds

When an API expects a `PackedScene` (such as `TryCreateLayoutPackedScene()`), build your node tree with `RitsuGodotNodeExtensions.AddUniqueChild(...)` and pack it with `RitsuGodotPackedSceneHelper.PackRootOrNull(root)`. For encounters that want explicit background layers without matching the base game's fixed `res://scenes/backgrounds/<id>/layers` folder layout, use `CombatBackgroundAssetsFactory.Create(...)`:

#### Runtime PackedScene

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

#### Programmatic Combat Background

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

## Scene Structure & `RitsuGodotNodeFactories`

You do not always need to attach STS2 internal C# node scripts directly in the Godot editor. RitsuLib includes explicit scene-conversion factories under `RitsuGodotNodeFactories` that convert standard Godot scenes (or textures) into STS2 runtime nodes while filling missing required slots:

- **`NCreatureVisuals`**: expects `%Visuals` (`Node2D`), optional `%PhobiaModeVisuals`, `Bounds` (`Control`), `%CenterPos` (`Marker2D`), `IntentPos` (`Marker2D`), and optional `%OrbPos` / `%TalkPos`. Missing `Bounds`, `%CenterPos`, `IntentPos`, and `%FormVfx` (STS2 0.110.0+) are synthesized automatically.
- **`NEnergyCounter`**: converts `%Layers`, `%RotationLayers`, `%EnergyVfxBack`, `%EnergyVfxFront`, `Label` (upgrading a plain Godot `Label` to `MegaLabel` with theme overrides), and `%StarAnchor`.
- **Also built-in**: `NMerchantCharacter`, `NRestSiteCharacter`, `NCardTrailVfx`, `Node2D`, and `TextureRect`.

Here is a minimal, plain-Godot creature scene that works directly with RitsuLib's `NCreatureVisuals` conversion:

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

::: info Explicit Conversion Preserves BaseLib Compatibility
`RitsuGodotNodeFactories` does **not** globally patch `PackedScene.Instantiate`. Invoke `RitsuGodotNodeFactories.CreateFromScene<TNode>(scene)`, `CreateFromScenePath<TNode>(path)`, or `CreateFromResource<TNode>(resource, style)` explicitly, or register your own converter via `RitsuGodotNodeFactories.RegisterFactory<TNode>(IRitsuGodotNodeFactory<TNode>)`.
:::

## Attaching Custom Child Nodes at `_Ready`

If you need to mount a custom indicator, HUD badge, or VFX layer onto an existing STS2 node without writing a fragile Harmony `_Ready` patch, register it through `ModNodeAttachmentRegistry`:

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

Key `NodeAttachmentOptions` controls include:
- **`DuplicatePolicy`**: `AllowDuplicateName`, `ReuseExistingByName`, `SkipIfExistingByName`, `ReplaceExistingByName`, or `ThrowIfExistingByName` (requires `Name` for non-default policies).
- **Insertion placement**: choose at most one of `ChildIndex`, `InsertBeforeName`, or `InsertAfterName`, plus an optional `AttachParentSelector` when the child should mount under a nested container.
- **Converted scenes**: use `RegisterReadyChildFromConvertedScene<TParent, TNode>(...)` when the scene root needs `RitsuGodotNodeFactories` conversion before attachment.

## Scene Packaging Checklist

- Verify `has_pck` is `true` in `<modid>.json` and re-export `<modid>.pck` whenever `.tscn`, `.tres`, or imported assets change.
- Use only `res://` paths present in the exported `.pck`; avoid `res://.godot/` internals or editor-only addon resources.
- Keep all script classes attached to `.tscn` nodes `public` and inside assemblies passed to `EnsureGodotScriptsRegistered(...)`.
- Test both fresh launch and save-reload paths for scenes that instantiate inside combat, merchant, or event rooms.
