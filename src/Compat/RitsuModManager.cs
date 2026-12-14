using MegaCrit.Sts2.Core.Localization;

namespace STS2RitsuLib.Compat
{
    /// <summary>
    ///     <para xml:lang="en">Provides a stable API for querying the host's mod manager.</para>
    ///     <para xml:lang="zh-CN">提供查询宿主模组管理器的稳定 API。</para>
    /// </summary>
    public static class RitsuModManager
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns every detected mod entry, including disabled, failed, duplicate, and runtime-added entries.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回所有检测到的模组条目，包括已禁用、加载失败、重复及运行时新增的条目。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A snapshot list of all mod entries known to the host.</para>
        ///     <para xml:lang="zh-CN">宿主当前已知的全部模组条目快照列表。</para>
        /// </returns>
        public static IReadOnlyList<RitsuModInfo> GetKnownMods()
        {
            return Sts2ModManagerCompat.BuildModInfos();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns detected entries for <paramref name="modId" />. Use <paramref name="source" /> to distinguish
        ///         local and Steam Workshop copies with the same ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 的已检测条目。可用 <paramref name="source" /> 区分 ID 相同的本地副本与
        ///         Steam 创意工坊副本。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The mod ID to query.</para>
        ///     <para xml:lang="zh-CN">要查询的模组 ID。</para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">Optional source filter, or <see langword="null" /> to include all sources.</para>
        ///     <para xml:lang="zh-CN">可选的来源筛选条件；为 <see langword="null" /> 时包含所有来源。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A snapshot list of matching mod entries.</para>
        ///     <para xml:lang="zh-CN">匹配的模组条目快照列表。</para>
        /// </returns>
        public static IReadOnlyList<RitsuModInfo> GetKnownMods(string modId, RitsuModSource? source = null)
        {
            ValidateModId(modId);
            return Sts2ModManagerCompat.BuildModInfos(modId, source);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to retrieve the preferred current entry for <paramref name="modId" />. When
        ///         <paramref name="source" /> is <see langword="null" />, loaded and local entries rank ahead of disabled
        ///         Steam Workshop duplicates.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试获取 <paramref name="modId" /> 当前优先级最高的条目。当 <paramref name="source" /> 为
        ///         <see langword="null" /> 时，已加载和本地条目的优先级高于被禁用的 Steam
        ///         创意工坊重复副本。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The mod ID to query.</para>
        ///     <para xml:lang="zh-CN">要查询的模组 ID。</para>
        /// </param>
        /// <param name="info">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the preferred entry; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时接收优先级最高的条目；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">Optional source filter, or <see langword="null" /> to consider all sources.</para>
        ///     <para xml:lang="zh-CN">可选的来源筛选条件；为 <see langword="null" /> 时考虑所有来源。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching entry was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配条目时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetModInfo(string modId, out RitsuModInfo? info, RitsuModSource? source = null)
        {
            ValidateModId(modId);
            return Sts2ModManagerCompat.TryGetBestModInfo(modId, source, out info);
        }

        /// <summary>
        ///     <para xml:lang="en">Checks whether the host detected an entry for <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">检查宿主是否检测到 <paramref name="modId" /> 对应的条目。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The mod ID to check.</para>
        ///     <para xml:lang="zh-CN">要检查的模组 ID。</para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">Optional source filter, or <see langword="null" /> to check all sources.</para>
        ///     <para xml:lang="zh-CN">可选的来源筛选条件；为 <see langword="null" /> 时检查所有来源。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if at least one matching entry was detected; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         检测到至少一个匹配条目时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ModExists(string modId, RitsuModSource? source = null)
        {
            ValidateModId(modId);
            return Sts2ModManagerCompat.TryGetBestModInfo(modId, source, out _);
        }

        /// <summary>
        ///     <para xml:lang="en">Checks whether <paramref name="modId" /> is pending load or already loaded in this session.</para>
        ///     <para xml:lang="zh-CN">检查 <paramref name="modId" /> 在本次会话中是否等待加载或已加载。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The mod ID to check.</para>
        ///     <para xml:lang="zh-CN">要检查的模组 ID。</para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">Optional source filter, or <see langword="null" /> to check all sources.</para>
        ///     <para xml:lang="zh-CN">可选的来源筛选条件；为 <see langword="null" /> 时检查所有来源。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if any matching entry is pending load or already loaded; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在任一等待加载或已加载的匹配条目时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool WillModLoad(string modId, RitsuModSource? source = null)
        {
            ValidateModId(modId);
            return Sts2ModManagerCompat.BuildModInfos(modId, source).Any(mod => mod.WillLoad);
        }

        /// <summary>
        ///     <para xml:lang="en">Checks whether <paramref name="modId" /> loaded successfully in this session.</para>
        ///     <para xml:lang="zh-CN">检查 <paramref name="modId" /> 在本次会话中是否已成功加载。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The mod ID to check.</para>
        ///     <para xml:lang="zh-CN">要检查的模组 ID。</para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">Optional source filter, or <see langword="null" /> to check all sources.</para>
        ///     <para xml:lang="zh-CN">可选的来源筛选条件；为 <see langword="null" /> 时检查所有来源。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if any matching entry loaded successfully; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在任一已成功加载的匹配条目时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool IsModLoaded(string modId, RitsuModSource? source = null)
        {
            ValidateModId(modId);
            return Sts2ModManagerCompat.BuildModInfos(modId, source).Any(mod => mod.IsLoaded);
        }

        private static void ValidateModId(string modId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Identifies a mod source reported through RitsuLib's stable API.</para>
    ///     <para xml:lang="zh-CN">标识通过 RitsuLib 稳定 API 报告的模组来源。</para>
    /// </summary>
    public enum RitsuModSource
    {
        /// <summary>
        ///     <para xml:lang="en">The source could not be mapped from the host API.</para>
        ///     <para xml:lang="zh-CN">无法从宿主 API 映射来源。</para>
        /// </summary>
        Unknown,

        /// <summary>
        ///     <para xml:lang="en">The mod was discovered in the local mods directory.</para>
        ///     <para xml:lang="zh-CN">该模组发现自本地 <c>mods</c> 目录。</para>
        /// </summary>
        ModsDirectory,

        /// <summary>
        ///     <para xml:lang="en">The mod was discovered through Steam Workshop.</para>
        ///     <para xml:lang="zh-CN">模组来自 Steam 创意工坊。</para>
        /// </summary>
        SteamWorkshop,
    }

    /// <summary>
    ///     <para xml:lang="en">Identifies a mod load state reported through RitsuLib's stable API.</para>
    ///     <para xml:lang="zh-CN">标识通过 RitsuLib 稳定 API 报告的模组加载状态。</para>
    /// </summary>
    public enum RitsuModLoadState
    {
        /// <summary>
        ///     <para xml:lang="en">The state could not be mapped from the host API.</para>
        ///     <para xml:lang="zh-CN">无法从宿主 API 映射状态。</para>
        /// </summary>
        Unknown,

        /// <summary>
        ///     <para xml:lang="en">The host detected the mod but has not attempted to load it.</para>
        ///     <para xml:lang="zh-CN">宿主已检测到该模组，但尚未尝试加载。</para>
        /// </summary>
        Pending,

        /// <summary>
        ///     <para xml:lang="en">The mod loaded successfully in this session.</para>
        ///     <para xml:lang="zh-CN">该模组已在本次会话中成功加载。</para>
        /// </summary>
        Loaded,

        /// <summary>
        ///     <para xml:lang="en">The mod was detected but failed to load.</para>
        ///     <para xml:lang="zh-CN">已检测到该模组，但加载失败。</para>
        /// </summary>
        Failed,

        /// <summary>
        ///     <para xml:lang="en">The mod is disabled for this session.</para>
        ///     <para xml:lang="zh-CN">该模组在本次会话中被禁用。</para>
        /// </summary>
        Disabled,

        /// <summary>
        ///     <para xml:lang="en">The mod was disabled because another copy with the same ID takes precedence.</para>
        ///     <para xml:lang="zh-CN">该模组因另一个 ID 相同的副本优先而被禁用。</para>
        /// </summary>
        DisabledDuplicate,

        /// <summary>
        ///     <para xml:lang="en">The mod was detected after startup and cannot load until a later session.</para>
        ///     <para xml:lang="zh-CN">该模组在启动后才被检测到，需在之后的会话中加载。</para>
        /// </summary>
        AddedAtRuntime,
    }

    /// <summary>
    ///     <para xml:lang="en">Contains a stable snapshot of a detected mod entry.</para>
    ///     <para xml:lang="zh-CN">包含已检测模组条目的稳定快照。</para>
    /// </summary>
    /// <param name="Id">
    ///     <para xml:lang="en">The unique mod identifier.</para>
    ///     <para xml:lang="zh-CN">唯一模组标识符。</para>
    /// </param>
    /// <param name="Name">
    ///     <para xml:lang="en">The display name of the mod.</para>
    ///     <para xml:lang="zh-CN">模组的显示名称。</para>
    /// </param>
    /// <param name="Author">
    ///     <para xml:lang="en">The declared author, or <see langword="null" /> when unavailable.</para>
    ///     <para xml:lang="zh-CN">声明的作者；不可用时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Version">
    ///     <para xml:lang="en">The declared mod version string, or <see langword="null" /> when unavailable.</para>
    ///     <para xml:lang="zh-CN">声明的模组版本字符串；不可用时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="State">
    ///     <para xml:lang="en">The current load state reported for this entry.</para>
    ///     <para xml:lang="zh-CN">此条目当前报告的加载状态。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">The discovery source of this entry.</para>
    ///     <para xml:lang="zh-CN">此条目的发现来源。</para>
    /// </param>
    /// <param name="AffectsGameplay">
    ///     <para xml:lang="en">Whether the mod declares that it affects gameplay.</para>
    ///     <para xml:lang="zh-CN">该模组是否声明会影响游戏玩法。</para>
    /// </param>
    /// <param name="AssemblyName">
    ///     <para xml:lang="en">
    ///         The loaded assembly's simple name, or <see langword="null" /> when no assembly is loaded.
    ///     </para>
    ///     <para xml:lang="zh-CN">已加载程序集的简单名称；未加载程序集时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="AssemblyVersion">
    ///     <para xml:lang="en">The loaded assembly version string, or <see langword="null" /> when unavailable.</para>
    ///     <para xml:lang="zh-CN">已加载程序集的版本字符串；不可用时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Errors">
    ///     <para xml:lang="en">Localized load or validation errors associated with this entry.</para>
    ///     <para xml:lang="zh-CN">与此条目关联的本地化加载或校验错误列表。</para>
    /// </param>
    /// <param name="WorkshopItemId">
    ///     <para xml:lang="en">
    ///         The Steam Workshop item ID when discovered from Workshop; otherwise, <see langword="null" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">来自 Steam 创意工坊时的物品 ID；否则为 <see langword="null" />。</para>
    /// </param>
    public sealed record RitsuModInfo(
        string Id,
        string Name,
        string? Author,
        string? Version,
        RitsuModLoadState State,
        RitsuModSource Source,
        bool AffectsGameplay,
        string? AssemblyName,
        string? AssemblyVersion,
        IReadOnlyList<LocString> Errors,
        ulong? WorkshopItemId = null)
    {
        /// <summary>
        ///     <para xml:lang="en">Indicates whether the mod is pending load or already loaded in this session.</para>
        ///     <para xml:lang="zh-CN">指示该模组在本次会话中是否等待加载或已加载。</para>
        /// </summary>
        public bool WillLoad => State is RitsuModLoadState.Pending or RitsuModLoadState.Loaded;

        /// <summary>
        ///     <para xml:lang="en">Indicates whether the mod loaded successfully in this session.</para>
        ///     <para xml:lang="zh-CN">指示该模组在本次会话中是否已成功加载。</para>
        /// </summary>
        public bool IsLoaded => State == RitsuModLoadState.Loaded;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Indicates whether this is a Steam Workshop copy disabled in favor of another copy with the same ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         指示此条目是否为因另一个 ID 相同的副本优先而被禁用的 Steam 创意工坊副本。
        ///     </para>
        /// </summary>
        public bool IsDisabledSteamWorkshopDuplicate =>
            Source == RitsuModSource.SteamWorkshop && State == RitsuModLoadState.DisabledDuplicate;
    }
}
