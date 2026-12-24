---
title: "Telemetry, Public Stats & Self-Hosted Backends"
description: "Understand RitsuLib's opt-in privacy-first telemetry model, explore the public statistics dashboard, register mod applicants, and implement a compliant v1 ingest backend."
---

# Telemetry, Public Stats & Self-Hosted Backends

RitsuLib provides an explicit-consent telemetry framework that decouples consent management, local queueing, routing, and payload assembly from backend hosting. Players retain full per-mod and per-request control, RitsuLib's own aggregated usage statistics are published openly, and mod authors can point their own applicants at any self-hosted endpoint implementing the `v1` batch contract.

## Opt-In, Privacy-First Design

RitsuLib never transmits telemetry silently in the background:

1. **Zero transmission before consent**: While an applicant's consent state is `TelemetryConsentState.Unknown` or `TelemetryConsentState.Denied`, `ITelemetryClient` capture calls are no-ops and no outbound HTTP requests are sent.
2. **Non-intrusive first-main-menu review**: When one or more registered applicants have an undecided consent state (`Unknown`), `TelemetryConsentPromptCoordinator` shows a persistent notification toast on the main menu. Clicking it opens a review modal where the player can inspect every requested data category, customize individual requests or shared sources, or deny access entirely.
3. **Granular in-game control**: Players can revisit **RitsuLib → Telemetry** at any time to allow, partially configure, revoke, or manually retry queued uploads for each applicant. Clicking **Revoke** immediately marks the applicant `Denied` and purges all locally queued events for that applicant.
4. **Minimal built-in scope for RitsuLib itself**: RitsuLib's own built-in applicant requests only `basic_usage` (`TelemetryDataCategory.BasicUsage`): session start time, framework and game versions, build channel, OS platform, game language, and a locally generated random `anonymous_install_id`. It does not collect Steam IDs, save files, or run history unless another mod explicitly registers a request for those categories and the player grants it.

## Public Telemetry Statistics Dashboard

Aggregated, non-personal statistics collected from players who opt into RitsuLib's built-in `basic_usage` telemetry are published openly on the **Public telemetry dashboard**:

- **Live URL**: [https://ritsulib-stats.ritsukage.com/](https://ritsulib-stats.ritsukage.com/)
- **What it shows**: Aggregated version adoption (RitsuLib and Slay the Spire 2 versions), operating system platforms, active game languages, and coarse region distributions.

Players can also open the public dashboard directly from inside the game (launched via `OS.ShellOpen` in the system browser) from two built-in settings surfaces:

- **RitsuLib → Telemetry → Public statistics → Public telemetry dashboard** (`open_public_telemetry_dashboard`)
- **RitsuLib → About & resources → Official resources → Public telemetry dashboard** (`about_open_public_stats`)

## Registering a Mod Telemetry Applicant

Each mod that wants opt-in telemetry registers its own `TelemetryApplicant` pointing to its own fixed `ITelemetryAdapter` (`HttpJsonTelemetryAdapter`, `PostHogTelemetryAdapter`, `DisabledTelemetryAdapter`, or a custom implementation):

```csharp
using STS2RitsuLib.Settings;
using STS2RitsuLib.Telemetry;

public static class MyModTelemetry
{
    public static void Register()
    {
        TelemetryRegistry.RegisterApplicant(new TelemetryApplicant
        {
            ApplicantId = "author.my-mod",
            OwnerModId = "MyMod",
            DisplayName = "My Mod",
            Adapter = new HttpJsonTelemetryAdapter("https://telemetry.example.com/v1/ingest"),
            Requests =
            [
                TelemetryRequest.BasicUsage(
                    ModSettingsText.Literal("Mod version, game version, platform, and anonymous install ID.")),
                TelemetryRequest.Diagnostics(
                    ModSettingsText.Literal("Unhandled exceptions and stack traces for bug fixing.")),
            ],
        });
    }

    public static void ReportCustomEvent(string eventName)
    {
        var client = TelemetryApi.GetClient("author.my-mod");
        client.Capture(eventName, requestId: "basic_usage", properties: new Dictionary<string, object?>
        {
            ["feature"] = "deck_builder",
        });
    }
}
```

### Built-In Request Factories & Contribution Providers

| Request Factory | `requestId` | `TelemetryDataCategory` | Typical Use |
| :--- | :--- | :--- | :--- |
| `TelemetryRequest.BasicUsage(...)` | `basic_usage` | `BasicUsage` | Session start & environment metadata. |
| `TelemetryRequest.ModInventory(...)` | `mod_inventory` | `ModInventory` | Loaded mod IDs and versions. |
| `TelemetryRequest.RunHistory(...)` / `RunHistoryFiltered(...)` | `run_history` | `RunHistory` | Full vanilla run-history payloads on run completion (optional fast `CaptureFilter`). |
| `TelemetryRequest.Diagnostics(...)` | `diagnostics` | `Diagnostics` | Exceptions, stack traces, and diagnostic snapshots (optional `CaptureFilter`). |
| `TelemetryRequest.StateDivergence(...)` | `state_divergence` | `Diagnostics` | Separately consented multiplayer desync reports (including combat history, replay/sync context, and custom net checksum snapshots). |
| `TelemetryRequest.Custom(requestId, ...)` | custom | `Custom` | Mod-defined custom telemetry requests. |

Mods can also register `ITelemetryContributionProvider` instances via `TelemetryRegistry.RegisterContributionProvider(...)`:
- **`PrivateToApplicant`**: Attached only to the contributing mod's own applicant under `payload.private_contributions`.
- **`SharedToAuthorizedSubscribers`**: Subscribed by another applicant using `contributorModId/contributionId` and attached under `payload.shared_contributions` **only** after the player grants explicit per-source consent in the applicant's Telemetry settings page.

### Subscribing to RitsuLib's Built-In Runtime Diagnostics

For `Diagnostics` requests (such as `TelemetryRequest.Diagnostics(...)` or `TelemetryRequest.StateDivergence(...)`), mods can subscribe to RitsuLib's built-in shared diagnostics contribution (`TelemetryRequest.RitsuLibDiagnosticsContribution` = `com.ritsukage.sts2-RitsuLib/runtime_diagnostics`) using `.WithRitsuLibDiagnostics()`:

```csharp
TelemetryRequest.Diagnostics(
        ModSettingsText.Literal("Unhandled exceptions, stack traces, and RitsuLib diagnostics."))
    .WithRitsuLibDiagnostics()
```

Like any other `SharedToAuthorizedSubscribers` source, this attachment is strictly opt-in and requires explicit player authorization for the shared source. When authorized, captured diagnostics events include a bounded, path-sanitized `RitsuDiagnosticStore` snapshot (framework state, rollback summary, and recorded issues) and, for .NET exceptions, synchronous Harmony wrapper unfolding and mod-attribution analysis under `payload.shared_contributions`.

## Self-Hosted Backend Contract (`v1`)

RitsuLib handles consent, local queueing, routing, and envelope assembly on the client; each applicant owns and operates its own endpoint. Your backend can run on Cloudflare Workers, FastAPI, ASP.NET Core, Node, Go, Rust, a PostHog proxy, or an S3/R2 raw event writer — anything that implements the `v1` HTTP contract.

The machine-readable contracts live in the repository under `schemas/telemetry/v1/`:

- `schemas/telemetry/v1/openapi.yaml` — OpenAPI 3.1 contract for code generation (OpenAPI Generator, Kiota, NSwag, Swagger Codegen).
- `schemas/telemetry/v1/telemetry-batch.schema.json` — JSON Schema for runtime batch validation.
- `schemas/telemetry/v1/telemetry-event.schema.json` — JSON Schema for individual event validation.

### Endpoint & Response Contract

```text
POST /v1/ingest
Content-Type: application/json
```

`HttpJsonTelemetryAdapter` enforces a `4 MiB` UTF-8 JSON ceiling per HTTP batch (10-second connect timeout, 30-second request timeout). If a queued batch exceeds `4 MiB`, the queue automatically splits it into smaller batches and drops any single event that still cannot fit.

Return `200` (synchronous accept) or `202` (queued/async accept) on success:

```json
{
  "ok": true,
  "accepted": 2,
  "rejected": 0,
  "request_id": "optional-log-correlation-id"
}
```

Return a stable machine-readable `error` code on `400`, `401`, `413`, `429`, or `500` responses:

```json
{
  "error": "invalid_schema",
  "message": "schema must be ritsulib.telemetry.batch.v1"
}
```

### Batch & Event Payload Structure

Each HTTP request carries one batch schema ID, one `applicant_id`, and `1` to `1000` event envelopes:

```json
{
  "schema": "ritsulib.telemetry.batch.v1",
  "applicant_id": "author.my-mod",
  "events": [
    {
      "schema": "ritsulib.telemetry.v1",
      "applicantId": "author.my-mod",
      "eventName": "exception",
      "requestId": "diagnostics",
      "category": "Diagnostics",
      "timestampUtc": "2026-05-19T00:00:00Z",
      "properties": {
        "anonymous_install_id": "stable-anonymous-id",
        "session_id": "process-session-id",
        "ritsulib_version": "0.0.0",
        "applicant_id": "author.my-mod",
        "owner_mod_id": "MyMod",
        "payload_kind": "exception",
        "exception_type": "System.Exception"
      },
      "payload": {
        "applicant_payload": {
          "exception": {
            "type": "System.Exception",
            "message": "example",
            "stack_trace": "..."
          }
        }
      }
    }
  ]
}
```

- Index flat `properties` first — they hold the stable query-critical metadata.
- Store the full `payload` object (`base_payload`, `private_contributions`, `shared_contributions`, `applicant_payload`) as JSON or blob storage, promoting only the specific fields your dashboards or search indexes require.

## Self-Hosting Operations Checklist

::: warning Keep Private Credentials Strictly Server-Side
Never embed personal API keys, database tokens, or warehouse write credentials inside a distributed mod DLL. If you forward events to a third-party analytics tool, terminate ingestion at your own server or edge worker so secrets remain server-side. A PostHog public project capture key is only suitable for PostHog's public capture endpoint and does not replace server-side secrets.
:::

Before pointing players at a production endpoint, verify these hardening steps:

- **Strict schema validation**: Require `schema == "ritsulib.telemetry.batch.v1"` and every `event.schema == "ritsulib.telemetry.v1"`. Reject or quarantine unknown schema versions instead of silently reshaping them.
- **Applicant pinning**: Assert that `applicant_id` and every `event.applicantId` match the exact applicant(s) your endpoint owns.
- **Size, count & rate limits**: Reject bodies above `4 MiB` (`413`), enforce `1`–`1000` events per batch (`400`), and apply per-IP or edge rate limiting (`429`).
- **Durability before fan-out**: Write validated raw batches to an append-only table or object store (e.g. R2/S3/Postgres) before forwarding to downstream analytics so you can reprocess historical data cleanly.
- **Privacy hygiene**: Avoid logging raw client IP addresses alongside `anonymous_install_id` if you only need coarse country/region aggregates (for example, derive country codes at the edge and discard the raw IP).
