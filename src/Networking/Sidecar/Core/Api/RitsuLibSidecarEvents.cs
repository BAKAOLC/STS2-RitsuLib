namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">Event-subscription API for other mods that prefer stable subscribe and unsubscribe methods.</para>
    ///     <para xml:lang="zh-CN">为其他模组提供稳定订阅与取消订阅方法的事件 API。</para>
    /// </summary>
    public static class RitsuLibSidecarEvents
    {
        /// <summary>
        ///     <para xml:lang="en">Subscribes to session-bound events.</para>
        ///     <para xml:lang="zh-CN">订阅会话绑定事件。</para>
        /// </summary>
        /// <param name="handler">
        ///     <para xml:lang="en">Callback invoked when a sidecar session binds.</para>
        ///     <para xml:lang="zh-CN">Sidecar 会话绑定时调用的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Subscription handle whose disposal unsubscribes <paramref name="handler" />.</para>
        ///     <para xml:lang="zh-CN">释放时可取消订阅 <paramref name="handler" /> 的句柄。</para>
        /// </returns>
        public static IDisposable OnSessionBound(Action<SidecarSessionBoundEvent> handler)
        {
            RitsuLibSidecarSessionManager.SessionBound += handler;
            return new Subscription(() => RitsuLibSidecarSessionManager.SessionBound -= handler);
        }

        /// <summary>
        ///     <para xml:lang="en">Subscribes to session-unbound events.</para>
        ///     <para xml:lang="zh-CN">订阅会话解绑事件。</para>
        /// </summary>
        /// <param name="handler">
        ///     <para xml:lang="en">Callback invoked when a sidecar session unbinds.</para>
        ///     <para xml:lang="zh-CN">Sidecar 会话解绑时调用的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Subscription handle whose disposal unsubscribes <paramref name="handler" />.</para>
        ///     <para xml:lang="zh-CN">释放时可取消订阅 <paramref name="handler" /> 的句柄。</para>
        /// </returns>
        public static IDisposable OnSessionUnbound(Action<SidecarSessionUnboundEvent> handler)
        {
            RitsuLibSidecarSessionManager.SessionUnbound += handler;
            return new Subscription(() => RitsuLibSidecarSessionManager.SessionUnbound -= handler);
        }

        /// <summary>
        ///     <para xml:lang="en">Subscribes to peer reachability transition events.</para>
        ///     <para xml:lang="zh-CN">订阅对等端可达性变化事件。</para>
        /// </summary>
        /// <param name="handler">
        ///     <para xml:lang="en">Callback invoked when a peer's reachability changes.</para>
        ///     <para xml:lang="zh-CN">对等端可达性状态变化时调用的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Subscription handle whose disposal unsubscribes <paramref name="handler" />.</para>
        ///     <para xml:lang="zh-CN">释放时可取消订阅 <paramref name="handler" /> 的句柄。</para>
        /// </returns>
        public static IDisposable OnPeerReachabilityChanged(Action<SidecarPeerReachabilityChangedEvent> handler)
        {
            RitsuLibSidecarSessionManager.PeerReachabilityChanged += handler;
            return new Subscription(() => RitsuLibSidecarSessionManager.PeerReachabilityChanged -= handler);
        }

        /// <summary>
        ///     <para xml:lang="en">Subscribes to handshake-completed events.</para>
        ///     <para xml:lang="zh-CN">订阅握手完成事件。</para>
        /// </summary>
        /// <param name="handler">
        ///     <para xml:lang="en">Callback invoked when a peer completes the sidecar handshake.</para>
        ///     <para xml:lang="zh-CN">对等端完成 Sidecar 握手时调用的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Subscription handle whose disposal unsubscribes <paramref name="handler" />.</para>
        ///     <para xml:lang="zh-CN">释放时可取消订阅 <paramref name="handler" /> 的句柄。</para>
        /// </returns>
        public static IDisposable OnHandshakeCompleted(Action<SidecarHandshakeCompletedEvent> handler)
        {
            RitsuLibSidecarSessionManager.HandshakeCompleted += handler;
            return new Subscription(() => RitsuLibSidecarSessionManager.HandshakeCompleted -= handler);
        }

        /// <summary>
        ///     <para xml:lang="en">Subscribes to typed-message receive events.</para>
        ///     <para xml:lang="zh-CN">订阅类型化消息接收事件。</para>
        /// </summary>
        /// <param name="handler">
        ///     <para xml:lang="en">Callback invoked when a registered typed sidecar message is received.</para>
        ///     <para xml:lang="zh-CN">接收到已注册类型化 Sidecar 消息时调用的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Subscription handle whose disposal unsubscribes <paramref name="handler" />.</para>
        ///     <para xml:lang="zh-CN">释放时可取消订阅 <paramref name="handler" /> 的句柄。</para>
        /// </returns>
        public static IDisposable OnTypedMessageReceived(Action<SidecarTypedMessageReceivedEvent> handler)
        {
            RitsuLibSidecarTypedMessageRegistry.TypedMessageReceived += handler;
            return new Subscription(() => RitsuLibSidecarTypedMessageRegistry.TypedMessageReceived -= handler);
        }

        /// <summary>
        ///     <para xml:lang="en">Subscribes to config topic-change events.</para>
        ///     <para xml:lang="zh-CN">订阅配置主题变更事件。</para>
        /// </summary>
        /// <param name="handler">
        ///     <para xml:lang="en">Callback invoked when a synchronized config topic changes.</para>
        ///     <para xml:lang="zh-CN">同步配置主题发生变更时调用的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Subscription handle whose disposal unsubscribes <paramref name="handler" />.</para>
        ///     <para xml:lang="zh-CN">释放时可取消订阅 <paramref name="handler" /> 的句柄。</para>
        /// </returns>
        public static IDisposable OnConfigTopicChanged(Action<SidecarConfigTopicChangedEvent> handler)
        {
            RitsuLibSidecarConfigSyncService.TopicChanged += handler;
            return new Subscription(() => RitsuLibSidecarConfigSyncService.TopicChanged -= handler);
        }

        /// <summary>
        ///     <para xml:lang="en">Subscribes to required-capability validation completion events.</para>
        ///     <para xml:lang="zh-CN">订阅所需能力验证完成事件。</para>
        /// </summary>
        /// <param name="handler">
        ///     <para xml:lang="en">Callback invoked after required-capability validation completes.</para>
        ///     <para xml:lang="zh-CN">所需能力验证完成时调用的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Subscription handle whose disposal unsubscribes <paramref name="handler" />.</para>
        ///     <para xml:lang="zh-CN">释放时可取消订阅 <paramref name="handler" /> 的句柄。</para>
        /// </returns>
        public static IDisposable OnRequiredCapabilityCheck(
            Action<SidecarRequiredCapabilityCheckCompletedEvent> handler)
        {
            RitsuLibSidecarRequiredCapabilities.CheckCompleted += handler;
            return new Subscription(() => RitsuLibSidecarRequiredCapabilities.CheckCompleted -= handler);
        }

        private sealed class Subscription(Action dispose) : IDisposable
        {
            private int _disposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                    return;
                dispose();
            }
        }
    }
}
