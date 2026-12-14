namespace STS2RitsuLib.Scaffolding.Visuals.Definition
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a fluent builder for <see cref="VisualFrameSequence" /> instances with per-frame durations.
    ///     </para>
    ///     <para xml:lang="zh-CN">提供可配置逐帧时长的 <see cref="VisualFrameSequence" /> 流式构建器。</para>
    /// </summary>
    public sealed class VisualFrameSequenceBuilder
    {
        private readonly List<VisualNodeStyle?> _frameStyles = [];
        private readonly List<VisualFrame> _frames = [];
        private VisualNodeStyle? _defaultStyle;
        private bool _loop;

        private VisualFrameSequenceBuilder()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Starts a new frame-sequence definition.</para>
        ///     <para xml:lang="zh-CN">开始定义新的帧序列。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A new empty <see cref="VisualFrameSequenceBuilder" /> instance.</para>
        ///     <para xml:lang="zh-CN">新的空白 <see cref="VisualFrameSequenceBuilder" /> 实例。</para>
        /// </returns>
        public static VisualFrameSequenceBuilder Create()
        {
            return new();
        }

        /// <summary>
        ///     <para xml:lang="en">Appends a frame.</para>
        ///     <para xml:lang="zh-CN">追加一帧。</para>
        /// </summary>
        /// <param name="texturePath">
        ///     <para xml:lang="en">The Godot resource path to the frame texture.</para>
        ///     <para xml:lang="zh-CN">该帧纹理的 Godot 资源路径。</para>
        /// </param>
        /// <param name="durationSeconds">
        ///     <para xml:lang="en">The finite display duration in seconds before advancing to the next frame.</para>
        ///     <para xml:lang="zh-CN">切换到下一帧前的有限显示时长（秒）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The same <see cref="VisualFrameSequenceBuilder" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">用于流式链式调用的当前 <see cref="VisualFrameSequenceBuilder" /> 实例。</para>
        /// </returns>
        public VisualFrameSequenceBuilder Frame(string texturePath, float durationSeconds)
        {
            return Frame(texturePath, durationSeconds, null);
        }

        /// <summary>
        ///     <para xml:lang="en">Appends a frame with optional style overrides applied while it is visible.</para>
        ///     <para xml:lang="zh-CN">追加一帧，并可在该帧可见期间应用样式覆盖。</para>
        /// </summary>
        /// <param name="texturePath">
        ///     <para xml:lang="en">The Godot resource path to the frame texture.</para>
        ///     <para xml:lang="zh-CN">该帧纹理的 Godot 资源路径。</para>
        /// </param>
        /// <param name="durationSeconds">
        ///     <para xml:lang="en">The finite display duration in seconds before advancing to the next frame.</para>
        ///     <para xml:lang="zh-CN">切换到下一帧前的有限显示时长（秒）。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">Optional visual style overrides applied while this frame is displayed.</para>
        ///     <para xml:lang="zh-CN">显示此帧期间应用的可选视觉样式覆盖。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The same <see cref="VisualFrameSequenceBuilder" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">用于流式链式调用的当前 <see cref="VisualFrameSequenceBuilder" /> 实例。</para>
        /// </returns>
        public VisualFrameSequenceBuilder Frame(string texturePath, float durationSeconds, VisualNodeStyle? style)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(texturePath);
            if (!float.IsFinite(durationSeconds))
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), durationSeconds,
                    "Frame duration must be a finite value.");

            _frames.Add(new(texturePath, durationSeconds));
            _frameStyles.Add(style);
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the default style applied to frames that do not define their own style.</para>
        ///     <para xml:lang="zh-CN">设置应用于未单独定义样式之帧的默认样式。</para>
        /// </summary>
        /// <param name="style">
        ///     <para xml:lang="en">The default <see cref="VisualNodeStyle" /> to apply as a fallback.</para>
        ///     <para xml:lang="zh-CN">作为回退使用的默认 <see cref="VisualNodeStyle" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The same <see cref="VisualFrameSequenceBuilder" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">用于流式链式调用的当前 <see cref="VisualFrameSequenceBuilder" /> 实例。</para>
        /// </returns>
        public VisualFrameSequenceBuilder DefaultStyle(VisualNodeStyle style)
        {
            ArgumentNullException.ThrowIfNull(style);
            _defaultStyle = style;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets whether the sequence loops after its last frame. The default is <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置序列在最后一帧之后是否循环；默认值为 <see langword="false" />。
        ///     </para>
        /// </summary>
        /// <param name="loop">
        ///     <para xml:lang="en"><see langword="true" /> to restart playback from the first frame after the last frame; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时在播放完最后一帧后从第一帧重新开始，否则为 <see langword="false" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The same <see cref="VisualFrameSequenceBuilder" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">用于流式链式调用的当前 <see cref="VisualFrameSequenceBuilder" /> 实例。</para>
        /// </returns>
        public VisualFrameSequenceBuilder Loop(bool loop = true)
        {
            _loop = loop;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Builds an immutable sequence. At least one frame is required.</para>
        ///     <para xml:lang="zh-CN">构建不可变序列；序列必须至少包含一帧。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">An immutable <see cref="VisualFrameSequence" /> containing the configured frames and styles.</para>
        ///     <para xml:lang="zh-CN">包含已配置帧和样式的不可变 <see cref="VisualFrameSequence" />。</para>
        /// </returns>
        public VisualFrameSequence Build()
        {
            return _frames.Count == 0
                ? throw new InvalidOperationException("Frame sequence must contain at least one frame.")
                : new(
                    [.. _frames],
                    _loop,
                    _defaultStyle,
                    _frameStyles.Any(static s => s != null) ? _frameStyles.ToArray() : null);
        }
    }
}
