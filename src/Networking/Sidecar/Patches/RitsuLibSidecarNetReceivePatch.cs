using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Networking.Sidecar.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Inspects and dispatches inbound sidecar and coalesced packets before vanilla network deserialization.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在原版网络反序列化前检查并分发收到的 sidecar 数据包和合并数据包。
    ///     </para>
    /// </summary>
    internal sealed class RitsuLibSidecarNetReceivePatch : IPatchMethod
    {
        private static int _loggedHaltedSuppress;

        public static string PatchId => "ritsulib_sidecar_net_receive";
        public static bool IsCritical => true;
        public static string Description => "Demux RitsuLib inbound packets before vanilla NetMessageBus";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(
                    typeof(NetHostGameService),
                    nameof(NetHostGameService.OnPacketReceived),
                    [typeof(ulong), typeof(byte[]), typeof(NetTransferMode), typeof(int)]),
                new(
                    typeof(NetClientGameService),
                    nameof(NetClientGameService.OnPacketReceived),
                    [typeof(ulong), typeof(byte[]), typeof(NetTransferMode), typeof(int)]),
            ];
        }

        public static bool Prefix(
            INetGameService __instance,
            ulong senderId,
            byte[] packetBytes,
            NetTransferMode mode,
            int channel)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                if (!RitsuLibSidecarWire.MatchesMagic(packetBytes))
                    return true;

                if (Interlocked.Exchange(ref _loggedHaltedSuppress, 1) == 0)
                    RitsuLibFramework.Logger.Warn(
                        "[Sidecar] Suppressed inbound RitsuLib sidecar packet because framework execution is halted.");
                return false;
            }

            var isHostIngest = __instance is NetHostGameService;
            RitsuLibSidecarNativeTrailerEvidence.ObserveInbound(senderId, packetBytes);
            RitsuLibSidecarConnectionExchange.TrySendClientHelloIfReachable(__instance);
            return !RitsuLibSidecarReceivePipeline.ShouldSuppressVanillaDeserialize(
                __instance,
                senderId,
                packetBytes,
                mode,
                channel,
                isHostIngest);
        }
    }
}
