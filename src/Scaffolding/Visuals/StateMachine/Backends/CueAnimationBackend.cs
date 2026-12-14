using Godot;
using STS2RitsuLib.Scaffolding.Visuals.Definition;

namespace STS2RitsuLib.Scaffolding.Visuals.StateMachine.Backends
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Drives cue-based visuals from static textures and <see cref="VisualFrameSequence" /> definitions.
    ///     </para>
    ///     <para xml:lang="zh-CN">根据静态纹理和 <see cref="VisualFrameSequence" /> 定义驱动基于视觉提示的效果。</para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Animation IDs map case-insensitively to cue keys in <see cref="VisualCueSet.FrameSequenceByCue" />
    ///         (preferred) or <see cref="VisualCueSet.TexturePathByCue" /> (fallback static texture). Non-looping frame
    ///         sequences raise <see cref="Completed" /> after their final frame finishes.
    ///     </para>
    ///     <para xml:lang="en">
    ///         Non-looping static cues raise <see cref="Completed" /> on the next idle frame when attached to a scene
    ///         tree so the state machine can advance without synchronously re-entering the caller.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         动画 ID 会不区分大小写地映射到 <see cref="VisualCueSet.FrameSequenceByCue" /> 中的视觉提示键（优先）或
    ///         <see cref="VisualCueSet.TexturePathByCue" />（回退静态纹理）。非循环帧序列在最后一帧播放结束后触发
    ///         <see cref="Completed" />。
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当节点位于场景树中时，非循环静态视觉提示会在下一空闲帧触发 <see cref="Completed" />，使状态机能够
    ///         继续推进而不会同步重入调用方。
    ///     </para>
    /// </remarks>
    public sealed class CueAnimationBackend : IAnimationBackend, IAnimationTimingProvider
    {
        private readonly VisualCueSet _cues;
        private readonly Callable _finishedCallable;
        private readonly Sprite2D _sprite;
        private string? _currentId;
        private string? _queuedId;
        private bool _queuedLoop;
        private CueFrameSequencePlayer? _subscribedPlayer;

        /// <summary>
        ///     <para xml:lang="en">Binds <paramref name="cues" /> to <paramref name="sprite" /> under <paramref name="root" />.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="cues" /> 绑定到 <paramref name="root" /> 下的 <paramref name="sprite" />。</para>
        /// </summary>
        /// <param name="root">
        ///     <para xml:lang="en">The owning visuals root node used to host playback helpers and deferred timers.</para>
        ///     <para xml:lang="zh-CN">用于承载播放辅助节点和延迟计时器的视觉根节点。</para>
        /// </param>
        /// <param name="sprite">
        ///     <para xml:lang="en">The target <see cref="Sprite2D" /> whose texture and style are updated during playback.</para>
        ///     <para xml:lang="zh-CN">播放期间用于更新纹理和样式的目标 <see cref="Sprite2D" />。</para>
        /// </param>
        /// <param name="cues">
        ///     <para xml:lang="en">The cue set defining frame sequences, static textures, and optional per-cue styles.</para>
        ///     <para xml:lang="zh-CN">定义帧序列、静态纹理及可选单提示样式的视觉提示集。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="root" />, <paramref name="sprite" />, or <paramref name="cues" /> is
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="root" />、<paramref name="sprite" /> 或 <paramref name="cues" /> 为
        ///         <see langword="null" />。
        ///     </para>
        /// </exception>
        public CueAnimationBackend(Node root, Sprite2D sprite, VisualCueSet cues)
        {
            ArgumentNullException.ThrowIfNull(root);
            ArgumentNullException.ThrowIfNull(sprite);
            ArgumentNullException.ThrowIfNull(cues);
            OwnerNode = root;
            _sprite = sprite;
            _cues = cues;
            _finishedCallable = Callable.From(OnSequenceFinished);
        }

        /// <inheritdoc />
        public Node OwnerNode { get; }

        /// <inheritdoc />
        public event Action<string>? Started;

        /// <inheritdoc />
        public event Action<string>? Completed;

        /// <inheritdoc />
        public event Action<string>? Interrupted;

        /// <inheritdoc />
        public bool HasAnimation(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return false;

            if (_cues.FrameSequenceByCue is { Count: > 0 } sequences &&
                TryGetOrdinalIgnoreCase(sequences, id, out var sequence) &&
                sequence is { Frames.Count: > 0 })
                return true;

            return _cues.TexturePathByCue is { Count: > 0 } textures &&
                   TryGetOrdinalIgnoreCase(textures, id, out var path) &&
                   !string.IsNullOrWhiteSpace(path);
        }

        /// <inheritdoc />
        public void Play(string id, bool loop)
        {
            if (!HasAnimation(id))
                return;

            if (_currentId != null)
                Interrupted?.Invoke(_currentId);

            UnsubscribeActivePlayer();
            CueFrameSequencePlayer.StopUnder(OwnerNode);

            _queuedId = null;
            _currentId = null;

            if (_cues.FrameSequenceByCue is { Count: > 0 } sequences &&
                TryGetOrdinalIgnoreCase(sequences, id, out var sequence) &&
                sequence is { Frames.Count: > 0 })
            {
                var player = CueFrameSequencePlayer.EnsureUnder(OwnerNode);
                var playbackSequence = sequence.Loop == loop ? sequence : sequence with { Loop = loop };
                if (!player.TryStart(_sprite, playbackSequence))
                    return;

                _currentId = id;
                SubscribePlayer(player);
                Started?.Invoke(id);
                return;
            }

            if (_cues.TexturePathByCue is not { Count: > 0 } textures ||
                !TryGetOrdinalIgnoreCase(textures, id, out var path) ||
                string.IsNullOrWhiteSpace(path)) return;
            var tex = ResourceLoader.Load<Texture2D>(path);
            if (tex == null)
                return;

            _currentId = id;
            _sprite.Texture = tex;
            if (_cues.TextureStyleByCue is { Count: > 0 } styles &&
                TryGetOrdinalIgnoreCase(styles, id, out var style))
                style.ApplyTo(_sprite);

            Started?.Invoke(id);

            if (!loop)
                DeferCompletion(id);
        }

        /// <inheritdoc />
        public void Queue(string id, bool loop)
        {
            if (!HasAnimation(id))
                return;

            if (_currentId == null)
            {
                Play(id, loop);
                return;
            }

            _queuedId = id;
            _queuedLoop = loop;
        }

        /// <inheritdoc />
        public void Stop()
        {
            _queuedId = null;
            _currentId = null;
            UnsubscribeActivePlayer();
            CueFrameSequencePlayer.StopUnder(OwnerNode);
        }

        /// <inheritdoc />
        public bool TryGetAnimationDuration(string id, out float seconds)
        {
            seconds = 0f;
            if (string.IsNullOrWhiteSpace(id))
                return false;

            if (_cues.FrameSequenceByCue is not { Count: > 0 } sequences ||
                !TryGetOrdinalIgnoreCase(sequences, id, out var sequence) ||
                sequence is not { Frames.Count: > 0 })
                return false;

            seconds = GetSequenceDuration(sequence);
            return seconds > 0f;
        }

        /// <inheritdoc />
        public bool TryGetCurrentAnimationRemaining(out float seconds)
        {
            seconds = 0f;
            return GodotObject.IsInstanceValid(_subscribedPlayer) &&
                   _subscribedPlayer!.TryGetRemaining(out seconds);
        }

        /// <summary>
        ///     <para xml:lang="en">Stops active playback and detaches any frame-sequence completion handlers. Repeated calls are safe.</para>
        ///     <para xml:lang="zh-CN">停止当前播放并断开所有帧序列完成处理程序；可安全地重复调用。</para>
        /// </summary>
        public void Dispose()
        {
            UnsubscribeActivePlayer();
            CueFrameSequencePlayer.StopUnder(OwnerNode);
        }

        private void SubscribePlayer(CueFrameSequencePlayer player)
        {
            _subscribedPlayer = player;
            player.Connect(CueFrameSequencePlayer.SignalName.Finished, _finishedCallable);
        }

        private void UnsubscribeActivePlayer()
        {
            if (_subscribedPlayer == null)
                return;

            if (GodotObject.IsInstanceValid(_subscribedPlayer) &&
                _subscribedPlayer.IsConnected(CueFrameSequencePlayer.SignalName.Finished, _finishedCallable))
                _subscribedPlayer.Disconnect(CueFrameSequencePlayer.SignalName.Finished, _finishedCallable);

            _subscribedPlayer = null;
        }

        private void OnSequenceFinished()
        {
            UnsubscribeActivePlayer();
            var id = _currentId ?? string.Empty;
            _currentId = null;
            Completed?.Invoke(id);
            ConsumeQueue();
        }

        private void DeferCompletion(string id)
        {
            if (!GodotObject.IsInstanceValid(OwnerNode))
                return;

            var tree = OwnerNode.GetTree();
            if (tree == null)
            {
                _currentId = null;
                Completed?.Invoke(id);
                ConsumeQueue();
                return;
            }

            var timer = tree.CreateTimer(0.0);
            timer.Timeout += () =>
            {
                if (!GodotObject.IsInstanceValid(OwnerNode) || !GodotObject.IsInstanceValid(_sprite))
                    return;

                if (_currentId != id)
                    return;

                _currentId = null;
                Completed?.Invoke(id);
                ConsumeQueue();
            };
        }

        private void ConsumeQueue()
        {
            if (_queuedId is not { } next)
                return;

            var loop = _queuedLoop;
            _queuedId = null;
            Play(next, loop);
        }

        private static bool TryGetOrdinalIgnoreCase<TValue>(IReadOnlyDictionary<string, TValue> map, string key,
            out TValue? value)
        {
            if (map.TryGetValue(key, out var direct))
            {
                value = direct;
                return true;
            }

            foreach (var kv in map)
            {
                if (!string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
                    continue;

                value = kv.Value;
                return true;
            }

            value = default;
            return false;
        }

        private static float GetSequenceDuration(VisualFrameSequence sequence)
        {
            return sequence.Frames.Select(frame => frame.DurationSeconds)
                .Select(seconds => !float.IsFinite(seconds) || seconds <= 0f ? 1f / 60f : seconds).Sum();
        }
    }
}
