namespace STS2RitsuLib.Scaffolding.Visuals.StateMachine
{
    /// <summary>
    ///     <para xml:lang="en">Drives <see cref="ModAnimState" /> transitions through any <see cref="IAnimationBackend" />.</para>
    ///     <para xml:lang="zh-CN">通过任意 <see cref="IAnimationBackend" /> 驱动 <see cref="ModAnimState" /> 转换。</para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Triggers prefer any-state branches to current-state branches. A terminal state leaves
    ///         <see cref="ModAnimState.NextState" /> <see langword="null" />, so completion does not advance.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         触发器优先匹配任意状态分支，再匹配当前状态分支。终止状态的 <see cref="ModAnimState.NextState" /> 保持为
    ///         <see langword="null" />，因此完成时不会推进。
    ///     </para>
    /// </remarks>
    public sealed class ModAnimStateMachine
    {
        private readonly ModAnimState _anyState = new("__anyState");
        private bool _disposed;
        private bool _nextStateQueued;
        private ModAnimState? _queuedFromState;

        /// <summary>
        ///     <para xml:lang="en">Wraps <paramref name="backend" /> and subscribes to its playback events.</para>
        ///     <para xml:lang="zh-CN">包装 <paramref name="backend" /> 并订阅其播放事件。</para>
        /// </summary>
        /// <param name="backend">
        ///     <para xml:lang="en">The animation backend driven by this state machine.</para>
        ///     <para xml:lang="zh-CN">由此状态机驱动的动画后端。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="backend" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="backend" /> 为 <see langword="null" />。</para>
        /// </exception>
        public ModAnimStateMachine(IAnimationBackend backend)
        {
            ArgumentNullException.ThrowIfNull(backend);
            Backend = backend;
            Backend.Started += OnBackendStarted;
            Backend.Completed += OnBackendCompleted;
            Backend.Interrupted += OnBackendInterrupted;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the active state, or <see langword="null" /> before <see cref="Start" /> and after
        ///         <see cref="Dispose" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取活动状态；在 <see cref="Start" /> 前和 <see cref="Dispose" /> 后为 <see langword="null" />。</para>
        /// </summary>
        public ModAnimState? Current { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Gets the backend driven by this state machine.</para>
        ///     <para xml:lang="zh-CN">获取由此状态机驱动的后端。</para>
        /// </summary>
        public IAnimationBackend Backend { get; }

        /// <summary>
        ///     <para xml:lang="en">Occurs when the current state's bounds-container tag should be applied.</para>
        ///     <para xml:lang="zh-CN">当应应用当前状态的边界容器标签时发生。</para>
        /// </summary>
        public event Action<string>? BoundsUpdated;

        /// <summary>
        ///     <para xml:lang="en">Occurs when the backend reports playback started for the current state.</para>
        ///     <para xml:lang="zh-CN">当后端报告当前状态开始播放时发生。</para>
        /// </summary>
        public event Action<ModAnimState>? AnimationStarted;

        /// <summary>
        ///     <para xml:lang="en">Occurs when the backend reports playback completed for the current state.</para>
        ///     <para xml:lang="zh-CN">当后端报告当前状态播放完成时发生。</para>
        /// </summary>
        public event Action<ModAnimState>? AnimationCompleted;

        /// <summary>
        ///     <para xml:lang="en">Occurs when the backend reports playback interrupted for the current state.</para>
        ///     <para xml:lang="zh-CN">当后端报告当前状态播放中断时发生。</para>
        /// </summary>
        public event Action<ModAnimState>? AnimationInterrupted;

        /// <summary>
        ///     <para xml:lang="en">Registers a branch on the synthetic any-state, which is evaluated before the current state.</para>
        ///     <para xml:lang="zh-CN">在合成的任意状态上注册分支；该状态会先于当前状态求值。</para>
        /// </summary>
        /// <param name="trigger">
        ///     <para xml:lang="en">The ordinal trigger name that activates the branch.</para>
        ///     <para xml:lang="zh-CN">触发该分支的序数触发器名称。</para>
        /// </param>
        /// <param name="state">
        ///     <para xml:lang="en">The target state entered when the trigger fires and <paramref name="condition" /> passes.</para>
        ///     <para xml:lang="zh-CN">触发器触发且 <paramref name="condition" /> 通过时进入的目标状态。</para>
        /// </param>
        /// <param name="condition">
        ///     <para xml:lang="en">An optional predicate evaluated at trigger time; <see langword="null" /> always passes.</para>
        ///     <para xml:lang="zh-CN">在触发时求值的可选谓词；<see langword="null" /> 始终通过。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="trigger" /> is <see langword="null" />, empty, or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="trigger" /> 为 <see langword="null" />、空字符串或仅含空白。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="state" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="state" /> 为 <see langword="null" />。</para>
        /// </exception>
        public void AddAnyState(string trigger, ModAnimState state, Func<bool>? condition = null)
        {
            _anyState.AddBranch(trigger, state, condition);
        }

        /// <summary>
        ///     <para xml:lang="en">Enters <paramref name="initial" /> and starts backend playback unless the machine is disposed.</para>
        ///     <para xml:lang="zh-CN">进入 <paramref name="initial" /> 并启动后端播放，除非状态机已释放。</para>
        /// </summary>
        /// <param name="initial">
        ///     <para xml:lang="en">The initial state to enter.</para>
        ///     <para xml:lang="zh-CN">要进入的初始状态。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="initial" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="initial" /> 为 <see langword="null" />。</para>
        /// </exception>
        public void Start(ModAnimState initial)
        {
            ArgumentNullException.ThrowIfNull(initial);
            if (_disposed)
                return;

            EnterState(initial);
        }

        /// <summary>
        ///     <para xml:lang="en">Returns whether the synthetic any-state has a branch for <paramref name="trigger" />.</para>
        ///     <para xml:lang="zh-CN">返回合成的任意状态是否有 <paramref name="trigger" /> 的分支。</para>
        /// </summary>
        /// <param name="trigger">
        ///     <para xml:lang="en">The ordinal trigger name to check.</para>
        ///     <para xml:lang="zh-CN">要检查的序数触发器名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an any-state branch exists for <paramref name="trigger" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在对应的任意状态分支时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool HasTrigger(string trigger)
        {
            return _anyState.HasTrigger(trigger);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to get the current state's total duration when the backend provides timing.</para>
        ///     <para xml:lang="zh-CN">当后端提供计时时，尝试获取当前状态的总时长。</para>
        /// </summary>
        /// <param name="seconds">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the current state's total duration in real
        ///         seconds; otherwise, <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收当前状态以实际秒数表示的总时长；否则为 <c>0</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a current state is active and the backend reports its duration; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在活动状态且后端报告了其总时长时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGetCurrentAnimationDuration(out float seconds)
        {
            seconds = 0f;
            return Current is { } state &&
                   Backend is IAnimationTimingProvider timing &&
                   timing.TryGetAnimationDuration(state.Id, out seconds);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to get the current animation's remaining duration when the backend provides timing.</para>
        ///     <para xml:lang="zh-CN">当后端提供计时时，尝试获取当前动画的剩余时长。</para>
        /// </summary>
        /// <param name="seconds">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the remaining playback duration in real
        ///         seconds; otherwise, <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收以实际秒数表示的剩余播放时长；否则为 <c>0</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the backend implements <see cref="IAnimationTimingProvider" /> and reports
        ///         remaining time; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         后端实现了 <see cref="IAnimationTimingProvider" /> 并报告了剩余时间时返回 <see langword="true" />；
        ///         否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGetCurrentAnimationRemaining(out float seconds)
        {
            seconds = 0f;
            return Backend is IAnimationTimingProvider timing &&
                   timing.TryGetCurrentAnimationRemaining(out seconds);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Evaluates <paramref name="trigger" /> against any-state, then the current state, and enters the
        ///         first matching target.
        ///     </para>
        ///     <para xml:lang="zh-CN">先对任意状态、再对当前状态求值 <paramref name="trigger" />，并进入第一个匹配的目标。</para>
        /// </summary>
        /// <param name="trigger">
        ///     <para xml:lang="en">
        ///         The ordinal trigger name to evaluate. Values that are <see langword="null" /> or whitespace, and calls
        ///         after <see cref="Dispose" />, are ignored.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要按序数求值的触发器名称；为 <see langword="null" />、空字符串、仅含空白或在 <see cref="Dispose" />
        ///         后调用时会被忽略。
        ///     </para>
        /// </param>
        public void SetTrigger(string trigger)
        {
            if (_disposed || string.IsNullOrWhiteSpace(trigger))
                return;

            var target = _anyState.CallTrigger(trigger) ?? Current?.CallTrigger(trigger);
            if (target == null)
                return;

            EnterState(target);
        }

        /// <summary>
        ///     <para xml:lang="en">Detaches from backend events. Repeated calls are safe.</para>
        ///     <para xml:lang="zh-CN">断开后端事件；可安全地重复调用。</para>
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Backend.Started -= OnBackendStarted;
            Backend.Completed -= OnBackendCompleted;
            Backend.Interrupted -= OnBackendInterrupted;
            Current = null;
        }

        private void EnterState(ModAnimState state)
        {
            if (!Backend.HasAnimation(state.Id))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ModAnimStateMachine] Backend has no animation '{state.Id}' (owner={Backend.OwnerNode?.Name})");
                return;
            }

            Current = state;
            _nextStateQueued = false;
            _queuedFromState = null;
            Backend.Play(state.Id, state.IsLooping);
            if (Current != state)
                return;

            if (state.BoundsContainer != null)
                BoundsUpdated?.Invoke(state.BoundsContainer);

            QueueNextState(state);
        }

        private void QueueNextState(ModAnimState state)
        {
            if (ReferenceEquals(_queuedFromState, state))
                return;

            _queuedFromState = state;
            if (state.NextState is not { } next)
                return;

            if (!Backend.HasAnimation(next.Id))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ModAnimStateMachine] Backend has no queued animation '{next.Id}' " +
                    $"(owner={Backend.OwnerNode?.Name})");
                return;
            }

            Backend.Queue(next.Id, next.IsLooping);
            _nextStateQueued = true;
        }

        private void OnBackendStarted(string _)
        {
            if (Current is not { } state)
                return;

            if (state is { HasLooped: false, BoundsContainer: not null })
                BoundsUpdated?.Invoke(state.BoundsContainer);

            AnimationStarted?.Invoke(state);

            if (Current == state)
                QueueNextState(state);
        }

        private void OnBackendCompleted(string _)
        {
            if (Current is not { } state)
                return;

            if (state is { HasLooped: false, BoundsContainer: not null })
                BoundsUpdated?.Invoke(state.BoundsContainer);

            if (state is { IsLooping: true, HasLooped: false })
                state.MarkHasLooped();

            AnimationCompleted?.Invoke(state);

            if (Current != state)
                return;

            if (state.NextState == null ||
                !ReferenceEquals(_queuedFromState, state) ||
                !_nextStateQueued)
                return;

            Current = state.NextState;
            _nextStateQueued = false;
            _queuedFromState = null;
        }

        private void OnBackendInterrupted(string _)
        {
            if (Current is not { } state)
                return;

            if (state.BoundsContainer != null)
                BoundsUpdated?.Invoke(state.BoundsContainer);

            AnimationInterrupted?.Invoke(state);
        }
    }
}
