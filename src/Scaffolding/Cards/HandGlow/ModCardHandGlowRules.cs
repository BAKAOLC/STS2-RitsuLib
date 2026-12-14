using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Cards.HandGlow
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines optional predicates for the game's gold and red card-glow channels.
    ///     </para>
    ///     <para xml:lang="zh-CN">定义游戏金色与红色卡牌发光通道使用的可选谓词。</para>
    /// </summary>
    public readonly record struct ModCardHandGlowRules
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or initializes the optional predicate contributing to <see cref="CardModel.ShouldGlowGold" />.
        ///         When <see langword="null" />, this rule set does not trigger gold glow.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取或初始化参与计算 <see cref="CardModel.ShouldGlowGold" /> 的可选谓词；为 <see langword="null" />
        ///         时该规则集不会触发金色发光。
        ///     </para>
        /// </summary>
        public Func<CardModel, bool>? GoldWhenBonusActive { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or initializes the optional predicate contributing to <see cref="CardModel.ShouldGlowRed" />.
        ///         When <see langword="null" />, this rule set does not trigger red glow.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取或初始化参与计算 <see cref="CardModel.ShouldGlowRed" /> 的可选谓词；为 <see langword="null" />
        ///         时该规则集不会触发红色发光。
        ///     </para>
        /// </summary>
        public Func<CardModel, bool>? RedWhenHandWarning { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Creates a rule set with only a gold-glow predicate.</para>
        ///     <para xml:lang="zh-CN">创建仅包含金色发光谓词的规则集。</para>
        /// </summary>
        /// <param name="whenBonusActive">
        ///     <para xml:lang="en">The predicate evaluated for <see cref="CardModel.ShouldGlowGold" />.</para>
        ///     <para xml:lang="zh-CN">用于评估 <see cref="CardModel.ShouldGlowGold" /> 的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="ModCardHandGlowRules" /> instance whose <see cref="GoldWhenBonusActive" /> is set to
        ///         <paramref name="whenBonusActive" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="GoldWhenBonusActive" /> 设为 <paramref name="whenBonusActive" /> 的
        ///         <see cref="ModCardHandGlowRules" /> 实例。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="whenBonusActive" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="whenBonusActive" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static ModCardHandGlowRules Gold(Func<CardModel, bool> whenBonusActive)
        {
            ArgumentNullException.ThrowIfNull(whenBonusActive);
            return new() { GoldWhenBonusActive = whenBonusActive };
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rule set with only a red-glow predicate.</para>
        ///     <para xml:lang="zh-CN">创建仅包含红色发光谓词的规则集。</para>
        /// </summary>
        /// <param name="whenHandWarning">
        ///     <para xml:lang="en">The predicate evaluated for <see cref="CardModel.ShouldGlowRed" />.</para>
        ///     <para xml:lang="zh-CN">用于评估 <see cref="CardModel.ShouldGlowRed" /> 的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="ModCardHandGlowRules" /> instance whose <see cref="RedWhenHandWarning" /> is set to
        ///         <paramref name="whenHandWarning" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="RedWhenHandWarning" /> 设为 <paramref name="whenHandWarning" /> 的
        ///         <see cref="ModCardHandGlowRules" /> 实例。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="whenHandWarning" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="whenHandWarning" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static ModCardHandGlowRules Red(Func<CardModel, bool> whenHandWarning)
        {
            ArgumentNullException.ThrowIfNull(whenHandWarning);
            return new() { RedWhenHandWarning = whenHandWarning };
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rule set configuring both the gold and red glow channels.</para>
        ///     <para xml:lang="zh-CN">创建同时配置金色与红色发光通道的规则集。</para>
        /// </summary>
        /// <param name="goldWhenBonusActive">
        ///     <para xml:lang="en">
        ///         Optional predicate evaluated for <see cref="CardModel.ShouldGlowGold" />, or <see langword="null" /> to
        ///         leave gold glow unset.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于评估 <see cref="CardModel.ShouldGlowGold" /> 的可选谓词；为 <see langword="null" /> 时不设置金色发光。
        ///     </para>
        /// </param>
        /// <param name="redWhenHandWarning">
        ///     <para xml:lang="en">
        ///         Optional predicate evaluated for <see cref="CardModel.ShouldGlowRed" />, or <see langword="null" /> to
        ///         leave red glow unset.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于评估 <see cref="CardModel.ShouldGlowRed" /> 的可选谓词；为 <see langword="null" /> 时不设置红色发光。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="ModCardHandGlowRules" /> instance initialized with the specified gold and red glow predicates.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用指定金色与红色发光谓词初始化的 <see cref="ModCardHandGlowRules" /> 实例。</para>
        /// </returns>
        public static ModCardHandGlowRules GoldAndRed(
            Func<CardModel, bool>? goldWhenBonusActive,
            Func<CardModel, bool>? redWhenHandWarning)
        {
            return new()
            {
                GoldWhenBonusActive = goldWhenBonusActive,
                RedWhenHandWarning = redWhenHandWarning,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a rule set that combines each glow channel of this instance and <paramref name="other" /> with
        ///         short-circuit logical OR.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回将当前实例与 <paramref name="other" /> 的对应发光通道谓词按短路逻辑或组合后的规则集。
        ///     </para>
        /// </summary>
        /// <param name="other">
        ///     <para xml:lang="en">
        ///         The other rule set whose gold and red predicates are combined with this instance.
        ///     </para>
        ///     <para xml:lang="zh-CN">要与当前实例合并金色与红色谓词的另一组规则集。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A new <see cref="ModCardHandGlowRules" /> whose gold and red predicates each match when either rule set
        ///         matches.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         新的 <see cref="ModCardHandGlowRules" />，其金色与红色通道分别在任一规则集满足条件时触发。
        ///     </para>
        /// </returns>
        public ModCardHandGlowRules Or(ModCardHandGlowRules other)
        {
            return new()
            {
                GoldWhenBonusActive = CombineOr(GoldWhenBonusActive, other.GoldWhenBonusActive),
                RedWhenHandWarning = CombineOr(RedWhenHandWarning, other.RedWhenHandWarning),
            };
        }

        private static Func<CardModel, bool>? CombineOr(Func<CardModel, bool>? a, Func<CardModel, bool>? b)
        {
            if (a == null)
                return b;
            return b == null ? a : c => a(c) || b(c);
        }
    }
}
