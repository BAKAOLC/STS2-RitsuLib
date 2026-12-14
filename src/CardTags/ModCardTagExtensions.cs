using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.CardTags
{
    /// <summary>
    ///     <para xml:lang="en">Provides helpers for using dynamic mod card tags with cards and tag IDs.</para>
    ///     <para xml:lang="zh-CN">提供在卡牌与标签 ID 上使用动态模组卡牌标签的辅助方法。</para>
    /// </summary>
    public static class ModCardTagExtensions
    {
        /// <summary>
        ///     <para xml:lang="en">Adds <paramref name="value" /> to <paramref name="card" />'s mutable tag set.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="value" /> 添加到 <paramref name="card" /> 的可变标签集合中。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card whose tag set will be updated.</para>
        ///     <para xml:lang="zh-CN">要更新标签集合的卡牌。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The dynamic card-tag value to add.</para>
        ///     <para xml:lang="zh-CN">要添加的动态卡牌标签值。</para>
        /// </param>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         The card's tag collection is not backed by a mutable <see cref="HashSet{T}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         卡牌的标签集合不是由可变 <see cref="HashSet{T}" /> 支持的。
        ///     </para>
        /// </exception>
        public static void AddModCardTag(this CardModel card, CardTag value)
        {
            ArgumentNullException.ThrowIfNull(card);

            if (card.Tags is not HashSet<CardTag> storage)
                throw new InvalidOperationException(
                    "CardModel.Tags is not backed by a mutable HashSet<CardTag>; cannot add mod tags at runtime.");

            storage.Add(value);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes <paramref name="value" /> from <paramref name="card" />'s mutable tag set.</para>
        ///     <para xml:lang="zh-CN">从 <paramref name="card" /> 的可变标签集合中移除 <paramref name="value" />。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card whose tag set will be updated.</para>
        ///     <para xml:lang="zh-CN">要更新标签集合的卡牌。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The dynamic card-tag value to remove.</para>
        ///     <para xml:lang="zh-CN">要移除的动态卡牌标签值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when the card's tag set is mutable and contained <paramref name="value" />;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当卡牌的标签集合可变且包含 <paramref name="value" /> 时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool RemoveModCardTag(this CardModel card, CardTag value)
        {
            ArgumentNullException.ThrowIfNull(card);

            return card.Tags is HashSet<CardTag> storage && storage.Remove(value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether a card's tag set contains a registered dynamic mod <see cref="CardTag" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         确定卡牌的标签集合是否包含已注册的动态模组 <see cref="CardTag" />。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的卡牌。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The registered dynamic tag value to find.</para>
        ///     <para xml:lang="zh-CN">要查找的已注册动态标签值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> when the card contains the tag; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">卡牌包含该标签时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool HasModCardTag(this CardModel card, CardTag value)
        {
            ArgumentNullException.ThrowIfNull(card);

            return card.Tags.Contains(value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the deterministic <see cref="CardTag" /> for <paramref name="qualifiedTagId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="qualifiedTagId" /> 对应的确定性 <see cref="CardTag" />。
        ///     </para>
        /// </summary>
        /// <param name="qualifiedTagId">
        ///     <para xml:lang="en">The card-tag identifier to map to a dynamic <see cref="CardTag" /> value.</para>
        ///     <para xml:lang="zh-CN">要映射为动态 <see cref="CardTag" /> 值的卡牌标签 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deterministic <see cref="CardTag" /> value corresponding to <paramref name="qualifiedTagId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         与 <paramref name="qualifiedTagId" /> 对应的确定性 <see cref="CardTag" /> 值。
        ///     </para>
        /// </returns>
        public static CardTag GetModCardTag(this string qualifiedTagId)
        {
            return ModCardTagRegistry.GetCardTag(qualifiedTagId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to get the registered card-tag ID represented by <paramref name="value" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试获取 <paramref name="value" /> 所表示的已注册卡牌标签 ID。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The dynamic <see cref="CardTag" /> value to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态 <see cref="CardTag" /> 值。</para>
        /// </param>
        /// <param name="id">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the registered card-tag ID; otherwise,
        ///         <see cref="string.Empty" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当方法返回 <see langword="true" /> 时接收已注册的卡牌标签 ID；否则为 <see cref="string.Empty" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="value" /> is a registered mod card tag; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="value" /> 是已注册的模组卡牌标签时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGetModCardTagId(this CardTag value, out string id)
        {
            return ModCardTagRegistry.TryGetId(value, out id);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the registered card-tag ID represented by <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">获取 <paramref name="value" /> 所表示的已注册卡牌标签 ID。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The dynamic <see cref="CardTag" /> value to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的动态 <see cref="CardTag" /> 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The registered card-tag ID associated with <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="value" /> 关联的已注册卡牌标签 ID。</para>
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en"><paramref name="value" /> is not a registered mod card tag.</para>
        ///     <para xml:lang="zh-CN"><paramref name="value" /> 不是已注册的模组卡牌标签。</para>
        /// </exception>
        public static string GetModCardTagId(this CardTag value)
        {
            return ModCardTagRegistry.TryGetId(value, out var id)
                ? id
                : throw new KeyNotFoundException($"CardTag '0x{(int)value:X8}' is not a registered mod card tag.");
        }
    }
}
