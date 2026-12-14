---
title: Characters & Unlock Scaffolding
description: Scaffold playable characters with ModCharacterTemplate, configure additive starter decks and relics, control vanilla UI visibility, and wire character progression unlocks.
---

# Characters & Unlock Scaffolding

`ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>` wires a custom character to its typed pools, structured `CharacterAssetProfile`, additive starter lists, compendium placement, and timeline unlock policies—eliminating boilerplate while staying compatible with vanilla UI and cross-mod additions.

## Character Template & Starter Content

Inherit from `ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>` when your character owns dedicated card, relic, and potion pools. Missing asset fields automatically fall back through `PlaceholderCharacterId` (a vanilla character ID).

```csharp
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Characters;

[RegisterCharacter]
public sealed class MyCharacter
    : ModCharacterTemplate<MyCardPool, MyRelicPool, MyPotionPool>
{
    public override CharacterAssetProfile AssetProfile => new()
    {
        Ui = new()
        {
            CharacterSelectIconPath = "res://MyMod/images/character/select_icon.png",
        },
    };

    public override bool RequiresEpochAndTimeline => true;
}
```

Put character titles, descriptions, and pronouns in your localization `characters.json` table rather than hardcoding display strings in C#.

### Additive Starter Registration

Register starter cards, relics, and potions additively so your own modules or third-party add-ons can contribute starter items cleanly without subclass overrides:

#### CLR Attributes

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

[RegisterCard(typeof(MyCardPool))]
[RegisterCharacterStarterCard(typeof(MyCharacter), 4, Order = 10)]
public sealed class MyStrike
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
}

[RegisterCard(typeof(MyCardPool))]
[RegisterCharacterStarterCard(typeof(MyCharacter), 4, Order = 20)]
public sealed class MyDefend
    : ModCardTemplate(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
}

[RegisterRelic(typeof(MyRelicPool))]
[RegisterCharacterStarterRelic(typeof(MyCharacter), Order = 0)]
public sealed class MyStarterRelic : ModRelicTemplate
{
}
```

#### Content Pack

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Character<MyCharacter>(c => c
        .AddStartingRelic<MyStarterRelic>(1, order: 0)
        .AddStartingCard<MyStrike>(4, order: 10)
        .AddStartingCard<MyDefend>(4, order: 20))
    .Card<MyCardPool, MyStrike>()
    .Card<MyCardPool, MyDefend>()
    .Relic<MyRelicPool, MyStarterRelic>()
    .Apply();
```

- **`Order`**: Lower values appear earlier in the resolved starter list; ties preserve registration order.
- **`count`**: Inserts multiple copies at the same ordered position (ideal for four Strikes or four Defends). The same `count` and `order` rules apply to starter cards, relics, and potions.

::: warning Avoid Legacy Obsolete Starter Overrides
Do not override legacy `[Obsolete]` properties (`StartingDeckTypes`, `StartingDeckEntries`, `StartingRelicTypes`, or `StartingPotionTypes`) in new mods. Always use additive starter registration (`[RegisterCharacterStarter*]` or `.Character<T>(c => c.AddStarting*(...))`).
:::

## Visibility, Compendium & Vanilla Progression

Override these policy members on `ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>` when a character needs non-default behavior in vanilla screens:

| Property | Purpose |
| --- | --- |
| `RequiresEpochAndTimeline` | Set `false` for characters that do not participate in vanilla `*_EPOCH` / timeline progression assumptions. Keep `true` for standard playable characters and register story/epoch entries. |
| `UnlocksAfterRunAsType` | Optional prerequisite `CharacterModel` type used by vanilla unlock text and character-unlock epochs. |
| `HideFromVanillaCharacterSelect` | Exclude the character from the standard character-select strip. |
| `AllowInVanillaRandomCharacterSelect` | Control whether random character selection can roll this character. |
| `HideInCardLibraryCompendium` | Hide this character's card-pool filter tab in the Card Library compendium. |
| `CardLibraryCompendiumPlacementRules` | Supply `CardLibraryCompendiumPlacementRule` entries to position your pool tab relative to vanilla or other mod pools. |

### Vanilla Relic & Event Bridges

If your character participates in vanilla character-specific relic or event systems, RitsuLib provides direct declarative bridges (usable via attributes, `ModContentPackBuilder`, or `RitsuLibFramework`):

- **Archaic Tooth transcendence**: `[RegisterArchaicToothTranscendence(typeof(MyAncientCard))]` or `.ArchaicToothTranscendence<MyStarterCard, MyAncientCard>()`
- **Touch of Orobas refinement**: `[RegisterTouchOfOrobasRefinement(typeof(MyUpgradedRelic))]` or `.TouchOfOrobasRefinement<MyStarterRelic, MyUpgradedRelic>()`
- **Dusty Tome candidates**: `[RegisterDustyTomeCard(typeof(MyCharacter))]` or `.DustyTomeCard<MyCharacter, MyAncientCard>()`

## Unlock Rules Quickstart

Represent character progression gates as `ModEpochTemplate` subclasses and attach unlock rules via attributes or your content pack:

```csharp
using STS2RitsuLib.Timeline.Scaffolding;

public sealed class MyFirstEpoch : ModEpochTemplate
{
    public override string Id => "MY_MOD_FIRST_EPOCH";
}
```

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Epoch<MyFirstEpoch>()
    .RequireEpoch<MyRareCard, MyFirstEpoch>()
    .UnlockEpochAfterWinAs<MyCharacter, MyFirstEpoch>()
    .Apply();
```

| Helper Method | Unlock Trigger |
| --- | --- |
| `.RequireEpoch<TModel, TEpoch>()` | Keep a model locked until the epoch is obtained or revealed. |
| `.UnlockEpochAfterRunAs<TCharacter, TEpoch>()` | Grant after completing any non-abandoned run as that character. |
| `.UnlockEpochAfterWinAs<TCharacter, TEpoch>()` | Grant after winning a run as that character. |
| `.UnlockEpochAfterAscensionWin<TCharacter, TEpoch>(level)` | Grant after winning at or above the specified Ascension level. |
| `.UnlockEpochAfterRunCount<TEpoch>(count, requireVictory)` | Grant after reaching a global run/victory count. |
| `.UnlockEpochAfterEliteVictories<TCharacter, TEpoch>(count)` | Grant after defeating the required number of elites as that character. |
| `.UnlockEpochAfterBossVictories<TCharacter, TEpoch>(count)` | Grant after defeating the required number of bosses as that character. |
| `.UnlockCharacterAfterRunAs<TCharacter, TEpoch>()` | Grant a character-unlock epoch through the post-run character unlock check. |

::: tip Align RequiresEpochAndTimeline With Your Rules
When `RequiresEpochAndTimeline` is `true`, make sure your character has matching story, epoch, and unlock registrations. RitsuLib logs timeline diagnostics if a character expects epochs that were never registered.
:::
