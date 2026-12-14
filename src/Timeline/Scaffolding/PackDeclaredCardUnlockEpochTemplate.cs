using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.Timeline;
using MegaCrit.Sts2.Core.Timeline;
using STS2RitsuLib.Scaffolding.Content;

namespace STS2RitsuLib.Timeline.Scaffolding
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a card-unlock epoch whose gated card types are declared through
    ///         <see cref="TimelineColumnPackEntry{TStory}" /> rather than on the epoch subclass. One content-pack
    ///         registration supplies its unlock action, unlock text, and epoch requirements.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供通过 <see cref="TimelineColumnPackEntry{TStory}" /> 而非历史节点子类声明受限卡牌类型的卡牌解锁历史节点。
    ///         一项内容包注册即可同时提供解锁操作、解锁文本和历史节点要求。
    ///     </para>
    /// </summary>
    public abstract class PackDeclaredCardUnlockEpochTemplate : ModEpochTemplate
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolved <see cref="CardModel" /> instances registered for this epoch's <see cref="EpochModel.Id" />,
        ///         validated to contain at least three entries for unlock presentation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为此历史节点的 <see cref="EpochModel.Id" /> 注册并解析得到的 <see cref="CardModel" /> 实例列表，并已校验至少包含三项以供解锁展示。
        ///     </para>
        /// </summary>
        public IReadOnlyList<CardModel> Cards => RequireUnlockPresentationItems(
            ModEpochGatedContentRegistry.ResolveCards(Id),
            nameof(ModEpochGatedContentRegistry));

        /// <inheritdoc />
        public override string UnlockText => CreateCardUnlockText([.. Cards]);

        /// <summary>
        ///     <para xml:lang="en">Additional epoch types appended to the timeline when this epoch unlocks.</para>
        ///     <para xml:lang="zh-CN">此历史节点解锁时追加到时间线的其他历史节点类型。</para>
        /// </summary>
        protected virtual IEnumerable<Type> ExpansionEpochTypes => [];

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
