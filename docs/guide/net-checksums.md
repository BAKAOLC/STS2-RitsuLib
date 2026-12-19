---
title: "Multiplayer Net Checksums"
description: "Fold deterministic mod state into vanilla multiplayer combat checksums with strict peer negotiation, divergence diagnostics, and optional replay verification."
---

# Multiplayer Net Checksums

In Slay the Spire 2 multiplayer, vanilla `ChecksumTracker` hashes `NetFullCombatState` after actions and disconnects peers with a state divergence error when hashes differ. Mods that track gameplay-critical state outside `NetFullCombatState` (such as custom combat counters, stance machines, or side-band resource tables) can use `RitsuLibNetChecksums` to fold deterministic custom state into the vanilla combat checksum without touching vanilla packet layouts.

## Core Design Guarantees

1. **Zero interference when unused**: `STS2-RitsuLib` (`"affects_gameplay": false`) registers no checksum contributions of its own. When no third-party gameplay mod registers a contribution, RitsuLib adds **0 extra bits/bytes** to handshake requests or `.mcr` combat replays, never blocks joins, and leaves vanilla `ChecksumTracker.GenerateChecksum` untouched.
2. **Strict symmetric peer negotiation**: Before entering gameplay (across new-run `StartRunLobby`, loaded-run `LoadRunLobby`, and rejoin `RunLobby`), host and clients negotiate the exact protocol version and canonical ordered `(modId, contributionId, schemaVersion)` manifest. Any mismatch, incompatible protocol, corrupted manifest, or degraded local capability fails closed before gameplay with `NetError.ModMismatch` and surfaces details in Join Failure Diagnostics.
3. **Vanilla disconnect on divergence**: When active, RitsuLib folds every active contribution's canonical 64-bit digest into the vanilla 32-bit combat checksum. A custom-state divergence triggers the vanilla `StateDivergence` disconnect and populates per-contribution and per-field diffs in the divergence UI, `.zip` log bundle, and opted-in `StateDivergence` telemetry.
4. **Top-level `.mcr` replay coexistence**: `NetFullCombatState` serialization is never modified. Optional custom replay checksum metadata is stored in the top-level `CombatReplay` trailer alongside `RunSavedData`, preserving compatibility with vanilla and legacy `.mcr` files.

## Registering a Contribution

Register during mod initialization (`[ModInitializer]`) or `ModsLoadedEvent` from your own loaded gameplay mod assembly (`"affects_gameplay": true` in your mod manifest):

```csharp
using STS2RitsuLib.Networking.Checksums;

public static class MyModChecksums
{
    public static void Register()
    {
        RitsuLibNetChecksums.Register(
            modId: "MyGameplayMod",
            contributionId: "combat_state",
            schemaVersion: 1,
            capture: static (context, writer) =>
            {
                var combatTracker = MyCombatState.TryGet(context.RunState);
                if (combatTracker == null)
                    return;

                writer.WriteInt32("combo_count", combatTracker.ComboCount);
                writer.WriteBool("stance_armed", combatTracker.IsStanceArmed);
                writer.WriteModelId("active_stance", combatTracker.ActiveStance?.Id);

                foreach (var player in context.RunState.Players)
                {
                    var slot = context.FindPlayerIndex(player);
                    writer.WritePlayerIndex($"owner_{slot}", player);
                    writer.WriteInt32($"charges_{slot}", combatTracker.GetCharges(player));
                }
            },
            isReplaySafe: true);
    }
}
```

### Ownership, Freeze Timing & Schema Versioning

- **Ownership enforcement**: `modId` must match the exact manifest ID of a successfully loaded mod with `"affects_gameplay": true`, and the calling assembly must belong exclusively to that mod. Reserved RitsuLib IDs (`STS2-RitsuLib` and `com.ritsukage.sts2-RitsuLib`) are rejected.
- **Freeze boundary**: Registration is open until mod loading finishes (`ModsLoaded`) and freezes on first multiplayer negotiation or run startup (`RitsuLibNetChecksums.IsFrozen`). Registering after freeze throws `InvalidOperationException`. Querying `IsFrozen`, `HasRegisteredContributions`, or `GetRegisteredContributions()` never triggers freeze.
- **`schemaVersion`**: Bump `schemaVersion` whenever you add, remove, rename, or change the meaning of written fields so peers running different versions of your mod are rejected cleanly during lobby handshake rather than desyncing mid-combat.

## `NetChecksumWriter` Rules & Limits

`NetChecksumWriter` enforces canonical, deterministic hashing across platforms and peers:

- **Order-independent keys**: Field keys are case-sensitive, unique per contribution, and sorted ordinally before hashing, so call order does not affect the digest. Duplicate keys throw `ArgumentException`.
- **Supported field types**: `WriteBool`, `WriteInt32`, `WriteUInt32`, `WriteInt64`, `WriteUInt64`, `WriteString`, `WriteModelId`, `WritePlayerIndex`, and `WriteBytes`. Floating-point types (`float`/`double`) are intentionally excluded to avoid cross-CPU or formatting drift—quantize values to integers instead.
- **Callback scope & thread safety**: Do not retain or write to `NetChecksumWriter` after the callback returns (`ObjectDisposedException`) or from another thread (`InvalidOperationException`). Do not call back into `ChecksumTracker` from inside a checksum callback (reentrancy is rejected).
- **Privacy by default**:
  - `WriteString(key, value)` and `WriteBytes(key, value)` record only length and hash in divergence diagnostics by default (`includeValueInDiagnostics: false` / `includePreviewInDiagnostics: false`).
  - Opting into diagnostic previews sanitizes Steam64 IDs, local user paths, and control characters before snapshots leave the process.
  - `WriteUInt64` automatically anonymizes Steam64-range integers in diagnostic displays; prefer `WritePlayerIndex` for player identities.

| Limit Constant | Value | Meaning |
| :--- | :--- | :--- |
| `RitsuLibNetChecksums.MaxContributions` | `128` | Maximum active contributions per session. |
| `RitsuLibNetChecksums.MaxIdentifierBytes` | `128` | Maximum UTF-8 bytes for `modId`, `contributionId`, or field keys. |
| `RitsuLibNetChecksums.MaxFieldsPerContribution` | `128` | Maximum fields written by one contribution per checksum. |
| `RitsuLibNetChecksums.MaxStringBytes` | `1024` | Maximum UTF-8 bytes per `WriteString` value. |
| `RitsuLibNetChecksums.MaxByteValueLength` | `1024` | Maximum bytes per `WriteBytes` value. |
| `RitsuLibNetChecksums.MaxBytesPerContribution` | `8192` | Canonical encoded byte ceiling per contribution per checksum. |
| `RitsuLibNetChecksums.MaxTotalBytesPerChecksum` | `65536` | Cumulative canonical encoded byte ceiling across all contributions per checksum. |

## Callback Fault Isolation

If a contribution callback throws an exception, hits writer limits, or attempts reentrancy during a checksum capture:

- RitsuLib logs the fault, records a throttled diagnostic issue attributed to the owning mod, and rolls back any partial byte budget consumed by that contribution.
- Instead of silently dropping the contribution, RitsuLib folds a deterministic fault sentinel digest for that `(modId, contributionId, schemaVersion, faultKind)` into the combat checksum so a broken peer cannot silently diverge from healthy peers.
- On divergence, the Diagnostics UI and `.zip` bundle mark the contribution as failed alongside its fault kind and exception type.

## Combat Replay (`.mcr`) Safety (`isReplaySafe`)

When Slay the Spire 2 writes `replays/latest.mcr`, it runs `CombatReplay.Anonymized()`, which replaces player `NetId`s with anonymized IDs. RitsuLib propagates an anonymized `RunSavedData` snapshot across `CombatReplay.Anonymized()`—remapping per-player `RunSavedData` (`PlayerRunSavedData<T>`) and built-in mod run RNG player keys to the anonymized `NetId`s while scrubbing Steam64 IDs from payloads—so replayable runs retain their `RunSavedData`. Because player IDs still change during anonymization:

- `isReplaySafe` defaults to **`false`**.
- RitsuLib only embeds and verifies custom checksum metadata in `.mcr` replays when **every** active contribution opts in with `isReplaySafe: true` and covers 100% of `replay.checksumData` entries.
- Set `isReplaySafe: true` **only** if your callback produces identical output when replaying an anonymized `.mcr` file:
  - Use `context.FindPlayerIndex(...)` and `writer.WritePlayerIndex(...)` instead of raw `Player.NetId`.
  - If your callback reads `RunSavedData`, store per-player state in `PlayerRunSavedData<T>` (or avoid keying custom fields by raw non-Steam64 player `NetId`s), and do not depend on wall-clock time or process-local state.

## Related Documentation

- [Diagnostics & Compatibility](/guide/diagnostics-and-compatibility) — Join failure diagnostics, state divergence reports, and `.zip` bundles.
- [Telemetry & Public Stats](/guide/telemetry-backend) — Opt-in `StateDivergence` telemetry reporting.
- [Networking API Reference](/api/modules/networking) — Full XML documentation for `RitsuLibNetChecksums`, `NetChecksumContext`, `NetChecksumWriter`, and `NetChecksumContributionDescriptor`.
