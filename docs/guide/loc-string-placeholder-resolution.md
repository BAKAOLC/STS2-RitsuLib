---
title: "SmartFormat & Placeholders"
description: "Understand STS2 LocString resolution order, RitsuLib's vanilla icon and card token parity, StandardIconLocStringSource fallback, and custom SmartFormat extensions."
---

# SmartFormat & Placeholders

Slay the Spire 2 renders model titles, descriptions, hover tips, and event options through `LocString` and SmartFormat. RitsuLib extends this pipeline without breaking vanilla semantics—delivering full vanilla parity for standard icon and card tokens across modded surfaces while letting mods register reusable `IFormatter` and `ISource` extensions.

## How a `LocString` Resolves

1. **Template lookup (`LocTable`)**

   `LocString` reads the raw template string from its table—either a base-game localization table (`cards`, `relics`, `card_keywords`, `static_hover_tips`, etc.) or a virtual table registered through `I18NLocTableBridge`—falling back to `eng` for missing keys.

2. **Explicit variable binding (`LocString.Variables`)**

   The owning model or RitsuLib display surface attaches `DynamicVars`, card context variables (`IfUpgraded`, `IsOstyAlive`, `OnTable`, `InCombat`, `IsTargeting`, `TargetType`, `GainsBlock`), and standard icon tokens (`singleStarIcon`, `energyPrefix`, plus `EnergyVar.ColorPrefix`).

3. **SmartFormat `ISource` selector evaluation**

   `LocManager`'s `SmartFormatter` resolves each placeholder selector. Explicitly bound `LocString.Variables` match first; if a token is not explicitly present, registered `ISource` extensions run—including RitsuLib's automatic `StandardIconLocStringSource` fallback for `{singleStarIcon}` and `{energyPrefix}`.

4. **SmartFormat `IFormatter` & BBCode rendering**

   Formatters such as `diff()`, `energyIcons(...)`, `starIcons()`, `show:...`, and mod-registered `IFormatter` extensions turn the selected value into final BBCode text (`[gold]`, `[blue]`, `[green]`, `[red]`, `[img]`).

## Standard Icon & Card Context Token Parity

Base-game cards and models rely on a shared set of standard tokens that previously had to be hand-wired on modded surfaces. RitsuLib now maintains full parity automatically:

| Token / Property | Vanilla meaning | How RitsuLib provides it |
| --- | --- | --- |
| `{singleStarIcon}` | Star icon sprite (`[img]res://images/packed/sprite_fonts/star_icon.png[/img]`) | Bound explicitly on all RitsuLib surfaces **and** supplied globally by `StandardIconLocStringSource`. |
| `{energyPrefix}` / `{energyPrefix:energyIcons(N)}` | Character/pool-colored energy icon prefix | Resolved via `EnergyIconHelper.GetPrefix(...)` on model-bound surfaces; falls back to `""` via `StandardIconLocStringSource` on context-free strings. |
| `EnergyVar.ColorPrefix` | Colors `{Energy:energyIcons()}` for the owning character | Propagated automatically whenever RitsuLib binds `DynamicVars` or standard icon tokens on a model `LocString`. |
| `{IsOstyAlive:...|...}` | Conditional branch based on whether the card owner's Osty is alive | Automatically injected in `ICardDescriptionContributor` fragments (`card.IsMutable && (card.Owner?.IsOstyAlive ?? false)`). |
| `{IfUpgraded:show:...|...}` | Upgrade / upgrade-preview conditional text | Automatically bound in card description and title contributors with `UpgradeDisplay.Normal`, `Upgraded`, or `UpgradePreview`. |
| `{OnTable}`, `{InCombat}`, `{IsTargeting}`, `{TargetType}`, `{GainsBlock}` | Live card play/preview state flags | Automatically bound in card description contributors alongside card `DynamicVars`. |

### Two-Layer Architecture: Surface Injection + SmartFormat Fallback

RitsuLib guarantees token parity through two cooperating internal layers initialized during startup:

1. **Surface-aware injection (`StandardLocStringTokens.AddStandardIconTokens(...)`)**: Whenever RitsuLib constructs or enriches a `LocString` for a model or UI surface, it injects `{singleStarIcon}`, resolves `{energyPrefix}` from the owning model/card pool (including `CardModel`, `RelicModel`, `PotionModel`, `PowerModel`, `EnchantmentModel`, `AfflictionModel`, `OrbModel`, and `IPoolModel`), and populates `EnergyVar.ColorPrefix` on every `EnergyVar` in `locString.Variables` whose prefix is empty.
2. **Automatic SmartFormat fallback (`StandardIconLocStringSource`)**: Registered via `StandardLocStringTokensBootstrap` into `ModSmartFormatExtensionRegistry`, this `ISource` handles top-level (`SelectorIndex == 0`) lookups for `singleStarIcon` and `energyPrefix`. If an explicit variable already exists in `LocString.Variables`, the explicit value always wins; otherwise `StandardIconLocStringSource` prevents missing-variable format errors on standalone `LocString` instances.

### Covered Surfaces

| Surface | Standard icon parity | Character-colored `{energyPrefix}` & `EnergyVar.ColorPrefix` | Card context (`{IsOstyAlive}`, `{IfUpgraded}`, etc.) |
| --- | --- | --- | --- |
| Mod keywords (`ModKeywordRegistry` & `CardKeywordExtensions`) | Yes | Current-character / default fallback | No (not tied to one card instance) |
| `DynamicVar` tooltips (`WithTooltip` / `WithSharedTooltip`) | Yes | Default fallback | Bound `DynamicVar` only |
| Custom card piles (`ModCardPileHoverTipFactory`) | Yes | Default fallback | No |
| Secondary resources (`SecondaryResourceLocalization`) | Yes | Context / default fallback | Resource variables |
| Custom rewards (`ModCustomReward.Description`) | Yes | Resolved from `Player.Character.CardPool` | No |
| Card description & title contributors (`ICardDescriptionContributor` / `ICardTitleContributor`) | Yes | Resolved from `CardModel` | Yes (`{IsOstyAlive}`, `{IfUpgraded}`, `{OnTable}`, `{InCombat}`, `{IsTargeting}`, `{TargetType}`, `{GainsBlock}`) |
| Non-card model descriptions (`RelicModel`, `PotionModel`, `PowerModel`, `EnchantmentModel`, `AfflictionModel`, `OrbModel`) | Yes | Resolved from the owning model | Model `DynamicVars` + capability vars |
| Any standalone custom `LocString` | Yes (`StandardIconLocStringSource`) | Empty fallback unless bound explicitly | Only variables you add |

### Binding Character-Colored Energy Icons on a Standalone `LocString`

Because `StandardIconLocStringSource` is context-free, `{singleStarIcon}` works everywhere with zero code, while `{energyPrefix}` falls back to the colorless/default prefix on standalone strings. If you construct a completely custom `LocString` outside the surfaces above and want **character-colored** energy icons, bind `energyPrefix` (and `EnergyVar.ColorPrefix`) explicitly using vanilla `EnergyIconHelper`:

```csharp
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

public static LocString BuildCustomCardTip(CardModel card)
{
    var loc = new LocString("static_hover_tips", "MY_MOD_CUSTOM_TIP.description");
    var energyPrefix = EnergyIconHelper.GetPrefix(card);
    loc.Add("energyPrefix", energyPrefix);

    var energyVar = new EnergyVar(2) { ColorPrefix = energyPrefix };
    loc.Add(energyVar);

    // {singleStarIcon} is already handled automatically by StandardIconLocStringSource.
    return loc;
}
```

## Scoped DynamicVars in Model Capabilities

When a model capability implements `IModelDynamicVarContributor`, RitsuLib populates its variables onto the target `LocString` in two forms:

- **Short variable name** (e.g. `{BonusDamage}`): added only if `locString.Variables` does not already define that key, avoiding collisions with the base model's `DynamicVars`.
- **Capability-scoped variable**: stored under the capability's namespace (`LocStringVariableScope` or capability ID) so multiple capabilities can safely coexist on the same card or relic while keeping `EnergyVar.ColorPrefix` and standard icon tokens synchronized.

## Custom SmartFormat Extensions (`IFormatter` & `ISource`)

For reusable formatting logic across many localization strings, register custom SmartFormat `IFormatter` or `ISource` extensions. For a single card's numeric value, stick to a regular `DynamicVar`—it is simpler and easier for translators to read.

#### Content pack registration

```csharp
using STS2RitsuLib;

RitsuLibFramework.CreateContentPack("MyMod")
    .SmartFormatter<PercentFormatter>(order: 0)
    .SmartFormatSource<GlobalModContextSource>(order: 0)
    .Apply();
```

#### Direct registry registration

```csharp
using STS2RitsuLib;

var registry = RitsuLibFramework.GetSmartFormatRegistry("MyMod");
registry.Register<PercentFormatter>(order: 0);
registry.RegisterSource<GlobalModContextSource>(order: 0);

// Instance overloads also exist when an extension needs constructor arguments:
registry.Register(new PercentFormatter(), order: 10);
```

### Implementing an `IFormatter` and an `ISource`

```csharp
using System.Globalization;
using SmartFormat.Core.Extensions;

public sealed class PercentFormatter : IFormatter
{
    public string Name { get; set; } = "myModPct";
    public bool CanAutoDetect { get; set; }

    public bool TryEvaluateFormat(IFormattingInfo formattingInfo)
    {
        if (formattingInfo.CurrentValue is not IConvertible convertible)
            return false;

        var ratio = convertible.ToDouble(CultureInfo.InvariantCulture);
        formattingInfo.Write($"{Math.Round(ratio * 100):0}%");
        return true;
    }
}

public sealed class GlobalModContextSource : ISource
{
    public bool TryEvaluateSelector(ISelectorInfo selectorInfo)
    {
        if (selectorInfo.SelectorIndex != 0 ||
            !StringComparer.Ordinal.Equals(selectorInfo.SelectorText, "myModIcon"))
            return false;

        selectorInfo.Result = "[img]res://MyMod/images/ui/custom_icon.png[/img]";
        return true;
    }
}
```

### Injection Ordering and Conflict Safety

- `LocManagerLoadLocFormattersPostfixPatch` calls `SmartFormatExtensionInjector.InjectAll(...)` right after `LocManager.LoadLocFormatters` creates the game's `SmartFormatter`.
- **Deterministic order**: All registered `ISource` extensions are injected first, followed by all `IFormatter` extensions, each sorted by `OwnerModId` (case-insensitive), `Order`, `ImplementationType.FullName`, and registration sequence.
- **Late registrations**: Extensions registered after `LocManager.LoadLocFormatters` has already run are immediately injected into the active `SmartFormatter`.
- **Duplicate formatter protection**: If two mods register an `IFormatter` with the same `Name` (case-insensitive), the duplicate is logged and skipped safely instead of crashing formatting. Prefix custom formatter names with a short mod stem (such as `myModPct`) to avoid cross-mod collisions.

## Authoring Checklist

- Keep model text in vanilla `LocTable` JSON files and keep keys tied to stable public entries.
- Keep placeholder names clean and semantic (`{Damage:diff()}`, `{singleStarIcon}`, `{energyPrefix:energyIcons(1)}`, `{IsOstyAlive:...|...}`)—never expose C# class or method names in player-facing templates.
- Register keywords and SmartFormat extensions during mod initialization, before model text is first resolved.
- Verify both `eng` and `zhs` (or every shipped locale) in game before release.
