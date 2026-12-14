using System.Text.Json.Nodes;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Serializable document storing all persisted capabilities attached to a single model.</para>
    ///     <para xml:lang="zh-CN">用于持久化单个模型所附加全部能力的可序列化文档。</para>
    /// </summary>
    public sealed class ModelCapabilitySaveDocument
    {
        /// <summary>
        ///     <para xml:lang="en">Persisted capability entries stored in display and execution order.</para>
        ///     <para xml:lang="zh-CN">按显示与执行顺序保存的能力条目列表。</para>
        /// </summary>
        public List<ModelCapabilitySaveEntry> Capabilities { get; set; } = [];
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Serializable entry storing the identity, schema version, and state payload of one model capability.
    ///     </para>
    ///     <para xml:lang="zh-CN">用于保存单个模型能力的标识符、架构版本及状态负载的可序列化条目。</para>
    /// </summary>
    public sealed class ModelCapabilitySaveEntry
    {
        /// <summary>
        ///     <para xml:lang="en">Stable capability identifier matching <see cref="IModelCapability.CapabilityId" />.</para>
        ///     <para xml:lang="zh-CN">与 <see cref="IModelCapability.CapabilityId" /> 对应的稳定能力标识符。</para>
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        ///     <para xml:lang="en">Schema version recorded when <see cref="Data" /> was serialized. Defaults to <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">序列化 <see cref="Data" /> 时记录的架构版本；默认为 <c>1</c>。</para>
        /// </summary>
        public int Schema { get; set; } = 1;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Serialized JSON state payload for the capability, or <see langword="null" /> for stateless entries.
        ///     </para>
        ///     <para xml:lang="zh-CN">能力序列化后的 JSON 状态负载；无状态条目为 <see langword="null" />。</para>
        /// </summary>
        public JsonNode? Data { get; set; }
    }
}
