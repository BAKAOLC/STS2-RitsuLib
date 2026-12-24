---
title: "模组设置与 BaseLib 集成"
description: "使用类型化绑定与宿主界面规则声明 模组设置页，了解自适应 BaseLib 配置列表快捷入口以及内置的「关于与资源」页面。"
---

# 模组设置与 BaseLib 集成

RitsuLib 提供了一套声明式、支持动态换肤的 模组设置框架，可在主菜单、对局内暂停菜单、全局快捷键以及 BaseLib 的模组配置界面中统一访问。开发者只需在 C# 中声明页面、分组与类型化绑定，无需手写 Godot 布局树，也无需自行管理保存时机。

## 注册设置页面

请先在 `ModDataStore` 中完成持久化数据模型注册，随后在 Mod 初始化入口调用 `RitsuLibFramework.RegisterModSettings`。该方法接收 Mod ID、`ModSettingsPageBuilder` 配置委托以及可选的 `pageId`（省略时默认与 `modId` 相同）。

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

public static class MyModSettings
{
    public static void Register()
    {
        RitsuLibFramework.RegisterModSettings("MyMod", page => page
            .WithModDisplayName(ModSettingsText.Literal("My Mod"))
            .WithTitle(ModSettingsText.Literal("通用设置"))
            .WithDescription(ModSettingsText.Literal("配置玩法参数与音频选项。"))
            .AddSection("general", section => section
                .WithTitle(ModSettingsText.Literal("通用"))
                .AddToggle(
                    "enabled",
                    ModSettingsText.Literal("启用功能"),
                    ModSettingsBindings.Global<MySettings, bool>(
                        "MyMod",
                        "settings",
                        s => s.Enabled,
                        (s, value) => s.Enabled = value),
                    ModSettingsText.Literal("在对局中启用本模组的核心功能。"))
                .AddIntSlider(
                    "volume",
                    ModSettingsText.Literal("音效音量"),
                    ModSettingsBindings.WithDefault(
                        ModSettingsBindings.Global<MySettings, int>(
                            "MyMod",
                            "settings",
                            s => s.Volume,
                            (s, value) => s.Volume = value),
                        () => 80),
                    minValue: 0,
                    maxValue: 100,
                    step: 5,
                    valueFormatter: value => $"{value}%")));
    }
}
```

如果设置项较多，可以通过 `.AsChildOf(parentPageId)` 与 `.AddSubpage(...)` 组织多级子页面，并用 `.WithModSidebarOrder(int)`、`.WithSortOrder(int)` 或 `RitsuLibFramework.RegisterModSettingsPageOrder(...)` 控制侧边栏顺序。

除了流式构建器，RitsuLib 也支持通过特性反射声明设置页：在配置类上标注 `[ModSettingsPage]`、`[ModSettingsSection]`、`[ModSettingsToggle]`、`[ModSettingsIntSlider]`、`[ModSettingsChoice]` 等特性，再调用 `RitsuLibFramework.RegisterModSettingsReflectionProvider<TProvider>()` 注册即可。

### 延迟与本地化文本（`ModSettingsText`）

为了支持游戏内实时切换语言，请勿在注册阶段把翻译结果写死为普通字符串，而应使用 `ModSettingsText` 工厂方法：

| 工厂方法 | 行为说明 |
| :--- | :--- |
| `ModSettingsText.Literal(text)` | 固定字面文本，不参与本地化。 |
| `ModSettingsText.I18N(i18n, key, fallback)` | 从 RitsuLib 的 `I18N` 表解析，缺失时使用回退文本。 |
| `ModSettingsText.LocString(table, key, fallback)` | 安全解析原版或模组 `LocString` 本地化表条目。 |
| `ModSettingsText.Dynamic(resolver)` | 当设置绑定变化时重新求值（也可使用 `Dynamic(resolver, params IModSettingsBinding[])` 精确指定依赖绑定）。 |
| `ModSettingsText.DynamicFullRefreshOnly(resolver)` | 仅在整页刷新时重新求值，适合只读状态摘要或由按钮触发更新的文本。 |

## 内置控件一览

所有行控件均通过 `ModSettingsSectionBuilder` 添加：

| 控件类型 | Builder 方法 | 说明 |
| :--- | :--- | :--- |
| 布尔开关 | `AddToggle` | 支持内联传入 `visibleWhen` 可见性谓词。 |
| 整数滑条 | `AddIntSlider` | 闭区间 `[minValue, maxValue]`、正整数步长 `step` 与可选格式化函数。 |
| 浮点滑条 | `AddSlider` | 绑定 `IModSettingsValueBinding<double>`，要求有限区间与正步长。 |
| 选项 / 枚举 | `AddChoice`、`AddDynamicChoice`、`AddEnumChoice` | 支持 `ModSettingsChoicePresentation.Stepper`（默认步进器）或 `Dropdown`（下拉列表）。 |
| 颜色选择器 | `AddColor` | 读写序列化颜色字符串（推荐十六进制），支持配置 `editAlpha` 与 HDR `editIntensity`。 |
| 单行文本 | `AddString` | 支持占位提示、`maxLength` 以及不阻断提交的无效态样式校验 `valueValidationVisual`。 |
| 多行文本 | `AddMultilineString` | 基于 `TextEdit`，支持占位提示与最大长度限制。 |
| 快捷键 / 输入绑定 | `AddKeyBinding`、`AddInputBinding` | `AddKeyBinding` 支持单键 `string` 或多键 `List<string>`（需显式传 `allowMultipleBindings: true`）；`AddInputBinding` 还可捕获 Godot/STS2 `action:` 动作令牌。 |
| 操作按钮 | `AddButton` | 支持 `Action` 或 `Action<IModSettingsUiActionHost>` 回调及 `ModSettingsButtonTone`（`Normal`、`Accent`、`Danger`）。 |
| 可编辑列表 | `AddList<TItem>` | 支持拖拽排序、自定义子项编辑器、可折叠项卡片、标题栏紧凑控件以及结构化剪贴板复制粘贴。 |
| 只读内容 | `AddHeader`、`AddParagraph`、`AddInfoCard`、`AddImage`、`AddRuntimeHotkeySummary` | 富文本段落、信息卡、纹理预览与运行时热键标签摘要。 |
| 子页面跳转 | `AddSubpage` | 跳转到同一模组下已注册的 `targetPageId`。 |
| 自定义 Godot 控件 | `AddCustom` | 通过 `Func<IModSettingsUiActionHost, Control>` 挂载任意自定义控件。 |

::: warning 请保持条目 ID 稳定
分组（section）与条目（entry）ID 会被用于页面/分组级剪贴板快照、`ModSettingsNavigator` 跳转定位与 UI 刷新跟踪。Mod 发布后请勿随意更改既有 ID。
:::

当可选项依赖运行时状态或其他设置项时，请使用 `AddDynamicChoice`。其 `optionsProvider` 会在控件创建、设置界面刷新以及下拉列表展开前重新求值；如果返回空列表，控件会暂时变为禁用状态，而不会篡改已保存的绑定值。

## 值绑定与组合装饰器

`ModSettingsBindings` 提供了面向持久化存储、内存临时状态以及外部配置文件的统一绑定工厂与装饰器：

| 绑定类型 / 工厂 | 适用场景 |
| :--- | :--- |
| `ModSettingsBindings.Global<TModel, TValue>(...)` | 绑定 `ModDataStore` 中 `SaveScope.Global` 模型的字段。 |
| `ModSettingsBindings.Profile<TModel, TValue>(...)` | 绑定 `ModDataStore` 中 `SaveScope.Profile`（按存档槽位隔离）模型的字段。 |
| `ModSettingsBindings.Create<TModel, TValue>(...)` | 显式指定 `SaveScope` 的数据存储绑定（`ModSettingsValueBinding<TModel, TValue>`）。 |
| `ModSettingsBindings.InMemory<TValue>(...)` | 仅存于内存、不落盘的临时绑定（`InMemoryModSettingsValueBinding<TValue>`），适合预览页或测试界面。 |
| `ModSettingsBindings.Callback<TValue>(...)` | 使用自定义读写与保存回调对接外部配置或旧版 JSON（`ModSettingsCallbackValueBinding<TValue>`）。 |
| `ModSettingsBindings.WithDefault(inner, defaultFactory)` | 为绑定附加默认值工厂，启用上下文菜单中的「恢复默认」（`DefaultModSettingsValueBinding<TValue>`）。 |
| `ModSettingsBindings.Project(parent, dataKey, getter, setter)` | 从父复合对象绑定中投影单个子字段并在写回时更新父对象（`ProjectedModSettingsValueBinding<TSource, TValue>`）。 |
| `ModSettingsBindings.WithAdapter(inner, adapter)` | 附加 `IStructuredModSettingsValueAdapter<TValue>`（如 `ModSettingsStructuredData.Json<T>()` 或 `.List<T>()`），提供深拷贝与剪贴板序列化支持。 |

```csharp
var rootBinding = ModSettingsBindings.Global<MySettings, MySettings>(
    "MyMod",
    "settings",
    model => model,
    (_, updated) => updated);

var volumeBinding = ModSettingsBindings.WithDefault(
    ModSettingsBindings.Project(
        rootBinding,
        "volume",
        model => model.Volume,
        (model, value) =>
        {
            model.Volume = value;
            return model;
        }),
    () => 80);
```

## 可见性、启用态与宿主界面控制

RitsuLib 会通过 `ModSettingsHostSurface` 标志位（`MainMenu`、`RunPause`、`CombatPause`、`All`、`None`）自动识别当前设置界面是从哪个游戏上下文打开的。你可以将宿主界面掩码与运行时条件组合使用，在战斗中隐藏或锁定高风险选项：

```csharp
page
    .WithVisibleOnHostSurfaces(ModSettingsHostSurface.MainMenu | ModSettingsHostSurface.RunPause)
    .WithReadOnlyOnHostSurfaces(ModSettingsHostSurface.CombatPause)
    .AddSection("advanced", section => section
        .WithTitle(ModSettingsText.Literal("高级选项"))
        .WithVisibleWhen(() => MyModRuntime.IsInitialized)
        .AddToggle("experimental_mode", ModSettingsText.Literal("实验模式"), experimentalBinding)
        .AddButton("reset_cache", ModSettingsText.Literal("重置缓存"), ModSettingsText.Literal("重置"), ResetCache)
        .WithEntryReadOnlyOnHostSurfaces("experimental_mode", ModSettingsHostSurface.CombatPause)
        .WithEntryVisibleWhen("reset_cache", () => MyModRuntime.ShowAdvancedOptions)
        .WithEntryEnabledWhen("reset_cache", () => MyModRuntime.CanResetCache));
```

- 页面与分组级别使用 `WithVisibleWhen`、`WithEnabledWhen`、`WithVisibleOnHostSurfaces` 与 `WithReadOnlyOnHostSurfaces`。
- 单个条目级别使用 `WithEntryVisibleWhen`、`WithEntryEnabledWhen` 与 `WithEntryReadOnlyOnHostSurfaces`，对按钮、列表、只读文本等所有条目类型均生效。
- 如需裁剪页面、分组或条目的上下文菜单能力，可使用 `WithMenuCapabilities(ModSettingsMenuCapabilities)` 或 `ConfigureEntryMenu(id, capabilities)`。

## 游戏内入口与编程式导航

在 **RitsuLib → 核心设置 → RitsuLib 界面语言** 中，可选择默认的「跟随游戏」或任一内置语言。此设置适用于 RitsuLib 的菜单、通知、文件对话框和诊断界面。设置页会立即刷新，重启后仍保留选择。游戏文本和其他模组提供的翻译沿用各自的语言。

玩家可以通过以下四种内建入口打开已注册的设置页面：

1. **主菜单快捷按钮**：位于原版「更新日志」按钮下方（由 RitsuLib 的全局设置 `main_menu_mod_settings_button_enabled` 控制）。该按钮同时承担框架健康状态指示器职责：左键打开 模组设置中心（若初始化严重失败则直接打开运行时诊断面板），右键随时打开运行时诊断面板。
2. **原生游戏设置 → 通用标签页**：RitsuLib 会在 `NSettingsScreen` 中注入 **Mod Settings (RitsuLib)** 与 **Open Logs Folder** 两行入口，在主菜单和对局内暂停菜单中均可使用。
3. **全局快捷键**：可在 RitsuLib → **核心设置** → `settings_open_hotkey` 中配置，从游戏内任意界面直接呼出独立设置中心。
4. **开发者控制台与代码跳转**：在控制台输入 `ritsulib settings open <modId> [pageId] [sectionId] [entryId]`，或在 Godot 主线程调用 `ModSettingsNavigator`：

```csharp
// 延迟排队导航（适合按钮回调等同步场景）
var queued = ModSettingsNavigator.RequestOpenByIds("MyMod", "MyMod", "general", "volume");

// 或异步等待界面完成滚动与定位
var result = await ModSettingsNavigator.OpenByIdsAsync("MyMod", "MyMod", "general", "volume");
```

## 自适应 BaseLib 模组配置集成

当玩家同时安装了 **BaseLib** 与 RitsuLib 时，两套设置体系会自动协同，模组作者无需维护两份界面：

- **BaseLib → RitsuLib 自动镜像**：RitsuLib 会自动发现 BaseLib 的 `ModConfig` 注册项，并在 RitsuLib 设置中心内生成代理页面（`BaseLibMirrorSource`）。
- **BaseLib 模组配置列表中的 RitsuLib 快捷入口**：玩家打开 BaseLib 的 `NModConfigSubmenu` 时，RitsuLib 会在列表底部附加一个 **RitsuLib Settings** 分组，包含 RitsuLib 自身以及所有在 `ModSettingsRegistry` 中原生注册、且当前可见的顶层模组。
  - **自适应 `PopulateModList` 挂钩**：同时兼容新版带搜索参数的 `PopulateModList(string filterText)` 与旧版无参 `PopulateModList()`，会随玩家输入 BaseLib 筛选框实时过滤快捷入口（当 BaseLib 列表无匹配项时，按回车可直接打开首个匹配的 RitsuLib 快捷项）。
  - **自适应 `NModListButton` 构造函数解析**：RitsuLib 会在运行时反射检查 `BaseLib.Config.UI.NModListButton` 的可用构造函数，优先选取首个参数为 `string` 且参数最少、后续参数带默认值或为可空/引用类型的兼容重载。因此无需编译期依赖，即可同时适配旧版单参数与新版双参数 `NModListButton` 构造签名。
  - **去重策略与程序集覆盖**：仅通过 BaseLib 镜像生成的页面默认不会重复出现在底部快捷列表中。模组也可通过程序集元数据显式开启或关闭自身的快捷入口：

```csharp
using System.Reflection;

// 显式控制指定模组是否显示在 BaseLib 列表底部的 RitsuLib 设置快捷分组中
[assembly: AssemblyMetadata("RitsuLib.BaseLibShortcut.Mod.MyMod.Enabled", "false")]
```

## 内置「关于与资源」设置页面

RitsuLib 在自身设置分组下内置了 **关于与资源**（`about`）子页面，方便玩家与测试人员一键核对运行环境并访问官方资源：

- **框架信息概览**：实时展示 RitsuLib 版本号（开发构建含详细信息）、检测到的《杀戮尖塔 2》游戏宿主版本、当前运行的 `Sts2ApiCompat` ABI 兼容基线（当新游戏版本因无破坏性 API 变更而沿用既有 ABI 基线时，还会附带前向兼容说明）、已检测到的 BaseLib 版本（若安装）以及 MIT 开源许可声明。
- **官方资源链接**（通过 `OS.ShellOpen` 在系统浏览器中安全打开）：
  - **文档站点**（`https://sts2-ritsulib.ritsukage.com/`）
  - **公开遥测统计看板**（`https://ritsulib-stats.ritsukage.com/`）
  - **GitHub 源码仓库**（`https://github.com/BAKAOLC/STS2-RitsuLib`）
  - **版本发布与下载（Releases）**
  - **问题反馈（Issue tracker）**
  - **Steam 创意工坊页面**
- **故障排查快捷操作**：内置直达 **运行时诊断面板** 与 **日志文件夹** 的操作按钮。
