using MegaCrit.Sts2.Core.Timeline;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace STS2RitsuLib.Timeline.Scaffolding
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a mod <see cref="EpochModel" /> base with optional timeline portrait overrides. The unlock-epoch
    ///         templates in this namespace inherit from it.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供可选时间线肖像覆盖的模组 <see cref="EpochModel" /> 基类。此命名空间中的解锁历史节点模板均继承此类。
    ///     </para>
    /// </summary>
    public abstract class ModEpochTemplate : EpochModel, IModEpochAssetOverrides
    {
        /// <inheritdoc />
        public sealed override EpochEra Era => ModTimelineLayoutRegistry.ResolveEra(GetType());

        /// <inheritdoc />
        public sealed override int EraPosition => ModTimelineLayoutRegistry.ResolveEraPosition(GetType());

        /// <inheritdoc />
        public virtual EpochAssetProfile AssetProfile => EpochAssetProfile.Empty;

        /// <inheritdoc />
        public virtual string? CustomPackedPortraitPath => AssetProfile.PackedPortraitPath;

        /// <inheritdoc />
        public virtual string? CustomBigPortraitPath => AssetProfile.BigPortraitPath;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Validates that <paramref name="items" /> contains at least three entries for the base game's
        ///         unlock-text formatter, which reads the first three items.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         校验 <paramref name="items" /> 至少包含三项，以满足原版解锁文本格式化方法读取前三项的要求。
        ///     </para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">The unlocked model type represented by each item.</para>
        ///     <para xml:lang="zh-CN">每个条目对应的解锁模型类型。</para>
        /// </typeparam>
        /// <param name="items">
        ///     <para xml:lang="en">The resolved model list to validate.</para>
        ///     <para xml:lang="zh-CN">要校验的已解析模型列表。</para>
        /// </param>
        /// <param name="sourceName">
        ///     <para xml:lang="en">The property or registry name reported in diagnostics if validation fails.</para>
        ///     <para xml:lang="zh-CN">校验失败时在异常诊断信息中报告的属性或注册表名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The validated <paramref name="items" /> list.</para>
        ///     <para xml:lang="zh-CN">通过校验的 <paramref name="items" /> 列表。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when <paramref name="items" /> contains fewer than three entries.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="items" /> 少于三项时抛出。</para>
        /// </exception>
        protected IReadOnlyList<TModel> RequireUnlockPresentationItems<TModel>(
            IReadOnlyList<TModel> items,
            string sourceName)
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
            if (items.Count < 3)
                throw new InvalidOperationException(
                    $"Epoch '{Id}' requires at least three {typeof(TModel).Name} entries from {sourceName}; " +
                    "the built-in timeline unlock text reads the first three items.");

            return items;
        }
    }
}
