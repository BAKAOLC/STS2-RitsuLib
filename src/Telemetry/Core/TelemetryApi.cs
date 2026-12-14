using System.Text.Json.Nodes;
using STS2RitsuLib.Telemetry.RunHistory;

namespace STS2RitsuLib.Telemetry
{
    /// <summary>
    ///     <para xml:lang="en">Provides public helper entry points for the telemetry framework.</para>
    ///     <para xml:lang="zh-CN">提供遥测框架的公共辅助入口。</para>
    /// </summary>
    public static class TelemetryApi
    {
        /// <summary>
        ///     <para xml:lang="en">Creates an applicant-scoped telemetry client.</para>
        ///     <para xml:lang="zh-CN">创建以申请方为作用域的遥测客户端。</para>
        /// </summary>
        /// <param name="applicantId">
        ///     <para xml:lang="en">Non-empty telemetry applicant ID represented by the returned client.</para>
        ///     <para xml:lang="zh-CN">所返回客户端代表的非空遥测申请方 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <see cref="ITelemetryClient" /> scoped to <paramref name="applicantId" />.</para>
        ///     <para xml:lang="zh-CN">作用域限定为 <paramref name="applicantId" /> 的 <see cref="ITelemetryClient" />。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="applicantId" /> is <see langword="null" />, empty, or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="applicantId" /> 为 <see langword="null" />、空字符串或仅含空白字符。
        ///     </para>
        /// </exception>
        public static ITelemetryClient GetClient(string applicantId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(applicantId);
            return new TelemetryClient(applicantId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Captures a complete base-game run-history JSON payload for an applicant under the <c>run_history</c>
        ///         request when authorized.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <c>run_history</c> 申请项已获授权时，为申请方采集完整的原版游戏历史记录 JSON 负载。
        ///     </para>
        /// </summary>
        /// <param name="applicantId">
        ///     <para xml:lang="en">Non-empty ID of the target telemetry applicant.</para>
        ///     <para xml:lang="zh-CN">目标遥测申请方的非空 ID。</para>
        /// </param>
        /// <param name="runHistory">
        ///     <para xml:lang="en">
        ///         Complete base-game run-history JSON payload; cloned before queuing so later caller mutations do not
        ///         affect the event.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         完整的原版游戏历史记录 JSON 负载；入队前会被深拷贝，避免调用方后续修改影响已采集事件。
        ///     </para>
        /// </param>
        /// <param name="applicantPayload">
        ///     <para xml:lang="en">
        ///         Optional mod-specific JSON payload cloned alongside the run history, or <see langword="null" /> for
        ///         none.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的随历史记录一并深拷贝附加的模组专属 JSON 负载；不需要时可为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <param name="properties">
        ///     <para xml:lang="en">
        ///         Optional flat key-value metadata merged into the event properties, or <see langword="null" /> for
        ///         none.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的合并到事件属性中的扁平键值元数据；不需要时可为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="applicantId" /> is <see langword="null" />, empty, or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="applicantId" /> 为 <see langword="null" />、空字符串或仅含空白字符。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="runHistory" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="runHistory" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static void CaptureVanillaRunHistory(
            string applicantId,
            JsonNode runHistory,
            JsonNode? applicantPayload = null,
            IReadOnlyDictionary<string, object?>? properties = null)
        {
            RunHistoryTelemetryCollector.CaptureVanillaRunHistory(
                applicantId,
                runHistory,
                applicantPayload,
                properties);
        }
    }
}
