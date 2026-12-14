---
title: Custom Events
description: Build normal and Ancient events with RitsuLib templates, generate stable option keys, append choices to existing Ancients, extend Trash Heap pools, and author Ancient dialogue.
---

# Custom Events

RitsuLib provides templates for both standard events and Ancient encounters, plus non-invasive extension registries for appending options to existing Ancients and adding candidates to the vanilla Trash Heap event.

## Event & Ancient Models

Inherit from `ModEventTemplate` for standard map events and `ModAncientEventTemplate` for Ancient encounters:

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

`ModAncientEventTemplate` additionally exposes `AncientPresentationAssetProfile` (map icon and run-history icon overrides) and `IsValidForAct(ActModel)` so shared Ancients can restrict which acts they appear in.

#### CLR Attributes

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

#### Content Pack

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .ActEvent<MyAct, QuietDoorEvent>()
    .SharedEvent<WanderingLanternEvent>()
    .SharedAncient<MirrorAncient>()
    .ActAncient<MyAct, ActAncient>()
    .Apply();
```

## Option Keys & Relic Options

Both `ModEventTemplate` and `ModAncientEventTemplate` generate namespaced option keys (`{Id.Entry}.pages.{pageName}.options.{optionName}`) so localization keys remain collision-free across mods:

```csharp
protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
[
    new EventOption(this, OpenDoorAsync, InitialOptionKey("OPEN")),
    CreateModRelicOption<MyRelic>(
        onChosen: async () => await GoToPage("REWARD_TAKEN")),
];
```

- Use `InitialOptionKey("OPEN")` for options on the `INITIAL` page and `ModOptionKey("SECOND_PAGE", "LEAVE")` for custom pages.
- Use `PageDescription("REWARD_TAKEN")` on `ModEventTemplate` to look up `{Id.Entry}.pages.REWARD_TAKEN.description`.
- On `ModAncientEventTemplate`, calling `CreateModRelicOption<MyRelic>()` (without a custom callback) automatically grants a mutable copy of the relic to `Owner` and finishes the Ancient event by invoking `Done()`.

::: warning Keep Page and Option Names Stable
Page names and option names become part of your localization JSON keys (`events.json` / `ancients.json`). Changing them after release breaks existing translations.
:::

## Appending Options to Existing Ancients

To add choices to a vanilla or third-party Ancient without replacing its class, register a `ModAncientOptionRule` via `.AncientOption<TAncient>(rule)`:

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

- **`Condition`**: Optional predicate checked before building options (`null` always passes).
- **`Priority`**: Higher-priority rules execute earlier; ties preserve registration order.
- **`SkipDuplicateTextKeys`**: Defaults to `true`, skipping any option whose non-empty `EventOption.TextKey` has already been appended.

## Extending the Trash Heap Candidate Pools

After registering a card or relic as `ModelDb` content, opt it into the vanilla Trash Heap event's pools:

#### CLR Attributes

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

#### Content Pack / Direct API

```csharp
// Content pack
RitsuLibFramework.CreateContentPack("MyMod")
    .TrashHeapCard<ScrapBlade>()
    .TrashHeapRelic<RustyGear>()
    .Apply();

// Or direct registration
RitsuLibFramework.RegisterTrashHeapCard<ScrapBlade>("MyMod");
RitsuLibFramework.RegisterTrashHeapRelic<RustyGear>("MyMod");
```

- Registered cards append to the **Grab** candidate pool; registered relics append to the **Dive In** candidate pool.
- Trash Heap selects uniformly from the combined vanilla and registered pools. RitsuLib deduplicates by `ModelId`, but does **not** apply additional rarity or unlock filters.

## Ancient Dialogue

`ModAncientEventTemplate` automatically scans the `ancients` localization table for your Ancient's `talk` keys. Only override `DefineDialogues()` when you need programmatic dialogue that cannot be represented in JSON.

```json
{
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-0.ancient": "You brought a future with you.",
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-1.char": "Then I should spend it carefully."
}
```

To add character-specific dialogue for **The Architect**, place keys under `THE_ARCHITECT.talk.<CHARACTER_ENTRY>.*`. See [Localization, Keywords & Tokens](/guide/localization-and-keywords) for the full dialogue key schema.
