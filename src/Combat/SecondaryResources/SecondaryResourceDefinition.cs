using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Defines a registered secondary combat resource.</para>
    ///     <para xml:lang="zh-CN">定义已注册的次级战斗资源。</para>
    /// </summary>
    public sealed record SecondaryResourceDefinition
    {
        /// <summary>
        ///     <para xml:lang="en">The base-game localization table used by default for resource hover tips.</para>
        ///     <para xml:lang="zh-CN">资源悬停提示默认使用的原版本地化表。</para>
        /// </summary>
        public const string DefaultLocTable = "static_hover_tips";

        /// <summary>
        ///     <para xml:lang="en">Initializes a secondary-resource definition.</para>
        ///     <para xml:lang="zh-CN">初始化次级资源定义。</para>
        /// </summary>
        /// <param name="defaultAmount">
        ///     <para xml:lang="en">The initial amount used before an explicit value is stored.</para>
        ///     <para xml:lang="zh-CN">显式存储数值前使用的默认数量。</para>
        /// </param>
        /// <param name="baseMaxAmount">
        ///     <para xml:lang="en">The baseline maximum before hook modifiers, or <see langword="null" /> for an uncapped resource.</para>
        ///     <para xml:lang="zh-CN">应用钩子修正前的基准最大数量；资源无上限时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="minAmount">
        ///     <para xml:lang="en">The hard lower bound enforced on stored amounts.</para>
        ///     <para xml:lang="zh-CN">对存储数量强制执行的硬下限。</para>
        /// </param>
        /// <param name="hardMaxAmount">
        ///     <para xml:lang="en">The hard upper bound enforced on stored amounts.</para>
        ///     <para xml:lang="zh-CN">对存储数量强制执行的硬上限。</para>
        /// </param>
        /// <param name="turnStartPolicy">
        ///     <para xml:lang="en">The built-in behavior applied at the start of the player's turn.</para>
        ///     <para xml:lang="zh-CN">玩家回合开始时应用的内置行为。</para>
        /// </param>
        /// <param name="persistencePolicy">
        ///     <para xml:lang="en">The persistence scope controlling how the resource is saved in run snapshots.</para>
        ///     <para xml:lang="zh-CN">控制资源在一局游戏快照中如何持久化的范围策略。</para>
        /// </param>
        /// <param name="locTable">
        ///     <para xml:lang="en">The optional localization table for the title and description; defaults to <see cref="DefaultLocTable" />.</para>
        ///     <para xml:lang="zh-CN">标题和说明使用的可选本地化表；未指定时默认使用 <see cref="DefaultLocTable" />。</para>
        /// </param>
        /// <param name="titleKey">
        ///     <para xml:lang="en">The optional localization key for the display title; defaults to <c>{Id}.title</c>.</para>
        ///     <para xml:lang="zh-CN">显示标题的可选本地化键；未指定时默认使用 <c>{Id}.title</c>。</para>
        /// </param>
        /// <param name="descriptionKey">
        ///     <para xml:lang="en">The optional localization key for the hover-tip description; defaults to <c>{Id}.description</c>.</para>
        ///     <para xml:lang="zh-CN">悬停提示说明的可选本地化键；未指定时默认使用 <c>{Id}.description</c>。</para>
        /// </param>
        /// <param name="smallIconPath">
        ///     <para xml:lang="en">The optional small icon texture path used in inline text and card UI.</para>
        ///     <para xml:lang="zh-CN">行内文本和卡牌界面使用的可选小图标贴图路径。</para>
        /// </param>
        /// <param name="largeIconPath">
        ///     <para xml:lang="en">The optional large icon texture path used in combat UI and hover tips.</para>
        ///     <para xml:lang="zh-CN">战斗界面和悬停提示使用的可选大图标贴图路径。</para>
        /// </param>
        public SecondaryResourceDefinition(
            int defaultAmount = 0,
            int? baseMaxAmount = null,
            int minAmount = 0,
            int hardMaxAmount = 999_999_999,
            SecondaryResourceTurnStartPolicy turnStartPolicy = SecondaryResourceTurnStartPolicy.None,
            SecondaryResourcePersistencePolicy persistencePolicy = SecondaryResourcePersistencePolicy.None,
            string? locTable = null,
            string? titleKey = null,
            string? descriptionKey = null,
            string? smallIconPath = null,
            string? largeIconPath = null)
        {
            DefaultAmount = defaultAmount;
            BaseMaxAmount = baseMaxAmount;
            MinAmount = minAmount;
            HardMaxAmount = hardMaxAmount;
            TurnStartPolicy = turnStartPolicy;
            PersistencePolicy = persistencePolicy;
            LocTable = locTable;
            TitleKey = titleKey;
            DescriptionKey = descriptionKey;
            SmallIconPath = smallIconPath;
            LargeIconPath = largeIconPath;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the full resource ID assigned during registration.</para>
        ///     <para xml:lang="zh-CN">获取注册时分配的完整资源 ID。</para>
        /// </summary>
        public string Id { get; init; } = string.Empty;

        /// <summary>
        ///     <para xml:lang="en">Gets the owning mod ID assigned during registration.</para>
        ///     <para xml:lang="zh-CN">获取注册时分配的所属模组 ID。</para>
        /// </summary>
        public string ModId { get; init; } = string.Empty;

        /// <summary>
        ///     <para xml:lang="en">Gets the mod-local resource ID assigned during registration.</para>
        ///     <para xml:lang="zh-CN">获取注册时分配的模组内资源 ID。</para>
        /// </summary>
        public string LocalId { get; init; } = string.Empty;

        /// <summary>
        ///     <para xml:lang="en">Gets the amount used before an explicit value is stored.</para>
        ///     <para xml:lang="zh-CN">获取显式存储数值前使用的默认数量。</para>
        /// </summary>
        public int DefaultAmount { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the baseline maximum before hook modifiers, or <see langword="null" /> when the resource has no maximum.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取应用钩子修正前的基准最大数量；资源没有上限时为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public int? BaseMaxAmount { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the hard lower bound for the current amount.</para>
        ///     <para xml:lang="zh-CN">获取当前数量的硬下限。</para>
        /// </summary>
        public int MinAmount { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the hard upper bound for the current amount.</para>
        ///     <para xml:lang="zh-CN">获取当前数量的硬上限。</para>
        /// </summary>
        public int HardMaxAmount { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether amount writes are clamped to the current hook-adjusted maximum.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取写入数量时是否限制到当前经钩子修正后的最大值。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         This option requires <see cref="BaseMaxAmount" />. When a maximum modifier's dependencies change,
        ///         call <see cref="SecondaryResourceCmd.ClampToMax" /> to reduce an already stored amount immediately.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此选项要求设置 <see cref="BaseMaxAmount" />。最大值修正所依赖的状态发生变化时，应调用
        ///         <see cref="SecondaryResourceCmd.ClampToMax" />，立即收缩已经存储的数量。
        ///     </para>
        /// </remarks>
        public bool ClampToMaxAmount { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the built-in turn-start behavior.</para>
        ///     <para xml:lang="zh-CN">获取内置的回合开始行为。</para>
        /// </summary>
        public SecondaryResourceTurnStartPolicy TurnStartPolicy { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the persistence scope in run saves.</para>
        ///     <para xml:lang="zh-CN">获取在一局游戏存档中的持久化范围。</para>
        /// </summary>
        public SecondaryResourcePersistencePolicy PersistencePolicy { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the default policy for an underfunded required card payment when a cost layer does not specify one.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取费用层未显式指定策略时，卡牌必需支付资源不足所采用的默认策略。</para>
        /// </summary>
        public SecondaryResourceInsufficientPayment DefaultInsufficientPayment { get; init; } =
            SecondaryResourceInsufficientPayment.BlockPlay;

        /// <summary>
        ///     <para xml:lang="en">Gets the optional localization table for the title and description.</para>
        ///     <para xml:lang="zh-CN">获取标题和说明使用的可选本地化表。</para>
        /// </summary>
        public string? LocTable { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the optional localization key for the display title.</para>
        ///     <para xml:lang="zh-CN">获取显示标题的可选本地化键。</para>
        /// </summary>
        public string? TitleKey { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the optional localization key for the hover-tip description.</para>
        ///     <para xml:lang="zh-CN">获取悬停提示说明的可选本地化键。</para>
        /// </summary>
        public string? DescriptionKey { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the effective localization table, trimmed and falling back to <see cref="DefaultLocTable" />.</para>
        ///     <para xml:lang="zh-CN">获取移除首尾空白后实际生效的本地化表；未设置时回退至 <see cref="DefaultLocTable" />。</para>
        /// </summary>
        public string EffectiveLocTable => string.IsNullOrWhiteSpace(LocTable) ? DefaultLocTable : LocTable.Trim();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the effective display-title localization key, trimmed and falling back to <c>{Id}.title</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取移除首尾空白后实际生效的显示标题本地化键；未设置时回退至 <c>{Id}.title</c>。</para>
        /// </summary>
        public string EffectiveTitleKey =>
            string.IsNullOrWhiteSpace(TitleKey) ? $"{Id}.title" : TitleKey.Trim();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the effective hover-tip description localization key, trimmed and falling back to <c>{Id}.description</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取移除首尾空白后实际生效的悬停提示说明本地化键；未设置时回退至 <c>{Id}.description</c>。</para>
        /// </summary>
        public string EffectiveDescriptionKey =>
            string.IsNullOrWhiteSpace(DescriptionKey) ? $"{Id}.description" : DescriptionKey.Trim();

        /// <summary>
        ///     <para xml:lang="en">Gets the optional small icon texture path used in inline text and card UI.</para>
        ///     <para xml:lang="zh-CN">获取行内文本和卡牌界面使用的可选小图标贴图路径。</para>
        /// </summary>
        public string? SmallIconPath { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the optional large icon texture path used in combat UI and hover tips.</para>
        ///     <para xml:lang="zh-CN">获取战斗界面和悬停提示使用的可选大图标贴图路径。</para>
        /// </summary>
        public string? LargeIconPath { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Determines whether this resource is visible in combat UI for <paramref name="player" />.</para>
        ///     <para xml:lang="zh-CN">判断该资源是否在 <paramref name="player" /> 的战斗界面中可见。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose combat UI visibility is evaluated.</para>
        ///     <para xml:lang="zh-CN">要评估战斗界面可见性的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a registered visibility predicate matches or the player's current amount exceeds <see cref="DefaultAmount" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果任意已注册的可见性谓词匹配或玩家当前数量大于 <see cref="DefaultAmount" />，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool IsVisibleInCombatUi(Player player)
        {
            ArgumentNullException.ThrowIfNull(player);

            return SecondaryResourceVisibility.IsVisibleInCombatUi(this, player);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether this resource has a payment line to show on <paramref name="card" />.</para>
        ///     <para xml:lang="zh-CN">判断该资源是否有需要在 <paramref name="card" /> 上显示的支付条目。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card being rendered.</para>
        ///     <para xml:lang="zh-CN">正在渲染的卡牌。</para>
        /// </param>
        /// <param name="paymentLine">
        ///     <para xml:lang="en">The resolved payment line for this resource on <paramref name="card" />, if any.</para>
        ///     <para xml:lang="zh-CN">该资源在 <paramref name="card" /> 上解析出的支付条目（如有）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="paymentLine" /> is non-null; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果 <paramref name="paymentLine" /> 不为 <see langword="null" />，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool IsVisibleOnCard(CardModel card, SecondaryResourcePaymentLine? paymentLine = null)
        {
            ArgumentNullException.ThrowIfNull(card);
            return paymentLine != null;
        }

        internal bool IsVisibleInCombatUiWithoutPlayer()
        {
            return false;
        }

        internal SecondaryResourceDefinition Bind(string modId, string localId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localId);

            var normalizedModId = modId.Trim();
            var normalizedLocalId = localId.Trim();
            var id = ModSecondaryResourceRegistry.GetResourceId(normalizedModId, normalizedLocalId);
            Validate(id);
            return this with
            {
                Id = id,
                ModId = normalizedModId,
                LocalId = normalizedLocalId,
            };
        }

        private void Validate(string id)
        {
            if (HardMaxAmount < MinAmount)
                throw new InvalidOperationException(
                    $"Secondary resource '{id}' has HardMaxAmount below MinAmount.");

            if (BaseMaxAmount is < 0)
                throw new InvalidOperationException(
                    $"Secondary resource '{id}' cannot have a negative base max amount.");

            if (!ClampToMaxAmount)
                return;

            if (BaseMaxAmount is not { } baseMaxAmount)
                throw new InvalidOperationException(
                    $"Secondary resource '{id}' cannot clamp to a maximum without BaseMaxAmount.");

            if (Math.Clamp(DefaultAmount, MinAmount, HardMaxAmount) >
                Math.Clamp(baseMaxAmount, MinAmount, HardMaxAmount))
                throw new InvalidOperationException(
                    $"Secondary resource '{id}' cannot have a default amount above its base maximum when clamping.");
        }
    }
}
