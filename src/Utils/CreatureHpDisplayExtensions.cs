using MegaCrit.Sts2.Core.Entities.Creatures;

namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">Provides host-version-stable helpers for checking whether a creature displays infinite HP.</para>
    ///     <para xml:lang="zh-CN">提供跨宿主版本保持稳定的辅助方法，用于检查生物是否显示无限生命值。</para>
    /// </summary>
    public static class CreatureHpDisplayExtensions
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether <paramref name="creature" />'s HP display is currently in infinite mode.
        ///     </para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="creature" /> 的生命值显示当前是否处于无限模式。</para>
        /// </summary>
        /// <param name="creature">
        ///     <para xml:lang="en">The creature whose HP display state is inspected.</para>
        ///     <para xml:lang="zh-CN">要检查生命值显示状态的生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the creature's HP display is in infinite mode; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">若该生物的生命值显示处于无限模式则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool IsInfiniteHpDisplayed(this Creature creature)
        {
            ArgumentNullException.ThrowIfNull(creature);
            return creature.HpDisplay.IsInfinite();
        }
    }
}
