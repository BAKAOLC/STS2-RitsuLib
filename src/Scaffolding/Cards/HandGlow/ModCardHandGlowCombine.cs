using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Cards.HandGlow
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides combinators for composing <see cref="ModCardHandGlowRules" /> hand-glow predicates.
    ///     </para>
    ///     <para xml:lang="zh-CN">提供用于组合 <see cref="ModCardHandGlowRules" /> 手牌发光谓词的组合器。</para>
    /// </summary>
    public static class ModCardHandGlowCombine
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the logical OR of all non-<see langword="null" /> predicates, or a predicate that returns
        ///         <see langword="false" /> when none are supplied.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回所有非 <see langword="null" /> 谓词的逻辑或；未提供有效谓词时，所得谓词返回 <see langword="false" />。
        ///     </para>
        /// </summary>
        /// <param name="parts">
        ///     <para xml:lang="en">
        ///         The predicates to combine with short-circuit logical OR; <see langword="null" /> entries are ignored.
        ///     </para>
        ///     <para xml:lang="zh-CN">要按短路逻辑或组合的谓词数组；<see langword="null" /> 元素会被忽略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A predicate that returns <see langword="true" /> when any non-<see langword="null" /> entry in
        ///         <paramref name="parts" /> returns <see langword="true" />, or always returns <see langword="false" /> if
        ///         none are provided.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="parts" /> 中任意非 <see langword="null" /> 谓词返回 <see langword="true" /> 时返回
        ///         <see langword="true" /> 的组合谓词；若未提供有效谓词，则恒返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="parts" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="parts" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static Func<CardModel, bool> Or(params Func<CardModel, bool>?[] parts)
        {
            ArgumentNullException.ThrowIfNull(parts);
            var filtered = parts.OfType<Func<CardModel, bool>>().ToArray();
            return filtered.Length == 0
                ? static _ => false
                : card => filtered.Any(predicate => predicate(card));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the logical AND of all non-<see langword="null" /> predicates, or a predicate that returns
        ///         <see langword="true" /> when none are supplied.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回所有非 <see langword="null" /> 谓词的逻辑与；未提供有效谓词时，所得谓词返回 <see langword="true" />。
        ///     </para>
        /// </summary>
        /// <param name="parts">
        ///     <para xml:lang="en">
        ///         The predicates to combine with short-circuit logical AND; <see langword="null" /> entries are ignored.
        ///     </para>
        ///     <para xml:lang="zh-CN">要按短路逻辑与组合的谓词数组；<see langword="null" /> 元素会被忽略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A predicate that returns <see langword="true" /> when every non-<see langword="null" /> entry in
        ///         <paramref name="parts" /> returns <see langword="true" />, or always returns <see langword="true" /> if
        ///         none are provided.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="parts" /> 中所有非 <see langword="null" /> 谓词均返回 <see langword="true" /> 时返回
        ///         <see langword="true" /> 的组合谓词；若未提供有效谓词，则恒返回 <see langword="true" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="parts" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="parts" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static Func<CardModel, bool> And(params Func<CardModel, bool>?[] parts)
        {
            ArgumentNullException.ThrowIfNull(parts);
            var filtered = parts.Where(static p => p != null).Cast<Func<CardModel, bool>>().ToArray();
            if (filtered.Length == 0)
                return static _ => true;

            return card => filtered.All(p => p(card));
        }
    }
}
