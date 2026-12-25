---
title: "Mod Settings & BaseLib Integration"
description: "Build declarative mod settings pages with typed bindings, host-surface rules, adaptive BaseLib Mod Configuration shortcuts, and RitsuLib's built-in About & resources page."
---

# Mod Settings & BaseLib Integration

RitsuLib provides a declarative, theme-aware mod settings framework that works from the main menu, the in-run pause menu, a global hotkey, and BaseLib's own Mod Configuration screen. Mods declare typed pages, sections, and bindings in C# without manually building Godot layout trees or managing save timing.

## Registering a Settings Page

Register settings pages from your mod initializer after registering your backing persistence models in `ModDataStore`. Each page is created through `RitsuLibFramework.RegisterModSettings`, which accepts your mod ID, a `ModSettingsPageBuilder` callback, and an optional `pageId` (defaulting to `modId`).

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

public static class MyModSettings
{
    public static void Register()
    {
        RitsuLibFramework.RegisterModSettings("MyMod", page => page
            .WithModDisplayName(ModSettingsText.Literal("My Mod"))
            .WithTitle(ModSettingsText.Literal("General"))
            .WithDescription(ModSettingsText.Literal("Configure gameplay and audio behavior."))
            .AddSection("general", section => section
                .WithTitle(ModSettingsText.Literal("General"))
                .AddToggle(
                    "enabled",
                    ModSettingsText.Literal("Enabled"),
                    ModSettingsBindings.Global<MySettings, bool>(
                        "MyMod",
                        "settings",
                        s => s.Enabled,
                        (s, value) => s.Enabled = value),
                    ModSettingsText.Literal("Enables My Mod features during runs."))
                .AddIntSlider(
                    "volume",
                    ModSettingsText.Literal("Volume"),
                    ModSettingsBindings.WithDefault(
                        ModSettingsBindings.Global<MySettings, int>(
                            "MyMod",
                            "settings",
                            s => s.Volume,
                            (s, value) => s.Volume = value),
                        () => 80),
                    minValue: 0,
                    maxValue: 100,
                    step: 5,
                    valueFormatter: value => $"{value}%")));
    }
}
```

Use child pages via `.AsChildOf(parentPageId)` and `.AddSubpage(...)` when a mod grows beyond a single screen. You can also control sidebar ordering with `.WithModSidebarOrder(int)`, `.WithSortOrder(int)`, or `RitsuLibFramework.RegisterModSettingsPageOrder(...)`.

For attribute-driven settings classes, RitsuLib also supports reflection registration via `RitsuLibFramework.RegisterModSettingsReflectionProvider<TProvider>()` using attributes such as `[ModSettingsPage]`, `[ModSettingsSection]`, `[ModSettingsToggle]`, `[ModSettingsIntSlider]`, and `[ModSettingsChoice]`.

### Deferred & Localized Text (`ModSettingsText`)

Never bake translated strings into registration time if your mod supports live locale switching. Use `ModSettingsText` factories so labels and descriptions re-resolve cleanly:

| Factory | Behavior |
| :--- | :--- |
| `ModSettingsText.Literal(text)` | Fixed non-localized string. |
| `ModSettingsText.I18N(i18n, key, fallback)` | Resolves from a RitsuLib `I18N` table with fallback. |
| `ModSettingsText.LocString(table, key, fallback)` | Resolves a vanilla or mod `LocString` table entry safely. |
| `ModSettingsText.Dynamic(resolver)` | Re-evaluates when settings bindings change (or specify exact bindings with `Dynamic(resolver, params IModSettingsBinding[])`). |
| `ModSettingsText.DynamicFullRefreshOnly(resolver)` | Re-evaluates only on full page refreshes (ideal for read-only summaries and button-driven status text). |

## Supported Controls

All controls are added through `ModSettingsSectionBuilder`.

| Control | Builder Method | Notes |
| :--- | :--- | :--- |
| Boolean toggle | `AddToggle` | Optional inline `visibleWhen` predicate. |
| Integer slider | `AddIntSlider` | Inclusive `[minValue, maxValue]`, positive `step`, optional formatter. |
| Floating slider | `AddSlider` | Uses `IModSettingsValueBinding<double>` with finite range and positive `step`. |
| Discrete / enum choice | `AddChoice`, `AddDynamicChoice`, `AddEnumChoice` | Supports `ModSettingsChoicePresentation.Stepper` (default) or `Dropdown`. |
| Color picker | `AddColor` | Serialized string (hex preferred); optional `editAlpha` and HDR `editIntensity`. |
| Single-line text | `AddString` | Optional placeholder, `maxLength`, and non-blocking `valueValidationVisual`. |
| Multiline text | `AddMultilineString` | Backed by a `TextEdit` with optional placeholder and `maxLength`. |
| Key / input bindings | `AddKeyBinding`, `AddInputBinding` | `AddKeyBinding` accepts `string` or `List<string>` (with `allowMultipleBindings: true`); `AddInputBinding` also captures Godot/STS2 `action:` tokens. |
| Action button | `AddButton` | `Action` or `Action<IModSettingsUiActionHost>` with `ModSettingsButtonTone` (`Normal`, `Accent`, `Danger`). |
| Editable list | `AddList<TItem>` | Reorderable items, custom item editor factory, optional collapsible cards and header accessories, and structured clipboard support. |
| Read-only display | `AddHeader`, `AddParagraph`, `AddInfoCard`, `AddImage`, `AddRuntimeHotkeySummary` | Rich-text blocks, texture previews, and live hotkey binding chips. |
| Navigation row | `AddSubpage` | Navigates to another registered `targetPageId` within the same mod. |
| Custom Godot control | `AddCustom` | Mounts a `Control` built from `Func<IModSettingsUiActionHost, Control>`. |

::: warning Keep Entry IDs Stable
Every section and entry ID participates in page/section clipboard envelopes, `ModSettingsNavigator` deep links, and UI refresh tracking. Avoid renaming published IDs after release.
:::

Use `AddDynamicChoice` whenever available options depend on runtime state or another setting. Its `optionsProvider` runs when the control is built, on settings UI refresh, and immediately before a dropdown opens. Returning an empty list temporarily disables the control without overwriting the stored binding value.

## Value Bindings & Composition

`ModSettingsBindings` provides factories and composable decorators for persisted, transient, and external settings stores:

| Binding Type / Factory | Use Case |
| :--- | :--- |
| `ModSettingsBindings.Global<TModel, TValue>(...)` | Field inside a `SaveScope.Global` model in `ModDataStore`. |
| `ModSettingsBindings.Profile<TModel, TValue>(...)` | Field inside a `SaveScope.Profile` model in `ModDataStore`. |
| `ModSettingsBindings.Create<TModel, TValue>(...)` | Explicit `SaveScope` binding (`ModSettingsValueBinding<TModel, TValue>`). |
| `ModSettingsBindings.InMemory<TValue>(...)` | Transient value for previews, tests, or non-persisted controls (`InMemoryModSettingsValueBinding<TValue>`). |
| `ModSettingsBindings.Callback<TValue>(...)` | Custom read/write/save delegates for third-party or legacy config files (`ModSettingsCallbackValueBinding<TValue>`). |
| `ModSettingsBindings.WithDefault(inner, defaultFactory)` | Enables **Reset to default** in context menus (`DefaultModSettingsValueBinding<TValue>`). |
| `ModSettingsBindings.Project(parent, dataKey, getter, setter)` | Projects a child field out of a larger composite binding (`ProjectedModSettingsValueBinding<TSource, TValue>`). |
| `ModSettingsBindings.WithAdapter(inner, adapter)` | Attaches an `IStructuredModSettingsValueAdapter<TValue>` (e.g. `ModSettingsStructuredData.Json<T>()` or `.List<T>()`) for deep cloning and clipboard copy/paste. |

```csharp
var rootBinding = ModSettingsBindings.Global<MySettings, MySettings>(
    "MyMod",
    "settings",
    model => model,
    (_, updated) => updated);

var volumeBinding = ModSettingsBindings.WithDefault(
    ModSettingsBindings.Project(
        rootBinding,
        "volume",
        model => model.Volume,
        (model, value) =>
        {
            model.Volume = value;
            return model;
        }),
    () => 80);
```

## Visibility, Enablement & Host Surfaces

RitsuLib tracks where the settings UI was opened via `ModSettingsHostSurface` flags (`MainMenu`, `RunPause`, `CombatPause`, `All`, `None`). Combine host-surface masks with runtime predicates so unsafe mid-combat edits are hidden or read-only while remaining inspectable:

```csharp
page
    .WithVisibleOnHostSurfaces(ModSettingsHostSurface.MainMenu | ModSettingsHostSurface.RunPause)
    .WithReadOnlyOnHostSurfaces(ModSettingsHostSurface.CombatPause)
    .AddSection("advanced", section => section
        .WithTitle(ModSettingsText.Literal("Advanced"))
        .WithVisibleWhen(() => MyModRuntime.IsInitialized)
        .AddToggle("experimental_mode", ModSettingsText.Literal("Experimental mode"), experimentalBinding)
        .AddButton("reset_cache", ModSettingsText.Literal("Reset cache"), ModSettingsText.Literal("Reset"), ResetCache)
        .WithEntryReadOnlyOnHostSurfaces("experimental_mode", ModSettingsHostSurface.CombatPause)
        .WithEntryVisibleWhen("reset_cache", () => MyModRuntime.ShowAdvancedOptions)
        .WithEntryEnabledWhen("reset_cache", () => MyModRuntime.CanResetCache));
```

- Page and section conditions use `WithVisibleWhen`, `WithEnabledWhen`, `WithVisibleOnHostSurfaces`, and `WithReadOnlyOnHostSurfaces`.
- Per-entry rules use `WithEntryVisibleWhen`, `WithEntryEnabledWhen`, and `WithEntryReadOnlyOnHostSurfaces` — they apply uniformly to every entry type, including buttons, lists, and read-only blocks.
- Context menu actions can be tailored with `WithMenuCapabilities(ModSettingsMenuCapabilities)` or `ConfigureEntryMenu(id, capabilities)`.

## In-Game Entry Points & Programmatic Navigation

In **RitsuLib → Core settings → RitsuLib interface language**, choose **Follow game** (the default) or a bundled language. This changes RitsuLib menus, notifications, file dialogs and diagnostics. The settings page updates immediately and remembers the choice across restarts. Game text and translations supplied by other mods keep their own language.

Players can reach registered settings pages through four built-in entry points:

1. **Main menu shortcut**: Displayed beneath the vanilla Patch Notes button (toggled by RitsuLib's `main_menu_mod_settings_button_enabled` setting). It also serves as a live framework health indicator — left-clicking opens Mod Settings (or Runtime Diagnostics if initialization halted), while right-clicking always opens the Runtime Diagnostics panel.
2. **Native Game Settings → General tab**: RitsuLib injects **Mod Settings (RitsuLib)** and **Open Logs Folder** rows into `NSettingsScreen`, keeping mod settings accessible both from the main menu and during active runs.
3. **Global hotkey**: Configurable via RitsuLib → **Core settings** → `settings_open_hotkey`, opening the independent settings center from anywhere in the game.
4. **Developer console & programmatic navigation**: Run `ritsulib settings open <modId> [pageId] [sectionId] [entryId]` in the dev console, or jump straight to any location from C# on the Godot main thread via `ModSettingsNavigator`:

```csharp
// Fire-and-forget deferred navigation (safe from button callbacks)
var queued = ModSettingsNavigator.RequestOpenByIds("MyMod", "MyMod", "general", "volume");

// Or await full visual navigation completion
var result = await ModSettingsNavigator.OpenByIdsAsync("MyMod", "MyMod", "general", "volume");
```

## Adaptive BaseLib Mod Configuration Integration

When **BaseLib** is installed alongside RitsuLib, both settings ecosystems interoperate automatically without requiring mod authors to maintain duplicate UIs:

- **BaseLib → RitsuLib mirroring**: RitsuLib automatically discovers BaseLib `ModConfig` registrations and exposes mirrored proxy pages inside the RitsuLib settings browser (`BaseLibMirrorSource`).
- **RitsuLib shortcuts inside BaseLib's Mod Configuration list**: When a player opens BaseLib's `NModConfigSubmenu`, RitsuLib appends a **RitsuLib Settings** section to the bottom of BaseLib's mod list containing RitsuLib itself plus every visible top-level mod registered natively in `ModSettingsRegistry`.
  - **Adaptive `PopulateModList` hooking**: Supports both BaseLib's filter-aware `PopulateModList(string filterText)` and legacy parameterless `PopulateModList()`, updating shortcuts live as the player types in BaseLib's search box (and opening the first matching RitsuLib shortcut on Enter when no BaseLib entries match).
  - **Constructor-adaptive `NModListButton` instantiation**: At runtime, RitsuLib inspects `BaseLib.Config.UI.NModListButton` constructors and selects the narrowest compatible overload taking a leading `string` label (supplying default values or `null` for optional/nullable trailing parameters). This seamlessly supports both legacy 1-argument and updated 2-argument BaseLib `NModListButton` constructors across BaseLib releases without compile-time coupling.
  - **Duplicate avoidance & assembly override**: Mods that only exist as BaseLib mirrors are omitted from the appended shortcut section by default to avoid duplicate buttons. You can explicitly force a mod's shortcut on or off via assembly metadata:

```csharp
using System.Reflection;

// Force-hide or force-show a specific mod in BaseLib's appended RitsuLib Settings list
[assembly: AssemblyMetadata("RitsuLib.BaseLibShortcut.Mod.MyMod.Enabled", "false")]
```

## Built-In "About & resources" Settings Page

RitsuLib registers a built-in **About & resources** child page (`about`) under the RitsuLib settings group so players and testers can verify their environment and reach official links in one click:

- **Framework information**: Live read-only summary displaying the RitsuLib version (including dev informational version when applicable), detected Slay the Spire 2 host version, active `Sts2ApiCompat` ABI baseline (including a forward-compatibility note when a newer game release intentionally runs on an unchanged ABI baseline), detected BaseLib version if installed, and MIT license information.
- **Official resources** (opened in the system browser via `OS.ShellOpen`):
  - **Documentation** (`https://sts2-ritsulib.ritsukage.com/`)
  - **Public telemetry dashboard** (`https://ritsulib-stats.ritsukage.com/`)
  - **Source repository (GitHub)** (`https://github.com/BAKAOLC/STS2-RitsuLib`)
  - **Releases & downloads**
  - **Issue tracker**
  - **Steam Workshop**
- **Troubleshooting shortcuts**: Direct buttons to open the **Runtime diagnostics** modal and the game's **Logs folder**.
