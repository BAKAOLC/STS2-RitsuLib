---
title: "快速入门"
description: "从零配置接入 RitsuLib 的《杀戮尖塔 2》模组项目：统一产物命名、Sts2ApiCompat 引用与最小 [ModInitializer] 入口。"
---

# 快速入门

本指南带你从零搭建一个规范的 RitsuLib 模组项目，覆盖环境准备、产物命名、依赖引用、`[ModInitializer]` 初始化入口以及第一张卡牌的注册。

## 环境前提

| 依赖项 | 说明 |
| --- | --- |
| **.NET SDK** | `.NET 9.0`（`net9.0`），推荐开启 `<Nullable>enable</Nullable>` 与隐式全局引用。 |
| **《杀戮尖塔 2》游戏本体** | 本地已安装游戏，供 MSBuild 引用游戏数据目录中的 `sts2.dll`、`0Harmony.dll` 与 `SmartFormat.dll`。 |
| **RitsuLib 运行时** | 运行游戏时需已在 `<Sts2Dir>/mods/STS2-RitsuLib/` 安装完整运行包（或通过 Steam 创意工坊订阅）。 |
| **Godot / MegaDot（按需）** | 仅当模组包含 `.tscn` 场景或其它需打入 `.pck` 的 Godot 资源（`"has_pck": true`）时需要。 |

## 目录结构与统一产物命名

新创建的模组应以清单中的 `id` 命名全部部署产物，确保构建输出的 DLL、清单 JSON 与可选 PCK 共享同一基名：`<modid>.dll`、`<modid>.json` 与 `<modid>.pck`。

<FileTree :lines='["- mods/","  - MyMod/","    - **MyMod.dll** # 编译输出的模组程序集（AssemblyName 与 mod id 一致）","    - **MyMod.json** # 模组清单（文件名与清单内 \"id\" 一致）","    - **MyMod.pck** # 可选 Godot 资源包（has_pck 为 true 时需要）"]' />

### 模组清单（`<modid>.json`）

在清单中使用 RitsuLib 的真实清单 ID `STS2-RitsuLib` 声明运行时依赖：

```json [MyMod.json]
{
  "id": "MyMod",
  "name": "My Spire Mod",
  "author": "YourName",
  "version": "0.1.0",
  "description": "基于 RitsuLib 构建的《杀戮尖塔 2》模组。",
  "has_dll": true,
  "has_pck": false,
  "affects_gameplay": true,
  "dependencies": [
    { "id": "STS2-RitsuLib" }
  ]
}
```

## 引用 RitsuLib 与 `Sts2ApiCompat`

RitsuLib 采用 **ABI 兼容基线**（`Sts2ApiCompat`）模型管理多版本支持，而非为每个游戏小版本单独发布包。后续 ABI 兼容的新游戏版本会自动加载不高于宿主的最高兼容基线。

<CompatTable lang="zh" :show-package="true" />

按你的开发方式任选一种 `.csproj` 引用方案：

::: code-group

```xml [MyMod.csproj (NuGet)]
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <AssemblyName>MyMod</AssemblyName>
    <RootNamespace>MySpireMod</RootNamespace>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <ItemGroup>
    <!-- 默认追踪上表中的最新 ABI 基线。 -->
    <!-- 若未启用 Central Package Management，请补充目标发布版的 Version="..."。 -->
    <PackageReference Include="STS2.RitsuLib" />
  </ItemGroup>

  <ItemGroup>
    <Reference Include="sts2" HintPath="$(Sts2DataDir)\sts2.dll" Private="False" />
    <Reference Include="0Harmony" HintPath="$(Sts2DataDir)\0Harmony.dll" Private="False" />
  </ItemGroup>
</Project>
```

```xml [MyMod.csproj (RitsuLib.References.props)]
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <AssemblyName>MyMod</AssemblyName>
    <RootNamespace>MySpireMod</RootNamespace>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <RitsuLibReferenceTarget><baseline></RitsuLibReferenceTarget>
  </PropertyGroup>

  <Import Project="$(Sts2Dir)\mods\STS2-RitsuLib\RitsuLib.References.props" />

  <ItemGroup>
    <Reference Include="sts2" HintPath="$(Sts2DataDir)\sts2.dll" Private="False" />
    <Reference Include="0Harmony" HintPath="$(Sts2DataDir)\0Harmony.dll" Private="False" />
  </ItemGroup>
</Project>
```

:::

直接引用本地多版本运行包时，将 `<baseline>` 替换为上表对应的 `Sts2ApiCompat` 值，导入 `RitsuLib.References.props` 会自动以 `Private="False"` 接入全部五个 RitsuLib 程序集。

::: warning 务必为游戏本体与 RitsuLib 引用设置 Private=False
切勿把 `sts2.dll`、`0Harmony.dll` 或任何 `STS2-RitsuLib*.dll` 复制到你自己的模组目录中。重复副本会导致运行时类型身份错位与加载器冲突。
:::

## 最小 `[ModInitializer]` 初始化入口

《杀戮尖塔 2》通过 `[ModInitializer(nameof(Initialize))]` 发现并调用模组入口方法。在入口内向 `ModTypeDiscoveryHub` 注册当前程序集，RitsuLib 即可在 `ModelDb.Init` 冻结之前自动扫描并执行声明式注册特性。

```csharp
using System.Reflection;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib;
using STS2RitsuLib.Interop;
using STS2RitsuLib.Patching.Core;

namespace MySpireMod;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public const string ModId = "MyMod";

    public static Logger Logger { get; private set; } = null!;

    public static bool IsDisabled { get; private set; }

    public static void Initialize()
    {
        var assembly = Assembly.GetExecutingAssembly();

        Logger = RitsuLibFramework.CreateLogger(ModId);
        ModTypeDiscoveryHub.RegisterModAssembly(ModId, assembly);

        // 仅当模组包含挂载在 .tscn 场景上的 C# 脚本时才需要调用：
        // RitsuLibFramework.EnsureGodotScriptsRegistered(assembly, Logger);

        var patcher = RitsuLibFramework.CreatePatcher(ModId, "main");
        patcher.RegisterPatches<MyModPatches>();
        RitsuLibFramework.ApplyRequiredPatcher(patcher, () => IsDisabled = true);
    }
}
```

1. **`RitsuLibFramework.CreateLogger(ModId)`**：创建带有模组 ID 上下文的游戏日志器。
2. **`ModTypeDiscoveryHub.RegisterModAssembly(ModId, assembly)`**：启用 CLR 特性自动注册（如 `[RegisterCard]`、`[RegisterRelic]`），并将类型归属绑定到当前模组。
3. **`EnsureGodotScriptsRegistered(assembly, Logger)`**：可选步骤，仅当 `.pck` 里的 `.tscn` 场景挂载了你自己的 Godot C# 脚本时调用。
4. **`CreatePatcher` + `ApplyRequiredPatcher`**：可选步骤；若模组无需自定义 Harmony 补丁，可直接省略。

## 注册第一份内容

RitsuLib 提供两种清晰的内容注册方式：直接标注在模型类上的**声明式特性自动注册**，或在 `Initialize()` 中集中编排的**链式内容包**。

#### 声明式特性标注（推荐）

```csharp
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace MySpireMod.Cards;

[RegisterSharedCardPool]
public sealed class MyCardPool : TypeListCardPoolModel
{
    public override string Title => "My Cards";
    public override string EnergyColorName => "orange";
    public override string CardFrameMaterialPath => "card_frame_orange";
    public override Color DeckEntryCardColor => new("d58b2f");
    public override bool IsColorless => false;
}

[RegisterCard(typeof(MyCardPool))]
public sealed class MeasuredStrike()
    : ModCardTemplate(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
```

#### 链式内容包（Content Pack）

如果你更希望把一批注册集中在一处便于审查，可以使用 `CreateContentPack(ModId)`：

```csharp
RitsuLibFramework.CreateContentPack(ModId)
    .SharedCardPool<MyCardPool>()
    .Card<MyCardPool, MeasuredStrike>()
    .Apply();
```

随后在卡牌本地化表中使用规范化后的公开 Entry（`<MODID>_<CATEGORY>_<TYPENAME>`）编写显示文本：

```json
{
  "MY_MOD_CARD_MEASURED_STRIKE.title": "精准打击",
  "MY_MOD_CARD_MEASURED_STRIKE.description": "造成 {Damage:diff()} 点伤害。"
}
```

::: warning 常见新手踩坑点
- **注册时机过晚：** 所有模型、关键词、卡牌标签、牌堆、时间线与解锁注册都会在 `ModelDb.Init` 之前冻结。务必在 `[ModInitializer]` 阶段完成注册（或提交延迟内容包）。
- **漏掉 `RegisterModAssembly`：** 若未向 `ModTypeDiscoveryHub` 注册程序集，类上的 `[Register*]` 特性不会被自动扫描。
- **避免全大写 CLR 类名：** 模型类名请使用标准 PascalCase（写 `MeasuredStrike` 而非 `MEASUREDSTRIKE`），防止原版命名拆分规则把全大写类名拆成支离破碎的词干。
:::
