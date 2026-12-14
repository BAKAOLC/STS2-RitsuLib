using MegaCrit.Sts2.Core.Models.Badges;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Content;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">Provides a base badge type for mods.</para>
    ///     <para xml:lang="zh-CN">提供模组徽章的基础类型。</para>
    /// </summary>
    public abstract class ModBadgeTemplate
    {
        /// <summary>
        ///     <para xml:lang="en">Gets whether obtaining this badge requires a victory.</para>
        ///     <para xml:lang="zh-CN">获取获得此徽章是否需要取得胜利。</para>
        /// </summary>
        public virtual bool RequiresWin => false;

        /// <summary>
        ///     <para xml:lang="en">Gets whether this badge is available only in multiplayer.</para>
        ///     <para xml:lang="zh-CN">获取此徽章是否仅在多人模式中可用。</para>
        /// </summary>
        public virtual bool MultiplayerOnly => false;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the optional replacement path for the badge icon texture, or <see langword="null" /> to use the
        ///         default icon.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取徽章图标纹理的可选替换路径；为 <see langword="null" /> 时使用默认图标。
        ///     </para>
        /// </summary>
        public virtual string? CustomBadgeIconPath => null;

        /// <summary>
        ///     <para xml:lang="en">Gets the stable badge ID derived from the template type name.</para>
        ///     <para xml:lang="zh-CN">获取根据模板类型名称生成的稳定徽章 ID。</para>
        /// </summary>
        public virtual string Id => BuildDefaultRegistrationId(GetType().Name);

        /// <summary>
        ///     <para xml:lang="en">Returns the badge rarity for the supplied run and player.</para>
        ///     <para xml:lang="zh-CN">返回指定单局记录和玩家对应的徽章稀有度。</para>
        /// </summary>
        /// <param name="run">
        ///     <para xml:lang="en">The completed or serialized run data being evaluated.</para>
        ///     <para xml:lang="zh-CN">正在评定的已完成或已序列化单局数据。</para>
        /// </param>
        /// <param name="player">
        ///     <para xml:lang="en">The player entry within <paramref name="run" /> being evaluated.</para>
        ///     <para xml:lang="zh-CN"><paramref name="run" /> 中正在评定的玩家条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="BadgeRarity" /> tier earned for this badge.</para>
        ///     <para xml:lang="zh-CN">此徽章对应的 <see cref="BadgeRarity" /> 稀有度等级。</para>
        /// </returns>
        public abstract BadgeRarity Rarity(SerializableRun run, SerializablePlayer player);

        /// <summary>
        ///     <para xml:lang="en">Returns whether the player obtained this badge in the supplied run.</para>
        ///     <para xml:lang="zh-CN">返回玩家是否在指定单局记录中获得了此徽章。</para>
        /// </summary>
        /// <param name="run">
        ///     <para xml:lang="en">The completed or serialized run data being evaluated.</para>
        ///     <para xml:lang="zh-CN">正在评定的已完成或已序列化单局数据。</para>
        /// </param>
        /// <param name="player">
        ///     <para xml:lang="en">The player entry within <paramref name="run" /> being evaluated.</para>
        ///     <para xml:lang="zh-CN"><paramref name="run" /> 中正在评定的玩家条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="player" /> earned this badge in <paramref name="run" />;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="player" /> 在 <paramref name="run" /> 中获得此徽章则为
        ///         <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public abstract bool IsObtained(SerializableRun run, SerializablePlayer player);

        internal static string BuildDefaultRegistrationId(string typeName)
        {
            return string.IsNullOrWhiteSpace(typeName)
                ? string.Empty
                : ModContentRegistry.NormalizePublicStem(typeName);
        }
    }
}
