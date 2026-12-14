using STS2RitsuLib.Utils.Persistence.Migration;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Specifies when a model-saved-data slot is written.</para>
    ///     <para xml:lang="zh-CN">指定模型保存数据槽位的写入时机。</para>
    /// </summary>
    public enum ModelSavedDataWritePolicy
    {
        /// <summary>
        ///     <para xml:lang="en">Writes only after the slot has been explicitly changed.</para>
        ///     <para xml:lang="zh-CN">仅在槽位被显式修改后写入。</para>
        /// </summary>
        WhenSet,

        /// <summary>
        ///     <para xml:lang="en">Writes when the current value differs from its default value.</para>
        ///     <para xml:lang="zh-CN">当前值不同于默认值时写入。</para>
        /// </summary>
        WhenNonDefault,

        /// <summary>
        ///     <para xml:lang="en">Writes whenever the slot has a value.</para>
        ///     <para xml:lang="zh-CN">只要槽位中存在值便写入。</para>
        /// </summary>
        AlwaysWhenPresent,
    }

    /// <summary>
    ///     <para xml:lang="en">Specifies how model-saved data behaves when a model is cloned.</para>
    ///     <para xml:lang="zh-CN">指定模型复制时如何处理模型保存数据。</para>
    /// </summary>
    public enum ModelSavedDataClonePolicy
    {
        /// <summary>
        ///     <para xml:lang="en">Deep-copies the saved value through the slot serializer.</para>
        ///     <para xml:lang="zh-CN">通过槽位序列化器深复制保存值。</para>
        /// </summary>
        Copy,

        /// <summary>
        ///     <para xml:lang="en">Does not copy this slot to the cloned model.</para>
        ///     <para xml:lang="zh-CN">不将此槽位复制到模型副本。</para>
        /// </summary>
        Drop,

        /// <summary>
        ///     <para xml:lang="en">Shares the same in-memory value with the cloned model.</para>
        ///     <para xml:lang="zh-CN">与模型副本共享同一个内存值。</para>
        /// </summary>
        Share,
    }

    /// <summary>
    ///     <para xml:lang="en">Configures one model-saved-data slot.</para>
    ///     <para xml:lang="zh-CN">配置单个模型保存数据槽位。</para>
    /// </summary>
    public sealed class ModelSavedDataOptions
    {
        /// <summary>
        ///     <para xml:lang="en">Schema version written for saves of this slot. Defaults to <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">此槽位写入存档时使用的架构版本号，默认为 <c>1</c>。</para>
        /// </summary>
        public int SchemaVersion { get; init; } = 1;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Policy controlling when this slot is persisted. Defaults to
        ///         <see cref="ModelSavedDataWritePolicy.WhenSet" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         控制此槽位持久化时机的策略，默认为 <see cref="ModelSavedDataWritePolicy.WhenSet" />。
        ///     </para>
        /// </summary>
        public ModelSavedDataWritePolicy WritePolicy { get; init; } = ModelSavedDataWritePolicy.WhenSet;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Policy controlling how this slot is handled during <c>AbstractModel.MutableClone</c>. Defaults to
        ///         <see cref="ModelSavedDataClonePolicy.Copy" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         控制此槽位在 <c>AbstractModel.MutableClone</c> 期间复制行为的策略，默认为
        ///         <see cref="ModelSavedDataClonePolicy.Copy" />。
        ///     </para>
        /// </summary>
        public ModelSavedDataClonePolicy ClonePolicy { get; init; } = ModelSavedDataClonePolicy.Copy;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional migrations applied when loading older schema versions, or <see langword="null" /> if none are
        ///         configured.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         读取旧架构版本数据时应用的可选迁移列表；未配置时为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public IReadOnlyList<IMigration>? Migrations { get; init; }
    }
}
