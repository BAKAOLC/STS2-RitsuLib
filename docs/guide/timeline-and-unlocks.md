---
title: Timeline & Unlocks
description: Define custom stories and epochs, place timeline slots automatically without coordinate collisions, gate cards and relics, and attach post-run or combat unlock triggers.
---

# Timeline & Unlocks

Slay the Spire 2 models progression through **Stories** (columns on the Timeline screen) and **Epochs** (individual unlockable nodes). RitsuLib registers custom stories and epochs safely into the game's timeline dictionaries, resolves conflict-free timeline coordinates automatically, and provides declarative unlock rules.

## Stories & Epochs

Use `ModStoryTemplate` and `ModEpochTemplate` (`STS2RitsuLib.Timeline.Scaffolding`) as your base classes. Localization text—titles, descriptions, unlock text, and story headings—lives in `epochs.json`.

#### CLR Attributes

```csharp
using MegaCrit.Sts2.Core.Timeline;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Timeline.Scaffolding;

[RegisterStory]
public sealed class MyStory : ModStoryTemplate
{
    protected override string StoryKey => "my_mod_story";
}

[RegisterEpoch]
[RegisterStoryEpoch(typeof(MyStory))]
[AutoTimelineSlotAfterColumn(EpochEra.Act1)]
public sealed class MyFirstEpoch : ModEpochTemplate
{
    public override string Id => "MY_MOD_FIRST_LESSON";
}
```

#### Content Pack

```csharp
using MegaCrit.Sts2.Core.Timeline;
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Story<MyStory>()
    .Epoch<MyFirstEpoch>()
    .StoryEpoch<MyStory, MyFirstEpoch>()
    .ModEpochAutoTimelineSlotAfterColumn<MyFirstEpoch>(EpochEra.Act1)
    .Apply();
```

### Specialized Unlock Epoch Templates

Instead of manually writing `UnlockText` and `QueueUnlocks()`, inherit from RitsuLib's unlock epoch templates:

| Template | Best Fit |
| --- | --- |
| `CardUnlockEpochTemplate` | Declares unlocked card types in `CardTypes`; bind requirements via `.BindCardUnlockEpoch<TEpoch>()`. |
| `RelicUnlockEpochTemplate` | Declares unlocked relic types on the subclass; bind requirements via `.BindRelicUnlockEpoch<TEpoch>()`. |
| `PotionUnlockEpochTemplate` | Unlocks a set of potions declared by CLR type. |
| `CharacterUnlockEpochTemplate` | Represents a playable character's unlock epoch. |
| `PackDeclaredCardUnlockEpochTemplate` / `PackDeclaredRelicUnlockEpochTemplate` | Reads gated cards or relics directly from content-pack registrations (`.EpochCards<TEpoch>(...)`, `.EpochRelics<TEpoch>(...)`, or `.TimelineColumn<TStory>(...)`) so unlock presentation and gating share one declaration. |

::: warning Three-Item Minimum for Vanilla Unlock Text
Vanilla STS2's built-in card, relic, and potion unlock-text formatters read the first **three** items. `ModEpochTemplate.RequireUnlockPresentationItems(...)` validates this invariant at runtime—make sure card/relic unlock epochs declare at least three items unless you override `UnlockText` and `QueueUnlocks()` yourself.
:::

### Automatic Timeline Slot Placement & Era Icons

`ModEpochTemplate` delegates `Era` and `EraPosition` to RitsuLib's layout registry so multiple mods never overwrite the same timeline cell:

- **Relative to an era column**: `[AutoTimelineSlot(era)]`, `[AutoTimelineSlotBeforeColumn(era)]`, `[AutoTimelineSlotAfterColumn(era)]`, `[AutoTimelineSlotInColumn(era)]` (and matching `.ModEpochAutoTimelineSlot*` builder methods).
- **Relative to another epoch**: `[AutoTimelineSlotBeforeEpochColumn(typeof(TRef))]`, `[AutoTimelineSlotAfterEpochColumn(typeof(TRef))]`, `[AutoTimelineSlotInEpochColumn(typeof(TRef))]`.
- **Fluent column declaration**: `.TimelineColumn<MyStory>(col => ...)` groups ordered epochs, slots, and gated content for a story in one readable block.
- **Era axis icons**: Use `ModTimelineEraIconRegistry.Configure(era, enabled: true, texturePath: "res://...")` to customize or toggle era icons along the timeline axis.

## Gating Content Behind Epochs

Attach epoch requirements so cards, relics, potions, or other models remain locked until their epoch is obtained or revealed:

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Card<MyCardPool, MyRareCard>()
    .Epoch<MyFirstEpoch>()
    .RequireEpoch<MyRareCard, MyFirstEpoch>()
    .Apply();
```

| Pattern | Builder / Attribute |
| --- | --- |
| **Single model** | `.RequireEpoch<TModel, TEpoch>()` or `[RequireEpoch(typeof(TEpoch))]` |
| **Entire pool** | `.RequireAllCardsInPool<TEpoch, TPool>()`, `.RequireAllRelicsInPool<TEpoch, TPool>()`, `.RequireAllPotionsInPool<TEpoch, TPool>()`, or `[RequireAllCardsInPool(typeof(TPool))]` |
| **Template-declared items** | `.BindCardUnlockEpoch<TEpoch>()` / `.BindRelicUnlockEpoch<TEpoch>()` |
| **Pack-declared unlock sets** | `.EpochCards<TEpoch>(...)`, `.EpochCardsFromPool<TEpoch, TPool>()`, `.EpochRelics<TEpoch>(...)`, `.EpochRelicsFromPool<TEpoch, TPool>()`, `.EpochPotions<TEpoch>(...)` (or `[RegisterEpochCards]` / `[RegisterEpochRelicsFromPool]`) |

::: tip Supporting an Optional 'Unlock Everything' Setting
If your mod settings offer a toggle to bypass progression gates for players who prefer immediate access, call `ModUnlockRegistry.SetEpochRequirementsIgnoredForMod("MyMod", ignored)` at runtime. Ascension reveal rules for that mod's characters respect the same toggle automatically.
:::

## Unlock Triggers

Pair each epoch with the player action that grants it. Keeping unlock rules next to the content they gate makes release review dramatically easier:

| Builder Method | Matching Attribute | Trigger Condition |
| --- | --- | --- |
| `.UnlockEpochAfterRunAs<TCharacter, TEpoch>()` | `[UnlockEpochAfterRunAs(typeof(TEpoch))]` | Any non-abandoned run completed as `TCharacter`. |
| `.UnlockEpochAfterWinAs<TCharacter, TEpoch>()` | `[UnlockEpochAfterWinAs(typeof(TEpoch))]` | Victory as `TCharacter`. |
| `.UnlockEpochAfterAscensionWin<TCharacter, TEpoch>(level)` | `[UnlockEpochAfterAscensionWin(typeof(TEpoch), level)]` | Victory as `TCharacter` at or above `level`. |
| `.UnlockEpochAfterRunCount<TEpoch>(count, requireVictory)` | — | Account-level run or victory count threshold. |
| `.UnlockEpochAfterEliteVictories<TCharacter, TEpoch>(count)` | `[UnlockEpochAfterEliteVictories(typeof(TEpoch), count)]` | Counted elite victories as `TCharacter` (default `15`). |
| `.UnlockEpochAfterBossVictories<TCharacter, TEpoch>(count)` | `[UnlockEpochAfterBossVictories(typeof(TEpoch), count)]` | Counted boss victories as `TCharacter` (default `15`). |
| `.UnlockEpochAfterAscensionOneWin<TCharacter, TEpoch>()` | `[UnlockEpochAfterAscensionOneWin(typeof(TEpoch))]` | Ascension 1 victory path as `TCharacter`. |
| `.RevealAscensionAfterEpoch<TCharacter, TEpoch>()` | `[RevealAscensionAfterEpoch(typeof(TEpoch))]` | Reveals Ascension selection UI for `TCharacter` once `TEpoch` is revealed. |

## Character Unlocks

To unlock a custom character after completing a run as a prerequisite character, wire `UnlockCharacterAfterRunAs`:

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Character<MyCharacter>()
    .Epoch<MyCharacterEpoch>()
    .UnlockCharacterAfterRunAs<MyPreviousCharacter, MyCharacterEpoch>()
    .Apply();
```

Make sure `MyCharacter.RequiresEpochAndTimeline` and `MyCharacter.UnlocksAfterRunAsType` match the registered character-unlock epoch and story entries.
