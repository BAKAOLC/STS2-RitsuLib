using System.Reflection;
using MegaCrit.Sts2.Core.Saves;

namespace STS2RitsuLib.Compat
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides version-resilient access to progress run/win totals and per-character stats across both flat and
    ///         mode-split save schemas.
    ///     </para>
    ///     <para xml:lang="zh-CN">在扁平结构与按模式拆分的存档结构之间提供跨版本兼容的局数/胜场统计及角色统计访问能力。</para>
    /// </summary>
    internal static class Sts2ProgressStatsCompat
    {
        private static readonly Func<ProgressState, int> TotalRunsAccessor = BuildTotalRunsAccessor();
        private static readonly Func<ProgressState, int> TotalWinsAccessor = BuildTotalWinsAccessor();
        private static readonly CharacterStatsAccessor CharacterStatsLayout = BuildCharacterStatsLayout();

        internal static int GetTotalNumberOfRuns(ProgressState progress)
        {
            ArgumentNullException.ThrowIfNull(progress);
            return TotalRunsAccessor(progress);
        }

        internal static int GetTotalNumberOfWins(ProgressState progress)
        {
            ArgumentNullException.ThrowIfNull(progress);
            return TotalWinsAccessor(progress);
        }

        internal static bool HasAnyCharacterProgress(CharacterStats? stats)
        {
            if (stats == null)
                return false;

            if (stats.MaxAscension > 0 || stats.PreferredAscension > 0 || stats.Playtime > 0)
                return true;

            if (CharacterStatsLayout.ModeBuckets.Length > 0)
                return CharacterStatsLayout.ModeBuckets.Any(bucket =>
                {
                    var modeStats = bucket.Property.GetValue(stats);
                    return modeStats != null && HasAnyBucketProgress(modeStats, bucket.Accessors);
                });

            return HasAnyBucketProgress(stats, CharacterStatsLayout.FlatAccessors);
        }

        internal static CharacterStats CloneCharacterStats(CharacterStats stats)
        {
            ArgumentNullException.ThrowIfNull(stats);

            var clone = new CharacterStats
            {
                Id = stats.Id,
            };

            foreach (var prop in CharacterStatsLayout.WritableProperties)
            {
                var value = prop.GetValue(stats);
                if (value == null)
                {
                    if (prop.PropertyType == typeof(List<BadgeStats>))
                        prop.SetValue(clone, new List<BadgeStats>());
                    continue;
                }

                if (prop.PropertyType == typeof(List<BadgeStats>))
                {
                    prop.SetValue(clone, CloneBadgeList((List<BadgeStats>)value));
                    continue;
                }

                if (CharacterStatsLayout.ModeBucketsByType.TryGetValue(prop.PropertyType, out var bucketInfo))
                {
                    prop.SetValue(clone, CloneModeStats(value, bucketInfo));
                    continue;
                }

                prop.SetValue(clone, value);
            }

            return clone;
        }

        private static Func<ProgressState, int> BuildTotalRunsAccessor()
        {
            var method = typeof(ProgressState).GetMethod(
                "GetTotalNumberOfRuns",
                BindingFlags.Public | BindingFlags.Instance,
                Type.EmptyTypes);
            if (method != null && method.ReturnType == typeof(int))
                return method.CreateDelegate<Func<ProgressState, int>>();

            var getter = typeof(ProgressState).GetProperty(
                "NumberOfRuns",
                BindingFlags.Public | BindingFlags.Instance)?.GetMethod;
            if (getter != null && getter.ReturnType == typeof(int))
                return getter.CreateDelegate<Func<ProgressState, int>>();

            return static progress => progress.CharacterStats.Values.Sum(GetCharacterTotalRuns);
        }

        private static Func<ProgressState, int> BuildTotalWinsAccessor()
        {
            var method = typeof(ProgressState).GetMethod(
                "GetTotalNumberOfWins",
                BindingFlags.Public | BindingFlags.Instance,
                Type.EmptyTypes);
            if (method != null && method.ReturnType == typeof(int))
                return method.CreateDelegate<Func<ProgressState, int>>();

            var getter = typeof(ProgressState).GetProperty(
                "Wins",
                BindingFlags.Public | BindingFlags.Instance)?.GetMethod;
            if (getter != null && getter.ReturnType == typeof(int))
                return getter.CreateDelegate<Func<ProgressState, int>>();

            return static progress => progress.CharacterStats.Values.Sum(GetCharacterTotalWins);
        }

        private static int GetCharacterTotalRuns(CharacterStats stats)
        {
            if (CharacterStatsLayout.ModeBuckets.Length > 0)
                return CharacterStatsLayout.ModeBuckets.Sum(bucket =>
                {
                    var modeStats = bucket.Property.GetValue(stats);
                    return modeStats == null
                        ? 0
                        : ReadInt32(bucket.Accessors.TotalWins, modeStats) +
                          ReadInt32(bucket.Accessors.TotalLosses, modeStats);
                });

            return ReadInt32(CharacterStatsLayout.FlatAccessors.TotalWins, stats) +
                   ReadInt32(CharacterStatsLayout.FlatAccessors.TotalLosses, stats);
        }

        private static int GetCharacterTotalWins(CharacterStats stats)
        {
            if (CharacterStatsLayout.ModeBuckets.Length > 0)
                return CharacterStatsLayout.ModeBuckets.Sum(bucket =>
                {
                    var modeStats = bucket.Property.GetValue(stats);
                    return modeStats == null ? 0 : ReadInt32(bucket.Accessors.TotalWins, modeStats);
                });

            return ReadInt32(CharacterStatsLayout.FlatAccessors.TotalWins, stats);
        }

        private static CharacterStatsAccessor BuildCharacterStatsLayout()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            var allProps = typeof(CharacterStats).GetProperties(flags)
                .Where(static prop => prop.GetIndexParameters().Length == 0 && prop.GetMethod is { IsPublic: true })
                .ToArray();

            var writableProps = allProps
                .Where(static prop => prop.Name != nameof(CharacterStats.Id) && prop.SetMethod is { IsPublic: true })
                .ToArray();

            var modeBuckets = new List<ModeBucketDescriptor>();
            var bucketsByType = new Dictionary<Type, ModeBucketDescriptor>();

            foreach (var prop in allProps)
            {
                var propType = prop.PropertyType;
                if (!propType.IsClass || propType == typeof(string) || propType == typeof(List<BadgeStats>))
                    continue;

                if (!TryBuildBucketAccessors(propType, out var accessors))
                    continue;

                var typeProps = propType.GetProperties(flags)
                    .Where(static p =>
                        p.GetIndexParameters().Length == 0 &&
                        p is { GetMethod.IsPublic: true, SetMethod.IsPublic: true })
                    .ToArray();

                var descriptor = new ModeBucketDescriptor(prop, propType, accessors, typeProps);
                modeBuckets.Add(descriptor);
                bucketsByType.TryAdd(propType, descriptor);
            }

            TryBuildBucketAccessors(typeof(CharacterStats), out var flatAccessors);

            return new(writableProps, [.. modeBuckets], bucketsByType, flatAccessors);
        }

        private static bool TryBuildBucketAccessors(Type targetType, out StatsBucketAccessors accessors)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            var totalWins = targetType.GetProperty("TotalWins", flags);
            var totalLosses = targetType.GetProperty("TotalLosses", flags);
            var fastestWinTime = targetType.GetProperty("FastestWinTime", flags);
            var bestWinStreak = targetType.GetProperty("BestWinStreak", flags);
            var currentWinStreak = targetType.GetProperty("CurrentWinStreak", flags);

            if (totalWins?.PropertyType != typeof(int) ||
                totalLosses?.PropertyType != typeof(int) ||
                fastestWinTime?.PropertyType != typeof(long) ||
                bestWinStreak?.PropertyType != typeof(long) ||
                currentWinStreak?.PropertyType != typeof(long))
            {
                accessors = default;
                return false;
            }

            accessors = new(totalWins, totalLosses, fastestWinTime, bestWinStreak, currentWinStreak);
            return true;
        }

        private static bool HasAnyBucketProgress(object target, StatsBucketAccessors accessors)
        {
            return ReadInt32(accessors.TotalWins, target) > 0 ||
                   ReadInt32(accessors.TotalLosses, target) > 0 ||
                   ReadInt64(accessors.FastestWinTime, target) >= 0 ||
                   ReadInt64(accessors.BestWinStreak, target) > 0 ||
                   ReadInt64(accessors.CurrentWinStreak, target) > 0;
        }

        private static object? CloneModeStats(object source, ModeBucketDescriptor descriptor)
        {
            var clone = Activator.CreateInstance(descriptor.BucketType);
            if (clone == null)
                return null;

            foreach (var prop in descriptor.WritableProperties)
            {
                var value = prop.GetValue(source);
                if (value == null)
                {
                    if (prop.PropertyType == typeof(List<BadgeStats>))
                        prop.SetValue(clone, new List<BadgeStats>());
                    continue;
                }

                if (prop.PropertyType == typeof(List<BadgeStats>))
                {
                    prop.SetValue(clone, CloneBadgeList((List<BadgeStats>)value));
                    continue;
                }

                prop.SetValue(clone, value);
            }

            return clone;
        }

        private static List<BadgeStats> CloneBadgeList(List<BadgeStats> badges)
        {
            return
            [
                .. badges.Select(static badge => new BadgeStats
                {
                    Id = badge.Id,
                    Count = badge.Count,
                    Rarity = badge.Rarity,
                }),
            ];
        }

        private static int ReadInt32(PropertyInfo? prop, object target)
        {
            return prop?.GetValue(target) is int value ? value : 0;
        }

        private static long ReadInt64(PropertyInfo? prop, object target)
        {
            return prop?.GetValue(target) is long value ? value : -1L;
        }

        private readonly record struct StatsBucketAccessors(
            PropertyInfo? TotalWins,
            PropertyInfo? TotalLosses,
            PropertyInfo? FastestWinTime,
            PropertyInfo? BestWinStreak,
            PropertyInfo? CurrentWinStreak);

        private sealed record ModeBucketDescriptor(
            PropertyInfo Property,
            Type BucketType,
            StatsBucketAccessors Accessors,
            PropertyInfo[] WritableProperties);

        private sealed record CharacterStatsAccessor(
            PropertyInfo[] WritableProperties,
            ModeBucketDescriptor[] ModeBuckets,
            Dictionary<Type, ModeBucketDescriptor> ModeBucketsByType,
            StatsBucketAccessors FlatAccessors);
    }
}
