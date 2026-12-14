using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.Timeline;
using MegaCrit.Sts2.Core.Timeline;
using STS2RitsuLib.Scaffolding.Content;

namespace STS2RitsuLib.Timeline.Scaffolding
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a relic-unlock epoch whose gated relic types are declared through
    ///         <see cref="TimelineColumnPackEntry{TStory}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供通过 <see cref="TimelineColumnPackEntry{TStory}" /> 声明受限遗物类型的遗物解锁历史节点。
    ///     </para>
    /// </summary>
    public abstract class PackDeclaredRelicUnlockEpochTemplate : ModEpochTemplate
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolved <see cref="RelicModel" /> instances registered for this epoch's <see cref="EpochModel.Id" />,
        ///         validated to contain at least three entries for unlock presentation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为此历史节点的 <see cref="EpochModel.Id" /> 注册并解析得到的 <see cref="RelicModel" /> 实例列表，并已校验至少包含三项以供解锁展示。
        ///     </para>
        /// </summary>
        public IReadOnlyList<RelicModel> Relics => RequireUnlockPresentationItems(
            ModEpochGatedContentRegistry.ResolveRelics(Id),
            nameof(ModEpochGatedContentRegistry));

        /// <inheritdoc />
        public override string UnlockText => CreateRelicUnlockText([.. Relics]);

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
            var relics = Relics;
            NTimelineScreen.Instance.QueueRelicUnlock([.. relics]);

            var expansion = GetTimelineExpansion();
            if (expansion.Length > 0)
                QueueTimelineExpansion(expansion);
        }
    }
}
