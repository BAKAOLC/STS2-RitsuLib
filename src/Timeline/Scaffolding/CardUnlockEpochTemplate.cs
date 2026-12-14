using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.Timeline;
using MegaCrit.Sts2.Core.Timeline;

namespace STS2RitsuLib.Timeline.Scaffolding
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides an <see cref="EpochModel" /> base that unlocks cards declared by CLR type and optionally expands
    ///         the timeline.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供按 CLR 类型声明并解锁卡牌的 <see cref="EpochModel" /> 基类，也可选择扩展时间线。
    ///     </para>
    /// </summary>
    public abstract class CardUnlockEpochTemplate : ModEpochTemplate
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolved <see cref="CardModel" /> instances corresponding to <see cref="CardTypes" />, validated to
        ///         contain at least three entries for unlock presentation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         由 <see cref="CardTypes" /> 解析得到的 <see cref="CardModel" /> 实例列表，并已校验至少包含三项以供解锁展示。
        ///     </para>
        /// </summary>
        public IReadOnlyList<CardModel> Cards => RequireUnlockPresentationItems(
            [.. CardTypes.Select(type => ModelDb.GetById<CardModel>(ModelDb.GetId(type)))],
            nameof(CardTypes));

        /// <inheritdoc />
        public override string UnlockText => CreateCardUnlockText([.. Cards]);

        /// <summary>
        ///     <para xml:lang="en">CLR types of the cards unlocked by this epoch; each must be registered in <see cref="ModelDb" />.</para>
        ///     <para xml:lang="zh-CN">此历史节点要解锁的卡牌 CLR 类型；每种类型均须已注册到 <see cref="ModelDb" />。</para>
        /// </summary>
        protected abstract IEnumerable<Type> CardTypes { get; }

        /// <summary>
        ///     <para xml:lang="en">Additional epoch types appended to the timeline when this epoch unlocks.</para>
        ///     <para xml:lang="zh-CN">此历史节点解锁时追加到时间线的其他历史节点类型。</para>
        /// </summary>
        protected virtual IEnumerable<Type> ExpansionEpochTypes => [];

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a snapshot of <see cref="CardTypes" /> for batch
        ///         <see cref="Unlocks.ModUnlockRegistry.RequireEpoch(Type,string)" /> registration by a content pack.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see cref="CardTypes" /> 的快照，供内容包批量调用
        ///         <see cref="Unlocks.ModUnlockRegistry.RequireEpoch(Type,string)" /> 注册。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A sequence containing the card CLR types declared by <see cref="CardTypes" />.</para>
        ///     <para xml:lang="zh-CN">包含 <see cref="CardTypes" /> 所声明卡牌 CLR 类型的序列。</para>
        /// </returns>
        public IEnumerable<Type> EnumerateUnlockCardTypes()
        {
            return [.. CardTypes];
        }

        /// <inheritdoc />
        public override EpochModel[] GetTimelineExpansion()
        {
            return [.. ExpansionEpochTypes.Select(type => Get(GetId(type)))];
        }

        /// <inheritdoc />
        public override void QueueUnlocks()
        {
            var cards = Cards;
            NTimelineScreen.Instance.QueueCardUnlock(cards);

            var expansion = GetTimelineExpansion();
            if (expansion.Length > 0)
                QueueTimelineExpansion(expansion);
        }
    }
}
