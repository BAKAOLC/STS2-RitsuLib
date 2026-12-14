namespace STS2RitsuLib.Scaffolding.Visuals.StateMachine
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines optional timing information for animation backends that can report clip duration and remaining playback
    ///         time. Existing <see cref="IAnimationBackend" /> implementations do not need to implement this interface.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         定义可选的动画计时信息，供能够报告片段总时长和剩余播放时间的后端实现。
    ///         现有的 <see cref="IAnimationBackend" /> 实现无需实现此接口。
    ///     </para>
    /// </summary>
    public interface IAnimationTimingProvider
    {
        /// <summary>
        ///     <para xml:lang="en">Tries to get the total playback duration of <paramref name="id" /> in real seconds.</para>
        ///     <para xml:lang="zh-CN">尝试获取 <paramref name="id" /> 以实际秒数表示的总播放时长。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The animation ID whose duration is queried.</para>
        ///     <para xml:lang="zh-CN">要查询时长的动画 ID。</para>
        /// </param>
        /// <param name="seconds">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the total duration in real seconds; otherwise,
        ///         <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收以实际秒数表示的总时长；否则为 <c>0</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a finite positive duration is available for <paramref name="id" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         能够为 <paramref name="id" /> 获取有限正时长时返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        bool TryGetAnimationDuration(string id, out float seconds);

        /// <summary>
        ///     <para xml:lang="en">Tries to get the remaining real seconds of the active animation.</para>
        ///     <para xml:lang="zh-CN">尝试获取当前活动动画剩余的实际秒数。</para>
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
        ///         <see langword="true" /> if remaining playback time is available for the active animation; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         能够获取当前活动动画的剩余播放时长时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        bool TryGetCurrentAnimationRemaining(out float seconds);
    }
}
