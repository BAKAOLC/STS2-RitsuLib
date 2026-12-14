using System.Text.Json;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">Carries the state and metadata for one synchronized configuration-topic change.</para>
    ///     <para xml:lang="zh-CN">携带一次同步配置主题变更的状态和元数据。</para>
    /// </summary>
    /// <param name="Topic">
    ///     <para xml:lang="en">Identifier of the synchronized configuration topic.</para>
    ///     <para xml:lang="zh-CN">同步配置主题的标识符。</para>
    /// </param>
    /// <param name="Revision">
    ///     <para xml:lang="en">Revision number of the committed topic state.</para>
    ///     <para xml:lang="zh-CN">已提交主题状态的修订号。</para>
    /// </param>
    /// <param name="ChangedByPeer">
    ///     <para xml:lang="en">Network ID of the peer that originated or reported the change.</para>
    ///     <para xml:lang="zh-CN">发起或报告此次变更的对等端网络 ID。</para>
    /// </param>
    /// <param name="Reason">
    ///     <para xml:lang="en">Short description or status token indicating why the topic changed.</para>
    ///     <para xml:lang="zh-CN">说明主题变更原因的简短描述或状态标记。</para>
    /// </param>
    /// <param name="StateJson">
    ///     <para xml:lang="en">JSON-serialized topic state.</para>
    ///     <para xml:lang="zh-CN">以 JSON 序列化的主题状态。</para>
    /// </param>
    public readonly record struct SidecarConfigTopicChangedEvent(
        string Topic,
        long Revision,
        ulong ChangedByPeer,
        string Reason,
        string StateJson);

    internal readonly record struct ConfigStateSnapshotMessage(string Topic, long Revision, string StateJson);

    internal readonly record struct ConfigChangeRequestMessage(
        string Topic,
        string RequestId,
        string DeltaJson,
        string Reason);

    internal readonly record struct ConfigChangeDecisionMessage(
        string Topic,
        string RequestId,
        bool Approved,
        string Reason,
        long Revision,
        string StateJson);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides host-authoritative Sidecar configuration synchronization. Topic-state updates are committed
    ///         before <see cref="TopicChanged" /> runs; its subscribers execute synchronously.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供主机权威的 Sidecar 配置同步。主题状态更新会在运行 <see cref="TopicChanged" /> 前提交；其订阅者同步执行。
    ///     </para>
    /// </summary>
    public static class RitsuLibSidecarConfigSyncService
    {
        private static readonly Lock Gate = new();
        private static readonly Lock HandlerGate = new();
        private static readonly Dictionary<string, TopicState> Topics = [];

        private static readonly RitsuLibSidecarMessageDescriptor<ConfigStateSnapshotMessage> SnapshotDescriptor = new(
            Const.ModId,
            "cfg_snapshot",
            m => JsonSerializer.SerializeToUtf8Bytes(m),
            payload => JsonSerializer.Deserialize<ConfigStateSnapshotMessage>(payload));

        private static readonly RitsuLibSidecarMessageDescriptor<ConfigChangeRequestMessage> RequestDescriptor = new(
            Const.ModId,
            "cfg_change_req",
            m => JsonSerializer.SerializeToUtf8Bytes(m),
            payload => JsonSerializer.Deserialize<ConfigChangeRequestMessage>(payload));

        private static readonly RitsuLibSidecarMessageDescriptor<ConfigChangeDecisionMessage> DecisionDescriptor = new(
            Const.ModId,
            "cfg_change_decision",
            m => JsonSerializer.SerializeToUtf8Bytes(m),
            payload => JsonSerializer.Deserialize<ConfigChangeDecisionMessage>(payload));

        private static IDisposable? _handlerSubscriptions;

        /// <summary>
        ///     <para xml:lang="en">Raised after a topic state is updated locally or from a remote snapshot or decision.</para>
        ///     <para xml:lang="zh-CN">在主题状态因本地更新或收到远程快照、决策而变更后引发。</para>
        /// </summary>
        public static event Action<SidecarConfigTopicChangedEvent>? TopicChanged;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers or replaces a synchronized configuration topic with its initial state, client-request
        ///         policy, and delta-application logic. Policy and delta callbacks run under the topic lock when a
        ///         host processes a request.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用初始状态、客户端请求策略和增量应用逻辑注册或替换同步配置主题。主机处理请求时，策略和增量回调在主题锁内运行。
        ///     </para>
        /// </summary>
        /// <typeparam name="TState">
        ///     <para xml:lang="en">JSON-serializable topic state type.</para>
        ///     <para xml:lang="zh-CN">支持 JSON 序列化的主题状态类型。</para>
        /// </typeparam>
        /// <typeparam name="TDelta">
        ///     <para xml:lang="en">JSON-serializable change-delta type submitted by clients.</para>
        ///     <para xml:lang="zh-CN">客户端提交且支持 JSON 序列化的变更增量类型。</para>
        /// </typeparam>
        /// <param name="topic">
        ///     <para xml:lang="en">Non-empty topic identifier.</para>
        ///     <para xml:lang="zh-CN">非空主题标识符。</para>
        /// </param>
        /// <param name="initialState">
        ///     <para xml:lang="en">Initial state stored at revision <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">以修订号 <c>1</c> 存储的初始状态。</para>
        /// </param>
        /// <param name="canClientRequest">
        ///     <para xml:lang="en">
        ///         Predicate receiving the sender's network ID and deserialized delta to decide whether a client
        ///         request is permitted.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收发送方网络 ID 与反序列化增量的谓词，用于判定是否允许该客户端请求。
        ///     </para>
        /// </param>
        /// <param name="applyDelta">
        ///     <para xml:lang="en">
        ///         Function that applies an approved delta to the current state and returns the updated state.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将已批准的增量应用到当前状态并返回更新后状态的函数。
        ///     </para>
        /// </param>
        public static void RegisterTopic<TState, TDelta>(
            string topic,
            TState initialState,
            Func<ulong, TDelta, bool> canClientRequest,
            Func<TState, TDelta, TState> applyDelta)
        {
            ArgumentException.ThrowIfNullOrEmpty(topic);
            ArgumentNullException.ThrowIfNull(canClientRequest);
            ArgumentNullException.ThrowIfNull(applyDelta);
            EnsureHandlers();
            lock (Gate)
            {
                Topics[topic] = new(
                    1,
                    JsonSerializer.Serialize(initialState),
                    (sender, deltaJson) =>
                    {
                        if (!TryDeserialize(deltaJson, out TDelta delta))
                            return false;
                        try
                        {
                            return canClientRequest(sender, delta);
                        }
                        catch (Exception ex)
                        {
                            RitsuLibSidecarRepeatedWarningLog.Warn(
                                $"config-can-client-request:topic={topic}:sender={sender}:{ex.GetType().FullName}:{ex.Message}",
                                $"[Sidecar] Config canClientRequest failed topic={topic}, sender={sender}: {ex}");
                            return false;
                        }
                    },
                    (stateJson, deltaJson) =>
                    {
                        if (!TryDeserialize(stateJson, out TState state) ||
                            !TryDeserialize(deltaJson, out TDelta delta))
                            return new(false, stateJson);
                        try
                        {
                            return new(true, JsonSerializer.Serialize(applyDelta(state, delta)));
                        }
                        catch (Exception ex)
                        {
                            RitsuLibSidecarRepeatedWarningLog.Warn(
                                $"config-apply-delta:topic={topic}:{ex.GetType().FullName}:{ex.Message}",
                                $"[Sidecar] Config applyDelta failed topic={topic}: {ex}");
                            return new(false, stateJson);
                        }
                    });
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sends a client-side configuration-change request through a direct network-service reference. A
        ///         successful result reports only local send acceptance, not host approval or state persistence.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过直接网络服务引用发送客户端配置变更请求。成功结果仅表示本地接受发送，不表示主机已批准或状态已持久化。
        ///     </para>
        /// </summary>
        /// <typeparam name="TDelta">
        ///     <para xml:lang="en">JSON-serializable change-delta type.</para>
        ///     <para xml:lang="zh-CN">支持 JSON 序列化的变更增量类型。</para>
        /// </typeparam>
        /// <param name="netService">
        ///     <para xml:lang="en">Client network service used to send the request to the host.</para>
        ///     <para xml:lang="zh-CN">用于向主机发送请求的客户端网络服务。</para>
        /// </param>
        /// <param name="topic">
        ///     <para xml:lang="en">Target configuration topic identifier.</para>
        ///     <para xml:lang="zh-CN">目标配置主题标识符。</para>
        /// </param>
        /// <param name="delta">
        ///     <para xml:lang="en">Change delta serialized and sent to the host.</para>
        ///     <para xml:lang="zh-CN">序列化并发送到主机的变更增量。</para>
        /// </param>
        /// <param name="reason">
        ///     <para xml:lang="en">Optional human-readable reason recorded with the change if approved.</para>
        ///     <para xml:lang="zh-CN">可选的变更原因说明；请求获批后将随变更事件一起记录。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the local transport accepted the request for sending; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         本地传输层接受该请求并提交发送时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryRequestClientChange<TDelta>(INetGameService? netService, string topic, TDelta delta,
            string reason = "")
        {
            EnsureHandlers();
            return RitsuLibSidecarTypedMessageRegistry.SendToHost(
                netService,
                RequestDescriptor,
                new(topic, Guid.NewGuid().ToString("N"), JsonSerializer.Serialize(delta), reason));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sends a client-side configuration-change request through <see cref="RunManager" />. A successful
        ///         result reports only local send acceptance, not host approval or state persistence.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="RunManager" /> 发送客户端配置变更请求。成功结果仅表示本地接受发送，不表示主机已批准或状态已持久化。
        ///     </para>
        /// </summary>
        /// <typeparam name="TDelta">
        ///     <para xml:lang="en">JSON-serializable change-delta type.</para>
        ///     <para xml:lang="zh-CN">支持 JSON 序列化的变更增量类型。</para>
        /// </typeparam>
        /// <param name="runManager">
        ///     <para xml:lang="en">Run manager providing the active client network service.</para>
        ///     <para xml:lang="zh-CN">提供当前活动客户端网络服务的单局管理器。</para>
        /// </param>
        /// <param name="topic">
        ///     <para xml:lang="en">Target configuration topic identifier.</para>
        ///     <para xml:lang="zh-CN">目标配置主题标识符。</para>
        /// </param>
        /// <param name="delta">
        ///     <para xml:lang="en">Change delta serialized and sent to the host.</para>
        ///     <para xml:lang="zh-CN">序列化并发送到主机的变更增量。</para>
        /// </param>
        /// <param name="reason">
        ///     <para xml:lang="en">Optional human-readable reason recorded with the change if approved.</para>
        ///     <para xml:lang="zh-CN">可选的变更原因说明；请求获批后将随变更事件一起记录。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the local transport accepted the request for sending; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         本地传输层接受该请求并提交发送时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryRequestClientChange<TDelta>(RunManager? runManager, string topic, TDelta delta,
            string reason = "")
        {
            EnsureHandlers();
            return RitsuLibSidecarTypedMessageRegistry.SendToHost(
                runManager,
                RequestDescriptor,
                new(topic, Guid.NewGuid().ToString("N"), JsonSerializer.Serialize(delta), reason));
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to deserialize and read the cached state and revision for a topic.</para>
        ///     <para xml:lang="zh-CN">尝试反序列化并读取主题的缓存状态和修订号。</para>
        /// </summary>
        /// <typeparam name="TState">
        ///     <para xml:lang="en">Target type to deserialize the stored JSON state into.</para>
        ///     <para xml:lang="zh-CN">用于反序列化已存储 JSON 状态的目标类型。</para>
        /// </typeparam>
        /// <param name="topic">
        ///     <para xml:lang="en">Configuration topic identifier to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的配置主题标识符。</para>
        /// </param>
        /// <param name="state">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the deserialized topic state; otherwise,
        ///         the default value of <typeparamref name="TState" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时包含反序列化后的主题状态；否则为
        ///         <typeparamref name="TState" /> 的默认值。
        ///     </para>
        /// </param>
        /// <param name="revision">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the topic's current revision number;
        ///         otherwise, <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时包含主题当前的修订号；否则为 <c>0</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="topic" /> has cached state; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果 <paramref name="topic" /> 存在缓存状态，则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGetTopicState<TState>(string topic, out TState? state, out long revision)
        {
            lock (Gate)
            {
                if (!Topics.TryGetValue(topic, out var t))
                {
                    state = default;
                    revision = 0;
                    return false;
                }

                state = JsonSerializer.Deserialize<TState>(t.StateJson);
                revision = t.Revision;
                return true;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Raises the local topic-change event and broadcasts the current host snapshot when the topic exists.
        ///         It does not return the broadcast outcome.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         主题存在时引发本地主题变更事件并广播当前主机快照；该方法不返回广播结果。
        ///     </para>
        /// </summary>
        /// <param name="netService">
        ///     <para xml:lang="en">Host network service used to broadcast the topic snapshot.</para>
        ///     <para xml:lang="zh-CN">用于广播主题快照的主机网络服务。</para>
        /// </param>
        /// <param name="topic">
        ///     <para xml:lang="en">Registered configuration topic identifier.</para>
        ///     <para xml:lang="zh-CN">已注册的配置主题标识符。</para>
        /// </param>
        /// <param name="changedBy">
        ///     <para xml:lang="en">Network ID of the peer attributed as the author of the change.</para>
        ///     <para xml:lang="zh-CN">记作此次变更发起者的对等端网络 ID。</para>
        /// </param>
        /// <param name="reason">
        ///     <para xml:lang="en">Reason reported in the local <see cref="TopicChanged" /> event.</para>
        ///     <para xml:lang="zh-CN">本地 <see cref="TopicChanged" /> 事件中报告的变更原因。</para>
        /// </param>
        public static void PublishHostState(INetGameService? netService, string topic, ulong changedBy, string reason)
        {
            TopicState state;
            lock (Gate)
            {
                if (!Topics.TryGetValue(topic, out state))
                    return;
            }

            TopicChanged?.Invoke(new(topic, state.Revision, changedBy, reason, state.StateJson));

            RitsuLibSidecarTypedMessageRegistry.Broadcast(
                netService,
                SnapshotDescriptor,
                new(topic, state.Revision, state.StateJson));
        }

        private static void EnsureHandlers()
        {
            if (_handlerSubscriptions != null)
                return;

            lock (HandlerGate)
            {
                if (_handlerSubscriptions != null)
                    return;

                IDisposable? request = null;
                IDisposable? snapshot = null;
                IDisposable? decision = null;
                try
                {
                    request = RitsuLibSidecarTypedMessageRegistry.Subscribe(RequestDescriptor, OnRequestMessage);
                    snapshot = RitsuLibSidecarTypedMessageRegistry.Subscribe(SnapshotDescriptor, OnSnapshotMessage);
                    decision = RitsuLibSidecarTypedMessageRegistry.Subscribe(DecisionDescriptor, OnDecisionMessage);
                    _handlerSubscriptions = new HandlerSubscriptionGroup(request, snapshot, decision);
                }
                catch
                {
                    decision?.Dispose();
                    snapshot?.Dispose();
                    request?.Dispose();
                    throw;
                }
            }
        }

        private static void OnRequestMessage(RitsuLibSidecarTypedDispatchContext<ConfigChangeRequestMessage> ctx)
        {
            var rm = RunManager.Instance;
            var netService = rm?.NetService;
            if (netService is not NetHostGameService)
                return;

            bool approved;
            string reason;
            long revision;
            string stateJson;
            lock (Gate)
            {
                if (!Topics.TryGetValue(ctx.Message.Topic, out var topic))
                {
                    approved = false;
                    reason = "topic_not_found";
                    revision = 0;
                    stateJson = string.Empty;
                }
                else if (!topic.CanClientRequest(ctx.SenderNetId, ctx.Message.DeltaJson))
                {
                    approved = false;
                    reason = "client_request_rejected";
                    revision = topic.Revision;
                    stateJson = topic.StateJson;
                }
                else
                {
                    var applied = topic.ApplyDelta(topic.StateJson, ctx.Message.DeltaJson);
                    approved = applied.Succeeded;
                    reason = approved
                        ? string.IsNullOrWhiteSpace(ctx.Message.Reason) ? "applied" : ctx.Message.Reason
                        : "apply_delta_failed";
                    revision = approved ? topic.Revision + 1 : topic.Revision;
                    stateJson = approved ? applied.StateJson : topic.StateJson;
                    if (approved)
                        Topics[ctx.Message.Topic] = topic with { Revision = revision, StateJson = stateJson };
                }
            }

            RitsuLibSidecarTypedMessageRegistry.SendToPeer(
                netService,
                ctx.SenderNetId,
                DecisionDescriptor,
                new(
                    ctx.Message.Topic,
                    ctx.Message.RequestId,
                    approved,
                    reason,
                    revision,
                    stateJson));
            if (!approved)
                return;

            PublishHostState(netService, ctx.Message.Topic, ctx.SenderNetId, reason);
        }

        private static void OnSnapshotMessage(RitsuLibSidecarTypedDispatchContext<ConfigStateSnapshotMessage> ctx)
        {
            lock (Gate)
            {
                if (Topics.TryGetValue(ctx.Message.Topic, out var current) && current.Revision > ctx.Message.Revision)
                    return;

                Topics[ctx.Message.Topic] = new(
                    ctx.Message.Revision,
                    ctx.Message.StateJson,
                    (_, _) => false,
                    (state, _) => new(true, state));
            }

            TopicChanged?.Invoke(
                new(
                    ctx.Message.Topic,
                    ctx.Message.Revision,
                    ctx.SenderNetId,
                    "snapshot",
                    ctx.Message.StateJson));
        }

        private static void OnDecisionMessage(RitsuLibSidecarTypedDispatchContext<ConfigChangeDecisionMessage> ctx)
        {
            if (!ctx.Message.Approved)
            {
                RitsuLibSidecarRepeatedWarningLog.Warn(
                    $"config-rejected:topic={ctx.Message.Topic}:reason={ctx.Message.Reason}",
                    $"[Sidecar] Config change rejected topic={ctx.Message.Topic}, request={ctx.Message.RequestId}, reason={ctx.Message.Reason}");
                return;
            }

            lock (Gate)
            {
                Topics[ctx.Message.Topic] = new(
                    ctx.Message.Revision,
                    ctx.Message.StateJson,
                    (_, _) => false,
                    (state, _) => new(true, state));
            }

            TopicChanged?.Invoke(
                new(
                    ctx.Message.Topic,
                    ctx.Message.Revision,
                    ctx.SenderNetId,
                    ctx.Message.Reason,
                    ctx.Message.StateJson));
        }

        private static bool TryDeserialize<T>(string json, out T value)
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<T>(json);
                if (parsed is null)
                {
                    value = default!;
                    return false;
                }

                value = parsed;
                return true;
            }
            catch
            {
                value = default!;
                return false;
            }
        }

        private readonly record struct TopicState(
            long Revision,
            string StateJson,
            Func<ulong, string, bool> CanClientRequest,
            Func<string, string, DeltaApplyResult> ApplyDelta);

        private readonly record struct DeltaApplyResult(bool Succeeded, string StateJson);

        private sealed class HandlerSubscriptionGroup(
            IDisposable request,
            IDisposable snapshot,
            IDisposable decision) : IDisposable
        {
            public void Dispose()
            {
                decision.Dispose();
                snapshot.Dispose();
                request.Dispose();
            }
        }
    }
}
