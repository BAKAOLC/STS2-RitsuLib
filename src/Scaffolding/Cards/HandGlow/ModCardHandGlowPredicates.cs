using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Cards.HandGlow
{
    /// <summary>
    ///     <para xml:lang="en">Provides reusable hand-glow conditions derived from vanilla card behavior.</para>
    ///     <para xml:lang="zh-CN">提供依据原版卡牌行为实现的可复用手牌发光条件。</para>
    /// </summary>
    public static class ModCardHandGlowPredicates
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Checks whether the card owner's companion Osty is absent from combat or dead, matching vanilla Osty
        ///         attack cards.
        ///     </para>
        ///     <para xml:lang="zh-CN">检查卡牌拥有者的伙伴奥斯提是否不在战斗中或已阵亡，与原版奥斯提攻击牌一致。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card to evaluate.</para>
        ///     <para xml:lang="zh-CN">要评估的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="card" /> has an owner whose Osty is missing or dead;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果 <paramref name="card" /> 的拥有者存在且其奥斯提不在战斗中或已阵亡，则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool OwnerCompanionOstyMissing(CardModel card)
        {
            return card.Owner?.IsOstyMissing == true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Checks whether the card's owner exhausted any card during the current turn, matching
        ///         <see cref="MegaCrit.Sts2.Core.Models.Cards.EvilEye" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         检查卡牌拥有者本回合是否消耗过任意卡牌，与
        ///         <see cref="MegaCrit.Sts2.Core.Models.Cards.EvilEye" /> 一致。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card to evaluate.</para>
        ///     <para xml:lang="zh-CN">要评估的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the card's owner exhausted at least one card this turn in active combat;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果卡牌拥有者在当前战斗的本回合内至少消耗过一张卡牌，则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool AnyOfOwnersCardsExhaustedThisTurn(CardModel card)
        {
            var owner = card.Owner;
            var combat = card.CombatState;
            var history = CombatManager.Instance?.History;
            if (owner is null || combat is null || history is null)
                return false;

            return history.Entries.OfType<CardExhaustedEntry>()
                .Any(e => e.HappenedThisTurn(combat) && e.Actor == owner.Creature);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Checks whether this card has not yet finished being played during the current turn, matching the
        ///         gold-glow condition of <see cref="MegaCrit.Sts2.Core.Models.Cards.Fetch" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         检查此卡牌本回合是否尚未完成一次打出，与
        ///         <see cref="MegaCrit.Sts2.Core.Models.Cards.Fetch" /> 的金色发光条件一致。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card to evaluate.</para>
        ///     <para xml:lang="zh-CN">要评估的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the card is in active combat with available combat history and has not
        ///         finished a play this turn; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果卡牌处于战斗中、战斗历史可用且本回合尚未完成一次打出，则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ThisCardNotFinishedPlayThisTurn(CardModel card)
        {
            var combat = card.CombatState;
            var history = CombatManager.Instance?.History;
            if (combat is null || history is null)
                return false;

            return !history.CardPlaysFinished.Any(e =>
                e.CardPlay.Card == card && e.HappenedThisTurn(combat));
        }
    }
}
