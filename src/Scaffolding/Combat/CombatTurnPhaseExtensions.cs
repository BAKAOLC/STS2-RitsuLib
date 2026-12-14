using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Combat
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides compatibility extensions for querying the current player turn phase.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供用于查询当前玩家回合阶段的兼容扩展方法。
    ///     </para>
    /// </summary>
    public static class CombatTurnPhaseExtensions
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether the owner of <paramref name="model" /> is currently in the
        ///         <see cref="PlayerTurnPhase.Play" /> phase.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="model" /> 的拥有者当前是否处于
        ///         <see cref="PlayerTurnPhase.Play" /> 阶段。
        ///     </para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Card model whose owning player's combat turn phase is checked.</para>
        ///     <para xml:lang="zh-CN">要检查所属玩家战斗回合阶段的卡牌模型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the card's owner is currently in <see cref="PlayerTurnPhase.Play" />;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">若该卡牌拥有者当前处于 <see cref="PlayerTurnPhase.Play" /> 阶段则返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool IsOwnerPlayPhase(this CardModel model)
        {
            ArgumentNullException.ThrowIfNull(model);

            return model.Owner?.PlayerCombatState?.Phase == PlayerTurnPhase.Play;
        }
    }
}
