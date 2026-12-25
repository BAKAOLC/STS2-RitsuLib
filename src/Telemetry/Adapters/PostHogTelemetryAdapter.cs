using System.Net;
using System.Text.Json;

namespace STS2RitsuLib.Telemetry
{
    /// <summary>
    ///     <para xml:lang="en">Sends telemetry through the PostHog batch API.</para>
    ///     <para xml:lang="zh-CN">通过 PostHog 批量 API 发送遥测数据。</para>
    /// </summary>
    public sealed class PostHogTelemetryAdapter : ITelemetryAdapter
    {
        private const int MaxBatchBytes = 1024 * 1024;

        private static readonly HttpClient Client = new(new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };

        private readonly Uri _batchEndpoint;

        /// <summary>
        ///     <para xml:lang="en">Initializes a PostHog adapter for a fixed host and project API key.</para>
        ///     <para xml:lang="zh-CN">使用固定主机地址和项目 API 密钥初始化 PostHog 适配器。</para>
        /// </summary>
        /// <param name="host">
        ///     <para xml:lang="en">
        ///         Absolute HTTP or HTTPS PostHog host root URL, such as <c>https://us.i.posthog.com</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         绝对 HTTP 或 HTTPS 格式的 PostHog 主机根地址，例如 <c>https://us.i.posthog.com</c>。
        ///     </para>
        /// </param>
        /// <param name="projectApiKey">
        ///     <para xml:lang="en">Non-empty PostHog project API key included in each batch request.</para>
        ///     <para xml:lang="zh-CN">随每次批量请求发送的非空 PostHog 项目 API 密钥。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="host" /> or <paramref name="projectApiKey" /> is <see langword="null" />, empty, or
        ///         whitespace, or <paramref name="host" /> does not use the <c>http</c> or <c>https</c> scheme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="host" /> 或 <paramref name="projectApiKey" /> 为 <see langword="null" />、空字符串或
        ///         仅含空白字符，或 <paramref name="host" /> 未使用 <c>http</c> 或 <c>https</c> 协议。
        ///     </para>
        /// </exception>
        /// <exception cref="UriFormatException">
        ///     <para xml:lang="en"><paramref name="host" /> is not a valid absolute URI.</para>
        ///     <para xml:lang="zh-CN"><paramref name="host" /> 不是有效的绝对 URI。</para>
        /// </exception>
        public PostHogTelemetryAdapter(string host, string projectApiKey)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(host);
            Host = new(host.TrimEnd('/'), UriKind.Absolute);
            if (Host.Scheme is not ("http" or "https"))
                throw new ArgumentException("The PostHog host must use HTTP or HTTPS.", nameof(host));
            _batchEndpoint = new(Host, "/batch/");

            ArgumentException.ThrowIfNullOrWhiteSpace(projectApiKey);
            ProjectApiKey = projectApiKey;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the PostHog host root, such as <c>https://us.i.posthog.com</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 PostHog 主机根地址，例如 <c>https://us.i.posthog.com</c>。
        ///     </para>
        /// </summary>
        public Uri Host { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the PostHog project API key.</para>
        ///     <para xml:lang="zh-CN">获取 PostHog 项目 API 密钥。</para>
        /// </summary>
        public string ProjectApiKey { get; }

        /// <inheritdoc />
        public string AdapterId => "posthog";

        /// <inheritdoc />
        public string EndpointDescription => _batchEndpoint.ToString();

        /// <inheritdoc />
        /// <remarks>
        ///     <para xml:lang="en">Batches larger than 1 MiB of UTF-8 JSON fail without an HTTP request. Queued delivery splits oversized batches and discards a single event that cannot fit.</para>
        ///     <para xml:lang="zh-CN">UTF-8 JSON 超过 1 MiB 的批次会直接失败，不发起 HTTP 请求。队列投递会拆分过大的批次，并丢弃仍无法容纳的单个事件。</para>
        /// </remarks>
        public async ValueTask<TelemetrySendResult> SendAsync(
            TelemetryApplicant applicant,
            IReadOnlyList<TelemetryEnvelope> events,
            CancellationToken cancellationToken = default)
        {
            var (result, _) = await SendBatchAsync(applicant, events, cancellationToken).ConfigureAwait(false);
            return result;
        }

        internal async ValueTask<(TelemetrySendResult Result, bool PayloadTooLarge)> SendBatchAsync(
            TelemetryApplicant applicant,
            IReadOnlyList<TelemetryEnvelope> events,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(applicant);
            ArgumentNullException.ThrowIfNull(events);
            cancellationToken.ThrowIfCancellationRequested();

            byte[] body;
            try
            {
                var batch = events.Select(evt => new
                {
                    @event = evt.EventName,
                    distinct_id = evt.Properties.GetValueOrDefault("anonymous_install_id"),
                    properties = BuildProperties(evt),
                    timestamp = evt.TimestampUtc,
                }).ToArray();

                body = JsonSerializer.SerializeToUtf8Bytes(new
                {
                    api_key = ProjectApiKey,
                    batch,
                }, TelemetryJson.Options);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                return (TelemetrySendResult.Fail($"PostHog telemetry batch serialization failed: {ex.Message}"), true);
            }

            if (body.Length > MaxBatchBytes)
                return (TelemetrySendResult.Fail("PostHog telemetry batch exceeds the 1 MiB JSON limit."), true);

            try
            {
                using var content = new ByteArrayContent(body);
                content.Headers.ContentType = new("application/json") { CharSet = "utf-8" };
                using var response = await Client.PostAsync(
                    _batchEndpoint,
                    content,
                    cancellationToken);

                return response.IsSuccessStatusCode
                    ? (TelemetrySendResult.Ok(), false)
                    : (TelemetrySendResult.Fail($"{(int)response.StatusCode} {response.ReasonPhrase}"),
                        response.StatusCode == HttpStatusCode.RequestEntityTooLarge);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return (TelemetrySendResult.Fail($"Timed out posting telemetry to {Host}."), false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return (TelemetrySendResult.Fail(ex.Message), false);
            }
        }

        private static Dictionary<string, object?> BuildProperties(TelemetryEnvelope evt)
        {
            var props = new Dictionary<string, object?>(evt.Properties, StringComparer.OrdinalIgnoreCase)
            {
                ["schema"] = evt.Schema,
                ["applicant_id"] = evt.ApplicantId,
                ["request_id"] = evt.RequestId,
                ["category"] = evt.Category.ToString(),
            };

            if (evt.Payload != null)
                props["payload"] = evt.Payload;

            return props;
        }
    }
}
