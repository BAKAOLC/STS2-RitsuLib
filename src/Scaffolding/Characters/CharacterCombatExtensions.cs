using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Characters
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides common power, orb, and energy queries for <see cref="Creature" /> and <see cref="Player" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供用于查询 <see cref="Creature" /> 与 <see cref="Player" /> 能力、充能球和能量的常用方法。
    ///     </para>
    /// </summary>
    public static class CharacterCombatExtensions
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the first power of type <typeparamref name="TPower" />, or <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回第一个 <typeparamref name="TPower" /> 类型的能力；不存在时返回
        ///         <see langword="null" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPower">
        ///     <para xml:lang="en">Power model type to search for.</para>
        ///     <para xml:lang="zh-CN">要查找的能力模型类型。</para>
        /// </typeparam>
        /// <param name="creature">
        ///     <para xml:lang="en">Creature whose active powers are inspected.</para>
        ///     <para xml:lang="zh-CN">要检查当前能力的生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The first matching <typeparamref name="TPower" /> instance, or <see langword="null" /> if none is
        ///         present.
        ///     </para>
        ///     <para xml:lang="zh-CN">首个匹配的 <typeparamref name="TPower" /> 实例；不存在时返回 <see langword="null" />。</para>
        /// </returns>
        public static TPower? FindPower<TPower>(this Creature creature) where TPower : PowerModel
        {
            ArgumentNullException.ThrowIfNull(creature);
            return creature.Powers.OfType<TPower>().FirstOrDefault();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether the creature has at least <paramref name="minimumAmount" /> stacks of
        ///         <typeparamref name="TPower" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回生物是否至少拥有 <paramref name="minimumAmount" /> 层
        ///         <typeparamref name="TPower" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPower">
        ///     <para xml:lang="en">Power model type to check.</para>
        ///     <para xml:lang="zh-CN">要检查的能力模型类型。</para>
        /// </typeparam>
        /// <param name="creature">
        ///     <para xml:lang="en">Creature whose active powers are inspected.</para>
        ///     <para xml:lang="zh-CN">要检查当前能力的生物。</para>
        /// </param>
        /// <param name="minimumAmount">
        ///     <para xml:lang="en">Minimum required power stack count.</para>
        ///     <para xml:lang="zh-CN">所需的最低能力层数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the creature has <typeparamref name="TPower" /> with at least
        ///         <paramref name="minimumAmount" /> stacks; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若生物拥有不少于 <paramref name="minimumAmount" /> 层的 <typeparamref name="TPower" /> 则返回
        ///         <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool HasPower<TPower>(this Creature creature, int minimumAmount = 1) where TPower : PowerModel
        {
            ArgumentNullException.ThrowIfNull(creature);
            return creature.FindPower<TPower>()?.Amount >= minimumAmount;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the current <typeparamref name="TPower" /> amount, or zero when absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <typeparamref name="TPower" /> 的当前层数；不存在时返回零。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPower">
        ///     <para xml:lang="en">Power model type to query.</para>
        ///     <para xml:lang="zh-CN">要查询的能力模型类型。</para>
        /// </typeparam>
        /// <param name="creature">
        ///     <para xml:lang="en">Creature whose active powers are inspected.</para>
        ///     <para xml:lang="zh-CN">要检查当前能力的生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The stack count of <typeparamref name="TPower" />, or <c>0</c> if absent.</para>
        ///     <para xml:lang="zh-CN"><typeparamref name="TPower" /> 的当前层数；未拥有该能力时返回 <c>0</c>。</para>
        /// </returns>
        public static int GetPowerAmount<TPower>(this Creature creature) where TPower : PowerModel
        {
            ArgumentNullException.ThrowIfNull(creature);
            return creature.FindPower<TPower>()?.Amount ?? 0;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether the player's orb queue contains an orb of type <typeparamref name="TOrb" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回玩家的充能球队列中是否包含 <typeparamref name="TOrb" /> 类型的充能球。
        ///     </para>
        /// </summary>
        /// <typeparam name="TOrb">
        ///     <para xml:lang="en">Orb model type to check.</para>
        ///     <para xml:lang="zh-CN">要检查的充能球模型类型。</para>
        /// </typeparam>
        /// <param name="player">
        ///     <para xml:lang="en">Player whose combat orb queue is inspected.</para>
        ///     <para xml:lang="zh-CN">要检查战斗充能球队列的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if at least one <typeparamref name="TOrb" /> is currently channeled;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若当前至少存在一个 <typeparamref name="TOrb" /> 充能球则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool HasOrb<TOrb>(this Player player) where TOrb : OrbModel
        {
            ArgumentNullException.ThrowIfNull(player);
            return player.PlayerCombatState?.OrbQueue.Orbs.OfType<TOrb>().Any() == true;
        }

        /// <summary>
        ///     <para xml:lang="en">Counts <typeparamref name="TOrb" /> instances in the player's orb queue.</para>
        ///     <para xml:lang="zh-CN">
        ///         统计玩家充能球队列中 <typeparamref name="TOrb" /> 类型的充能球数量。
        ///     </para>
        /// </summary>
        /// <typeparam name="TOrb">
        ///     <para xml:lang="en">Orb model type to count.</para>
        ///     <para xml:lang="zh-CN">要统计的充能球模型类型。</para>
        /// </typeparam>
        /// <param name="player">
        ///     <para xml:lang="en">Player whose combat orb queue is inspected.</para>
        ///     <para xml:lang="zh-CN">要检查战斗充能球队列的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Number of channeled <typeparamref name="TOrb" /> orbs, or <c>0</c> outside combat.</para>
        ///     <para xml:lang="zh-CN">已生成的 <typeparamref name="TOrb" /> 充能球数量；不在战斗中时返回 <c>0</c>。</para>
        /// </returns>
        public static int GetOrbCount<TOrb>(this Player player) where TOrb : OrbModel
        {
            ArgumentNullException.ThrowIfNull(player);
            return player.PlayerCombatState?.OrbQueue.Orbs.OfType<TOrb>().Count() ?? 0;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns current combat energy, or zero outside combat.</para>
        ///     <para xml:lang="zh-CN">返回当前战斗能量；不在战斗中时返回零。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">Player whose combat state is queried.</para>
        ///     <para xml:lang="zh-CN">要查询战斗状态的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Current available energy, or <c>0</c> outside combat.</para>
        ///     <para xml:lang="zh-CN">当前可用能量；不在战斗中时返回 <c>0</c>。</para>
        /// </returns>
        public static int GetEnergy(this Player player)
        {
            ArgumentNullException.ThrowIfNull(player);
            return player.PlayerCombatState?.Energy ?? 0;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns maximum combat energy, or zero outside combat.</para>
        ///     <para xml:lang="zh-CN">返回战斗中的最大能量；不在战斗中时返回零。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">Player whose combat state is queried.</para>
        ///     <para xml:lang="zh-CN">要查询战斗状态的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Maximum energy for the current combat, or <c>0</c> outside combat.</para>
        ///     <para xml:lang="zh-CN">当前战斗的最大能量；不在战斗中时返回 <c>0</c>。</para>
        /// </returns>
        public static int GetMaxEnergy(this Player player)
        {
            ArgumentNullException.ThrowIfNull(player);
            return player.PlayerCombatState?.MaxEnergy ?? 0;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns combat orb capacity, or zero outside combat.</para>
        ///     <para xml:lang="zh-CN">返回战斗中的充能球槽位数；不在战斗中时返回零。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">Player whose combat state is queried.</para>
        ///     <para xml:lang="zh-CN">要查询战斗状态的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Current orb slot capacity, or <c>0</c> outside combat.</para>
        ///     <para xml:lang="zh-CN">当前的充能球槽位上限；不在战斗中时返回 <c>0</c>。</para>
        /// </returns>
        public static int GetOrbCapacity(this Player player)
        {
            ArgumentNullException.ThrowIfNull(player);
            return player.PlayerCombatState?.OrbQueue.Capacity ?? 0;
        }
    }
}
