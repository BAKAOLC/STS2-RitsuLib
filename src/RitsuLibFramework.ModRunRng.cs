using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.RunRngs;
using StsRng = MegaCrit.Sts2.Core.Random.Rng;

namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        /// <summary>
        ///     <para xml:lang="en">Gets a persistent, independent per-run RNG stream for a mod.</para>
        ///     <para xml:lang="zh-CN">获取模组独立且可持久化的单局 RNG 流。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">Active run state that owns the stream.</para>
        ///     <para xml:lang="zh-CN">拥有该随机数流的当前本局状态。</para>
        /// </param>
        /// <param name="modId">
        ///     <para xml:lang="en">Identifier of the mod owning the stream.</para>
        ///     <para xml:lang="zh-CN">拥有该流的模组标识符。</para>
        /// </param>
        /// <param name="streamId">
        ///     <para xml:lang="en">Mod-local stream identifier distinguishing independent RNG sequences.</para>
        ///     <para xml:lang="zh-CN">用于区分独立随机数序列的模组内流标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <see cref="MegaCrit.Sts2.Core.Random.Rng" /> stream scoped to
        ///         <paramref name="runState" />, <paramref name="modId" />, and <paramref name="streamId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         限定于 <paramref name="runState" />、<paramref name="modId" /> 与 <paramref name="streamId" /> 的确定性
        ///         <see cref="MegaCrit.Sts2.Core.Random.Rng" /> 流。
        ///     </para>
        /// </returns>
        public static StsRng GetModRunRng(RunState runState, string modId, string streamId)
        {
            return ModRunRngRegistry.Get(runState, modId, streamId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets a mod's persistent, independent per-run RNG stream using <paramref name="player" />'s run.
        ///     </para>
        ///     <para xml:lang="zh-CN">根据 <paramref name="player" /> 所属的单局游戏，获取模组独立且可持久化的单局 RNG 流。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">Player belonging to the target run.</para>
        ///     <para xml:lang="zh-CN">属于目标单局游戏的玩家。</para>
        /// </param>
        /// <param name="modId">
        ///     <para xml:lang="en">Identifier of the mod owning the stream.</para>
        ///     <para xml:lang="zh-CN">拥有该流的模组标识符。</para>
        /// </param>
        /// <param name="streamId">
        ///     <para xml:lang="en">Mod-local stream identifier distinguishing independent RNG sequences.</para>
        ///     <para xml:lang="zh-CN">用于区分独立随机数序列的模组内流标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <see cref="MegaCrit.Sts2.Core.Random.Rng" /> stream scoped to the player's run,
        ///         <paramref name="modId" />, and <paramref name="streamId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         限定于该玩家所属单局、<paramref name="modId" /> 与 <paramref name="streamId" /> 的确定性
        ///         <see cref="MegaCrit.Sts2.Core.Random.Rng" /> 流。
        ///     </para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when <paramref name="player" /> does not belong to a concrete <see cref="RunState" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="player" /> 不属于具体的 <see cref="RunState" /> 时抛出。</para>
        /// </exception>
        public static StsRng GetModRunRng(Player player, string modId, string streamId)
        {
            ArgumentNullException.ThrowIfNull(player);
            return player.RunState is not RunState runState
                ? throw new InvalidOperationException("Player does not belong to a concrete RunState.")
                : GetModRunRng(runState, modId, streamId);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a persistent, independent per-player RNG stream for a mod within the player's run.</para>
        ///     <para xml:lang="zh-CN">在玩家所属单局内，获取模组独立且可持久化的逐玩家 RNG 流。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">Player whose run and network identity scope the stream.</para>
        ///     <para xml:lang="zh-CN">限定该流所属单局与网络身份的玩家。</para>
        /// </param>
        /// <param name="modId">
        ///     <para xml:lang="en">Identifier of the mod owning the stream.</para>
        ///     <para xml:lang="zh-CN">拥有该流的模组标识符。</para>
        /// </param>
        /// <param name="streamId">
        ///     <para xml:lang="en">Mod-local stream identifier distinguishing independent RNG sequences.</para>
        ///     <para xml:lang="zh-CN">用于区分独立随机数序列的模组内流标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <see cref="MegaCrit.Sts2.Core.Random.Rng" /> stream scoped to
        ///         <paramref name="player" />, <paramref name="modId" />, and <paramref name="streamId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         限定于 <paramref name="player" />、<paramref name="modId" /> 与 <paramref name="streamId" /> 的确定性
        ///         <see cref="MegaCrit.Sts2.Core.Random.Rng" /> 流。
        ///     </para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when <paramref name="player" /> does not belong to a concrete <see cref="RunState" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="player" /> 不属于具体的 <see cref="RunState" /> 时抛出。</para>
        /// </exception>
        public static StsRng GetModPlayerRng(Player player, string modId, string streamId)
        {
            return ModRunRngRegistry.Get(player, modId, streamId);
        }
    }
}
