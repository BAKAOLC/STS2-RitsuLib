namespace STS2RitsuLib.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Configures the public <c>ModelDb</c> entry assigned to a RitsuLib-registered model.
    ///     </para>
    ///     <para xml:lang="zh-CN">配置分配给 RitsuLib 已注册模型的公共 <c>ModelDb</c> 条目。</para>
    /// </summary>
    public readonly record struct ModelPublicEntryOptions
    {
        internal ModelPublicEntryOptions(ModelPublicEntryKind kind, string? value)
        {
            Kind = kind;
            Value = value;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the default entry rule: <c>&lt;MOD&gt;_&lt;CATEGORY&gt;_&lt;CLR_TYPE_NAME&gt;</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取默认条目规则：<c>&lt;MOD&gt;_&lt;CATEGORY&gt;_&lt;CLR_TYPE_NAME&gt;</c>。
        ///     </para>
        /// </summary>
        public static ModelPublicEntryOptions FromTypeName => default;

        internal ModelPublicEntryKind Kind { get; }

        internal string? Value { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an entry rule using an author-selected stem:
        ///         <c>&lt;MOD&gt;_&lt;CATEGORY&gt;_&lt;STEM&gt;</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建使用作者指定名称段的条目规则：<c>&lt;MOD&gt;_&lt;CATEGORY&gt;_&lt;STEM&gt;</c>。
        ///     </para>
        /// </summary>
        /// <param name="entryStem">
        ///     <para xml:lang="en">The non-empty custom stem appended after the mod and category prefix.</para>
        ///     <para xml:lang="zh-CN">追加在模组与类别前缀之后的非空自定义名称段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="ModelPublicEntryOptions" /> value configured to format the public entry from
        ///         <paramref name="entryStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置为基于 <paramref name="entryStem" /> 生成公共条目的 <see cref="ModelPublicEntryOptions" /> 值。
        ///     </para>
        /// </returns>
        public static ModelPublicEntryOptions FromStem(string entryStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(entryStem);
            return new(ModelPublicEntryKind.Stem, entryStem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an entry rule using the supplied complete public entry after normalization.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建直接使用规范化后完整公共条目的规则。</para>
        /// </summary>
        /// <param name="fullPublicEntry">
        ///     <para xml:lang="en">The non-empty complete public entry name to normalize and assign.</para>
        ///     <para xml:lang="zh-CN">要进行规范化并分配的完整非空公共条目名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="ModelPublicEntryOptions" /> value configured to assign
        ///         <paramref name="fullPublicEntry" /> directly.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置为直接分配 <paramref name="fullPublicEntry" /> 的 <see cref="ModelPublicEntryOptions" /> 值。
        ///     </para>
        /// </returns>
        public static ModelPublicEntryOptions FromFullPublicEntry(string fullPublicEntry)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(fullPublicEntry);
            return new(ModelPublicEntryKind.FullEntry, fullPublicEntry);
        }
    }

    internal enum ModelPublicEntryKind
    {
        FromTypeName = 0,
        Stem = 1,
        FullEntry = 2,
    }
}
