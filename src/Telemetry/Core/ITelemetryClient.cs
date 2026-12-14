using System.Text.Json.Nodes;

namespace STS2RitsuLib.Telemetry
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides an applicant-scoped telemetry client. Capture calls do nothing when the matching request is not
    ///         authorized.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供以申请方为作用域的遥测客户端。对应申请项未获授权时，采集调用不会执行任何操作。
    ///     </para>
    /// </summary>
    public interface ITelemetryClient
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the ID of the applicant represented by this client.</para>
        ///     <para xml:lang="zh-CN">获取此客户端所代表的申请方 ID。</para>
        /// </summary>
        string ApplicantId { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether <paramref name="requestId" /> is currently authorized.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="requestId" /> 当前是否已获授权。
        ///     </para>
        /// </summary>
        /// <param name="requestId">
        ///     <para xml:lang="en">Request ID declared by the applicant to check for user authorization.</para>
        ///     <para xml:lang="zh-CN">要检查用户授权状态的申请方申请项 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the applicant and <paramref name="requestId" /> are registered and
        ///         currently authorized by user consent; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若申请方与 <paramref name="requestId" /> 均已注册且当前已获得用户授权，则返回
        ///         <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        bool IsEnabled(string requestId);

        /// <summary>
        ///     <para xml:lang="en">Captures a properties-only event for an authorized request.</para>
        ///     <para xml:lang="zh-CN">为已获授权的申请项采集仅包含属性的事件。</para>
        /// </summary>
        /// <param name="eventName">
        ///     <para xml:lang="en">Stable non-empty telemetry event name.</para>
        ///     <para xml:lang="zh-CN">稳定的非空遥测事件名称。</para>
        /// </param>
        /// <param name="requestId">
        ///     <para xml:lang="en">Non-empty request ID whose user consent authorizes this event.</para>
        ///     <para xml:lang="zh-CN">授权此事件的非空申请项 ID。</para>
        /// </param>
        /// <param name="properties">
        ///     <para xml:lang="en">
        ///         Optional flat key-value metadata attached to the event, or <see langword="null" /> for none.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的随事件附加的扁平键值元数据；不需要时可为 <see langword="null" />。
        ///     </para>
        /// </param>
        void Capture(
            string eventName,
            string requestId,
            IReadOnlyDictionary<string, object?>? properties = null);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Captures an event with a structured applicant payload for an authorized request.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为已获授权的申请项采集带有结构化申请方负载的事件。
        ///     </para>
        /// </summary>
        /// <param name="eventName">
        ///     <para xml:lang="en">Stable non-empty telemetry event name.</para>
        ///     <para xml:lang="zh-CN">稳定的非空遥测事件名称。</para>
        /// </param>
        /// <param name="requestId">
        ///     <para xml:lang="en">Non-empty request ID whose user consent authorizes this event.</para>
        ///     <para xml:lang="zh-CN">授权此事件的非空申请项 ID。</para>
        /// </param>
        /// <param name="payload">
        ///     <para xml:lang="en">Structured <see cref="JsonNode" /> payload attached to the event.</para>
        ///     <para xml:lang="zh-CN">附加到该事件的结构化 <see cref="JsonNode" /> 负载。</para>
        /// </param>
        /// <param name="properties">
        ///     <para xml:lang="en">
        ///         Optional flat key-value metadata attached to the event, or <see langword="null" /> for none.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的随事件附加的扁平键值元数据；不需要时可为 <see langword="null" />。
        ///     </para>
        /// </param>
        void CapturePayload(
            string eventName,
            string requestId,
            JsonNode payload,
            IReadOnlyDictionary<string, object?>? properties = null);

        /// <summary>
        ///     <para xml:lang="en">Captures an exception under the <c>diagnostics</c> request.</para>
        ///     <para xml:lang="zh-CN">在 <c>diagnostics</c> 申请项下采集异常。</para>
        /// </summary>
        /// <param name="exception">
        ///     <para xml:lang="en">Exception to capture when the <c>diagnostics</c> request is authorized.</para>
        ///     <para xml:lang="zh-CN">在 <c>diagnostics</c> 申请项已获授权时要采集的异常。</para>
        /// </param>
        /// <param name="properties">
        ///     <para xml:lang="en">
        ///         Optional flat key-value diagnostic metadata attached to the event, or <see langword="null" /> for
        ///         none.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的随事件附加的扁平键值诊断元数据；不需要时可为 <see langword="null" />。
        ///     </para>
        /// </param>
        void CaptureException(
            Exception exception,
            IReadOnlyDictionary<string, object?>? properties = null);
    }
}
