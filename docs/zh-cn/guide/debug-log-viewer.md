---
title: "调试控制台、开发工具与实时日志查看器"
description: "在浏览器中实时查看游戏与框架日志流，掌握 RitsuLib 控制台命令与自动补全扩展 API、可视化开发工具停靠栏及诊断包导出流程。"
---

# 调试控制台、开发工具与实时日志查看器

RitsuLib 内置了一套面向开发与排障的运维工具链，覆盖浏览器实时日志查看器、增强型《杀戮尖塔 2》开发者控制台指令与自动补全扩展 API、可扩展的可视化开发工具停靠栏，以及一键打包的诊断导出流程。

## 浏览器实时调试日志查看器

当直接翻看本地 `godot.log` 不够直观，或者你想在副屏、同一局域网下的另一台设备上实时观察日志流时，RitsuLib 可以为当前游戏会话启动一个轻量级 HTTP + Server-Sent Events（SSE）日志查看器。

### 架构与非阻塞保障

- **采集来源**：同时聚合 RitsuLib 框架日志与 Godot / 游戏原生日志回调，集中展示在统一时间线中。
- **有界非阻塞管线**：新日志先进入无锁有界队列（默认容量 `4096`，合法范围 `256`–`100000`），由后台工作线程写入内存环形缓冲区（默认容量 `10000`，合法范围 `512`–`100000`）。即使出现瞬间日志风暴，超出容量的条目也只会递增 `dropped` 计数，绝不会阻塞游戏主线程。
- **不影响常规日志文件**：浏览器查看器适合作为实时观察窗口；用于提交 Issue 或排查崩溃时，仍应保留本地 `godot.log` 原始日志文件。

### 启用、打开与启动参数覆盖

可在 **RitsuLib → 开发者工具 → 调试日志查看器** 中配置各项参数，或直接在开发者控制台执行：

```text
openlogviewer
```

| 设置项 / 启动参数 | 默认值 | 说明 |
| :--- | :--- | :--- |
| **自动打开浏览器**（`debug_log_viewer_auto_open`） | 关闭 | 查看器启动后等待 3 秒，若尚无浏览器页面连接，则自动在系统浏览器中打开。 |
| **允许局域网访问**（`debug_log_viewer_lan_access`） | 关闭（仅 `127.0.0.1`） | 启用后监听所有网络接口（`0.0.0.0`），同局域网设备可通过带 Token 的 URL 访问。下次启动生效。 |
| **查看器端口**（`debug_log_viewer_port`） | `18742` | 首选 HTTP 端口（`1`–`65535`）；若端口被占用，默认顺延尝试最多 `20` 个连续备用端口（`debug_log_viewer_port_fallback_count`）。下次启动生效。 |
| `--ritsulib-log-viewer-port=<port>` | — | 通过命令行覆盖当前进程端口（别名：`--ritsulib-debug-log-viewer-port`）。未额外指定回退次数时默认将回退次数置为 `0`。 |
| `--ritsulib-log-viewer-port-fallback-count=<n>` | — | 通过命令行覆盖备用端口探测次数（`0`–`100`；别名：`--ritsulib-debug-log-viewer-port-fallback-count`）。 |

::: warning 请将局域网查看器 URL 视为会话密钥
日常单机开发建议保持默认的本机 loopback 模式（`127.0.0.1`），仅在同网段第二设备或协作者确实需要实时查看时再开启 **允许局域网访问**。查看器的所有接口均要求携带访问令牌（`debug_log_viewer_access_token`），切勿将带 Token 的局域网链接贴入公开 Issue 或截图。
:::

### 内置 HTTP / SSE 接口

除静态前端资源外，其余接口均会校验查询参数中的访问令牌：

| 路径 | 响应格式 | 用途 |
| :--- | :--- | :--- |
| `/` | HTML | 返回内置的交互式浏览器日志查看器页面。 |
| `/api/status` | JSON | 返回会话 ID、进程 ID、监听地址、已连接客户端数、环形缓冲区占用、队列深度与丢弃计数。 |
| `/api/history` | JSON | 返回内存环形缓冲区中最近日志记录的快照。 |
| `/api/events` | `text/event-stream` | SSE 实时事件流，按 JSON 逐条推送新产生的日志记录。 |

## 内置开发者控制台命令

RitsuLib 注册了 `OpenLogViewerConsoleCmd` 与 `RitsuLibConsoleCmd` 两个顶层控制台命令：

| 命令 | 可用条件 | 功能说明 |
| :--- | :--- | :--- |
| `openlogviewer` | 始终可用 | 在系统默认浏览器中打开当前会话的调试日志查看器。 |
| `ritsulib selfcheck run` | 始终可用 | 运行框架自检并导出带时间戳的完整诊断 `.zip` 压缩包。 |
| `ritsulib selfcheck open-output` | 始终可用 | 在系统文件管理器中打开自检输出目录。 |
| `ritsulib settings open <modId> [pageId] [sectionId] [entryId]` | 始终可用 | 直接跳转到 RitsuLib 模组设置中心的指定模组、页面、分组或条目（自带实时参数补全）。 |
| `ritsulib debug <group> ...` | 需主动开启 `developer_tools_enabled` | 执行同步的对局与战斗状态检查/编辑命令，涵盖 `ui`、`inspect`、`pile`、`card`、`player`、`relic`、`potion`、`creature`、`monster`、`power`、`room`、`encounter` 与 `event` 分组。 |

::: info 只读命令不会污染对局标记
在《杀戮尖塔 2》`0.113.0` 及以上版本中，`RitsuLibConsoleCmd` 将 `DebugOnly` 设为 `false`，因此执行只读自检（`selfcheck`）或打开设置页（`settings open`）不会将当前对局标记为“已调试编辑”；而会修改对局状态的 `ritsulib debug` 子命令必须先在 **开发者工具** 设置中显式开启。
:::

## 控制台体验增强与自动补全扩展 API

在 **RitsuLib → 开发者工具** 中，框架提供了三项可按需开关的控制台体验改进：

- **控制台历史记录导航修复**（`dev_console_history_navigation_patch_enabled`，默认开启）：用保留当前草稿的实现替代原版上下方向键历史切换，避免误切历史导致正在输入的命令丢失。
- **隐藏控制台时清空输入**（`dev_console_clear_input_on_visibility_change`，默认关闭）：按需在隐藏或重新显示控制台时清空当前输入缓冲区。
- **控制台自动补全增强**（`dev_console_autocomplete_enhancements_enabled`，默认开启）：支持按本地化标题搜索、在候选项后附带 ` (本地化标题)` 标签、RitsuLib 注册 ID 尾部简写匹配，以及自定义模组卡堆、先古之民选项与次要资源 ID 补全。

如果你的模组编写了自定义 `AbstractConsoleCmd` 命令，可以通过 `DevConsoleAutocomplete.Register` 为指定参数槽位接入同一套自动补全增强：

```csharp
using STS2RitsuLib.Diagnostics.DevConsole;

public static class MyConsoleAutocomplete
{
    public static void Register()
    {
        // 第 0 个参数：支持按本地化标题或 RitsuLib 尾部简写匹配原版/模组模型 ID
        DevConsoleAutocomplete.Register(
            commandName: "mygive",
            argumentIndex: 0,
            enhancements: DevConsoleAutocompleteEnhancements.RitsuLibModEntryId);

        // 第 1 个参数：包含已注册的自定义卡堆 ID 及其本地化显示标题
        DevConsoleAutocomplete.Register(
            commandName: "mygive",
            argumentIndex: 1,
            enhancements: DevConsoleAutocompleteEnhancements.PileName);
    }
}
```

`DevConsoleAutocompleteEnhancements` 提供了 `ModelEntryId`、`RitsuLibModEntryId`、`PileName`、`AncientChoice` 与 `SecondaryResourceId` 等常用组合标志。

## 可视化开发工具停靠栏与自定义调试页

启用 **启用开发者工具**（`developer_tools_enabled`，默认关闭）后，即可解锁 `ritsulib debug` 指令与可视化 **开发者工具工作区**（可通过 `debug_tools_open_hotkey` 一键呼出，并配有战斗内直接点选生物的 `creature_picker_hotkey`）。联机对局中，房主还可按需开启 `developer_tools_allow_client_requests` 以审核并同步兼容客户端发起的调试修改请求。

模组可以通过 `RitsuDebugToolsPageRegistry` 向可视化开发工具停靠栏注册归属自身的独立页面，而不会覆盖内置或其他模组的页面：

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
                title: ModSettingsText.Literal("My Mod 状态"),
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
            Text = $"当前目标玩家：{context.TargetPlayer?.Character.Id.Entry ?? "无"}",
        });

        var refresh = new Button { Text = "刷新工作区" };
        refresh.Pressed += context.RequestRefresh;
        box.AddChild(refresh);
        return box;
    }
}
```

释放返回的 `IDisposable` 句柄只会注销本次注册对应的页面。RitsuLib 自身命名空间下的内置页面 ID 受保留保护，无法被外部覆盖。

## 事后诊断、补丁转储与离线日志分析

当需要分析崩溃现场、排查多模组冲突或整理玩家反馈时，可使用游戏内提供的诊断导出功能：

1. **Harmony 补丁转储**（**开发者工具 → Harmony patch dump**）：手动或在首次进入主菜单时自动输出所有已打补丁方法的前置、后置、转译器与终结器清单，便于定位模组交互问题。
2. **自检模式**（**开发者工具 → 自检模式** 或执行 `ritsulib selfcheck run`）：运行内置框架自检，将自检报告、Harmony 补丁转储、日志、存档、崩溃诊断与运行时元数据统一打包为一个带时间戳的 `.zip` 文件。
