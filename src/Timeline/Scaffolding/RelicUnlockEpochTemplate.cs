using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.Timeline;
using MegaCrit.Sts2.Core.Timeline;

namespace STS2RitsuLib.Timeline.Scaffolding
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides an <see cref="EpochModel" /> base that unlocks relics declared by CLR type and optionally expands
    ///         the timeline.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供按 CLR 类型声明并解锁遗物的 <see cref="EpochModel" /> 基类，也可选择扩展时间线。
    ///     </para>
    /// </summary>
    public abstract class RelicUnlockEpochTemplate : ModEpochTemplate
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolved <see cref="RelicModel" /> instances corresponding to <see cref="RelicTypes" />, validated to
        ///         contain at least three entries for unlock presentation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         由 <see cref="RelicTypes" /> 解析得到的 <see cref="RelicModel" /> 实例列表，并已校验至少包含三项以供解锁展示。
        ///     </para>
        /// </summary>
        public IReadOnlyList<RelicModel> Relics => RequireUnlockPresentationItems(
            [.. RelicTypes.Select(type => ModelDb.GetById<RelicModel>(ModelDb.GetId(type)))],
            nameof(RelicTypes));

        /// <inheritdoc />
        public override string UnlockText => CreateRelicUnlockText([.. Relics]);

        /// <summary>
        ///     <para xml:lang="en">CLR types of the relics unlocked by this epoch; each must be registered in <see cref="ModelDb" />.</para>
        ///     <para xml:lang="zh-CN">此历史节点要解锁的遗物 CLR 类型；每种类型均须已注册到 <see cref="ModelDb" />。</para>
        /// </summary>
        protected abstract IEnumerable<Type> RelicTypes { get; }

        /// <summary>
        ///     <para xml:lang="en">Additional epoch types appended to the timeline when this epoch unlocks.</para>
        ///     <para xml:lang="zh-CN">此历史节点解锁时追加到时间线的其他历史节点类型。</para>
        /// </summary>
        protected virtual IEnumerable<Type> ExpansionEpochTypes => [];

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a snapshot of <see cref="RelicTypes" /> for batch
        ///         <see cref="Unlocks.ModUnlockRegistry.RequireEpoch(Type,string)" /> registration by a content pack.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see cref="RelicTypes" /> 的快照，供内容包批量调用
        ///         <see cref="Unlocks.ModUnlockRegistry.RequireEpoch(Type,string)" /> 注册。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A sequence containing the relic CLR types declared by <see cref="RelicTypes" />.</para>
        ///     <para xml:lang="zh-CN">包含 <see cref="RelicTypes" /> 所声明遗物 CLR 类型的序列。</para>
        /// </returns>
        public IEnumerable<Type> EnumerateUnlockRelicTypes()
        {
            return [.. RelicTypes];
        }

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
