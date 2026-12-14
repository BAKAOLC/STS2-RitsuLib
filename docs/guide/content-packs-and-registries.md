---
title: Content Packs & Registries
description: Compare ModContentPackBuilder, declarative CLR attributes, direct per-mod registries, batch manifests, and the pre-ModelDb registration freeze window.
---

# Content Packs & Registries

Every registration feature in RitsuLib converges on the same per-mod registries. You can drive them declaratively with **CLR attributes**, fluently through **`ModContentPackBuilder`**, in batches via **typed manifests**, or imperatively via **direct registries**.

## Content Pack Builder Surface

`RitsuLibFramework.CreateContentPack(modId)` returns a chainable `ModContentPackBuilder`. Queue all registrations and call `.Apply()` once:

| Category | Builder Methods |
| --- | --- |
| **Core models** | `.Card<TPool, TCard>()`, `.Relic<TPool, TRelic>()`, `.Potion<TPool, TPotion>()`, `.Power<TPower>()`, `.Orb<TOrb>()` |
| **Placeholders** | `.PlaceholderCard<TPool>(stem)`, `.PlaceholderRelic<TPool>(stem)`, `.PlaceholderPotion<TPool>(stem)` |
| **Characters** | `.Character<TCharacter>()`, `.Character<TCharacter>(entry => ...)`, `.CharacterStarterCard/Relic/Potion<TCharacter, TModel>(count, order)`, `.CharacterAssetReplacement(...)` |
| **World & acts** | `.Act<TAct>()`, `.ActEnterForce<TAct>(...)`, `.ActEnterForcePool(...)`, `.ActEnterUniformPool(...)`, `.ActEnterWeightedPool(...)`, `.Monster<TMonster>()`, `.ActEncounter<TAct, TEncounter>()`, `.GlobalEncounter<TEncounter>()` |
| **Events & Ancients** | `.SharedEvent<TEvent>()`, `.ActEvent<TAct, TEvent>()`, `.SharedAncient<TAncient>()`, `.ActAncient<TAct, TAncient>()`, `.AncientOption<TAncient>(rule)`, `.TrashHeapCard<TCard>()`, `.TrashHeapRelic<TRelic>()` |
| **Pools & compendium** | `.SharedCardPool<TPool>()`, `.SharedRelicPool<TPool>()`, `.SharedPotionPool<TPool>()`, `.CardLibraryCompendiumSharedPoolFilter<TPool>(...)` |
| **Metadata & modifiers** | `.Achievement<T>()`, `.Enchantment<T>()`, `.Affliction<T>()`, `.Badge<T>()`, `.Singleton<T>()`, `.GoodModifier<T>()`, `.BadModifier<T>()`, `.MutuallyExclusiveModifierGroup(...)` |
| **Text, tags & SmartFormat** | `.CardKeywordOwnedByLocNamespace(...)`, `.KeywordOwned(...)`, `.CardTagOwned(...)`, `.DynamicEnumValue<TEnum>(...)`, `.SmartFormatter<T>()`, `.SmartFormatSource<T>()` |
| **UI, piles & combat hooks** | `.CardPileOwned(...)`, `.TopBarButtonOwned(...)`, `.CardHandGlow<TCard>(...)`, `.CardHandOutline<TCard>(...)`, `.HealthBarForecast<TSource>()` |
| **Timeline** | `.Story<TStory>()`, `.Epoch<TEpoch>()`, `.StoryEpoch<TStory, TEpoch>()`, `.TimelineColumn<TStory>(...)`, `.ModEpochTimelineSlot<TEpoch>(...)`, `.ModEpochAutoTimelineSlot*` |
| **Unlocks** | `.RequireEpoch<TModel, TEpoch>()`, `.BindCardUnlockEpoch<TEpoch>()`, `.BindRelicUnlockEpoch<TEpoch>()`, `.EpochCards/Relics/Potions<TEpoch>(...)`, `.RequireAllCardsInPool<TEpoch, TPool>()`, `.UnlockEpochAfter*`, `.UnlockCharacterAfterRunAs<TCharacter, TEpoch>()` |
| **Vanilla upgrade bridges** | `.ArchaicToothTranscendence<TStarter, TAncient>()`, `.DustyTomeCard<TCharacter, TAncient>()`, `.TouchOfOrobasRefinement<TStarter, TUpgraded>()` |
| **Batch manifests** | `.ContentManifest(...)`, `.KeywordManifest(...)`, `.CardTagManifest(...)`, `.CardPileManifest(...)`, `.TopBarButtonManifest(...)`, `.PackManifest(...)`, `.Manifest(...)` |
| **Escape hatch** | `.Custom(ctx => ...)` |

Steps execute in the exact order they are chained. Always register models and epochs before unlock rules that reference them.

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
    .CardTagOwned("echo_blade")
    .CardKeywordOwnedByLocNamespace("resonance")
    .Story<MyStory>()
    .Epoch<MyFirstEpoch>()
    .StoryEpoch<MyStory, MyFirstEpoch>()
    .Custom(ctx =>
    {
        // Access ctx.Content, ctx.Keywords, ctx.Timeline, ctx.Unlocks,
        // ctx.CardTags, ctx.CardPiles, ctx.SmartFormat, ctx.TopBarButtons
    })
    .Apply();
```

## Declarative Attribute Surface

When registration belongs next to each model type, register your assembly once via `ModTypeDiscoveryHub.RegisterModAssembly(modId, assembly)` and annotate concrete classes directly:

| Category | Attributes |
| --- | --- |
| **Pool content** | `RegisterCard`, `RegisterRelic`, `RegisterPotion` |
| **Standalone models** | `RegisterCharacter`, `RegisterPower`, `RegisterOrb`, `RegisterEnchantment`, `RegisterAffliction`, `RegisterAchievement`, `RegisterSingleton` |
| **Capabilities** | `RegisterModelCapability`, `RegisterDefaultModelCapability` |
| **World content** | `RegisterAct`, `RegisterMonster`, `RegisterGlobalEncounter`, `RegisterActEncounter` |
| **Events & Ancients** | `RegisterSharedEvent`, `RegisterActEvent`, `RegisterSharedAncient`, `RegisterActAncient`, `RegisterTrashHeapCard`, `RegisterTrashHeapRelic` |
| **Pools & modifiers** | `RegisterSharedCardPool`, `RegisterSharedRelicPool`, `RegisterSharedPotionPool`, `RegisterGoodModifier`, `RegisterBadModifier`, `RegisterMutuallyExclusiveModifierGroup` |
| **Starter content** | `RegisterCharacterStarterCard`, `RegisterCharacterStarterRelic`, `RegisterCharacterStarterPotion` |
| **Keywords, tags & SmartFormat** | `RegisterOwnedKeyword`, `RegisterOwnedCardKeyword`, `RegisterOwnedCardTag`, `RegisterSmartFormatter`, `RegisterSmartFormatSource` |
| **Timeline** | `RegisterStory`, `RegisterEpoch`, `RegisterStoryEpoch`, `AutoTimelineSlot`, `AutoTimelineSlotBeforeColumn`, `AutoTimelineSlotAfterColumn`, `AutoTimelineSlotInColumn`, `AutoTimelineSlotBeforeEpochColumn`, `AutoTimelineSlotAfterEpochColumn`, `AutoTimelineSlotInEpochColumn` |
| **Unlocks** | `RequireEpoch`, `RequireAllCardsInPool`, `RegisterEpochCards`, `RegisterEpochRelicsFromPool`, `UnlockEpochAfterRunAs`, `UnlockEpochAfterWinAs`, `UnlockEpochAfterAscensionWin`, `UnlockEpochAfterEliteVictories`, `UnlockEpochAfterBossVictories`, `UnlockEpochAfterAscensionOneWin`, `RevealAscensionAfterEpoch`, `UnlockCharacterAfterRunAs` |
| **UI, piles & attachments** | `RegisterOwnedCardPile`, `RegisterOwnedTopBarButton`, `RegisterNodeAttachment` |
| **Vanilla upgrade bridges** | `RegisterArchaicToothTranscendence`, `RegisterDustyTomeCard`, `RegisterTouchOfOrobasRefinement` |

### Slot Inheritance & Ordering Semantics

- **`Order`** orders operations within the same discovery phase (lower runs first). On starter attributes, `Order` also controls the sorted position inside the character's starter deck, relic list, or potion list.
- **`StableEntryStem` / `FullPublicEntry`** are supported on pool-backed attributes (`RegisterCard`, `RegisterRelic`, `RegisterPotion`) and `RegisterModelCapability`.
- **`Inherit = true`** opts an abstract base class's attribute into inheritance by concrete subclasses. Resolution is **nearest-declaration wins per logical slot**:
  - A direct `[RegisterCard(typeof(PoolB))]` on a concrete card replaces an inherited `[RegisterCard(typeof(PoolA), Inherit = true)]` rather than registering the card in both pools.
  - Configuration-only changes replace inherited starter counts, node-attachment paths, timeline slots, or unlock thresholds for the same slot.
  - Distinct target IDs or scopes remain additive (for example, multiple `[RequireEpoch]` attributes targeting different epochs).
  - Declaring the same logical slot twice on a single class throws an error.

## Direct Per-Mod Registries

Every builder step delegates to a scoped registry retrieved from `RitsuLibFramework`. Direct registries are ideal for shared helper libraries, runtime-computed registrations, and modular feature initializers.

```csharp
using STS2RitsuLib;

var content = RitsuLibFramework.GetContentRegistry("MyMod");
content.RegisterCard<MyCardPool, MyStrike>();

var keywords = RitsuLibFramework.GetKeywordRegistry("MyMod");
keywords.RegisterCardKeywordOwnedByLocNamespace("bleeding");

var cardTags = RitsuLibFramework.GetCardTagRegistry("MyMod");
var bladeTag = cardTags.RegisterOwned("echo_blade");
```

| Domain | Accessor on `RitsuLibFramework` |
| --- | --- |
| **Models & pools** | `GetContentRegistry(modId)` |
| **Keywords** | `GetKeywordRegistry(modId)` |
| **Timeline (stories & epochs)** | `GetTimelineRegistry(modId)` |
| **Unlock rules** | `GetUnlockRegistry(modId)` |
| **Custom card tags** | `GetCardTagRegistry(modId)` |
| **Custom card piles** | `GetCardPileRegistry(modId)` |
| **Secondary combat resources** | `GetSecondaryResourceRegistry(modId)` |
| **Top-bar buttons** | `GetTopBarButtonRegistry(modId)` |
| **Node attachments** | `GetNodeAttachmentRegistry(modId)` |
| **SmartFormat extensions** | `GetSmartFormatRegistry(modId)` |
| **Card transform listeners** | `GetCardTransformRegistry(modId)` |
| **Model clone handlers** | `GetModelCloneRegistry(modId)` |

## Typed Manifests

When content is code-generated or organized into feature-level arrays across multiple files, pass typed manifest collections into the content pack builder:

#### Separate Domain Manifests (Recommended)

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Scaffolding.Content;

IContentRegistrationEntry[] contentEntries =
[
    new CardRegistrationEntry<MyCardPool, MyStrike>(),
    new RelicRegistrationEntry<MyRelicPool, MyStarterRelic>(),
];

RitsuLibFramework.CreateContentPack("MyMod")
    .ContentManifest(contentEntries)
    .KeywordManifest(keywordEntries)
    .CardTagManifest(cardTagEntries)
    .CardPileManifest(cardPileEntries)
    .PackManifest(timelineAndUnlockEntries)
    .Apply();
```

#### Combined Pack Entry

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Scaffolding.Content;

RitsuLibFramework.CreateContentPack("MyMod")
    .Manifest(contentEntries, keywordEntries, timelineAndUnlockEntries)
    .Apply();
```

Splitting manifests by domain (`ContentManifest`, `KeywordManifest`, `CardTagManifest`, `CardPileManifest`, `PackManifest`) keeps `ModelDb` entries, localization IDs, and timeline/unlock rules clean to review in pull requests.

## Registration Timing & Freeze Window

RitsuLib freezes content, keyword, card-tag, card-pile, timeline, and unlock registries **before** the game finishes `ModelDb` initialization.

::: warning Register Inside Your Mod Initializer
Always run attribute assembly registration, content packs, and direct registry calls from your mod initializer (`[ModInitializer]`). Attempting to add models, tags, piles, epochs, or unlock requirements after the freeze throws an `InvalidOperationException`.
:::

If you need to inspect or log final registration state after the freeze, subscribe to `ContentRegistrationClosedEvent` strictly for diagnostics—never defer content registration onto it:

```csharp
using STS2RitsuLib;

RitsuLibFramework.SubscribeLifecycle<ContentRegistrationClosedEvent>(evt =>
{
    RitsuLibFramework.Logger.Info($"[MyMod] Registration frozen: {evt.Reason}");
});
```
