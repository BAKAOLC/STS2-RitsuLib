---
title: "UI Shell, Themes & Runtime Controls"
description: "Build consistent in-game UI with RitsuLib Shell themes (v2 .theme.json), module theme scopes, standardized UI layers, modals, toasts, runtime hotkeys, top-bar buttons, and custom card piles."
---

# UI Shell, Themes & Runtime Controls

Beyond settings screens, RitsuLib provides a complete runtime UI toolkit so mods can render overlays, dialogs, toasts, hotkeys, top-bar actions, and custom card piles that match the active shell theme and stack cleanly with native Slay the Spire 2 screens.

## Shell Theme Engine

RitsuLib's settings center, modals, file dialogs, catalog browsers, and toasts resolve colors, typography, spacing, and component states from an immutable `RitsuShellTheme` snapshot published by `RitsuShellThemeRuntime`.

Most mods should simply consume the active theme snapshot rather than hardcoding hex colors. Add a custom theme or module scope only when your UI needs its own visual identity across multiple custom controls.

### Streamlined v2 `.theme.json` Format

Built-in themes (`default`, `ocean`, `forest`, `amethyst`, `oled`, `paper`, `sakura`, `terracotta`, `warm`, plus `-rounded` variants) use the v2 JSON schema (`schemas/ui/shell/v2/schema.json`). Themes can inherit from another theme and override only semantic palette tokens — legacy v1 W3C Design Tokens (`$value` / `$type`) remain supported for backward compatibility.

```json
{
  "$schema": "https://raw.githubusercontent.com/BAKAOLC/STS2-RitsuLib/main/schemas/ui/shell/v2/schema.json",
  "themeFormatVersion": 2,
  "themeVersion": 1,
  "id": "my-midnight",
  "displayName": "My Midnight",
  "inherits": "default",
  "palette": {
    "canvas": "#101F28",
    "sidebar": "#0B171F",
    "panel": "#172C36",
    "accent": "#70D8DF",
    "accentHover": "#A5F0EF",
    "primary": "#EAF7F8",
    "body": "#D3E8EB"
  }
}
```

::: tip Live Disk Editing & Hot Reload
On first load, RitsuLib extracts bundled `.theme.json` files into the global shell themes directory (`RitsuShellThemePaths.GetShellThemesDirectoryVirtual()`). From RitsuLib → **Core settings**, players and theme authors can open the themes folder, edit `.theme.json` files live, reload themes from disk (preserving the last valid snapshot if JSON syntax breaks), or restore built-in defaults.
:::

### Registering Themes, Module Scopes & Live Bindings

Use `RitsuShellThemeCatalog` to register bundled global or module-scoped themes from JSON, `RitsuShellThemeRuntime.RegisterModTokens` to supply custom mod default tokens, and `RitsuShellThemeBinding.Attach` to keep Godot controls synchronized without memory leaks:

```csharp
using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

public sealed partial class MyThemedPanel : PanelContainer
{
    private RitsuShellThemeBinding? _themeBinding;

    public override void _Ready()
    {
        // Optionally isolate a mod's UI into its own theme scope
        // (defaults to RitsuShellThemeScope.FollowShellThemeId)
        var scope = RitsuShellThemeRuntime.GetOrCreateModuleScope("MyMod");

        // Automatically subscribes on TreeEntered, unsubscribes on TreeExited,
        // deduplicates by SnapshotVersion, and defers updates to the main thread.
        _themeBinding = RitsuShellThemeBinding.Attach(
            this,
            scope,
            theme =>
            {
                AddThemeStyleboxOverride("panel", RitsuShellPanelStyles.CreateFramedPanel(theme));
            },
            applyImmediately: true);
    }
}
```

- Call `RitsuShellThemeCatalog.RegisterGlobalThemeJson(modId, json)` to contribute a theme to the global selector, or `RitsuShellThemeCatalog.RegisterModuleThemeJson(moduleId, json)` to keep a theme private to your module's `RitsuShellThemeScope`. Both return an `IDisposable` lease handle.
- `RitsuShellThemeBinding` guards against disposed, queued-for-deletion, detached, and pooled nodes (call `RebindForPool(...)` when recycling pooled rows).

## Standardized UI Layers, Overlays & Shared Primitives

To stop mod HUDs, workspaces, modals, and tooltips from fighting over arbitrary `CanvasLayer.Layer` numbers, RitsuLib defines standardized z-order bands in `RitsuUiLayer`:

| Constant | Layer | Intended Use |
| :--- | :--- | :--- |
| `BehindGame` / `GameRoot` | `-10` / `0` | Below-root backdrops and default game root canvas. |
| `CombatHud` | `4` | In-combat HUD overlays just above the combat scene. |
| `NativeDevConsole` | `10` | Reference layer for STS2's native developer console. |
| `CombatOverlay` | `20` | Combat-scoped floating overlays and tool windows. |
| `PersistentHud` | `30` | Run-wide or cross-screen persistent mod HUD panels. |
| `AboveCapstone` | `60` | Overlays that remain visible above capstone/map screens. |
| `ModWorkspace` | `80` | Large mod workspaces positioned beneath RitsuLib Mod Settings. |
| `Workspace` | `100` | RitsuLib Mod Settings and visual Developer Tools dock. |
| `Modal` .. `MaxModal` | `120` .. `127` | Nested modal dialogs managed by `RitsuModalHost`. |
| `BlockingProgress` | `128` | Blocking progress overlays (e.g. cloud sync / batch export). |
| `Dialog` / `Popup` | `132` / `148` | High-priority dialogs (`RitsuFileDialog`) and transient popovers/dropdowns. |
| `Toast` / `Tooltip` | `160` / `180` | Global toast notifications and structured rich tooltips. |
| `TopmostInspector` | `200` | Topmost diagnostics and UI inspectors. |

Use `RitsuUiLayerService.CreateLayer` to mount a managed `RitsuOverlayLayerHost` with automatic visibility rules (`RitsuOverlayVisibilityPolicy`) and built-in STS2 hover-tip routing:

```csharp
using STS2RitsuLib.Ui;
using STS2RitsuLib.Ui.Overlay;

var host = RitsuUiLayerService.CreateLayer(
    "MyModCombatHud",
    layer: RitsuUiLayer.CombatHud,
    policy: new RitsuOverlayVisibilityPolicy
    {
        CombatOnly = true,
        HideWhenCapstoneOpen = true,
        HideWhenWorkspaceOpen = true,
        HideWhenBlockingOverlayActive = true,
        HideDuringTransition = true,
    },
    registerHoverTips: true);

host.Root.AddChild(new MyThemedPanel());
```

RitsuLib also ships reusable themed shell widgets built on the same token system:

- **`RitsuModalHost`**: `ShowConfirm`, `ShowNotice`, and `OpenCustom` with nested stacking up to `RitsuUiLayer.MaxModal`, focus trapping, and `RitsuBlockingOverlayRegistry` integration.
- **`RitsuFloatingWindow`**: Draggable, eight-direction resizable floating window with saved/restored `RitsuFloatingWindowGeometry`.
- **`RitsuFileDialog`**: Themed filesystem picker supporting open-file, directory, and save modes, controller navigation, thumbnails, and persistent favorites.
- **`RitsuCatalogBrowser`**: Searchable virtualized catalog with single-choice filters and an optional detail pane.
- **`RitsuTooltipService` & `RitsuScrollContainer`**: Viewport-clamped rich tooltip cards on `RitsuUiLayer.Tooltip` and gutter-aware scroll containers with `RitsuScrollFollowState`.

## Toast Notifications

Use `RitsuToastService` for short, non-blocking runtime feedback that follows the active shell theme and player-configured anchor (`RitsuToastAnchor`), queue limits, and animation preset (`RitsuToastAnimationPreset`):

```csharp
using STS2RitsuLib.Ui.Toast;

// Quick one-shot notifications
RitsuToastService.ShowInfo("Settings saved.", "My Mod");
RitsuToastService.ShowWarning("Optional audio bank failed to load.", "My Mod");
RitsuToastService.ShowError("Required asset bundle is missing.", "My Mod");

// Tracked persistent toast with live body updates and explicit dismissal
var handle = RitsuToastService.ShowTracked(
    RitsuToastRequest.Info("Exporting data...", "My Mod")
        .Persistent());

handle.UpdateBody("Export complete.");
handle.ResetDuration(2.5d);

// Or close early from a cancellation path:
handle.Close();
```

Timed toasts automatically render a remaining-time progress bar; persistent toasts omit it unless you specify an explicit `ProgressFraction` (clamped between `0` and `1`).

## Runtime Hotkeys

Use `RuntimeHotkeyService` when a shortcut must remain active outside a settings page. It parses normalized chords (or Godot `action:` bindings via `RuntimeHotkeyService.ActionBinding`), suppresses triggers while typing in text controls or the dev console by default, and returns an `IRuntimeHotkeyHandle` supporting live rebinding:

```csharp
using STS2RitsuLib.RuntimeInput;

var handle = RuntimeHotkeyService.Register(
    "Ctrl+Shift+M",
    ToggleMyOverlay,
    new RuntimeHotkeyOptions
    {
        Id = "my_mod.toggle_overlay",
        DisplayName = "Toggle overlay",
        Description = "Shows or hides the My Mod status overlay.",
        Category = "My Mod",
        MarkInputHandled = true,
    });

// Rebind dynamically when your Mod Settings key-binding changes:
handle.TryRebind("Alt+M", out _);
```

- Pass an `IEnumerable<string>` to `RuntimeHotkeyService.Register` for multi-binding shortcuts.
- For controller / Steam Input integration, set `ExposeToSteamInput = true` with an `action:` binding and register the digital action through `RitsuSteamInputActionRegistry.RegisterAction(...)`.
- Expose editable bindings in Mod Settings using `AddKeyBinding` or `AddInputBinding`, and display read-only overviews with `AddRuntimeHotkeySummary`. Every registered hotkey is also listed automatically in RitsuLib's built-in **Registered hotkeys** settings page.

## Top-Bar Buttons

Add mod-owned action buttons alongside the vanilla deck button in `NTopBar` through a content pack (`TopBarButtonOwned`) or `ModTopBarButtonRegistry.For(modId).RegisterOwned(...)`:

```csharp
using STS2RitsuLib;
using STS2RitsuLib.TopBar;

RitsuLibFramework.CreateContentPack("MyMod")
    .TopBarButtonOwned("my_panel", new ModTopBarButtonSpec
    {
        IconPath = "res://MyMod/images/ui/my_panel.png",
        Order = 10,
        OnClick = context => context.ToggleCapstoneScreen(MyPanelScreen.Create(context.Player)),
        VisibleWhen = context => context.Player != null,
        IsOpenWhen = _ => MyPanelScreen.IsCurrentlyOpen,
        CountProvider = context => GetUnreadBadgeCount(context.Player),
    })
    .Apply();
```

- `TopBarButtonOwned("my_panel", ...)` derives a qualified global ID (such as `MYMOD_TOPBARBUTTON_MY_PANEL` via `ModContentRegistry.GetQualifiedTopBarButtonId`).
- Add `` `{id}.title` `` and `` `{id}.description` `` entries to `static_hover_tips.json` so the hover tip localizes cleanly.
- If you prefer attribute-based discovery, implement `IModTopBarButtonHandler` and annotate your class with `[RegisterOwnedTopBarButton]`.
- Keep `VisibleWhen`, `IsOpenWhen`, and `CountProvider` lightweight — they are evaluated during `_Process`. Returning a negative integer from `CountProvider` hides the count label.

## Custom Card Piles & Extra Hands

Custom card piles support headless combat storage, top-bar or bottom-corner buttons, and interactive `ExtraHand` card strips. An `ExtraHand` pile mounts interactive vanilla hand-card holders with hover zoom, keyword hover tips, controller focus, playable glow, and optional manual card play through the standard targeting, resource-payment, hook, action-queue, and destination-pile pipeline.

```csharp
using Godot;
using STS2RitsuLib;
using STS2RitsuLib.CardPiles;

RitsuLibFramework.CreateContentPack("MyMod")
    .CardPileOwned("archive", new ModCardPileSpec
    {
        Style = ModCardPileUiStyle.ExtraHand,
        Anchor = ModCardPileAnchor.AtCenter(new Vector2(260f, 520f)),
        CardShouldBeVisible = true,
        ExtraHand = new ModCardPileExtraHandSpec
        {
            Direction = ModExtraHandLayoutDirection.Vertical,
            Spacing = 86f,
            CardScale = Vector2.One * 0.55f,
            HoverScale = Vector2.One,
            ShowPlayableGlow = true,
            AllowCardPlay = true,
        },
    })
    .Apply();
```

- **Layout modes**: `ModExtraHandLayoutDirection.VanillaHand` (the default) reproduces the dynamic vanilla hand fan, rotation, hover lift, and neighbor displacement. Choose `Horizontal` or `Vertical` for linear spacing with `Spacing`, `CardScale`, and `HoverScale`.
- **Custom transforms & flights**: Provide `LayoutResolver`, `OnCardVisualCreated`, and `OnCardArrived` on `ModCardPileExtraHandSpec` for custom motion, and `FlightStartPositionResolver` / `FlightTargetPositionResolver` on `ModCardPileSpec` to redirect vanilla card-flight endpoints.
- **Manual-play semantics**: When an extra-hand card is manually played, RitsuLib temporarily bridges it through the backend vanilla hand so sealed vanilla `PlayCardAction` accepts it; canceling targeting or a queued action restores it to its source pile. Vanilla checks inspecting `PileType.Hand` during targeting therefore treat the card as a hand card, matching player expectations.
- **Stable stems & hover tips**: Keep local stems stable across releases and add `` `{pileId}.title` ``, `` `{pileId}.description` ``, and `` `{pileId}.empty` `` keys to `static_hover_tips.json`.
