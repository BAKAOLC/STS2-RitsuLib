---
title: "遥测架构、公开看板与自托管后端"
description: "了解 RitsuLib 的显式授权与隐私优先遥测设计、访问公开统计看板、注册模组遥测申请方，并部署兼容 v1 契约的自托管接收后端。"
---

# 遥测架构、公开看板与自托管后端

RitsuLib 内置了一套显式授权（Opt-In）的遥测框架，将客户端授权管理、本地队列、事件路由与数据组装与服务端托管彻底解耦。玩家按模组、按申请项完全掌控数据共享权限，RitsuLib 自身的聚合统计结果完全公开，模组作者也可将各自的遥测申请方指向任意符合 `v1` 批次契约的自托管接收端。

## 隐私优先的显式授权设计

RitsuLib 绝不在后台静默上报遥测数据：

1. **未授权即零上报**：只要申请方的授权状态仍为 `TelemetryConsentState.Unknown`（未决定）或 `TelemetryConsentState.Denied`（已拒绝），`ITelemetryClient` 的所有采集调用均为空操作，不会发出任何网络请求。
2. **首次进入主菜单的非侵入式提示**：当存在一个或多个未决定状态的遥测申请方时，`TelemetryConsentPromptCoordinator` 会在首次进入主菜单时展示一条持久通知。玩家点击后可在授权弹窗中逐项查阅数据用途、勾选部分申请项与共享数据源，或直接拒绝。
3. **游戏内细粒度随时管理**：玩家随时可以前往 **RitsuLib → 遥测** 页面，按申请方执行“允许”“全部允许”“撤销授权”、逐项开关特定请求或手动重试队列中的待发事件。点击 **撤销** 会立即将状态设为 `Denied` 并清空该申请方在本地队列中的全部待发事件。
4. **RitsuLib 自身坚持最小化采集范围**：RitsuLib 内置申请方仅申请 `basic_usage`（`TelemetryDataCategory.BasicUsage`）一项：会话启动时间、框架与游戏版本、构建通道、操作系统平台、游戏语言及本地随机生成的匿名安装 ID（`anonymous_install_id`）。不采集 Steam ID、个人文件或对局记录（除非其他模组另行声明申请且经玩家明确同意）。

## 公开遥测统计看板

经玩家自愿授权上报的 RitsuLib `basic_usage` 匿名汇总趋势，全部以非个人聚合形式开放展示于 **公开遥测统计看板**：

- **在线地址**：[https://ritsulib-stats.ritsukage.com/](https://ritsulib-stats.ritsukage.com/)
- **展示维度**：RitsuLib 与《杀戮尖塔 2》各版本分布趋势、操作系统平台占比、游戏语言分布与粗粒度地区分布。

玩家也可以直接从游戏内以下两处设置页点击按钮，通过 `OS.ShellOpen` 在系统浏览器中一键打开该看板：

- **RitsuLib → 遥测 → 公开统计 → 公开遥测统计看板**（`open_public_telemetry_dashboard`）
- **RitsuLib → 关于与资源 → 官方资源 → 公开遥测统计看板**（`about_open_public_stats`）

## 注册模组遥测申请方

需要收集自愿遥测数据的模组，可以注册独立的 `TelemetryApplicant`，并指定由自己维护的固定 `ITelemetryAdapter`（内置提供 `HttpJsonTelemetryAdapter`、`PostHogTelemetryAdapter`、`DisabledTelemetryAdapter`，也支持自定义实现）：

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
                    ModSettingsText.Literal("模组版本、游戏版本、平台与匿名安装 ID。")),
                TelemetryRequest.Diagnostics(
                    ModSettingsText.Literal("未捕获异常与堆栈信息，用于排查缺陷。")),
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

### 内置申请项工厂与数据贡献提供器

| 申请项工厂 | `requestId` | `TelemetryDataCategory` | 典型用途 |
| :--- | :--- | :--- | :--- |
| `TelemetryRequest.BasicUsage(...)` | `basic_usage` | `BasicUsage` | 会话启动与运行环境元数据。 |
| `TelemetryRequest.ModInventory(...)` | `mod_inventory` | `ModInventory` | 已加载模组列表与版本信息。 |
| `TelemetryRequest.RunHistory(...)` / `RunHistoryFiltered(...)` | `run_history` | `RunHistory` | 对局结束时采集完整原版游戏历史记录（支持轻量同步 `CaptureFilter`）。 |
| `TelemetryRequest.Diagnostics(...)` | `diagnostics` | `Diagnostics` | 异常、堆栈跟踪与运行时诊断快照（支持 `CaptureFilter`）。 |
| `TelemetryRequest.StateDivergence(...)` | `state_divergence` | `Diagnostics` | 需单独授权的多人状态分歧（不同步）诊断报告（含战斗历史、回放/同步上下文及自定义联机校验和快照）。 |
| `TelemetryRequest.Custom(requestId, ...)` | 自定义 | `Custom` | 模组自定义的遥测请求项。 |

模组还可以通过 `TelemetryRegistry.RegisterContributionProvider(...)` 注册 `ITelemetryContributionProvider`：
- **`PrivateToApplicant`**：私有附加数据，仅附加给提供方自身所属的申请方，写入 `payload.private_contributions`。
- **`SharedToAuthorizedSubscribers`**：共享附加数据，由其他申请方按 `contributorModId/contributionId` 订阅，**仅当** 玩家在对应申请方的遥测设置页中单独授予该来源权限后，才会写入 `payload.shared_contributions`。

### 订阅 RitsuLib 内置运行时诊断共享贡献

对于 `Diagnostics` 类别的申请项（如 `TelemetryRequest.Diagnostics(...)` 或 `TelemetryRequest.StateDivergence(...)`），模组可直接链式调用 `.WithRitsuLibDiagnostics()` 订阅 RitsuLib 内置的共享诊断贡献（`TelemetryRequest.RitsuLibDiagnosticsContribution` = `com.ritsukage.sts2-RitsuLib/runtime_diagnostics`）：

```csharp
TelemetryRequest.Diagnostics(
        ModSettingsText.Literal("未捕获异常、堆栈跟踪与 RitsuLib 诊断上下文。"))
    .WithRitsuLibDiagnostics()
```

与所有 `SharedToAuthorizedSubscribers` 数据源一致，该附加数据必须经玩家在遥测设置中显式授予共享来源权限后才会生效。授权后，采集到的诊断事件会在 `payload.shared_contributions` 中附带经路径脱敏且有界的 `RitsuDiagnosticStore` 快照（框架状态、回滚摘要与已记录问题）；对于 .NET 异常事件，还会同步附带 Harmony 包装器展开与模组归因分析。

## 自托管后端契约（`v1`）

RitsuLib 客户端只负责授权、本地排队、路由和信封组装；每个申请方自行托管并维护接收端点。后端可以使用 Cloudflare Workers、FastAPI、ASP.NET Core、Node、Go、Rust、PostHog 转发代理或 S3/R2 原始日志写入服务——只要遵循同一套 `v1` 批次契约即可。

仓库中的 `schemas/telemetry/v1/` 目录下提供了完整的机器可读契约文件：

- `schemas/telemetry/v1/openapi.yaml` — OpenAPI 3.1 规范，可直接配合 OpenAPI Generator、Kiota、NSwag 或 Swagger Codegen 生成服务端骨架。
- `schemas/telemetry/v1/telemetry-batch.schema.json` — 用于运行时批次校验的 JSON Schema。
- `schemas/telemetry/v1/telemetry-event.schema.json` — 用于单条事件校验的 JSON Schema。

### 接收端点与响应格式

```text
POST /v1/ingest
Content-Type: application/json
```

`HttpJsonTelemetryAdapter` 对单个 HTTP 批次强制执行 `4 MiB` 的 UTF-8 JSON 上限（连接超时 10 秒，请求超时 30 秒）。当待发送批次超过 `4 MiB` 时，本地队列会自动拆分批次；若单条事件本身超过上限则会被安全丢弃。

接收成功时建议返回 `200`（同步落库）或 `202`（异步入队）：

```json
{
  "ok": true,
  "accepted": 2,
  "rejected": 0,
  "request_id": "optional-log-correlation-id"
}
```

校验或限流失败时（`400`、`401`、`413`、`429`、`500`）应返回稳定的机器可读 `error` 字段：

```json
{
  "error": "invalid_schema",
  "message": "schema must be ritsulib.telemetry.batch.v1"
}
```

### 批次与事件数据结构

每个请求体包含批次架构标识、单个 `applicant_id` 以及 `1` 至 `1000` 条事件信封：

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

- 后端应优先为扁平的 `properties` 建立索引，其中包含最核心的查询与聚合维度。
- 完整的 `payload`（可能包含 `base_payload`、`private_contributions`、`shared_contributions` 与 `applicant_payload`）建议以 JSON/Blob 原始保存，仅将看板或检索真正需要的字段提升为索引列。

## 自托管部署检查清单

::: warning 私密凭据必须严守在服务端
切勿将个人 API 密钥、数据库写入密钥或数仓管理凭据硬编码进分发的模组 DLL。如需将数据转发至第三方分析平台，应先经由你自己的服务端或边缘 Worker 接收并校验，再在服务端使用私密凭据转发。PostHog 公开采集接口使用的项目 Token 仅用于公开上报，不能替代私密服务端凭据。
:::

上线生产接收端前，建议逐项核对以下安全与运维基线：

- **严格校验架构版本**：检查 `schema == "ritsulib.telemetry.batch.v1"` 以及每条事件的 `event.schema == "ritsulib.telemetry.v1"`。遇到未知版本应明确拒绝或隔离，避免静默改写字段。
- **锁定申请方归属**：校验顶层 `applicant_id` 以及每条 `event.applicantId` 均属于当前端点所服务的申请方。
- **体积、条数与速率限制**：拒绝超过 `4 MiB` 的请求体（返回 `413`），限制单批事件数量在 `1`～`1000` 条（返回 `400`），并在入口层配置速率限制（返回 `429`）。
- **先存原始事件再扇出**：如果关注数据持久性与后续重算能力，先将校验通过的原始批次写入仅追加的原始表或对象存储（如 R2 / S3 / PostgreSQL），再异步转发至分析看板。
- **最小化网络隐私留存**：若仅需粗粒度国家/地区统计，可在边缘节点解析出地区代码后直接丢弃原始客户端 IP，避免将原始 IP 与 `anonymous_install_id` 关联落盘。
