using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Scaffolding.Content;

namespace STS2RitsuLib.Timeline
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Maps epoch IDs to card and relic CLR types gated by those epochs. Content-pack flows such as
    ///         <see cref="TimelineColumnPackEntry{TStory}" /> populate the registry, and pack-declared unlock epoch templates
    ///         consume it. Potion gating is registered directly with
    ///         <see cref="Unlocks.ModUnlockRegistry.RequireEpoch(Type,string)" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将历史节点 ID 映射到受其限制的卡牌和遗物 CLR 类型。<see cref="TimelineColumnPackEntry{TStory}" /> 等
    ///         内容包流程会填充此注册表，再由内容包声明的解锁历史节点模板使用。药水的历史节点限制则直接通过
    ///         <see cref="Unlocks.ModUnlockRegistry.RequireEpoch(Type,string)" /> 注册。
    ///     </para>
    /// </summary>
    public static class ModEpochGatedContentRegistry
    {
        private static readonly Lock SyncRoot = new();

        private static readonly Dictionary<string, EpochGatedContentEntry> ByEpochId =
            new(StringComparer.Ordinal);

        private static bool _isFrozen;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether gated-content registration has been frozen and no longer accepts new entries.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取受限内容注册是否已被冻结且不再接受新条目。</para>
        /// </summary>
        public static bool IsFrozen
        {
            get
            {
                lock (SyncRoot)
                {
                    return _isFrozen;
                }
            }
        }

        internal static void FreezeRegistrations(string reason)
        {
            lock (SyncRoot)
            {
                if (_isFrozen)
                    return;

                _isFrozen = true;
            }
        }

        internal static void ValidateFrozenModelReferences()
        {
            EpochGatedContentEntry[] entries;
            lock (SyncRoot)
            {
                entries = [.. ByEpochId.Values];
            }

            foreach (var entry in entries)
            {
                foreach (var type in entry.CardTypes)
                    RegistrationFreezeDiagnostics.WarnMissingModelType(
                        "EpochGatedContent",
                        entry.ModId,
                        "epoch-gated card",
                        type,
                        typeof(CardModel));

                foreach (var type in entry.RelicTypes)
                    RegistrationFreezeDiagnostics.WarnMissingModelType(
                        "EpochGatedContent",
                        entry.ModId,
                        "epoch-gated relic",
                        type,
                        typeof(RelicModel));
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers the model types gated by the unique <paramref name="epochId" />. At least one card or relic type is
        ///         required.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册受唯一 <paramref name="epochId" /> 限制的模型类型。必须至少提供一个卡牌或遗物类型。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Non-empty ID of the mod registering the gated content.</para>
        ///     <para xml:lang="zh-CN">注册此受限内容的模组非空 ID。</para>
        /// </param>
        /// <param name="epochId">
        ///     <para xml:lang="en">Non-empty unique epoch ID that gates the supplied model types.</para>
        ///     <para xml:lang="zh-CN">限制所提供模型类型的唯一非空历史节点 ID。</para>
        /// </param>
        /// <param name="cardTypes">
        ///     <para xml:lang="en">
        ///         Optional list of distinct closed concrete <see cref="CardModel" /> subtypes gated by
        ///         <paramref name="epochId" />, or <see langword="null" /> if no cards are gated.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         受 <paramref name="epochId" /> 限制的非重复封闭具体 <see cref="CardModel" /> 子类型列表；若无受限卡牌，
        ///         可为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <param name="relicTypes">
        ///     <para xml:lang="en">
        ///         Optional list of distinct closed concrete <see cref="RelicModel" /> subtypes gated by
        ///         <paramref name="epochId" />, or <see langword="null" /> if no relics are gated.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         受 <paramref name="epochId" /> 限制的非重复封闭具体 <see cref="RelicModel" /> 子类型列表；若无受限遗物，
        ///         可为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="modId" /> or <paramref name="epochId" /> is <see langword="null" />, empty, or
        ///         whitespace; both <paramref name="cardTypes" /> and <paramref name="relicTypes" /> are empty; or any
        ///         supplied type is invalid or duplicated.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="modId" /> 或 <paramref name="epochId" /> 为 <see langword="null" />、空字符串或仅含空白
        ///         字符；<paramref name="cardTypes" /> 与 <paramref name="relicTypes" /> 均为空；或提供的任一类型无效或重复。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Registration has been frozen, or gated content was already registered for <paramref name="epochId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册已被冻结，或已为 <paramref name="epochId" /> 注册过受限内容。
        ///     </para>
        /// </exception>
        public static void Register(string modId, string epochId, IReadOnlyList<Type>? cardTypes,
            IReadOnlyList<Type>? relicTypes)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(epochId);

            var cards = SnapshotTypes<CardModel>(cardTypes, nameof(cardTypes));
            var relics = SnapshotTypes<RelicModel>(relicTypes, nameof(relicTypes));
            if (cards.Count == 0 && relics.Count == 0)
                throw new ArgumentException(
                    $"Gated content for epoch '{epochId}' must include at least one card or relic type.",
                    nameof(cardTypes));

            lock (SyncRoot)
            {
                EnsureMutable($"register gated content for epoch '{epochId}'");
                if (ByEpochId.ContainsKey(epochId))
                    throw new InvalidOperationException(
                        $"Epoch gated content was already registered for id '{epochId}'.");

                ByEpochId[epochId] = new(modId, cards, relics);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether a content pack registered gated types for <paramref name="epochId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回内容包是否为 <paramref name="epochId" /> 注册了受限类型。</para>
        /// </summary>
        /// <param name="epochId">
        ///     <para xml:lang="en">Non-empty epoch ID to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的非空历史节点 ID。</para>
        /// </param>
        /// <param name="entry">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the registered
        ///         <see cref="EpochGatedContentEntry" /> snapshot; otherwise <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收已注册的 <see cref="EpochGatedContentEntry" /> 快照；否则为
        ///         <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if gated content is registered for <paramref name="epochId" />; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若已为 <paramref name="epochId" /> 注册受限内容则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="epochId" /> is <see langword="null" />, empty, or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="epochId" /> 为 <see langword="null" />、空字符串或仅含空白字符。
        ///     </para>
        /// </exception>
        public static bool TryGet(string epochId, out EpochGatedContentEntry entry)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(epochId);

            lock (SyncRoot)
            {
                return ByEpochId.TryGetValue(epochId, out entry!);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves the <see cref="CardModel" /> instances gated by an epoch ID.</para>
        ///     <para xml:lang="zh-CN">解析受指定历史节点 ID 限制的 <see cref="CardModel" /> 实例。</para>
        /// </summary>
        /// <param name="epochId">
        ///     <para xml:lang="en">Non-empty epoch ID whose gated card models should be resolved.</para>
        ///     <para xml:lang="zh-CN">要解析受限卡牌模型的非空历史节点 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resolved <see cref="CardModel" /> instances in registration order, or an empty list if no entry is
        ///         registered for <paramref name="epochId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按注册顺序解析出的 <see cref="CardModel" /> 实例列表；若未为 <paramref name="epochId" /> 注册条目，则返回空列表。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="epochId" /> is <see langword="null" />, empty, or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="epochId" /> 为 <see langword="null" />、空字符串或仅含空白字符。
        ///     </para>
        /// </exception>
        public static IReadOnlyList<CardModel> ResolveCards(string epochId)
        {
            if (!TryGet(epochId, out var entry))
                return [];

            return
            [
                .. entry.CardTypes
                    .Select(type => ModelDb.GetById<CardModel>(ModelDb.GetId(type))),
            ];
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves the <see cref="RelicModel" /> instances gated by an epoch ID.</para>
        ///     <para xml:lang="zh-CN">解析受指定历史节点 ID 限制的 <see cref="RelicModel" /> 实例。</para>
        /// </summary>
        /// <param name="epochId">
        ///     <para xml:lang="en">Non-empty epoch ID whose gated relic models should be resolved.</para>
        ///     <para xml:lang="zh-CN">要解析受限遗物模型的非空历史节点 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resolved <see cref="RelicModel" /> instances in registration order, or an empty list if no entry is
        ///         registered for <paramref name="epochId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按注册顺序解析出的 <see cref="RelicModel" /> 实例列表；若未为 <paramref name="epochId" /> 注册条目，则返回空列表。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="epochId" /> is <see langword="null" />, empty, or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="epochId" /> 为 <see langword="null" />、空字符串或仅含空白字符。
        ///     </para>
        /// </exception>
        public static IReadOnlyList<RelicModel> ResolveRelics(string epochId)
        {
            if (!TryGet(epochId, out var entry))
                return [];

            return
            [
                .. entry.RelicTypes
                    .Select(type => ModelDb.GetById<RelicModel>(ModelDb.GetId(type))),
            ];
        }

        private static void EnsureMutable(string operation)
        {
            if (!_isFrozen)
                return;

            throw new InvalidOperationException(
                $"Cannot {operation} after epoch gated content registration has been frozen.");
        }

        private static IReadOnlyList<Type> SnapshotTypes<TModel>(
            IReadOnlyList<Type>? types,
            string paramName)
            where TModel : AbstractModel
        {
            if (types == null || types.Count == 0)
                return Array.AsReadOnly(Array.Empty<Type>());

            var snapshot = types.ToArray();
            var seen = new HashSet<Type>();
            foreach (var type in snapshot)
            {
                if (type == null || type.IsAbstract || type.IsInterface || type.ContainsGenericParameters ||
                    !typeof(TModel).IsAssignableFrom(type))
                    throw new ArgumentException(
                        $"Type '{type?.FullName ?? "<null>"}' must be a closed concrete " +
                        $"{typeof(TModel).Name} subtype.",
                        paramName);
                if (!seen.Add(type))
                    throw new ArgumentException(
                        $"Type '{type.FullName}' is listed more than once.",
                        paramName);
            }

            return Array.AsReadOnly(snapshot);
        }

        /// <summary>
        ///     <para xml:lang="en">Contains a snapshot of the types registered for one epoch by its owning mod.</para>
        ///     <para xml:lang="zh-CN">包含所属模组为一个历史节点注册的受限类型快照。</para>
        /// </summary>
        /// <param name="ModId">
        ///     <para xml:lang="en">ID of the mod that registered the gated content.</para>
        ///     <para xml:lang="zh-CN">注册此受限内容的所属模组 ID。</para>
        /// </param>
        /// <param name="CardTypes">
        ///     <para xml:lang="en">Read-only snapshot of gated <see cref="CardModel" /> CLR types.</para>
        ///     <para xml:lang="zh-CN">受限 <see cref="CardModel" /> CLR 类型的只读快照。</para>
        /// </param>
        /// <param name="RelicTypes">
        ///     <para xml:lang="en">Read-only snapshot of gated <see cref="RelicModel" /> CLR types.</para>
        ///     <para xml:lang="zh-CN">受限 <see cref="RelicModel" /> CLR 类型的只读快照。</para>
        /// </param>
        public sealed record EpochGatedContentEntry(
            string ModId,
            IReadOnlyList<Type> CardTypes,
            IReadOnlyList<Type> RelicTypes);
    }
}
