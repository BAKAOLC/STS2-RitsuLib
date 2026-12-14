namespace STS2RitsuLib.Interop
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional JSON Pointer lists used by <see cref="KeyedJsonDomTransport" /> for subtree synchronization.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <see cref="KeyedJsonDomTransport" /> 用于同步子树的可选 JSON Pointer 列表。
    ///     </para>
    /// </summary>
    /// <param name="PullPaths">
    ///     <para xml:lang="en">
    ///         Pointers read from the keyed provider through node getters, or <see langword="null" /> when unused.
    ///     </para>
    ///     <para xml:lang="zh-CN">通过节点读取器从键控提供方拉取数据时使用的指针；未配置时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="PushPaths">
    ///     <para xml:lang="en">
    ///         Pointers written through node setters when pushing document subtrees, or <see langword="null" />
    ///         when unused.
    ///     </para>
    ///     <para xml:lang="zh-CN">通过节点写入器推送文档子树时使用的指针；未配置时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="MergePushPaths">
    ///     <para xml:lang="en">
    ///         Pointers written through merge-at hooks when pushing object subtrees, or <see langword="null" />
    ///         when unused.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过指定位置合并钩子推送对象子树时使用的指针；未配置时为 <see langword="null" />。
    ///     </para>
    /// </param>
    public sealed record KeyedJsonPathRouting(string[]? PullPaths, string[]? PushPaths, string[]? MergePushPaths);
}
