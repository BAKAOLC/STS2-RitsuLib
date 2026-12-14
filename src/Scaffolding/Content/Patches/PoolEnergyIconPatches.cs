using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Content;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Scaffolding.Content.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines a large energy icon path override on an <see cref="IPoolModel" /> for
    ///         <see cref="EnergyIconHelper.GetPath(string)" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <see cref="IPoolModel" /> 上定义用于覆盖 <see cref="EnergyIconHelper.GetPath(string)" />
    ///         返回值的大型能量图标路径。
    ///     </para>
    /// </summary>
    public interface IModBigEnergyIconPool
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the custom large energy icon path associated with this pool's
        ///         <see cref="IPoolModel.EnergyColorName" />, or <see langword="null" /> to use the base-game icon
        ///         path.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取与此资源池的 <see cref="IPoolModel.EnergyColorName" /> 关联的自定义大型能量图标路径；为
        ///         <see langword="null" /> 时使用原版图标路径。
        ///     </para>
        /// </summary>
        string? BigEnergyIconPath { get; }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Patches <see cref="EnergyIconHelper.GetPath(string)" /> so pools implementing
    ///         <see cref="IModBigEnergyIconPool" /> can replace the resolved large icon path.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         修补 <see cref="EnergyIconHelper.GetPath(string)" />，使实现 <see cref="IModBigEnergyIconPool" />
    ///         的资源池能够替换解析出的大型能量图标路径。
    ///     </para>
    /// </summary>
    internal class EnergyIconHelperPathPatch : IPatchMethod
    {
        public static string PatchId => "energy_icon_helper_big_icon_override";

        public static string Description =>
            "Allow mod pools to override the large energy icon path resolved by EnergyIconHelper";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(EnergyIconHelper), nameof(EnergyIconHelper.GetPath), [typeof(string)]),
            ];
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Uses <see cref="ModBigEnergyIconHelper.TryOverridePath" /> to substitute a cached pool override.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <see cref="ModBigEnergyIconHelper.TryOverridePath" /> 替换为缓存的资源池覆盖路径。
        ///     </para>
        /// </summary>
        public static bool Prefix(string prefix, ref string __result)
        {
            return ModBigEnergyIconHelper.TryOverridePath(prefix, ref __result);
        }
    }

    internal static class ModBigEnergyIconHelper
    {
        private static readonly Lock UnmappedContentWarningGate = new();
        private static readonly HashSet<string> UnmappedContentWarningLoggedKeys = new(StringComparer.Ordinal);
        private static Dictionary<string, string>? _cache;

        public static bool TryOverridePath(string prefix, ref string result)
        {
            if (ResolvedModelCache.Phase < ContentRegistryPhase.Resolved)
                return true;

            _cache ??= BuildCache();

            if (!_cache.TryGetValue(prefix, out var path))
                return true;

            result = path;
            return false;
        }

        private static Dictionary<string, string> BuildCache()
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var character in ModContentRegistry.GetModCharacters())
                AddPoolIfMapped(dict, character.CardPool);

            var cardPools = ModelDb.AllCardPools.ToArray();
            foreach (var pool in cardPools)
                AddPoolIfMapped(dict, pool);
            WarnUnmappedCards(cardPools);

            var relicPools = ModelDb.AllRelicPools.ToArray();
            foreach (var pool in relicPools)
                AddPoolIfMapped(dict, pool);
            WarnUnmappedRelics(relicPools);

            var potionPools = ModelDb.AllPotionPools.ToArray();
            foreach (var pool in potionPools)
                AddPoolIfMapped(dict, pool);
            WarnUnmappedPotions(potionPools);

            return dict;
        }

        private static void WarnUnmappedCards(CardPoolModel[] pools)
        {
            foreach (var card in ModelDb.AllCards)
            {
                if (pools.Any(pool => pool.AllCardIds.Contains(card.Id)))
                    continue;

                WarnUnmappedContentOnce("card", card.Id);
            }
        }

        private static void WarnUnmappedRelics(RelicPoolModel[] pools)
        {
            foreach (var relic in ModelDb.AllRelics)
            {
                if (pools.Any(pool => pool.AllRelicIds.Contains(relic.Id)))
                    continue;

                WarnUnmappedContentOnce("relic", relic.Id);
            }
        }

        private static void WarnUnmappedPotions(PotionPoolModel[] pools)
        {
            foreach (var potion in ModelDb.AllPotions)
            {
                if (pools.Any(pool => pool.AllPotionIds.Contains(potion.Id)))
                    continue;

                WarnUnmappedContentOnce("potion", potion.Id);
            }
        }

        private static void WarnUnmappedContentOnce(string contentType, ModelId id)
        {
            var key = contentType + "\0" + id;
            lock (UnmappedContentWarningGate)
            {
                if (!UnmappedContentWarningLoggedKeys.Add(key))
                    return;
            }

            RitsuLibFramework.Logger.Warn(
                $"[Content] {contentType} '{id}' is registered in ModelDb but is not contained in any {contentType} pool. " +
                "Skipping it while building energy icon overrides.");
        }

        private static void AddPoolIfMapped(Dictionary<string, string> dict, IPoolModel pool)
        {
            if (pool is not IModBigEnergyIconPool mapped)
                return;

            if (string.IsNullOrWhiteSpace(mapped.BigEnergyIconPath))
                return;

            if (!AssetPathDiagnostics.Exists(mapped.BigEnergyIconPath!, pool,
                    nameof(IModBigEnergyIconPool.BigEnergyIconPath)))
                return;

            dict.TryAdd(pool.EnergyColorName, mapped.BigEnergyIconPath!);
        }
    }
}
