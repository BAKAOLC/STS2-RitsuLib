# 参与 RitsuLib 开发

[English](CONTRIBUTING.md)

欢迎提交 Issue、修复 Bug、贡献可复用 API、完善文档或参与翻译。每次提交请聚焦于一个明确的问题或使用场景。

## 问题反馈与功能建议

提交前请先搜索已有 Issue，再按仓库的 Issue 模板新建反馈。

- **Bug 反馈**：请附带游戏与 RitsuLib 版本、相关模组列表、复现步骤、预期与实际行为，以及**原始 `godot.log` 日志文件**（或 RitsuLib 自检导出的 `.zip` 诊断包）。请勿用 AI 提炼的精简说明替代原始日志，以免丢失排查所需的完整堆栈与上下文。
- **新增 API 或较大改动**：实现前请先通过 Issue 说明使用方模组的具体需求，并与维护者对齐设计方案。

游戏运行时日志位于用户数据目录下：

- Windows：`%AppData%\SlayTheSpire2\logs\godot.log`
- macOS：`~/Library/Application Support/SlayTheSpire2/logs/godot.log`
- Linux：`~/.local/share/SlayTheSpire2/logs/godot.log`

分享日志前请自行移除其中的敏感个人信息。

## 开发环境

### 依赖工具

- 支持 `net9.0` 的 .NET SDK
- Node.js 与 npm（用于构建内置日志查看器）
- `uv`（用于运行 Python 构建、打包与资源脚本）
- 与目标 API 匹配的《杀戮尖塔 2》游戏程序集

建议使用 Rider（或带 ReSharper 的 Visual Studio）打开 `STS2-RitsuLib.sln`，以直接使用仓库配置的格式化与代码检查规则。

### 本地路径配置（`local.props`）

项目会自动查找默认 Steam 安装路径。如需手动指定路径，可参照 [local.props.template](local.props.template) 在仓库根目录创建 `local.props`（已加入 `.gitignore`）：

- `Sts2Dir`：用于本地测试与部署的游戏安装目录。
- `Sts2ApiSignatureRoot`：版本化 API 签名程序集根目录（每个 `<root>/<api-version>/` 目录需包含 `sts2.dll`、`0Harmony.dll` 和 `SmartFormat.dll`）。可复现的多版本兼容构建需配置此项；省略时将回退至本地已安装的游戏程序集。

## 构建与打包

构建前请先关闭游戏以避免文件占用，然后在仓库根目录运行：

```powershell
dotnet build STS2-RitsuLib.sln
```

默认 `Debug` 构建会针对最新 API 基线编译、生成 manifest、构建日志查看器与 `assets.rpak`，并将完整的单目标运行时部署至 `<Sts2Dir>/mods/STS2-RitsuLib/`。

日常开发使用 `Debug`，分发打包使用 `Release`。常用 CLI 命令：

```powershell
uv run python scripts/build_cli.py build
uv run python scripts/build_cli.py build --compat-targets all
uv run python scripts/build_cli.py pack --compat-targets <api-version>
uv run python scripts/build_cli.py bundle
```

- `build` 默认为 `Debug` 与最新 API 目标，并保留最新目标复制到 `<Sts2Dir>/mods/STS2-RitsuLib/` 的行为。
- `pack` 默认为 `Release` 与最新目标，`bundle` 默认为 `Release` 与全部声明目标；两者仅生成分发产物，不会安装到游戏目录。
- 以上命令均支持 `--configuration`、`--compat-targets`、`--signature-root` 与 `--game-dir`，多个兼容目标始终按顺序构建。

### 内置资源（`assets/`）

随附图像、多语言文本与主题文件位于 `assets/`（`images/`、`localization/`、`themes/`），常规构建会自动打包为各兼容目标共用的 `assets.rpak`。

仅需重新打包或查看/编辑 `assets.rpak` 时，无需执行 .NET 构建：

```powershell
# 从仓库 assets/ 重新生成
uv run python scripts/build_cli.py assets

# 将已有 assets.rpak 导出到空目录编辑并重新打包
uv run python scripts/build_cli.py assets --extract /path/to/assets.rpak --output /path/to/editable-assets
uv run python scripts/build_cli.py assets --source /path/to/editable-assets --output /path/to/assets.rpak
```

可附加 `--configuration Debug` 输出到 Debug 目录，或通过 `--compression auto`（常规构建传 `/p:RitsuLibAssetCompression=auto`）启用按条目自动压缩。

### 构建产物目录

构建配置与输出路径集中定义在 [build/RitsuLib.Build.props](build/RitsuLib.Build.props)。

| 产物 | 目录 |
| --- | --- |
| 兼容入口与编译期引用 | `artifacts/bin/<configuration>/<api>/` |
| 各组件构建输出 | `artifacts/modules/<configuration>/shared/<project>/` 与 `compat/<api>/` |
| 中间构建文件 | `artifacts/obj/<project>/<configuration>/<api>/` |
| 完整单目标安装目录 | `artifacts/runtime/<configuration>/<api>/` |
| 完整多目标合并目录 | `artifacts/bundle/<configuration>/` |
| NuGet 与符号包 | `artifacts/packages/<configuration>/nuget/` |
| GitHub 发布 ZIP | `artifacts/packages/<configuration>/github/` |

## 模块结构

模块归属定义在 [build/RitsuLib.Modules.items](build/RitsuLib.Modules.items)，兼容 API 目标声明在 [build/RitsuLib.Compatibility.props](build/RitsuLib.Compatibility.props)。

| 模块 | 职责 |
| --- | --- |
| `Shared` | 稳定公共契约、工具类、本地化与核心基础设施 |
| `Ui` | 通用 UI 控件、Shell 主题、浮层管理、弹窗与轻提示（仅依赖 `Shared`） |
| `Settings` | 模组设置注册、持久化与设置菜单界面（依赖 `Shared` 和 `Ui`） |
| `Runtime` | 面向特定游戏版本的《杀戮尖塔 2》集成、补丁与内容注册 |
| `Loader` / 根项目门面 | 模组根目录运行时加载器；自动生成的类型转发兼容入口 |

- `Shared`、`Ui`、`Settings` 与加载器固定针对 `RitsuLibSharedApiCompat` 编译，不随所选 `Runtime` 目标变化。
- 随游戏版本变化的 API 调用应通过内部宿主契约收敛在 `Runtime` 中。
- `Ui` 中的通用控件不应依赖 `Settings` 的设置注册体系。

## 代码与 API 规范

- 遵守 [.editorconfig](.editorconfig)，保持与相邻代码一致的风格。
- 标识符与实现注释统一使用英文，面向用户的界面文本放入本地化文件。
- 游戏行为调整通过模组代码、补丁与自有资源实现；游戏本体文件与恢复源码仅作只读参考。
- `public` 与 `protected` API 视为长期兼容承诺：保持源码与二进制兼容，完善参数校验，明确失败处理、冲突策略与回调顺序，并兼顾多模组并存和资源生命周期。
- 公共与受保护 API 需提供中英文双语 XML 文档注释，说明用途、参数、返回值及生命周期要求。

## 验证要求

- **C# 改动**：使用仓库配置的 ReSharper 格式化修改过的文件并解决全部检查问题，确认构建通过，在游戏内实际验证功能并检查 `godot.log`。修改公共 API 时，还应同步构建并测试使用方模组。
- **兼容性与打包改动**：按 [build/RitsuLib.Compatibility.props](build/RitsuLib.Compatibility.props) 中声明的 `RitsuLibCompatTargets`，配合对应签名程序集依次执行 `/p:Sts2ApiCompat=<version>` 构建。也可在本地运行完整 CI 打包验证（不会修改游戏目录）：

```powershell
uv run python scripts/ci/ci_build.py --signature-root <path-to-signatures>
```

- **文档改动**：核对链接、代码示例及中英文一致性。修改 `docs/` 下的 VitePress 文档站时，请使用 [docs/package.json](docs/package.json) 与 [.github/workflows/gh-pages.yml](.github/workflows/gh-pages.yml) 指定的工具版本，在 `docs/` 目录执行：

```powershell
cd docs
pnpm install --frozen-lockfile
pnpm build
```

并在本地预览确认受影响页面的排版与导航正常。

## 提交 Pull Request

- PR 合并目标（base 分支）默认选择 `dev`，除非维护者另行指定。
- 按 [PR 模板](.github/PULL_REQUEST_TEMPLATE.md) 说明问题背景、行为变化、已测试的游戏/API 版本及尚未完成的检查项；涉及 UI 改动请附上截图。
- 保持改动聚焦，中英文文档同步更新。
- 请勿提交 `local.props`、游戏二进制文件或构建生成产物；版本与发布元数据调整请先与维护者协调。
