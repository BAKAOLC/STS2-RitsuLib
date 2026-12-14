using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Provides data for secondary-resource combat UI visibility.</para>
    ///     <para xml:lang="zh-CN">提供判断次级资源战斗界面可见性时使用的数据。</para>
    /// </summary>
    /// <param name="Player">
    ///     <para xml:lang="en">The player whose combat UI visibility is being evaluated.</para>
    ///     <para xml:lang="zh-CN">正在评估战斗界面可见性的玩家。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition being evaluated.</para>
    ///     <para xml:lang="zh-CN">正在评估的已注册次级资源定义。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">The player's current amount of the secondary resource.</para>
    ///     <para xml:lang="zh-CN">玩家当前持有的次级资源数量。</para>
    /// </param>
    /// <param name="MaxAmount">
    ///     <para xml:lang="en">
    ///         The player's effective maximum amount, or <see langword="null" /> if the resource has no maximum.
    ///     </para>
    ///     <para xml:lang="zh-CN">玩家当前生效的最大资源数量；若该资源无上限则为 <see langword="null" />。</para>
    /// </param>
    public readonly record struct SecondaryResourceCombatVisibilityContext(
        Player Player,
        SecondaryResourceDefinition Definition,
        int Amount,
        int? MaxAmount);

    /// <summary>
    ///     <para xml:lang="en">Provides data for secondary-resource card UI visibility.</para>
    ///     <para xml:lang="zh-CN">提供判断次级资源卡牌界面可见性时使用的数据。</para>
    /// </summary>
    /// <param name="Card">
    ///     <para xml:lang="en">The card whose secondary-resource UI visibility is being evaluated.</para>
    ///     <para xml:lang="zh-CN">正在评估次级资源界面可见性的卡牌。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition being evaluated.</para>
    ///     <para xml:lang="zh-CN">正在评估的已注册次级资源定义。</para>
    /// </param>
    /// <param name="PaymentLine">
    ///     <para xml:lang="en">
    ///         The first planned payment line for <paramref name="Definition" /> on <paramref name="Card" />, or
    ///         <see langword="null" /> when no line applies.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <paramref name="Card" /> 上对应 <paramref name="Definition" /> 的首条规划支付条目；无匹配条目时为
    ///         <see langword="null" />。
    ///     </para>
    /// </param>
    public readonly record struct SecondaryResourceCardVisibilityContext(
        CardModel Card,
        SecondaryResourceDefinition Definition,
        SecondaryResourcePaymentLine? PaymentLine);

    /// <summary>
    ///     <para xml:lang="en">Determines whether a secondary resource should be visible in the combat UI.</para>
    ///     <para xml:lang="zh-CN">判断次级资源是否应显示在战斗界面中。</para>
    /// </summary>
    /// <param name="context">
    ///     <para xml:lang="en">The visibility evaluation context for the player and resource.</para>
    ///     <para xml:lang="zh-CN">针对该玩家与资源的可见性评估上下文。</para>
    /// </param>
    /// <returns>
    ///     <para xml:lang="en">
    ///         <see langword="true" /> if the resource should be displayed in combat UI; otherwise,
    ///         <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         若该资源应显示在战斗界面中，则返回 <see langword="true" />；否则返回 <see langword="false" />。
    ///     </para>
    /// </returns>
    public delegate bool SecondaryResourceCombatUiVisibilityPredicate(
        SecondaryResourceCombatVisibilityContext context);

    /// <summary>
    ///     <para xml:lang="en">Resolves secondary-resource visibility in combat and card UI.</para>
    ///     <para xml:lang="zh-CN">解析次级资源在战斗界面和卡牌界面中的可见性。</para>
    /// </summary>
    public static class SecondaryResourceVisibility
    {
        private static readonly Lock PredicateFailureSync = new();
        private static readonly HashSet<SecondaryResourceCombatUiVisibilityPredicate> LoggedPredicateFailures = [];

        private static readonly AttachedState<PlayerCombatState, HashSet<string>> CombatUiSeenMaterialResources =
            new(() => new(StringComparer.OrdinalIgnoreCase));

        /// <summary>
        ///     <para xml:lang="en">Returns resource definitions visible for the current combat UI update.</para>
        ///     <para xml:lang="zh-CN">返回当前战斗界面更新中可见的资源定义。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player to evaluate visibility for, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要评估可见性的玩家；不可用时为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Registered definitions currently visible for <paramref name="player" />, or an empty list when
        ///         <paramref name="player" /> is <see langword="null" /> or no resources are registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前对 <paramref name="player" /> 可见的已注册资源定义列表；当 <paramref name="player" /> 为
        ///         <see langword="null" /> 或未注册任何资源时返回空列表。
        ///     </para>
        /// </returns>
        public static IReadOnlyList<SecondaryResourceDefinition> GetCombatUiDefinitions(Player? player)
        {
            return GetCombatUiDefinitions(player, false);
        }

        internal static IReadOnlyList<SecondaryResourceDefinition> GetCombatUiDefinitions(
            Player? player,
            bool retainMaterialVisibility)
        {
            if (!ModSecondaryResourceRegistry.HasAny)
                return [];

            var definitions = ModSecondaryResourceRegistry.GetDefinitionsSnapshot();
            if (player == null)
                return [];

            return
            [
                .. definitions
                    .Where(definition => IsVisibleInCombatUi(definition, player, retainMaterialVisibility)),
            ];
        }

        internal static bool IsVisibleInCombatUi(SecondaryResourceDefinition definition, Player player)
        {
            return IsVisibleInCombatUi(definition, player, false);
        }

        private static bool IsVisibleInCombatUi(
            SecondaryResourceDefinition definition,
            Player player,
            bool retainMaterialVisibility)
        {
            ArgumentNullException.ThrowIfNull(definition);
            ArgumentNullException.ThrowIfNull(player);

            var context = new SecondaryResourceCombatVisibilityContext(
                player,
                definition,
                SecondaryResourceCmd.Get(player, definition.Id),
                SecondaryResourceCmd.GetMax(player, definition.Id));

            foreach (var predicate in ModSecondaryResourceRegistry.GetCombatUiVisibilityPredicates(definition.Id))
                try
                {
                    if (predicate(context))
                        return true;
                }
                catch (Exception ex)
                {
                    LogPredicateFailureOnce(definition.Id, predicate, ex);
                }

            // ReSharper disable once InvertIf
            if (context.Amount > definition.DefaultAmount)
            {
                if (retainMaterialVisibility &&
                    player.PlayerCombatState != null)
                    CombatUiSeenMaterialResources.GetOrCreate(player.PlayerCombatState).Add(definition.Id);

                return true;
            }

            return retainMaterialVisibility &&
                   player.PlayerCombatState != null &&
                   CombatUiSeenMaterialResources.GetOrCreate(player.PlayerCombatState).Contains(definition.Id);
        }

        private static void LogPredicateFailureOnce(
            string resourceId,
            SecondaryResourceCombatUiVisibilityPredicate predicate,
            Exception exception)
        {
            lock (PredicateFailureSync)
            {
                if (!LoggedPredicateFailures.Add(predicate))
                    return;
            }

            RitsuLibFramework.Logger.Warn(
                $"[SecondaryResource] Combat UI visibility predicate for '{resourceId}' failed: {exception}");
        }

        /// <summary>
        ///     <para xml:lang="en">Returns definitions with payment lines visible on <paramref name="card" />.</para>
        ///     <para xml:lang="zh-CN">返回在 <paramref name="card" /> 上有可见支付条目的资源定义。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card being evaluated for secondary-resource badge visibility.</para>
        ///     <para xml:lang="zh-CN">要评估次级资源显示可见性的卡牌。</para>
        /// </param>
        /// <param name="plan">
        ///     <para xml:lang="en">The resolved payment plan supplying payment lines for <paramref name="card" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="card" /> 提供支付条目的已解析支付方案。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Registered definitions visible on <paramref name="card" />, or an empty list if none are registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">应在 <paramref name="card" /> 上显示的已注册资源定义列表；未注册任何资源时返回空列表。</para>
        /// </returns>
        public static IReadOnlyList<SecondaryResourceDefinition> GetCardUiDefinitions(
            CardModel card,
            SecondaryResourcePaymentPlan plan)
        {
            ArgumentNullException.ThrowIfNull(card);
            ArgumentNullException.ThrowIfNull(plan);

            if (!ModSecondaryResourceRegistry.HasAny)
                return [];

            var linesByResource = plan.Lines
                .GroupBy(static line => line.ResourceId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    static group => group.Key,
                    static group => group.First(),
                    StringComparer.OrdinalIgnoreCase);

            return
            [
                .. ModSecondaryResourceRegistry.GetDefinitionsSnapshot()
                    .Where(definition =>
                        definition.IsVisibleOnCard(
                            card,
                            linesByResource.GetValueOrDefault(definition.Id))),
            ];
        }
    }
}
