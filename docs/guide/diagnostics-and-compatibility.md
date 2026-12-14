---
title: "Diagnostics & Compatibility"
description: "STS2 API compatibility baselines, in-game diagnostics, self-check bundles, and release checks."
---

# Diagnostics & Compatibility

RitsuLib includes multi-version Slay the Spire 2 compatibility baselines, an in-game diagnostics panel, and exportable self-check reports to help mod authors and players isolate issues quickly.

## STS2 ABI Compatibility Baselines

`Sts2ApiCompat` targets represent **ABI compatibility baselines** (`host >= target`), not an exhaustive list of every minor game update. The table below is generated automatically from `build/RitsuLib.Compatibility.props`:

<CompatTable lang="en" />

At startup, RitsuLib selects the highest compatible baseline where `baseline <= hostGameVersion`. Running a newer ABI-compatible game release on the latest baseline is expected—new targets are only added when a game update introduces breaking API changes.

::: tip Checking active version info in-game
Open **Mod Settings → RitsuLib → About & resources** to view the active RitsuLib version, detected host game version, compatibility baseline, and shortcuts to diagnostics and logs.
:::

## Main-Menu Status Indicator & Diagnostics Panel

RitsuLib places a quick-access button on the main menu that reflects current runtime health:

| State | Meaning | Interaction |
| :--- | :--- | :--- |
| **Healthy** | Framework active with no recorded warnings or errors. | Left-click opens Mod Settings; right-click opens the Diagnostics Panel. |
| **Warning** | Framework active, but an optional feature degraded or a runtime issue was attributed. | Left-click opens Mod Settings; clicking the badge or right-clicking opens the Diagnostics Panel. |
| **Failed** | Critical framework initialization failed and framework patches were rolled back. | Left-click or right-click opens the Diagnostics Panel directly. |

Inside the **Diagnostics Panel**, you can:

- Inspect framework status, active version/baseline metadata, and any rollback summary;
- Review deduplicated errors and warnings along with suspected owning mods and Harmony patch context;
- Copy a path-sanitized diagnostic report to the clipboard, open the game log directory, or open the live log viewer when enabled.

## Patch Failure & Runtime Compatibility Behavior

- **Critical patch failures** halt RitsuLib execution and roll back framework-owned patches without disturbing unrelated mods' patches.
- **Optional feature failures** degrade only that optional feature and record a warning without preventing the rest of the framework from loading.
- **Runtime error attribution** runs locally (independent of telemetry settings) and surfaces high-confidence mod attribution for member/type load errors and unhandled exceptions.
- **C# `init`-only setter compatibility**: RitsuLib automatically preserves `modreq(IsExternalInit)` metadata when Harmony compiles wrappers for `init`-only setters (such as `CardPlay.set_Card`), preventing runtime `MissingMethodException` failures under mixed mod setups.

## Self-Check Bundles

When troubleshooting or preparing a release, you can export a self-check archive (`ritsulib_self_check_<timestamp>_<id>.zip`):

- **In-game settings**: **Mod Settings → RitsuLib → Developer Tools → Self-Check**
- **Developer console**:

```text
ritsulib selfcheck run
ritsulib selfcheck open-output
```

The bundle contains:

| File | Contents |
| :--- | :--- |
| `self_check_report.log` | Framework status, host version & compatibility baseline, per-mod content/keyword/asset/localization checks, and IL analysis. |
| `harmony_patch_dump.log` | Full dump of active Harmony Prefixes, Postfixes, Transpilers, and Finalizers. |
| Supporting logs | Collected game logs and diagnostic metadata for bug reports. |

When reporting bugs via [GitHub Issues](https://github.com/BAKAOLC/STS2-RitsuLib/issues) or email ([utsumabo@ritsukage.com](mailto:utsumabo@ritsukage.com)), attach the **original `godot.log`** or this self-check `.zip` archive directly—do **not** submit AI-summarized recaps in place of raw logs, as they discard the details needed for diagnosis.

## Common Warnings & Pre-Release Checklist

| Area | Typical Cause |
| :--- | :--- |
| Content registration | Registering models after `ModelDb.Init` freezes, duplicate registrations, or `ModelId.Entry` conflicts. |
| Asset paths | A configured `res://` path does not exist and fell back to a placeholder or vanilla asset. |
| Localization | Missing keys in game localization tables or `I18N` sources. |
| Timeline / Unlocks | Unlocks referencing an unregistered epoch or character after registration freeze. |
| Patching | Target method missing, ambiguous overload, or patch type without Harmony methods. |
| Audio | Unresolved FMOD bank, event path, GUID mapping, bus, or local audio file. |

::: info Debug compatibility mode
RitsuLib's Debug compatibility mode provides fallback cushions during development. Disable it during final release testing to verify strict vanilla behavior.
:::

### Pre-Release Checklist

1. Build against your target `Sts2ApiCompat` baseline (defaults to the latest declared baseline).
2. Test starting a new run, saving, and reloading an existing run.
3. If using `SaveScope.Profile`, switch save profiles to verify isolation.
4. Check every shipped locale and open all settings pages from both the main menu and pause menu.
5. Verify the main-menu RitsuLib status indicator remains healthy (`0` errors, `0` warnings).
