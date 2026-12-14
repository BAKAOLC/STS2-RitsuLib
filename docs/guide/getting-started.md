---
title: "Getting Started"
description: "Set up a Slay the Spire 2 mod project with RitsuLib, aligned artifact naming, Sts2ApiCompat references, and a minimal [ModInitializer] entry."
---

# Getting Started

This guide walks through creating a clean Slay the Spire 2 mod backed by RitsuLib—from project setup and manifest naming to your first registered card.

## Prerequisites

| Requirement | Details |
| --- | --- |
| **.NET SDK** | `.NET 9.0` (`net9.0`), C# with `<Nullable>enable</Nullable>` recommended. |
| **Slay the Spire 2** | Installed locally so MSBuild can reference `sts2.dll`, `0Harmony.dll`, and `SmartFormat.dll` from the game's data folder. |
| **RitsuLib Runtime** | Installed in `<Sts2Dir>/mods/STS2-RitsuLib/` (or subscribed via Steam Workshop) when running the game. |
| **Godot / MegaDot (optional)** | Required only if your mod ships `.tscn` scenes or assets inside a `.pck` (`"has_pck": true`). |

## Project Layout & Artifact Naming

New mods should name their manifest file after the manifest `id` so every build output shares one base name: `<modid>.dll`, `<modid>.json`, and (when applicable) `<modid>.pck`.

<FileTree :lines='["- mods/","  - MyMod/","    - **MyMod.dll** # Compiled mod assembly (AssemblyName = mod id)","    - **MyMod.json** # Mod manifest (filename matches manifest \"id\")","    - **MyMod.pck** # Optional Godot resource pack (when has_pck is true)"]' />

### Mod Manifest (`<modid>.json`)

Declare RitsuLib as a runtime dependency using its manifest ID `STS2-RitsuLib`:

```json [MyMod.json]
{
  "id": "MyMod",
  "name": "My Spire Mod",
  "author": "YourName",
  "version": "0.1.0",
  "description": "A Slay the Spire 2 mod built with RitsuLib.",
  "has_dll": true,
  "has_pck": false,
  "affects_gameplay": true,
  "dependencies": [
    { "id": "STS2-RitsuLib" }
  ]
}
```

## Referencing RitsuLib & `Sts2ApiCompat`

RitsuLib tracks Slay the Spire 2 versions using **ABI compatibility baselines** (`Sts2ApiCompat`) rather than shipping a separate package for every minor game patch. Newer ABI-compatible game releases automatically run on the highest compatible baseline `<= host`.

<CompatTable lang="en" :show-package="true" />

Choose one of the following `.csproj` reference configurations:

::: code-group

```xml [MyMod.csproj (NuGet)]
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <AssemblyName>MyMod</AssemblyName>
    <RootNamespace>MySpireMod</RootNamespace>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <ItemGroup>
    <!-- Uses the latest default ABI baseline from the table above. -->
    <!-- Without Central Package Management, add Version="..." for the release you want. -->
    <PackageReference Include="STS2.RitsuLib" />
  </ItemGroup>

  <ItemGroup>
    <Reference Include="sts2" HintPath="$(Sts2DataDir)\sts2.dll" Private="False" />
    <Reference Include="0Harmony" HintPath="$(Sts2DataDir)\0Harmony.dll" Private="False" />
  </ItemGroup>
</Project>
```

```xml [MyMod.csproj (RitsuLib.References.props)]
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <AssemblyName>MyMod</AssemblyName>
    <RootNamespace>MySpireMod</RootNamespace>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <RitsuLibReferenceTarget><baseline></RitsuLibReferenceTarget>
  </PropertyGroup>

  <Import Project="$(Sts2Dir)\mods\STS2-RitsuLib\RitsuLib.References.props" />

  <ItemGroup>
    <Reference Include="sts2" HintPath="$(Sts2DataDir)\sts2.dll" Private="False" />
    <Reference Include="0Harmony" HintPath="$(Sts2DataDir)\0Harmony.dll" Private="False" />
  </ItemGroup>
</Project>
```

:::

When importing `RitsuLib.References.props` from a local multi-version runtime folder, replace `<baseline>` with a `Sts2ApiCompat` value from the table above. It wires all five RitsuLib assemblies with `Private="False"` automatically.

::: warning Always set Private=False on host and RitsuLib references
Never copy `sts2.dll`, `0Harmony.dll`, or any `STS2-RitsuLib*.dll` into your own mod's deployment directory. Duplicate copies break runtime type identity and loader isolation.
:::

## Minimal `[ModInitializer]` Entry Point

Slay the Spire 2 discovers your mod entry point via `[ModInitializer(nameof(Initialize))]`. Register your assembly with `ModTypeDiscoveryHub` so RitsuLib can scan declarative registration attributes before `ModelDb.Init` freezes registrations.

```csharp
using System.Reflection;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib;
using STS2RitsuLib.Interop;
using STS2RitsuLib.Patching.Core;

namespace MySpireMod;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public const string ModId = "MyMod";

    public static Logger Logger { get; private set; } = null!;

    public static bool IsDisabled { get; private set; }

    public static void Initialize()
    {
        var assembly = Assembly.GetExecutingAssembly();

        Logger = RitsuLibFramework.CreateLogger(ModId);
        ModTypeDiscoveryHub.RegisterModAssembly(ModId, assembly);

        // Call only when your mod contains C# scripts attached to .tscn scenes:
        // RitsuLibFramework.EnsureGodotScriptsRegistered(assembly, Logger);

        var patcher = RitsuLibFramework.CreatePatcher(ModId, "main");
        patcher.RegisterPatches<MyModPatches>();
        RitsuLibFramework.ApplyRequiredPatcher(patcher, () => IsDisabled = true);
    }
}
```

1. **`RitsuLibFramework.CreateLogger(ModId)`** creates a game `Logger` tagged with your mod ID.
2. **`ModTypeDiscoveryHub.RegisterModAssembly(ModId, assembly)`** enables CLR attribute auto-registration (such as `[RegisterCard]` and `[RegisterRelic]`) and attaches ownership metadata to your models.
3. **`EnsureGodotScriptsRegistered(assembly, Logger)`** is optional—only call it if you attach C# `Node` scripts to `.tscn` scenes in a `.pck`.
4. **`CreatePatcher` + `ApplyRequiredPatcher`** is optional—omit it if your mod does not need custom Harmony patches.

## Register Your First Content

RitsuLib supports two clean ways to register content: **attribute-based auto-registration** right on the model class, or a fluent **content pack** in `Initialize()`.

#### Declarative Attributes (Recommended)

```csharp
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace MySpireMod.Cards;

[RegisterSharedCardPool]
public sealed class MyCardPool : TypeListCardPoolModel
{
    public override string Title => "My Cards";
    public override string EnergyColorName => "orange";
    public override string CardFrameMaterialPath => "card_frame_orange";
    public override Color DeckEntryCardColor => new("d58b2f");
    public override bool IsColorless => false;
}

[RegisterCard(typeof(MyCardPool))]
public sealed class MeasuredStrike()
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
```

#### Fluent Content Pack

Use `CreateContentPack(ModId)` when you prefer keeping batch registrations in one central place:

```csharp
RitsuLibFramework.CreateContentPack(ModId)
    .SharedCardPool<MyCardPool>()
    .Card<MyCardPool, MeasuredStrike>()
    .Apply();
```

Add display text in your card localization table using RitsuLib's normalized public entry stem (`<MODID>_<CATEGORY>_<TYPENAME>`):

```json
{
  "MY_MOD_CARD_MEASURED_STRIKE.title": "Measured Strike",
  "MY_MOD_CARD_MEASURED_STRIKE.description": "Deal {Damage:diff()} damage."
}
```

::: warning Common First-Mod Pitfalls
- **Calling registration APIs too late:** All model, keyword, tag, pile, timeline, and unlock registrations freeze right before `ModelDb.Init`. Register during `[ModInitializer]` (or queue a deferred content pack).
- **Forgetting `RegisterModAssembly`:** Declarative `[Register*]` attributes will not be discovered unless your assembly is registered with `ModTypeDiscoveryHub`.
- **ALL-CAPS CLR class names:** Use readable PascalCase (`MeasuredStrike`, not `MEASUREDSTRIKE`) so vanilla name-splitting paths do not turn identifiers into mangled stems.
:::
