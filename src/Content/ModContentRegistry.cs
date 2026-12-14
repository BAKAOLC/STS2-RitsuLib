using System.Reflection;
using System.Text.RegularExpressions;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Content.Patches;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Content;
#if STS2_AT_LEAST_0_113_0
using RegisteredSingletonModel = MegaCrit.Sts2.Core.Models.RunModel;

#else
using RegisteredSingletonModel = MegaCrit.Sts2.Core.Models.SingletonModel;
#endif

namespace STS2RitsuLib.Content
{
    /// <summary>
    ///     <para xml:lang="en">Indicates whether <see cref="ModContentRegistry" /> still accepts registrations.</para>
    ///     <para xml:lang="zh-CN">指示 <see cref="ModContentRegistry" /> 是否仍接受注册。</para>
    /// </summary>
    public enum ContentRegistrationState
    {
        /// <summary>
        ///     <para xml:lang="en">Registrations are still accepted.</para>
        ///     <para xml:lang="zh-CN">仍可进行注册。</para>
        /// </summary>
        Open = 0,

        /// <summary>
        ///     <para xml:lang="en">Registrations are frozen, and further registration attempts throw.</para>
        ///     <para xml:lang="zh-CN">注册已冻结，继续尝试注册将抛出异常。</para>
        /// </summary>
        Frozen = 1,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a per-mod registry for pool models, standalone models, act-scoped content, and stable public-entry
    ///         overrides used by the patched <see cref="ModelDb" /> identity system.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供按模组隔离的注册表，用于注册池模型、独立模型、阶段作用域内容，以及供修补后的
    ///         <see cref="ModelDb" /> 身份系统使用的稳定公共条目覆盖。
    ///     </para>
    /// </summary>
    public sealed partial class ModContentRegistry
    {
        private static readonly Lock SyncRoot = new();

        private static readonly Dictionary<string, ModContentRegistry> Registries =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<Type, string> FixedPublicEntryOverrides = [];

        private static readonly HashSet<(Type PoolType, Type ModelType)> RegisteredPoolContent = [];
        private static readonly List<CharacterStarterRegistration> RegisteredCharacterStarterContent = [];
        private static readonly HashSet<Type> RegisteredCharacters = [];
        private static readonly HashSet<Type> RegisteredActs = [];
        private static readonly HashSet<Type> RegisteredMonsters = [];
        private static readonly HashSet<Type> RegisteredPowers = [];
        private static readonly HashSet<Type> RegisteredOrbs = [];
        private static readonly HashSet<Type> RegisteredModelCapabilities = [];
        private static readonly HashSet<Type> RegisteredSharedCardPools = [];
        private static readonly HashSet<Type> RegisteredSharedEvents = [];
        private static readonly HashSet<Type> RegisteredSharedAncients = [];
        private static readonly Dictionary<Type, HashSet<Type>> RegisteredActEncounters = [];

        private static readonly HashSet<Type> RegisteredGlobalEncounters = [];
        private static readonly Dictionary<Type, HashSet<Type>> RegisteredActEvents = [];
        private static readonly Dictionary<Type, HashSet<Type>> RegisteredActAncients = [];
        private static readonly HashSet<Type> RegisteredEnchantments = [];
        private static readonly HashSet<Type> RegisteredAfflictions = [];
        private static readonly HashSet<Type> RegisteredAchievements = [];
        private static readonly HashSet<Type> RegisteredSingletons = [];
        private static readonly HashSet<Type> RegisteredBadges = [];
        private static readonly HashSet<Type> RegisteredSharedRelicPools = [];
        private static readonly HashSet<Type> RegisteredSharedPotionPools = [];
        private static readonly List<ModifierRegistration> RegisteredGoodModifiers = [];
        private static readonly List<ModifierRegistration> RegisteredBadModifiers = [];
        private static readonly List<HashSet<Type>> RegisteredMutuallyExclusiveModifierGroups = [];
        private static readonly Dictionary<Type, string> RegisteredTypeOwners = [];

        private readonly Logger _logger;
        private string? _freezeReason;

        private ModContentRegistry(string modId)
        {
            ModId = modId;
            _logger = RitsuLibFramework.CreateLogger(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">Mod ID associated with this registry instance.</para>
        ///     <para xml:lang="zh-CN">与此注册表实例关联的模组 ID。</para>
        /// </summary>
        public string ModId { get; }

        /// <summary>
        ///     <para xml:lang="en">Indicates whether content registrations have been frozen globally.</para>
        ///     <para xml:lang="zh-CN">指示内容注册是否已在全局冻结。</para>
        /// </summary>
        public static bool IsFrozen { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Current global <see cref="ContentRegistrationState" />.</para>
        ///     <para xml:lang="zh-CN">当前的全局 <see cref="ContentRegistrationState" />。</para>
        /// </summary>
        public static ContentRegistrationState State => IsFrozen
            ? ContentRegistrationState.Frozen
            : ContentRegistrationState.Open;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to retrieve the ID of the mod that registered <paramref name="modelType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">尝试获取注册 <paramref name="modelType" /> 的模组 ID。</para>
        /// </summary>
        /// <param name="modelType">
        ///     <para xml:lang="en">The registered model or template CLR type to query.</para>
        ///     <para xml:lang="zh-CN">要查询的已注册模型或模板 CLR 类型。</para>
        /// </param>
        /// <param name="modId">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the owning mod ID; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当此方法返回 <see langword="true" /> 时接收所属模组 ID；否则为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if an owner mod is recorded; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">已记录所属模组时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetOwnerModId(Type modelType, out string modId)
        {
            ArgumentNullException.ThrowIfNull(modelType);

            lock (SyncRoot)
            {
                return RegisteredTypeOwners.TryGetValue(modelType, out modId!);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to retrieve the stable public entry for a RitsuLib-registered model type, using either its
        ///         explicit override or the generated default.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试获取由 RitsuLib 注册的模型类型所对应的稳定公共条目；该值可以是显式覆盖值或自动生成的默认值。
        ///     </para>
        /// </summary>
        /// <param name="modelType">
        ///     <para xml:lang="en">The registered model CLR type to query.</para>
        ///     <para xml:lang="zh-CN">要查询的已注册模型 CLR 类型。</para>
        /// </param>
        /// <param name="entry">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the resolved public entry; otherwise,
        ///         an empty string.
        ///     </para>
        ///     <para xml:lang="zh-CN">当此方法返回 <see langword="true" /> 时接收解析后的公共条目；否则为空字符串。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="modelType" /> is registered with RitsuLib; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="modelType" /> 已通过 RitsuLib 注册时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetFixedPublicEntry(Type modelType, out string entry)
        {
            ArgumentNullException.ThrowIfNull(modelType);

            if (!TryGetOwnerModId(modelType, out var modId))
            {
                entry = string.Empty;
                return false;
            }

            lock (SyncRoot)
            {
                if (FixedPublicEntryOverrides.TryGetValue(modelType, out var over))
                {
                    entry = over;
                    return true;
                }
            }

            entry = GetFixedPublicEntry(modId, modelType);
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds the default normalized <c>MOD_CATEGORY_TYPENAME</c> entry for a type owned by
        ///         <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="modId" /> 所属的类型构建默认的规范化
        ///         <c>MOD_CATEGORY_TYPENAME</c> 条目。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="modelType">
        ///     <para xml:lang="en">The model CLR type whose category and name are normalized.</para>
        ///     <para xml:lang="zh-CN">用于规范化分类名与类型名的模型 CLR 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The normalized <c>MOD_CATEGORY_TYPENAME</c> public entry string.</para>
        ///     <para xml:lang="zh-CN">规范化后的 <c>MOD_CATEGORY_TYPENAME</c> 公共条目字符串。</para>
        /// </returns>
        public static string GetFixedPublicEntry(string modId, Type modelType)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentNullException.ThrowIfNull(modelType);

            var modStem = NormalizePublicStem(modId);
            var categoryStem = NormalizePublicStem(ModelDb.GetCategory(modelType));
            var typeStem = NormalizePublicStem(modelType.Name);
            return $"{modStem}_{categoryStem}_{typeStem}";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a stable, underscore-delimited compound ID in the form
        ///         <c>{normalizedModId}_{TYPE}_{normalizedName}</c>. The mod ID and name are normalized with
        ///         <see cref="NormalizePublicStem" />; the type segment is only trimmed and converted with
        ///         <c>ToUpperInvariant</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         构建格式为 <c>{normalizedModId}_{TYPE}_{normalizedName}</c>、以下划线分隔的稳定复合 ID。
        ///         模组 ID 和名称通过 <see cref="NormalizePublicStem" /> 规范化；类型段仅去除首尾空白并通过
        ///         <c>ToUpperInvariant</c> 转换为大写。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="typeStem">
        ///     <para xml:lang="en">The middle category or type segment (trimmed and converted to invariant uppercase).</para>
        ///     <para xml:lang="zh-CN">中间的分类或类型段（仅去除首尾空白并转换为固定区域性大写）。</para>
        /// </param>
        /// <param name="nameStem">
        ///     <para xml:lang="en">The local identifier stem normalized with <see cref="NormalizePublicStem" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="NormalizePublicStem" /> 规范化的局部标识符词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The compound ID in <c>{normalizedModId}_{TYPE}_{normalizedName}</c> format.</para>
        ///     <para xml:lang="zh-CN"><c>{normalizedModId}_{TYPE}_{normalizedName}</c> 格式的复合 ID。</para>
        /// </returns>
        public static string GetCompoundId(string modId, string typeStem, string nameStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(nameStem);
            ArgumentNullException.ThrowIfNull(typeStem);

            var trimmedType = typeStem.Trim();
            if (trimmedType.Length == 0)
                throw new ArgumentException("Type segment cannot be empty or whitespace.", nameof(typeStem));

            var mod = NormalizePublicStem(modId);
            var type = trimmedType.ToUpperInvariant();
            var name = NormalizePublicStem(nameStem);
            return $"{mod}_{type}_{name}";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a mod-scoped keyword ID in the form
        ///         <c>{normalizedModId}_KEYWORD_{normalizedStem}</c>. Other mods can reference the same keyword by
        ///         supplying the provider's <paramref name="modId" /> and <paramref name="localKeywordStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         构建格式为 <c>{normalizedModId}_KEYWORD_{normalizedStem}</c> 的模组作用域关键词 ID。
        ///         其他模组可通过提供注册方的 <paramref name="modId" /> 和
        ///         <paramref name="localKeywordStem" /> 引用同一关键词。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="localKeywordStem">
        ///     <para xml:lang="en">The local keyword stem within the mod.</para>
        ///     <para xml:lang="zh-CN">模组内的局部关键词词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The qualified keyword ID in <c>{normalizedModId}_KEYWORD_{normalizedStem}</c> format.</para>
        ///     <para xml:lang="zh-CN"><c>{normalizedModId}_KEYWORD_{normalizedStem}</c> 格式的限定关键词 ID。</para>
        /// </returns>
        public static string GetQualifiedKeywordId(string modId, string localKeywordStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localKeywordStem);

            return GetCompoundId(modId, "KEYWORD", localKeywordStem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a mod-scoped card-pile ID using RitsuLib's <c>MODID_CATEGORY_TYPENAME</c> public-entry
        ///         convention: three uppercase segments separated by underscores.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按照 RitsuLib 的 <c>MODID_CATEGORY_TYPENAME</c> 公共条目约定，构建由三个大写段以下划线
        ///         分隔的模组作用域牌堆 ID。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         The result is the stem for <c>static_hover_tips.json</c> keys. For example,
        ///         <c>com.example.my-mod</c> and <c>overflow_pile</c> produce
        ///         <c>MYMOD_CARDPILE_OVERFLOW_PILE</c>, with <c>.title</c>, <c>.description</c>, and <c>.empty</c>
        ///         localization keys.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回值是 <c>static_hover_tips.json</c> 键的词干。例如，<c>com.example.my-mod</c> 与
        ///         <c>overflow_pile</c> 会生成 <c>MYMOD_CARDPILE_OVERFLOW_PILE</c>，其本地化键分别使用
        ///         <c>.title</c>、<c>.description</c> 和 <c>.empty</c> 后缀。
        ///     </para>
        /// </remarks>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="localPileStem">
        ///     <para xml:lang="en">The local card-pile stem within the mod.</para>
        ///     <para xml:lang="zh-CN">模组内的局部牌堆词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The qualified card-pile ID in <c>{normalizedModId}_CARDPILE_{normalizedStem}</c> format.</para>
        ///     <para xml:lang="zh-CN"><c>{normalizedModId}_CARDPILE_{normalizedStem}</c> 格式的限定牌堆 ID。</para>
        /// </returns>
        public static string GetQualifiedCardPileId(string modId, string localPileStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localPileStem);

            return GetCompoundId(modId, "CARDPILE", localPileStem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a mod-scoped <see cref="MegaCrit.Sts2.Core.Entities.Cards.CardTag" /> ID using the
        ///         <c>MODID_CARDTAG_TYPENAME</c> convention.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按照 <c>MODID_CARDTAG_TYPENAME</c> 约定构建模组作用域的
        ///         <see cref="MegaCrit.Sts2.Core.Entities.Cards.CardTag" /> ID。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="localTagStem">
        ///     <para xml:lang="en">The local card-tag stem within the mod.</para>
        ///     <para xml:lang="zh-CN">模组内的局部卡牌标签词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The qualified card-tag ID in <c>{normalizedModId}_CARDTAG_{normalizedStem}</c> format.</para>
        ///     <para xml:lang="zh-CN"><c>{normalizedModId}_CARDTAG_{normalizedStem}</c> 格式的限定卡牌标签 ID。</para>
        /// </returns>
        public static string GetQualifiedCardTagId(string modId, string localTagStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localTagStem);

            return GetCompoundId(modId, "CARDTAG", localTagStem);
        }

        /// <summary>
        ///     <para xml:lang="en">Builds a mod-scoped reward ID using the <c>MODID_REWARD_TYPENAME</c> convention.</para>
        ///     <para xml:lang="zh-CN">按照 <c>MODID_REWARD_TYPENAME</c> 约定构建模组作用域的奖励 ID。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="localRewardStem">
        ///     <para xml:lang="en">The local reward stem within the mod.</para>
        ///     <para xml:lang="zh-CN">模组内的局部奖励词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The qualified reward ID in <c>{normalizedModId}_REWARD_{normalizedStem}</c> format.</para>
        ///     <para xml:lang="zh-CN"><c>{normalizedModId}_REWARD_{normalizedStem}</c> 格式的限定奖励 ID。</para>
        /// </returns>
        public static string GetQualifiedRewardId(string modId, string localRewardStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localRewardStem);

            return GetCompoundId(modId, "REWARD", localRewardStem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a mod-scoped <see cref="MegaCrit.Sts2.Core.Entities.Cards.TargetType" /> ID using the
        ///         <c>MODID_TARGETTYPE_TYPENAME</c> convention.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按照 <c>MODID_TARGETTYPE_TYPENAME</c> 约定构建模组作用域的
        ///         <see cref="MegaCrit.Sts2.Core.Entities.Cards.TargetType" /> ID。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="localTargetTypeStem">
        ///     <para xml:lang="en">The local target-type stem within the mod.</para>
        ///     <para xml:lang="zh-CN">模组内的局部目标类型词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The qualified target-type ID in <c>{normalizedModId}_TARGETTYPE_{normalizedStem}</c> format.</para>
        ///     <para xml:lang="zh-CN"><c>{normalizedModId}_TARGETTYPE_{normalizedStem}</c> 格式的限定目标类型 ID。</para>
        /// </returns>
        public static string GetQualifiedTargetTypeId(string modId, string localTargetTypeStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localTargetTypeStem);

            return GetCompoundId(modId, "TARGETTYPE", localTargetTypeStem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a mod-scoped model-capability ID using the <c>MODID_MODELCAPABILITY_TYPENAME</c> convention.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按照 <c>MODID_MODELCAPABILITY_TYPENAME</c> 约定构建模组作用域的模型能力 ID。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="localCapabilityStem">
        ///     <para xml:lang="en">The local model-capability stem within the mod.</para>
        ///     <para xml:lang="zh-CN">模组内的局部模型能力词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The qualified model-capability ID in <c>{normalizedModId}_MODELCAPABILITY_{normalizedStem}</c> format.</para>
        ///     <para xml:lang="zh-CN"><c>{normalizedModId}_MODELCAPABILITY_{normalizedStem}</c> 格式的限定模型能力 ID。</para>
        /// </returns>
        public static string GetQualifiedModelCapabilityId(string modId, string localCapabilityStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localCapabilityStem);

            return GetCompoundId(modId, "MODELCAPABILITY", localCapabilityStem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a mod-scoped top-bar-button ID using the <c>MODID_TOPBARBUTTON_TYPENAME</c> convention.
        ///         The result is used as the stem for <c>static_hover_tips.json</c> title and description keys.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按照 <c>MODID_TOPBARBUTTON_TYPENAME</c> 约定构建模组作用域的顶部栏按钮 ID。
        ///         返回值用作 <c>static_hover_tips.json</c> 中标题和描述键的词干。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="localButtonStem">
        ///     <para xml:lang="en">The local top-bar-button stem within the mod.</para>
        ///     <para xml:lang="zh-CN">模组内的局部顶部栏按钮词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The qualified top-bar-button ID in <c>{normalizedModId}_TOPBARBUTTON_{normalizedStem}</c> format.</para>
        ///     <para xml:lang="zh-CN"><c>{normalizedModId}_TOPBARBUTTON_{normalizedStem}</c> 格式的限定顶部栏按钮 ID。</para>
        /// </returns>
        public static string GetQualifiedTopBarButtonId(string modId, string localButtonStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localButtonStem);

            return GetCompoundId(modId, "TOPBARBUTTON", localButtonStem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a mod-scoped right-click binding ID using the <c>MODID_RIGHTCLICK_TYPENAME</c> convention.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按照 <c>MODID_RIGHTCLICK_TYPENAME</c> 约定构建模组作用域的右键绑定 ID。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="localRightClickStem">
        ///     <para xml:lang="en">The local right-click binding stem within the mod.</para>
        ///     <para xml:lang="zh-CN">模组内的局部右键绑定词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The qualified right-click binding ID in <c>{normalizedModId}_RIGHTCLICK_{normalizedStem}</c> format.</para>
        ///     <para xml:lang="zh-CN"><c>{normalizedModId}_RIGHTCLICK_{normalizedStem}</c> 格式的限定右键绑定 ID。</para>
        /// </returns>
        public static string GetQualifiedRightClickId(string modId, string localRightClickStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localRightClickStem);

            return GetCompoundId(modId, "RIGHTCLICK", localRightClickStem);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the registry for <paramref name="modId" />, creating it on first use.</para>
        ///     <para xml:lang="zh-CN">获取 <paramref name="modId" /> 的注册表；首次使用时会创建该实例。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID (matched case-insensitively).</para>
        ///     <para xml:lang="zh-CN">所属模组 ID（不区分大小写匹配）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModContentRegistry" /> instance scoped to <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">限定于 <paramref name="modId" /> 的 <see cref="ModContentRegistry" /> 实例。</para>
        /// </returns>
        public static ModContentRegistry For(string modId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);

            lock (SyncRoot)
            {
                if (Registries.TryGetValue(modId, out var registry))
                    return registry;

                registry = new(modId);
                Registries[modId] = registry;
                return registry;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <typeparamref name="TCard" /> with <typeparamref name="TPool" /> using the default
        ///         public entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用默认公共条目，将 <typeparamref name="TCard" /> 注册到 <typeparamref name="TPool" />。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type receiving the card.</para>
        ///     <para xml:lang="zh-CN">接收该卡牌的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterCard<TPool, TCard>()
            where TPool : CardPoolModel
            where TCard : CardModel
        {
            RegisterCard(typeof(TPool), typeof(TCard));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="cardType" /> with <paramref name="poolType" /> using the default
        ///         public entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用默认公共条目，将 <paramref name="cardType" /> 注册到 <paramref name="poolType" />。</para>
        /// </summary>
        /// <param name="poolType">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type receiving the card.</para>
        ///     <para xml:lang="zh-CN">接收该卡牌的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </param>
        /// <param name="cardType">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CardModel" /> 类型。</para>
        /// </param>
        public void RegisterCard(Type poolType, Type cardType)
        {
            RegisterCard(poolType, cardType, default);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <typeparamref name="TCard" /> with <typeparamref name="TPool" /> using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="publicEntry" />，将 <typeparamref name="TCard" /> 注册到
        ///         <typeparamref name="TPool" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type receiving the card.</para>
        ///     <para xml:lang="zh-CN">接收该卡牌的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the card's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义该卡牌稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        public void RegisterCard<TPool, TCard>(ModelPublicEntryOptions publicEntry)
            where TPool : CardPoolModel
            where TCard : CardModel
        {
            RegisterCard(typeof(TPool), typeof(TCard), publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="cardType" /> with <paramref name="poolType" /> using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="publicEntry" />，将 <paramref name="cardType" /> 注册到
        ///         <paramref name="poolType" />。
        ///     </para>
        /// </summary>
        /// <param name="poolType">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type receiving the card.</para>
        ///     <para xml:lang="zh-CN">接收该卡牌的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </param>
        /// <param name="cardType">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CardModel" /> 类型。</para>
        /// </param>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the card's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义该卡牌稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        public void RegisterCard(Type poolType, Type cardType, ModelPublicEntryOptions publicEntry)
        {
            RegisterPoolModel(
                poolType,
                cardType,
                typeof(CardPoolModel),
                typeof(CardModel),
                "card",
                publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <typeparamref name="TRelic" /> with <typeparamref name="TPool" /> using the default
        ///         public entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用默认公共条目，将 <typeparamref name="TRelic" /> 注册到 <typeparamref name="TPool" />。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="RelicPoolModel" /> type receiving the relic.</para>
        ///     <para xml:lang="zh-CN">接收该遗物的具体 <see cref="RelicPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterRelic<TPool, TRelic>()
            where TPool : RelicPoolModel
            where TRelic : RelicModel
        {
            RegisterRelic(typeof(TPool), typeof(TRelic));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="relicType" /> with <paramref name="poolType" /> using the default
        ///         public entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用默认公共条目，将 <paramref name="relicType" /> 注册到 <paramref name="poolType" />。</para>
        /// </summary>
        /// <param name="poolType">
        ///     <para xml:lang="en">Concrete <see cref="RelicPoolModel" /> type receiving the relic.</para>
        ///     <para xml:lang="zh-CN">接收该遗物的具体 <see cref="RelicPoolModel" /> 类型。</para>
        /// </param>
        /// <param name="relicType">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="RelicModel" /> 类型。</para>
        /// </param>
        public void RegisterRelic(Type poolType, Type relicType)
        {
            RegisterRelic(poolType, relicType, default);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <typeparamref name="TRelic" /> with <typeparamref name="TPool" /> using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="publicEntry" />，将 <typeparamref name="TRelic" /> 注册到
        ///         <typeparamref name="TPool" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="RelicPoolModel" /> type receiving the relic.</para>
        ///     <para xml:lang="zh-CN">接收该遗物的具体 <see cref="RelicPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the relic's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义该遗物稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        public void RegisterRelic<TPool, TRelic>(ModelPublicEntryOptions publicEntry)
            where TPool : RelicPoolModel
            where TRelic : RelicModel
        {
            RegisterRelic(typeof(TPool), typeof(TRelic), publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="relicType" /> with <paramref name="poolType" /> using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="publicEntry" />，将 <paramref name="relicType" /> 注册到
        ///         <paramref name="poolType" />。
        ///     </para>
        /// </summary>
        /// <param name="poolType">
        ///     <para xml:lang="en">Concrete <see cref="RelicPoolModel" /> type receiving the relic.</para>
        ///     <para xml:lang="zh-CN">接收该遗物的具体 <see cref="RelicPoolModel" /> 类型。</para>
        /// </param>
        /// <param name="relicType">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="RelicModel" /> 类型。</para>
        /// </param>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the relic's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义该遗物稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        public void RegisterRelic(Type poolType, Type relicType, ModelPublicEntryOptions publicEntry)
        {
            RegisterPoolModel(
                poolType,
                relicType,
                typeof(RelicPoolModel),
                typeof(RelicModel),
                "relic",
                publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <typeparamref name="TPotion" /> with <typeparamref name="TPool" /> using the default
        ///         public entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用默认公共条目，将 <typeparamref name="TPotion" /> 注册到 <typeparamref name="TPool" />。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="PotionPoolModel" /> type receiving the potion.</para>
        ///     <para xml:lang="zh-CN">接收该药水的具体 <see cref="PotionPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterPotion<TPool, TPotion>()
            where TPool : PotionPoolModel
            where TPotion : PotionModel
        {
            RegisterPotion(typeof(TPool), typeof(TPotion));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="potionType" /> with <paramref name="poolType" /> using the default
        ///         public entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用默认公共条目，将 <paramref name="potionType" /> 注册到 <paramref name="poolType" />。</para>
        /// </summary>
        /// <param name="poolType">
        ///     <para xml:lang="en">Concrete <see cref="PotionPoolModel" /> type receiving the potion.</para>
        ///     <para xml:lang="zh-CN">接收该药水的具体 <see cref="PotionPoolModel" /> 类型。</para>
        /// </param>
        /// <param name="potionType">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PotionModel" /> 类型。</para>
        /// </param>
        public void RegisterPotion(Type poolType, Type potionType)
        {
            RegisterPotion(poolType, potionType, default);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <typeparamref name="TPotion" /> with <typeparamref name="TPool" /> using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="publicEntry" />，将 <typeparamref name="TPotion" /> 注册到
        ///         <typeparamref name="TPool" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="PotionPoolModel" /> type receiving the potion.</para>
        ///     <para xml:lang="zh-CN">接收该药水的具体 <see cref="PotionPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the potion's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义该药水稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        public void RegisterPotion<TPool, TPotion>(ModelPublicEntryOptions publicEntry)
            where TPool : PotionPoolModel
            where TPotion : PotionModel
        {
            RegisterPotion(typeof(TPool), typeof(TPotion), publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="potionType" /> with <paramref name="poolType" /> using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="publicEntry" />，将 <paramref name="potionType" /> 注册到
        ///         <paramref name="poolType" />。
        ///     </para>
        /// </summary>
        /// <param name="poolType">
        ///     <para xml:lang="en">Concrete <see cref="PotionPoolModel" /> type receiving the potion.</para>
        ///     <para xml:lang="zh-CN">接收该药水的具体 <see cref="PotionPoolModel" /> 类型。</para>
        /// </param>
        /// <param name="potionType">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PotionModel" /> 类型。</para>
        /// </param>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the potion's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义该药水稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        public void RegisterPotion(Type poolType, Type potionType, ModelPublicEntryOptions publicEntry)
        {
            RegisterPoolModel(
                poolType,
                potionType,
                typeof(PotionPoolModel),
                typeof(PotionModel),
                "potion",
                publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod character for inclusion in <see cref="ModelDb.AllCharacters" /> and assigns ownership
        ///         to its template-declared custom pools belonging to this mod. Existing pool ownership is retained.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册模组角色，使其纳入 <see cref="ModelDb.AllCharacters" />，并为角色模板声明的、属于本模组的
        ///         自定义池登记归属。已有池归属会被保留。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterCharacter<TCharacter>() where TCharacter : CharacterModel
        {
            RegisterCharacter(typeof(TCharacter));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="characterType" /> for inclusion in
        ///         <see cref="ModelDb.AllCharacters" />. Custom pools declared by its closed
        ///         <see cref="ModCharacterTemplate{TCardPool, TRelicPool, TPotionPool}" /> base are assigned stable IDs
        ///         during registration when they belong to this mod and have no existing owner. This does not add them
        ///         to shared pools. Registration does not construct models or evaluate their pool getters.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <paramref name="characterType" />，使其纳入 <see cref="ModelDb.AllCharacters" />。
        ///         对闭合的 <see cref="ModCharacterTemplate{TCardPool, TRelicPool, TPotionPool}" /> 基类声明的自定义池，
        ///         若其属于本模组且尚无归属，则在注册阶段分配稳定 ID。此操作不会将它们加入共享池，
        ///         也不会构造模型或执行池属性的 getter。
        ///     </para>
        /// </summary>
        /// <param name="characterType">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </param>
        public void RegisterCharacter(Type characterType)
        {
            EnsureModelType(characterType, typeof(CharacterModel), nameof(characterType));
            EnsureMutable($"register character '{characterType.Name}'");
            using var indexScope = RegistrationConflictDetector.EnterModelIdIndexScope();
            lock (SyncRoot)
            {
                var poolTypes = GetCharacterPoolTypes(characterType)
                    .Where(poolType => IsOwnedCharacterPool(poolType, characterType))
                    .ToArray();
                var newOwners = poolTypes.Append(characterType)
                    .Where(type => !RegisteredTypeOwners.ContainsKey(type))
                    .ToDictionary(static type => type, ModelDb.GetId);
                var wasRegistered = RegisteredCharacters.Contains(characterType);
                try
                {
                    foreach (var type in newOwners.Keys)
                        PrimeOwnedType(type);
                    foreach (var poolType in poolTypes)
                        RegistrationConflictDetector.ThrowIfModelIdConflicts(poolType);
                    RegisterStandaloneModel(RegisteredCharacters, characterType, typeof(CharacterModel), "character");
                }
                catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
                {
                    if (!wasRegistered)
                        RegisteredCharacters.Remove(characterType);
                    foreach (var (type, previousId) in newOwners)
                    {
                        var currentId = ModelDb.GetId(type);
                        RegisteredTypeOwners.Remove(type);
                        RegistrationConflictDetector.UpdateModelIdIndex(type, currentId, previousId);
                    }

                    throw;
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <typeparamref name="TCard" /> to the starting deck of <typeparamref name="TCharacter" />.
        ///         Matching uses the live character's CLR type and applicable ancestor registrations, except registrations
        ///         keyed only to <see cref="CharacterModel" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         向 <typeparamref name="TCharacter" /> 的初始牌组添加指定数量的 <typeparamref name="TCard" />。
        ///         匹配依据角色实例的 CLR 类型以及适用的祖先类型注册，但不包括仅以
        ///         <see cref="CharacterModel" /> 为键的注册。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> type (must be a concrete character type, not <see cref="CharacterModel" /> itself).</para>
        ///     <para xml:lang="zh-CN">目标 <see cref="CharacterModel" /> 类型（须为具体角色类型，不能为 <see cref="CharacterModel" /> 本身）。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to add to the starting deck.</para>
        ///     <para xml:lang="zh-CN">要添加到初始牌组的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的卡牌份数（须为正整数）。</para>
        /// </param>
        public void RegisterCharacterStarterCard<TCharacter, TCard>(int count = 1)
            where TCharacter : CharacterModel
            where TCard : CardModel
        {
            RegisterCharacterStarterCard<TCharacter, TCard>(count, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <typeparamref name="TCard" /> to the starting deck of <typeparamref name="TCharacter" />
        ///         with an explicit sort order.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按指定排序优先级向 <typeparamref name="TCharacter" /> 的初始牌组添加指定数量的
        ///         <typeparamref name="TCard" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> type.</para>
        ///     <para xml:lang="zh-CN">目标 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to add to the starting deck.</para>
        ///     <para xml:lang="zh-CN">要添加到初始牌组的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的卡牌份数（须为正整数）。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending sort order for appended starter cards; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">追加初始卡牌的升序排序值；值相同时保留注册顺序。</para>
        /// </param>
        public void RegisterCharacterStarterCard<TCharacter, TCard>(int count, int order)
            where TCharacter : CharacterModel
            where TCard : CardModel
        {
            RegisterCharacterStarterCard(typeof(TCharacter), typeof(TCard), count, order);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <paramref name="cardType" /> to the starting deck of
        ///         <paramref name="characterType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">向 <paramref name="characterType" /> 的初始牌组添加指定数量的 <paramref name="cardType" />。</para>
        /// </summary>
        /// <param name="characterType">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type receiving the starter cards.</para>
        ///     <para xml:lang="zh-CN">接收初始卡牌的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </param>
        /// <param name="cardType">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to add to the starting deck.</para>
        ///     <para xml:lang="zh-CN">要添加到初始牌组的具体 <see cref="CardModel" /> 类型。</para>
        /// </param>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的卡牌份数（须为正整数）。</para>
        /// </param>
        public void RegisterCharacterStarterCard(Type characterType, Type cardType, int count = 1)
        {
            RegisterCharacterStarterCard(characterType, cardType, count, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <paramref name="cardType" /> to the starting deck of
        ///         <paramref name="characterType" /> with an explicit sort order.
        ///     </para>
        ///     <para xml:lang="zh-CN">按指定排序优先级向 <paramref name="characterType" /> 的初始牌组添加指定数量的 <paramref name="cardType" />。</para>
        /// </summary>
        /// <param name="characterType">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type receiving the starter cards.</para>
        ///     <para xml:lang="zh-CN">接收初始卡牌的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </param>
        /// <param name="cardType">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to add to the starting deck.</para>
        ///     <para xml:lang="zh-CN">要添加到初始牌组的具体 <see cref="CardModel" /> 类型。</para>
        /// </param>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的卡牌份数（须为正整数）。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending sort order for appended starter cards; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">追加初始卡牌的升序排序值；值相同时保留注册顺序。</para>
        /// </param>
        public void RegisterCharacterStarterCard(Type characterType, Type cardType, int count, int order)
        {
            RegisterCharacterStarterModel(characterType, cardType, typeof(CardModel),
                CharacterStarterContentKind.Card,
                count, order);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <typeparamref name="TRelic" /> to the starting relics of
        ///         <typeparamref name="TCharacter" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">向 <typeparamref name="TCharacter" /> 的初始遗物添加指定数量的 <typeparamref name="TRelic" />。</para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> type.</para>
        ///     <para xml:lang="zh-CN">目标 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to add to the starting relics.</para>
        ///     <para xml:lang="zh-CN">要添加到初始遗物的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的遗物份数（须为正整数）。</para>
        /// </param>
        public void RegisterCharacterStarterRelic<TCharacter, TRelic>(int count = 1)
            where TCharacter : CharacterModel
            where TRelic : RelicModel
        {
            RegisterCharacterStarterRelic<TCharacter, TRelic>(count, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <typeparamref name="TRelic" /> to the starting relics of
        ///         <typeparamref name="TCharacter" /> with an explicit sort order.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按指定排序优先级向 <typeparamref name="TCharacter" /> 的初始遗物添加指定数量的
        ///         <typeparamref name="TRelic" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> type.</para>
        ///     <para xml:lang="zh-CN">目标 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to add to the starting relics.</para>
        ///     <para xml:lang="zh-CN">要添加到初始遗物的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的遗物份数（须为正整数）。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending sort order for appended starter relics; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">追加初始遗物的升序排序值；值相同时保留注册顺序。</para>
        /// </param>
        public void RegisterCharacterStarterRelic<TCharacter, TRelic>(int count, int order)
            where TCharacter : CharacterModel
            where TRelic : RelicModel
        {
            RegisterCharacterStarterRelic(typeof(TCharacter), typeof(TRelic), count, order);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <paramref name="relicType" /> to the starting relics of
        ///         <paramref name="characterType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">向 <paramref name="characterType" /> 的初始遗物添加指定数量的 <paramref name="relicType" />。</para>
        /// </summary>
        /// <param name="characterType">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type receiving the starter relics.</para>
        ///     <para xml:lang="zh-CN">接收初始遗物的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </param>
        /// <param name="relicType">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to add to the starting relics.</para>
        ///     <para xml:lang="zh-CN">要添加到初始遗物的具体 <see cref="RelicModel" /> 类型。</para>
        /// </param>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的遗物份数（须为正整数）。</para>
        /// </param>
        public void RegisterCharacterStarterRelic(Type characterType, Type relicType, int count = 1)
        {
            RegisterCharacterStarterRelic(characterType, relicType, count, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <paramref name="relicType" /> to the starting relics of
        ///         <paramref name="characterType" /> with an explicit sort order.
        ///     </para>
        ///     <para xml:lang="zh-CN">按指定排序优先级向 <paramref name="characterType" /> 的初始遗物添加指定数量的 <paramref name="relicType" />。</para>
        /// </summary>
        /// <param name="characterType">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type receiving the starter relics.</para>
        ///     <para xml:lang="zh-CN">接收初始遗物的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </param>
        /// <param name="relicType">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to add to the starting relics.</para>
        ///     <para xml:lang="zh-CN">要添加到初始遗物的具体 <see cref="RelicModel" /> 类型。</para>
        /// </param>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的遗物份数（须为正整数）。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending sort order for appended starter relics; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">追加初始遗物的升序排序值；值相同时保留注册顺序。</para>
        /// </param>
        public void RegisterCharacterStarterRelic(Type characterType, Type relicType, int count, int order)
        {
            RegisterCharacterStarterModel(characterType, relicType, typeof(RelicModel),
                CharacterStarterContentKind.Relic, count, order);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <typeparamref name="TPotion" /> to the starting potions of
        ///         <typeparamref name="TCharacter" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">向 <typeparamref name="TCharacter" /> 的初始药水添加指定数量的 <typeparamref name="TPotion" />。</para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> type.</para>
        ///     <para xml:lang="zh-CN">目标 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to add to the starting potions.</para>
        ///     <para xml:lang="zh-CN">要添加到初始药水的具体 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的药水份数（须为正整数）。</para>
        /// </param>
        public void RegisterCharacterStarterPotion<TCharacter, TPotion>(int count = 1)
            where TCharacter : CharacterModel
            where TPotion : PotionModel
        {
            RegisterCharacterStarterPotion<TCharacter, TPotion>(count, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <typeparamref name="TPotion" /> to the starting potions of
        ///         <typeparamref name="TCharacter" /> with an explicit sort order.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按指定排序优先级向 <typeparamref name="TCharacter" /> 的初始药水添加指定数量的
        ///         <typeparamref name="TPotion" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> type.</para>
        ///     <para xml:lang="zh-CN">目标 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to add to the starting potions.</para>
        ///     <para xml:lang="zh-CN">要添加到初始药水的具体 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的药水份数（须为正整数）。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending sort order for appended starter potions; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">追加初始药水的升序排序值；值相同时保留注册顺序。</para>
        /// </param>
        public void RegisterCharacterStarterPotion<TCharacter, TPotion>(int count, int order)
            where TCharacter : CharacterModel
            where TPotion : PotionModel
        {
            RegisterCharacterStarterPotion(typeof(TCharacter), typeof(TPotion), count, order);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <paramref name="potionType" /> to the starting potions of
        ///         <paramref name="characterType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">向 <paramref name="characterType" /> 的初始药水添加指定数量的 <paramref name="potionType" />。</para>
        /// </summary>
        /// <param name="characterType">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type receiving the starter potions.</para>
        ///     <para xml:lang="zh-CN">接收初始药水的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </param>
        /// <param name="potionType">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to add to the starting potions.</para>
        ///     <para xml:lang="zh-CN">要添加到初始药水的具体 <see cref="PotionModel" /> 类型。</para>
        /// </param>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的药水份数（须为正整数）。</para>
        /// </param>
        public void RegisterCharacterStarterPotion(Type characterType, Type potionType, int count = 1)
        {
            RegisterCharacterStarterPotion(characterType, potionType, count, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds copies of <paramref name="potionType" /> to the starting potions of
        ///         <paramref name="characterType" /> with an explicit sort order.
        ///     </para>
        ///     <para xml:lang="zh-CN">按指定排序优先级向 <paramref name="characterType" /> 的初始药水添加指定数量的 <paramref name="potionType" />。</para>
        /// </summary>
        /// <param name="characterType">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type receiving the starter potions.</para>
        ///     <para xml:lang="zh-CN">接收初始药水的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </param>
        /// <param name="potionType">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to add to the starting potions.</para>
        ///     <para xml:lang="zh-CN">要添加到初始药水的具体 <see cref="PotionModel" /> 类型。</para>
        /// </param>
        /// <param name="count">
        ///     <para xml:lang="en">Positive number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的药水份数（须为正整数）。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending sort order for appended starter potions; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">追加初始药水的升序排序值；值相同时保留注册顺序。</para>
        /// </param>
        public void RegisterCharacterStarterPotion(Type characterType, Type potionType, int count, int order)
        {
            RegisterCharacterStarterModel(characterType, potionType, typeof(PotionModel),
                CharacterStarterContentKind.Potion, count, order);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod act model for inclusion in <see cref="ModelDb.Acts" />. This does not add it to the
        ///         vanilla randomized act list; implement <see cref="IModActRandomListPolicy" /> to opt in.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册模组阶段模型，使其纳入 <see cref="ModelDb.Acts" />。此操作不会将该阶段加入原版随机阶段列表；
        ///         如需加入，请实现 <see cref="IModActRandomListPolicy" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ActModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterAct<TAct>() where TAct : ActModel
        {
            RegisterAct(typeof(TAct));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="actType" /> for inclusion in <see cref="ModelDb.Acts" />. This does not add it
        ///         to the vanilla randomized act list; implement <see cref="IModActRandomListPolicy" /> to opt in.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <paramref name="actType" />，使其纳入 <see cref="ModelDb.Acts" />。此操作不会将该阶段加入
        ///         原版随机阶段列表；如需加入，请实现 <see cref="IModActRandomListPolicy" />。
        ///     </para>
        /// </summary>
        /// <param name="actType">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ActModel" /> 类型。</para>
        /// </param>
        public void RegisterAct(Type actType)
        {
            RegisterStandaloneModel(RegisteredActs, actType, typeof(ActModel), "act");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod monster model for identity tracking, dynamic injection, and inclusion in the patched
        ///         <c>ModelDb.Monsters</c> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册模组怪物模型，用于身份跟踪、动态注入，并将其纳入修补后的 <c>ModelDb.Monsters</c> 列表。
        ///     </para>
        /// </summary>
        /// <typeparam name="TMonster">
        ///     <para xml:lang="en">Concrete <see cref="MonsterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="MonsterModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterMonster<TMonster>() where TMonster : MonsterModel
        {
            RegisterMonster(typeof(TMonster));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="monsterType" /> for identity tracking and patched monster injection.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="monsterType" />，用于身份跟踪和修补后的怪物注入。</para>
        /// </summary>
        /// <param name="monsterType">
        ///     <para xml:lang="en">Concrete <see cref="MonsterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="MonsterModel" /> 类型。</para>
        /// </param>
        public void RegisterMonster(Type monsterType)
        {
            RegisterStandaloneModel(RegisteredMonsters, monsterType, typeof(MonsterModel), "monster");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a mod power model for inclusion in <see cref="ModelDb.AllPowers" />.</para>
        ///     <para xml:lang="zh-CN">注册模组能力模型，使其纳入 <see cref="ModelDb.AllPowers" />。</para>
        /// </summary>
        /// <typeparam name="TPower">
        ///     <para xml:lang="en">Concrete <see cref="PowerModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PowerModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterPower<TPower>() where TPower : PowerModel
        {
            RegisterPower(typeof(TPower));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="powerType" /> for inclusion in <see cref="ModelDb.AllPowers" />.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="powerType" />，使其纳入 <see cref="ModelDb.AllPowers" />。</para>
        /// </summary>
        /// <param name="powerType">
        ///     <para xml:lang="en">Concrete <see cref="PowerModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PowerModel" /> 类型。</para>
        /// </param>
        public void RegisterPower(Type powerType)
        {
            RegisterStandaloneModel(RegisteredPowers, powerType, typeof(PowerModel), "power");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a mod orb model for inclusion in <see cref="ModelDb.Orbs" />.</para>
        ///     <para xml:lang="zh-CN">注册模组充能球模型，使其纳入 <see cref="ModelDb.Orbs" />。</para>
        /// </summary>
        /// <typeparam name="TOrb">
        ///     <para xml:lang="en">Concrete <see cref="OrbModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="OrbModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterOrb<TOrb>() where TOrb : OrbModel
        {
            RegisterOrb(typeof(TOrb));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="orbType" /> for inclusion in <see cref="ModelDb.Orbs" />.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="orbType" />，使其纳入 <see cref="ModelDb.Orbs" />。</para>
        /// </summary>
        /// <param name="orbType">
        ///     <para xml:lang="en">Concrete <see cref="OrbModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="OrbModel" /> 类型。</para>
        /// </param>
        public void RegisterOrb(Type orbType)
        {
            RegisterStandaloneModel(RegisteredOrbs, orbType, typeof(OrbModel), "orb");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a model-backed capability for use with <see cref="ModelCapabilities" />.</para>
        ///     <para xml:lang="zh-CN">注册基于模型的能力，供 <see cref="ModelCapabilities" /> 使用。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">Concrete <see cref="ModelCapability" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModelCapability" /> 类型。</para>
        /// </typeparam>
        public void RegisterModelCapability<TCapability>() where TCapability : ModelCapability
        {
            RegisterModelCapability<TCapability>(default);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a model-backed capability using <paramref name="publicEntry" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="publicEntry" /> 注册基于模型的能力。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">Concrete <see cref="ModelCapability" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModelCapability" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the capability's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义该能力稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        public void RegisterModelCapability<TCapability>(ModelPublicEntryOptions publicEntry)
            where TCapability : ModelCapability
        {
            RegisterModelCapability(typeof(TCapability), publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="capabilityType" /> as a model-backed capability.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="capabilityType" /> 注册为基于模型的能力。</para>
        /// </summary>
        /// <param name="capabilityType">
        ///     <para xml:lang="en">Concrete <see cref="ModelCapability" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModelCapability" /> 类型。</para>
        /// </param>
        public void RegisterModelCapability(Type capabilityType)
        {
            RegisterModelCapability(capabilityType, default);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="capabilityType" /> as a model-backed capability using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="publicEntry" /> 将 <paramref name="capabilityType" /> 注册为基于模型的能力。</para>
        /// </summary>
        /// <param name="capabilityType">
        ///     <para xml:lang="en">Concrete <see cref="ModelCapability" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModelCapability" /> 类型。</para>
        /// </param>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the capability's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义该能力稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        public void RegisterModelCapability(Type capabilityType, ModelPublicEntryOptions publicEntry)
        {
            EnsureModelType(capabilityType, typeof(ModelCapability), nameof(capabilityType));
            EnsureMutable($"register model capability '{capabilityType.Name}'");
            ModelCapabilities.EnsureInitialized();
            PrimeOwnedType(capabilityType);
            ApplyFixedPublicEntryForModel(capabilityType, publicEntry);
            RegistrationConflictDetector.ThrowIfModelIdConflicts(capabilityType);

            lock (SyncRoot)
            {
                if (!RegisteredModelCapabilities.Add(capabilityType))
                {
                    _logger.Debug(
                        $"[Content] Skipping duplicate model capability registration: {capabilityType.Name}");
                    return;
                }

                RememberOwner(capabilityType);
            }

            var capabilityId = ResolveModelCapabilityId(capabilityType, publicEntry);
            ModelCapabilityRegistry.RegisterModelCapability(capabilityType, capabilityId);
            _logger.Info($"[Content] Registered model capability: {capabilityType.Name} (id={capabilityId})");
        }

        /// <summary>
        ///     <para xml:lang="en">Configures the default capabilities for matching <paramref name="modelType" /> instances.</para>
        ///     <para xml:lang="zh-CN">配置匹配 <paramref name="modelType" /> 实例的默认能力集合。</para>
        /// </summary>
        /// <param name="modelType">
        ///     <para xml:lang="en">Closed abstract or concrete <see cref="AbstractModel" /> type; applies to all assignable model instances.</para>
        ///     <para xml:lang="zh-CN">封闭的抽象或具体 <see cref="AbstractModel" /> 类型；适用于所有可赋值的模型实例。</para>
        /// </param>
        /// <param name="modifierId">
        ///     <para xml:lang="en">Unique modifier identifier within this mod.</para>
        ///     <para xml:lang="zh-CN">本模组内唯一的修改器标识符。</para>
        /// </param>
        /// <param name="modifier">
        ///     <para xml:lang="en">Callback that mutates the default <see cref="ModelCapabilityList" /> for each matching model instance.</para>
        ///     <para xml:lang="zh-CN">为每个匹配的模型实例修改默认 <see cref="ModelCapabilityList" /> 的回调。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending execution order; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">升序执行顺序；值相同时保留注册顺序。</para>
        /// </param>
        public void ConfigureDefaultModelCapabilities(
            Type modelType,
            string modifierId,
            Action<AbstractModel, ModelCapabilityList> modifier,
            int order = 0)
        {
            EnsureModelFamilyType(modelType, nameof(modelType));
            ArgumentException.ThrowIfNullOrWhiteSpace(modifierId);
            ArgumentNullException.ThrowIfNull(modifier);
            EnsureMutable($"configure default model capabilities '{modelType.Name}/{modifierId}'");
            ModelCapabilities.EnsureInitialized();
            ModelCapabilityDefaults.Modify(ModId, modifierId, modelType, modifier, order);
            _logger.Info($"[Content] Registered default model capability modifier: {modelType.Name}/{modifierId}");
        }

        /// <summary>
        ///     <para xml:lang="en">Configures the default capabilities for matching <typeparamref name="TModel" /> instances.</para>
        ///     <para xml:lang="zh-CN">配置匹配 <typeparamref name="TModel" /> 实例的默认能力集合。</para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">Closed abstract or concrete <see cref="AbstractModel" /> type; applies to all assignable model instances.</para>
        ///     <para xml:lang="zh-CN">封闭的抽象或具体 <see cref="AbstractModel" /> 类型；适用于所有可赋值的模型实例。</para>
        /// </typeparam>
        /// <param name="modifierId">
        ///     <para xml:lang="en">Unique modifier identifier within this mod.</para>
        ///     <para xml:lang="zh-CN">本模组内唯一的修改器标识符。</para>
        /// </param>
        /// <param name="modifier">
        ///     <para xml:lang="en">Callback that mutates the default <see cref="ModelCapabilityList" /> for each matching model instance.</para>
        ///     <para xml:lang="zh-CN">为每个匹配的模型实例修改默认 <see cref="ModelCapabilityList" /> 的回调。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Ascending execution order; ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">升序执行顺序；值相同时保留注册顺序。</para>
        /// </param>
        public void ConfigureDefaultModelCapabilities<TModel>(
            string modifierId,
            Action<TModel, ModelCapabilityList> modifier,
            int order = 0)
            where TModel : AbstractModel
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modifierId);
            ArgumentNullException.ThrowIfNull(modifier);
            EnsureMutable($"configure default model capabilities '{typeof(TModel).Name}/{modifierId}'");
            ModelCapabilities.EnsureInitialized();
            ModelCapabilityDefaults.Modify(ModId, modifierId, modifier, order);
            _logger.Info(
                $"[Content] Registered default model capability modifier: {typeof(TModel).Name}/{modifierId}");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod enchantment model for fixed identity, dynamic injection, and inclusion in the patched
        ///         <see cref="ModelDb.DebugEnchantments" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册模组附魔模型，用于固定身份、动态注入，并将其纳入修补后的
        ///         <see cref="ModelDb.DebugEnchantments" /> 列表。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEnchantment">
        ///     <para xml:lang="en">Concrete <see cref="EnchantmentModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EnchantmentModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterEnchantment<TEnchantment>() where TEnchantment : EnchantmentModel
        {
            RegisterEnchantment(typeof(TEnchantment));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="enchantmentType" /> for patched enchantment injection.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="enchantmentType" />，用于修补后的附魔注入。</para>
        /// </summary>
        /// <param name="enchantmentType">
        ///     <para xml:lang="en">Concrete <see cref="EnchantmentModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EnchantmentModel" /> 类型。</para>
        /// </param>
        public void RegisterEnchantment(Type enchantmentType)
        {
            RegisterStandaloneModel(RegisteredEnchantments, enchantmentType, typeof(EnchantmentModel),
                "enchantment");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod affliction model for fixed identity, dynamic injection, and inclusion in the patched
        ///         <see cref="ModelDb.DebugAfflictions" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册模组苦痛模型，用于固定身份、动态注入，并将其纳入修补后的
        ///         <see cref="ModelDb.DebugAfflictions" /> 列表。
        ///     </para>
        /// </summary>
        /// <typeparam name="TAffliction">
        ///     <para xml:lang="en">Concrete <see cref="AfflictionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="AfflictionModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterAffliction<TAffliction>() where TAffliction : AfflictionModel
        {
            RegisterAffliction(typeof(TAffliction));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="afflictionType" /> for patched affliction injection.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="afflictionType" />，用于修补后的苦痛注入。</para>
        /// </summary>
        /// <param name="afflictionType">
        ///     <para xml:lang="en">Concrete <see cref="AfflictionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="AfflictionModel" /> 类型。</para>
        /// </param>
        public void RegisterAffliction(Type afflictionType)
        {
            RegisterStandaloneModel(RegisteredAfflictions, afflictionType, typeof(AfflictionModel), "affliction");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod achievement model for fixed identity, dynamic injection, and inclusion in the patched
        ///         <see cref="ModelDb.Achievements" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册模组成就模型，用于固定身份、动态注入，并将其纳入修补后的
        ///         <see cref="ModelDb.Achievements" /> 列表。
        ///     </para>
        /// </summary>
        /// <typeparam name="TAchievement">
        ///     <para xml:lang="en">Concrete <see cref="AchievementModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="AchievementModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterAchievement<TAchievement>() where TAchievement : AchievementModel
        {
            RegisterAchievement(typeof(TAchievement));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="achievementType" /> for patched achievement injection.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="achievementType" />，用于修补后的成就注入。</para>
        /// </summary>
        /// <param name="achievementType">
        ///     <para xml:lang="en">Concrete <see cref="AchievementModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="AchievementModel" /> 类型。</para>
        /// </param>
        public void RegisterAchievement(Type achievementType)
        {
            RegisterStandaloneModel(RegisteredAchievements, achievementType, typeof(AchievementModel),
                "achievement");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a model definition for fixed identity and per-run hook instances.
        ///         Retrieve it through <c>ModelDb.GetById</c> with its <c>ModelDb.GetId</c> identity.
        ///         STS2 0.113 accepts native run models and uses native lifecycle and hook dispatch.
        ///         Each registered run model gets a new mutable clone per run, including loaded runs.
        ///         Canonical queries return definitions, not the active instance.
        ///         Persistent data must be stored separately and restored explicitly when loading.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册模型定义，用于固定身份和每局独立的钩子实例。
        ///         可通过 <c>ModelDb.GetId</c> 取得身份后使用 <c>ModelDb.GetById</c> 查询。
        ///         STS2 0.113 接受原生局内模型，并使用原生生命周期与钩子分发。
        ///         已注册的局内模型在每局（包括读档）创建新的可变克隆。
        ///         规范查询返回定义而非当前局实例；持久数据应单独存储，并在读档时显式恢复。
        ///     </para>
        /// </summary>
        /// <typeparam name="TSingleton">
        ///     <para xml:lang="en">A closed concrete <see cref="RegisteredSingletonModel" /> type owned by this mod.</para>
        ///     <para xml:lang="zh-CN">由当前模组拥有的封闭具体 <see cref="RegisteredSingletonModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterSingleton<TSingleton>() where TSingleton : RegisteredSingletonModel
        {
            RegisterSingleton(typeof(TSingleton));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a canonical singleton before content registration freezes. Repeated registration by the same
        ///         owner is ignored; conflicting ownership or identity is rejected. STS2 0.113 and later require
        ///         native run models. Hook listeners are isolated by run;
        ///         registering a definition does not subscribe its canonical instance.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在内容注册冻结前注册规范单例。同一拥有者的重复注册会被忽略；拥有者或身份冲突会被拒绝。
        ///         STS2 0.113 及以上要求原生局内模型。
        ///         钩子实例按局隔离，注册定义不会将其规范实例订阅到钩子。
        ///     </para>
        /// </summary>
        /// <param name="singletonType">
        ///     <para xml:lang="en">A closed concrete <see cref="RegisteredSingletonModel" /> type owned by this mod.</para>
        ///     <para xml:lang="zh-CN">由当前模组拥有的封闭具体 <see cref="RegisteredSingletonModel" /> 类型。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="singletonType" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="singletonType" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The type is not a closed concrete subtype of the required singleton family.</para>
        ///     <para xml:lang="zh-CN">类型不是所需单例类型族的封闭具体派生类型。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Registration is frozen, or ownership or model identity conflicts.</para>
        ///     <para xml:lang="zh-CN">注册已冻结，或拥有者、模型身份存在冲突。</para>
        /// </exception>
        public void RegisterSingleton(Type singletonType)
        {
#if STS2_AT_LEAST_0_113_0
            RegisterStandaloneModel(RegisteredSingletons, singletonType, typeof(RegisteredSingletonModel), "run model");
#else
            RegisterStandaloneModel(RegisteredSingletons, singletonType, typeof(RegisteredSingletonModel), "singleton");
#endif
        }

        internal static Type[] GetRunModelTypes()
        {
            lock (SyncRoot)
                return
                [
#if STS2_AT_LEAST_0_113_0
                    .. RegisteredSingletons
#else
                    .. RegisteredSingletons.Where(typeof(Models.HookedSingletonModel).IsAssignableFrom)
#endif
                        .OrderBy(static type => type.FullName, StringComparer.Ordinal),
                ];
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a custom badge template type.</para>
        ///     <para xml:lang="zh-CN">注册自定义徽章模板类型。</para>
        /// </summary>
        /// <typeparam name="TBadge">
        ///     <para xml:lang="en">Concrete <see cref="ModBadgeTemplate" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModBadgeTemplate" /> 类型。</para>
        /// </typeparam>
        public void RegisterBadge<TBadge>() where TBadge : ModBadgeTemplate
        {
            RegisterBadge(typeof(TBadge));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a custom badge template type.</para>
        ///     <para xml:lang="zh-CN">注册自定义徽章模板类型。</para>
        /// </summary>
        /// <param name="badgeType">
        ///     <para xml:lang="en">Concrete <see cref="ModBadgeTemplate" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModBadgeTemplate" /> 类型。</para>
        /// </param>
        public void RegisterBadge(Type badgeType)
        {
            EnsureBadgeType(badgeType, nameof(badgeType));
            EnsureMutable($"register badge '{badgeType.Name}'");

            lock (SyncRoot)
            {
                RememberOwner(badgeType);
                if (!RegisteredBadges.Add(badgeType))
                {
                    _logger.Debug($"[Content] Skipping duplicate badge registration: {badgeType.Name}");
                    return;
                }
            }

            _logger.Info($"[Content] Registered badge: {badgeType.Name}");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod modifier as a good daily modifier in the patched
        ///         <see cref="ModelDb.GoodModifiers" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">将模组修正项注册为正面每日修正项，使其纳入修补后的 <see cref="ModelDb.GoodModifiers" /> 列表。</para>
        /// </summary>
        /// <typeparam name="TModifier">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterGoodModifier<TModifier>() where TModifier : ModifierModel
        {
            RegisterGoodModifier(typeof(TModifier));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="modifierType" /> as a good daily modifier.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="modifierType" /> 注册为正面每日修正项。</para>
        /// </summary>
        /// <param name="modifierType">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </param>
        public void RegisterGoodModifier(Type modifierType)
        {
            RegisterGoodModifier(modifierType, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a mod modifier as a good daily modifier with explicit list placement.</para>
        ///     <para xml:lang="zh-CN">将模组修正项注册为正面每日修正项，并指定其列表位置。</para>
        /// </summary>
        /// <typeparam name="TModifier">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="modifierListSortOrder">
        ///     <para xml:lang="en">
        ///         List placement sort order. Negative values insert before vanilla modifiers and non-negative values
        ///         insert after, sorted ascending within each segment.
        ///     </para>
        ///     <para xml:lang="zh-CN">列表位置排序值；负值插入原版修正项之前，非负值插入之后，各段内按升序排列。</para>
        /// </param>
        public void RegisterGoodModifier<TModifier>(int modifierListSortOrder) where TModifier : ModifierModel
        {
            RegisterGoodModifier(typeof(TModifier), modifierListSortOrder);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="modifierType" /> as a good daily modifier with explicit list
        ///         placement.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <paramref name="modifierType" /> 注册为正面每日修正项，并指定其列表位置。</para>
        /// </summary>
        /// <param name="modifierType">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </param>
        /// <param name="modifierListSortOrder">
        ///     <para xml:lang="en">
        ///         List placement sort order. Negative values insert before vanilla modifiers and non-negative values
        ///         insert after, sorted ascending within each segment.
        ///     </para>
        ///     <para xml:lang="zh-CN">列表位置排序值；负值插入原版修正项之前，非负值插入之后，各段内按升序排列。</para>
        /// </param>
        public void RegisterGoodModifier(Type modifierType, int modifierListSortOrder)
        {
            RegisterModifier(RegisteredGoodModifiers, modifierType, modifierListSortOrder, "good modifier");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mod modifier as a bad daily modifier in the patched
        ///         <see cref="ModelDb.BadModifiers" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">将模组修正项注册为负面每日修正项，使其纳入修补后的 <see cref="ModelDb.BadModifiers" /> 列表。</para>
        /// </summary>
        /// <typeparam name="TModifier">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterBadModifier<TModifier>() where TModifier : ModifierModel
        {
            RegisterBadModifier(typeof(TModifier));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="modifierType" /> as a bad daily modifier.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="modifierType" /> 注册为负面每日修正项。</para>
        /// </summary>
        /// <param name="modifierType">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </param>
        public void RegisterBadModifier(Type modifierType)
        {
            RegisterBadModifier(modifierType, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a mod modifier as a bad daily modifier with explicit list placement.</para>
        ///     <para xml:lang="zh-CN">将模组修正项注册为负面每日修正项，并指定其列表位置。</para>
        /// </summary>
        /// <typeparam name="TModifier">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="modifierListSortOrder">
        ///     <para xml:lang="en">
        ///         List placement sort order. Negative values insert before vanilla modifiers and non-negative values
        ///         insert after, sorted ascending within each segment.
        ///     </para>
        ///     <para xml:lang="zh-CN">列表位置排序值；负值插入原版修正项之前，非负值插入之后，各段内按升序排列。</para>
        /// </param>
        public void RegisterBadModifier<TModifier>(int modifierListSortOrder) where TModifier : ModifierModel
        {
            RegisterBadModifier(typeof(TModifier), modifierListSortOrder);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="modifierType" /> as a bad daily modifier with explicit list
        ///         placement.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <paramref name="modifierType" /> 注册为负面每日修正项，并指定其列表位置。</para>
        /// </summary>
        /// <param name="modifierType">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </param>
        /// <param name="modifierListSortOrder">
        ///     <para xml:lang="en">
        ///         List placement sort order. Negative values insert before vanilla modifiers and non-negative values
        ///         insert after, sorted ascending within each segment.
        ///     </para>
        ///     <para xml:lang="zh-CN">列表位置排序值；负值插入原版修正项之前，非负值插入之后，各段内按升序排列。</para>
        /// </param>
        public void RegisterBadModifier(Type modifierType, int modifierListSortOrder)
        {
            RegisterModifier(RegisteredBadModifiers, modifierType, modifierListSortOrder, "bad modifier");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mutually exclusive modifier group in the patched
        ///         <see cref="ModelDb.MutuallyExclusiveModifiers" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册互斥修正项组，使其纳入修补后的 <see cref="ModelDb.MutuallyExclusiveModifiers" /> 列表。</para>
        /// </summary>
        /// <param name="modifierTypes">
        ///     <para xml:lang="en">At least two distinct concrete <see cref="ModifierModel" /> types that cannot appear together.</para>
        ///     <para xml:lang="zh-CN">至少两个互不相同的具体 <see cref="ModifierModel" /> 类型，它们不能同时出现。</para>
        /// </param>
        public void RegisterMutuallyExclusiveModifierGroup(params Type[] modifierTypes)
        {
            RegisterMutuallyExclusiveModifierGroup((IReadOnlyList<Type>)modifierTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a mutually exclusive modifier group in the patched
        ///         <see cref="ModelDb.MutuallyExclusiveModifiers" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册互斥修正项组，使其纳入修补后的 <see cref="ModelDb.MutuallyExclusiveModifiers" /> 列表。</para>
        /// </summary>
        /// <param name="modifierTypes">
        ///     <para xml:lang="en">At least two distinct concrete <see cref="ModifierModel" /> types that cannot appear together.</para>
        ///     <para xml:lang="zh-CN">至少两个互不相同的具体 <see cref="ModifierModel" /> 类型，它们不能同时出现。</para>
        /// </param>
        public void RegisterMutuallyExclusiveModifierGroup(IReadOnlyList<Type> modifierTypes)
        {
            ArgumentNullException.ThrowIfNull(modifierTypes);

            if (modifierTypes.Count < 2)
                throw new ArgumentException(
                    "At least two modifier types are required for a mutually exclusive group.",
                    nameof(modifierTypes));

            var members = new HashSet<Type>();
            foreach (var modifierType in modifierTypes)
            {
                EnsureModelType(modifierType, typeof(ModifierModel), nameof(modifierTypes));
                members.Add(modifierType);
            }

            if (members.Count < 2)
                throw new ArgumentException(
                    "At least two distinct modifier types are required for a mutually exclusive group.",
                    nameof(modifierTypes));

            EnsureMutable("register mutually exclusive modifier group");
            foreach (var modifierType in members)
            {
                PrimeOwnedType(modifierType);
                RegistrationConflictDetector.ThrowIfModelIdConflicts(modifierType);
            }

            lock (SyncRoot)
            {
                RegisteredMutuallyExclusiveModifierGroups.Add(members);
            }

            _logger.Info(
                $"[Content] Registered mutually exclusive modifier group: {string.Join(", ", members.Select(static t => t.Name))}");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a shared card-pool model for inclusion in <see cref="ModelDb.AllSharedCardPools" />.</para>
        ///     <para xml:lang="zh-CN">注册共享卡牌池模型，使其纳入 <see cref="ModelDb.AllSharedCardPools" />。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterSharedCardPool<TPool>() where TPool : CardPoolModel
        {
            RegisterSharedCardPool(typeof(TPool));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="poolType" /> for inclusion in
        ///         <see cref="ModelDb.AllSharedCardPools" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="poolType" />，使其纳入 <see cref="ModelDb.AllSharedCardPools" />。</para>
        /// </summary>
        /// <param name="poolType">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </param>
        public void RegisterSharedCardPool(Type poolType)
        {
            RegisterStandaloneModel(RegisteredSharedCardPools, poolType, typeof(CardPoolModel),
                "shared card pool");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a shared relic-pool model for inclusion in the patched
        ///         <see cref="ModelDb.AllRelicPools" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册共享遗物池模型，使其纳入修补后的 <see cref="ModelDb.AllRelicPools" /> 列表。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="RelicPoolModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="RelicPoolModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterSharedRelicPool<TPool>() where TPool : RelicPoolModel
        {
            RegisterSharedRelicPool(typeof(TPool));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="poolType" /> for inclusion in the patched
        ///         <see cref="ModelDb.AllRelicPools" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="poolType" />，使其纳入修补后的 <see cref="ModelDb.AllRelicPools" /> 列表。</para>
        /// </summary>
        /// <param name="poolType">
        ///     <para xml:lang="en">Concrete <see cref="RelicPoolModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="RelicPoolModel" /> 类型。</para>
        /// </param>
        public void RegisterSharedRelicPool(Type poolType)
        {
            RegisterStandaloneModel(RegisteredSharedRelicPools, poolType, typeof(RelicPoolModel),
                "shared relic pool");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a shared potion-pool model for inclusion in the patched
        ///         <see cref="ModelDb.AllPotionPools" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册共享药水池模型，使其纳入修补后的 <see cref="ModelDb.AllPotionPools" /> 列表。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="PotionPoolModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PotionPoolModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterSharedPotionPool<TPool>() where TPool : PotionPoolModel
        {
            RegisterSharedPotionPool(typeof(TPool));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="poolType" /> for inclusion in the patched
        ///         <see cref="ModelDb.AllPotionPools" /> list.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="poolType" />，使其纳入修补后的 <see cref="ModelDb.AllPotionPools" /> 列表。</para>
        /// </summary>
        /// <param name="poolType">
        ///     <para xml:lang="en">Concrete <see cref="PotionPoolModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PotionPoolModel" /> 类型。</para>
        /// </param>
        public void RegisterSharedPotionPool(Type poolType)
        {
            RegisterStandaloneModel(RegisteredSharedPotionPools, poolType, typeof(PotionPoolModel),
                "shared potion pool");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a shared event model for inclusion in shared-event enumerations.</para>
        ///     <para xml:lang="zh-CN">注册共享事件模型，使其纳入共享事件枚举。</para>
        /// </summary>
        /// <typeparam name="TEvent">
        ///     <para xml:lang="en">Concrete <see cref="EventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EventModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterSharedEvent<TEvent>() where TEvent : EventModel
        {
            RegisterSharedEvent(typeof(TEvent));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="eventType" /> for inclusion in shared-event enumerations.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="eventType" />，使其纳入共享事件枚举。</para>
        /// </summary>
        /// <param name="eventType">
        ///     <para xml:lang="en">Concrete <see cref="EventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EventModel" /> 类型。</para>
        /// </param>
        public void RegisterSharedEvent(Type eventType)
        {
            RegisterStandaloneModel(RegisteredSharedEvents, eventType, typeof(EventModel), "shared event");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers an encounter model scoped to <typeparamref name="TAct" />.</para>
        ///     <para xml:lang="zh-CN">注册作用域限定为 <typeparamref name="TAct" /> 的遭遇模型。</para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type that owns the encounter.</para>
        ///     <para xml:lang="zh-CN">所属的具体 <see cref="ActModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TEncounter">
        ///     <para xml:lang="en">Concrete <see cref="EncounterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EncounterModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterActEncounter<TAct, TEncounter>()
            where TAct : ActModel
            where TEncounter : EncounterModel
        {
            RegisterActEncounter(typeof(TAct), typeof(TEncounter));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="encounterType" /> scoped to <paramref name="actType" />.</para>
        ///     <para xml:lang="zh-CN">注册作用域限定为 <paramref name="actType" /> 的 <paramref name="encounterType" />。</para>
        /// </summary>
        /// <param name="actType">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type that owns the encounter.</para>
        ///     <para xml:lang="zh-CN">所属的具体 <see cref="ActModel" /> 类型。</para>
        /// </param>
        /// <param name="encounterType">
        ///     <para xml:lang="en">Concrete <see cref="EncounterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EncounterModel" /> 类型。</para>
        /// </param>
        public void RegisterActEncounter(Type actType, Type encounterType)
        {
            RegisterScopedModel(RegisteredActEncounters, actType, encounterType, typeof(ActModel),
                typeof(EncounterModel), "act encounter");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a global encounter appended to every act's <see cref="ActModel.GenerateAllEncounters" />
        ///         result, after vanilla and act-scoped mod encounters. Use
        ///         <see cref="RegisterActEncounter{TAct,TEncounter}" /> for an encounter belonging to only one act.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册全局遭遇，并将其追加到每个阶段的 <see cref="ActModel.GenerateAllEncounters" /> 结果中，
        ///         位于原版和阶段作用域模组遭遇之后。若遭遇仅属于一个阶段，请使用
        ///         <see cref="RegisterActEncounter{TAct,TEncounter}" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEncounter">
        ///     <para xml:lang="en">Concrete <see cref="EncounterModel" /> type to register globally.</para>
        ///     <para xml:lang="zh-CN">要全局注册的具体 <see cref="EncounterModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterGlobalEncounter<TEncounter>() where TEncounter : EncounterModel
        {
            RegisterGlobalEncounter(typeof(TEncounter));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="encounterType" /> as a global encounter.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="encounterType" /> 注册为全局遭遇。</para>
        /// </summary>
        /// <param name="encounterType">
        ///     <para xml:lang="en">Concrete <see cref="EncounterModel" /> type to register globally.</para>
        ///     <para xml:lang="zh-CN">要全局注册的具体 <see cref="EncounterModel" /> 类型。</para>
        /// </param>
        public void RegisterGlobalEncounter(Type encounterType)
        {
            RegisterStandaloneModel(RegisteredGlobalEncounters, encounterType, typeof(EncounterModel),
                "global encounter");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers an event model scoped to <typeparamref name="TAct" />.</para>
        ///     <para xml:lang="zh-CN">注册作用域限定为 <typeparamref name="TAct" /> 的事件模型。</para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type that owns the event.</para>
        ///     <para xml:lang="zh-CN">所属的具体 <see cref="ActModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TEvent">
        ///     <para xml:lang="en">Concrete <see cref="EventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EventModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterActEvent<TAct, TEvent>()
            where TAct : ActModel
            where TEvent : EventModel
        {
            RegisterActEvent(typeof(TAct), typeof(TEvent));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="eventType" /> scoped to <paramref name="actType" />.</para>
        ///     <para xml:lang="zh-CN">注册作用域限定为 <paramref name="actType" /> 的 <paramref name="eventType" />。</para>
        /// </summary>
        /// <param name="actType">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type that owns the event.</para>
        ///     <para xml:lang="zh-CN">所属的具体 <see cref="ActModel" /> 类型。</para>
        /// </param>
        /// <param name="eventType">
        ///     <para xml:lang="en">Concrete <see cref="EventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EventModel" /> 类型。</para>
        /// </param>
        public void RegisterActEvent(Type actType, Type eventType)
        {
            RegisterScopedModel(RegisteredActEvents, actType, eventType, typeof(ActModel), typeof(EventModel),
                "act event");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a shared ancient event model for inclusion in ancient-event enumerations.</para>
        ///     <para xml:lang="zh-CN">注册共享先古之民事件模型，使其纳入先古之民事件枚举。</para>
        /// </summary>
        /// <typeparam name="TAncient">
        ///     <para xml:lang="en">Concrete <see cref="AncientEventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体先古之民事件模型 <see cref="AncientEventModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterSharedAncient<TAncient>() where TAncient : AncientEventModel
        {
            RegisterSharedAncient(typeof(TAncient));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="ancientType" /> for inclusion in ancient-event enumerations.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="ancientType" />，使其纳入先古之民事件枚举。</para>
        /// </summary>
        /// <param name="ancientType">
        ///     <para xml:lang="en">Concrete <see cref="AncientEventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体先古之民事件模型 <see cref="AncientEventModel" /> 类型。</para>
        /// </param>
        public void RegisterSharedAncient(Type ancientType)
        {
            RegisterStandaloneModel(RegisteredSharedAncients, ancientType, typeof(AncientEventModel),
                "shared ancient");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers an ancient event model scoped to <typeparamref name="TAct" />.</para>
        ///     <para xml:lang="zh-CN">注册作用域限定为 <typeparamref name="TAct" /> 的先古之民事件模型。</para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type that owns the ancient event.</para>
        ///     <para xml:lang="zh-CN">所属的具体 <see cref="ActModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TAncient">
        ///     <para xml:lang="en">Concrete <see cref="AncientEventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体先古之民事件模型 <see cref="AncientEventModel" /> 类型。</para>
        /// </typeparam>
        public void RegisterActAncient<TAct, TAncient>()
            where TAct : ActModel
            where TAncient : AncientEventModel
        {
            RegisterActAncient(typeof(TAct), typeof(TAncient));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="ancientType" /> scoped to <paramref name="actType" />.</para>
        ///     <para xml:lang="zh-CN">注册作用域限定为 <paramref name="actType" /> 的 <paramref name="ancientType" />。</para>
        /// </summary>
        /// <param name="actType">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type that owns the ancient event.</para>
        ///     <para xml:lang="zh-CN">所属的具体 <see cref="ActModel" /> 类型。</para>
        /// </param>
        /// <param name="ancientType">
        ///     <para xml:lang="en">Concrete <see cref="AncientEventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体先古之民事件模型 <see cref="AncientEventModel" /> 类型。</para>
        /// </param>
        public void RegisterActAncient(Type actType, Type ancientType)
        {
            RegisterScopedModel(RegisteredActAncients, actType, ancientType, typeof(ActModel),
                typeof(AncientEventModel), "act ancient");
        }

        internal static void FreezeRegistrations(string reason)
        {
            lock (SyncRoot)
            {
                if (IsFrozen)
                    return;

                StartupContentCache.FinishRegistration();
                IsFrozen = true;
                foreach (var registry in Registries.Values)
                    registry._freezeReason = reason;
            }

            ContentSourceHoverTipFactory.FreezeRegistrations();
            ResolvedModelCache.MarkFrozen();

            foreach (var registry in Registries.Values)
                registry._logger.Info($"[Content] Content registration is now frozen ({reason}).");

            RitsuLibFramework.PublishLifecycleEvent(
                new ContentRegistrationClosedEvent(reason, DateTimeOffset.UtcNow),
                nameof(ContentRegistrationClosedEvent)
            );
        }

        internal static void ValidateFrozenModelReferences()
        {
            ContentModelReference[] references;
            lock (SyncRoot)
            {
                var list = new List<ContentModelReference>();
                AddMany(list, RegisteredPoolContent.SelectMany(static entry => new[]
                {
                    new ContentModelReference(entry.PoolType, typeof(AbstractModel), "registered pool"),
                    new ContentModelReference(entry.ModelType, typeof(AbstractModel), "registered pool content"),
                }));
                AddMany(list, RegisteredCharacterStarterContent.SelectMany(static entry => new[]
                {
                    new ContentModelReference(entry.CharacterType, typeof(CharacterModel),
                        "registered starter character"),
                    new ContentModelReference(entry.ModelType, typeof(AbstractModel),
                        $"registered starter {entry.Kind}"),
                }));
                AddMany(list, RegisteredCharacters.Select(static type =>
                    new ContentModelReference(type, typeof(CharacterModel), "registered character")));
                AddMany(list, RegisteredActs.Select(static type =>
                    new ContentModelReference(type, typeof(ActModel), "registered act")));
                AddMany(list, RegisteredMonsters.Select(static type =>
                    new ContentModelReference(type, typeof(MonsterModel), "registered monster")));
                AddMany(list, RegisteredPowers.Select(static type =>
                    new ContentModelReference(type, typeof(PowerModel), "registered power")));
                AddMany(list, RegisteredOrbs.Select(static type =>
                    new ContentModelReference(type, typeof(OrbModel), "registered orb")));
                AddMany(list, RegisteredModelCapabilities.Select(static type =>
                    new ContentModelReference(type, typeof(ModelCapability), "registered model capability")));
                AddMany(list, RegisteredEnchantments.Select(static type =>
                    new ContentModelReference(type, typeof(EnchantmentModel), "registered enchantment")));
                AddMany(list, RegisteredAfflictions.Select(static type =>
                    new ContentModelReference(type, typeof(AfflictionModel), "registered affliction")));
                AddMany(list, RegisteredAchievements.Select(static type =>
                    new ContentModelReference(type, typeof(AchievementModel), "registered achievement")));
                AddMany(list, RegisteredSingletons.Select(static type =>
                    new ContentModelReference(type, typeof(RegisteredSingletonModel), "registered singleton")));
                AddMany(list, RegisteredSharedCardPools.Select(static type =>
                    new ContentModelReference(type, typeof(CardPoolModel), "registered shared card pool")));
                AddMany(list, RegisteredSharedRelicPools.Select(static type =>
                    new ContentModelReference(type, typeof(RelicPoolModel), "registered shared relic pool")));
                AddMany(list, RegisteredSharedPotionPools.Select(static type =>
                    new ContentModelReference(type, typeof(PotionPoolModel), "registered shared potion pool")));
                AddMany(list, RegisteredGoodModifiers.Select(static registration =>
                    new ContentModelReference(registration.ModifierType, typeof(ModifierModel),
                        "registered good modifier")));
                AddMany(list, RegisteredBadModifiers.Select(static registration =>
                    new ContentModelReference(registration.ModifierType, typeof(ModifierModel),
                        "registered bad modifier")));
                AddMany(list, RegisteredSharedEvents.Select(static type =>
                    new ContentModelReference(type, typeof(EventModel), "registered shared event")));
                AddMany(list, RegisteredSharedAncients.Select(static type =>
                    new ContentModelReference(type, typeof(AncientEventModel), "registered shared ancient")));
                AddScoped(list, RegisteredActEncounters, typeof(ActModel), typeof(EncounterModel),
                    "registered act encounter");
                AddMany(list, RegisteredGlobalEncounters.Select(static type =>
                    new ContentModelReference(type, typeof(EncounterModel), "registered global encounter")));
                AddScoped(list, RegisteredActEvents, typeof(ActModel), typeof(EventModel),
                    "registered act event");
                AddScoped(list, RegisteredActAncients, typeof(ActModel), typeof(AncientEventModel),
                    "registered act ancient");

                references =
                [
                    .. list
                        .DistinctBy(static reference => (reference.ModelType, reference.ExpectedBaseType,
                            reference.Description)),
                ];
            }

            foreach (var reference in references)
            {
                TryGetOwnerModId(reference.ModelType, out var owner);
                RegistrationFreezeDiagnostics.WarnMissingModelType(
                    "Content",
                    owner,
                    reference.Description,
                    reference.ModelType,
                    reference.ExpectedBaseType);
            }

            return;

            static void AddMany(List<ContentModelReference> list, IEnumerable<ContentModelReference> values)
            {
                list.AddRange(values);
            }

            static void AddScoped(List<ContentModelReference> list, Dictionary<Type, HashSet<Type>> registry,
                Type expectedScopeType, Type expectedModelType, string description)
            {
                foreach (var (scopeType, modelTypes) in registry)
                {
                    list.Add(new(scopeType, expectedScopeType, $"{description} scope"));
                    list.AddRange(modelTypes.Select(modelType =>
                        new ContentModelReference(modelType, expectedModelType, description)));
                }
            }
        }

        internal static IEnumerable<CharacterModel> AppendCharacters(IEnumerable<CharacterModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.Characters, source);
        }

        internal static IEnumerable<CharacterModel> GetModCharacters()
        {
            return ResolvedModelCache.GetGlobal<CharacterModel>(ContentCatalogId.Characters);
        }

        internal static bool IsRegisteredCharacter(Type characterType)
        {
            lock (SyncRoot)
            {
                return RegisteredCharacters.Contains(characterType);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets a snapshot of registered model types with ownership, resolved ID, and public-entry diagnostics.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取已注册模型类型的快照，其中包含所有者、已解析 ID 和公共条目诊断信息。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">An array of snapshots ordered by owning mod ID and model type name.</para>
        ///     <para xml:lang="zh-CN">按所属模组 ID 与模型类型名排序的已注册类型快照数组。</para>
        /// </returns>
        public static ModContentRegisteredTypeSnapshot[] GetRegisteredTypeSnapshots()
        {
            lock (SyncRoot)
            {
                return
                [
                    .. RegisteredTypeOwners
                        .OrderBy(kvp => kvp.Value, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(kvp => kvp.Key.FullName, StringComparer.Ordinal)
                        .Select(kvp =>
                        {
                            var modelType = kvp.Key;
                            var modId = kvp.Value;
                            var modelDbId = TryGetModelDbId(modelType);
                            var expectedPublicEntry =
                                TryGetExpectedPublicEntry(modelType, modId, out var hasExplicitOverride);
                            var typeNamePublicEntry = TryGetTypeNamePublicEntry(modelType);
                            return new ModContentRegisteredTypeSnapshot(
                                modId,
                                modelType,
                                modelDbId,
                                expectedPublicEntry,
                                hasExplicitOverride,
                                typeNamePublicEntry);
                        }),
                ];
            }

            static ModelId? TryGetModelDbId(Type modelType)
            {
                if (!typeof(AbstractModel).IsAssignableFrom(modelType))
                    return null;

                try
                {
                    return ModelDb.GetId(modelType);
                }
                catch
                {
                    return null;
                }
            }

            static string? TryGetExpectedPublicEntry(Type modelType, string modId, out bool hasExplicitOverride)
            {
                hasExplicitOverride = false;
                if (!typeof(AbstractModel).IsAssignableFrom(modelType))
                    return null;

                if (FixedPublicEntryOverrides.TryGetValue(modelType, out var entry))
                {
                    hasExplicitOverride = true;
                    return entry;
                }

                try
                {
                    hasExplicitOverride = false;
                    return GetFixedPublicEntry(modId, modelType);
                }
                catch
                {
                    hasExplicitOverride = false;
                    return null;
                }
            }

            static string? TryGetTypeNamePublicEntry(Type modelType)
            {
                if (!typeof(AbstractModel).IsAssignableFrom(modelType))
                    return null;

                try
                {
                    var typeStem = NormalizePublicStem(modelType.Name);
                    var categoryStem = NormalizePublicStem(ModelDb.GetCategory(modelType));
                    return $"{categoryStem}_{typeStem}";
                }
                catch
                {
                    return null;
                }
            }
        }

        internal static Type[] GetRegisteredCharacterStarterCards(Type characterType)
        {
            return GetRegisteredCharacterStarterTypes(characterType, CharacterStarterContentKind.Card);
        }

        internal static Type[] GetRegisteredCharacterStarterRelics(Type characterType)
        {
            return GetRegisteredCharacterStarterTypes(characterType, CharacterStarterContentKind.Relic);
        }

        internal static Type[] GetRegisteredCharacterStarterPotions(Type characterType)
        {
            return GetRegisteredCharacterStarterTypes(characterType, CharacterStarterContentKind.Potion);
        }

        internal static IEnumerable<EventModel> AppendSharedEvents(IEnumerable<EventModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.SharedEvents, source);
        }

        internal static IEnumerable<EventModel> AppendAllEvents(IEnumerable<EventModel> source)
        {
            var merged = AppendSharedEvents(source);
            var catalog = GetCatalog(ContentCatalogId.ActEvents);
            var actTypes = GetRegisteredActEventScopeTypes();
            var additional = actTypes
                .SelectMany(static actType =>
                    ResolvedModelCache.GetScoped<EventModel>(ContentCatalogId.ActEvents, actType))
                .ToArray();
            return ContentMergeStrategies.GetEnumerable<EventModel>(catalog.MergeMode).Merge(merged, additional);
        }

        internal static IEnumerable<ActModel> AppendActs(IEnumerable<ActModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.Acts, source);
        }

        internal static Type[] GetRegisteredActTypes()
        {
            lock (SyncRoot)
            {
                return [.. RegisteredActs];
            }
        }

        private static Type[] GetRegisteredActEventScopeTypes()
        {
            lock (SyncRoot)
            {
                return [.. RegisteredActEvents.Keys];
            }
        }

        internal static IEnumerable<PowerModel> AppendPowers(IEnumerable<PowerModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.Powers, source);
        }

        internal static IEnumerable<OrbModel> AppendOrbs(IEnumerable<OrbModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.Orbs, source);
        }

        internal static IEnumerable<EnchantmentModel> AppendEnchantments(IEnumerable<EnchantmentModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.Enchantments, source);
        }

        internal static IEnumerable<AfflictionModel> AppendAfflictions(IEnumerable<AfflictionModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.Afflictions, source);
        }

        internal static IReadOnlyList<AchievementModel> AppendAchievements(IReadOnlyList<AchievementModel> source)
        {
            return MergeGlobalCatalogList(ContentCatalogId.Achievements, source);
        }

        internal static IReadOnlyList<ModifierModel> AppendGoodModifiers(IReadOnlyList<ModifierModel> source)
        {
            lock (SyncRoot)
            {
                return ModifierContentMerge.InsertModifiers(source, RegisteredGoodModifiers);
            }
        }

        internal static IReadOnlyList<ModifierModel> AppendBadModifiers(IReadOnlyList<ModifierModel> source)
        {
            lock (SyncRoot)
            {
                return ModifierContentMerge.InsertModifiers(source, RegisteredBadModifiers);
            }
        }

        internal static IReadOnlyList<IReadOnlySet<ModifierModel>> AppendMutuallyExclusiveModifiers(
            IReadOnlyList<IReadOnlySet<ModifierModel>> source)
        {
            lock (SyncRoot)
            {
                return ModifierContentMerge.MergeMutuallyExclusiveModifiers(source,
                    RegisteredMutuallyExclusiveModifierGroups);
            }
        }

        internal static IEnumerable<RelicPoolModel> AppendSharedRelicPools(IEnumerable<RelicPoolModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.SharedRelicPools, source);
        }

        internal static IEnumerable<RelicModel> AppendRegisteredRelics(IEnumerable<RelicModel> source)
        {
            Type[] relicTypes;
            lock (SyncRoot)
            {
                relicTypes =
                [
                    .. RegisteredPoolContent
                        .Select(static entry => entry.ModelType)
                        .Where(static type => typeof(RelicModel).IsAssignableFrom(type))
                        .Distinct(),
                ];
            }

            var additional = ResolveExistingModels<RelicModel>(relicTypes);
            return ContentMergeStrategies.GetEnumerable<RelicModel>(ContentMergeMode.AppendDistinctById)
                .Merge(source, additional);
        }

        internal static IEnumerable<PotionPoolModel> AppendSharedPotionPools(IEnumerable<PotionPoolModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.SharedPotionPools, source);
        }

        internal static IEnumerable<CardPoolModel> AppendSharedCardPools(IEnumerable<CardPoolModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.SharedCardPools, source);
        }

        internal static IEnumerable<EventModel> AppendActEvents(ActModel act, IEnumerable<EventModel> source)
        {
            return MergeScopedCatalog(ContentCatalogId.ActEvents, act.GetType(), source);
        }

        internal static IEnumerable<EncounterModel> AppendActEncounters(ActModel act,
            IEnumerable<EncounterModel> source)
        {
            return MergeScopedCatalog(ContentCatalogId.ActEncounters, act.GetType(), source);
        }

        internal static IEnumerable<EncounterModel> AppendGlobalEncounters(IEnumerable<EncounterModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.GlobalEncounters, source);
        }

        internal static IEnumerable<MonsterModel> AppendRegisteredMonsters(IEnumerable<MonsterModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.Monsters, source);
        }

        internal static IEnumerable<AncientEventModel> AppendSharedAncients(IEnumerable<AncientEventModel> source)
        {
            return MergeGlobalCatalog(ContentCatalogId.SharedAncients, source);
        }

        internal static IEnumerable<AncientEventModel> AppendAllAncients(IEnumerable<AncientEventModel> source)
        {
            var merged = AppendSharedAncients(source);
            var catalog = GetCatalog(ContentCatalogId.ActAncients);
            Type[] ancientTypes;
            lock (SyncRoot)
            {
                ancientTypes =
                [
                    .. RegisteredActAncients.Values
                        .SelectMany(static set => set)
                        .Distinct(),
                ];
            }

            var additional = ResolveExistingModels<AncientEventModel>(ancientTypes);
            return ContentMergeStrategies.GetEnumerable<AncientEventModel>(catalog.MergeMode).Merge(merged, additional);
        }

        internal static IEnumerable<AncientEventModel> AppendActAncients(ActModel act,
            IEnumerable<AncientEventModel> source)
        {
            return MergeScopedCatalog(ContentCatalogId.ActAncients, act.GetType(), source);
        }

        private static TModel[] ResolveExistingModels<TModel>(IEnumerable<Type> modelTypes)
            where TModel : AbstractModel
        {
            return
            [
                .. modelTypes
                    .OrderBy(static type => type.FullName ?? type.Name, StringComparer.Ordinal)
                    .Select(static type => ModelDb.GetByIdOrNull<TModel>(ModelDb.GetId(type)))
                    .OfType<TModel>(),
            ];
        }

        internal static Type[] GetRegisteredBadgeTypes()
        {
            lock (SyncRoot)
            {
                return
                [
                    .. RegisteredBadges
                        .OrderBy(static t => t.FullName ?? t.Name, StringComparer.Ordinal),
                ];
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Injects RitsuLib-registered types from <see cref="Assembly.IsDynamic" /> assemblies into
        ///         <see cref="ModelDb" /> before <c>Init</c> finishes populating <c>_contentById</c>. The game's subtype
        ///         scan discovers static mod DLL types, but not Reflection.Emit placeholder types.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <c>Init</c> 完成填充 <c>_contentById</c> 前，将位于 <see cref="Assembly.IsDynamic" />
        ///         程序集中的 RitsuLib 注册类型注入 <see cref="ModelDb" />。游戏的子类型扫描能够发现静态模组
        ///         DLL 中的类型，但无法发现通过 Reflection.Emit 生成的占位类型。
        ///     </para>
        /// </summary>
        internal static void InjectDynamicRegisteredModels()
        {
            Type[] typesToInject;

            lock (SyncRoot)
            {
                typesToInject =
                [
                    .. RegisteredPoolContent
                        .SelectMany(static entry => new[] { entry.PoolType, entry.ModelType })
                        .Concat(RegisteredCharacters)
                        .Concat(RegisteredActs)
                        .Concat(RegisteredMonsters)
                        .Concat(RegisteredPowers)
                        .Concat(RegisteredOrbs)
                        .Concat(RegisteredModelCapabilities)
                        .Concat(RegisteredEnchantments)
                        .Concat(RegisteredAfflictions)
                        .Concat(RegisteredAchievements)
                        .Concat(RegisteredSingletons)
                        .Concat(RegisteredSharedCardPools)
                        .Concat(RegisteredSharedRelicPools)
                        .Concat(RegisteredSharedPotionPools)
                        .Concat(RegisteredGoodModifiers.Select(static registration => registration.ModifierType))
                        .Concat(RegisteredBadModifiers.Select(static registration => registration.ModifierType))
                        .Concat(RegisteredMutuallyExclusiveModifierGroups.SelectMany(static group => group))
                        .Concat(RegisteredSharedEvents)
                        .Concat(RegisteredSharedAncients)
                        .Concat(RegisteredActEncounters.Values.SelectMany(static set => set))
                        .Concat(RegisteredGlobalEncounters)
                        .Concat(RegisteredActEvents.Values.SelectMany(static set => set))
                        .Concat(RegisteredActAncients.Values.SelectMany(static set => set))
                        .Distinct()
                        .Where(static t => t.Assembly.IsDynamic)
                        .OrderBy(static t => t.FullName ?? t.Name, StringComparer.Ordinal),
                ];
            }

            foreach (var type in typesToInject)
                ModelDb.Inject(type);
        }

        private static Type[] GetCharacterPoolTypes(Type characterType)
        {
            for (var type = characterType; type != null; type = type.BaseType)
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ModCharacterTemplate<,,>))
                    return type.GetGenericArguments();
            return [];
        }

        private bool IsOwnedCharacterPool(Type poolType, Type characterType)
        {
            if (poolType.Assembly == typeof(CharacterModel).Assembly || RegisteredTypeOwners.ContainsKey(poolType))
                return false;
            if (poolType.Assembly == characterType.Assembly)
                return true;
            return Sts2ModManagerCompat.EnumerateModsForManifestLookup().Any(mod =>
                string.Equals(mod.manifest?.id, ModId, StringComparison.OrdinalIgnoreCase) &&
                Sts2ModManagerCompat.GetAssemblies(mod).Contains(poolType.Assembly));
        }

        private void RegisterPoolModel(
            Type poolType,
            Type modelType,
            Type expectedPoolBaseType,
            Type expectedModelBaseType,
            string contentKind,
            ModelPublicEntryOptions publicEntry = default)
        {
            EnsureModelType(poolType, expectedPoolBaseType, nameof(poolType));
            EnsureModelType(modelType, expectedModelBaseType, nameof(modelType));
            EnsureMutable($"register {contentKind} '{modelType.Name}' into pool '{poolType.Name}'");
            PrimeOwnedType(modelType);
            ApplyFixedPublicEntryForModel(modelType, publicEntry);
            RegistrationConflictDetector.ThrowIfModelIdConflicts(poolType);
            RegistrationConflictDetector.ThrowIfModelIdConflicts(modelType);
            var modelLabel = FormatModelForLog(modelType);

            lock (SyncRoot)
            {
                if (RegisteredPoolContent.Contains((poolType, modelType)))
                {
                    _logger.Debug(
                        $"[Content] Skipping duplicate {contentKind} registration: {modelLabel} -> {poolType.Name}");
                    return;
                }

                ModHelper.AddModelToPool(poolType, modelType);
                RegisteredPoolContent.Add((poolType, modelType));
                RememberOwner(modelType);
            }

            _logger.Info($"[Content] Registered {contentKind}: {modelLabel} -> {poolType.Name}");
        }

        private void RegisterCharacterStarterModel(Type characterType, Type modelType, Type expectedModelBaseType,
            CharacterStarterContentKind kind, int count, int order)
        {
            if (count <= 0)
                throw new ArgumentOutOfRangeException(nameof(count), count, "Starter content count must be positive.");

            EnsureModelType(characterType, typeof(CharacterModel), nameof(characterType));
            EnsureModelType(modelType, expectedModelBaseType, nameof(modelType));
            EnsureMutable(
                $"register starter {kind.ToString().ToLowerInvariant()} '{modelType.Name}' for '{characterType.Name}'");
            RegistrationConflictDetector.ThrowIfModelIdConflicts(characterType);
            RegistrationConflictDetector.ThrowIfModelIdConflicts(modelType);
            var modelLabel = FormatModelForLog(modelType);

            lock (SyncRoot)
            {
                RegisteredCharacterStarterContent.Add(new(characterType, modelType, kind, count, order));
            }

            _logger.Info(
                $"[Content] Registered starter {kind.ToString().ToLowerInvariant()}: {modelLabel} x{count} -> {characterType.Name}");
        }

        private void RegisterStandaloneModel(
            HashSet<Type> registry,
            Type modelType,
            Type expectedBaseType,
            string contentKind)
        {
            EnsureModelType(modelType, expectedBaseType, nameof(modelType));
            EnsureMutable($"register {contentKind} '{modelType.Name}'");
            PrimeOwnedType(modelType);
            RegistrationConflictDetector.ThrowIfModelIdConflicts(modelType);
            var modelLabel = FormatModelForLog(modelType);

            lock (SyncRoot)
            {
                if (!registry.Add(modelType))
                {
                    _logger.Debug($"[Content] Skipping duplicate {contentKind} registration: {modelLabel}");
                    return;
                }

                RememberOwner(modelType);
            }

            _logger.Info($"[Content] Registered {contentKind}: {modelLabel}");
        }

        private void RegisterModifier(
            List<ModifierRegistration> registry,
            Type modifierType,
            int modifierListSortOrder,
            string contentKind)
        {
            EnsureModelType(modifierType, typeof(ModifierModel), nameof(modifierType));
            EnsureMutable($"register {contentKind} '{modifierType.Name}'");
            PrimeOwnedType(modifierType);
            RegistrationConflictDetector.ThrowIfModelIdConflicts(modifierType);
            var modifierLabel = FormatModelForLog(modifierType);

            lock (SyncRoot)
            {
                if (registry.Any(entry => entry.ModifierType == modifierType))
                {
                    _logger.Debug($"[Content] Skipping duplicate {contentKind} registration: {modifierLabel}");
                    return;
                }

                registry.Add(new(modifierType, modifierListSortOrder));
                RememberOwner(modifierType);
            }

            _logger.Info($"[Content] Registered {contentKind}: {modifierLabel}");
        }

        private void RegisterScopedModel(
            Dictionary<Type, HashSet<Type>> registry,
            Type scopeType,
            Type modelType,
            Type expectedScopeType,
            Type expectedModelBaseType,
            string contentKind)
        {
            EnsureModelType(scopeType, expectedScopeType, nameof(scopeType));
            EnsureModelType(modelType, expectedModelBaseType, nameof(modelType));
            EnsureMutable($"register {contentKind} '{modelType.Name}' for '{scopeType.Name}'");
            PrimeOwnedType(modelType);
            RegistrationConflictDetector.ThrowIfModelIdConflicts(scopeType);
            RegistrationConflictDetector.ThrowIfModelIdConflicts(modelType);
            var modelLabel = FormatModelForLog(modelType);

            lock (SyncRoot)
            {
                if (!registry.TryGetValue(scopeType, out var entries))
                {
                    entries = [];
                    registry[scopeType] = entries;
                }

                if (!entries.Add(modelType))
                {
                    _logger.Debug(
                        $"[Content] Skipping duplicate {contentKind} registration: {modelLabel} -> {scopeType.Name}");
                    return;
                }

                RememberOwner(modelType);
            }

            _logger.Info($"[Content] Registered {contentKind}: {modelLabel} -> {scopeType.Name}");
        }

        private void EnsureMutable(string operation)
        {
            if (!IsFrozen)
                return;

            throw new InvalidOperationException(
                $"Cannot {operation} after content registration has been frozen ({_freezeReason ?? "unknown"}). " +
                "Register content from your mod initializer before the game initializes ModelDb.");
        }

        private static void EnsureModelType(Type type, Type expectedBaseType, string paramName)
        {
            ArgumentNullException.ThrowIfNull(type, paramName);
            ArgumentNullException.ThrowIfNull(expectedBaseType);

            if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters ||
                !expectedBaseType.IsAssignableFrom(type))
                throw new ArgumentException(
                    $"Type '{type.FullName}' must be a closed concrete subtype of '{expectedBaseType.FullName}'.",
                    paramName
                );
        }

        private static void EnsureModelFamilyType(Type type, string paramName)
        {
            ArgumentNullException.ThrowIfNull(type, paramName);

            if (type.IsInterface || type.ContainsGenericParameters || !typeof(AbstractModel).IsAssignableFrom(type))
                throw new ArgumentException(
                    $"Type '{type.FullName}' must be a closed abstract or concrete model type.",
                    paramName
                );
        }

        private static void EnsureBadgeType(Type type, string paramName)
        {
            ArgumentNullException.ThrowIfNull(type, paramName);

            if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters ||
                !typeof(ModBadgeTemplate).IsAssignableFrom(type))
                throw new ArgumentException(
                    $"Type '{type.FullName}' must be a closed concrete subtype of '{typeof(ModBadgeTemplate).FullName}'.",
                    paramName
                );
        }

        private static bool MatchesRegisteredStarterCharacter(Type registeredCharacterType, Type runtimeCharacterType)
        {
            if (registeredCharacterType == runtimeCharacterType)
                return true;

            if (!registeredCharacterType.IsAssignableFrom(runtimeCharacterType))
                return false;

            return registeredCharacterType != typeof(CharacterModel);
        }

        private static string FormatModelForLog(Type modelType)
        {
            return TryGetFixedPublicEntry(modelType, out var entry)
                ? $"{modelType.Name} (id={entry})"
                : modelType.Name;
        }

        private static Type[] GetRegisteredCharacterStarterTypes(Type characterType, CharacterStarterContentKind kind)
        {
            ArgumentNullException.ThrowIfNull(characterType);

            lock (SyncRoot)
            {
                return
                [
                    .. RegisteredCharacterStarterContent
                        .Select(static (entry, index) => new { entry, index })
                        .OrderBy(static x => x.entry.Order)
                        .ThenBy(static x => x.index)
                        .Where(x => x.entry.Kind == kind && MatchesRegisteredStarterCharacter(x.entry.CharacterType,
                            characterType))
                        .SelectMany(static x => Enumerable.Repeat(x.entry.ModelType, x.entry.Count)),
                ];
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Normalizes a public ID segment by replacing non-alphanumeric runs with underscores, separating acronym
        ///         and camel-case boundaries, merging repeated underscores, and converting the result to uppercase.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         规范化公共 ID 段：将连续的非字母数字字符替换为下划线，拆分缩写词与驼峰命名边界，
        ///         合并连续下划线，并将结果转换为大写。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The raw string segment to normalize.</para>
        ///     <para xml:lang="zh-CN">要规范化的原始字符串段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The normalized uppercase underscore-delimited stem.</para>
        ///     <para xml:lang="zh-CN">规范化后的大写下划线分隔词干。</para>
        /// </returns>
        public static string NormalizePublicStem(string value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);

            var normalized = NonAlphaNumericRegex().Replace(value.Trim(), "_");
            normalized = AcronymBoundaryRegex().Replace(normalized, "$1_$2");
            normalized = CamelBoundaryRegex().Replace(normalized, "$1_$2");
            normalized = RepeatedUnderscoreRegex().Replace(normalized, "_");
            return normalized.Trim('_').ToUpperInvariant();
        }

        private static string NormalizeFullPublicEntry(string value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);

            var normalized = NonAlphaNumericRegex().Replace(value.Trim(), "_");
            normalized = AcronymBoundaryRegex().Replace(normalized, "$1_$2");
            normalized = CamelBoundaryRegex().Replace(normalized, "$1_$2");
            normalized = RepeatedUnderscoreRegex().Replace(normalized, "_");
            return normalized.Trim('_').ToUpperInvariant();
        }

        private void ApplyFixedPublicEntryForModel(Type modelType, ModelPublicEntryOptions options)
        {
            if (options.Kind == ModelPublicEntryKind.FromTypeName)
                return;

            var previousId = ModelDb.GetId(modelType);

            // ReSharper disable once SwitchExpressionHandlesSomeKnownEnumValuesWithExceptionInDefault
            var resolved = options.Kind switch
            {
                ModelPublicEntryKind.Stem =>
                    $"{NormalizePublicStem(ModId)}_{NormalizePublicStem(ModelDb.GetCategory(modelType))}_{NormalizePublicStem(options.Value!)}",
                ModelPublicEntryKind.FullEntry => NormalizeFullPublicEntry(options.Value!),
                _ => throw new ArgumentOutOfRangeException(nameof(options), options.Kind, null),
            };

            lock (SyncRoot)
            {
                if (FixedPublicEntryOverrides.TryGetValue(modelType, out var existing))
                {
                    if (!string.Equals(existing, resolved, StringComparison.Ordinal))
                        throw new InvalidOperationException(
                            $"Cannot change fixed public entry for '{modelType.FullName}' from '{existing}' to '{resolved}'.");

                    return;
                }

                FixedPublicEntryOverrides[modelType] = resolved;
            }

            RegistrationConflictDetector.UpdateModelIdIndex(modelType, previousId, ModelDb.GetId(modelType));
        }

        private string ResolveModelCapabilityId(Type capabilityType, ModelPublicEntryOptions options)
        {
            return options.Kind switch
            {
                ModelPublicEntryKind.FromTypeName => GetQualifiedModelCapabilityId(ModId, capabilityType.Name),
                ModelPublicEntryKind.Stem => GetQualifiedModelCapabilityId(ModId, options.Value!),
                ModelPublicEntryKind.FullEntry => NormalizeFullPublicEntry(options.Value!),
                _ => throw new ArgumentOutOfRangeException(nameof(options), options.Kind, null),
            };
        }

        [GeneratedRegex("[^A-Za-z0-9]+")]
        private static partial Regex NonAlphaNumericRegex();

        [GeneratedRegex("([A-Z]+)([A-Z][a-z])")]
        private static partial Regex AcronymBoundaryRegex();

        [GeneratedRegex("([a-z0-9])([A-Z])")]
        private static partial Regex CamelBoundaryRegex();

        [GeneratedRegex("_+")]
        private static partial Regex RepeatedUnderscoreRegex();

        private void RememberOwner(Type type)
        {
            if (RegisteredTypeOwners.TryGetValue(type, out var existingOwner) &&
                !string.Equals(existingOwner, ModId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    $"Model type '{type.FullName}' is already owned by mod '{existingOwner}' and cannot be registered by '{ModId}'.");

            RegisteredTypeOwners[type] = ModId;
        }

        private void PrimeOwnedType(Type type)
        {
            var previousId = ModelDb.GetId(type);

            lock (SyncRoot)
            {
                RememberOwner(type);
            }

            RegistrationConflictDetector.UpdateModelIdIndex(type, previousId, ModelDb.GetId(type));
        }

        private enum CharacterStarterContentKind
        {
            Card,
            Relic,
            Potion,
        }

        private readonly record struct ContentModelReference(
            Type ModelType,
            Type ExpectedBaseType,
            string Description);

        /// <summary>
        ///     <para xml:lang="en">Represents an immutable snapshot of a registered model type and its identity metadata.</para>
        ///     <para xml:lang="zh-CN">表示已注册模型类型及其身份元数据的不可变快照。</para>
        /// </summary>
        public readonly record struct ModContentRegisteredTypeSnapshot
        {
            /// <summary>
            ///     <para xml:lang="en">Creates a registered-model-type snapshot.</para>
            ///     <para xml:lang="zh-CN">创建已注册模型类型的快照。</para>
            /// </summary>
            /// <param name="modId">
            ///     <para xml:lang="en">The owning mod ID recorded at registration time.</para>
            ///     <para xml:lang="zh-CN">注册时记录的所属模组 ID。</para>
            /// </param>
            /// <param name="modelType">
            ///     <para xml:lang="en">The registered model's CLR type.</para>
            ///     <para xml:lang="zh-CN">已注册模型的 CLR 类型。</para>
            /// </param>
            /// <param name="modelDbId">
            ///     <para xml:lang="en">The resolved runtime <see cref="ModelDb" /> ID, or <see langword="null" /> if unavailable.</para>
            ///     <para xml:lang="zh-CN">运行时解析的 <see cref="ModelDb" /> ID；不可用时为 <see langword="null" />。</para>
            /// </param>
            /// <param name="expectedPublicEntry">
            ///     <para xml:lang="en">The expected fixed public entry under current registry rules, or <see langword="null" /> if not applicable.</para>
            ///     <para xml:lang="zh-CN">按当前注册表规则确定的预期固定公共条目；不适用时为 <see langword="null" />。</para>
            /// </param>
            /// <param name="hasExplicitPublicEntryOverride">
            ///     <para xml:lang="en">Whether <paramref name="expectedPublicEntry" /> originates from an explicit override.</para>
            ///     <para xml:lang="zh-CN"><paramref name="expectedPublicEntry" /> 是否来自显式覆盖。</para>
            /// </param>
            /// <param name="typeNamePublicEntry">
            ///     <para xml:lang="en">The type-name-derived <c>CATEGORY_TYPENAME</c> public entry, or <see langword="null" /> if unresolvable.</para>
            ///     <para xml:lang="zh-CN">由类型名派生的 <c>CATEGORY_TYPENAME</c> 公共条目；无法解析时为 <see langword="null" />。</para>
            /// </param>
            public ModContentRegisteredTypeSnapshot(
                string modId,
                Type modelType,
                ModelId? modelDbId,
                string? expectedPublicEntry,
                bool hasExplicitPublicEntryOverride,
                string? typeNamePublicEntry)
            {
                ModId = modId;
                ModelType = modelType;
                ModelDbId = modelDbId;
                ExpectedPublicEntry = expectedPublicEntry;
                HasExplicitPublicEntryOverride = hasExplicitPublicEntryOverride;
                TypeNamePublicEntry = typeNamePublicEntry;
            }

            /// <summary>
            ///     <para xml:lang="en">Owning mod ID recorded at registration time.</para>
            ///     <para xml:lang="zh-CN">注册时记录的所属模组 ID。</para>
            /// </summary>
            public string ModId { get; }

            /// <summary>
            ///     <para xml:lang="en">Registered model's CLR type.</para>
            ///     <para xml:lang="zh-CN">已注册模型的 CLR 类型。</para>
            /// </summary>
            public Type ModelType { get; }

            /// <summary>
            ///     <para xml:lang="en">
            ///         Resolved runtime <see cref="ModelDb" /> ID, or <see langword="null" /> if currently unavailable.
            ///     </para>
            ///     <para xml:lang="zh-CN">运行时解析的 <see cref="ModelDb" /> ID；当前不可用时为 <see langword="null" />。</para>
            /// </summary>
            public ModelId? ModelDbId { get; }

            /// <summary>
            ///     <para xml:lang="en">Fixed public entry expected under the current registry rules, or <see langword="null" /> if not applicable.</para>
            ///     <para xml:lang="zh-CN">按当前注册表规则确定的预期固定公共条目；不适用时为 <see langword="null" />。</para>
            /// </summary>
            public string? ExpectedPublicEntry { get; }

            /// <summary>
            ///     <para xml:lang="en">Indicates whether <see cref="ExpectedPublicEntry" /> comes from an explicit override.</para>
            ///     <para xml:lang="zh-CN">指示 <see cref="ExpectedPublicEntry" /> 是否来自显式覆盖。</para>
            /// </summary>
            public bool HasExplicitPublicEntryOverride { get; }

            /// <summary>
            ///     <para xml:lang="en">
            ///         Type-name-derived <c>CATEGORY_TYPENAME</c> public entry, or <see langword="null" /> if unresolvable.
            ///     </para>
            ///     <para xml:lang="zh-CN">
            ///         由类型名派生的 <c>CATEGORY_TYPENAME</c> 公共条目；无法解析时为 <see langword="null" />。
            ///     </para>
            /// </summary>
            public string? TypeNamePublicEntry { get; }
        }

        private readonly record struct CharacterStarterRegistration(
            Type CharacterType,
            Type ModelType,
            CharacterStarterContentKind Kind,
            int Count,
            int Order);
    }
}
