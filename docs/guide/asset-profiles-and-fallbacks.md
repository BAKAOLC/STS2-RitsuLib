---
title: "Asset Profiles & Fallbacks"
description: "Configure textures, materials, scenes, and audio declaratively through RitsuLib asset profiles with safe fallbacks and runtime visual reloads."
---

# Asset Profiles & Fallbacks

Whenever a RitsuLib content template exposes `AssetProfile`, declare your resource paths and materials there instead of patching UI nodes directly. RitsuLib reads only non-empty fields; any omitted field preserves the base game value or the template's built-in fallback.

## Cards, Materials & Ancient Layout

`CardAssetProfile` covers every visual slot on `NCard`: portraits, beta art, frames, portrait borders, energy icons, title banners, overlay scenes, and Ancient-only framing. For every material-capable slot, you can supply either a `.tres` resource path (`*MaterialPath`) or a live Godot `Material` instance created in code (`*Material`).

```csharp
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Scaffolding.Content;

public sealed class FlameSlashCard()
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.SingleEnemy)
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://my_mod/images/cards/flame_slash.png",
        BetaPortraitPath = "res://my_mod/images/cards/beta/flame_slash.png",
        EnergyIconPath = "res://my_mod/images/ui/energy_ember.png",
        FrameMaterialPath = "res://my_mod/materials/card_frame_ember.tres",
        OverlayScenePath = "res://my_mod/scenes/cards/flame_overlay.tscn",
    };
}
```

### Controlling Ancient Card Layout

Use `CardAssetProfile.VisualStyle` (`CardVisualStyle`) to decouple card layout from gameplay rarity:

| Value | Behavior |
| :--- | :--- |
| `CardVisualStyle.Default` | Uses the base game's rarity check (`CardRarity.Ancient` renders with the Ancient layout). |
| `CardVisualStyle.Standard` | Forces the standard card layout even when `Rarity` is `CardRarity.Ancient`. |
| `CardVisualStyle.Ancient` | Forces the Ancient card layout without changing gameplay rarity. |

When borrowing vanilla Ancient card framing, `ContentAssetProfiles.AncientCard(poolEntry, cardEntry, cardType)` populates the base-game Ancient border, title banner, and text background paths and sets `VisualStyle = CardVisualStyle.Ancient` automatically.

::: info Card Portrait Fallback
On `ModCardTemplate`, leaving `PortraitPath` unset falls back to RitsuLib's embedded placeholder PNG so work-in-progress cards remain readable in the Card Library and in combat. Replace it with your own `res://` texture before release.
:::

### Customizing Deck-View Screen Styling per Card Pool

`CardPoolAssetProfile` wraps `CardPoolDeckViewStyle`, letting a custom card pool restyle the base deck-view screen's sorting toolbar, sort button textures/HSV tint materials, and upgrade-preview label colors (via static values or runtime `Func<CardPoolDeckViewStyleContext, Material?>` callbacks).

## Supported Asset Profiles

| Content Type | Profile Type | Primary Override Slots |
| :--- | :--- | :--- |
| Card | `CardAssetProfile` | Portrait, beta art, frame, portrait border, energy icon, banner, overlay scene, Ancient frame/banner/text background, path & direct `Material` overrides, `VisualStyle` |
| Card Pool | `CardPoolAssetProfile` | `DeckViewStyle` (`CardPoolDeckViewStyle`) for deck-view toolbar & sort buttons |
| Relic | `RelicAssetProfile` | `IconPath`, `IconOutlinePath`, `BigIconPath` |
| Power | `PowerAssetProfile` | `IconPath`, `BigIconPath` |
| Orb | `OrbAssetProfile` | `IconPath`, `VisualsScenePath` |
| Potion | `PotionAssetProfile` | `ImagePath`, `OutlinePath` |
| Affliction | `AfflictionAssetProfile` | `OverlayScenePath` |
| Enchantment | `EnchantmentAssetProfile` | `IconPath` |
| Run Modifier | `ModifierAssetProfile` | `IconPath` |
| Act | `ActAssetProfile` | `BackgroundScenePath`, `RestSiteBackgroundPath`, `MapTopBgPath`, `MapMidBgPath`, `MapBotBgPath`, `ChestSpineResourcePath`, `BackgroundLayersDirectoryPath` |
| Monster | `MonsterAssetProfile` | `VisualsScenePath` |
| Encounter | `EncounterAssetProfile` | `EncounterScenePath`, `BackgroundScenePath`, `BackgroundLayersDirectoryPath`, `BossNodeSpinePath`, `ExtraAssetPaths`, `MapNodeAssetPaths`, `RunHistoryIconPath`, `RunHistoryIconOutlinePath` |
| Event | `EventAssetProfile` | `LayoutScenePath`, `InitialPortraitPath`, `BackgroundScenePath`, `VfxScenePath` |
| Ancient Event Presentation | `AncientEventPresentationAssetProfile` | `MapIconPath`, `MapIconOutlinePath`, `RunHistoryIconPath`, `RunHistoryIconOutlinePath`, `StageProcedural` (`AncientEventStageProceduralVisualSet`) |
| Rest Site Option | `RestSiteOptionAssetProfile` | `IconPath` |
| Timeline Epoch | `EpochAssetProfile` | `PackedPortraitPath`, `BigPortraitPath` |
| Character | `CharacterAssetProfile` | Grouped `Scenes`, `Ui`, `Vfx`, `Spine`, `Audio`, `Multiplayer`, `VisualCues`, `WorldProceduralVisuals`, and vanilla relic/potion/card visual overrides |

::: tip Explicit Mod Paths vs. ContentAssetProfiles
Use `ContentAssetProfiles.*(...)` (such as `ContentAssetProfiles.FromVanillaActId("hive")`) only when intentionally borrowing base-game folder or atlas conventions. These helpers do not infer mod paths from model IDs—for mod-owned artwork, explicit `res://<modid>/...` paths are clearer and easier to audit.
:::

## Character Profiles & Placeholder Resolution

`CharacterAssetProfile` groups character assets by responsibility so partial profiles stay readable and merge cleanly:

```csharp
using Godot;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Content;

public sealed class PyromancerCharacter
    : ModCharacterTemplate<PyromancerCardPool, PyromancerRelicPool, PyromancerPotionPool>
{
    // Borrow missing slots from Ironclad during prototyping; set to null once all art is complete.
    public override string? PlaceholderCharacterId => CharacterAssetProfiles.DefaultPlaceholderCharacterId;

    public override CharacterAssetProfile AssetProfile => new()
    {
        Scenes = new()
        {
            VisualsPath = "res://my_mod/scenes/characters/pyromancer_visuals.tscn",
            EnergyCounterPath = "res://my_mod/scenes/ui/pyromancer_energy_counter.tscn",
        },
        Ui = new()
        {
            IconTexturePath = "res://my_mod/images/character/top_icon.png",
            CharacterSelectIconPath = "res://my_mod/images/character/select_icon.png",
            CharacterSelectBgPath = "res://my_mod/images/character/select_bg.png",
            MapMarkerPath = "res://my_mod/images/character/map_marker.png",
        },
        Vfx = new(
            TrailStyle: new(
                OuterTrailModulate: Colors.OrangeRed,
                InnerTrailModulate: Colors.Gold)),
        Audio = new()
        {
            AttackSfx = "event:/my_mod/pyromancer_attack",
            CastSfx = "event:/my_mod/pyromancer_cast",
        },
        VanillaRelicVisualOverrides =
        [
            new(CharacterOwnedVanillaRelicModelId.YummyCookie, new RelicAssetProfile(
                IconPath: "res://my_mod/images/relics/pyromancer_cookie.png")),
        ],
    };
}
```

### How Placeholder Merging Works

`ModCharacterTemplate<TCardPool, TRelicPool, TPotionPool>` resolves its effective profile via `CharacterAssetProfiles.Resolve(AssetProfile, PlaceholderCharacterId)`:

1. `PlaceholderCharacterId` defaults to `CharacterAssetProfiles.DefaultPlaceholderCharacterId` (`"ironclad"`). Built-in presets also exist for `Ironclad()`, `Silent()`, `Defect()`, `Regent()`, and `Necrobinder()`.
2. `CharacterAssetProfiles.Merge(fallback, profile)` fills only `null` fields from the fallback profile while keeping every explicitly provided field—including nested records and keyed vanilla relic/potion/card override arrays.
3. For `Scenes.VisualsPath`, `Scenes.MerchantAnimPath`, `Scenes.RestSiteAnimPath`, `Ui.IconPath`, and `Ui.CharacterSelectBgPath`, RitsuLib accepts either a `PackedScene` (`.tscn`) or a `Texture2D` (`.png`) directly.

## External Overrides & Runtime Visual Reloads

When you need to reskin base-game or third-party models that do not subclass RitsuLib templates, use the external override registries:

#### Non-Card & Deck View

```csharp
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

// Replace a vanilla relic icon without subclassing it.
ExternalAssetOverrideRegistry.RegisterRelicIconPathProvider(
    "my_mod:burning_blood_alt",
    relic => relic.Id.Entry == "BURNING_BLOOD"
        ? "res://my_mod/images/relics/burning_blood_alt.png"
        : null);

// Restyle a base-game card pool's deck-view toolbar.
CardPoolDeckViewStyleRegistry.RegisterProvider(
    "my_mod:ironclad_deck_style",
    pool => pool.Id.Entry == "IRONCLAD"
        ? new CardPoolDeckViewStyle { UpgradePreviewLabelColor = Godot.Colors.Gold }
        : null);
```

#### Card Materials & Live Reload

```csharp
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

// Attach a dynamic material provider to any matching card or pool.
ExternalCardMaterialOverrideRegistry.RegisterFrameProvider(
    "my_mod:foil_cards",
    card => ShouldUseFoil(card) ? foilMaterial : null);

// When a model's own AssetProfile changes dynamically at runtime, refresh active nodes.
cardModel.RequestVisualReload();
relicModel.RequestVisualReload();
```

`RuntimeAssetReloadExtensions.RequestVisualReload()` is available for `CardModel`, `RelicModel`, `PotionModel`, `PowerModel`, and `OrbModel`, queueing a refresh for live UI/combat nodes matching the model reference or `ModelId`. For full character reskins (vanilla or mod characters), register a `CharacterAssetReplacementRegistrationEntry` through your content pack.

## Missing Paths & Release Checks

Before applying any path-based override, RitsuLib verifies both resource existence and expected Godot resource type (`Texture2D`, `CompressedTexture2D`, `PackedScene`, `Material`, or `Resource`):

- **Missing or wrong-type resource**: RitsuLib logs a warning identifying the model, property name, and path, then skips the override so the base-game value or fallback stays active.
- **Invalid direct `Material`**: If a code-created `Material` throws or fails `GodotObject.IsInstanceValid(...)`, RitsuLib logs a warning and falls back safely.

::: warning Treat Character Path Warnings as Release Blockers
Cards and relics degrade gracefully to placeholders or vanilla icons, but character visuals and world scenes have far fewer safe fallbacks. Before shipping, set `PlaceholderCharacterId => null` (or verify every visible character slot is overridden) and inspect `godot.log` for zero `[Assets]` warnings.
:::
