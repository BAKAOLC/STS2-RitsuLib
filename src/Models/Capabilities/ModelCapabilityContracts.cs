using System.Text.Json.Nodes;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Base contract for a capability attached to an <see cref="AbstractModel" /> instance.</para>
    ///     <para xml:lang="zh-CN">附加到 <see cref="AbstractModel" /> 实例的能力基础契约。</para>
    /// </summary>
    public interface IModelCapability
    {
        /// <summary>
        ///     <para xml:lang="en">Stable capability identifier used for runtime lookup and persistence.</para>
        ///     <para xml:lang="zh-CN">用于运行时查找和持久化的稳定能力标识符。</para>
        /// </summary>
        string CapabilityId { get; }

        /// <summary>
        ///     <para xml:lang="en">Current owning model, or <see langword="null" /> when detached.</para>
        ///     <para xml:lang="zh-CN">当前所属模型；未附加时为 <see langword="null" />。</para>
        /// </summary>
        AbstractModel? Owner { get; }

        /// <summary>
        ///     <para xml:lang="en">Attaches this capability to <paramref name="owner" />.</para>
        ///     <para xml:lang="zh-CN">将此能力附加到 <paramref name="owner" />。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">The model that will own this capability.</para>
        ///     <para xml:lang="zh-CN">将拥有此能力的模型。</para>
        /// </param>
        /// <param name="isInternal">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> for internal lifecycle transfers such as cloning or save restoration that
        ///         should suppress user-facing attach side effects; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时表示复制或读档恢复等内部生命周期流转，应跳过面向用户的附加副作用；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </param>
        void Attach(AbstractModel owner, bool isInternal = false);

        /// <summary>
        ///     <para xml:lang="en">Detaches this capability from its current owner.</para>
        ///     <para xml:lang="zh-CN">将此能力从当前所属模型分离。</para>
        /// </summary>
        /// <param name="isInternal">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> for internal lifecycle transfers that should suppress user-facing detach side
        ///         effects; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时表示内部生命周期流转，应跳过面向用户的分离副作用；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </param>
        void Detach(bool isInternal = false);
    }

    /// <summary>
    ///     <para xml:lang="en">Typed capability contract for capabilities restricted to a specific model family.</para>
    ///     <para xml:lang="zh-CN">仅适用于特定模型族的类型化能力契约。</para>
    /// </summary>
    /// <typeparam name="TModel">
    ///     <para xml:lang="en">The model base type this capability supports.</para>
    ///     <para xml:lang="zh-CN">此能力支持的模型基类类型。</para>
    /// </typeparam>
    public interface IModelCapability<out TModel> : IModelCapability
        where TModel : AbstractModel
    {
        /// <summary>
        ///     <para xml:lang="en">Current typed owning model, or <see langword="null" /> when detached.</para>
        ///     <para xml:lang="zh-CN">当前的类型化所属模型；未附加时为 <see langword="null" />。</para>
        /// </summary>
        new TModel? Owner { get; }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional interface implemented by ordinary model classes to seed their default capability list.
    ///     </para>
    ///     <para xml:lang="zh-CN">普通模型类可实现的可选接口，用于填充自身默认能力列表。</para>
    /// </summary>
    public interface IModelCapabilitySource
    {
        /// <summary>
        ///     <para xml:lang="en">Adds this model's own default capabilities to <paramref name="capabilities" />.</para>
        ///     <para xml:lang="zh-CN">将此模型自身的默认能力添加到 <paramref name="capabilities" />。</para>
        /// </summary>
        /// <param name="capabilities">
        ///     <para xml:lang="en">Mutable default-capability list being populated for this model instance.</para>
        ///     <para xml:lang="zh-CN">正在为此模型实例填充的可变默认能力列表。</para>
        /// </param>
        void BuildDefaultCapabilities(ModelCapabilityList capabilities);
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional capability merge contract invoked by
    ///         <see cref="ModelCapabilitySet.Apply(IModelCapability, ApplyModelCapabilityOptions)" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         由 <see cref="ModelCapabilitySet.Apply(IModelCapability, ApplyModelCapabilityOptions)" />
    ///         调用的可选能力合并契约。
    ///     </para>
    /// </summary>
    public interface IModelCapabilityMergeHandler
    {
        /// <summary>
        ///     <para xml:lang="en">Attempts to merge <paramref name="incoming" /> into this capability.</para>
        ///     <para xml:lang="zh-CN">尝试将 <paramref name="incoming" /> 合并到此能力。</para>
        /// </summary>
        /// <param name="incoming">
        ///     <para xml:lang="en">The incoming capability being applied to the same model.</para>
        ///     <para xml:lang="zh-CN">正在应用到同一模型的新增能力。</para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">Application options governing the merge operation.</para>
        ///     <para xml:lang="zh-CN">控制合并操作的应用选项。</para>
        /// </param>
        /// <param name="merged">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the resulting capability instance (this
        ///         instance updated in place, a replacement instance, or <see langword="null" /> to remove the
        ///         capability).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时，接收合并结果能力实例（可以是原地修改后的当前实例、替换实例，或表示移除该能力的
        ///         <see langword="null" />）。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if this capability handled the merge; <see langword="false" /> to leave it
        ///         untouched and continue searching.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若此能力处理了此次合并则返回 <see langword="true" />；返回 <see langword="false" /> 表示不处理并继续查找。
        ///     </para>
        /// </returns>
        bool TryMergeWith(
            IModelCapability incoming,
            ApplyModelCapabilityOptions options,
            out IModelCapability? merged);

        /// <summary>
        ///     <para xml:lang="en">Attempts to subtract <paramref name="incoming" /> from this capability.</para>
        ///     <para xml:lang="zh-CN">尝试从此能力中减去 <paramref name="incoming" />。</para>
        /// </summary>
        /// <param name="incoming">
        ///     <para xml:lang="en">The capability delta being subtracted from the same model.</para>
        ///     <para xml:lang="zh-CN">正在从同一模型减去的能力差量。</para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">Application options governing the subtractive merge operation.</para>
        ///     <para xml:lang="zh-CN">控制减法合并操作的应用选项。</para>
        /// </param>
        /// <param name="merged">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the remaining capability instance, or
        ///         <see langword="null" /> if the capability should be removed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时，接收剩余的能力实例；若应移除该能力则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if this capability handled the subtraction; <see langword="false" /> to leave
        ///         it untouched and continue searching.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若此能力处理了此次减法合并则返回 <see langword="true" />；返回 <see langword="false" /> 表示不处理并继续查找。
        ///     </para>
        /// </returns>
        bool TrySubtractiveMergeWith(
            IModelCapability incoming,
            ApplyModelCapabilityOptions options,
            out IModelCapability? merged);
    }

    /// <summary>
    ///     <para xml:lang="en">Optional JSON persistence contract for capabilities that store state across saves.</para>
    ///     <para xml:lang="zh-CN">需要在存档间持久化状态的能力可实现的 JSON 持久化契约。</para>
    /// </summary>
    public interface IModelCapabilityJsonState
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Current schema version written alongside this capability's persisted state. Defaults to <c>1</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">写入此能力持久化状态时附带的当前架构版本；默认为 <c>1</c>。</para>
        /// </summary>
        int SchemaVersion => 1;

        /// <summary>
        ///     <para xml:lang="en">Serializes this capability's state for persistence.</para>
        ///     <para xml:lang="zh-CN">序列化此能力的状态以供持久化。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A JSON node representing the capability state, or <see langword="null" /> for stateless capabilities.
        ///     </para>
        ///     <para xml:lang="zh-CN">表示能力状态的 JSON 节点；无状态能力可返回 <see langword="null" />。</para>
        /// </returns>
        JsonNode? SaveState();

        /// <summary>
        ///     <para xml:lang="en">Restores this capability's state from persisted JSON data.</para>
        ///     <para xml:lang="zh-CN">从持久化 JSON 数据恢复此能力的状态。</para>
        /// </summary>
        /// <param name="state">
        ///     <para xml:lang="en">
        ///         The previously saved JSON state node, or <see langword="null" /> if no payload was stored.
        ///     </para>
        ///     <para xml:lang="zh-CN">先前保存的 JSON 状态节点；未存储状态负载时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="schemaVersion">
        ///     <para xml:lang="en">Schema version recorded when <paramref name="state" /> was written.</para>
        ///     <para xml:lang="zh-CN">写入 <paramref name="state" /> 时记录的架构版本。</para>
        /// </param>
        void LoadState(JsonNode? state, int schemaVersion);
    }

    /// <summary>
    ///     <para xml:lang="en">Optional capability callback invoked after its owning model has been cloned.</para>
    ///     <para xml:lang="zh-CN">所属模型被复制后调用的可选能力回调。</para>
    /// </summary>
    public interface IModelCapabilityCloneNotification
    {
        /// <summary>
        ///     <para xml:lang="en">Called on the cloned capability after it has been attached to <paramref name="clonedOwner" />.</para>
        ///     <para xml:lang="zh-CN">在复制出的能力附加到 <paramref name="clonedOwner" /> 后调用。</para>
        /// </summary>
        /// <param name="originalOwner">
        ///     <para xml:lang="en">The prototype model that was cloned.</para>
        ///     <para xml:lang="zh-CN">被复制的原模型。</para>
        /// </param>
        /// <param name="clonedOwner">
        ///     <para xml:lang="en">The newly cloned model that now owns this capability.</para>
        ///     <para xml:lang="zh-CN">当前拥有此能力的新复制模型。</para>
        /// </param>
        /// <param name="originalCapability">
        ///     <para xml:lang="en">The source capability instance on <paramref name="originalOwner" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="originalOwner" /> 上的源能力实例。</para>
        /// </param>
        void AfterOwnerCloned(AbstractModel originalOwner, AbstractModel clonedOwner,
            IModelCapability originalCapability);
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional contract controlling how a capability creates its copy when its owner is cloned.
    ///     </para>
    ///     <para xml:lang="zh-CN">控制所属模型复制时如何创建能力副本的可选契约。</para>
    /// </summary>
    public interface IModelCapabilityCloneHandler
    {
        /// <summary>
        ///     <para xml:lang="en">Creates the capability instance to attach to <paramref name="clonedOwner" />.</para>
        ///     <para xml:lang="zh-CN">创建要附加到 <paramref name="clonedOwner" /> 的能力实例。</para>
        /// </summary>
        /// <param name="clonedOwner">
        ///     <para xml:lang="en">The cloned model receiving the new capability instance.</para>
        ///     <para xml:lang="zh-CN">接收新能力实例的复制模型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A capability instance initialized for <paramref name="clonedOwner" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="clonedOwner" /> 初始化好的能力实例。</para>
        /// </returns>
        IModelCapability CloneFor(AbstractModel clonedOwner);
    }

    /// <summary>
    ///     <para xml:lang="en">Options controlling how a capability is applied to a <see cref="ModelCapabilitySet" />.</para>
    ///     <para xml:lang="zh-CN">控制如何将能力应用到 <see cref="ModelCapabilitySet" /> 的选项。</para>
    /// </summary>
    /// <param name="AllowMerge">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> to allow existing <see cref="IModelCapabilityMergeHandler" /> instances to merge
    ///         the incoming capability; <see langword="false" /> to skip merging.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see langword="true" /> 时允许现有 <see cref="IModelCapabilityMergeHandler" /> 合并传入能力；为
    ///         <see langword="false" /> 时跳过合并。
    ///     </para>
    /// </param>
    /// <param name="UseSubtractiveMerge">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> to invoke subtractive merging instead of additive merging; when no handler
    ///         merges, the incoming capability is not attached.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see langword="true" /> 时执行减法合并而非普通合并；若无处理程序匹配，则不会附加传入能力。
    ///     </para>
    /// </param>
    /// <param name="IsUpgrade">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> when applying the capability as part of an owner upgrade, marking capability
    ///         dynamic variables as upgraded where applicable.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see langword="true" /> 时表示此操作属于所属模型升级的一部分，并在适用时将能力动态变量标记为已升级。
    ///     </para>
    /// </param>
    /// <param name="Extra">
    ///     <para xml:lang="en">Optional read-only dictionary of caller-supplied metadata passed through to merge handlers.</para>
    ///     <para xml:lang="zh-CN">透传给合并处理程序的可选只读附加元数据字典。</para>
    /// </param>
    public readonly record struct ApplyModelCapabilityOptions(
        bool AllowMerge = true,
        bool UseSubtractiveMerge = false,
        bool IsUpgrade = false,
        IReadOnlyDictionary<string, object?>? Extra = null)
    {
        /// <summary>
        ///     <para xml:lang="en">Creates options for applying a capability as part of an owner upgrade.</para>
        ///     <para xml:lang="zh-CN">创建在所属模型升级期间应用能力时使用的选项。</para>
        /// </summary>
        /// <param name="allowMerge">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to allow merging with an existing capability; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时允许与已有能力合并；否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <param name="extra">
        ///     <para xml:lang="en">Optional metadata dictionary passed through to merge handlers.</para>
        ///     <para xml:lang="zh-CN">透传给合并处理程序的可选附加元数据字典。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         An <see cref="ApplyModelCapabilityOptions" /> value with <see cref="IsUpgrade" /> set to
        ///         <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="IsUpgrade" /> 设为 <see langword="true" /> 的
        ///         <see cref="ApplyModelCapabilityOptions" /> 值。
        ///     </para>
        /// </returns>
        public static ApplyModelCapabilityOptions Upgrade(
            bool allowMerge = true,
            IReadOnlyDictionary<string, object?>? extra = null)
        {
            return new(allowMerge, false, true, extra);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Controls how unknown saved capability entries are handled by bulk collection operations.</para>
    ///     <para xml:lang="zh-CN">控制批量集合操作如何处理未知的已保存能力条目。</para>
    /// </summary>
    public enum UnknownModelCapabilityPolicy
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Keep unknown entries so saved data from optional or currently unloaded mods round-trips intact.
        ///     </para>
        ///     <para xml:lang="zh-CN">保留未知条目，使可选或当前未加载模组的存档数据能够完整往返保存。</para>
        /// </summary>
        Preserve,

        /// <summary>
        ///     <para xml:lang="en">Remove unknown entries along with known capabilities.</para>
        ///     <para xml:lang="zh-CN">将未知条目与已知能力一并移除。</para>
        /// </summary>
        Remove,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Controls ordered insertion behavior when the requested anchor capability is not attached.
    ///     </para>
    ///     <para xml:lang="zh-CN">控制有序插入时找不到目标锚点能力的处理策略。</para>
    /// </summary>
    public enum MissingModelCapabilityAnchorPolicy
    {
        /// <summary>
        ///     <para xml:lang="en">Add the capability at the end of the list.</para>
        ///     <para xml:lang="zh-CN">将能力添加到末尾。</para>
        /// </summary>
        Append,

        /// <summary>
        ///     <para xml:lang="en">Add the capability at the beginning of the list.</para>
        ///     <para xml:lang="zh-CN">将能力添加到开头。</para>
        /// </summary>
        Prepend,

        /// <summary>
        ///     <para xml:lang="en">Skip insertion and return <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">跳过插入并返回 <see langword="null" />。</para>
        /// </summary>
        Skip,

        /// <summary>
        ///     <para xml:lang="en">Throw an <see cref="InvalidOperationException" />.</para>
        ///     <para xml:lang="zh-CN">抛出 <see cref="InvalidOperationException" />。</para>
        /// </summary>
        Throw,
    }
}
