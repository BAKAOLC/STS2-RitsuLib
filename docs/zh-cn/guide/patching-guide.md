---
title: "Harmony 补丁与安全规范"
description: "使用 ModPatcher、IPatchMethod、单次消费 Finalizer、HarmonyInitSetterCompat 与 IL 辅助工具编写可回滚、可归因的 Harmony 补丁。"
---

# Harmony 补丁与安全规范

当生命周期事件与内容注册表无法满足需求时，应优先通过 RitsuLib 的 `ModPatcher` 与 `IPatchMethod` 管线编写补丁，而非直接调用裸 `Harmony.PatchAll()`。`ModPatcher` 会在包装器编译前对目标方法执行防内联保护（`PatchInliningGuard`），将指向同一目标的补丁合并批次以减少重建开销，在关键失败时安全回滚并保护无关模组，同时输出完整的冲突诊断与归因信息。

## 创建并应用 `ModPatcher`

按逻辑功能区域拆分补丁器。核心必需的补丁器应通过 `RitsuLibFramework.ApplyRequiredPatcher(...)` 应用，以便在关键补丁失败时干净地停用模组：

```csharp
using STS2RitsuLib;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;

public static class MyModEntry
{
    public static bool IsEnabled { get; private set; } = true;

    public static void Initialize()
    {
        var combatPatcher = RitsuLibFramework.CreatePatcher("MyMod", "combat");
        combatPatcher.RegisterPatch<MyCombatStartPatch>();      // 单个 IPatchMethod 类
        combatPatcher.RegisterPatches<MyCombatPatchGroup>();    // IModPatches 补丁组

        if (!RitsuLibFramework.ApplyRequiredPatcher(combatPatcher, DisableMod))
            return;

        // 可选功能放入独立 patcher，失败时不影响主功能运行。
        var optionalPatcher = RitsuLibFramework.CreatePatcher("MyMod", "ui-polish");
        optionalPatcher.RegisterPatch<OptionalTooltipPolishPatch>();
        optionalPatcher.PatchAll();
    }

    private static void DisableMod()
    {
        IsEnabled = false;
    }
}
```

::: tip 区分 RegisterPatch 与 RegisterPatches
- 注册单个 `IPatchMethod` 实现类时，调用 `patcher.RegisterPatch<TPatch>()`。
- 注册一组由 `IModPatches`（实现 `static void AddTo(ModPatcher patcher)`）组织的补丁集合时，调用 `patcher.RegisterPatches<TGroup>()`。
:::

## 编写强类型补丁（`IPatchMethod` 与 `PatchTarget`）

实现 `IPatchMethod` 可以将目标声明、重要性级别和描述信息集中在一起，便于代码审查与维护：

```csharp
using MegaCrit.Sts2.Core.Rooms;
using STS2RitsuLib.Patching.Models;

public sealed class MyCombatStartPatch : IPatchMethod
{
    public static string PatchId => "my_mod_combat_enter";
    public static string Description => "Adjust combat room entry behavior";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
    [
        PatchTarget.Method<CombatRoom>("OnEnter"),
    ];

    public static void Postfix(CombatRoom __instance)
    {
        // Harmony Postfix 逻辑。
    }
}
```

推荐使用 `PatchTarget` 工厂方法显式表达目标类型与可选性：

| 目标种类 | 必需目标 | 可选目标（`ignoreIfMissing: true`） |
| --- | --- | --- |
| 普通方法 | `PatchTarget.Method<T>("Name", typeof(Arg1))` | `PatchTarget.OptionalMethod<T>("Name", typeof(Arg1))` |
| 属性 Getter | `PatchTarget.Getter<T>(nameof(T.Prop))` | `PatchTarget.OptionalGetter<T>("Prop")` |
| 属性 Setter | `PatchTarget.Setter<T>(nameof(T.Prop))` | `PatchTarget.OptionalSetter<T>("Prop")` |
| 构造函数 | `PatchTarget.Constructor<T>(typeof(Arg1))` | `PatchTarget.OptionalConstructor<T>(typeof(Arg1))` |
| 异步 `MoveNext` | `PatchTarget.AsyncMethod<T>("Name", typeof(Arg1))` | 使用 `new ModPatchTarget(..., ignoreIfMissing: true, MethodType.Async)` |
| 迭代器 `MoveNext` | `PatchTarget.EnumeratorMethod<T>("Name")` | 使用 `new ModPatchTarget(..., ignoreIfMissing: true, MethodType.Enumerator)` |

当 `GetTargets()` 声明多个目标（哪怕是同一类型上的多个 `.ctor` 重载）时，`IPatchMethod.CreatePatchInfos<TPatch>()` 会自动按声明顺序追加 `__1`、`__2` 等后缀生成唯一 `ModPatchInfo.Id`，避免注册阶段被误判为重复 ID。

## 关键补丁、可选补丁与原子回滚

`ModPatcher` 通过 `IsCritical`（`IPatchMethod` 默认为 `true`）和 `ignoreIfMissing` 控制失败策略：

| 配置 | 目标方法缺失 | Harmony 应用报错 | 对 `PatchAll()` 的影响 |
| --- | --- | --- | --- |
| `IsCritical = true`、`ignoreIfMissing = false` | 失败 | 失败 | 触发回滚，移除当前 `ModPatcher` 拥有的所有补丁并返回 `false`。 |
| `IsCritical = false`、`ignoreIfMissing = false` | 记录失败日志 | 记录失败日志 | 跳过该补丁，其余补丁保持生效，`PatchAll()` 返回 `true`。 |
| `ignoreIfMissing = true`（`PatchTarget.Optional*`） | 静默忽略并计数 | 若解析到目标但应用出错则记失败 | 适合仅在部分宿主版本存在的跨版本兼容目标。 |

### 安全回滚如何避免误伤其他模组

当关键补丁失败并触发 `UnpatchAll()` 时，`ModPatcher` 会先读取目标方法的 Harmony 6 集合只读快照（`Prefixes`、`Postfixes`、`Transpilers`、`Finalizers`、`InnerPrefixes`、`InnerPostfixes`），并严格遵循三条保护边界：

1. **只撤回自身 Harmony ID**：仅移除属于当前 `ModPatcher` 的补丁条目，保留其他模组挂载在同一目标上的钩子。
2. **保护 `Uncertain` 状态目标**：如果异常发生在进入 Harmony 包装器变更阶段**之后**，`ModPatcher` 会将该目标标记为 `Uncertain`，不再对该目标做逐项重试或破坏性回滚，防止叠加二次包装器损坏。
3. **保守识别外部开放泛型冲突**：发生失败时，诊断层会记录 6 集合快照、有界的 `HarmonyException` IL 上下文以及疑似外部冲突模组归因，而不会越权移除第三方补丁。

## 异常规范与单次消费 Finalizer 归因

::: danger 严禁在 Harmony 补丁中吞掉异常
不要在补丁方法里用空 `catch { }` 掩盖报错，也不要在 Harmony `Finalizer` 中随意 `return null;` 来“消掉红字”：
- 吞掉异常会让上层状态机、异步存档流程与多人联机同步在错误状态下继续运行，引发更隐蔽的坏档或卡死。
- 会导致 `RuntimeExceptionDiagnostics` 无法展开 Harmony 包装器栈帧并将崩溃准确归因到出问题的模组。
- 仅在明确捕获某个可预期的特定异常（例如预览缺失模组存档时的 `ModelNotFoundException`）且立即切入可靠恢复界面时，才允许记录日志并转换异常。
:::

### 单次消费 Finalizer 写法（`ref __state`）

当补丁需要在 `Prefix` 中获取锁、线程上下文或捕获作用域，并在 `Finalizer` 中释放时，**务必将所有权状态保存在 `ref __state` 中，遵循单次消费原则，并原样 `return __exception;`**。

这样即使 `Finalizer` 在正常完成和异常路径都会被 Harmony 调用，或在异步方法中已将所有权移交给包裹后的 `Task`，清理逻辑也最多执行一次，既不泄漏并发状态，也不破坏异常归因：

#### 同步作用域

```csharp
using STS2RitsuLib.Patching.Models;

internal sealed class ScopedSyncPatch : IPatchMethod
{
    public static string PatchId => "my_mod_scoped_sync";
    public static string Description => "Hold exclusive scope across target execution";

    public static ModPatchTarget[] GetTargets() =>
    [
        PatchTarget.Method<TargetService>("RunOperation"),
    ];

    public static void Prefix(out bool __state)
    {
        if (!MyModEntry.IsEnabled)
        {
            __state = false;
            return;
        }

        __state = MyScopeManager.TryEnter();
    }

    public static Exception? Finalizer(Exception? __exception, ref bool __state)
    {
        // 在释放资源前立即将所有权标记为已消费，确保最多释放一次。
        if (!__state)
            return __exception;

        __state = false;
        MyScopeManager.Exit();

        // 始终原样透传异常，绝不吞掉。
        return __exception;
    }
}
```

#### 异步所有权移交

```csharp
using STS2RitsuLib.Patching.Models;

internal sealed class AsyncOwnershipPatch : IPatchMethod
{
    internal enum Ownership
    {
        None = 0,
        PendingTransfer = 1,
        TransferredToTask = 2,
        Consumed = 3,
    }

    internal struct PatchState
    {
        internal Ownership Ownership;
        internal IDisposable? Scope;
    }

    public static string PatchId => "my_mod_async_scope";
    public static string Description => "Carry capture scope across async Task completion";

    public static ModPatchTarget[] GetTargets() =>
    [
        PatchTarget.Method<TargetService>("SaveAsync"),
    ];

    public static void Prefix(out PatchState __state)
    {
        __state = new()
        {
            Ownership = Ownership.PendingTransfer,
            Scope = MyCaptureScope.Enter(),
        };
    }

    public static void Postfix(ref PatchState __state, ref Task? __result)
    {
        if (__state.Ownership != Ownership.PendingTransfer || __state.Scope is not { } scope)
            return;

        if (__result == null)
        {
            __state.Ownership = Ownership.Consumed;
            __state.Scope = null;
            scope.Dispose();
            return;
        }

        __result = CompleteAfterAsync(__result, scope);
        __state.Ownership = Ownership.TransferredToTask;
        __state.Scope = null;
    }

    public static Exception? Finalizer(Exception? __exception, ref PatchState __state)
    {
        // 仅在同步抛出异常、Postfix 尚未完成所有权移交时执行兜底释放。
        if (__state.Ownership != Ownership.PendingTransfer || __state.Scope is not { } scope)
            return __exception;

        __state.Ownership = Ownership.Consumed;
        __state.Scope = null;
        scope.Dispose();
        return __exception;
    }

    private static async Task CompleteAfterAsync(Task original, IDisposable scope)
    {
        try
        {
            await original;
        }
        finally
        {
            scope.Dispose();
        }
    }
}
```

## 自动兼容 C# `init` 属性写入器

《杀戮尖塔 2》中有不少 C# 类型使用 `init` 只初始化属性（例如 `CardPlay.Card`）。在部分多模组组合下，Harmony 生成动态包装器时可能丢失 `init` 写入器的元数据修饰符，从而抛出 `MissingMethodException`（典型表现为 `CardPlay.set_Card` 找不到方法）。

RitsuLib 会在框架初始化时自动启用 `init` 写入器兼容保护，在补丁生成阶段保留所需修饰符、在被其他模组重置时自动恢复，并在仍发生相关异常时于补丁失败日志中附加诊断线索。下游模组无需额外配置或绕过。

## 私有成员访问（`PrivateAccess`）

补丁需要读取私有字段或调用非公开游戏方法时，使用 `STS2RitsuLib.Patching.PrivateAccess`。它在 `AccessTools` 之上强制做必需成员校验，若游戏更新导致成员改名，会在初始化阶段直接抛出清晰的 `MissingFieldException` / `MissingMethodException`，而不是拖到战斗中报 `NullReferenceException`：

```csharp
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib.Patching;

private static readonly AccessTools.FieldRef<NCombatUi, CombatState> StateRef =
    PrivateAccess.FieldRef<NCombatUi, CombatState>("_state");

private static readonly Func<NCardPlay, CardModel?> GetCard =
    PrivateAccess.DeclaredGetterDelegate<NCardPlay, Func<NCardPlay, CardModel?>>("Card");

private static readonly Action<NCardPlay, bool> Cleanup =
    PrivateAccess.DeclaredMethodDelegate<NCardPlay, Action<NCardPlay, bool>>(
        "Cleanup",
        typeof(bool));
```

当目标明确属于该类型自身声明的私有实现细节时，优先选用 `Declared*` 系列辅助方法（`DeclaredField`、`DeclaredMethod`、`DeclaredMethodDelegate`、`DeclaredGetterDelegate`、`DeclaredSetterDelegate`）；只有明确需要沿继承链查找时才使用非 `Declared` 重载。

## 动态补丁与延迟静态补丁

目标方法需要在运行时按名称探测（例如与其他模组做可选联动）时，推荐使用 `DynamicPatchBuilder` 搭配 `patcher.ApplyDynamic(...)`：

```csharp
using STS2RitsuLib.Patching.Builders;
using STS2RitsuLib.Patching.Core;

var builder = new DynamicPatchBuilder("my_mod_compat");
builder.TryAddMethodByName(
    targetTypeName: "OtherMod.OptionalService",
    methodName: "ComputeBonus",
    postfix: DynamicPatchBuilder.FromMethod(typeof(OptionalCompatHooks), nameof(OptionalCompatHooks.Postfix)),
    isCritical: false,
    description: "与 OtherMod 的可选联动");

patcher.ApplyDynamic(builder, rollbackOnCriticalFailure: false);
```

如果已经拿到了 `MethodBase`，也可以直接构造 `DynamicPatchInfo` 并调用 `ApplyDynamicPatches(...)`：

```csharp
using HarmonyLib;
using STS2RitsuLib.Patching.Models;

patcher.ApplyDynamicPatches(
[
    new DynamicPatchInfo(
        id: "my_mod_runtime_hook",
        originalMethod: resolvedMethod,
        postfix: new HarmonyMethod(typeof(MyDynamicHooks), nameof(MyDynamicHooks.Postfix)),
        isCritical: false,
        description: "可选运行时钩子"),
]);
```

对于必须在 `PatchAll()` 之后才能应用的静态 `IPatchMethod`（例如依赖 `ModelDb.Init` 完成后的延迟目标），使用 `patcher.ApplyLateStaticPatches(IPatchMethod.CreatePatchInfos<MyLatePatch>())`。

## Transpiler 包装器（`HarmonyIl` 与 `HarmonyIlRewriter`）

需要改写 IL 的 transpiler 应使用 `STS2RitsuLib.Utils.HarmonyIl` 下的 `HarmonyIl`、`HarmonyIlPattern` 与 `HarmonyIlRewriter`，不要在补丁体内手工维护大段脆弱的 `CodeInstruction` 索引操作：

```csharp
using HarmonyLib;
using STS2RitsuLib.Utils.HarmonyIl;

public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
{
    var rewriter = HarmonyIlRewriter.From(instructions);
    var pattern = HarmonyIlPattern.Sequence(
        HarmonyIl.IsLdstr("prefix"),
        HarmonyIl.IsLdloc(),
        HarmonyIl.IsCall(concatMethod),
        HarmonyIl.IsStloc());

    var report = rewriter.TryInsertAfterFirst(
        "MyPatch insert override",
        pattern,
        [
            HarmonyIl.Ldarg(0),
            HarmonyIl.Call(overrideMethod),
        ],
        alreadySatisfied: code => code.Any(instruction => HarmonyIl.IsCallTo(instruction, overrideMethod)));

    report.RequireSucceeded();
    if (report.Applied > 0)
        report.RequireExactly(1);

    return rewriter.InstructionsChecked("MyPatch insert override");
}
```

- 用 `report.RequireSucceeded()` / `report.RequireExactly(1)` 明确断言改写已经生效，或等价 IL 已经存在。
- 返回前调用 `InstructionsChecked(...)`，在 Harmony 生成动态方法前提前拦截缺失的分支标签与非法反射操作数。
- 当目标方法可能同时被其他模组改写时，务必传入 `alreadySatisfied` 谓词并采用 `TryFindAfter` / `TryFindBefore` 等锚点搜索，缩小替换区间。

## 异步补丁与原始 IL 检查工具

### 在方法边界组合 `Task`（`HarmonyAsyncTaskBridge`）

只要异步逻辑能在方法边界组合，就优先使用普通 `Postfix` 替换 `ref Task __result` / `ref Task<T> __result`，通过 `HarmonyAsyncTaskBridge.Before(...)`、`.After(...)` 或 `.Replace(...)` 衔接续体：

```csharp
using STS2RitsuLib.Utils.HarmonyIl;

public static void Postfix(ref Task __result)
{
    __result = HarmonyAsyncTaskBridge.After(__result, () =>
    {
        OnOriginalTaskFinished();
    });
}
```

### 改写异步状态机 `await` 点（`HarmonyAsyncIl`）

确实需要对异步状态机的 `MoveNext`（`PatchTarget.AsyncMethod<T>(...)`）做 transpiler 时，使用 `HarmonyAsyncIl` 识别编译器生成的等待点：

- `HarmonyAsyncIl.RedirectAwaitedCalls(...)`：改动面最小，仅重定向被状态机直接 `await` 的调用，要求替换方法保持一致的求值栈形状和完全相同的 awaitable 返回类型。
- `HarmonyAsyncIl.ReplaceAwaitedCalls(...)`：适用于替换逻辑需要额外读取状态机字段或插入一小段自定义 IL 的场景，末尾同样必须返回原 awaitable 类型。

```csharp
using HarmonyLib;
using STS2RitsuLib.Utils.HarmonyIl;

public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
{
    var rewriter = HarmonyIlRewriter.From(instructions);
    var report = HarmonyAsyncIl.RedirectAwaitedCalls(
        rewriter,
        "Redirect awaited OnPlay",
        originalOnPlayMethod,
        wrapperMethod,
        code => code.Any(instruction => HarmonyIl.IsCallTo(instruction, wrapperMethod)));

    report.RequireSucceeded();
    report.RequireExactly(1);
    return rewriter.InstructionsChecked("Redirect awaited OnPlay");
}
```

`HarmonyAsyncIl` 不会凭空合成新的异步状态机状态；如果确实需要增加全新的独立 `await` 点，请优先在外部包装 `Task` 或包装被等待的辅助调用。

### 无补丁检查原始 IL

若子模组只需要分析游戏方法的调用特征而不需要打补丁，可以使用 `HarmonyIlInspectionExtensions`。`GetOriginalIl()` 会自动将异步方法解析到其 `MoveNext` 方法体：

```csharp
using STS2RitsuLib.Utils.HarmonyIl;

var body = onPlayMethod.GetOriginalIl();
var directlyCallsTarget = body.HasCall(IsTargetMethod);

// 按需启用有限深度的辅助方法下钻，返回最短匹配调用路径：
var path = onPlayMethod.FindOriginalIlCallPath(
    isTarget: IsTargetMethod,
    shouldTraverse: called => called.DeclaringType == cardType);
```

该检查层仅读取原始 IL（不含 Harmony transpiler 输出），也不推断虚调用分派、委托目标或反射调用；请把 `shouldTraverse` 谓词的范围收窄到确切类型。

## 发布前检查清单

- 能用 [生命周期事件](/zh-cn/guide/lifecycle-events) 或内容注册表实现的场景，不要手写补丁。
- 每个 `IPatchMethod` 与 `DynamicPatchInfo` 都使用稳定的 `PatchId`。
- 存在重载的目标方法务必显式传入 `parameterTypes`；跨版本兼容目标使用 `PatchTarget.Optional*` 与 `IsCritical = false`。
- 绝不在补丁或 `Finalizer` 中吞掉异常；资源清理采用 `ref __state` 单次消费写法并原样返回 `__exception`。
- Transpiler 一律通过 `HarmonyIlRewriter`、报告断言和 `InstructionsChecked(...)` 做结构校验。
