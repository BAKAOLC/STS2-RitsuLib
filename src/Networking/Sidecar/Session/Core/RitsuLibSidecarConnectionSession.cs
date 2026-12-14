namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Stores the last feature flags reported by each peer through a sidecar handshake.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         存储各对等端通过 sidecar 握手报告的最新功能标志。
    ///     </para>
    /// </summary>
    public static class RitsuLibSidecarConnectionSession
    {
        private static readonly Lock Gate = new();

        private static readonly Dictionary<ulong, RitsuLibSidecarPeerFeatures> PeerToFeatures = [];

        /// <summary>
        ///     <para xml:lang="en">
        ///         Records the feature flags reported by <paramref name="remoteNetId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         记录 <paramref name="remoteNetId" /> 报告的功能标志。
        ///     </para>
        /// </summary>
        /// <param name="remoteNetId">
        ///     <para xml:lang="en">Network ID of the remote peer.</para>
        ///     <para xml:lang="zh-CN">远程对等端的网络 ID。</para>
        /// </param>
        /// <param name="features">
        ///     <para xml:lang="en">Negotiated feature flags reported by the peer.</para>
        ///     <para xml:lang="zh-CN">该对等端报告的协商功能标志。</para>
        /// </param>
        public static void SetPeerFeatures(ulong remoteNetId, RitsuLibSidecarPeerFeatures features)
        {
            lock (Gate)
            {
                PeerToFeatures[remoteNetId] = features;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to get the last feature flags recorded for <paramref name="remoteNetId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试获取为 <paramref name="remoteNetId" /> 记录的最新功能标志。
        ///     </para>
        /// </summary>
        /// <param name="remoteNetId">
        ///     <para xml:lang="en">Network ID of the remote peer to query.</para>
        ///     <para xml:lang="zh-CN">要查询的远程对等端网络 ID。</para>
        /// </param>
        /// <param name="features">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the peer's recorded feature flags;
        ///         otherwise, the default value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时包含已记录的对等端功能标志；否则为默认值。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if feature flags have been recorded for <paramref name="remoteNetId" />;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果已为 <paramref name="remoteNetId" /> 记录功能标志，则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGetPeerFeatures(ulong remoteNetId, out RitsuLibSidecarPeerFeatures features)
        {
            lock (Gate)
            {
                return PeerToFeatures.TryGetValue(remoteNetId, out features);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes all cached peer feature flags.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         移除所有缓存的对等端功能标志。
        ///     </para>
        /// </summary>
        public static void Clear()
        {
            lock (Gate)
            {
                PeerToFeatures.Clear();
            }
        }
    }
}
