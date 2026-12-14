namespace STS2RitsuLib.Interactions.RightClick
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Handles a local right-click request before the built-in model-interface handler.
    ///     </para>
    ///     <para xml:lang="zh-CN">在内置的模型接口处理器之前处理本地右键请求。</para>
    /// </summary>
    public interface IModRightClickHandler
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the handler priority; higher-priority handlers run first. Defaults to <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">获取处理器优先级；优先级越高，运行越早。默认为 <c>0</c>。</para>
        /// </summary>
        int Priority => 0;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to handle a local right-click request.
        ///     </para>
        ///     <para xml:lang="zh-CN">尝试处理本地右键请求。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The local right-click request context.</para>
        ///     <para xml:lang="zh-CN">本地右键请求上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when the request was accepted and its input should be consumed; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         请求已被接受且应消耗此次输入时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        bool TryHandle(ModRightClickContext context);
    }
}
