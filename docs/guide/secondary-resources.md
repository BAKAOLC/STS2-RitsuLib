---
title: Combat & Secondary Resources
description: Build custom combat resources with card payment plans, shortfall replacement, hooks, UI counters, and SmartFormat icons—plus RitsuLib's combat hooks, targeting, forecasts, and rewards.
---

# Combat & Secondary Resources

RitsuLib's `STS2RitsuLib.Combat` namespace provides a complete **secondary combat resource framework**—designed for mod-defined energy, ammunition, charge counters, or stance currencies—alongside modular hooks for built-in player resources, attack hits, healing, hand size, targeting, health-bar forecasts, and rewards.

## Registering a Secondary Resource

Declare resources during mod initialization through `RitsuLibFramework.GetSecondaryResourceRegistry(modId)`:

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Combat.SecondaryResources;

var resources = RitsuLibFramework.GetSecondaryResourceRegistry("MyMod");

var charge = resources.Register("charge", new SecondaryResourceDefinition(
    defaultAmount: 0,
    baseMaxAmount: 3,
    turnStartPolicy: SecondaryResourceTurnStartPolicy.ResetToMax,
    persistencePolicy: SecondaryResourcePersistencePolicy.Combat,
    smallIconPath: "res://MyMod/assets/ui/charge_small.png",
    largeIconPath: "res://MyMod/assets/ui/charge_large.png")
{
    ClampToMaxAmount = true,
});
```

- The registry expands your mod-local ID (`"charge"`) into a stable full resource ID (`charge.Id`). Pass `charge.Id` to every downstream API. Registering the same ID again for the same mod returns the original definition.
- `baseMaxAmount` is optional—leave it `null` for uncapped resources.
- Enable `ClampToMaxAmount` when every amount write must stay at or below the current hook-adjusted maximum. This requires a non-null `baseMaxAmount`, and `defaultAmount` must not exceed `baseMaxAmount`.
- By default, localization reads from `static_hover_tips` using `{resourceId}.title` and `{resourceId}.description`. Override `locTable`, `titleKey`, or `descriptionKey` only when deviating from that convention.

## Mutating Runtime State (`SecondaryResourceCmd`)

Read and update resource values during combat via `SecondaryResourceCmd`:

```csharp
var current = SecondaryResourceCmd.Get(player, charge.Id);
var max = SecondaryResourceCmd.GetMax(player, charge.Id);

await SecondaryResourceCmd.Gain(player, charge.Id, 1, source: card);
await SecondaryResourceCmd.Lose(player, charge.Id, 1, source: relic);
await SecondaryResourceCmd.Set(player, charge.Id, 2, source: power);
await SecondaryResourceCmd.ClampToMax(player, charge.Id, source: relic);

var spent = await SecondaryResourceCmd.Spend(player, charge.Id, 2, card, source: card);
await SecondaryResourceCmd.Reset(player, charge.Id, toMax: true);
```

::: warning Call ClampToMax When Lowering Dynamic Maximums
Maximum calculation (`ModifyMaxSecondaryResource`) is side-effect-free, so RitsuLib cannot automatically detect when an external relic or power changes a dependency that lowers a resource's maximum. Whenever an effect may lower the maximum, call `SecondaryResourceCmd.ClampToMax(...)` immediately afterward. With `ClampToMaxAmount = true`, subsequent gains, sets, resets, and persistence restores are clamped automatically at the state-write boundary.
:::

### Turn-Start & Persistence Policies

| `SecondaryResourceTurnStartPolicy` | Turn-Start Behavior |
| --- | --- |
| `None` | Keep the current amount. |
| `ResetToMax` | Set current amount to the hook-adjusted maximum (subject to `ShouldResetSecondaryResource`). |
| `AddMaxToCurrent` | Add the hook-adjusted maximum to the current amount. |
| `Clear` | Set current amount to `MinAmount`. |

| `SecondaryResourcePersistencePolicy` | Saved Scope |
| --- | --- |
| `None` | Runtime only. |
| `Combat` | Included only in explicitly requested combat snapshots; excluded from ordinary run-save sync. |
| `Run` | Persists across combats within the same run. |

## Card Costs, Optional Uses & Shortfall Replacement

Secondary resources integrate directly into `CardModel.CanPlay`, `SpendResources`, auto-play bookkeeping, and end-of-turn cleanup.

#### Fixed & X Costs

Attach straightforward fixed or X costs via `card.SecondaryCosts()`:

```csharp
card.SecondaryCosts()
    .Set(charge.Id, 1)
    .Set(
        charge.Id,
        SecondaryResourceCost.X(),
        SecondaryResourceCostDuration.UntilPlayed);
```

| `SecondaryResourceCostDuration` | Cleared When |
| --- | --- |
| `Permanent` | Explicitly replaced or cleared |
| `UntilPlayed` | After the card is next played successfully |
| `ThisTurn` | During end-of-turn cleanup |
| `ThisCombat` | When the card's combat instance is discarded |

#### Named Required, Extra & Optional Uses

Use `card.SecondaryResourceUses()` when a card has optional bonus payments, repeatable stack payments, or multiple named payment lines:

```csharp
card.SecondaryResourceUses()
    .Require("seven_stars", stars.Id, 7)
    .SpendExtra("seven_stars_bonus", stars.Id, perStackAmount: 2, maxStacks: null)
    .SpendIfAvailable("bonus_charge", charge.Id, 2);
```

Inspect the resolved payment ledger inside `OnPlay`:

```csharp
var ledger = cardPlay.SecondaryResources();

var extraSpent = ledger.ExtraSpentByUse("seven_stars_bonus");
var stacks = ledger.ExtraStacksByUse("seven_stars_bonus");
var totalStarsSpent = ledger.Spent(stars.Id);

if (ledger.Activated("bonus_charge"))
{
    // Trigger optional bonus effect
}
```

#### Shortfall & Replacement Payments

Allow a required cost to proceed with an unpaid shortfall—or replace missing resource from an alternate source:

```csharp
card.SecondaryResourceUses()
    .RequireAllowingShortfall(
        "seven_stars",
        stars.Id,
        7,
        resolveShortfall: ctx =>
        {
            var backup = SecondaryResourceCmd.Get(ctx.Player, backupStars.Id);
            if (backup < ctx.Shortfall)
                return SecondaryResourceShortfallResolution.None;

            return SecondaryResourceShortfallResolution.Cover(
                ctx.Shortfall,
                async commit =>
                {
                    await SecondaryResourceCmd.Spend(
                        commit.Player,
                        backupStars.Id,
                        commit.CoveredShortfall,
                        commit.Card,
                        commit.Source);
                });
        },
        onShortfall: async ctx =>
        {
            // Runs only for any remaining shortfall not covered by replacement payment
            await ApplyShortfallPenalty(ctx.Card, ctx.Shortfall);
        });
```

Read original, covered, and remaining shortfall from the ledger:

```csharp
var ledger = cardPlay.SecondaryResources();
var original = ledger.OriginalShortfallByUse("seven_stars");
var covered = ledger.CoveredShortfallByUse("seven_stars");
var remaining = ledger.ShortfallByUse("seven_stars");
```

### Payment Planning Rules

- **Reservation priority**: Required uses reserve resources first (including shortfall replacement), followed by repeatable `SpendExtra(...)` full stacks (positive `perStackAmount`, non-X; partial remainders are never spent), and finally `SpendIfAvailable(...)` optional payments.
- **Unique use IDs**: Use IDs must be unique across `SecondaryCosts()`, `SecondaryResourceUses()`, and capability-contributed uses on the same card (each `SecondaryCosts()` entry maps to a required use whose ID is the resource ID). Duplicate IDs are rejected before any payment commits.
- **Side-effect-free `CanPlay` resolvers**: `resolveShortfall`, `ResolveSecondaryResourceShortfall(...)`, and `ModifySecondaryResourceInsufficientPayment(...)` execute during `CanPlay`. Inspect state freely, never mutate gameplay state inside them, and defer actual replacement spending into the commit callback.

## Gameplay Hooks (`ISecondaryResourceHookListener`)

Implement `ISecondaryResourceHookListener` on a model or capability—or register a process-wide listener via `SecondaryResourceHook.RegisterGlobalListener(...)`:

- **Modify calculations**: `ModifySecondaryResourceGain`, `ModifyMaxSecondaryResource`, `ModifySecondaryResourceCost`, `ModifySecondaryResourceCostLate` (mirrors vanilla late energy-cost pass), and `ModifySecondaryResourceXValue`.
- **Gate & plan payments**: `ShouldGainSecondaryResource`, `ShouldSpendSecondaryResource` (blocks `CanPlay` for required costs; deactivates optional lines), `ShouldResetSecondaryResource` (applies to `Reset` and `ResetToMax`, not `AddMaxToCurrent` or `Clear`), `ModifySecondaryResourceInsufficientPayment` (for example returning `SecondaryResourceInsufficientPayment.AllowPlayWithReplacement(...)` while a relic is active), and `ResolveSecondaryResourceShortfall`.
- **React after commit**: `AfterSecondaryResourceChanged`, `AfterSecondaryResourceSpent`, `AfterSecondaryResourceShortfallPayment`, and `AfterSecondaryResourceReset`.

## Combat UI, Hover Tips & Localization Tokens

### Presentation & Custom Nodes

- **Visibility**: Call `AlwaysShowInCombatUi(...)` or `AlwaysShowInCombatUiForCharacter(...)` to show a resource counter before it is first gained. Inside custom `RegisterCombatUi(...)` updaters, consult `ctx.VisibleDefinitions` or `definition.IsVisibleInCombatUi(ctx.Player)`.
- **Node attachments**: Use `RegisterCombatUi(...)`, `RegisterCardUi(...)`, and `RegisterMultiplayerPlayerStateUi(...)` to mount custom Godot nodes. Registered UI callbacks are isolated: a single callback exception logs once without aborting other UI updates.
- **Change-driven VFX**: Pass a `SecondaryResourceCombatUiChangedHandler` to `RegisterCombatUi(...)` to play presentation-only animations, particles, or pulses after UI refresh:

```csharp
resources.RegisterCombatUi(
    "charge_feedback",
    parent => new MyChargeFeedbackNode(),
    update: ctx => ctx.Node.Refresh(ctx.Player, ctx.VisibleDefinitions),
    changed: ctx =>
    {
        if (ctx.Definition.Id == charge.Id && ctx.Delta > 0)
            ctx.Node.PlayGainFeedback(ctx.Delta, ctx.Source);
    });
```

- **Card cost UI**: Bind one resource or named use per `NSecondaryResourceCardCostUi` node inside `RegisterCardUi(...)`. If a node deliberately occupies the vanilla Stars-cost slot, set `SecondaryResourceCardCostUiStyle.ReserveVanillaStarCostSlot = true` (or call `SecondaryResourceCardUiLayout.ReserveVanillaStarCostSlot(ctx.Parent)` for custom grouped cost containers) so enchanted cards preserve the vanilla Stars-cost enchantment-tab layout.
- **Hover tips**: Built-in `NSecondaryResourceIcon` and `NSecondaryResourceCounter` hover tips render the resource title and description with `Amount`, `HasMaxAmount`, and `MaxAmount` `LocString` variables. Customize placement via `SecondaryResourceIconStyle` with `HoverTip = SecondaryResourceHoverTipStyle.Default with { ResolveGlobalPosition = ... }`.

::: tip Automatic Vanilla Icon Tokens in Secondary Resource Hover Tips
RitsuLib automatically injects standard vanilla icon tokens—including `{singleStarIcon}` and `{energyPrefix}` (for `{energyPrefix:energyIcons(1)}`)—into secondary-resource title and description `LocString` instances used by `NSecondaryResourceIcon` and `NSecondaryResourceCounter` hover tips (as well as `ModCustomReward` descriptions). You can combine `{Amount}`, `{MaxAmount}`, `{singleStarIcon}`, and `{energyPrefix:energyIcons(1)}` directly in `static_hover_tips.json`.
:::

### Rich-Text Icons & SmartFormat

| API / Token | Purpose |
| --- | --- |
| `SecondaryResourceText.GetIconTag(resourceId)` | Returns the `[img]...[/img]` rich-text tag for a registered resource. |
| `SecondaryResourceVars.For(name, resourceId, value)` / `ForLocal(...)` | Creates SmartFormat-compatible `SecondaryResourceVar` dynamic variables. |
| `{secondaryResource:secondaryResourceIcons(charge,1)}` | Renders a fixed icon count using a full resource ID or unambiguous mod-local ID. |
| `{Cost:secondaryResourceIcons(charge)}` | Renders a dynamic variable's value using a full resource ID or unambiguous mod-local ID. |

## Additional Combat Extensions

Beyond secondary resources, `STS2RitsuLib.Combat` offers focused extension points across the combat loop:

| System | Public Entry Points | What It Enables |
| --- | --- | --- |
| **Vanilla Energy & Stars** | `IPlayerResourceHookListener`, `PlayerResourceHook.RegisterGlobalListener(...)` | React via `AfterPlayerEnergyGained(...)` and `AfterPlayerStarsGained(...)` with actual gained amount and old/new totals. |
| **Attack Hits** | `IAttackHitHookListener`, `AttackHitHook` | Run async `BeforeAttackHit` (mutating per-hit inputs) and `AfterAttackHit` hooks per individual hit. |
| **Healing** | `IHealHookListener`, `HealHook`, `RitsuLibFramework.RegisterHealHookListener(...)` | Apply additive, multiplicative, and final healing modifiers. |
| **Max Hand Size** | `IMaxHandSizeModifier` | Adjust maximum hand size in early (`ModifyMaxHandSize`) and late (`ModifyMaxHandSizeLate`) passes. |
| **Custom Targeting** | `RitsuLibFramework.RegisterSingleTargetType(...)`, `RegisterSingleTargetTypeWithContext(...)`, `RegisterMultiTargetType(...)` | Mint custom `TargetType` values for cards and potions with custom creature/player predicates. |
| **Health-Bar Forecasts** | `IHealthBarForecastSource`, `HealthBarForecastRegistry`, `.HealthBarForecast<TSource>()` | Render custom health-bar preview segments (auto-discovered on `Creature.Powers` or registered globally). |
| **Temporary Powers** | `ModTemporaryPowerTemplate` | Wrap an internal power that expires after `LastForXExtraTurns` (exposing `{ExtraTurns}`), supporting buffs/debuffs and opposing-turn expiry. |
| **Custom & Linked Rewards** | `ModRewardRegistry`, `ModCustomReward`, `LinkedRewardSets.Create(...)` | Serializable custom combat rewards and multiplayer-synced `LinkedRewardSet` choices (`ChooseOne`, etc.). |
| **Extra Corner Amount Labels** | `IPowerExtraIconAmountLabelsProvider`, `IRelicExtraIconAmountLabelsProvider`, `IIntentExtraCornerAmountLabelsProvider` | Display secondary counters or rich-text badges in extra corners of power, relic, and enemy intent icons. |
