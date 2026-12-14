using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Entities.Players;

namespace STS2RitsuLib.Combat.PlayerResources
{
    /// <summary>
    ///     <para xml:lang="en">Provides context for a successful gain of a built-in player resource.</para>
    ///     <para xml:lang="zh-CN">提供玩家成功获得游戏内置资源时的上下文。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The combat state in which the resource gain occurred.</para>
    ///     <para xml:lang="zh-CN">发生此次资源获取时的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player who gained the resource.</para>
    ///     <para xml:lang="zh-CN">获得该资源的玩家。</para>
    /// </param>
    /// <param name="Resource">
    ///     <para xml:lang="en">The built-in player resource that increased.</para>
    ///     <para xml:lang="zh-CN">数值增加的游戏内置玩家资源类型。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">The positive net amount gained.</para>
    ///     <para xml:lang="zh-CN">实际增加的正数增量。</para>
    /// </param>
    /// <param name="OldAmount">
    ///     <para xml:lang="en">The resource value before the gain.</para>
    ///     <para xml:lang="zh-CN">获取前的资源数值。</para>
    /// </param>
    /// <param name="NewAmount">
    ///     <para xml:lang="en">The resource value after the gain.</para>
    ///     <para xml:lang="zh-CN">获取后的资源数值。</para>
    /// </param>
    public readonly record struct PlayerResourceGainContext(
        CombatStateLike CombatState,
        Player Player,
        PlayerResourceKind Resource,
        int Amount,
        int OldAmount,
        int NewAmount);
}
