using MegaCrit.Sts2.Core.Entities.Players;

namespace STS2RitsuLib.Combat.HandSize
{
    /// <summary>
    ///     <para xml:lang="en">Defines extensible modifiers for calculating a player's maximum hand size.</para>
    ///     <para xml:lang="zh-CN">定义用于计算玩家手牌上限的可扩展修正器。</para>
    /// </summary>
    public interface IMaxHandSizeModifier
    {
        /// <summary>
        ///     <para xml:lang="en">Modifies the maximum hand size during the early pass.</para>
        ///     <para xml:lang="zh-CN">在早期计算阶段修正手牌上限。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose maximum hand size is being calculated.</para>
        ///     <para xml:lang="zh-CN">正在计算手牌上限的玩家。</para>
        /// </param>
        /// <param name="currentMaxHandSize">
        ///     <para xml:lang="en">The running maximum hand size entering this modifier.</para>
        ///     <para xml:lang="zh-CN">传入此修正器时的当前手牌上限。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The adjusted maximum hand size to pass to subsequent modifiers.</para>
        ///     <para xml:lang="zh-CN">调整后的手牌上限，将传递给后续修正器。</para>
        /// </returns>
        int ModifyMaxHandSize(Player player, int currentMaxHandSize)
        {
            return currentMaxHandSize;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Modifies the maximum hand size during the late pass, after all early modifiers have run.
        ///     </para>
        ///     <para xml:lang="zh-CN">在所有早期修正器运行完毕后的后期计算阶段修正手牌上限。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose maximum hand size is being calculated.</para>
        ///     <para xml:lang="zh-CN">正在计算手牌上限的玩家。</para>
        /// </param>
        /// <param name="currentMaxHandSize">
        ///     <para xml:lang="en">The running maximum hand size entering this late modifier.</para>
        ///     <para xml:lang="zh-CN">传入此后期修正器时的当前手牌上限。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The adjusted maximum hand size.</para>
        ///     <para xml:lang="zh-CN">调整后的手牌上限。</para>
        /// </returns>
        int ModifyMaxHandSizeLate(Player player, int currentMaxHandSize)
        {
            return currentMaxHandSize;
        }
    }
}
