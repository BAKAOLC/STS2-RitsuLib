---
title: "FMOD & Audio"
description: "Play FMOD Studio events, loose/packed audio files, virtual FMOD events, and adaptive run music with scoped lifecycle cleanup and channel routing."
---

RitsuLib wraps Slay the Spire 2's FMOD integration across both FMOD Studio banks and standalone WAV/MP3/Ogg files. Pick the surface that matches your integration style:

| API Entry Point | Best For |
| :--- | :--- |
| `GameAudioService.Shared` (`GameFmod.Playback`) | **Recommended for new code.** Unified `AudioSource` playback with typed handles, lifecycle scopes, channel/tag routing, throttling, and adaptive music. |
| `GameFmod.Studio` | Direct path-based playback and squared settings-volume curves routed through vanilla `NAudioManager`. |
| `Sts2SfxAlignedFmod` | Gameplay SFX helpers sharing `SfxCmd`'s `NonInteractiveMode` and `CombatManager.Instance.IsEnding` guards. |
| `VirtualFmodEventRegistry` | Mapping `event:/...` paths to Godot audio resources so vanilla call sites (such as `CharacterAudioAssetSet`) work without authoring an FMOD Studio bank. |
| `FmodStudioServer` / `FmodStudioBusAccess` / `FmodStudioMixerGlobals` | Low-level bank loading, GUID lookup, bus control, snapshots, and mixer diagnostics. |

## Playing One-Shots, Loops, Music & Snapshots

`GameAudioService.Shared` dispatches every source through `AudioSource` descriptors:

| Factory | Backing Source |
| :--- | :--- |
| `AudioSource.Event(path)` | FMOD Studio event path (`event:/...`) |
| `AudioSource.Guid(guid)` | FMOD Studio event GUID string |
| `AudioSource.File(path)` | Non-streaming loose audio file (absolute, `user://`, or raw `res://`) |
| `AudioSource.ResourceFile(path)` | Non-streaming packed or imported Godot audio resource (`res://` / `user://`) |
| `AudioSource.StreamingMusic(path)` | Streaming loose music file |
| `AudioSource.StreamingResourceMusic(path)` | Streaming packed or imported Godot music resource |
| `AudioSource.Snapshot(path)` | FMOD Studio mixer snapshot (`snapshot:/...`) |

### One-Shots & Controllable Loops

```csharp
using STS2RitsuLib.Audio;

// Fire-and-forget one-shot with initial volume, parameter, and room lifecycle scope
GameAudioService.Shared.PlayOneShot(
    AudioSource.Event("event:/my_mod/ui/ignite"),
    new AudioPlaybackOptions
    {
        Volume = 0.85f,
        Parameters = FmodParameterMap.Set(("intensity", 1f)),
        CooldownMs = 60,
        Scope = AudioLifecycleScope.Room,
    });

// Retain the handle when you need to update parameters or stop later
var loop = GameAudioService.Shared.PlayLoop(
    AudioSource.Event("event:/my_mod/ambience/furnace"),
    new AudioPlaybackOptions
    {
        Routing = new AudioRoutingOptions
        {
            Channel = "my_mod_ambience",
            Tag = "my_mod_combat_loops",
            ChannelMode = AudioChannelMode.ReplaceExisting,
        },
        Scope = AudioLifecycleScope.Combat,
    });

loop?.TrySetParameter("heat", 0.75f);
loop?.TryStop(allowFadeOut: true);
```

For music tracks, call `PlayMusic(...)` to receive an `AudioMusicHandle` with transactional replacement support. For mixer snapshots, call `GameAudioService.Shared.Play(AudioSource.Snapshot("snapshot:/my_mod/low_hp"), options)` and dispose or stop the returned handle (`result.Handle`) when leaving the state.

## Adaptive Run & Combat Music

Use `AudioAdaptivePlans` with `GameAudioService.Shared.FollowAdaptiveMusic(...)` to swap room, combat, and victory music automatically on run lifecycle transitions:

```csharp
using STS2RitsuLib.Audio;

var plan = AudioAdaptivePlans.CombatOverride(
    combatSource: AudioSource.StreamingResourceMusic("res://my_mod/audio/boss_theme.ogg"),
    victorySource: AudioSource.StreamingResourceMusic("res://my_mod/audio/boss_victory.ogg"));

// Attaches to AudioAdaptiveMusicDirector.Shared and applies immediately
using var musicHandle = GameAudioService.Shared.FollowAdaptiveMusic(plan);

// Temporarily stop the override and restore vanilla music without detaching:
musicHandle.Stop(restoreVanillaMusic: true);
// Disposing musicHandle permanently detaches the plan.
```

Use `AudioAdaptivePlans.FullRunOverride(roomSource, combatSource, victorySource)` when a custom act or run mode should stay on its own room music after combat ends instead of restoring vanilla music.

## Loading FMOD Studio Banks & `GUIDs.txt`

Register custom `.bank` files and optional `GUIDs.txt` mapping files during mod initialization. `FmodStudioDeferredBankRegistration` deduplicates registrations, flushes them automatically after `DeferredInitializationCompletedEvent`, and keeps failed entries queued for retry:

```csharp
using STS2RitsuLib.Audio;

FmodStudioDeferredBankRegistration.RegisterBank("res://my_mod/audio/my_mod.bank");
FmodStudioDeferredBankRegistration.RegisterStudioGuidMappings("res://my_mod/audio/GUIDs.txt");
```

`RegisterStudioGuidMappings` parses FMOD Studio's standard `GUIDs.txt` line format (blank lines and `#` comments are ignored):

```text
# Exported from FMOD Studio (File -> Export GUIDs...)
{a1b2c3d4-e5f6-4789-abcd-0123456789ab} event:/my_mod/ui/ignite
{11223344-5566-4778-899a-aabbccddeeff} event:/my_mod/ambience/furnace
```

For optional banks where you want to branch on load failure directly, use `FmodStudioServer.TryLoadBank(path, FmodStudioLoadBankMode.Normal)` and inspect issues with `FmodStudioServer.LogBankResourceDiagnostics(path)`.

## Standalone Audio Files & Virtual FMOD Events

You do not need an FMOD Studio project to ship custom SFX or music. RitsuLib supports both direct file/resource playback and virtual FMOD event paths:

#### Raw vs. Imported Files

- **`AudioSource.File(...)` & `AudioSource.StreamingMusic(...)`**: Accept absolute filesystem paths, `user://` paths, or raw `res://` files. In Godot, set the file's import preset to **"Keep File (No Import)"** so the raw WAV/MP3/Ogg bytes are packed as-is into your `.pck`.
- **`AudioSource.ResourceFile(...)` & `AudioSource.StreamingResourceMusic(...)`**: Also accept Godot-imported `AudioStream` resources. RitsuLib extracts WAV, MP3, and Ogg Vorbis data into a private cache (`user://ritsulib/fmod-cache/audio`) addressed by ASCII virtual paths—so non-ASCII Windows usernames and resource names never break FMOD loading. Imported IMA ADPCM and QOA WAV resources are decoded to PCM WAV automatically.

#### Virtual FMOD Events

```csharp
using STS2RitsuLib.Audio;

// Lets CharacterAudioAssetSet.AttackSfx = "event:/my_mod/attack" play without an FMOD bank!
VirtualFmodEventRegistry.RegisterOneShotVariants(
    eventPath: "event:/my_mod/attack",
    resourcePaths:
    [
        "res://my_mod/audio/attack_01.ogg",
        "res://my_mod/audio/attack_02.ogg",
    ],
    selection: VirtualFmodVariantSelection.RoundRobin,
    busPath: FmodStudioRouting.SfxBus,
    volume: 0.9f);

VirtualFmodEventRegistry.RegisterMusic(
    eventPath: "event:/my_mod/music/shrine",
    resourcePath: "res://my_mod/audio/shrine_loop.ogg",
    busPath: FmodStudioRouting.MusicBus);
```

::: info Virtual Event Behavior
`VirtualFmodEventRegistry` lets native call sites (like character SFX paths or `SfxCmd.Play`) play Godot audio files seamlessly. However, virtual events are backed by file playback rather than Studio DSP events: they sample the target bus volume when playback starts, do not join the FMOD DSP graph, and do not react to later bus-volume slider changes while already playing. Loops registered via `RegisterLoop(...)` must keep `stream: true`.
:::

::: warning File & Decode Limits
- Each raw file and cached/decoded output is limited to **256 MiB**.
- Compressed WAV decoding (IMA ADPCM / QOA) is limited to **600 seconds**.
- Loose files with non-ASCII paths are localized or copied into the ASCII cache before FMOD opens them.
- Dynamic and interactive Godot `AudioStream` types are unsupported by file playback APIs.
:::

## Lifecycle Scopes, Routing & Throttling

| Option | Purpose |
| :--- | :--- |
| `Scope` (`AudioLifecycleScope`) | Automatically cleans up handles on `Combat`, `Room`, or `Run` boundaries (`Manual` and `Screen` require explicit cleanup). |
| `ScopeToken` | Caller-owned token from `CreateManualScope(name)` for grouped cleanup via `StopScope(token)` (overrides `Scope`). |
| `Routing.Channel` & `ChannelMode` | Enforces single active ownership per case-sensitive channel (`ReplaceExisting` stops/releases the old handle; `KeepExisting` rejects the new claim). |
| `Routing.Tag` & `ReplaceTaggedGroup` | Groups handles for bulk `StopTag(tag)` or atomic group replacement on start. |
| `CooldownMs` & `DebugName` | Deduplicates rapid repeated playback via monotonic `FmodPlaybackThrottle` cooldowns keyed by `DebugName` (or source). |
| `UseVanillaRouting` | Routes Studio event-path one-shots through vanilla `NAudioManager` (enabled by default). |
| `UsesLoopParameter` | Applies STS2's `loop = 0` start convention on Studio loop playback (enabled by default). |

::: tip Avoid Global Stop Calls
Prefer `Routing.Channel`, `Routing.Tag`, or `ScopeToken` to manage UI feedback and looping ambience cleanly. Never issue global FMOD stop calls unless your mod exclusively owns every active instance in that scope. For randomized SFX pools without repeating consecutive entries, pair playback with `FmodPathRoundRobinPool`.
:::
