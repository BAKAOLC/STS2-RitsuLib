namespace STS2RitsuLib.Telemetry
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Represents a disabled telemetry destination for an applicant whose backend is not configured.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         表示遥测后端尚未配置时为申请方使用的禁用遥测目标。
    ///     </para>
    /// </summary>
    public sealed class DisabledTelemetryAdapter : ITelemetryAdapter
    {
        /// <summary>
        ///     <para xml:lang="en">Initializes a disabled adapter with a user-visible reason.</para>
        ///     <para xml:lang="zh-CN">使用向用户显示的说明原因初始化禁用的遥测适配器。</para>
        /// </summary>
        /// <param name="reason">
        ///     <para xml:lang="en">
        ///         Human-readable reason reported by <see cref="EndpointDescription" /> and returned on send attempts;
        ///         when empty or whitespace, a default unconfigured message is used.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="EndpointDescription" /> 展示并在发送尝试时返回的可读原因；为空或仅含空白字符时，
        ///         将使用默认的未配置提示消息。
        ///     </para>
        /// </param>
        public DisabledTelemetryAdapter(string reason)
        {
            EndpointDescription = string.IsNullOrWhiteSpace(reason) ? "Telemetry backend is not configured." : reason;
        }

        /// <inheritdoc />
        public string AdapterId => "disabled";

        /// <inheritdoc />
        public string EndpointDescription { get; }

        /// <inheritdoc />
        public ValueTask<TelemetrySendResult> SendAsync(
            TelemetryApplicant applicant,
            IReadOnlyList<TelemetryEnvelope> events,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult(TelemetrySendResult.Fail(EndpointDescription));
        }
    }
}
