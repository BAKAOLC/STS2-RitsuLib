---
title: "Debug Console, DevTools & Live Log Viewer"
description: "Stream live game and framework logs in your browser, use RitsuLib's dev-console commands and autocomplete API, extend the visual developer dock, and export diagnostic bundles."
---

# Debug Console, DevTools & Live Log Viewer

RitsuLib ships an integrated developer operations toolkit covering live log streaming in the browser, enhanced Slay the Spire 2 developer console commands and autocomplete, an extensible visual developer-tools dock, and one-click diagnostic exports for issue reports.

## Browser-Based Live Debug Log Viewer

When tailing `godot.log` on disk is too slow — or when you want a searchable live stream on a second monitor or another device on your local network — RitsuLib hosts a lightweight HTTP + Server-Sent Events (SSE) log viewer for the active game session.

### Architecture & Non-Blocking Guarantees

- **Captured sources**: Mirrors both RitsuLib framework logs and Godot/game logger callbacks into one unified timeline.
- **Bounded non-blocking pipeline**: Incoming records enter a bounded lock-free queue (default `4096` events, clamped `256`–`100000`) drained by a background worker into an in-memory ring buffer (default `10000` events, clamped `512`–`100000`). If logging bursts outpace the worker, excess records increment a `dropped` counter instead of stalling the game thread.
- **Persistent files stay untouched**: Always keep normal file logs (`godot.log`) for post-crash attachments and bug reports; treat the browser viewer as your live inspection window.

### Enabling, Opening & Port Overrides

Configure the viewer from **RitsuLib → Developer tools → Debug log viewer**, or open it immediately from the dev console:

```text
openlogviewer
```

| Setting / Launch Option | Default | Behavior |
| :--- | :--- | :--- |
| **Open browser automatically** (`debug_log_viewer_auto_open`) | Off | Waits 3 seconds after viewer startup; opens the system browser if no client has connected yet. |
| **Allow LAN access** (`debug_log_viewer_lan_access`) | Off (`127.0.0.1`) | Binds to all network interfaces (`0.0.0.0`) so devices on the same LAN can connect via tokenized URLs. Applies on next launch. |
| **Viewer port** (`debug_log_viewer_port`) | `18742` | Preferred HTTP port (`1`–`65535`). If busy, RitsuLib tries up to `20` consecutive fallback ports (`debug_log_viewer_port_fallback_count`). Applies on next launch. |
| `--ritsulib-log-viewer-port=<port>` | — | Launch argument overriding the configured port for the current process (alias: `--ritsulib-debug-log-viewer-port`). Sets fallback count to `0` unless overridden too. |
| `--ritsulib-log-viewer-port-fallback-count=<n>` | — | Launch argument overriding the fallback port probe count (`0`–`100`; alias: `--ritsulib-debug-log-viewer-port-fallback-count`). |

::: warning Treat LAN URLs as Session Secrets
Use default loopback mode (`127.0.0.1`) for normal solo development. Enable **Allow LAN access** only when a second device or teammate on the same local network genuinely needs access. All viewer endpoints require the session access token (`debug_log_viewer_access_token`); never paste tokenized LAN URLs into public issue trackers or screenshots.
:::

### Built-In Viewer Endpoints

Every route except static viewer assets validates the access token query parameter before responding:

| Route | Format | Purpose |
| :--- | :--- | :--- |
| `/` | HTML | Serves the bundled interactive log viewer web UI. |
| `/api/status` | JSON | Session metadata, process ID, bound URLs, connected client count, ring buffer usage, queue depth, and dropped count. |
| `/api/history` | JSON | Snapshot of recent records from the in-memory ring buffer. |
| `/api/events` | `text/event-stream` | Live Server-Sent Events stream pushing each new log record as JSON. |

## Built-In Developer Console Commands

RitsuLib registers two top-level console commands (`OpenLogViewerConsoleCmd` and `RitsuLibConsoleCmd`):

| Command | Availability | Purpose |
| :--- | :--- | :--- |
| `openlogviewer` | Always available | Opens the active session's live debug log viewer in the system browser. |
| `ritsulib selfcheck run` | Always available | Runs framework self-checks and writes a timestamped diagnostics zip bundle. |
| `ritsulib selfcheck open-output` | Always available | Opens the configured self-check output directory in the OS file explorer. |
| `ritsulib settings open <modId> [pageId] [sectionId] [entryId]` | Always available | Deep-links directly to any visible mod, page, section, or entry in RitsuLib Mod Settings (with live tab completion). |
| `ritsulib debug <group> ...` | Opt-in (`developer_tools_enabled`) | Runs synchronized run/combat inspection and state-editing subcommands across `ui`, `inspect`, `pile`, `card`, `player`, `relic`, `potion`, `creature`, `monster`, `power`, `room`, `encounter`, and `event`. |

::: info Read-Only Commands & Run Integrity
On Slay the Spire 2 `0.113.0` and newer, `RitsuLibConsoleCmd` keeps `DebugOnly = false` so read-only diagnostics (`selfcheck`) and settings navigation (`settings open`) do not mark a run as debug-edited. State-mutating `ritsulib debug` actions remain disabled until explicitly enabled in **Developer tools** settings.
:::

## Dev Console UX Fixes & Autocomplete API

Under **RitsuLib → Developer tools**, RitsuLib includes three toggleable developer-console quality-of-life enhancements:

- **Console history navigation fix** (`dev_console_history_navigation_patch_enabled`, on by default): Replaces vanilla Up/Down history navigation with draft-preserving behavior so you do not lose half-typed commands.
- **Clear console input when hidden** (`dev_console_clear_input_on_visibility_change`, off by default): Optionally resets the input buffer when toggling console visibility.
- **Console autocomplete enhancements** (`dev_console_autocomplete_enhancements_enabled`, on by default): Enables localized title matching, appended localized display labels (` (Title)`), RitsuLib-owned ID suffix shorthand, custom mod pile names, ancient choices, and secondary resource IDs.

If your mod registers custom `AbstractConsoleCmd` commands, bind RitsuLib's autocomplete enhancements to specific argument slots through `DevConsoleAutocomplete.Register`:

```csharp
using STS2RitsuLib.Diagnostics.DevConsole;

public static class MyConsoleAutocomplete
{
    public static void Register()
    {
        // Argument 0: match mod/vanilla model IDs by localized title or RitsuLib suffix shorthand
        DevConsoleAutocomplete.Register(
            commandName: "mygive",
            argumentIndex: 0,
            enhancements: DevConsoleAutocompleteEnhancements.RitsuLibModEntryId);

        // Argument 1: include registered custom card piles with localized labels
        DevConsoleAutocomplete.Register(
            commandName: "mygive",
            argumentIndex: 1,
            enhancements: DevConsoleAutocompleteEnhancements.PileName);
    }
}
```

Available composite flags on `DevConsoleAutocompleteEnhancements` include `ModelEntryId`, `RitsuLibModEntryId`, `PileName`, `AncientChoice`, and `SecondaryResourceId`.

## Visual Developer Tools Dock & Custom Mod Pages

Enabling **Enable developer tools** (`developer_tools_enabled`, off by default) unlocks both the `ritsulib debug` commands and the visual **Developer tools workspace** (toggleable via `debug_tools_open_hotkey`, alongside a direct combat creature picker on `creature_picker_hotkey`). In multiplayer, hosts can optionally enable `developer_tools_allow_client_requests` to review and apply compatible client debug actions consistently.

Mods can register their own independently owned tabs inside the visual developer-tools dock without replacing built-in pages via `RitsuDebugToolsPageRegistry`:

```csharp
using Godot;
using STS2RitsuLib.Diagnostics.DebugTools;
using STS2RitsuLib.Settings;

public static class MyModDebugDockPage
{
    public static IDisposable Register()
    {
        return RitsuDebugToolsPageRegistry.Register(
            new RitsuDebugToolsPageDefinition(
                modId: "MyMod",
                id: "state-inspector",
                title: ModSettingsText.Literal("My Mod State"),
                contentFactory: BuildPageContent)
            {
                SortOrder = 200,
                PreferredWidthFraction = 0.55f,
                VisibleWhen = context => context.TargetPlayer != null,
            });
    }

    private static Control BuildPageContent(RitsuDebugToolsPageContext context)
    {
        var box = new VBoxContainer();
        box.AddChild(new Label
        {
            Text = $"Target player: {context.TargetPlayer?.Character.Id.Entry ?? "none"}",
        });

        var refresh = new Button { Text = "Refresh Workspace" };
        refresh.Pressed += context.RequestRefresh;
        box.AddChild(refresh);
        return box;
    }
}
```

Disposing the returned `IDisposable` handle unregisters only that exact page registration. Built-in page IDs under RitsuLib's mod ID are reserved and cannot be overwritten.

## Post-Mortem Diagnostics, Patch Dumps & Offline Log Inspection

When debugging crashes, cross-mod conflicts, or player bug reports after the game has closed, use RitsuLib's built-in export pages:

1. **Harmony patch dump** (**Developer tools → Harmony patch dump**): Writes a complete report of Harmony-patched methods and their prefixes, postfixes, transpilers, and finalizers (manually or once on first main-menu load).
2. **Self-check mode** (**Developer tools → Self-check mode** or `ritsulib selfcheck run`): Runs built-in framework audits and bundles the self-check report, Harmony patch dump, logs, saves, crash diagnostics, and runtime metadata into a single timestamped `.zip` archive.
