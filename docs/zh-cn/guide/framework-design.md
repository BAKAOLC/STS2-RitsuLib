---
title: "框架架构与术语"
description: "理解 RitsuLib 的模块化运行时分层、启动与冻结时序、注册表与脚手架取舍，以及核心概念与命名术语。"
---

# 框架架构与术语

RitsuLib 的架构目标是让绝大多数模组只面对少量清晰的高层入口，而把多版本游戏 ABI 隔离、补丁编排、注册冻结与运行时诊断沉淀在底层模块中。

## 模块化运行时分层

部署到游戏目录后，RitsuLib 由一个轻量级加载器（Loader）与经过哈希校验的多版本模块包组成。启动时，加载器自动选择不高于宿主版本的最高兼容 ABI 基线（`compatTarget <= host`），并在验证 SHA-256 与程序集版本一致后才初始化框架核心。

<FileTree :lines='["- mods/STS2-RitsuLib/","  - **STS2-RitsuLib.dll** # 轻量级加载器入口（STS2RitsuLib.Loader.Bootstrap）","  - **mod_manifest.json** # 清单文件（id: \"STS2-RitsuLib\"）","  - **ritsulib-variants.manifest** # Schema v2 变体清单，记录全部模块的 SHA-256 哈希","  - **RitsuLib.References.props** # 供本地目录引用使用的 MSBuild 辅助文件","  - shared/ # 跨游戏基线复用的 ABI 稳定公共模块","    - STS2-RitsuLib.Shared.dll","    - STS2-RitsuLib.Ui.dll","    - STS2-RitsuLib.Settings.dll","  - compat/ # 按游戏 ABI 基线拆分的运行时与公开门面","    - <baseline>/","      - STS2-RitsuLib.Runtime.dll","      - STS2-RitsuLib.dll"]' />

### 公开 API 分层

RitsuLib 的公开命名空间按照模组作者的实际开发任务划分，而非按引擎内部实现堆砌：

| 层级 | 主要命名空间 | 职责 |
| --- | --- | --- |
| **核心门面** | `STS2RitsuLib`（`RitsuLibFramework`） | 日志、内容包、补丁器、生命周期订阅、持久化存储、设置页与更新检查的统一入口。 |
| **编写脚手架** | `STS2RitsuLib.Scaffolding.*`、`STS2RitsuLib.Interop.AutoRegistration` | 模型模板基类（`ModCardTemplate`、`TypeListCardPoolModel`、`ModCharacterTemplate`）、流式 `ModContentPackBuilder` 与 `[Register*]` 声明式特性。 |
| **模组级注册表** | `STS2RitsuLib.Content`、`Keywords`、`CardTags`、`CardPiles`、`Timeline`、`Unlocks`、`TopBar` | 归属隔离的确定性注册表，负责冲突校验并在 `ModelDb.Init` 前统一冻结。 |
| **持久化与对局数据** | `STS2RitsuLib.Data`、`STS2RitsuLib.Utils.Persistence`、`STS2RitsuLib.RunData`、`STS2RitsuLib.Saves` | 分作用域 JSON 存储（`Global`、`Profile`、`InMemory`）、数据迁移、`RunSavedData` 联机同步与原始进度保护。 |
| **联机与网络扩展** | `STS2RitsuLib.Networking.*` | Sidecar 消息通道、托管联机动作队列、消息尾随扩展以及 `RitsuLibNetChecksums` 自定义战斗校验和。 |
| **补丁与版本兼容** | `STS2RitsuLib.Patching.*`、`STS2RitsuLib.Compat` | `ModPatcher`、`IPatchMethod`、IL 重写工具、关键/可选补丁隔离及跨版本游戏适配层。 |
| **界面、音频与运行辅助** | `STS2RitsuLib.Settings`、`STS2RitsuLib.Ui.*`、`STS2RitsuLib.Audio`、`STS2RitsuLib.RuntimeInput`、`STS2RitsuLib.Updates` | 模组设置页（含 BaseLib 镜像）、壳层主题、轻提示与浮层、FMOD/散装音频、快捷键与更新检查。 |

## 启动与注册冻结时序

理清 RitsuLib 的初始化、打补丁与冻结顺序，可以规避绝大多数加载顺序与“注册过晚”问题。

1. **加载器引导（`STS2RitsuLib.Loader.Bootstrap.Initialize`）**
   按需预加载 Linux Harmony 原生库，读取 `ritsulib-variants.manifest`，筛选出最高兼容基线 `compat/<target>`（满足 `<= host`），校验全部模块 SHA-256 与程序集版本号，安装 `ModuleAssemblyResolver`，依次加载 `shared/` 与 `compat/` 程序集，为 RitsuLib 程序集注册 Godot 脚本，随后调用 `RitsuLibFramework.Initialize()`。

2. **补丁前基础服务与兼容垫片**
   启动 `StartupModListLogger` 与 `RuntimeExceptionDiagnostics`，准备模型资源内联保护，安装 Harmony 兼容守卫（`HarmonyPatchAllTypeLoadGuard`、`HarmonyInitSetterCompat`、`HarmonyRuntimeCompat`），加载框架设置存储与实时调试日志管线，注册内置类型发现器、标准本地化令牌与免费出牌绑定，然后发布 `FrameworkInitializingEvent`。

3. **应用框架补丁（`PatchAllRequired`）**
   按分区注册并应用全部 `FrameworkPatcherArea` 补丁。一旦任何**关键补丁**失败，框架立即转入停机态（`IsExecutionHalted = true`），清理瞬态联机状态，按所有权安全原则回滚自有补丁，向 `ModManager` 标记加载失败，并在主菜单安装最小失败指示器以确保诊断界面仍可打开。

4. **运行时服务启动与 `FrameworkInitializedEvent`**
   初始化自定义牌堆与次级资源持久化、快捷键、浮层宿主、轻提示服务、诊断提醒协调器、`RuntimeDetourCompatibilityScanner`、Steam 创意工坊更新协调器及 `RitsuLibUpdateCheckService`，最后发布 `FrameworkInitializedEvent`。

5. **下游模组初始化窗口**
   依赖 RitsuLib 的各模组依次执行各自的 `[ModInitializer]`，完成 `ModTypeDiscoveryHub.RegisterModAssembly(...)`、内容包注册、生命周期订阅、设置页注册与模组自身 `ModPatcher` 应用。

6. **注册冻结与 `ModelDb.Init`（`ModelRegistryLifecyclePatch`）**
   紧接在 `ModelDb.Init` 执行之前：
   - 延迟内容包按模组 ID 确定性排序并统一落盘执行；
   - `ModContentRegistry`、`ModKeywordRegistry`、`ModCardTagRegistry`、`ModCardPileRegistry`、`ModTimelineRegistry`、`ModEpochGatedContentRegistry` 与 `ModUnlockRegistry` 全部**冻结**；
   - `RegistrationConflictDetector` 检测 `ModelId` 冲突，刷新 `ReflectionHelper.ModTypes` 缓存，注入动态模型，并发布 `ModelRegistryInitializingEvent`。
   - `ModelDb.Init` 结束后立即执行 `ValidateFrozenRegistrations`（通过 `RegistrationFreezeDiagnostics` 报告无法解析的模型引用），预热缓存，并发布 `ModelRegistryInitializedEvent`。

7. **主菜单就绪（`MainMenuReadyEvent`）**
   刷新 `ModManager` 模组归因快照、输出启动耗时审计报告、延迟预热镜像设置页（含 BaseLib 菜单），并按设置执行每会话一次的自动 Harmony 补丁转储或自检包导出。

::: warning 严格遵守冻结边界
一旦进入 `ModelDb.Init`，全部内容、关键词、卡牌标签、牌堆、时间线与解锁注册表都会拒绝后续写入。请始终在 `[ModInitializer]` 阶段通过特性标注、`CreateContentPack` 或直接调用注册表完成注册，不要在界面回调或较晚的生命周期事件中补注册模型。同理，`RitsuLibNetChecksums.Register` 也应在 `[ModInitializer]` 或 `ModsLoadedEvent` 期间完成注册，避免在联机握手或开局冻结清单后再注册。
:::

## 入口选型：脚手架 vs. 注册表

绝大多数模组只需使用 `RitsuLibFramework` 上的五个核心入口：

| 开发需求 | 推荐入口 |
| --- | --- |
| 注册模型、关键词、标签、牌堆、历史节点、解锁与顶栏按钮 | `[Register*]` 特性或 `RitsuLibFramework.CreateContentPack(modId)` |
| 安全地 Patch 游戏方法 | `RitsuLibFramework.CreatePatcher(modId, patcherName)` |
| 响应游戏运行阶段与事件 | `RitsuLibFramework.SubscribeLifecycle<TEvent>(...)` |
| 读写模组持久化数据或本局存档 | `RitsuLibFramework.BeginModDataRegistration(modId)`、`GetDataStore(modId)`、`GetRunSavedDataStore(modId)` |
| 注册玩家可见的模组设置页 | `RitsuLibFramework.RegisterModSettings(modId, configure)` |

### 脚手架与底层注册表的适用边界

| 方式 | 适用场景 | 代表 API |
| --- | --- | --- |
| **脚手架与声明式特性** | 常规内容开发：希望注册声明紧贴模型类定义，并自动获得安全的占位与资源回退链。 | `ModCardTemplate`、`TypeListCardPoolModel`、`ModCharacterTemplate`、`[RegisterCard(typeof(MyPool))]`、`ModContentPackBuilder`。 |
| **直接操作模组注册表** | 需要按运行条件动态决定注册项、按数组/配置清单批量驱动，或封装供多个模组复用的共享集成层。 | `GetContentRegistry(modId)`、`GetKeywordRegistry(modId)`、`GetCardTagRegistry(modId)`、`GetCardPileRegistry(modId)`、`GetTimelineRegistry(modId)`、`GetUnlockRegistry(modId)`。 |

## 核心术语

| 术语 | 含义 |
| --- | --- |
| **Mod ID（`modId`）** | 所属模组在清单中的唯一 `id`（例如 `MyMod` 或 `my-spire-mod`）。RitsuLib 用它隔离稳定 ID、日志前缀、数据存储路径与补丁 Harmony ID。 |
| **Model（模型）** | 游戏内任意 `AbstractModel` 子类，包括卡牌、遗物、药水、角色、事件、章节（Act）、遭遇战、怪物、能力、充能球、附魔、侵蚀、成就及模型能力（Capability）。 |
| **Pool（池）** | 游戏内容池模型，如 `CardPoolModel`、`RelicPoolModel`、`PotionPoolModel`。卡牌、遗物与药水均需注册到对应池中。 |
| **Content Pack（内容包）** | 由 `RitsuLibFramework.CreateContentPack(modId)` 创建的流式注册批次（`ModContentPackBuilder`），可将跨多个注册表的注册集中编排并一次性应用。 |
| **Registry（注册表）** | 按模组隔离的底层注册门面，例如 `ModContentRegistry`、`ModKeywordRegistry`、`ModCardTagRegistry`、`ModCardPileRegistry`、`ModTimelineRegistry` 与 `ModUnlockRegistry`。 |
| **Scaffolding（脚手架）** | 减少样板代码并提供默认回退行为的高层模板类与声明式特性（如 `ModCardTemplate`、`ModCharacterTemplate`）。 |
| **Public Entry（公开条目）** | RitsuLib 为模组模型生成的确定性 `ModelId.Entry` 字符串，同时也是大多数模型标题与描述本地化键的前缀词干。 |
| **Owned ID（归属 ID）** | 带所属模组前缀的标识符（如 `MY_MOD_KEYWORD_BURNING`）。应始终优先使用归属 ID 而非扁平全局 ID，避免与其他模组冲突。 |
| **Lifecycle Event（生命周期事件）** | 通过 `RitsuLibFramework.SubscribeLifecycle<TEvent>(...)` 订阅的强类型事件，覆盖框架、模型库、菜单、档案、对局与战斗阶段。 |
| **Replayable Event（可重放事件）** | 已触发后会被框架缓存的生命周期事件；新订阅者在订阅时会立即收到重放通知（除非显式传入 `replayCurrentState: false`）。 |
| **Save Scope（存储作用域）** | `ModDataStore` 的持久化范围：`Global`（全局共享）、`Profile`（绑定当前存档槽位）或 `InMemory`（仅内存）。对局内存档数据则使用 `RunSavedData`（`GetRunSavedDataStore`）。 |
| **Freeze Boundary（冻结边界）** | `ModelDb.Init` 执行前的截止点；到达该节点后所有注册表进入只读状态并执行冲突与引用完整性校验。 |
| **ABI Baseline（`Sts2ApiCompat` 兼容基线）** | 存在 API 破坏性变更的 STS2 基线版本。无破坏性变更的较新游戏版本会自动加载不高于宿主的最高兼容基线。 |

### 命名与词干规范化规则

RitsuLib 会将所有公开词干规范化为全大写下划线格式（`UPPER_SNAKE_CASE`）：非字母数字分隔符折叠为 `_`，驼峰命名自动按词边界拆分：

| 原始输入 | 规范化结果 |
| --- | --- |
| `MyMod` | `MY_MOD` |
| `my-spire-mod` | `MY_SPIRE_MOD` |
| `StarterRelic` | `STARTER_RELIC` |

默认模型公开 Entry 格式：

```text
<MODID>_<CATEGORY>_<TYPENAME>
```

归属关键词、卡牌标签、自定义牌堆与顶栏按钮遵循同一规则，中间段分别固定为 `KEYWORD`、`CARDTAG`、`CARDPILE` 或 `TOPBARBUTTON`（例如 `MY_MOD_KEYWORD_BURNING`）。

::: warning CLR 模型类名请使用标准 PascalCase
请避免 `TESTCARD` 这类全大写类名：未走 RitsuLib 固定 Entry 覆写的原版拆分逻辑可能将其拆成 `T_ES_TC_AR_D`。请写 `TestCard`；包含缩写词时也建议写成 `UrlParser` 而非 `URLParser`。
:::
