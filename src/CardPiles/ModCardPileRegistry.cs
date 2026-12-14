using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using STS2RitsuLib.Content;
using STS2RitsuLib.Utils;
using Logger = MegaCrit.Sts2.Core.Logging.Logger;

namespace STS2RitsuLib.CardPiles
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Registers custom card piles for one mod and resolves their definitions and dynamic
    ///         <see cref="PileType" /> values.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为单个模组注册自定义牌堆，并解析其定义与动态 <see cref="PileType" /> 值。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         A single global <see cref="DynamicEnumValueMinter{TEnum}" /> reserves the high value band
    ///         (<c>[0x4000_0000, 0x7FFF_FFFF]</c>). Registrations are shared process-wide and freeze before
    ///         model initialization.
    ///     </para>
    ///     <para xml:lang="en">
    ///         Use <see cref="For" /> with the owning mod ID. Definitions remain available to global lookup by
    ///         pile ID or dynamic value.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         单个全局 <see cref="DynamicEnumValueMinter{TEnum}" /> 会保留高值区间
    ///         （<c>[0x4000_0000, 0x7FFF_FFFF]</c>）。注册信息在进程内共享，并会在模型初始化前冻结。
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         使用 <see cref="For" /> 和所属模组 ID 获取注册表。定义仍可通过牌堆 ID 或动态值进行全局查找。
    ///     </para>
    /// </remarks>
    public sealed class ModCardPileRegistry
    {
        private static readonly Lock SyncRoot = new();

        private static readonly Dictionary<string, ModCardPileRegistry> Registries =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, ModCardPileDefinition> Definitions =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<PileType, ModCardPileDefinition> DefinitionsByPileType = [];

        private static ModCardPileDefinition[] _combatDefinitionsSnapshot = [];
        private static ModCardPileDefinition[] _definitionsSnapshot = [];
        private static bool _hasAnyExtraHandPiles;

        private readonly Logger _logger;
        private readonly string _modId;
        private string? _freezeReason;

        private ModCardPileRegistry(string modId)
        {
            _modId = modId;
            _logger = RitsuLibFramework.CreateLogger(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets whether card-pile registration has been frozen.</para>
        ///     <para xml:lang="zh-CN">获取牌堆注册是否已冻结。</para>
        /// </summary>
        public static bool IsFrozen { get; private set; }

        internal static bool HasAnyExtraHandPiles => Volatile.Read(ref _hasAnyExtraHandPiles);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the registry for <paramref name="modId" />, creating it on first use. Lookup trims surrounding
        ///         whitespace and matches case-insensitively.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="modId" /> 对应的注册表，并在首次使用时创建。查找会忽略首尾空白且不区分大小写。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The card-pile registry associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的牌堆注册表。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="modId" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="modId" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="modId" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="modId" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static ModCardPileRegistry For(string modId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            modId = modId.Trim();

            lock (SyncRoot)
            {
                if (Registries.TryGetValue(modId, out var existing))
                    return existing;

                var created = new ModCardPileRegistry(modId);
                Registries[modId] = created;
                return created;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Freezes card-pile registration for the remainder of the process.</para>
        ///     <para xml:lang="zh-CN">在当前进程的剩余生命周期内冻结牌堆注册。</para>
        /// </summary>
        /// <param name="reason">
        ///     <para xml:lang="en">The reason reported in logs and late-registration errors.</para>
        ///     <para xml:lang="zh-CN">写入日志和延迟注册错误的原因。</para>
        /// </param>
        internal static void FreezeRegistrations(string reason)
        {
            ModCardPileRegistry[] snapshot;
            lock (SyncRoot)
            {
                if (IsFrozen)
                    return;

                IsFrozen = true;
                foreach (var registry in Registries.Values)
                    registry._freezeReason = reason;

                snapshot = [.. Registries.Values];
            }

            foreach (var registry in snapshot)
                registry._logger.Info($"[CardPiles] Pile registration is now frozen ({reason}).");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a card pile owned by this registry's mod. Repeating the same local stem for the
        ///         same mod returns the existing definition.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册由此注册表所属模组拥有的牌堆。同一模组重复注册相同本地名称时返回现有定义。
        ///     </para>
        /// </summary>
        /// <param name="localStem">
        ///     <para xml:lang="en">The identifier local to the owning mod.</para>
        ///     <para xml:lang="zh-CN">所属模组内的本地标识符。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">The pile configuration.</para>
        ///     <para xml:lang="zh-CN">牌堆配置。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly registered or existing definition for the qualified pile ID.</para>
        ///     <para xml:lang="zh-CN">该限定牌堆 ID 对应的新注册定义或现有定义。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="localStem" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="localStem" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="localStem" /> or <paramref name="spec" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="localStem" /> 或 <paramref name="spec" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Registration has already been frozen, the qualified ID is owned by another mod, or its dynamic
        ///         <see cref="PileType" /> collides with a different ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册已冻结、该限定 ID 已被其他模组拥有，或其动态 <see cref="PileType" /> 与另一 ID 发生冲突。
        ///     </para>
        /// </exception>
        public ModCardPileDefinition RegisterOwned(string localStem, ModCardPileSpec spec)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(localStem);
            ArgumentNullException.ThrowIfNull(spec);

            var id = ModContentRegistry.GetQualifiedCardPileId(_modId, localStem);
            return RegisterCore(id, spec);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a card pile with a global ID. Prefer <see cref="RegisterOwned" /> for mod-qualified
        ///         IDs. Repeating the same ID for the same mod returns the existing definition.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用全局 ID 注册牌堆。需要模组限定 ID 时优先使用 <see cref="RegisterOwned" />。同一模组重复注册相同
        ///         ID 时返回现有定义。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The global pile ID. Cross-mod ownership conflicts are rejected.</para>
        ///     <para xml:lang="zh-CN">全局牌堆 ID。不同模组间的所有权冲突会被拒绝。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">The pile configuration.</para>
        ///     <para xml:lang="zh-CN">牌堆配置。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly registered or existing definition for <paramref name="id" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 对应的新注册定义或现有定义。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="id" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="id" /> or <paramref name="spec" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 或 <paramref name="spec" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Registration has already been frozen, <paramref name="id" /> is owned by another mod, or its dynamic
        ///         <see cref="PileType" /> collides with a different ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册已冻结、<paramref name="id" /> 已被其他模组拥有，或其动态 <see cref="PileType" /> 与另一 ID 发生冲突。
        ///     </para>
        /// </exception>
        public ModCardPileDefinition Register(string id, ModCardPileSpec spec)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentNullException.ThrowIfNull(spec);

            return RegisterCore(id, spec);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to get a registered definition by pile ID.</para>
        ///     <para xml:lang="zh-CN">尝试按牌堆 ID 获取已注册定义。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The pile ID to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的牌堆 ID。</para>
        /// </param>
        /// <param name="definition">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, the registered definition; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时为已注册的定义；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a definition is registered for <paramref name="id" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果存在 <paramref name="id" /> 对应的已注册定义，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="id" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="id" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static bool TryGet(string id, out ModCardPileDefinition definition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

            lock (SyncRoot)
            {
                return Definitions.TryGetValue(NormalizeId(id), out definition!);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the registered definition for <paramref name="id" />.</para>
        ///     <para xml:lang="zh-CN">获取 <paramref name="id" /> 的已注册定义。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The registered pile ID to retrieve.</para>
        ///     <para xml:lang="zh-CN">要获取的已注册牌堆 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The registered mod card-pile definition.</para>
        ///     <para xml:lang="zh-CN">已注册的模组牌堆定义。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="id" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="id" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en">No card pile is registered for <paramref name="id" />.</para>
        ///     <para xml:lang="zh-CN">未找到 <paramref name="id" /> 对应的已注册牌堆。</para>
        /// </exception>
        public static ModCardPileDefinition Get(string id)
        {
            return TryGet(id, out var definition)
                ? definition
                : throw new KeyNotFoundException($"Card pile '{NormalizeId(id)}' is not registered.");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the registered mod card-pile definition represented by a <see cref="PileType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <see cref="PileType" /> 所表示的已注册模组牌堆定义。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The dynamic card-pile value to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的动态牌堆值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The registered mod card-pile definition.</para>
        ///     <para xml:lang="zh-CN">已注册的模组牌堆定义。</para>
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en"><paramref name="value" /> is not a registered mod card pile.</para>
        ///     <para xml:lang="zh-CN"><paramref name="value" /> 不是已注册的模组牌堆。</para>
        /// </exception>
        public static ModCardPileDefinition Get(PileType value)
        {
            return TryGetByPileType(value, out var definition)
                ? definition
                : throw new KeyNotFoundException(
                    $"PileType '0x{(int)value:X8}' is not a registered mod card pile.");
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to get the ID of the mod that registered <paramref name="pileId" />.</para>
        ///     <para xml:lang="zh-CN">尝试获取注册 <paramref name="pileId" /> 的模组 ID。</para>
        /// </summary>
        /// <param name="pileId">
        ///     <para xml:lang="en">The pile ID to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的牌堆 ID。</para>
        /// </param>
        /// <param name="modId">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, the owning mod ID; otherwise,
        ///         <see cref="string.Empty" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时为所属模组 ID；否则为 <see cref="string.Empty" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="pileId" /> is registered; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果 <paramref name="pileId" /> 已注册，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="pileId" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="pileId" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="pileId" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="pileId" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static bool TryGetOwnerModId(string pileId, out string modId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pileId);

            lock (SyncRoot)
            {
                if (Definitions.TryGetValue(NormalizeId(pileId), out var def))
                {
                    modId = def.ModId;
                    return true;
                }
            }

            modId = string.Empty;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to get the registered definition represented by <paramref name="value" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试获取 <paramref name="value" /> 所表示的已注册定义。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The dynamic <see cref="PileType" /> value to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态 <see cref="PileType" /> 值。</para>
        /// </param>
        /// <param name="definition">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, the registered definition; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时为已注册定义；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="value" /> belongs to a registered mod pile; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果 <paramref name="value" /> 属于已注册的模组牌堆，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetByPileType(PileType value, out ModCardPileDefinition definition)
        {
            lock (SyncRoot)
            {
                return DefinitionsByPileType.TryGetValue(value, out definition!);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether <paramref name="value" /> represents a registered mod card pile.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="value" /> 是否表示已注册的模组牌堆。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The <see cref="PileType" /> value to check.</para>
        ///     <para xml:lang="zh-CN">要检查的 <see cref="PileType" /> 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="value" /> represents a registered mod pile; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果 <paramref name="value" /> 表示已注册的模组牌堆，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool IsModPileType(PileType value)
        {
            lock (SyncRoot)
            {
                return DefinitionsByPileType.ContainsKey(value);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the deterministic <see cref="PileType" /> for <paramref name="id" />. The ID does
        ///         not need to be registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="id" /> 对应的确定性 <see cref="PileType" />。该 ID 无需已注册。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The non-blank pile ID.</para>
        ///     <para xml:lang="zh-CN">非空白的牌堆 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The deterministic <see cref="PileType" /> value assigned to <paramref name="id" />.</para>
        ///     <para xml:lang="zh-CN">分配给 <paramref name="id" /> 的确定性 <see cref="PileType" /> 值。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="id" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="id" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en"><paramref name="id" /> collides with a different ID's deterministic runtime value.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 与另一 ID 的确定性运行时值发生冲突。</para>
        /// </exception>
        public static PileType GetPileType(string id)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            return DynamicEnumValueRegistry<PileType>.GetValue(id);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to return the deterministic <see cref="PileType" /> for <paramref name="id" />. The ID
        ///         does not need to be registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试返回 <paramref name="id" /> 对应的确定性 <see cref="PileType" />。该 ID 无需已注册。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The non-blank pile ID.</para>
        ///     <para xml:lang="zh-CN">非空白的牌堆 ID。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, the deterministic <see cref="PileType" /> value;
        ///         otherwise, <c>default</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时为确定性 <see cref="PileType" /> 值；否则为 <c>default</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the value was obtained without a hash collision; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">未发生哈希冲突并成功获取值时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="id" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="id" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static bool TryGetPileType(string id, out PileType value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            try
            {
                value = DynamicEnumValueRegistry<PileType>.GetValue(id);
                return true;
            }
            catch (InvalidOperationException)
            {
                value = default;
                return false;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to resolve a registered pile ID, vanilla <see cref="PileType" /> name, or deterministic
        ///         dynamic value. Registered pile IDs take precedence.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试解析已注册牌堆 ID、原版 <see cref="PileType" /> 名称或确定性动态值。已注册牌堆 ID 优先。
        ///     </para>
        /// </summary>
        /// <param name="idOrEnumName">
        ///     <para xml:lang="en">A registered pile ID, vanilla <see cref="PileType" /> name, or unregistered pile ID.</para>
        ///     <para xml:lang="zh-CN">已注册牌堆 ID、原版 <see cref="PileType" /> 名称或未注册的牌堆 ID。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, the resolved <see cref="PileType" /> value;
        ///         otherwise, <c>default</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时为解析得到的 <see cref="PileType" /> 值；否则为 <c>default</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="idOrEnumName" /> resolved to a <see cref="PileType" />;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">成功解析出 <see cref="PileType" /> 时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="idOrEnumName" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="idOrEnumName" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="idOrEnumName" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="idOrEnumName" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static bool TryResolvePileType(string idOrEnumName, out PileType value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(idOrEnumName);

            if (!TryGet(idOrEnumName, out var definition))
                return Enum.TryParse(idOrEnumName.Trim(), true, out value) || TryGetPileType(idOrEnumName, out value);
            value = definition.PileType;
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to get the registered pile ID represented by <paramref name="value" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试获取 <paramref name="value" /> 所表示的已注册牌堆 ID。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The dynamic <see cref="PileType" /> value to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态 <see cref="PileType" /> 值。</para>
        /// </param>
        /// <param name="id">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, the registered pile ID; otherwise,
        ///         <see cref="string.Empty" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时为已注册的牌堆 ID；否则为 <see cref="string.Empty" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="value" /> belongs to a registered mod pile; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果 <paramref name="value" /> 属于已注册的模组牌堆，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetId(PileType value, out string id)
        {
            lock (SyncRoot)
            {
                if (DefinitionsByPileType.TryGetValue(value, out var def))
                {
                    id = def.Id;
                    return true;
                }
            }

            id = string.Empty;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a hover tip for the registered pile with the specified ID.</para>
        ///     <para xml:lang="zh-CN">为指定 ID 的已注册牌堆创建悬停提示。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The registered pile ID.</para>
        ///     <para xml:lang="zh-CN">已注册牌堆 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A hover tip using the registered pile's presentation metadata.</para>
        ///     <para xml:lang="zh-CN">使用该已注册牌堆展示元数据构建的悬停提示。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="id" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="id" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en">No card pile is registered for <paramref name="id" />.</para>
        ///     <para xml:lang="zh-CN">未找到 <paramref name="id" /> 对应的已注册牌堆。</para>
        /// </exception>
        public static HoverTip CreateHoverTip(string id)
        {
            return !TryGet(id, out var definition)
                ? throw new KeyNotFoundException($"Card pile '{NormalizeId(id)}' is not registered.")
                : ModCardPileHoverTipFactory.Create(definition);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="HoverTip" /> for the registered mod card pile represented by
        ///         <paramref name="value" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="value" /> 所表示的已注册模组牌堆创建 <see cref="HoverTip" />。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The dynamic card-pile value to present.</para>
        ///     <para xml:lang="zh-CN">要显示的动态牌堆值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A hover tip using the registered pile presentation.</para>
        ///     <para xml:lang="zh-CN">使用已注册牌堆展示信息构建的悬停提示。</para>
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en"><paramref name="value" /> is not a registered mod card pile.</para>
        ///     <para xml:lang="zh-CN"><paramref name="value" /> 不是已注册的模组牌堆。</para>
        /// </exception>
        public static HoverTip CreateHoverTip(PileType value)
        {
            return ModCardPileHoverTipFactory.Create(Get(value));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a snapshot of all registered definitions ordered by ID using ordinal comparison.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回所有已注册定义的快照，并按 ID 使用序号比较排序。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A copied array containing all registered definitions ordered by ID.</para>
        ///     <para xml:lang="zh-CN">按 ID 排序的所有已注册定义数组副本。</para>
        /// </returns>
        public static ModCardPileDefinition[] GetDefinitionsSnapshot()
        {
            return [.. Volatile.Read(ref _definitionsSnapshot)];
        }

        internal static ModCardPileDefinition[] GetCombatDefinitionsSnapshot()
        {
            return Volatile.Read(ref _combatDefinitionsSnapshot);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns definitions that use <paramref name="style" />, ordered by ID using ordinal
        ///         comparison.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回使用 <paramref name="style" /> 的定义，并按 ID 使用序号比较排序。
        ///     </para>
        /// </summary>
        /// <param name="style">
        ///     <para xml:lang="en">The UI style to filter by.</para>
        ///     <para xml:lang="zh-CN">用于筛选的界面样式。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An array of matching definitions ordered by ID.</para>
        ///     <para xml:lang="zh-CN">按 ID 排序的匹配定义数组。</para>
        /// </returns>
        internal static ModCardPileDefinition[] GetDefinitionsByStyle(ModCardPileUiStyle style)
        {
            lock (SyncRoot)
            {
                return
                [
                    .. Definitions.Values
                        .Where(def => def.Style == style)
                        .OrderBy(def => def.Id, StringComparer.Ordinal),
                ];
            }
        }

        private ModCardPileDefinition RegisterCore(string id, ModCardPileSpec spec)
        {
            EnsureMutable("register card piles");

            var normalizedId = NormalizeId(id);
            var pileType = DynamicEnumValueRegistry<PileType>.Register(_modId, normalizedId).Value;

            var definition = new ModCardPileDefinition(
                _modId,
                normalizedId,
                pileType,
                spec.Scope,
                spec.Style,
                spec.Anchor,
                spec.IconPath,
                spec.Hotkeys,
                spec.CardShouldBeVisible
                || spec is
                {
                    Style: ModCardPileUiStyle.ExtraHand,
                    ExtraHand.AllowCardPlay: true,
                },
                spec.OnOpen,
                spec.HoverTipScreenOffset,
                spec.HoverTipPlacement,
                spec.VisibleWhen,
                spec.FlightTargetPositionResolver,
                spec.FlightStartPositionResolver,
                spec.View,
                spec.ExtraHand);

            lock (SyncRoot)
            {
                EnsureMutable("register card piles");

                if (Definitions.TryGetValue(normalizedId, out var existing))
                {
                    if (!ReferenceEquals(existing.ModId, definition.ModId)
                        && !StringComparer.OrdinalIgnoreCase.Equals(existing.ModId, definition.ModId))
                        throw new InvalidOperationException(
                            $"Card pile '{normalizedId}' is already registered by mod '{existing.ModId}'; "
                            + $"mod '{definition.ModId}' cannot re-register it.");

                    return existing;
                }

                Definitions[normalizedId] = definition;
                DefinitionsByPileType[pileType] = definition;
                RebuildDefinitionSnapshotsLocked();
            }

            _logger.Info($"[CardPiles] Registered pile: {normalizedId} (PileType=0x{(int)pileType:X8}, "
                         + $"Style={spec.Style}, Scope={spec.Scope})");
            return definition;
        }

        private static void RebuildDefinitionSnapshotsLocked()
        {
            var definitions = Definitions.Values
                .OrderBy(definition => definition.Id, StringComparer.Ordinal)
                .ToArray();
            Volatile.Write(ref _definitionsSnapshot, definitions);
            Volatile.Write(ref _combatDefinitionsSnapshot,
                [.. definitions.Where(definition => definition.Scope == ModCardPileScope.CombatOnly)]);
            Volatile.Write(ref _hasAnyExtraHandPiles,
                definitions.Any(static definition => definition.Style == ModCardPileUiStyle.ExtraHand));
        }

        private void EnsureMutable(string operation)
        {
            if (!IsFrozen)
                return;

            throw new InvalidOperationException(
                $"Cannot {operation} after pile registration has been frozen ({_freezeReason ?? "unknown"}). "
                + "Register piles from your mod initializer before model initialization.");
        }

        // The registry dictionaries use StringComparer.OrdinalIgnoreCase so we do not force a case here —
        // RegisterOwned emits the canonical uppercase form (MODID_CARDPILE_LOCAL) via
        // ModContentRegistry.GetQualifiedCardPileId and Register(string, ...) preserves whatever shape
        // the caller chose. Loc keys use the same id string (vanilla `DRAW_PILE.title` style in static_hover_tips).
        private static string NormalizeId(string id)
        {
            return id.Trim();
        }
    }
}
