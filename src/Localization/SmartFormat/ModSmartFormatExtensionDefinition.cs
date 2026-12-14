namespace STS2RitsuLib.Localization.SmartFormat
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes a registered SmartFormat extension instance, its implementation type, ordering value,
    ///         and owning mod.
    ///     </para>
    ///     <para xml:lang="zh-CN">描述已注册的 SmartFormat 扩展实例、实现类型、排序值及所属模组。</para>
    /// </summary>
    /// <param name="OwnerModId">
    ///     <para xml:lang="en">Manifest ID of the mod that registered the extension.</para>
    ///     <para xml:lang="zh-CN">注册该扩展的模组清单 ID。</para>
    /// </param>
    /// <param name="Kind">
    ///     <para xml:lang="en">Category indicating whether the extension is a selector source or formatter.</para>
    ///     <para xml:lang="zh-CN">指示该扩展属于选择器数据源还是格式化器的类别。</para>
    /// </param>
    /// <param name="ImplementationType">
    ///     <para xml:lang="en">Concrete runtime type of the extension implementation.</para>
    ///     <para xml:lang="zh-CN">扩展实现的具体运行时类型。</para>
    /// </param>
    /// <param name="Order">
    ///     <para xml:lang="en">Relative sort order within the owning mod; lower values are injected earlier.</para>
    ///     <para xml:lang="zh-CN">所属模组内的相对排序值；数值越小越先注入。</para>
    /// </param>
    /// <param name="Instance">
    ///     <para xml:lang="en">Extension instance implementing <c>ISource</c> or <c>IFormatter</c>.</para>
    ///     <para xml:lang="zh-CN">实现 <c>ISource</c> 或 <c>IFormatter</c> 的扩展实例。</para>
    /// </param>
    public sealed record ModSmartFormatExtensionDefinition(
        string OwnerModId,
        SmartFormatExtensionKind Kind,
        Type ImplementationType,
        int Order,
        object Instance)
    {
        internal ModSmartFormatExtensionDefinition(
            string ownerModId,
            SmartFormatExtensionKind kind,
            Type implementationType,
            int order,
            object instance,
            long sequence)
            : this(ownerModId, kind, implementationType, order, instance)
        {
            Sequence = sequence;
        }

        internal long Sequence { get; init; }
    }
}
