---
title: "Patching & Safety"
description: "Write typed, rollback-safe Harmony patches with ModPatcher, IPatchMethod, single-consume finalizers, HarmonyInitSetterCompat, and IL helpers."
---

# Patching & Safety

When lifecycle events and content registries cannot express a hook, use RitsuLib's `ModPatcher` and `IPatchMethod` pipeline rather than calling raw `Harmony.PatchAll()`. `ModPatcher` protects target methods from JIT inlining before wrapper compilation, batches multiple patches on the same target to minimize rebuilds, isolates unrelated mods during rollback, and emits structured conflict diagnostics.

## Creating and Applying a `ModPatcher`

Create one `ModPatcher` per logical feature area. Apply required patchers through `RitsuLibFramework.ApplyRequiredPatcher(...)` so your mod cleanly disables itself if any critical patch fails:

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
        combatPatcher.RegisterPatch<MyCombatStartPatch>();      // Single IPatchMethod
        combatPatcher.RegisterPatches<MyCombatPatchGroup>();    // IModPatches group

        if (!RitsuLibFramework.ApplyRequiredPatcher(combatPatcher, DisableMod))
            return;

        // Keep purely optional features in their own patcher so failures stay isolated.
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

::: tip RegisterPatch vs RegisterPatches
- Use `patcher.RegisterPatch<TPatch>()` for an individual `IPatchMethod` class.
- Use `patcher.RegisterPatches<TGroup>()` for an `IModPatches` grouping class whose `static void AddTo(ModPatcher patcher)` registers a cohesive set of patches.
:::

## Writing Typed Patches (`IPatchMethod` & `PatchTarget`)

Implement `IPatchMethod` so targets, criticality, and descriptions are strongly typed and reviewable in one place:

```csharp
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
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
        // Harmony postfix body.
    }
}
```

Use `PatchTarget` factory helpers instead of raw strings and flags whenever possible:

| Target kind | Required helper | Optional (`ignoreIfMissing: true`) |
| --- | --- | --- |
| Normal method | `PatchTarget.Method<T>("Name", typeof(Arg1))` | `PatchTarget.OptionalMethod<T>("Name", typeof(Arg1))` |
| Property getter | `PatchTarget.Getter<T>(nameof(T.Prop))` | `PatchTarget.OptionalGetter<T>("Prop")` |
| Property setter | `PatchTarget.Setter<T>(nameof(T.Prop))` | `PatchTarget.OptionalSetter<T>("Prop")` |
| Constructor | `PatchTarget.Constructor<T>(typeof(Arg1))` | `PatchTarget.OptionalConstructor<T>(typeof(Arg1))` |
| Async `MoveNext` | `PatchTarget.AsyncMethod<T>("Name", typeof(Arg1))` | Use `new ModPatchTarget(..., ignoreIfMissing: true, MethodType.Async)` |
| Iterator `MoveNext` | `PatchTarget.EnumeratorMethod<T>("Name")` | Use `new ModPatchTarget(..., ignoreIfMissing: true, MethodType.Enumerator)` |

When `GetTargets()` returns multiple targets—even multiple `.ctor` overloads on the same type—`IPatchMethod.CreatePatchInfos<TPatch>()` automatically assigns deterministic per-target IDs (appending `__1`, `__2`, etc. when needed) so `ModPatcher` never collides on duplicate IDs.

## Critical vs Optional Patches & Atomic Rollback

`ModPatcher` distinguishes between **critical** patches (`IsCritical => true`, the default on `IPatchMethod`) and **optional** patches (`IsCritical => false`):

| Setting | Missing target | Harmony apply failure | Effect on `PatchAll()` |
| --- | --- | --- | --- |
| `IsCritical = true`, `ignoreIfMissing = false` | Failure | Failure | Triggers rollback of all patches owned by this `ModPatcher` and returns `false`. |
| `IsCritical = false`, `ignoreIfMissing = false` | Logged failure | Logged failure | Patch is skipped; remaining patches stay applied and `PatchAll()` returns `true`. |
| `ignoreIfMissing = true` (`PatchTarget.Optional*`) | Quietly ignored | Logged failure if resolved target fails | Designed for cross-version compatibility targets that only exist on certain host builds. |

### How Safe Rollback Protects Other Mods

When a critical patch fails during `PatchAll()`, `ModPatcher` rolls back **only its own Harmony ID** via `UnpatchAll()` while inspecting Harmony's 6-collection patch snapshot (`Prefixes`, `Postfixes`, `Transpilers`, `Finalizers`, `InnerPrefixes`, `InnerPostfixes`):

1. **Unrelated mods are preserved**: Only patches owned by this patcher's Harmony ID are removed; hooks installed by other mods remain intact.
2. **Uncertain targets are never re-mutated**: If Harmony throws *after* entering wrapper mutation on a target, `ModPatcher` marks that target `Uncertain` and skips both item-by-item retry and destructive rollback on that specific target so wrapper corruption is never compounded.
3. **External open-generic conflicts are detected conservatively**: RitsuLib diagnostics capture full 6-collection snapshots, bounded `HarmonyException` IL context, and suspected mod attribution instead of silently clobbering third-party patches.

## Exception Discipline & Single-Consume Finalizer Attribution

::: danger Never swallow exceptions in Harmony patches
Never wrap a patch body in a bare `catch { }` or return `null` from a Harmony `Finalizer` just to hide errors:
- Swallowing exceptions silently corrupts game state machines, async save pipelines, and multiplayer synchronization.
- It prevents `RuntimeExceptionDiagnostics` from expanding Harmony wrapper frames and attributing binary/runtime failures to the responsible mod.
- Only intercept and replace a specific, expected exception type (such as `ModelNotFoundException` on a preview card) when you immediately transition the UI into a valid recovery state and log the handled condition.
:::

### Single-Consume Finalizer Pattern (`ref __state`)

Whenever a patch acquires a scoped lock, thread-local guard, or capture context in `Prefix` and releases it in `Finalizer`, **always use single-consume ownership state passed via `ref __state`** and **always return `__exception` unchanged**.

This prevents double-release, guarantees cleanup runs at most once even if both `Postfix` (async transfer) and `Finalizer` execute, and preserves exact exception attribution:

#### Synchronous scope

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
        // Consume ownership exactly once before releasing.
        if (!__state)
            return __exception;

        __state = false;
        MyScopeManager.Exit();

        // Always propagate the original exception untouched.
        return __exception;
    }
}
```

#### Async ownership transfer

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
        // Runs only if Prefix succeeded and Postfix did not transfer ownership (e.g. synchronous throw).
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

## Automatic `init`-Only Setter Compatibility

Modern C# game types in Slay the Spire 2 use `init`-only properties (such as `CardPlay.Card`). Under certain mod combinations, Harmony's dynamic wrapper generation can drop `init`-setter metadata modifiers and fail with `MissingMethodException` (for example on `CardPlay.set_Card`).

RitsuLib automatically installs a compatibility guard during framework initialization that preserves `init`-setter metadata across Harmony patch generation, recovers if another mod resets Harmony hooks, and appends diagnostic clues to patch failure logs if an `init`-setter error still occurs. No per-mod opt-in or workaround is required.

## Private Member Access (`PrivateAccess`)

Use `PrivateAccess` (`STS2RitsuLib.Patching`) instead of raw `AccessTools` calls when accessing non-public game fields, properties, or methods. Every helper enforces a required-member check and throws a clear `MissingFieldException` or `MissingMethodException` during initialization rather than a late `NullReferenceException`:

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

Prefer `Declared*` helpers (`DeclaredField`, `DeclaredMethod`, `DeclaredMethodDelegate`, `DeclaredGetterDelegate`, `DeclaredSetterDelegate`) when targeting a known private detail on an exact type; use inherited helpers only when base-class fallback is intentional.

## Dynamic & Late Patches

When target methods are only known at runtime (such as optional third-party mod types or dynamically discovered implementations), use `DynamicPatchBuilder` and `patcher.ApplyDynamic(...)`, or construct `DynamicPatchInfo` directly with `HarmonyMethod` wrappers:

```csharp
using STS2RitsuLib.Patching.Builders;
using STS2RitsuLib.Patching.Core;

var builder = new DynamicPatchBuilder("my_mod_compat");
builder.TryAddMethodByName(
    targetTypeName: "OtherMod.OptionalService",
    methodName: "ComputeBonus",
    postfix: DynamicPatchBuilder.FromMethod(typeof(OptionalCompatHooks), nameof(OptionalCompatHooks.Postfix)),
    isCritical: false,
    description: "Optional integration with OtherMod");

patcher.ApplyDynamic(builder, rollbackOnCriticalFailure: false);
```

If you already have a `MethodBase`, you can also register a `DynamicPatchInfo` directly:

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
        description: "Optional runtime hook"),
]);
```

For static `IPatchMethod` targets that must wait until after `PatchAll()` (for example, targets initialized during `ModelDb.Init`), use `patcher.ApplyLateStaticPatches(IPatchMethod.CreatePatchInfos<MyLatePatch>())`.

## Transpiler Wrappers (`HarmonyIl` & `HarmonyIlRewriter`)

For transpilers that must edit IL, use `HarmonyIl`, `HarmonyIlPattern`, and `HarmonyIlRewriter` (`STS2RitsuLib.Utils.HarmonyIl`) instead of mutating raw `CodeInstruction` lists by hand:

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

- Assert rewrite outcomes with `report.RequireSucceeded()` / `report.RequireExactly(1)`.
- Finish with `InstructionsChecked(...)` to catch missing branch labels or invalid reflection operands before Harmony emits the dynamic method.
- Supply `alreadySatisfied` and anchor searches (`TryFindAfter` / `TryFindBefore`) whenever another mod may patch the same method.

## Async Patch Helpers & Original IL Inspection

### Composing `Task` Return Values (`HarmonyAsyncTaskBridge`)

When an async method can be composed at its method boundary, prefer a normal Harmony `Postfix` over transpiling `MoveNext`. Replace `ref Task __result` or `ref Task<T> __result` with `HarmonyAsyncTaskBridge.Before(...)`, `.After(...)`, or `.Replace(...)`:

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

### Rewriting Async Await Sites (`HarmonyAsyncIl`)

When you must patch an async state machine's `MoveNext` (`PatchTarget.AsyncMethod<T>(...)`), use `HarmonyAsyncIl` to match compiler-generated await sites safely:

- `HarmonyAsyncIl.RedirectAwaitedCalls(...)`: Narrowest option—redirects a directly awaited call while preserving exact stack shape and awaitable return type.
- `HarmonyAsyncIl.ReplaceAwaitedCalls(...)`: Use when the replacement needs to load extra state-machine fields or emit a short custom IL payload returning the same awaitable type.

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

`HarmonyAsyncIl` does not synthesize new async state-machine states. If you need a brand-new `await` point, wrap the returned `Task` or wrap the awaited helper call instead.

### Inspecting Original IL Without a Transpiler

To classify game methods without patching them, use `HarmonyIlInspectionExtensions` (`STS2RitsuLib.Utils.HarmonyIl`). `GetOriginalIl()` resolves async methods to their generated `MoveNext` body automatically:

```csharp
using STS2RitsuLib.Utils.HarmonyIl;

var body = onPlayMethod.GetOriginalIl();
var directlyCallsTarget = body.HasCall(IsTargetMethod);

// Bounded opt-in helper traversal returning the shortest matching call path:
var path = onPlayMethod.FindOriginalIlCallPath(
    isTarget: IsTargetMethod,
    shouldTraverse: called => called.DeclaringType == cardType);
```

These helpers inspect original IL only (not Harmony transpiler output) and do not infer virtual dispatch, delegates, or reflection calls—keep `shouldTraverse` narrowly scoped.

## Release Checklist

- Prefer [Lifecycle Events](/guide/lifecycle-events) and registries over custom patches whenever they cover your hook.
- Assign a stable `PatchId` to every `IPatchMethod` and `DynamicPatchInfo`.
- Specify `parameterTypes` for overloaded targets and `PatchTarget.Optional*` + `IsCritical = false` for optional compatibility targets.
- Never swallow exceptions in patches or finalizers; use single-consume `ref __state` ownership and return `__exception`.
- Validate transpilers with `HarmonyIlRewriter`, report expectations, and `InstructionsChecked(...)`.
