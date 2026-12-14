---
title: "更新检查与清单契约"
description: "了解 RitsuLib 自托管 ritsulib.update.v1 更新清单契约、JSON Schema、generate-update-manifest.mjs 生成脚本、创意工坊分流与游戏内通知流程。"
---

# 更新检查与清单契约

RitsuLib 内置了一套共享的非阻塞更新检查管线，既用于框架自身版本检测，也向所有模组开放公开 API——让通过手动或外部渠道安装的模组在不阻塞启动、不触发 GitHub API 限流的前提下，向玩家及时提示新版本发布。

## RitsuLib 官方端点与 Schema

RitsuLib 内置更新检查服务（`RitsuLibUpdateCheckService`）直接从本文档站点拉取精简发布清单：

| 资源 | 地址 |
| --- | --- |
| **RitsuLib 线上更新清单** | `https://sts2-ritsulib.ritsukage.com/ritsulib-update.json` |
| **JSON Schema（Draft 2020-12）** | `https://sts2-ritsulib.ritsukage.com/ritsulib-update.schema.json` |
| **清单契约标识** | `ritsulib.update.v1` |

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

::: warning 不要将 ManifestUri 指向 GitHub API 或 Raw GitHub
切勿将 `ManifestUri` 直接指向 `api.github.com` 或 `raw.githubusercontent.com`。部分网络环境访问 GitHub 原始文件极易超时，且 GitHub API 存在严格的匿名速率限制。请将该轻量 JSON 托管在自有文档站、CDN 或镜像节点上；而 `release_page_url` 仍可自由指向 GitHub Releases 或任意发布页面。
:::

## `ritsulib.update.v1` 清单契约

`ModUpdateCheckManifest` 的字段定义与 `ritsulib-update.schema.json` 严格一致：

| 字段 | 必填 | 类型 | 说明 |
| --- | --- | --- | --- |
| `$schema` | 可选 | URI 字符串 | 供编辑器与校验工具使用的 JSON Schema 地址（`https://sts2-ritsulib.ritsukage.com/ritsulib-update.schema.json`）。 |
| `schema` | 可选 | 常量字符串 | 若填写，则**必须**为 `"ritsulib.update.v1"`，否则检查返回 `ModUpdateCheckStatus.InvalidData`。 |
| `latest_version` | **必填** | 非空字符串 | 用于与 `CurrentVersion` 比较的语义化版本号（如 `1.2.3` 或 `v1.2.3-beta.1`）。 |
| `release_page_url` | 可选 | `http`/`https` URI | 玩家点击通知后打开的发布页；存在时优先覆盖选项里的 `ReleasePageUri`。 |
| `title` | 可选 | 字符串 | 未匹配到 `localized` 项时的回退通知标题。 |
| `message` | 可选 | 字符串 | 未匹配到 `localized` 项时的回退通知正文。 |
| `localized` | 可选 | 对象映射 | 语言代码 → `{ "title": "...", "message": "..." }`。支持 STS2 语言码（如 `eng`、`zhs`）及常见别名（如 `en`、`en-US`、`zh`、`zh-CN`），未命中时依次回退至 `eng`/`en` 与顶层 `title`/`message`。 |

### 模板占位符与运行时安全上限

在 `title`、`message`、`localized[lang].title` / `message` 以及 `ModUpdateCheckOptions.ToastTitle` / `ToastBody` 中可使用三个不区分大小写的模板占位符：

- `{display_name}` — 去除首尾空白后的 `ModUpdateCheckOptions.DisplayName`
- `{current_version}` — 当前安装版本号 `CurrentVersion`
- `{latest_version}` — 清单中的最新版本 `latest_version`

`ModUpdateChecker` 内置的网络安全约束：

- **体积上限：** 超过 `512 KiB`（`MaxManifestBytes`）的响应会被直接拒绝并返回 `InvalidData`。
- **请求超时：** 默认 `8 秒`（可通过 `ModUpdateCheckOptions.Timeout` 调整）。
- **协议限制：** `ManifestUri` 与 `ReleasePageUri` 必须为绝对 `http` 或 `https` URI。
- **HTTP `304 Not Modified`：** 会被平滑处理，不会误报请求失败。

## 自动化生成脚本（`generate-update-manifest.mjs`）

为了避免 `latest_version` 与实际发版清单脱节，RitsuLib 在文档构建前通过 `docs/scripts/generate-update-manifest.mjs` 自动同步 `docs/public/ritsulib-update.json`：

1. 读取 `docs/ritsulib-update.template.json`（保留 `$schema`、`"schema": "ritsulib.update.v1"`、`release_page_url` 与多语言文案模板，其中 `latest_version` 留空）。
2. 读取仓库根目录的 `mod_manifest.json`，校验其 `version` 字段为非空字符串。
3. 合并输出最终的 `docs/public/ritsulib-update.json`，确保线上清单版本与发版清单始终一致。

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

如果你使用 Cloudflare Pages、Vercel、Netlify 或自有静态站点托管文档，可以将同款脚本加入站点的 prebuild 流程，实现发版即同步。

## 在你的模组中接入更新检查

在 `[ModInitializer]` 初始化入口调用 `RitsuLibFramework.RegisterModUpdateCheck(...)` 即可接入共享调度器。

#### 常规自托管清单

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

#### 双渠道发布（本地安装 + Steam 创意工坊）

使用 `SkipModUpdateCheckWhenLoadedFromSteamWorkshop` 包装配置并传入你的创意工坊物品 ID：手动/本地安装副本继续检查外部 JSON 清单，而从对应创意工坊条目加载的副本则跳过外部清单，自动转由 `SteamWorkshopUpdateCoordinator` 走 Steam 创意工坊更新流程。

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

#### 按需主动查询（无 UI / 自定义按钮）

如果需要在模组自定义设置页里放一个「立即检查更新」按钮，可使用 `CheckForModUpdateAsync`（纯数据返回）或 `CheckForModUpdateAndToastAsync`（支持显示完成轻提示）：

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
    ModEntry.Logger.Info($"发现新版本 {result.LatestVersion}：{result.ReleasePageUri}");
}
```

## 游戏内更新通知流程

所有已注册的自动更新检查均由 `AutomaticUpdateCheckScheduler` 统一调度，避免多模组并发抢占网络线程或在战斗中打断玩家：

1. **早期非阻塞启动**
   调度器在 `EssentialInitializationStartingEvent` 启动（并在 `MainMenuReadyEvent` 兜底）；即使游戏启动阶段触发错误弹窗，`NGameStartupErrorUpdateCheckPatch` 也会保持调度运行，确保玩家仍能第一时间获知修复启动问题的热更版本。

2. **串行轮询与全局间隔**
   后台任务按注册顺序逐项串行执行检查，统一遵循 RitsuLib 设置页中的全局检查间隔。释放 `RegisterModUpdateCheck` 返回的 `IDisposable` 即可随时取消后续自动检查。

3. **战斗房间自动暂停与恢复**
   若玩家开启了「战斗中延后更新检查」，当轮询撞上活跃战斗房间时，调度器会记录断点并暂停，待收到 `RoomExitedEvent`、`RunEndedEvent` 或 `MainMenuReadyEvent` 时自动从断点恢复。

4. **主菜单延迟展示与单会话去重**
   自动检查发现新版本后，通过 `UpdateCheckNotificationQueue.ShowWhenMainMenu(...)` 将通知延后至主菜单处于活动状态时弹出；`UpdateCheckSessionHistory` 对 `(ModId, LatestVersion)` 做日志与弹窗双去重，确保同一版本在一次会话中只弹出一条普通非持久轻提示。点击轻提示会调用 `OS.ShellOpen` 打开 `release_page_url`（或回退 `ReleasePageUri`）。

5. **开发构建保护与手动触发**
   - RitsuLib 开发构建（`9999.0.0-dev.*`）会自动跳过稳定版清单检查，并仅提示一次开发构建信息；
   - 在 RitsuLib 设置页点击「立即检查」会立刻触发检查（创意工坊副本自动转至对应 Workshop 条目），并对「已是最新」、「发现更新」或「请求失败 / 数据无效」均给出明确反馈。
