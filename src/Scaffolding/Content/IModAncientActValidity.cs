using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Optionally determines whether a mod <see cref="AncientEventModel" /> can enter the Ancient selection
    ///         pool for a particular <see cref="ActModel" /> during room generation.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         可选地决定模组 <see cref="AncientEventModel" /> 在生成房间时能否进入指定
    ///         <see cref="ActModel" /> 的先古之民选择池。
    ///     </para>
    /// </summary>
    public interface IModAncientActValidity
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether this Ancient is valid for <paramref name="act" />. A value of
        ///         <see langword="false" /> excludes it from <see cref="ActModel.GetUnlockedAncients" /> and the
        ///         shared-Ancient subset used during room generation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回此先古之民是否适用于 <paramref name="act" />。返回 <see langword="false" /> 时，它会从
        ///         <see cref="ActModel.GetUnlockedAncients" /> 的结果以及
        ///         房间生成时使用的共享先古之民子集中排除。
        ///     </para>
        /// </summary>
        /// <param name="act">
        ///     <para xml:lang="en">The act whose Ancient selection pool is being built.</para>
        ///     <para xml:lang="zh-CN">正在构建先古之民选择池的阶段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if this Ancient may appear in <paramref name="act" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若此先古之民可出现在 <paramref name="act" /> 中则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        bool IsValidForAct(ActModel act);
    }
}
