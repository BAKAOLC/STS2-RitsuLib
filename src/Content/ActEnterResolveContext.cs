using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;

namespace STS2RitsuLib.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides run state, random number generation, and unlock state to act-entry resolvers.
    ///     </para>
    ///     <para xml:lang="zh-CN">向阶段进入解析器提供本局状态、随机数生成器与解锁状态。</para>
    /// </summary>
    /// <param name="RunManager">
    ///     <para xml:lang="en">The active run manager handling the act transition.</para>
    ///     <para xml:lang="zh-CN">处理本次阶段切换的单局管理器。</para>
    /// </param>
    /// <param name="RunState">
    ///     <para xml:lang="en">The current run state entering the target act.</para>
    ///     <para xml:lang="zh-CN">正在进入目标阶段的本局状态。</para>
    /// </param>
    /// <param name="EnteringActIndex">
    ///     <para xml:lang="en">The zero-based slot index of the act being entered.</para>
    ///     <para xml:lang="zh-CN">正在进入的阶段从零开始的槽位索引。</para>
    /// </param>
    /// <param name="Rng">
    ///     <para xml:lang="en">The deterministic run RNG stream used when resolving act selection.</para>
    ///     <para xml:lang="zh-CN">解析阶段选择时使用的确定性本局随机数流。</para>
    /// </param>
    /// <param name="UnlockState">
    ///     <para xml:lang="en">The unlock state active for this run.</para>
    ///     <para xml:lang="zh-CN">本局生效的解锁状态。</para>
    /// </param>
    /// <param name="IsMultiplayer">
    ///     <para xml:lang="en">Whether the current run is a multiplayer session.</para>
    ///     <para xml:lang="zh-CN">本局是否为多人游戏会话。</para>
    /// </param>
    public readonly record struct ActEnterResolveContext(
        RunManager RunManager,
        RunState RunState,
        int EnteringActIndex,
        Rng Rng,
        UnlockState UnlockState,
        bool IsMultiplayer);
}
