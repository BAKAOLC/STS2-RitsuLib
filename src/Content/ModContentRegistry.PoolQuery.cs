namespace STS2RitsuLib.Content
{
    public sealed partial class ModContentRegistry
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns model types owned by <paramref name="modId" /> and registered in
        ///         <paramref name="poolType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回由 <paramref name="modId" /> 拥有且已注册到 <paramref name="poolType" /> 的模型类型。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID to filter by (case-insensitive).</para>
        ///     <para xml:lang="zh-CN">用于筛选的所属模组 ID（不区分大小写）。</para>
        /// </param>
        /// <param name="poolType">
        ///     <para xml:lang="en">The exact target pool CLR type to query.</para>
        ///     <para xml:lang="zh-CN">要查询的目标池精确 CLR 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A snapshot list of distinct registered model types matching both <paramref name="modId" /> and <paramref name="poolType" />.</para>
        ///     <para xml:lang="zh-CN">同时匹配 <paramref name="modId" /> 与 <paramref name="poolType" /> 的去重已注册模型类型快照列表。</para>
        /// </returns>
        public static IReadOnlyList<Type> GetRegisteredModelsInPool(string modId, Type poolType)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentNullException.ThrowIfNull(poolType);

            lock (SyncRoot)
            {
                return
                [
                    .. RegisteredPoolContent
                        .Where(e => e.PoolType == poolType &&
                                    TryGetOwnerModId(e.ModelType, out var oid) &&
                                    string.Equals(oid, modId, StringComparison.OrdinalIgnoreCase))
                        .Select(static e => e.ModelType)
                        .Distinct(),
                ];
            }
        }
    }
}
