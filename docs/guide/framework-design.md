---
title: "Architecture & Concepts"
description: "Understand RitsuLib's modular runtime layers, bootstrap and freeze ordering, registries vs. scaffolding, and core terminology."
---

# Architecture & Concepts

RitsuLib is structured so most mods interact with a small, high-level API surface while the framework handles multi-version game ABI isolation, patch ordering, registration freezing, and diagnostics underneath.

## Modular Runtime Layers

At runtime, RitsuLib deploys as a thin loader plus a validated multi-version module bundle. The loader selects the highest compatible game ABI baseline `<= host` once at startup and verifies SHA-256 checksums and assembly version parity before running framework code.

<FileTree :lines='["- mods/STS2-RitsuLib/","  - **STS2-RitsuLib.dll** # Thin loader (STS2RitsuLib.Loader.Bootstrap)","  - **mod_manifest.json** # Manifest (id: \"STS2-RitsuLib\")","  - **ritsulib-variants.manifest** # Schema v2 manifest with SHA-256 module hashes","  - **RitsuLib.References.props** # MSBuild helper for local directory references","  - shared/ # ABI-stable assemblies shared across baselines","    - STS2-RitsuLib.Shared.dll","    - STS2-RitsuLib.Ui.dll","    - STS2-RitsuLib.Settings.dll","  - compat/ # Game-version-specific runtime + API facade per baseline","    - <baseline>/","      - STS2-RitsuLib.Runtime.dll","      - STS2-RitsuLib.dll"]' />

### Public API Layers

RitsuLib organizes its public namespaces around what a mod author is building rather than internal engine mechanics:

| Layer | Namespaces | Role |
| --- | --- | --- |
| **Core Facade** | `STS2RitsuLib` (`RitsuLibFramework`) | Shared entry points for logging, content packs, patchers, lifecycle events, data stores, settings, and update checks. |
| **Authoring Scaffolding** | `STS2RitsuLib.Scaffolding.*`, `STS2RitsuLib.Interop.AutoRegistration` | Model templates (`ModCardTemplate`, `TypeListCardPoolModel`, `ModCharacterTemplate`), fluent `ModContentPackBuilder`, and `[Register*]` CLR attributes. |
| **Per-Mod Registries** | `STS2RitsuLib.Content`, `Keywords`, `CardTags`, `CardPiles`, `Timeline`, `Unlocks`, `TopBar` | Deterministic, mod-owned registries that validate collisions and freeze cleanly before `ModelDb.Init`. |
| **Persistence & Run Data** | `STS2RitsuLib.Data`, `STS2RitsuLib.Utils.Persistence`, `STS2RitsuLib.RunData`, `STS2RitsuLib.Saves` | Scoped JSON storage (`Global`, `Profile`, `InMemory`), schema migrations, `RunSavedData` multiplayer sync, and raw progress preservation. |
| **Networking & Multiplayer** | `STS2RitsuLib.Networking.*` | Sidecar messaging, managed queued actions, message tail extensions, and `RitsuLibNetChecksums` custom combat checksums. |
| **Patching & Compat** | `STS2RitsuLib.Patching.*`, `STS2RitsuLib.Compat` | `ModPatcher`, `IPatchMethod`, IL rewriters, critical vs. optional patch isolation, and cross-version game shims. |
| **UI, Audio & Runtime Helpers** | `STS2RitsuLib.Settings`, `STS2RitsuLib.Ui.*`, `STS2RitsuLib.Audio`, `STS2RitsuLib.RuntimeInput`, `STS2RitsuLib.Updates` | Player settings pages (with BaseLib mirrors), shell theme, toasts/overlays, FMOD/audio helpers, hotkeys, and update checks. |

## Bootstrap & Freeze Ordering

Understanding when RitsuLib initializes, applies patches, and freezes registries eliminates almost all load-order bugs.

1. **Loader Bootstrap (`STS2RitsuLib.Loader.Bootstrap.Initialize`)**
   Preloads Linux Harmony native libraries when required, reads `ritsulib-variants.manifest`, selects the highest compatible `compat/<target>` baseline `<= host`, verifies module hashes and versions, installs `ModuleAssemblyResolver`, loads `shared/` and `compat/` assemblies, registers RitsuLib's Godot scripts, and invokes `RitsuLibFramework.Initialize()`.

2. **Pre-Patch & Compatibility Shims**
   Starts `StartupModListLogger` and `RuntimeExceptionDiagnostics`, prepares asset-inlining protection, installs Harmony guards (`HarmonyPatchAllTypeLoadGuard`, `HarmonyInitSetterCompat`, `HarmonyRuntimeCompat`), loads RitsuLib's settings store and debug log pipeline, registers built-in discovery/localization/token providers, and publishes `FrameworkInitializingEvent`.

3. **Framework Patch Application (`PatchAllRequired`)**
   Registers and applies all `FrameworkPatcherArea` patchers. If a **critical** patch fails, RitsuLib marks `IsExecutionHalted = true`, cleans up transient networking state, rolls back owned patches safely, marks the mod failed in `ModManager`, and installs a minimal main-menu failure indicator so diagnostics remain accessible.

4. **Runtime Services & `FrameworkInitializedEvent`**
   Initializes card-pile and secondary-resource persistence, hotkeys, overlay host, toast service, diagnostic alert coordinator, `RuntimeDetourCompatibilityScanner`, Steam Workshop update coordinator, and `RitsuLibUpdateCheckService`. Publishes `FrameworkInitializedEvent`.

5. **Mod Initialization Window**
   Dependent mods execute their `[ModInitializer]` methods—calling `ModTypeDiscoveryHub.RegisterModAssembly(...)`, creating content packs, subscribing to lifecycle events, registering settings pages, and applying their own `ModPatcher` instances.

6. **Registry Freeze & `ModelDb.Init` (`ModelRegistryLifecyclePatch`)**
   Immediately before `ModelDb.Init` runs:
   - Deferred content packs flush in deterministic mod-ID order.
   - `ModContentRegistry`, `ModKeywordRegistry`, `ModCardTagRegistry`, `ModCardPileRegistry`, `ModTimelineRegistry`, `ModEpochGatedContentRegistry`, and `ModUnlockRegistry` all **freeze**.
   - `RegistrationConflictDetector` checks for `ModelId` collisions, `ReflectionHelper.ModTypes` refreshes, dynamic models are injected, and `ModelRegistryInitializingEvent` is published.
   - Immediately after `ModelDb.Init`, RitsuLib runs `ValidateFrozenRegistrations` (logging any unresolved references via `RegistrationFreezeDiagnostics`), warms caches, and publishes `ModelRegistryInitializedEvent`.

7. **Main Menu Ready (`MainMenuReadyEvent`)**
   Refreshes the `ModManager` attribution snapshot, logs the startup audit summary, prewarms mirrored mod settings pages (including BaseLib integration), and triggers optional once-per-session Harmony patch dumps or self-check bundles.

::: warning Respect the Freeze Boundary
Once `ModelDb.Init` begins, all content, keyword, tag, pile, timeline, and unlock registries reject further writes. Always register content inside `[ModInitializer]` (via attributes, `CreateContentPack`, or direct registry calls) rather than from UI callbacks or late lifecycle events. Similarly, register custom multiplayer checksums via `RitsuLibNetChecksums.Register` during `[ModInitializer]` or `ModsLoadedEvent`, before multiplayer negotiation or run startup freezes the checksum manifest.
:::

## Choosing an Entry Point: Scaffolding vs. Registries

Most mods only need five entry points on `RitsuLibFramework`:

| Need | Preferred Entry Point |
| --- | --- |
| Register models, keywords, tags, piles, epochs, unlocks, and top-bar buttons | `[Register*]` attributes or `RitsuLibFramework.CreateContentPack(modId)` |
| Patch game methods safely | `RitsuLibFramework.CreatePatcher(modId, patcherName)` |
| React to game timing | `RitsuLibFramework.SubscribeLifecycle<TEvent>(...)` |
| Store mod or run data | `RitsuLibFramework.BeginModDataRegistration(modId)`, `GetDataStore(modId)`, `GetRunSavedDataStore(modId)` |
| Add player-facing settings UI | `RitsuLibFramework.RegisterModSettings(modId, configure)` |

### When to Prefer Scaffolding vs. Direct Registries

| Approach | Best For | Examples |
| --- | --- | --- |
| **Scaffolding & Attributes** | Standard content authoring where definitions stay co-located with model classes and sensible defaults/fallbacks are desired. | `ModCardTemplate`, `TypeListCardPoolModel`, `ModCharacterTemplate`, `[RegisterCard(typeof(MyPool))]`, `ModContentPackBuilder`. |
| **Direct Per-Mod Registries** | Conditional runtime registration, data-driven/manifest-style registration arrays, or shared helper libraries used by multiple mods. | `GetContentRegistry(modId)`, `GetKeywordRegistry(modId)`, `GetCardTagRegistry(modId)`, `GetCardPileRegistry(modId)`, `GetTimelineRegistry(modId)`, `GetUnlockRegistry(modId)`. |

## Terminology

| Term | Meaning |
| --- | --- |
| **Mod ID (`modId`)** | The manifest `id` of the owning mod (for example `MyMod` or `my-spire-mod`). RitsuLib uses it to scope stable IDs, loggers, persistence directories, and patcher Harmony IDs. |
| **Model** | Any game `AbstractModel` subtype: card, relic, potion, character, event, act, encounter, monster, power, orb, enchantment, affliction, achievement, or model capability. |
| **Pool** | A game pool model (`CardPoolModel`, `RelicPoolModel`, `PotionPoolModel`). Cards, relics, and potions belong to a pool. |
| **Content Pack** | A fluent batch created via `RitsuLibFramework.CreateContentPack(modId)` (`ModContentPackBuilder`) that applies registrations across multiple registries in one readable unit. |
| **Registry** | A per-mod registration facade such as `ModContentRegistry`, `ModKeywordRegistry`, `ModCardTagRegistry`, `ModCardPileRegistry`, `ModTimelineRegistry`, or `ModUnlockRegistry`. |
| **Scaffolding** | High-level base templates (`ModCardTemplate`, `ModCharacterTemplate`, etc.) and declarative attributes that eliminate boilerplate and wire safe asset fallbacks automatically. |
| **Public Entry** | The deterministic `ModelId.Entry` string generated for RitsuLib-managed models. It also serves as the localization key stem for titles and descriptions. |
| **Owned ID** | An identifier prefixed with the owning mod's normalized ID (for example `MY_MOD_KEYWORD_BURNING`). Always prefer owned IDs over flat global IDs to prevent cross-mod collisions. |
| **Lifecycle Event** | A strongly typed event subscribed through `RitsuLibFramework.SubscribeLifecycle<TEvent>(...)` covering framework, `ModelDb`, game/menu, profile, run, and combat phases. |
| **Replayable Event** | A lifecycle event cached by RitsuLib and immediately replayed to late subscribers (unless `replayCurrentState: false` is passed) when the phase has already occurred. |
| **Save Scope** | Storage isolation level for `ModDataStore`: `Global` (shared across profiles), `Profile` (bound to the active save slot), or `InMemory` (non-persistent). Per-run save state uses `RunSavedData` (`GetRunSavedDataStore`). |
| **Freeze Boundary** | The cutoff immediately before `ModelDb.Init` where RitsuLib locks registries and validates collisions and model references. |
| **ABI Baseline (`Sts2ApiCompat`)** | An API-breaking Slay the Spire 2 release baseline. Newer ABI-compatible game releases automatically run on the highest compatible baseline `<= host`. |

### Naming & Stem Normalization Rules

RitsuLib normalizes public entry stems to `UPPER_SNAKE_CASE`. Non-alphanumeric separators collapse into `_`, and camelCase / PascalCase boundaries are split automatically:

| Input | Normalized Stem |
| --- | --- |
| `MyMod` | `MY_MOD` |
| `my-spire-mod` | `MY_SPIRE_MOD` |
| `StarterRelic` | `STARTER_RELIC` |

Default generated model entry format:

```text
<MODID>_<CATEGORY>_<TYPENAME>
```

Owned non-model identifiers follow the same pattern with a fixed middle segment: `KEYWORD`, `CARDTAG`, `CARDPILE`, or `TOPBARBUTTON` (for example `MY_MOD_KEYWORD_BURNING`).

::: warning Use PascalCase for CLR Model Type Names
Avoid all-uppercase class names such as `TESTCARD`. Vanilla name-splitting code outside RitsuLib's fixed-entry overrides can split consecutive capitals into mangled stems like `T_ES_TC_AR_D`. Prefer `TestCard`, and write acronyms in PascalCase (`UrlParser` instead of `URLParser`).
:::
