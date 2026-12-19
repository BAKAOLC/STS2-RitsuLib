using System.Text.Json.Nodes;

namespace STS2RitsuLib.Telemetry
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides telemetry data that is private to an applicant or explicitly shared with other applicants.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供申请方私有或经明确授权与其他申请方共享的遥测数据。
    ///     </para>
    /// </summary>
    public interface ITelemetryContributionProvider
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the ID of the mod that owns this contribution.</para>
        ///     <para xml:lang="zh-CN">获取拥有此数据贡献的模组 ID。</para>
        /// </summary>
        string ContributorModId { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the contribution's stable ID within the contributing mod.</para>
        ///     <para xml:lang="zh-CN">获取此数据贡献在提供方模组内的稳定 ID。</para>
        /// </summary>
        string ContributionId { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the data category to which this contribution can be attached.</para>
        ///     <para xml:lang="zh-CN">获取可附加此数据贡献的数据类别。</para>
        /// </summary>
        TelemetryDataCategory Category { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the contribution's visibility and routing policy.</para>
        ///     <para xml:lang="zh-CN">获取此数据贡献的可见性和路由策略。</para>
        /// </summary>
        TelemetryContributionVisibility Visibility { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds this contribution's payload for the current telemetry event. Private contributions are
        ///         attached only to their owning applicant; shared contributions require explicit consent for the
        ///         source.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为当前遥测事件构建此数据贡献的负载。私有数据贡献只会附加到其所属申请方；共享数据贡献需要针对
        ///         来源的明确授权。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">
        ///         Context describing the receiving applicant, request, event name, and any assembled base payload.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         描述接收申请方、申请项、事件名称及已组装基础负载的上下文信息。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="JsonNode" /> payload to attach for this contribution, or <see langword="null" /> to omit
        ///         the contribution from the event.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要为此数据贡献附加的 <see cref="JsonNode" /> 负载；若当前事件不包含此数据贡献，则返回
        ///         <see langword="null" />。
        ///     </para>
        /// </returns>
        JsonNode? Build(TelemetryContributionContext context);
    }

    /// <summary>
    ///     <para xml:lang="en">Provides context to a telemetry contribution provider.</para>
    ///     <para xml:lang="zh-CN">提供传递给遥测数据贡献提供程序的上下文。</para>
    /// </summary>
    public sealed class TelemetryContributionContext
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the ID of the applicant that will receive the event.</para>
        ///     <para xml:lang="zh-CN">获取将接收该事件的申请方 ID。</para>
        /// </summary>
        public required string ApplicantId { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the ID of the request currently being assembled.</para>
        ///     <para xml:lang="zh-CN">获取当前正在组装的申请项 ID。</para>
        /// </summary>
        public required string RequestId { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the name of the event currently being assembled.</para>
        ///     <para xml:lang="zh-CN">获取当前正在组装的事件名称。</para>
        /// </summary>
        public required string EventName { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the shared base payload already assembled for the event, or <see langword="null" /> if none
        ///         exists.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取已为该事件组装的共享基础负载；不存在时为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public JsonNode? BasePayload { get; init; }

        internal object? SourceData { get; init; }
    }
}
