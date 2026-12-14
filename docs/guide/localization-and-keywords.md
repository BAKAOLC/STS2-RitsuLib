---
title: "Localization, Keywords & Tokens"
description: "Author game localization tables, event and Ancient dialogues, deterministic mod card keywords, standard icon tokens, and bridged I18N UI strings."
---

# Localization, Keywords & Tokens

Slay the Spire 2 content belongs in the base game's localization tables (`LocTable` / `LocString`), while your mod's own settings and debug interfaces fit cleanly in RitsuLib's `I18N` helper. RitsuLib bridges both systems and guarantees vanilla parity for standard icon tokens across every modded surface.

## Choosing Between Game Tables and `I18N`

| Need | Recommended mechanism |
| --- | --- |
| Card, relic, potion, power, character, act, encounter, event, Ancient, or Epoch text | Game localization tables (`cards`, `relics`, `events`, `ancients`, `epochs`, etc.) |
| Card keyword title / description | `card_keywords` table (or `static_hover_tips` for shared tooltips) |
| Mod settings UI, debug panels, standalone overlays | `I18N` via `RitsuLibFramework.CreateModLocalization(...)` |
| Game API requiring a `LocString`, backed by your own JSON | Virtual `LocTable` via `RitsuLibFramework.RegisterI18NLocTableBridge(...)` |

Localization JSON files use game language codes such as `eng.json`, `zhs.json`, and `jpn.json`.

## Model Entry Keys and Tables

For RitsuLib-registered content, the public model entry (for example `MY_MOD_CARD_MY_STRIKE`) acts as the localization stem inside its matching table:

| Content type | Table | Standard key patterns |
| --- | --- | --- |
| Card | `cards` | `{ENTRY}.title`, `{ENTRY}.description`, `{ENTRY}.selectionScreenPrompt` |
| Relic | `relics` | `{ENTRY}.title`, `{ENTRY}.description`, `{ENTRY}.flavor`, `{ENTRY}.selectionScreenPrompt` |
| Potion | `potions` | `{ENTRY}.title`, `{ENTRY}.description`, `{ENTRY}.selectionScreenPrompt` |
| Power | `powers` | `{ENTRY}.title`, `{ENTRY}.description` |
| Character | `characters` | `{ENTRY}.title`, pronoun keys, card modifier keys, unlock text |
| Act | `acts` | `{ENTRY}.title` |
| Encounter | `encounters` | `{ENTRY}.title`, `{ENTRY}.loss`, `{ENTRY}.customRewardDescription` |
| Event | `events` | `{ENTRY}.pages.<PAGE>.description`, `{ENTRY}.pages.<PAGE>.options.<OPTION>` |
| Ancient event | `ancients` | Event page keys plus `talk` dialogue keys |
| Epoch | `epochs` | `{ID}.title`, `{ID}.description`, `{ID}.unlockInfo`, `{ID}.unlockText` |
| Card pile / top-bar / shared tip | `static_hover_tips` | `{ID}.title`, `{ID}.description` (card piles also use `{ID}.empty`) |

#### cards/eng.json

```json
{
  "MY_MOD_CARD_MY_STRIKE.title": "Measured Strike",
  "MY_MOD_CARD_MY_STRIKE.description": "Deal {Damage:diff()} damage.\nGain {singleStarIcon} and {energyPrefix:energyIcons(1)}."
}
```

#### cards/zhs.json

```json
{
  "MY_MOD_CARD_MY_STRIKE.title": "精准打击",
  "MY_MOD_CARD_MY_STRIKE.description": "造成 {Damage:diff()} 点伤害。\n获得 {singleStarIcon} 与 {energyPrefix:energyIcons(1)}。"
}
```

## Event & Ancient Dialogue Keys

### Standard Events (`ModEventTemplate`)

`ModEventTemplate` and `ModAncientEventTemplate` build keys from the event entry, page name, and option name via `ModOptionKey(pageName, optionName)`, `InitialOptionKey(optionName)`, and `PageDescription(pageName)`:

```json
{
  "MY_MOD_EVENT_QUIET_DOOR.pages.INITIAL.description": "A quiet door waits in the wall.",
  "MY_MOD_EVENT_QUIET_DOOR.pages.INITIAL.options.OPEN": "[Open] Step through.",
  "MY_MOD_EVENT_QUIET_DOOR.pages.DONE.description": "The room is quiet again."
}
```

Keep page and option identifiers stable after release—they are part of both your localization contract and run event-choice history.

### Ancient & Architect Dialogue (`ancients`)

Ancient dialogue sequences live in the `ancients` table and follow the key format:

```text
<ANCIENT_ENTRY>.talk.<CHARACTER_ENTRY>.<DIALOGUE_INDEX>-<LINE_INDEX>.<speaker>
```

- `speaker` is `ancient` or `char`.
- Append `r` after `<LINE_INDEX>` for a repeating dialogue (every line in the same sequence must consistently use `r` or omit it).
- Sequence and line indices must start at `0` and remain contiguous; `AncientDialogueLocalization` stops scanning at the first gap.
- Add `.next` for custom button labels and `.sfx` beside a line key to trigger a specific FMOD event.

`ModAncientEventTemplate` (backed by `AncientDialogueLocalization.BuildDialogueSetForModAncient(...)`) resolves:
- `{ancient}.talk.firstVisitEver.*` for the first visit ever
- `{ancient}.talk.<CHARACTER_ENTRY>.*` for character-specific lines
- `{ancient}.talk.ANY.*` for character-agnostic fallback dialogue

```json
{
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-0.ancient": "You brought a future with you.",
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-0.next": "Continue",
  "MY_MOD_ANCIENT_MIRROR.talk.MY_MOD_CHARACTER_SEER.0-1.char": "Then I should spend it carefully.",

  "MY_MOD_ANCIENT_MIRROR.talk.ANY.0-0r.ancient": "Again, a face in the glass.",
  "MY_MOD_ANCIENT_MIRROR.talk.ANY.0-0r.ancient.sfx": "event:/sfx/ui/enchant_simple",
  "MY_MOD_ANCIENT_MIRROR.talk.ANY.0-1r.char": "Again, a choice.",

  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.0-0.char": "The exit is yours, but the cost is mine.",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.0-1.ancient": "Then pay precisely.",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.0-attack": "Both",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.1-startattack": "Player",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.1-endattack": "Both",
  "THE_ARCHITECT.talk.MY_MOD_CHARACTER_SEER.1-visit": "3"
}
```

For `THE_ARCHITECT`, valid attacker values for `-attack`, `-startattack` (`StartAttackers`), and `-endattack` (`EndAttackers`) are `None`, `Player`, `Architect`, or `Both`; `-visit` overrides the visit index with a non-negative integer.

## Mod Keywords (`ModKeywordRegistry`)

RitsuLib mints a deterministic `CardKeyword` enum value for every registered mod keyword above the native enum range. Minted values live directly in `CardModel.Keywords`, so vanilla cloning, canonical seeding, hover-tip lookup, and run serialization carry mod keywords without parallel state.

### Registering an Owned Keyword

Register keywords before model initialization freezes `ModKeywordRegistry` (using either an auto-registration attribute or `ModContentPackBuilder`):

#### Attribute registration

```csharp
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Keywords;

[RegisterOwnedCardKeyword(
    "bleeding",
    IconPath = "res://MyMod/images/keywords/bleeding.png",
    CardDescriptionPlacement = ModKeywordCardDescriptionPlacement.AfterCardDescription,
    IncludeInCardHoverTip = true)]
public sealed class MyKeywordRegistrations;
```

#### Content pack registration

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Keywords;

RitsuLibFramework.CreateContentPack("MyMod")
    .CardKeywordOwnedByLocNamespace(
        localKeywordStem: "bleeding",
        iconPath: "res://MyMod/images/keywords/bleeding.png",
        cardDescriptionPlacement: ModKeywordCardDescriptionPlacement.AfterCardDescription,
        includeInCardHoverTip: true)
    .Apply();
```

Both registrations create the qualified ID `MY_MOD_KEYWORD_BLEEDING` and read from `card_keywords`:

```json
{
  "MY_MOD_KEYWORD_BLEEDING.title": "Bleeding",
  "MY_MOD_KEYWORD_BLEEDING.description": "Loses HP at the end of turn. Costs {energyPrefix:energyIcons(1)} or {singleStarIcon} to cleanse."
}
```

### Applying Keywords to Cards and Other Templates

On `CardModel` and `ModCardTemplate`, declare canonical mod keywords in vanilla `CanonicalKeywords` using `ModKeywordRegistry.GetCardKeyword(...)` (or the `.GetModCardKeyword()` extension), and mutate them dynamically with `ModKeywordExtensions`:

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Keywords;
using STS2RitsuLib.Scaffolding.Content;

public sealed class CrimsonSlashCard : ModCardTemplate
{
    public const string BleedingKeywordId = "MY_MOD_KEYWORD_BLEEDING";

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        ModKeywordRegistry.GetCardKeyword(BleedingKeywordId),
    ];
}

// Runtime helpers on any CardModel:
card.AddModKeyword(CrimsonSlashCard.BleedingKeywordId);
if (card.HasModKeyword(CrimsonSlashCard.BleedingKeywordId))
{
    card.RemoveModKeyword(ModKeywordRegistry.GetCardKeyword(CrimsonSlashCard.BleedingKeywordId));
}
```

- **Inline card text injection**: Set `CardDescriptionPlacement` to `ModKeywordCardDescriptionPlacement.BeforeCardDescription` or `AfterCardDescription` to inject `[gold]<Title>[/gold].` automatically into card descriptions (defaults to `None`).
- **Hover-tip opt-out**: Set `IncludeInCardHoverTip = false` to suppress the keyword's card hover tip while keeping it in `CardModel.Keywords`.
- **Relics, potions, powers, orbs, afflictions**: `ModRelicTemplate`, `ModPotionTemplate`, `ModPowerTemplate`, `ModOrbTemplate`, and `ModAfflictionTemplate` expose `protected override IEnumerable<string> RegisteredKeywordIds` to append display-only hover tips—implement gameplay effects in your model logic.

## Standard Icon & Card Token Parity

RitsuLib brings full vanilla `LocString` parity for standard icon and card-context tokens across every modded text surface—including `{singleStarIcon}`, `{energyPrefix}`, `{energyPrefix:energyIcons(N)}`, `EnergyVar.ColorPrefix`, and `{IsOstyAlive}`:

1. **Explicit surface injection (`StandardLocStringTokens.AddStandardIconTokens(...)`)**: RitsuLib's internal token helper automatically binds `{singleStarIcon}`, resolves the character/pool-appropriate `{energyPrefix}` (via `EnergyIconHelper.GetPrefix(...)`), and propagates `EnergyVar.ColorPrefix` on `LocString` instances created for:
   - Mod keywords (`ModKeywordRegistry.CreateHoverTip`, `GetTitle`, `GetDescription`, and `CardKeywordExtensions` patches)
   - Dynamic variable tooltips (`DynamicVar.WithTooltip(...)` and `WithSharedTooltip(...)`)
   - Custom card piles (`ModCardPileHoverTipFactory`)
   - Secondary resource labels and tooltips
   - Custom rewards (`ModCustomReward.Description`)
   - Card type text hooks, card description/title capability contributors (`ICardDescriptionContributor`, `ICardTitleContributor`, which also inject `{IsOstyAlive}`, `IfUpgraded`, `OnTable`, `InCombat`, `IsTargeting`, `TargetType`, and `GainsBlock`)
   - Non-card model descriptions (`RelicModel`, `PotionModel`, `PowerModel`, `EnchantmentModel`, `AfflictionModel`, and `OrbModel`)
2. **Global SmartFormat fallback (`StandardIconLocStringSource`)**: Registered automatically into `LocManager`'s `SmartFormatter` during framework startup, providing `{singleStarIcon}` and `{energyPrefix}` fallback resolution even on standalone `LocString` templates outside those surfaces.

::: info Card instance variables in keyword descriptions
Keyword hover tips automatically receive `{singleStarIcon}` and `{energyPrefix}` (for expressions like `{energyPrefix:energyIcons(1)}`), but they are not tied to a single card instance. Card-specific dynamic variables such as `{Damage}` or `{Block}` are therefore unavailable inside `card_keywords` descriptions.
:::

See [SmartFormat & Placeholders](/guide/loc-string-placeholder-resolution) for the full resolution order and custom `IFormatter` / `ISource` extensions.

## Mod UI Localization (`I18N` & `I18NLocTableBridge`)

Use `I18N` (`STS2RitsuLib.Utils`) for mod settings screens, debug panels, or custom overlays that live outside vanilla model tables:

```csharp
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib;

var i18n = RitsuLibFramework.CreateModLocalization(
    modId: "MyMod",
    instanceName: "settings",
    pckFolders: ["res://MyMod/localization/settings"]);

var label = i18n.Get("settings.enabled", "Enabled");
```

`I18N` matches vanilla fallback rules by default: non-English locales load first, then fill missing keys from `eng.json`. Call `CreateModLocalizationWithFallback(...)` to pick a different fallback language, or `I18N.FromResourcePack(...)` when loading from a `ResourcePack`.

### Bridging `I18N` into `LocString`

When a base-game or framework API requires a `LocString` backed by your `I18N` JSON files, register it as a virtual `LocTable`:

```csharp
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib;

var uiLoc = RitsuLibFramework.CreateModLocalization(
    modId: "MyMod",
    instanceName: "ui",
    pckFolders: ["res://MyMod/localization/ui"]);

RitsuLibFramework.RegisterI18NLocTableBridge("MyMod", uiLoc, stem: "UI");

var tableId = RitsuLibFramework.GetI18NLocTableId("MyMod", stem: "UI"); // MY_MOD_I18N_UI
var title = new LocString(tableId, "panel.header");
```

The bridge never mutates the base game's table collection: RitsuLib refreshes its snapshot automatically whenever `I18N.Changed` fires and unregisters the virtual table automatically when `uiLoc.Dispose()` runs.
