using Godot;

namespace STS2RitsuLib.Scaffolding.Visuals.StateMachine.Backends
{
    /// <summary>
    ///     <para xml:lang="en">Routes each animation ID to the first child <see cref="IAnimationBackend" /> that supports it.</para>
    ///     <para xml:lang="zh-CN">将每个动画 ID 路由至第一个支持它的子 <see cref="IAnimationBackend" />。</para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Priority follows insertion order. Typical wiring (visual cue frame sequences and static textures first,
    ///         then Spine, Godot animation-tree state machine, Godot animation player, and animated sprite) is produced
    ///         by <see cref="CompositeBackendFactory" /> and <see cref="ModAnimStateMachineBuilder" />.
    ///     </para>
    ///     <para xml:lang="en">
    ///         Only one child backend is active at a time. Switching to a different backend during <see cref="Play" />
    ///         raises <see cref="Interrupted" /> for the previously active animation ID and calls
    ///         <see cref="IAnimationBackend.Stop" /> on the outgoing backend so it does not continue playing alongside
    ///         the newly activated one. Calling <see cref="Queue" /> across different backends defers playback until
    ///         the active backend raises <see cref="Completed" />, at which point the queued request is started on the
    ///         target backend.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         优先级遵循插入顺序。典型装配顺序（依次为视觉提示帧序列与静态纹理、Spine、Godot 动画树状态机、
    ///         Godot 动画播放器与动画精灵）由 <see cref="CompositeBackendFactory" /> 和
    ///         <see cref="ModAnimStateMachineBuilder" /> 构建。
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         同一时间仅有一个子后端处于活动状态。在 <see cref="Play" /> 期间切换到其他后端时，会为先前活动的动画
    ///         ID 触发 <see cref="Interrupted" />，并对即将退出的后端调用 <see cref="IAnimationBackend.Stop" />，避免
    ///         其与新激活的后端同时播放。跨不同后端调用 <see cref="Queue" /> 时，播放会延迟到当前后端触发
    ///         <see cref="Completed" /> 后再在目标后端上启动。
    ///     </para>
    /// </remarks>
    public sealed class CompositeAnimationBackend : IAnimationBackend, IAnimationTimingProvider
    {
        private readonly IReadOnlyList<IAnimationBackend> _backends;
        private IAnimationBackend? _active;
        private string? _currentId;
        private IAnimationBackend? _queuedBackend;
        private string? _queuedId;
        private bool _queuedLoop;

        /// <summary>
        ///     <para xml:lang="en">Creates a composite from <paramref name="backends" /> in priority order.</para>
        ///     <para xml:lang="zh-CN">按优先级顺序从 <paramref name="backends" /> 创建组合后端。</para>
        /// </summary>
        /// <param name="backends">
        ///     <para xml:lang="en">The non-empty list of child backends ordered from highest to lowest priority.</para>
        ///     <para xml:lang="zh-CN">按优先级从高到低排列的非空子后端列表。</para>
        /// </param>
        /// <param name="ownerNode">
        ///     <para xml:lang="en">
        ///         Optional owner node override; defaults to the first child backend's
        ///         <see cref="IAnimationBackend.OwnerNode" /> when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的所有者节点覆盖；为 <see langword="null" /> 时默认使用首个子后端的
        ///         <see cref="IAnimationBackend.OwnerNode" />。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="backends" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="backends" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="backends" /> is empty.</para>
        ///     <para xml:lang="zh-CN"><paramref name="backends" /> 为空。</para>
        /// </exception>
        public CompositeAnimationBackend(IReadOnlyList<IAnimationBackend> backends, Node? ownerNode = null)
        {
            ArgumentNullException.ThrowIfNull(backends);
            if (backends.Count == 0)
                throw new ArgumentException("At least one backend is required.", nameof(backends));

            _backends = backends;
            OwnerNode = ownerNode ?? backends[0].OwnerNode;

            foreach (var backend in _backends)
            {
                backend.Started += id => OnChildStarted(backend, id);
                backend.Completed += id => OnChildCompleted(backend, id);
                backend.Interrupted += id => OnChildInterrupted(backend, id);
            }
        }

        /// <inheritdoc />
        public Node? OwnerNode { get; }

        /// <inheritdoc />
        public event Action<string>? Started;

        /// <inheritdoc />
        public event Action<string>? Completed;

        /// <inheritdoc />
        public event Action<string>? Interrupted;

        /// <inheritdoc />
        public bool HasAnimation(string id)
        {
            return _backends.Any(backend => backend.HasAnimation(id));
        }

        /// <inheritdoc />
        public void Play(string id, bool loop)
        {
            var chosen = Resolve(id);
            if (chosen == null)
                return;

            var switching = _active != null && !ReferenceEquals(_active, chosen);
            if (switching && _currentId != null)
                Interrupted?.Invoke(_currentId);

            if (switching)
                _active!.Stop();

            ClearQueued();

            _active = chosen;
            _currentId = id;
            chosen.Play(id, loop);
        }

        /// <inheritdoc />
        public void Queue(string id, bool loop)
        {
            var chosen = Resolve(id);
            if (chosen == null)
                return;

            if (_active == null)
            {
                Play(id, loop);
                return;
            }

            if (ReferenceEquals(_active, chosen))
            {
                ClearQueued();
                chosen.Queue(id, loop);
                return;
            }

            _queuedBackend = chosen;
            _queuedId = id;
            _queuedLoop = loop;
        }

        /// <inheritdoc />
        public void Stop()
        {
            ClearQueued();
            var previous = _active;
            _active = null;
            _currentId = null;
            previous?.Stop();
        }

        /// <inheritdoc />
        public bool TryGetAnimationDuration(string id, out float seconds)
        {
            seconds = 0f;
            return Resolve(id) is IAnimationTimingProvider timing &&
                   timing.TryGetAnimationDuration(id, out seconds);
        }

        /// <inheritdoc />
        public bool TryGetCurrentAnimationRemaining(out float seconds)
        {
            seconds = 0f;
            return _active is IAnimationTimingProvider timing &&
                   timing.TryGetCurrentAnimationRemaining(out seconds);
        }

        private IAnimationBackend? Resolve(string id)
        {
            return _backends.FirstOrDefault(backend => backend.HasAnimation(id));
        }

        private void ClearQueued()
        {
            _queuedBackend = null;
            _queuedId = null;
            _queuedLoop = false;
        }

        private void OnChildStarted(IAnimationBackend backend, string id)
        {
            if (!ReferenceEquals(backend, _active))
                return;

            Started?.Invoke(id);
        }

        private void OnChildCompleted(IAnimationBackend backend, string id)
        {
            if (!ReferenceEquals(backend, _active))
                return;

            Completed?.Invoke(id);

            if (!ReferenceEquals(backend, _active) || _queuedBackend is not { } nextBackend ||
                _queuedId is not { } nextId)
                return;

            var nextLoop = _queuedLoop;
            ClearQueued();

            backend.Stop();
            _active = nextBackend;
            _currentId = nextId;
            nextBackend.Play(nextId, nextLoop);
        }

        private void OnChildInterrupted(IAnimationBackend backend, string id)
        {
            if (!ReferenceEquals(backend, _active))
                return;

            Interrupted?.Invoke(id);
        }
    }
}
