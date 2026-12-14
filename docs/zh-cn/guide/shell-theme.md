---
title: "UI 壳层、主题与运行时控件"
description: "基于 RitsuLib Shell 主题（v2 .theme.json）、模块主题作用域、标准化 UI 层级、模态框、浮动通知、运行时快捷键、顶栏按钮与自定义卡堆构建统一的游戏内界面。"
---

# UI 壳层、主题与运行时控件

除了 模组设置页面之外，RitsuLib 还提供了一整套运行时 UI 基础设施，涵盖动态主题引擎、标准化 `CanvasLayer` 层级管理、模态对话框、浮动通知（Toast）、运行时快捷键、原版顶栏按钮与额外手牌区，帮助模组界面与《杀戮尖塔 2》原生界面自然融合且互不遮挡。

## Shell 主题引擎

RitsuLib 的设置中心、模态框、文件选择器、目录浏览器与浮动通知都会从 `RitsuShellThemeRuntime` 发布的不可变快照 `RitsuShellTheme` 中读取颜色、字体、间距与组件状态令牌。

大多数模组直接跟随当前活动主题即可，无需硬编码颜色值；仅当你的模组包含成套自定义界面且需要独立视觉风格时，再新增自定义主题或模块主题作用域。

### 精简版 v2 `.theme.json` 格式

内置主题（`default`、`ocean`、`forest`、`amethyst`、`oled`、`paper`、`sakura`、`terracotta`、`warm` 及其 `-rounded` 圆角变体）均采用 v2 架构（`schemas/ui/shell/v2/schema.json`）。主题可以通过 `inherits` 继承基础主题并仅覆盖语义化 `palette` 令牌；同时框架也向下兼容旧版 v1 W3C Design Tokens 格式（`$value` / `$type`）。

```json
{
  "$schema": "https://raw.githubusercontent.com/BAKAOLC/STS2-RitsuLib/main/schemas/ui/shell/v2/schema.json",
  "themeFormatVersion": 2,
  "themeVersion": 1,
  "id": "my-midnight",
  "displayName": "My Midnight",
  "inherits": "default",
  "palette": {
    "canvas": "#101F28",
    "sidebar": "#0B171F",
    "panel": "#172C36",
    "accent": "#70D8DF",
    "accentHover": "#A5F0EF",
    "primary": "#EAF7F8",
    "body": "#D3E8EB"
  }
}
```

::: tip 磁盘主题热重载
首次加载时，RitsuLib 会将内置 `.theme.json` 文件提取到全局主题目录（`RitsuShellThemePaths.GetShellThemesDirectoryVirtual()`）。在 RitsuLib → **核心设置** 中可以直接打开主题文件夹、实时编辑 `.theme.json` 并从磁盘重载（若 JSON 语法有误，框架会保留上一个有效快照并在日志中告警），或一键还原内置默认文件。
:::

### 注册主题、模块作用域与无泄漏实时绑定

使用 `RitsuShellThemeCatalog` 从 JSON 注册全局或模块私有主题，使用 `RitsuShellThemeRuntime.RegisterModTokens` 贡献模组默认扩展令牌，并通过 `RitsuShellThemeBinding.Attach` 让 Godot 控件安全响应主题切换：

```csharp
using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

public sealed partial class MyThemedPanel : PanelContainer
{
    private RitsuShellThemeBinding? _themeBinding;

    public override void _Ready()
    {
        // 可选：为本模组 UI 创建独立主题作用域
        // （默认值为 RitsuShellThemeScope.FollowShellThemeId，即跟随全局主题）
        var scope = RitsuShellThemeRuntime.GetOrCreateModuleScope("MyMod");

        // 自动配对 TreeEntered / TreeExited 订阅与解绑、按 SnapshotVersion 去重，
        // 并延迟到 Godot 主线程安全应用主题变更。
        _themeBinding = RitsuShellThemeBinding.Attach(
            this,
            scope,
            theme =>
            {
                AddThemeStyleboxOverride("panel", RitsuShellPanelStyles.CreateFramedPanel(theme));
            },
            applyImmediately: true);
    }
}
```

- 调用 `RitsuShellThemeCatalog.RegisterGlobalThemeJson(modId, json)` 可向全局主题下拉列表贡献新主题；调用 `RitsuShellThemeCatalog.RegisterModuleThemeJson(moduleId, json)` 则将其限定在指定模块的 `RitsuShellThemeScope` 内。两者均返回 `IDisposable` 租约句柄。
- `RitsuShellThemeBinding` 内置了对已释放、待删除、已出树及对象池复用节点的防护（复用池化控件时调用 `RebindForPool(...)` 即可）。

## 标准化 UI 层级、叠层宿主与共享组件

为避免多个模组的 HUD、工作区、模态框与提示卡因随意填写 `CanvasLayer.Layer` 而相互遮挡，RitsuLib 在 `RitsuUiLayer` 中定义了统一的层级区间：

| 常量 | 层级值 | 用途说明 |
| :--- | :--- | :--- |
| `BehindGame` / `GameRoot` | `-10` / `0` | 游戏根画布底层与默认游戏根画布层。 |
| `CombatHud` | `4` | 紧邻战斗场景之上的战斗内 HUD 叠层。 |
| `NativeDevConsole` | `10` | 原版开发者控制台参考层级。 |
| `CombatOverlay` | `20` | 战斗作用域浮动叠层与辅助窗口。 |
| `PersistentHud` | `30` | 跨房间或常驻型模组 HUD 面板。 |
| `AboveCapstone` | `60` | 在原版地图/顶层界面之上仍保持可见的模组叠层。 |
| `ModWorkspace` | `80` | 位于 RitsuLib 模组设置工作区之下的大型模组工作区。 |
| `Workspace` | `100` | RitsuLib 模组设置中心与可视化开发工具停靠栏。 |
| `Modal` .. `MaxModal` | `120` .. `127` | 由 `RitsuModalHost` 托管的嵌套模态对话框。 |
| `BlockingProgress` | `128` | 阻塞式进度遮罩层（如云同步、批量导出）。 |
| `Dialog` / `Popup` | `132` / `148` | 高优先级对话框（`RitsuFileDialog`）及瞬态弹出菜单/下拉框。 |
| `Toast` / `Tooltip` | `160` / `180` | 全局浮动通知层与富文本提示卡层。 |
| `TopmostInspector` | `200` | 最顶层运行时诊断与界面检查器。 |

通过 `RitsuUiLayerService.CreateLayer` 可以创建受管的 `RitsuOverlayLayerHost`，自动按 `RitsuOverlayVisibilityPolicy` 控制显隐，并自动将该层内控件触发的原版 STS2 悬停提示路由到本层专用容器：

```csharp
using STS2RitsuLib.Ui;
using STS2RitsuLib.Ui.Overlay;

var host = RitsuUiLayerService.CreateLayer(
    "MyModCombatHud",
    layer: RitsuUiLayer.CombatHud,
    policy: new RitsuOverlayVisibilityPolicy
    {
        CombatOnly = true,
        HideWhenCapstoneOpen = true,
        HideWhenWorkspaceOpen = true,
        HideWhenBlockingOverlayActive = true,
        HideDuringTransition = true,
    },
    registerHoverTips: true);

host.Root.AddChild(new MyThemedPanel());
```

在同一套 Shell 主题体系上，RitsuLib 还提供了多个开箱即用的公共组件：

- **`RitsuModalHost`**：提供 `ShowConfirm`、`ShowNotice` 与 `OpenCustom`，支持自动嵌套叠层（最高至 `RitsuUiLayer.MaxModal`）、键盘/手柄焦点捕获与 `RitsuBlockingOverlayRegistry` 协同。
- **`RitsuFloatingWindow`**：支持拖拽、八方向缩放以及窗口几何状态（`RitsuFloatingWindowGeometry`）持久化的主题浮动窗口。
- **`RitsuFileDialog`**：支持文件选择、目录选择与保存模式的主题文件对话框，带手柄导航、图片缩略图与收藏夹记忆。
- **`RitsuCatalogBrowser`**：面向大数据集的虚拟化可搜索目录浏览器，支持单选筛选组与可选详情栏。
- **`RitsuTooltipService` 与 `RitsuScrollContainer`**：位于 `RitsuUiLayer.Tooltip`、带视口防溢出与避让光标的富文本提示卡，以及支持滚动条预留槽位与 `RitsuScrollFollowState` 尾部跟随的滚动容器。

## 浮动通知（Toast）

需要向玩家传达不打断操作的简短运行时反馈时，使用 `RitsuToastService`。所有通知都会遵循当前 Shell 主题，以及玩家在 RitsuLib 设置页中配置的锚点位置（`RitsuToastAnchor`）、队列上限与动画预设（`RitsuToastAnimationPreset`）：

```csharp
using STS2RitsuLib.Ui.Toast;

// 快捷一次性通知
RitsuToastService.ShowInfo("设置已保存。", "My Mod");
RitsuToastService.ShowWarning("可选音频 Bank 加载失败。", "My Mod");
RitsuToastService.ShowError("缺少必需的资源包。", "My Mod");

// 可跟踪的持久通知：支持原位更新文案与手动关闭
var handle = RitsuToastService.ShowTracked(
    RitsuToastRequest.Info("正在导出数据...", "My Mod")
        .Persistent());

handle.UpdateBody("导出完成。");
handle.ResetDuration(2.5d);

// 或在取消路径中提前关闭：
handle.Close();
```

限时通知会自动显示一条剩余时间进度条；持久通知默认不显示进度条，除非显式设置 `ProgressFraction`（自动钳位到 `0`～`1`）。

## 运行时快捷键

当某个快捷操作需要在设置界面之外随时响应时，通过 `RuntimeHotkeyService` 注册运行时快捷键。它支持规范化组合键与 Godot 输入动作（`RuntimeHotkeyService.ActionBinding`），默认在文本输入或开发者控制台可见时自动抑制触发，并返回可动态改绑的 `IRuntimeHotkeyHandle`：

```csharp
using STS2RitsuLib.RuntimeInput;

var handle = RuntimeHotkeyService.Register(
    "Ctrl+Shift+M",
    ToggleMyOverlay,
    new RuntimeHotkeyOptions
    {
        Id = "my_mod.toggle_overlay",
        DisplayName = "切换叠层面板",
        Description = "显示或隐藏 My Mod 的状态叠层。",
        Category = "My Mod",
        MarkInputHandled = true,
    });

// 当设置页中的键位发生变化时动态重绑：
handle.TryRebind("Alt+M", out _);
```

- 向 `RuntimeHotkeyService.Register` 传入 `IEnumerable<string>` 即可为同一操作注册多组快捷键。
- 如需接入 Steam Input，配合 `action:` 绑定设置 `ExposeToSteamInput = true`，并通过 `RitsuSteamInputActionRegistry.RegisterAction(...)` 注册数字动作。
- 在 模组设置页中用 `AddKeyBinding` 或 `AddInputBinding` 提供改绑控件，用 `AddRuntimeHotkeySummary` 展示只读绑定标签；同时所有已注册快捷键都会自动汇总在 RitsuLib 内置的 **已注册热键** 设置页中。

## 顶栏按钮

通过内容包（`TopBarButtonOwned`）或 `ModTopBarButtonRegistry.For(modId).RegisterOwned(...)`，可以在原版顶部栏 `NTopBar` 牌组按钮旁挂载自定义操作按钮：

```csharp
using STS2RitsuLib;
using STS2RitsuLib.TopBar;

RitsuLibFramework.CreateContentPack("MyMod")
    .TopBarButtonOwned("my_panel", new ModTopBarButtonSpec
    {
        IconPath = "res://MyMod/images/ui/my_panel.png",
        Order = 10,
        OnClick = context => context.ToggleCapstoneScreen(MyPanelScreen.Create(context.Player)),
        VisibleWhen = context => context.Player != null,
        IsOpenWhen = _ => MyPanelScreen.IsCurrentlyOpen,
        CountProvider = context => GetUnreadBadgeCount(context.Player),
    })
    .Apply();
```

- `TopBarButtonOwned("my_panel", ...)` 会生成带模组前缀的全局 ID（例如经 `ModContentRegistry.GetQualifiedTopBarButtonId` 生成的 `MYMOD_TOPBARBUTTON_MY_PANEL`）。
- 请在 `static_hover_tips.json` 中提供对应的 `` `{id}.title` `` 与 `` `{id}.description` `` 键以完成悬停提示本地化。
- 如果偏好特性自动注册，可实现 `IModTopBarButtonHandler` 并在类型上标注 `[RegisterOwnedTopBarButton]`。
- `VisibleWhen`、`IsOpenWhen` 与 `CountProvider` 会在 `_Process` 中求值，请保持轻量；`CountProvider` 返回负数时会隐藏角标数字。

## 自定义卡堆与额外手牌区

自定义卡堆既可用于无界面战斗存储与顶栏/底角牌堆按钮，也支持渲染为可交互的 `ExtraHand` 额外手牌区。`ExtraHand` 复用原版手牌 Holder，完整支持悬停放大、关键词提示、手柄焦点、可打出发光，并可选择接入原版目标选择、资源支付、钩子、行动队列与去向牌堆流程手动出牌。

```csharp
using Godot;
using STS2RitsuLib;
using STS2RitsuLib.CardPiles;

RitsuLibFramework.CreateContentPack("MyMod")
    .CardPileOwned("archive", new ModCardPileSpec
    {
        Style = ModCardPileUiStyle.ExtraHand,
        Anchor = ModCardPileAnchor.AtCenter(new Vector2(260f, 520f)),
        CardShouldBeVisible = true,
        ExtraHand = new ModCardPileExtraHandSpec
        {
            Direction = ModExtraHandLayoutDirection.Vertical,
            Spacing = 86f,
            CardScale = Vector2.One * 0.55f,
            HoverScale = Vector2.One,
            ShowPlayableGlow = true,
            AllowCardPlay = true,
        },
    })
    .Apply();
```

- **布局模式**：默认的 `ModExtraHandLayoutDirection.VanillaHand` 完全复刻原版手牌的动态扇形、旋转、悬停抬升与邻牌让位；选择 `Horizontal` 或 `Vertical` 则按 `Spacing`、`CardScale` 与 `HoverScale` 线性排列。
- **自定义动效与飞行端点**：通过 `ModCardPileExtraHandSpec` 的 `LayoutResolver`、`OnCardVisualCreated`、`OnCardArrived` 定制逐卡变换与入场动效；通过 `ModCardPileSpec` 的 `FlightStartPositionResolver` 与 `FlightTargetPositionResolver` 重定向原版洗牌/加牌飞行动画端点。
- **手动出牌语义**：玩家手动打出额外手牌区的卡牌时，RitsuLib 会临时将其桥接到后端原版手牌，从而使封闭的原版 `PlayCardAction` 正常接受该牌；取消选目标或取消排队动作后会自动还原至来源牌堆。因此目标选择期间检查 `PileType.Hand` 的原版逻辑会将其视为手牌，符合“可打出额外手牌”的直觉语义。
- **稳定 local stem 与本地化**：卡堆 ID 会进入 UI 文本、持久化状态与本地化键名，请保持稳定，并在 `static_hover_tips.json` 中补充 `` `{pileId}.title` ``、`` `{pileId}.description` `` 与 `` `{pileId}.empty` `` 条目。
