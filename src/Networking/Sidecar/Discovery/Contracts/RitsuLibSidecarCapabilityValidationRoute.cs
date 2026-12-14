using MegaCrit.Sts2.Core.Multiplayer.Game;

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Represents a validation route used to determine whether peers are reachable through the Sidecar protocol.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         表示用于判断能否通过 Sidecar 协议连接对等端的验证路由。
    ///     </para>
    /// </summary>
    public interface IRitsuLibSidecarCapabilityValidationRoute
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         The diagnostic name identifying this validation route.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于诊断输出的路由名称。
        ///     </para>
        /// </summary>
        string Name { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         The evaluation priority of this route; routes with lower values run earlier.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         该路由的执行顺序；数值越小，执行越早。
        ///     </para>
        /// </summary>
        int Order { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether this route can operate with the specified network service.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判断该路由是否可与指定网络服务协同工作。
        ///     </para>
        /// </summary>
        /// <param name="netService">
        ///     <para xml:lang="en">The active network game service to check.</para>
        ///     <para xml:lang="zh-CN">要检查的当前联机网络服务。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when this route can use <paramref name="netService" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当该路由可使用 <paramref name="netService" /> 时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        bool IsAvailable(INetGameService netService);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Publishes local out-of-band evidence when required by the route.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在该路由需要时发布本地带外证据。
        ///     </para>
        /// </summary>
        /// <param name="netService">
        ///     <para xml:lang="en">The active network game service through which evidence is published.</para>
        ///     <para xml:lang="zh-CN">用于发布带外证据的当前联机网络服务。</para>
        /// </param>
        void PublishLocalEvidence(INetGameService netService);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves the reachability of a peer, or returns <see langword="null" /> when the route cannot decide.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判断对等端是否可达；当该路由无法作出判断时返回 <see langword="null" />。
        ///     </para>
        /// </summary>
        /// <param name="netService">
        ///     <para xml:lang="en">The active network game service used for resolution.</para>
        ///     <para xml:lang="zh-CN">用于判定可达性的当前联机网络服务。</para>
        /// </param>
        /// <param name="peerNetId">
        ///     <para xml:lang="en">The network identifier of the peer to evaluate.</para>
        ///     <para xml:lang="zh-CN">要评估可达性的对等端网络标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resolved <see cref="RitsuLibSidecarPeerReachability" />, or <see langword="null" /> when this route
        ///         cannot determine reachability.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判定得到的 <see cref="RitsuLibSidecarPeerReachability" />；当该路由无法判断时返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        RitsuLibSidecarPeerReachability? TryResolve(INetGameService netService, ulong peerNetId);
    }
}
