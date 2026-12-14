---
title: "Update Checks & Manifest Contract"
description: "Configure non-blocking update checks with the ritsulib.update.v1 manifest schema, Steam Workshop routing, generate-update-manifest.mjs, and main-menu toasts."
---

# Update Checks & Manifest Contract

RitsuLib provides a shared, non-blocking update-check pipeline used both by RitsuLib itself and by any mod that wants to notify manual/external-install players when a newer release is published—without blocking startup or hitting GitHub API rate limits.

## RitsuLib's Published Endpoint & Schema

RitsuLib's built-in updater (`RitsuLibUpdateCheckService`) fetches its own compact release manifest from this documentation site:

| Resource | URL |
| --- | --- |
| **Live RitsuLib update manifest** | `https://sts2-ritsulib.ritsukage.com/ritsulib-update.json` |
| **JSON Schema (Draft 2020-12)** | `https://sts2-ritsulib.ritsukage.com/ritsulib-update.schema.json` |
| **Manifest contract version** | `ritsulib.update.v1` |

```json
{
  "$schema": "https://sts2-ritsulib.ritsukage.com/ritsulib-update.schema.json",
  "schema": "ritsulib.update.v1",
  "latest_version": "1.2.0",
  "release_page_url": "https://github.com/BAKAOLC/STS2-RitsuLib/releases",
  "localized": {
    "eng": {
      "title": "RitsuLib update available",
      "message": "RitsuLib {latest_version} is available. Current version: {current_version}. Click to open the release page."
    },
    "zhs": {
      "title": "RitsuLib 有可用更新",
      "message": "RitsuLib {latest_version} 已发布。当前版本：{current_version}。点击打开发布页。"
    }
  }
}
```

::: warning Host Your Manifest Outside GitHub API / Raw GitHub
Do **not** point `ManifestUri` at `api.github.com` or `raw.githubusercontent.com`. Players in restricted networks frequently fail to reach raw GitHub endpoints, and GitHub API enforces aggressive IP rate limits. Host the tiny JSON file on your docs site, CDN, or mirror; `release_page_url` can still point to GitHub Releases or any download page you prefer.
:::

## The `ritsulib.update.v1` Manifest Contract

Every field in `ModUpdateCheckManifest` matches `ritsulib-update.schema.json`:

| Field | Required | Type | Behavior |
| --- | --- | --- | --- |
| `$schema` | Optional | URI string | Editor/tool JSON Schema reference (`https://sts2-ritsulib.ritsukage.com/ritsulib-update.schema.json`). |
| `schema` | Optional | Constant string | When present, **must** equal `"ritsulib.update.v1"` or the check returns `ModUpdateCheckStatus.InvalidData`. |
| `latest_version` | **Required** | Non-empty string | Semantic version compared against `CurrentVersion` (for example `1.2.3` or `v1.2.3-beta.1`). |
| `release_page_url` | Optional | `http`/`https` URI | Page opened when the player clicks the toast. Overrides `ModUpdateCheckOptions.ReleasePageUri` per release. |
| `title` | Optional | String | Fallback notification title when no matching `localized` entry exists. |
| `message` | Optional | String | Fallback notification body when no matching `localized` entry exists. |
| `localized` | Optional | Object map | Map of locale code → `{ "title": "...", "message": "..." }`. Supports STS2 codes (`eng`, `zhs`, etc.) and common aliases (`en`, `en-US`, `zh`, `zh-CN`), falling back to `eng`/`en` and then top-level `title`/`message`. |

### Template Placeholders & Runtime Limits

`title`, `message`, `localized[lang].title` / `message`, and `ModUpdateCheckOptions.ToastTitle` / `ToastBody` support three case-insensitive template tokens:

- `{display_name}` — trimmed `ModUpdateCheckOptions.DisplayName`
- `{current_version}` — trimmed `ModUpdateCheckOptions.CurrentVersion`
- `{latest_version}` — trimmed `latest_version` from the manifest

Built-in transport safeguards in `ModUpdateChecker`:

- **Payload limit:** Manifests larger than `512 KiB` (`MaxManifestBytes`) are rejected as `InvalidData`.
- **Timeout:** Defaults to `8 seconds` (`ModUpdateCheckOptions.Timeout`).
- **Schemes:** Both `ManifestUri` and `ReleasePageUri` must be absolute `http` or `https` URIs.
- **HTTP `304 Not Modified`:** Handled cleanly without surfacing an error.

## Automating Manifest Generation (`generate-update-manifest.mjs`)

To prevent `latest_version` from drifting out of sync with release metadata, RitsuLib generates `docs/public/ritsulib-update.json` during docs builds via `docs/scripts/generate-update-manifest.mjs`:

1. Reads `docs/ritsulib-update.template.json` (which holds `$schema`, `"schema": "ritsulib.update.v1"`, `release_page_url`, and localized templates with `"latest_version": ""`).
2. Reads the repository root `mod_manifest.json` and validates that `version` is a non-empty string.
3. Writes `docs/public/ritsulib-update.json` with `latest_version` populated from `mod_manifest.json`.

```js

const template = JSON.parse(await readFile(templatePath, 'utf8'));
const modManifest = JSON.parse(await readFile(modManifestPath, 'utf8'));

if (typeof modManifest.version !== 'string' || modManifest.version.trim().length === 0) {
  throw new Error('mod_manifest.json must contain a non-empty version string.');
}

const output = {
  ...template,
  latest_version: modManifest.version.trim(),
};

await mkdir(dirname(outputPath), { recursive: true });
await writeFile(outputPath, `${JSON.stringify(output, null, 2)}\n`, 'utf8');
```

Mod authors publishing a static site (Cloudflare Pages, Vercel, Netlify, or self-hosted CDN) can drop this exact script into their site's prebuild hook so every release automatically updates the hosted JSON manifest.

## Integrating Update Checks in Your Mod

Register your mod's update check during `[ModInitializer]` using `RitsuLibFramework.RegisterModUpdateCheck(...)`.

#### Standard External Manifest

```csharp
using STS2RitsuLib;

RitsuLibFramework.RegisterModUpdateCheck(new()
{
    ModId = ModEntry.ModId,
    DisplayName = "My Spire Mod",
    CurrentVersion = "0.1.0",
    ManifestUri = new("https://example.com/my-mod/update.json"),
    ReleasePageUri = new("https://example.com/my-mod/releases"),
});
```

#### Dual Distribution (Manual + Steam Workshop)

Wrap your options with `SkipModUpdateCheckWhenLoadedFromSteamWorkshop` and pass your mod's Workshop item ID. Local/manual installs check your external JSON manifest, while copies loaded from that exact Workshop item skip the external manifest and route through `SteamWorkshopUpdateCoordinator` instead.

```csharp
using STS2RitsuLib;

var options = RitsuLibFramework.SkipModUpdateCheckWhenLoadedFromSteamWorkshop(
    new()
    {
        ModId = ModEntry.ModId,
        DisplayName = "My Spire Mod",
        CurrentVersion = "0.1.0",
        ManifestUri = new("https://example.com/my-mod/update.json"),
        ReleasePageUri = new("https://example.com/my-mod/releases"),
    },
    typeof(ModEntry).Assembly,
    1234567890UL);

RitsuLibFramework.RegisterModUpdateCheck(options);
```

#### On-Demand Programmatic Check

Use `CheckForModUpdateAsync` (no UI) or `CheckForModUpdateAndToastAsync` (optional completion toast) when triggering a manual button in your own mod settings page:

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Updates;

ModUpdateCheckResult result = await RitsuLibFramework.CheckForModUpdateAsync(
    ModEntry.ModId,
    "My Spire Mod",
    "0.1.0",
    "https://example.com/my-mod/update.json",
    "https://example.com/my-mod/releases");

if (result.Status == ModUpdateCheckStatus.UpdateAvailable)
{
    ModEntry.Logger.Info($"New version {result.LatestVersion} available at {result.ReleasePageUri}");
}
```

## In-Game Update Notification Flow

All registered automatic update checks share RitsuLib's coordinated scheduler (`AutomaticUpdateCheckScheduler`) so multiple mods never flood network threads or interrupt combat:

1. **Early Non-Blocking Start**
   The scheduler starts on `EssentialInitializationStartingEvent` (with a fallback on `MainMenuReadyEvent`) and continues operating even if a startup error dialog appears (`NGameStartupErrorUpdateCheckPatch`), ensuring players can still learn about hotfixes that resolve startup breakage.

2. **Serialized Cycles & Global Interval**
   Registered checks run one by one on a background task using the global interval configured in RitsuLib settings. Disposing the `IDisposable` returned by `RegisterModUpdateCheck` unregisters the check cleanly.

3. **Combat-Room Deferral**
   When the player enables **defer update checks in combat**, any cycle that begins or enters an active combat room pauses at the next pending check and resumes automatically on `RoomExitedEvent`, `RunEndedEvent`, or `MainMenuReadyEvent`.

4. **Main-Menu Toast Deferral & Session Deduplication**
   When an automatic check finds a newer version, `UpdateCheckNotificationQueue.ShowWhenMainMenu(...)` holds the toast until the main menu is active. `UpdateCheckSessionHistory` records notified and logged `(ModId, LatestVersion)` pairs so the player sees at most one non-persistent info toast per version per session. Clicking the toast opens `release_page_url` (or `ReleasePageUri`) in the system browser via `OS.ShellOpen`.

5. **Dev Builds & Manual Checks**
   - RitsuLib dev builds (`9999.0.0-dev.*`) skip stable release manifest checks and display a one-time dev-build info notice.
   - Triggering **Check now** from RitsuLib settings runs immediately (routing to Steam Workshop when loaded from Workshop) and shows explicit completion feedback (`UpToDate`, `UpdateAvailable`, or `RequestFailed` / `InvalidData`).
