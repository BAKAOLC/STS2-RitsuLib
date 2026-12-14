using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Models.Capabilities;

namespace STS2RitsuLib.Combat.HandSize
{
    /// <summary>
    ///     <para xml:lang="en">Calculates effective maximum hand sizes.</para>
    ///     <para xml:lang="zh-CN">计算实际手牌上限。</para>
    /// </summary>
    public static class MaxHandSizeCalculator
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Calculates the effective maximum hand size for <paramref name="player" />. Starts from the game's
        ///         current base hand limit (including patches on <see cref="CardPile.MaxCardsInHand" /> when
        ///         available), uses BaseLib's calculator when available, then applies RitsuLib hook-listener modifiers
        ///         once.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         计算 <paramref name="player" /> 的实际手牌上限。以游戏当前基础手牌上限（在可用时包含对
        ///         <see cref="CardPile.MaxCardsInHand" /> 的补丁结果）为起点，BaseLib 可用时以其计算结果为中间值，
        ///         再应用一次 RitsuLib 钩子监听器修正。
        ///     </para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose maximum hand size is calculated.</para>
        ///     <para xml:lang="zh-CN">要计算手牌上限的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The effective non-negative maximum hand size for <paramref name="player" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="player" /> 的实际非负手牌上限。</para>
        /// </returns>
        public static int Calculate(Player player)
        {
            return Calculate(player, GetDefaultBaseMaxHandSize());
        }

        internal static int Calculate(Player player, int baseLimit)
        {
            ArgumentNullException.ThrowIfNull(player);
            return BaseLibMaxHandSizeBridge.TryGetMaxHandSizeFromBaseLib(player, baseLimit, out var amount)
                ? ApplyHookListenerModifiers(player, amount)
                : ApplyHookListenerModifiers(player, baseLimit);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies active combat <see cref="IMaxHandSizeModifier" /> listeners to an existing base hand size
        ///         and clamps the result to zero or greater.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在现有基础手牌上限上应用当前战斗中的 <see cref="IMaxHandSizeModifier" /> 监听器修正，并将结果限制为不小于零。
        ///     </para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose active combat modifiers are evaluated.</para>
        ///     <para xml:lang="zh-CN">要评估当前战斗修正器的玩家。</para>
        /// </param>
        /// <param name="currentMaxHandSize">
        ///     <para xml:lang="en">The starting maximum hand size before RitsuLib modifiers run.</para>
        ///     <para xml:lang="zh-CN">运行 RitsuLib 修正器前的起始手牌上限。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified maximum hand size, clamped to at least <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">修正后的手牌上限，且不小于 <c>0</c>。</para>
        /// </returns>
        public static int ApplyHookListenerModifiers(Player player, int currentMaxHandSize)
        {
            ArgumentNullException.ThrowIfNull(player);

            if (player.Creature?.CombatState is not { } combatState)
                return Math.Max(0, currentMaxHandSize);

            IMaxHandSizeModifier? singleModifier = null;
            List<IMaxHandSizeModifier>? modifiers = null;
            foreach (var entry in ModelHookListenerDispatcher.FromCombat<IMaxHandSizeModifier>(combatState))
            {
                if (singleModifier == null)
                {
                    singleModifier = entry.Listener;
                    continue;
                }

                modifiers ??= [singleModifier];
                modifiers.Add(entry.Listener);
            }

            if (singleModifier == null)
                return Math.Max(0, currentMaxHandSize);

            var amount = currentMaxHandSize;
            if (modifiers == null)
            {
                amount = singleModifier.ModifyMaxHandSize(player, amount);
                amount = singleModifier.ModifyMaxHandSizeLate(player, amount);
                return Math.Max(0, amount);
            }

            // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
            foreach (var modifier in modifiers)
                amount = modifier.ModifyMaxHandSize(player, amount);

            // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
            foreach (var modifier in modifiers)
                amount = modifier.ModifyMaxHandSizeLate(player, amount);

            return Math.Max(0, amount);
        }

        internal static int CalculateFromCardOwner(CardModel? card)
        {
            return CalculateFromCardOwner(card, GetDefaultBaseMaxHandSize());
        }

        internal static int CalculateFromCardOwner(CardModel? card, int baseLimit)
        {
            return card?.Owner is { } player ? Calculate(player, baseLimit) : Math.Max(0, baseLimit);
        }

        private static int GetDefaultBaseMaxHandSize()
        {
            return CardPile.MaxCardsInHand;
        }
    }
}
