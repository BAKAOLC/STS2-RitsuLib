# STS2-RitsuLib

[![Dev build](https://github.com/BAKAOLC/STS2-RitsuLib/actions/workflows/dev-build.yml/badge.svg?branch=dev)](https://github.com/BAKAOLC/STS2-RitsuLib/actions/workflows/dev-build.yml)
[![Release](https://img.shields.io/github/v/release/BAKAOLC/STS2-RitsuLib)](https://github.com/BAKAOLC/STS2-RitsuLib/releases)
[![NuGet](https://img.shields.io/nuget/v/STS2.RitsuLib)](https://www.nuget.org/packages/STS2.RitsuLib)
[![License](https://img.shields.io/github/license/BAKAOLC/STS2-RitsuLib)](LICENSE)

面向《杀戮尖塔 2》Mod 作者的共享框架库。

[文档站](https://sts2-ritsulib.ritsukage.com/zh-cn/) |
[公开数据统计](https://ritsulib-stats.ritsukage.com/) |
[Release](https://github.com/BAKAOLC/STS2-RitsuLib/releases) |
[赞助支持](https://sts2-ritsulib.ritsukage.com/zh-cn/support) |
[English README](README.md)

RitsuLib 为 Mod 作者提供一层稳定的 API，用来处理内容注册、生命周期、Harmony 补丁、持久化、设置界面、本地化、音频、运行时 UI、诊断和兼容辅助。它与游戏原生 API、
[BaseLib](https://github.com/Alchyr/BaseLib-StS2) 等库并存，不替代它们。

## 覆盖范围

| 领域 | 示例 |
| --- | --- |
| 内容编写 | 卡牌、遗物、药水、角色、事件、遭遇、时间线、解锁、关键词、标签 |
| 运行时接入 | 生命周期事件、补丁辅助、Godot 脚本注册、自定义目标、运行时快捷键 |
| 数据与设置 | JSON 持久化、跑局存档数据、数据迁移、玩家可编辑设置页 |
| 表现层 | FMOD 辅助、顶栏按钮、卡堆、Toast、Shell 主题、导出辅助 |
| 兼容与诊断 | API 能力门控、诊断日志、启动审计、适合 analyzer 的工程约定 |

```mermaid
flowchart LR
    Mod[你的 Mod] --> NuGet[STS2.RitsuLib NuGet]
    Mod --> Manifest[mod_manifest 依赖]
    Manifest --> Runtime[STS2-RitsuLib 运行时 Mod]
    Runtime --> Registries[内容与 UI 注册器]
    Runtime --> Lifecycle[生命周期与补丁]
    Runtime --> Data[持久化与设置]
    Runtime --> Diagnostics[诊断与兼容]
```

## 安装

在 Mod 项目中引用 NuGet 包：

```xml
<PackageReference Include="STS2.RitsuLib" />
```

然后在模组清单（`<modid>.json`）中声明 `STS2-RitsuLib` 运行时依赖：

```json
{
  "dependencies": [
    { "id": "STS2-RitsuLib" }
  ]
}
```

如果项目没有启用 Central Package Management（中央包管理），让包管理器或 IDE 自己选择当前兼容的包版本，不要从 README 里抄固定的版本号。

## 包选择

| 场景 | 编译期包 | 运行时安装 |
| --- | --- | --- |
| 当前最高支持的游戏 API，通常是游戏 beta 分支 | `STS2.RitsuLib` | GitHub Release 中的 `STS2-RitsuLib` |
| 稳定分支或旧游戏 API 分支 | `STS2.RitsuLib.Compat.<api-version>` | 匹配的 release 资产或变体包 |
| 玩家需要一个文件夹同时兼容多个 API 分支 | 你的 Mod 仍只引用一个包 | `STS2-RitsuLib.<version>.variant-pack.zip` |

所有运行时包均安装为完整的 `mods/STS2-RitsuLib/` 文件夹。根目录的 `STS2-RitsuLib.dll` 是加载器；公共代码、通用 UI 和设置模块放在 `shared/`，兼容入口与游戏集成放在 `compat/<api-version>/`。变体包包含多个 API 版本，但公共模块只保留一份。安装时必须保留整个目录、两个子目录及模块清单，不能只复制根 DLL。

图像、多语言与内置主题统一放在安装目录的资源文件 `assets.rpak` 中，供各游戏版本共用，包含开发用 Debug 构建，安装时需一并保留。

现有 NuGet 引用和命名空间继续受支持。NuGet 会提供所有编译期模块，兼容入口通过类型转发支持已有 Mod 二进制。手动引用程序集时，需要引用同一包中的兼容入口、Runtime、Shared、Ui 和 Settings DLL。自行枚举单个程序集类型的反射代码需要适应类型分布在多个程序集中的变化。

目录引用可直接导入安装目录中的 `RitsuLib.References.props`，自动添加全部五个程序集引用。单版本安装会自动选择唯一目标；引用 Bundle 时先指定编译目标：

```xml
<PropertyGroup>
    <RitsuLibReferenceTarget><api-version></RitsuLibReferenceTarget>
</PropertyGroup>
<Import Project="path/to/STS2-RitsuLib/RitsuLib.References.props" />
```

该入口不会把框架复制进子 Mod 目录，运行时仍需单独完整安装。库本身统一使用标准 .NET 的 Debug/Release 配置，显式引用 GodotSharp 和源码生成器，构建不需要 Godot 项目、编辑器或导出流水线。

通用控件、布局容器、界面主题和通知由 UI 模块提供，不依赖 Settings 程序集。新增的通用入口包括 `RitsuControlFactory`、`RitsuVerticalStack` 和 `RitsuFixedWidthScrollContent`；已有 `ModSettings*` 控件名称保留，以维持兼容。

主包 `STS2.RitsuLib` 会跟随本仓库支持的《杀戮尖塔 2》最高 API 兼容基线。兼容目标表示**破坏性 API 变更的 ABI 基线**（`>= 基线版本`），而非逐一列举所有游戏版本；无破坏性变更的新游戏版本会自动运行在不超过宿主的最高兼容基线上。由于最高 API 基线通常对应 beta 分支，如果你的 Mod 面向旧公开游戏分支，请使用对应的 compat 包。

## 常用入口

大多数 Mod 从这些 API 开始：

| 需求 | 使用 |
| --- | --- |
| 注册模型、关键词、Epoch、卡堆和顶栏按钮 | `RitsuLibFramework.CreateContentPack(modId)` |
| Patch 游戏方法并保留诊断信息 | `RitsuLibFramework.CreatePatcher(modId, patcherName)` |
| 响应框架或游戏时机 | `RitsuLibFramework.SubscribeLifecycle<TEvent>(...)` |
| 存储档案或账号数据 | `RitsuLibFramework.BeginModDataRegistration(modId)` 与 `GetDataStore(modId)` |
| 存储跑局内数据 | `RitsuLibFramework.GetRunSavedDataStore(modId)` |
| 添加玩家可编辑设置页 | `RitsuLibFramework.RegisterModSettings(modId, configure)` |

最小 content pack 注册示例：

```csharp
RitsuLibFramework.CreateContentPack("MyMod")
    .Card<MyCardPool, MyStrike>()
    .Relic<MyRelicPool, MyStarterRelic>()
    .Apply();
```

建议从 [快速入门](https://sts2-ritsulib.ritsukage.com/zh-cn/guide/getting-started) 开始，再按正在编写的功能阅读对应专题。

## 文档

| 主题 | 链接 |
| --- | --- |
| 快速入门 | https://sts2-ritsulib.ritsukage.com/zh-cn/guide/getting-started |
| 内容编写 | https://sts2-ritsulib.ritsukage.com/zh-cn/guide/content-authoring-toolkit |
| 生命周期事件 | https://sts2-ritsulib.ritsukage.com/zh-cn/guide/lifecycle-events |
| 补丁 | https://sts2-ritsulib.ritsukage.com/zh-cn/guide/patching-guide |
| 持久化 | https://sts2-ritsulib.ritsukage.com/zh-cn/guide/persistence-guide |
| Mod 设置 | https://sts2-ritsulib.ritsukage.com/zh-cn/guide/mod-settings |
| 诊断与兼容 | https://sts2-ritsulib.ritsukage.com/zh-cn/guide/diagnostics-and-compatibility |
| 公开 API 参考 | https://sts2-ritsulib.ritsukage.com/zh-cn/api/ |

RitsuLib 自带文档偏重简明的功能参考。更完整的中文《杀戮尖塔 2》模组制作流程请看：

[SlayTheSpire2 Modding Tutorials](https://glitchedreme.github.io/SlayTheSpire2ModdingTutorials/index.html)

## 相关库

如果 Mod 需要随从、召唤物、组件卡牌、守护等机制，推荐优先使用
[MinionLib](https://github.com/FuYnAloft/MinionLib)。它专门处理随从创建与召唤、随从主动行动、随从相关卡牌交互、守护机制、自定义目标和随从位置系统。RitsuLib 保持为通用框架层，不试图替代这类专用库。

## 可选分析器

旧的配套分析器
[STS2-ModAnalyzers-RitsuLib](https://github.com/BAKAOLC/STS2-ModAnalyzers-RitsuLib)
（包名：`STS2.ModAnalyzers.RitsuLib`）已经归档，不再维护。

RitsuLib 风格项目的推荐可选分析器是
[STS2RitsuLibModAnalyzers](https://github.com/Miooowo/STS2-RitsuLibModAnalyzers)
（包名：`Miooowo.STS2RitsuLib.ModAnalyzers`）。它提供 RitsuLib 本地化与资源路径相关的 Roslyn 诊断，并且包内
`buildTransitive` 会自动把常见项目文件传给 analyzer。

该分析器由第三方提供、维护和支持；RitsuLib 不保证它与当前 RitsuLib 的能力完全对齐，也不保证分析器的所有行为都正确。

## 联系方式与问题反馈

- **问题反馈**：[GitHub Issues](https://github.com/BAKAOLC/STS2-RitsuLib/issues)
- **联系邮箱**：[utsumabo@ritsukage.com](mailto:utsumabo@ritsukage.com)

反馈 Bug 时请**优先附带原始 `godot.log` 日志**（或 RitsuLib 自检导出的 `.zip` 诊断包），不要使用 AI 提炼的精简说明替代原始日志——AI 摘要会丢失完整堆栈与运行上下文，没有实际排查意义。

## 参与开发

开发环境配置、代码与公共 API 约定、验证要求和 PR 准备流程见 [贡献指南](CONTRIBUTING.zh.md)。

## 致谢

感谢开发过程中提供过帮助的人们和所有使用者，完整名单见 [ACKNOWLEDGEMENTS.md](ACKNOWLEDGEMENTS.md)。

## 许可证

MIT
