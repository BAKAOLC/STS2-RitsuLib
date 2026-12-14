---
title: "FMOD 与音频"
description: "通过 RitsuLib 播放 FMOD Studio 事件、松散与打包音频文件、虚拟 FMOD 事件以及自适应音乐，并掌握作用域清理与通道路由。"
---

RitsuLib 完整封装了《杀戮尖塔 2》的 FMOD 音频层，同时支持 FMOD Studio 音频库（`.bank`）和独立 WAV/MP3/Ogg 文件。可根据使用场景选择合适的入口：

| API 入口 | 适用场景 |
| :--- | :--- |
| `GameAudioService.Shared`（`GameFmod.Playback`） | **新代码首选。** 统一的 `AudioSource` 播放接口，提供类型化句柄、生命周期自动清理、通道/标签路由、节流与自适应音乐。 |
| `GameFmod.Studio` | 经由原版 `NAudioManager` 路由的路径式播放与混音总线音量控制。 |
| `Sts2SfxAlignedFmod` | 具备与原版 `SfxCmd` 完全一致的 `NonInteractiveMode` 与 `CombatManager.Instance.IsEnding` 保护条件的玩法音效辅助类。 |
| `VirtualFmodEventRegistry` | 将 `event:/...` 路径映射到 Godot 音频资源，无需制作 FMOD 音频库即可兼容原版调用点（如 `CharacterAudioAssetSet`）。 |
| `FmodStudioServer` / `FmodStudioBusAccess` / `FmodStudioMixerGlobals` | 底层音频库加载、GUID 查询、总线访问、混音快照与诊断能力。 |

## 播放单次音效、循环、音乐与快照

`GameAudioService.Shared` 通过 `AudioSource` 描述符统一分派各类音频源：

| 工厂方法 | 底层音频源类型 |
| :--- | :--- |
| `AudioSource.Event(path)` | FMOD Studio 事件路径（`event:/...`） |
| `AudioSource.Guid(guid)` | FMOD Studio 事件 GUID 字符串 |
| `AudioSource.File(path)` | 非流式松散音频文件（绝对路径、`user://` 或原始 `res://`） |
| `AudioSource.ResourceFile(path)` | 非流式打包或导入的 Godot 音频资源（`res://` / `user://`） |
| `AudioSource.StreamingMusic(path)` | 流式松散音乐文件 |
| `AudioSource.StreamingResourceMusic(path)` | 流式打包或导入的 Godot 音乐资源 |
| `AudioSource.Snapshot(path)` | FMOD Studio 混音快照（`snapshot:/...`） |

### 单次音效与可控循环句柄

```csharp
using STS2RitsuLib.Audio;

// 带初始音量、参数、冷却节流与房间生命周期的单次音效
GameAudioService.Shared.PlayOneShot(
    AudioSource.Event("event:/my_mod/ui/ignite"),
    new AudioPlaybackOptions
    {
        Volume = 0.85f,
        Parameters = FmodParameterMap.Set(("intensity", 1f)),
        CooldownMs = 60,
        Scope = AudioLifecycleScope.Room,
    });

// 后续需要调参或停止时，保留返回的句柄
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

播放长生命周期背景音乐请调用 `PlayMusic(...)` 获取支持事务式替换的 `AudioMusicHandle`；需要启用混音快照时，可调用 `GameAudioService.Shared.Play(AudioSource.Snapshot("snapshot:/my_mod/low_hp"), options)`，在离开状态时停止或释放返回的 `result.Handle`。

## 自适应房间与战斗音乐

使用 `AudioAdaptivePlans` 搭配 `GameAudioService.Shared.FollowAdaptiveMusic(...)`，可以让音乐随房间、战斗与胜利生命周期自动切换：

```csharp
using STS2RitsuLib.Audio;

var plan = AudioAdaptivePlans.CombatOverride(
    combatSource: AudioSource.StreamingResourceMusic("res://my_mod/audio/boss_theme.ogg"),
    victorySource: AudioSource.StreamingResourceMusic("res://my_mod/audio/boss_victory.ogg"));

// 自动附加到 AudioAdaptiveMusicDirector.Shared 并立即应用当前状态
using var musicHandle = GameAudioService.Shared.FollowAdaptiveMusic(plan);

// 暂停覆盖并恢复原版音乐（不解除方案绑定，后续生命周期仍可再次触发）
musicHandle.Stop(restoreVanillaMusic: true);
// 释放 musicHandle 会永久解除绑定
```

如果自定义章节或模式在战斗结束后需要继续播放自己的房间音乐而非恢复原版音轨，改用 `AudioAdaptivePlans.FullRunOverride(roomSource, combatSource, victorySource)`。

## 加载 FMOD Studio 音频库与 `GUIDs.txt`

在 Mod 初始化阶段注册自定义 `.bank` 文件与可选的 `GUIDs.txt` 映射表。`FmodStudioDeferredBankRegistration` 会自动去重并在 `DeferredInitializationCompletedEvent` 后统一加载，加载失败的条目也会保留供后续重试：

```csharp
using STS2RitsuLib.Audio;

FmodStudioDeferredBankRegistration.RegisterBank("res://my_mod/audio/my_mod.bank");
FmodStudioDeferredBankRegistration.RegisterStudioGuidMappings("res://my_mod/audio/GUIDs.txt");
```

`RegisterStudioGuidMappings` 解析的是 FMOD Studio 导出的标准 `GUIDs.txt` 行格式（自动忽略空行与 `#` 注释）：

```text
# 从 FMOD Studio 导出（File -> Export GUIDs...）
{a1b2c3d4-e5f6-4789-abcd-0123456789ab} event:/my_mod/ui/ignite
{11223344-5566-4778-899a-aabbccddeeff} event:/my_mod/ambience/furnace
```

如果某个音频库是可选的，或需要自行处理加载失败，直接调用 `FmodStudioServer.TryLoadBank(path, FmodStudioLoadBankMode.Normal)`，并可用 `FmodStudioServer.LogBankResourceDiagnostics(path)` 输出诊断信息。

## 独立音频文件与虚拟 FMOD 事件

即使不使用 FMOD Studio 工程，也可以直接随包发布自定义音效和音乐。RitsuLib 同时支持文件/资源播放以及虚拟事件路径映射：

#### 原始文件与导入资源

- **`AudioSource.File(...)` 与 `AudioSource.StreamingMusic(...)`**：接受绝对路径、`user://` 路径或原始 `res://` 文件。使用原始 `res://` 文件时，请将 Godot 中的导入方式设为 **“Keep File (No Import)”**，确保原始 WAV/MP3/Ogg 字节原样打进 `.pck`。
- **`AudioSource.ResourceFile(...)` 与 `AudioSource.StreamingResourceMusic(...)`**：同时兼容 Godot 已导入的 `AudioStream` 资源。框架会将 WAV、MP3、Ogg Vorbis 提取到私有缓存目录（`user://ritsulib/fmod-cache/audio`）并分配 ASCII 虚拟路径，避免中文用户名或非 ASCII 文件名导致 FMOD 无法加载；已导入的 IMA ADPCM 与 QOA WAV 资源会自动解码为 PCM WAV。

#### 虚拟 FMOD 事件

```csharp
using STS2RitsuLib.Audio;

// 让 CharacterAudioAssetSet.AttackSfx = "event:/my_mod/attack" 无需 .bank 即可发声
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

::: info 虚拟事件的运行边界
`VirtualFmodEventRegistry` 可以无缝对接角色音效路径、`SfxCmd.Play` 等游戏原生调用点。但它底层走的是文件播放而非真正的 Studio DSP 事件：只会在开始播放时采样一次目标总线音量，不进入 FMOD DSP 混音图，也不会在播放中途跟随总线音量滑块实时变动。此外，`RegisterLoop(...)` 必须保持 `stream: true`。
:::

::: warning 文件体积与解码限制
- 单个原始音频文件与缓存/解码产物上限均为 **256 MiB**。
- 压缩 WAV（IMA ADPCM / QOA）解码时长上限为 **600 秒**。
- 含非 ASCII 字符的松散文件路径会先转换为虚拟路径或复制到 ASCII 缓存后再交给 FMOD。
- 文件播放接口不支持 Godot 的动态或交互式 `AudioStream`。
:::

## 生命周期作用域、路由与节流

| 选项字段 | 用途说明 |
| :--- | :--- |
| `Scope`（`AudioLifecycleScope`） | 在 `Combat`、`Room` 或 `Run` 结束时自动停止并释放句柄（`Manual` 与 `Screen` 需显式清理）。 |
| `ScopeToken` | 由 `CreateManualScope(name)` 创建的手动令牌，用于通过 `StopScope(token)` 批量清理一组句柄（优先级高于 `Scope`）。 |
| `Routing.Channel` 与 `ChannelMode` | 为区分大小写的命名通道维护单一占用者：`ReplaceExisting` 停止并替换旧句柄，`KeepExisting` 拒绝新请求。 |
| `Routing.Tag` 与 `ReplaceTaggedGroup` | 将多个句柄编组，支持按标签批量 `StopTag(tag)` 或在启动新句柄前整体替换同组实例。 |
| `CooldownMs` 与 `DebugName` | 基于单调时钟 `FmodPlaybackThrottle` 限制高频重复播放，默认按 `DebugName`（或音频源）分组节流。 |
| `UseVanillaRouting` | 默认开启；允许 Studio 事件路径单次音效走游戏原版 `NAudioManager` 路由。 |
| `UsesLoopParameter` | 默认开启；在 Studio 循环播放启动时遵循游戏原版的 `loop = 0` 参数约定。 |

::: tip 避免粗暴的全局停止
UI 反馈音和环境循环音建议始终配合 `Routing.Channel`、`Routing.Tag` 或 `ScopeToken` 管理。除非整组活跃音频完全归属于你的 Mod，否则不要轻易执行全局停止操作。需要从多个音效变体中随机挑选且避免连续重复时，可搭配 `FmodPathRoundRobinPool`。
:::
