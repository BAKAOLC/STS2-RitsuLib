---
title: Cards, DynamicVars & Piles
description: Author computed card variables, dynamic var tooltips, card play/transform/free-play hooks, custom card tags, and interactive custom card piles or extra hands.
---

# Cards, DynamicVars & Piles

RitsuLib extends Slay the Spire 2's card layer across three areas: **computed dynamic variables & tooltips**, **card gameplay & visual hooks**, and **first-class custom card piles** (including playable extra hands).

## Dynamic Variables (`ModCardVars`)

Use `ModCardVars` (`STS2RitsuLib.Cards.DynamicVars`) when card descriptions depend on values that change at runtime, scale with targets or combat state, or require custom previews.

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

public sealed class MyStrike
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
    public override DynamicVarSet DynamicVars => new()
    {
        ModCardVars.Damage(6),
        ModCardVars.Computed("BonusBlock", 3, static card => card?.IsUpgraded == true ? 5 : 3),
    };
}
```

Then reference the variable names in `cards.json`—for example, `"Deal {Damage:diff()} damage. Gain {BonusBlock} Block."`

`ModCardVars` also provides typed shortcuts (each with default-name and explicit-name overloads) for common vanilla variables: `Int`, `String`, `Bool`, `Cards`, `Damage`, `OstyDamage`, `Block`, `Gold`, `Heal`, `HpLoss`, `MaxHp`, `Repeat`, `Forge`, `Summon`, `Energy`, `Stars`, and `Power<T>`.

### Context-Aware Factories (`ComputedDynamicVarContext`)

When a value depends on multiple pieces of card, owner, run, combat, preview, or target state, use the context factory overload. It is available directly on `Computed`, `ComputedEnergy`, `ComputedStars`, `ComputedPower<T>`, `ComputedPowerAmountGiven<T>`, `ComputedDamage`, `ComputedOstyDamage`, and `ComputedBlock`:

```csharp
public override DynamicVarSet DynamicVars => new()
{
    ModCardVars.Int("Heat", 2),
    ModCardVars.ComputedDamage(
        "Damage",
        static ctx =>
        {
            var heat = ctx.GetCardIntOrDefault("Heat");
            var targetBonus = ctx.HasTarget && ctx.IsInCombat
                ? ResolveTargetBonus(ctx.CombatState, ctx.Target)
                : 0m;

            return ctx.BaseValue + heat + targetBonus + (ctx.IsUpgraded ? 3m : 0m);
        },
        baseValue: 6),
};
```

`ComputedDynamicVarContext` powers both live values and previews with null-safe convenience members:

| Group | Members |
| --- | --- |
| **Evaluation mode** | `IsCurrentValue`, `IsPreview`, `IsNormalPreview`, `IsUpgradePreview`, `IsMultiTargetPreview`, `ShouldRunGlobalHooks` |
| **Card state** | `Card`, `ModelOwner`, `IsMutableCard`, `IsCanonicalCard`, `IsUpgraded`, `IsEnchantmentPreview` |
| **Ownership & scope** | `Player`, `SourceCreature`, `RunState`, `CombatState`, `CardScope` (plus matching `Has...` properties) |
| **Combat check** | `IsInRun`, `IsInCombat` (falls back to owner's active combat), `IsCardInCombat` (true only when the card itself reports combat scope) |
| **Card variables** | `TryGetCardVar<T>`, `GetRequiredCardVar<T>`, `GetCardBaseValueOrDefault`, `GetCardIntOrDefault`, `EvaluateCardVarOrDefault` |

::: tip Prefer static Factory Lambdas
Dynamic variables are cloned whenever a card is cloned. Writing `static ctx => ...` or `static card => ...` guarantees the delegate cannot accidentally capture the original card instance.
:::

### Damage, Block & Preview Wrappers

- **`ComputedDamage` / `ComputedBlock`**: Pass the computed base value through vanilla Strength, Dexterity, Vulnerable, Frail, and card-enchantment preview hooks.
- **`ComputedOstyDamage`**: Routes damage preview hooks with Osty as the dealer.
- **Plain `Computed`**: Skips damage and block hooks entirely—use it for counters, custom scaling numbers, or non-combat figures.
- **Preview-specific delegates**: When a card preview, target preview, or upgrade preview needs a different formula from the live card value without switching to the context overload, supply a preview factory:

```csharp
ModCardVars.ComputedDamage(
    "Damage",
    6,
    static (card, target) => ResolveDamage(card, target),
    static (card, mode, target, runGlobalHooks) => ResolvePreviewDamageBase(card, mode, target));
```

### Energy, Star & Power Icon Variables

Use the concrete computed icon variable types so vanilla SmartFormat icon formatters work seamlessly:

```csharp
public override DynamicVarSet DynamicVars => new()
{
    ModCardVars.ComputedEnergy("EnergyGain", 1, static card => ResolveEnergyGain(card)),
    ModCardVars.ComputedStars("StarGain", 1, static card => ResolveStarGain(card)),
    ModCardVars.ComputedPower<StrengthPower>("StrengthPower", 2, static card => ResolveStrength(card)),
};
```

```json
{
  "MY_MOD_CARD_STAR_SURGE.description": "Gain {EnergyGain:energyIcons()}.\nGain {StarGain:starIcons()}.\nGain {StrengthPower:diff()} Strength.\nNext card costs 0{energyPrefix:energyIcons(1)}."
}
```

`ComputedPower<T>` preserves the typed `PowerVar<T>` shape without running power-amount hooks by default. Use `ComputedPowerAmountGiven<T>` when the computed value represents power stacks applied by the card and should run through vanilla `PowerVar<T>` preview modifiers.

### Dynamic Variable Tooltips & Auto-Injected Icon Tokens

Attach hover tips directly to any `DynamicVar`:

```csharp
ModCardVars.Int("Heat", 2)
    .WithSharedTooltip("MY_MOD_HEAT", "res://MyMod/images/ui/heat.png");
```

`.WithSharedTooltip("MY_MOD_HEAT", ...)` resolves `MY_MOD_HEAT.title` and `MY_MOD_HEAT.description` from `static_hover_tips`, binds the variable itself to both `LocString` instances, and supports full custom hover tips via `.WithTooltip(var => new HoverTip(...))`.

::: tip Automatic Vanilla Icon Tokens in Tooltips
RitsuLib automatically injects standard vanilla icon tokens—including `{singleStarIcon}` and `{energyPrefix}` (for `{energyPrefix:energyIcons(1)}`)—into dynamic-variable tooltip `LocString`s created via `.WithTooltip(...)` / `.WithSharedTooltip(...)`, as well as into custom card-pile hover tips and card type-plaque text. You can reference these tokens directly in `static_hover_tips.json` without wiring manual variables.
:::

### Reading Dynamic Variables Safely

Use the extension methods on `DynamicVarSet` when cards, powers, or relics inspect another card's variables:

```csharp
var amount = card.DynamicVars.GetIntOrDefault("Damage");
var hasHeat = card.DynamicVars.HasPositiveValue("Heat");
var damageVar = card.DynamicVars.GetRequired<DamageVar>("Damage");
var evaluated = card.DynamicVars.EvaluateValueOrDefault("ComputedDamage", target: target);
```

- `TryGet<T>`, `GetIntOrDefault`, `GetValueOrDefault`, `HasPositiveValue`, `TryComputeValue`, and `EvaluateValueOrDefault` never throw on missing keys.
- `GetRequired<T>` and `GetComputedValue` throw a descriptive `KeyNotFoundException` when absence or type mismatch is a content bug.
- `EvaluateValueOrDefault` transparently computes any RitsuLib computed variable or falls back to `BaseValue` for standard variables.

## Card Hooks, Tags & Visual Rules

Beyond `DynamicVars`, RitsuLib provides focused gameplay and visual hooks for cards:

| Feature | API | Behavior |
| --- | --- | --- |
| **Before / After `OnPlay`** | `ICardOnPlayHookListener` / `CardOnPlayHook` | Implement on models/capabilities (or register globally via `RitsuLibFramework.RegisterCardOnPlayHookListener`). Returning `true` from `BeforeCardOnPlay` skips the card's own `OnPlay` without bypassing `OnPlayWrapper`, enchantments, or `AfterCardOnPlay`. |
| **Rest-of-Turn Free Play** | `card.SetToFreeForRestOfTurn()` | Sets fixed energy, star, and registered secondary-resource costs to `0` for **every** play of that card until end of turn (unlike vanilla `SetToFreeThisTurn`, which clears after one play). X costs keep normal behavior. |
| **Card Transform Listeners** | `RitsuLibFramework.GetCardTransformRegistry(modId)` | Register typed or predicate-filtered listeners (`.Register<TOriginal, TReplacement>(...)`, `.RegisterFrom<TOriginal>(...)`) triggered after `CardCmd.Transform`. |
| **Hand Glow & Outline** | `ModCardHandGlowRegistry`, `ModCardHandOutlineRegistry` | Register gold/red hand glow predicates or arbitrary hand-card outline switch rules (also available via `.CardHandGlow<T>(...)` and `.CardHandOutline<T>(...)` on `ModContentPackBuilder`). |
| **Custom Card Tags** | `ModCardTagRegistry`, `[RegisterOwnedCardTag]`, `.CardTagOwned(...)` | Mint deterministic `CardTag` enum values safely serialized in saves; inspect or mutate at runtime via `card.HasModCardTag(tag)`, `card.AddModCardTag(tag)`, and `card.RemoveModCardTag(tag)`. |

## Custom Card Piles & Extra Hands

RitsuLib lets mods define full custom `CardPile` types with deterministic dynamic `PileType` values, automatic save serialization, UI buttons, and playable **extra hands**.

#### Content Pack / Direct Registry

```csharp
using STS2RitsuLib;
using STS2RitsuLib.CardPiles;

var piles = RitsuLibFramework.GetCardPileRegistry("MyMod");

var archive = piles.RegisterOwned("archive", new ModCardPileSpec
{
    Scope = ModCardPileScope.CombatOnly,
    Style = ModCardPileUiStyle.BottomLeft,
    IconPath = "res://MyMod/images/ui/archive_pile.png",
});

var sideHand = piles.RegisterOwned("side_hand", new ModCardPileSpec
{
    Scope = ModCardPileScope.CombatOnly,
    Style = ModCardPileUiStyle.ExtraHand,
    ExtraHand = new ModCardPileExtraHandSpec
    {
        Direction = ModExtraHandLayoutDirection.Horizontal,
        AllowCardPlay = true,
        Behaviors = ModExtraHandBehavior.ApplyHandTurnEndRules,
    },
});
```

#### CLR Attribute

```csharp
using STS2RitsuLib.CardPiles;
using STS2RitsuLib.Interop.AutoRegistration;

[RegisterOwnedCardPile(
    "archive",
    Scope = ModCardPileScope.CombatOnly,
    Style = ModCardPileUiStyle.BottomLeft,
    IconPath = "res://MyMod/images/ui/archive_pile.png")]
public sealed class ArchivePileHandler : IModCardPileHandler
{
    public void OnOpen(ModCardPileOpenContext context)
    {
        // Optional custom screen; omit IModCardPileHandler to use the default pile viewer
    }
}
```

### Pile Scopes, Styles & Extra-Hand Semantics

- **`ModCardPileScope`**:
  - `CombatOnly`: Created per `PlayerCombatState`, included in `AllPiles` and `IsCombatPile`, and discarded after combat.
  - `RunPersistent`: Attached to `Player`, included in `Player.Piles`, and automatically persisted in run saves via RitsuLib run data.
- **`ModCardPileUiStyle`**: `Headless` (no button), `TopBarDeck` (next to the top-bar deck icon), `BottomLeft` (near draw pile), `BottomRight` (near exhaust pile), or `ExtraHand` (interactive card-holder row/column).
- **Extra-hand behavior (`ModCardPileExtraHandSpec`)**:
  - Setting `AllowCardPlay = true` connects cards in the pile to vanilla targeting, action queue, cost display, resource payment, and destination piles.
  - Optional `Behaviors` flags (`ModExtraHandBehavior.ApplyHandTurnEndRules`, `FlushWithHand`, or `FullHand`) opt cards into Ethereal / in-hand end-of-turn rules and discard flushes.
  - Extra-hand cards **never** count toward the vanilla maximum hand size or reduce draw capacity.
- **Hover tips & localization**: Pile titles, descriptions, and empty-pile messages read from `static_hover_tips.json` using `"{id}.title"`, `"{id}.description"`, and `"{id}.empty"` (where `{id}` is the qualified pile ID). RitsuLib automatically injects standard vanilla icon tokens (`{singleStarIcon}` and `{energyPrefix}`) into card-pile hover tips.
- **Runtime lookup**: Convert between qualified pile IDs and `PileType` at runtime with `pileId.GetModCardPileType()` and `pileType.GetModCardPileId()`.
