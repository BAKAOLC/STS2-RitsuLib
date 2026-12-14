namespace STS2RitsuLib.Content
{
    /// <summary>
    ///     <para xml:lang="en">Describes the source displayed for a piece of content.</para>
    ///     <para xml:lang="zh-CN">描述为一项内容显示的来源。</para>
    /// </summary>
    public readonly record struct ContentSourceDescriptor
    {
        /// <summary>
        ///     <para xml:lang="en">Initializes a content-source descriptor.</para>
        ///     <para xml:lang="zh-CN">初始化内容来源描述。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The source mod ID, or <c>Vanilla</c> for base-game content.</para>
        ///     <para xml:lang="zh-CN">来源模组 ID；原版内容使用 <c>Vanilla</c>。</para>
        /// </param>
        /// <param name="displayName">
        ///     <para xml:lang="en">
        ///         Optional display name, or <see langword="null" /> to resolve from known mod metadata.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选显示名称；为 <see langword="null" /> 时根据已知模组元数据解析。
        ///     </para>
        /// </param>
        public ContentSourceDescriptor(string modId, string? displayName = null)
        {
            ModId = modId;
            DisplayName = displayName;
        }

        /// <summary>
        ///     <para xml:lang="en">Source mod ID, or <c>Vanilla</c> for base-game content.</para>
        ///     <para xml:lang="zh-CN">来源模组 ID；原版内容使用 <c>Vanilla</c>。</para>
        /// </summary>
        public string ModId { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional source display name, or <see langword="null" /> to resolve from known mod metadata.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的来源显示名称；为 <see langword="null" /> 时根据已知模组元数据解析。</para>
        /// </summary>
        public string? DisplayName { get; init; }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Allows a model to override the content-source metadata displayed by the UI.
    ///     </para>
    ///     <para xml:lang="zh-CN">允许模型覆盖界面显示的内容来源元数据。</para>
    /// </summary>
    public interface IContentSourceSupplier
    {
        /// <summary>
        ///     <para xml:lang="en">Content-source metadata to display for this model.</para>
        ///     <para xml:lang="zh-CN">为此模型显示的内容来源元数据。</para>
        /// </summary>
        ContentSourceDescriptor ContentSource { get; }
    }
}
