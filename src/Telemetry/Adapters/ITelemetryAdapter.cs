namespace STS2RitsuLib.Telemetry
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Sends one applicant's authorized telemetry events to that applicant's fixed backend.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将一个申请方已获授权的遥测事件发送到该申请方的固定后端。
    ///     </para>
    /// </summary>
    public interface ITelemetryAdapter
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the stable adapter ID, such as <c>http_json</c> or <c>posthog</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取稳定的适配器 ID，例如 <c>http_json</c> 或 <c>posthog</c>。
        ///     </para>
        /// </summary>
        string AdapterId { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the human-readable endpoint description shown in settings.</para>
        ///     <para xml:lang="zh-CN">获取设置界面中显示的端点说明。</para>
        /// </summary>
        string EndpointDescription { get; }

        /// <summary>
        ///     <para xml:lang="en">Sends one event batch for <paramref name="applicant" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="applicant" /> 发送一个事件批次。</para>
        /// </summary>
        /// <param name="applicant">
        ///     <para xml:lang="en">Registered applicant whose fixed backend receives the batch.</para>
        ///     <para xml:lang="zh-CN">接收该批次的已注册申请方。</para>
        /// </param>
        /// <param name="events">
        ///     <para xml:lang="en">Authorized telemetry event envelopes to send in this batch.</para>
        ///     <para xml:lang="zh-CN">要在当前批次中发送的已授权遥测事件信封列表。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Token used to cancel the asynchronous send operation.</para>
        ///     <para xml:lang="zh-CN">用于取消异步发送操作的取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="ValueTask{TResult}" /> yielding a <see cref="TelemetrySendResult" /> indicating whether
        ///         the backend accepted the batch or why delivery failed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回一个 <see cref="ValueTask{TResult}" />，其 <see cref="TelemetrySendResult" /> 结果指示后端是否
        ///         接受了该批次，或在投递失败时说明失败原因。
        ///     </para>
        /// </returns>
        ValueTask<TelemetrySendResult> SendAsync(
            TelemetryApplicant applicant,
            IReadOnlyList<TelemetryEnvelope> events,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    ///     <para xml:lang="en">Represents the result of a telemetry adapter's send attempt.</para>
    ///     <para xml:lang="zh-CN">表示遥测适配器一次发送尝试的结果。</para>
    /// </summary>
    public readonly record struct TelemetrySendResult
    {
        /// <summary>
        ///     <para xml:lang="en">Initializes a send result.</para>
        ///     <para xml:lang="zh-CN">初始化发送结果。</para>
        /// </summary>
        /// <param name="success">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the adapter accepted the batch; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若适配器接受了该批次则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <param name="errorMessage">
        ///     <para xml:lang="en">
        ///         Optional diagnostic message describing why delivery failed, or <see langword="null" /> when
        ///         <paramref name="success" /> is <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         说明投递失败原因的可选诊断消息；当 <paramref name="success" /> 为 <see langword="true" /> 时
        ///         通常为 <see langword="null" />。
        ///     </para>
        /// </param>
        public TelemetrySendResult(bool success, string? errorMessage = null)
        {
            Success = success;
            ErrorMessage = errorMessage;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets whether the adapter accepted the batch.</para>
        ///     <para xml:lang="zh-CN">获取适配器是否接受了该批次。</para>
        /// </summary>
        public bool Success { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the error message when <see cref="Success" /> is <see langword="false" />, or
        ///         <see langword="null" /> when the send succeeded.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <see cref="Success" /> 为 <see langword="false" /> 时的错误信息；发送成功时为
        ///         <see langword="null" />。
        ///     </para>
        /// </summary>
        public string? ErrorMessage { get; }

        /// <summary>
        ///     <para xml:lang="en">Creates a successful send result.</para>
        ///     <para xml:lang="zh-CN">创建表示发送成功的结果。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="TelemetrySendResult" /> whose <see cref="Success" /> is <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <see cref="Success" /> 为 <see langword="true" /> 的 <see cref="TelemetrySendResult" />。
        ///     </para>
        /// </returns>
        public static TelemetrySendResult Ok()
        {
            return new(true);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a failed send result with an error message.</para>
        ///     <para xml:lang="zh-CN">创建带错误信息的发送失败结果。</para>
        /// </summary>
        /// <param name="errorMessage">
        ///     <para xml:lang="en">Human-readable reason explaining why delivery failed.</para>
        ///     <para xml:lang="zh-CN">说明投递失败原因的可读消息。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="TelemetrySendResult" /> whose <see cref="Success" /> is <see langword="false" /> and
        ///         whose <see cref="ErrorMessage" /> is set to <paramref name="errorMessage" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <see cref="Success" /> 为 <see langword="false" /> 且 <see cref="ErrorMessage" /> 设为
        ///         <paramref name="errorMessage" /> 的 <see cref="TelemetrySendResult" />。
        ///     </para>
        /// </returns>
        public static TelemetrySendResult Fail(string errorMessage)
        {
            return new(false, errorMessage);
        }
    }
}
