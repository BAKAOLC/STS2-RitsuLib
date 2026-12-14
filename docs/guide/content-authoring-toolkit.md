---
title: Content Authoring Toolkit
description: Register custom models with CLR attributes or content packs, scaffold models with RitsuLib templates, customize card type plaques, and keep public Entry IDs stable.
---

# Content Authoring Toolkit

RitsuLib gives mod authors a unified authoring surface for Slay the Spire 2 models—cards, relics, potions, characters, powers, orbs, acts, encounters, monsters, events, ancients, modifiers, and progression metadata—without hand-writing fragile `ModelDb` patches.

## Choose a Registration Style

RitsuLib provides two first-class registration workflows. Treat them as peers and pick one source of truth per content family:

| Style | Best Fit |
| --- | --- |
| **CLR Attributes** | Concrete model classes owned by your mod where registration metadata belongs directly next to the class definition. |
| **Content Pack (`ModContentPackBuilder`)** | Generated content, conditional setup, placeholders, or a single reviewable initializer listing your mod's registrations in order. |

Attribute registration requires registering your mod assembly once during initialization:

```csharp
using System.Reflection;
using STS2RitsuLib.Interop;

ModTypeDiscoveryHub.RegisterModAssembly("MyMod", Assembly.GetExecutingAssembly());
```

On STS2 versions that expose game-side assembly association, calling `RegisterModAssembly` also links the assembly to your mod manifest for the game's built-in content classification.

::: tip Helper Assemblies and Cross-Assembly Ownership
If an annotated model lives in a shared helper assembly that STS2 does not automatically map to your manifest ID, annotate the class with `[RitsuLibOwnedBy("MyMod")]` or register that assembly explicitly via `ModTypeDiscoveryHub.RegisterModAssembly("MyMod", helperAssembly)`.
:::

## Attribute Registration

Place registration attributes on concrete model classes. Abstract classes are skipped unless marked with `Inherit = true`.

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Content;

[RegisterCard(typeof(MyCardPool))]
[RegisterCharacterStarterCard(typeof(MyCharacter), 4, Order = 10)]
public sealed class MyStrike
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
}

[RegisterRelic(typeof(MyRelicPool))]
[RegisterCharacterStarterRelic(typeof(MyCharacter), Order = 0)]
public sealed class MyStarterRelic : ModRelicTemplate
{
}

[RegisterCharacter]
public sealed class MyCharacter
    : ModCharacterTemplate<MyCardPool, MyRelicPool, MyPotionPool>
{
}
```

### Common Content Attributes

| Attribute | Registers |
| --- | --- |
| `[RegisterCard(typeof(TPool))]` | Card into a card pool |
| `[RegisterRelic(typeof(TPool))]` | Relic into a relic pool |
| `[RegisterPotion(typeof(TPool))]` | Potion into a potion pool |
| `[RegisterCharacter]` | Playable character model |
| `[RegisterCharacterStarterCard/Relic/Potion]` | Additive starter cards, relics, or potions for a character |
| `[RegisterPower]`, `[RegisterOrb]` | Combat power and orb models |
| `[RegisterAct]`, `[RegisterMonster]`, `[RegisterGlobalEncounter]` | Act, monster, and global encounter models |
| `[RegisterActEncounter(typeof(TAct))]` | Encounter scoped to a specific act |
| `[RegisterSharedEvent]`, `[RegisterActEvent(typeof(TAct))]` | Shared or act-scoped event models |
| `[RegisterSharedAncient]`, `[RegisterActAncient(typeof(TAct))]` | Shared or act-scoped Ancient event models |
| `[RegisterTrashHeapCard]`, `[RegisterTrashHeapRelic]` | Additional candidates for the Trash Heap event |
| `[RegisterAchievement]`, `[RegisterEnchantment]`, `[RegisterAffliction]`, `[RegisterSingleton]` | Metadata, card-state, and run/singleton models |
| `[RegisterModelCapability]`, `[RegisterDefaultModelCapability(typeof(TModel))]` | Model capabilities and default capability bindings |
| `[RegisterGoodModifier]`, `[RegisterBadModifier]`, `[RegisterMutuallyExclusiveModifierGroup]` | Daily/custom run modifiers and mutual-exclusion groups |
| `[RegisterSharedCardPool]`, `[RegisterSharedRelicPool]`, `[RegisterSharedPotionPool]` | Shared card, relic, and potion pools |

### Ordering and Base-Class Inheritance

Every auto-registration attribute exposes `Order` and `Inherit`:

- **`Order`**: Lower values execute earlier within the same registration phase. For starter cards, relics, and potions, `Order` also determines the final order inside the character's starter lists (ties preserve registration order).
- **`Inherit = true`**: Applies an attribute declared on an abstract base class to each concrete derived type. Resolution uses **nearest-declaration wins per logical registration slot**—a direct `[RegisterCard]` on a subclass replaces the inherited pool registration rather than adding the card to two pools. Distinct targets (such as multiple `[RequireEpoch]` attributes for different epochs) remain additive.

```csharp
[RegisterCard(typeof(MyCardPool), Inherit = true)]
public abstract class MySkillCardBase
    : ModCardTemplate(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
}

// Inherits registration in MyCardPool
public sealed class MyBlock : MySkillCardBase
{
}

// Overrides the card-pool slot: registered ONLY in MyOtherCardPool
[RegisterCard(typeof(MyOtherCardPool))]
public sealed class MyOtherBlock : MySkillCardBase
{
}
```

::: warning Avoid StableEntryStem on Inherited Base Attributes
Never set `StableEntryStem` or `FullPublicEntry` on an `Inherit = true` base attribute unless every derived class is intentionally meant to collide on the same public entry—which is almost always an error. Always place entry overrides on the concrete leaf class. Declaring the same logical slot twice on a single class is rejected.
:::

## Content Packs

When a centralized manifest is easier to review than distributed attributes—or when registering generated content, placeholders, and conditional rules—build a content pack with `RitsuLibFramework.CreateContentPack(modId)`:

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .Card<MyCardPool, MyStrike>()
    .Relic<MyRelicPool, MyStarterRelic>()
    .Potion<MyPotionPool, MyPotion>()
    .Power<MyPower>()
    .ActEvent<MyAct, MyEvent>()
    .CardKeywordOwnedByLocNamespace("bleeding")
    .Apply();
```

| Area | Builder Methods |
| --- | --- |
| **Pool content** | `.Card<TPool, TCard>()`, `.Relic<TPool, TRelic>()`, `.Potion<TPool, TPotion>()` |
| **Stable entries** | Overloads accepting `ModelPublicEntryOptions.FromStem(...)` or `ModelPublicEntryOptions.FromFullPublicEntry(...)` |
| **Placeholders** | `.PlaceholderCard<TPool>(stem)`, `.PlaceholderRelic<TPool>(stem)`, `.PlaceholderPotion<TPool>(stem)` |
| **Characters** | `.Character<T>()`, `.Character<T>(entry => ...)`, `.CharacterStarterCard/Relic/Potion<TCharacter, TModel>()` |
| **World content** | `.Act<T>()`, `.Monster<T>()`, `.GlobalEncounter<T>()`, `.ActEncounter<TAct, TEncounter>()`, `.SharedEvent<T>()`, `.ActEvent<TAct, TEvent>()` |
| **Ancients & events** | `.SharedAncient<T>()`, `.ActAncient<TAct, TAncient>()`, `.AncientOption<TAncient>(rule)`, `.TrashHeapCard<T>()`, `.TrashHeapRelic<T>()` |
| **Keywords & tags** | `.CardKeywordOwnedByLocNamespace(...)`, `.KeywordOwned(...)`, `.CardTagOwned(...)` |
| **UI & piles** | `.CardPileOwned(...)`, `.TopBarButtonOwned(...)`, `.CardHandGlow<T>(...)`, `.CardHandOutline<T>(...)` |
| **Timeline & unlocks** | `.Story<T>()`, `.Epoch<T>()`, `.StoryEpoch<TStory, TEpoch>()`, `.RequireEpoch<TModel, TEpoch>()`, `.UnlockEpochAfter*` |
| **Batch manifests** | `.ContentManifest(...)`, `.KeywordManifest(...)`, `.CardTagManifest(...)`, `.CardPileManifest(...)`, `.PackManifest(...)`, `.Manifest(...)` |
| **Escape hatch** | `.Custom(ctx => ...)` |

See [Content Packs & Registries](/guide/content-packs-and-registries) for the full builder, direct registry, manifest, and freeze-timing reference.

::: info Pick One Source of Truth
Avoid registering the same model type through both attributes and a content pack unless you deliberately rely on idempotent duplicate skipping. Keeping one clear registration path per content family prevents surprise ordering or entry conflicts.
:::

## Model Templates

RitsuLib templates are optional base classes that wire asset profiles, hover-tip hooks, and compatibility scaffolding while staying faithful to base-game model lifecycles:

| Content Family | Base Template |
| --- | --- |
| **Cards** | `ModCardTemplate` |
| **Relics & Potions** | `ModRelicTemplate`, `ModPotionTemplate` |
| **Powers & Orbs** | `ModPowerTemplate`, `ModTemporaryPowerTemplate`, `ModOrbTemplate` |
| **Characters** | `ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>` |
| **Events & Ancients** | `ModEventTemplate`, `ModAncientEventTemplate` |
| **Acts, Encounters, Monsters** | `ModActTemplate`, `ModEncounterTemplate`, `ModMonsterTemplate` |
| **Card States & Run Metadata** | `ModEnchantmentTemplate`, `ModAfflictionTemplate`, `ModModifierTemplate`, `ModBadgeTemplate`, `ModRestSiteOptionTemplate` |
| **Timeline Progression** | `ModStoryTemplate`, `ModEpochTemplate` (and unlock epoch subclasses) |

::: tip Localization Stays in JSON
Display names, descriptions, and flavor text belong in localization JSON tables (`cards.json`, `relics.json`, `characters.json`, `events.json`, etc.). Do not try to override nonexistent `Title` or `Description` properties on models whose vanilla base class reads `LocString` entries by model ID.
:::

## Card Type Text

RitsuLib mirrors BaseLib's card type-plaque customization contracts and composition rules, allowing cards, capabilities, relics, powers, or global hooks to wrap or replace the type text rendered on a card plaque.

#### Card-Owned (ICustomTypeTextCard)

Implement `ICustomTypeTextCard` (from `STS2RitsuLib.Models.Capabilities`) directly on a card when it alters its own plaque:

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Scaffolding.Content;

public sealed class CursedSlash
    : ModCardTemplate(1, CardType.Attack, CardRarity.Uncommon, TargetType.SingleEnemy),
      ICustomTypeTextCard
{
    IEnumerable<LocString> ICustomTypeTextCard.GetTypeModifiers() =>
    [
        new LocString("my_mod_ui", "card_type.cursed"),
    ];
}
```

#### Model / Capability / Global (ICardTypeTextModifier)

Implement `ICardTypeTextModifier.GetTypeModifiers(CardModel)` on a card capability, relic, power, or other model-owned listener. RitsuLib discovers them automatically in standard run/combat hook-listener order. Reserve `RitsuLibFramework.RegisterCardTypeTextModifier(...)` strictly for process-wide effects:

```csharp
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Scaffolding.Content;

public sealed class CurseSealRelic : ModRelicTemplate, ICardTypeTextModifier
{
    public IEnumerable<LocString> GetTypeModifiers(CardModel card) =>
        card.Type == CardType.Attack
            ? [new LocString("my_mod_ui", "card_type.cursed")]
            : [];
}
```

### Composition Rules

- **Wrapper (`{Type}` present)**: A localized string containing `{Type}` wraps the resolved base type text (for example, `"Cursed {Type}"` turns `Attack` into `Cursed Attack`).
- **Replacement (`{Type}` absent)**: A localized string without `{Type}` replaces the base text; the last replacement wins.
- **Evaluation order**: All replacements resolve before wrappers are applied, and wrappers preserve their original source order. When BaseLib is also installed, BaseLib modifiers compose first, RitsuLib modifiers compose second, and the resulting `LocString` formats once.
- **Standard icon tokens**: RitsuLib automatically injects standard vanilla tokens (`{singleStarIcon}` and the card's resolved `{energyPrefix}`) into composed card type-text `LocString` values.

## Public Entry IDs

Pool-backed content registered through RitsuLib receives a deterministic public entry following `<MODID>_<CATEGORY>_<TYPENAME>`. For example, a card `MyStrike` owned by `MyMod` receives:

```text
MY_MOD_CARD_MY_STRIKE
```

Because Entry IDs anchor save files, `ModelId` serialization, localization keys, default asset lookups, unlock rules, and cross-mod references, **treat them as immutable once published**.

If you refactor or rename a C# class after release, pin the published entry with `StableEntryStem` (or `ModelPublicEntryOptions.FromStem(...)`):

```csharp
[RegisterCard(typeof(MyCardPool), StableEntryStem = "my_strike")]
public sealed class RenamedStrike
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
}
```

Use `FullPublicEntry` (or `ModelPublicEntryOptions.FromFullPublicEntry(...)`) only when preserving an already published legacy full entry string. Do not specify `StableEntryStem` and `FullPublicEntry` together.

::: warning Avoid All-Uppercase CLR Type Names
Do not name model classes in all-uppercase (such as `TESTCARD`) or use consecutive uppercase acronyms (such as `URLParser`). Vanilla STS2 entry slugification can split consecutive capitals unexpectedly (for example, turning `TESTCARD` into `T_ES_TC_AR_D`). Use standard PascalCase names like `TestCard` and `UrlParser`.
:::
