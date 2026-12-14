using STS2RitsuLib.Scaffolding.Visuals.Definition;

namespace STS2RitsuLib.Scaffolding.Visuals
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides entry points for building <see cref="VisualCueSet" /> and <see cref="VisualFrameSequence" /> data used
    ///         by combat visuals, world scenes, Ancient event stages, and similar contexts.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供用于构建 <see cref="VisualCueSet" /> 和 <see cref="VisualFrameSequence" /> 数据的入口，
    ///         这些数据可用于战斗视觉效果、世界场景、先古事件舞台等。
    ///     </para>
    /// </summary>
    public static class ModVisualCues
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a new <see cref="VisualCueSetBuilder" /> for configuring a <see cref="VisualCueSet" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建用于配置 <see cref="VisualCueSet" /> 的新 <see cref="VisualCueSetBuilder" />。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="VisualCueSetBuilder" /> instance.</para>
        ///     <para xml:lang="zh-CN">新的 <see cref="VisualCueSetBuilder" /> 实例。</para>
        /// </returns>
        public static VisualCueSetBuilder CueSet()
        {
            return VisualCueSetBuilder.Create();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a new <see cref="VisualFrameSequenceBuilder" /> for configuring a
        ///         <see cref="VisualFrameSequence" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建用于配置 <see cref="VisualFrameSequence" /> 的新 <see cref="VisualFrameSequenceBuilder" />。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="VisualFrameSequenceBuilder" /> instance.</para>
        ///     <para xml:lang="zh-CN">新的 <see cref="VisualFrameSequenceBuilder" /> 实例。</para>
        /// </returns>
        public static VisualFrameSequenceBuilder FrameSequence()
        {
            return VisualFrameSequenceBuilder.Create();
        }
    }
}
