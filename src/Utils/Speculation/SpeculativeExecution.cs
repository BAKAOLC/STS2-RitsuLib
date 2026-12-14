using System.Reflection;
using System.Runtime.CompilerServices;

namespace STS2RitsuLib.Utils.Speculation
{
    /// <summary>
    ///     <para xml:lang="en">Severity of a speculative-execution diagnostic.</para>
    ///     <para xml:lang="zh-CN">推演执行诊断的严重程度。</para>
    /// </summary>
    public enum SpeculativeDiagnosticSeverity
    {
        /// <summary>
        ///     <para xml:lang="en">Informational execution detail.</para>
        ///     <para xml:lang="zh-CN">信息性执行详情。</para>
        /// </summary>
        Information,

        /// <summary>
        ///     <para xml:lang="en">Recoverable condition that may reduce precision.</para>
        ///     <para xml:lang="zh-CN">可能降低精度的可恢复状况。</para>
        /// </summary>
        Warning,

        /// <summary>
        ///     <para xml:lang="en">Condition that makes the result incomplete.</para>
        ///     <para xml:lang="zh-CN">导致结果不完整的错误状况。</para>
        /// </summary>
        Error,
    }

    /// <summary>
    ///     <para xml:lang="en">Limits applied to one speculative execution.</para>
    ///     <para xml:lang="zh-CN">单次推演执行使用的限制。</para>
    /// </summary>
    public sealed record SpeculativeExecutionBudget
    {
        /// <summary>
        ///     <para xml:lang="en">Maximum number of accounted operations.</para>
        ///     <para xml:lang="zh-CN">允许计入的最大操作数量。</para>
        /// </summary>
        public int MaxOperations { get; init; } = 100_000;

        /// <summary>
        ///     <para xml:lang="en">Maximum nested execution-frame depth.</para>
        ///     <para xml:lang="zh-CN">允许嵌套的最大执行帧深度。</para>
        /// </summary>
        public int MaxDepth { get; init; } = 128;
    }

    /// <summary>
    ///     <para xml:lang="en">One diagnostic emitted during speculative execution.</para>
    ///     <para xml:lang="zh-CN">推演执行期间产生的一条诊断。</para>
    /// </summary>
    /// <param name="Severity">
    ///     <para xml:lang="en">Diagnostic severity indicating informational detail, warning, or incomplete result.</para>
    ///     <para xml:lang="zh-CN">指示信息详情、警告或结果不完整的诊断严重程度。</para>
    /// </param>
    /// <param name="Code">
    ///     <para xml:lang="en">Stable machine-readable diagnostic identifier.</para>
    ///     <para xml:lang="zh-CN">稳定的机读诊断标识符。</para>
    /// </param>
    /// <param name="Message">
    ///     <para xml:lang="en">Human-readable description of the diagnostic condition.</para>
    ///     <para xml:lang="zh-CN">对诊断状况的可读描述。</para>
    /// </param>
    /// <param name="Method">
    ///     <para xml:lang="en">Method being analyzed when the diagnostic occurred, or <see langword="null" /> if not applicable.</para>
    ///     <para xml:lang="zh-CN">产生诊断时正在分析的方法；不适用时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="InstructionIndex">
    ///     <para xml:lang="en">Optional zero-based instruction index within <paramref name="Method" />, or <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN"><paramref name="Method" /> 中从零开始的可选指令索引；未指定时为 <see langword="null" />。</para>
    /// </param>
    public sealed record SpeculativeDiagnostic(
        SpeculativeDiagnosticSeverity Severity,
        string Code,
        string Message,
        MethodBase? Method = null,
        int? InstructionIndex = null);

    /// <summary>
    ///     <para xml:lang="en">One ordered terminal effect recorded by a speculative execution.</para>
    ///     <para xml:lang="zh-CN">推演执行记录的一条有序终端效果。</para>
    /// </summary>
    /// <param name="Sequence">
    ///     <para xml:lang="en">Zero-based ordinal indicating the order in which this effect was recorded.</para>
    ///     <para xml:lang="zh-CN">指示此效果记录顺序的从零开始序号。</para>
    /// </param>
    /// <param name="Kind">
    ///     <para xml:lang="en">Non-empty effect category identifier.</para>
    ///     <para xml:lang="zh-CN">非空的效果类别标识符。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">Explicit or ambient causal source object for the effect, or <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN">效果的显式或环境因果来源对象；未指定时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Payload">
    ///     <para xml:lang="en">Optional effect-specific payload describing the recorded outcome, or <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN">描述所记录结果的可选效果专用载荷；未指定时为 <see langword="null" />。</para>
    /// </param>
    public sealed record SpeculativeEffect(
        int Sequence,
        string Kind,
        object? Source,
        object? Payload);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Async-flowing execution context with a shadow-state overlay, ordered effect journal, and
    ///         explicit operation and frame-depth budgets.
    ///     </para>
    ///     <para xml:lang="zh-CN">随异步流传播的执行上下文，包含影子状态覆盖、有序效果日志，以及显式的操作和执行帧深度预算。</para>
    /// </summary>
    public sealed class SpeculativeExecutionSession
    {
        private static readonly AsyncLocal<AmbientNode?> Ambient = new();

        private readonly List<SpeculativeDiagnostic> _diagnostics = [];
        private readonly List<SpeculativeEffect> _effects = [];
        private readonly Stack<object?> _sources = [];
        private readonly Dictionary<StateKey, object?> _state = new(StateKeyComparer.Instance);
        private int _depth;
        private bool _depthBudgetReported;
        private bool _operationBudgetReported;

        /// <summary>
        ///     <para xml:lang="en">Creates an isolated speculative-execution session.</para>
        ///     <para xml:lang="zh-CN">创建一个独立的推演执行会话。</para>
        /// </summary>
        /// <param name="budget">
        ///     <para xml:lang="en">
        ///         Optional operation and depth limits for this session; <see langword="null" /> uses a default
        ///         <see cref="SpeculativeExecutionBudget" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此会话的可选操作数与深度限制；为 <see langword="null" /> 时使用默认 <see cref="SpeculativeExecutionBudget" />。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         Thrown when <see cref="SpeculativeExecutionBudget.MaxOperations" /> or
        ///         <see cref="SpeculativeExecutionBudget.MaxDepth" /> is less than <c>1</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <see cref="SpeculativeExecutionBudget.MaxOperations" /> 或
        ///         <see cref="SpeculativeExecutionBudget.MaxDepth" /> 小于 <c>1</c> 时引发。
        ///     </para>
        /// </exception>
        public SpeculativeExecutionSession(SpeculativeExecutionBudget? budget = null)
        {
            Budget = budget ?? new();
            ArgumentOutOfRangeException.ThrowIfLessThan(Budget.MaxOperations, 1);
            ArgumentOutOfRangeException.ThrowIfLessThan(Budget.MaxDepth, 1);
        }

        /// <summary>
        ///     <para xml:lang="en">Session currently active in this async control flow, or <see langword="null" /> if none is active.</para>
        ///     <para xml:lang="zh-CN">当前异步控制流中处于活动状态的会话；没有时为 <see langword="null" />。</para>
        /// </summary>
        public static SpeculativeExecutionSession? Current => Ambient.Value?.Session;

        /// <summary>
        ///     <para xml:lang="en">Limits applied to this session.</para>
        ///     <para xml:lang="zh-CN">此会话使用的限制。</para>
        /// </summary>
        public SpeculativeExecutionBudget Budget { get; }

        /// <summary>
        ///     <para xml:lang="en">Ordered effects recorded by this session.</para>
        ///     <para xml:lang="zh-CN">此会话记录的有序效果。</para>
        /// </summary>
        public IReadOnlyList<SpeculativeEffect> Effects => _effects;

        /// <summary>
        ///     <para xml:lang="en">Diagnostics recorded by this session.</para>
        ///     <para xml:lang="zh-CN">此会话记录的诊断。</para>
        /// </summary>
        public IReadOnlyList<SpeculativeDiagnostic> Diagnostics => _diagnostics;

        /// <summary>
        ///     <para xml:lang="en">Number of operations consumed so far.</para>
        ///     <para xml:lang="zh-CN">当前已消耗的操作数量。</para>
        /// </summary>
        public int Operations { get; private set; }

        /// <summary>
        ///     <para xml:lang="en"><see langword="true" /> when no error diagnostic was recorded.</para>
        ///     <para xml:lang="zh-CN">未记录错误诊断时为 <see langword="true" />。</para>
        /// </summary>
        public bool IsComplete =>
            _diagnostics.All(static diagnostic =>
                diagnostic.Severity != SpeculativeDiagnosticSeverity.Error);

        /// <summary>
        ///     <para xml:lang="en">Makes this session current until the returned scope is disposed.</para>
        ///     <para xml:lang="zh-CN">在返回的作用域释放前将此会话设为当前会话。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Disposable scope lease that restores the previous <see cref="Current" /> session; nested scopes
        ///         must be disposed in reverse order.
        ///     </para>
        ///     <para xml:lang="zh-CN">释放时恢复先前 <see cref="Current" /> 会话的作用域租约；嵌套作用域必须按相反顺序释放。</para>
        /// </returns>
        public IDisposable Enter()
        {
            var previous = Ambient.Value;
            var node = new AmbientNode(this, previous);
            Ambient.Value = node;
            return new ScopeLease(() =>
            {
                if (!ReferenceEquals(Ambient.Value, node))
                    throw new InvalidOperationException(
                        "Speculative execution scopes must be disposed in reverse order.");
                Ambient.Value = previous;
            });
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to enter one nested execution frame.</para>
        ///     <para xml:lang="zh-CN">尝试进入一个嵌套执行帧。</para>
        /// </summary>
        /// <param name="method">
        ///     <para xml:lang="en">Method represented by the frame, when known.</para>
        ///     <para xml:lang="zh-CN">此执行帧所表示的方法（如已知）。</para>
        /// </param>
        /// <param name="scope">
        ///     <para xml:lang="en">Scope that leaves the frame when disposed.</para>
        ///     <para xml:lang="zh-CN">释放时离开执行帧的作用域。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when both operation and depth budgets permit the frame; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">操作预算与深度预算均允许此执行帧时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryEnterFrame(MethodBase? method, out IDisposable scope)
        {
            if (!TryConsumeOperation(method))
            {
                scope = ScopeLease.Empty;
                return false;
            }

            if (_depth >= Budget.MaxDepth)
            {
                if (!_depthBudgetReported)
                {
                    _depthBudgetReported = true;
                    AddDiagnostic(new(
                        SpeculativeDiagnosticSeverity.Error,
                        "depth_budget_exceeded",
                        $"Execution depth budget {Budget.MaxDepth} was exceeded.",
                        method));
                }

                scope = ScopeLease.Empty;
                return false;
            }

            _depth++;
            scope = new ScopeLease(() => _depth--);
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Accounts one operation and reports whether execution may continue.</para>
        ///     <para xml:lang="zh-CN">计入一个操作并报告执行是否可以继续。</para>
        /// </summary>
        /// <param name="method">
        ///     <para xml:lang="en">Optional method context recorded if the operation budget is exceeded.</para>
        ///     <para xml:lang="zh-CN">超出操作预算时记录的可选方法上下文。</para>
        /// </param>
        /// <param name="instructionIndex">
        ///     <para xml:lang="en">Optional instruction index recorded if the operation budget is exceeded.</para>
        ///     <para xml:lang="zh-CN">超出操作预算时记录的可选指令索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the operation was within <see cref="Budget" />; <see langword="false" />
        ///         if the operation budget was already exhausted.
        ///     </para>
        ///     <para xml:lang="zh-CN">操作在 <see cref="Budget" /> 允许范围内时返回 <see langword="true" />；预算耗尽时返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryConsumeOperation(MethodBase? method = null, int? instructionIndex = null)
        {
            if (Operations >= Budget.MaxOperations)
            {
                if (_operationBudgetReported) return false;
                _operationBudgetReported = true;
                AddDiagnostic(new(
                    SpeculativeDiagnosticSeverity.Error,
                    "operation_budget_exceeded",
                    $"Operation budget {Budget.MaxOperations} was exceeded.",
                    method,
                    instructionIndex));

                return false;
            }

            Operations++;
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Pushes a causal source used by effects that do not supply an explicit source.</para>
        ///     <para xml:lang="zh-CN">压入因果来源，供未显式指定来源的效果使用。</para>
        /// </summary>
        /// <param name="source">
        ///     <para xml:lang="en">Ambient causal source object, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">环境因果来源对象，或 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Disposable scope lease that pops <paramref name="source" /> when disposed.</para>
        ///     <para xml:lang="zh-CN">释放时弹出 <paramref name="source" /> 的作用域租约。</para>
        /// </returns>
        public IDisposable PushSource(object? source)
        {
            _sources.Push(source);
            return new ScopeLease(() => _sources.Pop());
        }

        /// <summary>
        ///     <para xml:lang="en">Appends one terminal effect to the ordered journal.</para>
        ///     <para xml:lang="zh-CN">向有序日志追加一条终端效果。</para>
        /// </summary>
        /// <param name="kind">
        ///     <para xml:lang="en">Non-empty effect category identifier.</para>
        ///     <para xml:lang="zh-CN">非空的效果类别标识符。</para>
        /// </param>
        /// <param name="payload">
        ///     <para xml:lang="en">Optional effect-specific payload describing the outcome.</para>
        ///     <para xml:lang="zh-CN">描述结果的可选效果专用载荷。</para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">
        ///         Optional explicit causal source overriding the top of the ambient source stack pushed via
        ///         <see cref="PushSource" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">覆盖通过 <see cref="PushSource" /> 压入的环境来源栈顶的可选显式因果来源。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly recorded <see cref="SpeculativeEffect" /> entry.</para>
        ///     <para xml:lang="zh-CN">新记录的 <see cref="SpeculativeEffect" /> 条目。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="kind" /> is <see langword="null" />, empty, or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="kind" /> 为 <see langword="null" />、空字符串或仅包含空白字符时引发。</para>
        /// </exception>
        public SpeculativeEffect RecordEffect(
            string kind,
            object? payload = null,
            object? source = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(kind);
            var effect = new SpeculativeEffect(
                _effects.Count,
                kind,
                source ?? (_sources.TryPeek(out var ambientSource) ? ambientSource : null),
                payload);
            _effects.Add(effect);
            return effect;
        }

        /// <summary>
        ///     <para xml:lang="en">Appends a diagnostic.</para>
        ///     <para xml:lang="zh-CN">追加一条诊断。</para>
        /// </summary>
        /// <param name="diagnostic">
        ///     <para xml:lang="en">Diagnostic entry to append to <see cref="Diagnostics" />.</para>
        ///     <para xml:lang="zh-CN">要追加到 <see cref="Diagnostics" /> 的诊断条目。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="diagnostic" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="diagnostic" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        public void AddDiagnostic(SpeculativeDiagnostic diagnostic)
        {
            ArgumentNullException.ThrowIfNull(diagnostic);
            _diagnostics.Add(diagnostic);
        }

        /// <summary>
        ///     <para xml:lang="en">Reads an overlaid value or obtains and caches its original value.</para>
        ///     <para xml:lang="zh-CN">读取覆盖值；不存在时读取并缓存原始值。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Expected value type stored in <paramref name="slot" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="slot" /> 中存储的预期值类型。</para>
        /// </typeparam>
        /// <param name="target">
        ///     <para xml:lang="en">Reference-identity target object owning the shadow state.</para>
        ///     <para xml:lang="zh-CN">以引用标识区分、持有影子状态的目标对象。</para>
        /// </param>
        /// <param name="slot">
        ///     <para xml:lang="en">Key identifying the logical field or state slot on <paramref name="target" />.</para>
        ///     <para xml:lang="zh-CN">标识 <paramref name="target" /> 上逻辑字段或状态槽的键。</para>
        /// </param>
        /// <param name="readOriginal">
        ///     <para xml:lang="en">Fallback reader invoked once to capture and cache the live value when no overlay exists yet.</para>
        ///     <para xml:lang="zh-CN">当尚无覆盖值时调用一次以读取并缓存实时值的回退读取器。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The overlaid or newly cached original <typeparamref name="T" /> value.</para>
        ///     <para xml:lang="zh-CN">已覆盖的值或新缓存的原始 <typeparamref name="T" /> 值。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="target" />, <paramref name="slot" />, or
        ///         <paramref name="readOriginal" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="target" />、<paramref name="slot" /> 或 <paramref name="readOriginal" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        /// <exception cref="InvalidCastException">
        ///     <para xml:lang="en">Thrown when an existing overlaid value for <paramref name="slot" /> is not compatible with <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="slot" /> 中现有的覆盖值与 <typeparamref name="T" /> 类型不兼容时引发。</para>
        /// </exception>
        public T GetState<T>(
            object target,
            object slot,
            Func<T> readOriginal)
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentNullException.ThrowIfNull(slot);
            ArgumentNullException.ThrowIfNull(readOriginal);

            var key = new StateKey(target, slot);
            if (_state.TryGetValue(key, out var value))
                return CastState<T>(value, slot);

            var original = readOriginal();
            _state.Add(key, original);
            return original;
        }

        /// <summary>
        ///     <para xml:lang="en">Writes a value to the session overlay without modifying the target object.</para>
        ///     <para xml:lang="zh-CN">将值写入会话覆盖层而不修改目标对象。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Type of value written into the shadow slot.</para>
        ///     <para xml:lang="zh-CN">写入影子槽的值类型。</para>
        /// </typeparam>
        /// <param name="target">
        ///     <para xml:lang="en">Reference-identity target object owning the shadow state.</para>
        ///     <para xml:lang="zh-CN">以引用标识区分、持有影子状态的目标对象。</para>
        /// </param>
        /// <param name="slot">
        ///     <para xml:lang="en">Key identifying the logical field or state slot on <paramref name="target" />.</para>
        ///     <para xml:lang="zh-CN">标识 <paramref name="target" /> 上逻辑字段或状态槽的键。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Shadow value to store in the session overlay.</para>
        ///     <para xml:lang="zh-CN">要存储到会话覆盖层中的影子值。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="target" /> or <paramref name="slot" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="target" /> 或 <paramref name="slot" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        public void SetState<T>(object target, object slot, T value)
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentNullException.ThrowIfNull(slot);
            _state[new(target, slot)] = value;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns whether this session contains an overlaid value.</para>
        ///     <para xml:lang="zh-CN">返回此会话是否包含指定覆盖值。</para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Reference-identity target object to inspect.</para>
        ///     <para xml:lang="zh-CN">以引用标识区分、要检查的目标对象。</para>
        /// </param>
        /// <param name="slot">
        ///     <para xml:lang="en">Key identifying the logical field or state slot on <paramref name="target" />.</para>
        ///     <para xml:lang="zh-CN">标识 <paramref name="target" /> 上逻辑字段或状态槽的键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> when an overlay entry exists for the target and slot; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">目标与槽存在覆盖条目时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="target" /> or <paramref name="slot" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="target" /> 或 <paramref name="slot" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        public bool HasState(object target, object slot)
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentNullException.ThrowIfNull(slot);
            return _state.ContainsKey(new(target, slot));
        }

        private static T CastState<T>(object? value, object slot)
        {
            return value switch
            {
                T typed => typed,
                null when default(T) == null => default!,
                _ => throw new InvalidCastException(
                    $"Shadow slot '{slot}' contains {value?.GetType().FullName ?? "null"}, not {typeof(T).FullName}."),
            };
        }

        private sealed record AmbientNode(
            SpeculativeExecutionSession Session,
            AmbientNode? Previous);

        private readonly record struct StateKey(object Target, object Slot);

        private sealed class StateKeyComparer : IEqualityComparer<StateKey>
        {
            public static StateKeyComparer Instance { get; } = new();

            public bool Equals(StateKey x, StateKey y)
            {
                return ReferenceEquals(x.Target, y.Target) &&
                       Equals(x.Slot, y.Slot);
            }

            public int GetHashCode(StateKey obj)
            {
                return HashCode.Combine(
                    RuntimeHelpers.GetHashCode(obj.Target),
                    obj.Slot);
            }
        }

        private sealed class ScopeLease(Action? dispose) : IDisposable
        {
            private Action? _dispose = dispose;

            public static ScopeLease Empty { get; } = new(null);

            public void Dispose()
            {
                Interlocked.Exchange(ref _dispose, null)?.Invoke();
            }
        }
    }
}
