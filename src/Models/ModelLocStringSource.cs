using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Models
{
    /// <summary>
    ///     <para xml:lang="en"><see cref="LocString" /> table-and-key mapping for a known model family.</para>
    ///     <para xml:lang="zh-CN">已知模型族的 <see cref="LocString" /> 表与键映射。</para>
    /// </summary>
    /// <param name="ModelType">
    ///     <para xml:lang="en">Base or concrete <see cref="AbstractModel" /> type matched by this source.</para>
    ///     <para xml:lang="zh-CN">此来源匹配的 <see cref="AbstractModel" /> 基类或具体类型。</para>
    /// </param>
    /// <param name="Table">
    ///     <para xml:lang="en">Localization table name containing the mapped entry.</para>
    ///     <para xml:lang="zh-CN">包含映射条目的本地化表名称。</para>
    /// </param>
    /// <param name="Key">
    ///     <para xml:lang="en">Delegate computing the localization key for a matching model instance.</para>
    ///     <para xml:lang="zh-CN">为匹配模型实例计算本地化键的委托。</para>
    /// </param>
    /// <param name="Resolve">
    ///     <para xml:lang="en">Delegate reading the model's active <see cref="LocString" /> property.</para>
    ///     <para xml:lang="zh-CN">读取模型当前有效 <see cref="LocString" /> 属性的委托。</para>
    /// </param>
    public sealed record ModelLocStringSource(
        Type ModelType,
        string Table,
        Func<AbstractModel, string> Key,
        Func<AbstractModel, LocString> Resolve)
    {
        /// <summary>
        ///     <para xml:lang="en">Determines whether this source applies to <paramref name="model" />.</para>
        ///     <para xml:lang="zh-CN">确定此来源是否适用于 <paramref name="model" />。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance to test against <see cref="ModelType" />.</para>
        ///     <para xml:lang="zh-CN">要与 <see cref="ModelType" /> 进行匹配检查的模型实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="model" /> is assignable to <see cref="ModelType" />;
        ///         otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="model" /> 可赋值给 <see cref="ModelType" /> 则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool Matches(AbstractModel model)
        {
            ArgumentNullException.ThrowIfNull(model);

            return ModelType.IsInstanceOfType(model);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="LocString" /> from the mapped table and key without reading the model property.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         仅使用映射的表与键创建 <see cref="LocString" />，不读取模型属性。
        ///     </para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance passed to <see cref="Key" /> to compute the entry key.</para>
        ///     <para xml:lang="zh-CN">传给 <see cref="Key" /> 以计算条目键的模型实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="LocString" /> pointing to <see cref="Table" /> and the computed key.</para>
        ///     <para xml:lang="zh-CN">指向 <see cref="Table" /> 与计算所得键的新 <see cref="LocString" /> 实例。</para>
        /// </returns>
        public LocString CreateDefault(AbstractModel model)
        {
            ArgumentNullException.ThrowIfNull(model);

            return new(Table, Key(model));
        }
    }
}
