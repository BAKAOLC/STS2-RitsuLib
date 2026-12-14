using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using STS2RitsuLib.Localization;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Context passed to card-description contributors while formatting a card's description.</para>
    ///     <para xml:lang="zh-CN">格式化卡牌描述时传给卡牌描述贡献者的上下文。</para>
    /// </summary>
    /// <param name="Card">
    ///     <para xml:lang="en">The card whose description is being formatted.</para>
    ///     <para xml:lang="zh-CN">正在格式化描述的卡牌。</para>
    /// </param>
    /// <param name="PileType">
    ///     <para xml:lang="en">The pile context in which the card description is being displayed.</para>
    ///     <para xml:lang="zh-CN">显示卡牌描述时所处的牌堆上下文。</para>
    /// </param>
    /// <param name="Target">
    ///     <para xml:lang="en">
    ///         The currently targeted creature during targeting preview, or <see langword="null" /> when no target is
    ///         selected.
    ///     </para>
    ///     <para xml:lang="zh-CN">瞄准预览时当前锁定的目标生物；未指定目标时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="IsUpgradePreview">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> when formatting an upgrade preview; otherwise <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">正在格式化升级预览时为 <see langword="true" />；否则为 <see langword="false" />。</para>
    /// </param>
    public readonly record struct CardDescriptionContext(
        CardModel Card,
        PileType PileType,
        Creature? Target,
        bool IsUpgradePreview);

    /// <summary>
    ///     <para xml:lang="en">Placement for capability-provided card description fragments.</para>
    ///     <para xml:lang="zh-CN">能力所提供卡牌描述片段的插入位置。</para>
    /// </summary>
    public enum CardDescriptionFragmentPlacement
    {
        /// <summary>
        ///     <para xml:lang="en">Insert before the card's own description.</para>
        ///     <para xml:lang="zh-CN">插入在卡牌自身描述之前。</para>
        /// </summary>
        BeforeBase,

        /// <summary>
        ///     <para xml:lang="en">Insert after the card's own description.</para>
        ///     <para xml:lang="zh-CN">插入在卡牌自身描述之后。</para>
        /// </summary>
        AfterBase,
    }

    /// <summary>
    ///     <para xml:lang="en">Localized card description fragment contributed by a capability.</para>
    ///     <para xml:lang="zh-CN">由能力贡献的本地化卡牌描述片段。</para>
    /// </summary>
    /// <param name="Text">
    ///     <para xml:lang="en">
    ///         Localized fragment formatted with the owning card's and contributing capability's dynamic variables.
    ///     </para>
    ///     <para xml:lang="zh-CN">携带所属卡牌及贡献能力动态变量进行格式化的本地化文本片段。</para>
    /// </param>
    /// <param name="Placement">
    ///     <para xml:lang="en">
    ///         Position relative to the card's base description. Defaults to
    ///         <see cref="CardDescriptionFragmentPlacement.AfterBase" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         相对卡牌基础描述的插入位置；默认为 <see cref="CardDescriptionFragmentPlacement.AfterBase" />。
    ///     </para>
    /// </param>
    /// <param name="Order">
    ///     <para xml:lang="en">
    ///         Relative ordering among fragments sharing the same placement. Smaller values appear first; ties preserve
    ///         contributor order.
    ///     </para>
    ///     <para xml:lang="zh-CN">同一插入位置内片段之间的排序值。较小值排在前面；相等时保持贡献者顺序。</para>
    /// </param>
    public readonly record struct CardDescriptionFragment(
        LocString Text,
        CardDescriptionFragmentPlacement Placement = CardDescriptionFragmentPlacement.AfterBase,
        int Order = 0);

    /// <summary>
    ///     <para xml:lang="en">Optional model capability that contributes localized card-description fragments.</para>
    ///     <para xml:lang="zh-CN">可选模型能力：贡献本地化的卡牌描述片段。</para>
    /// </summary>
    public interface ICardDescriptionContributor
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns extra localized description fragments for the card described by <paramref name="context" />.
        ///         Fragments are formatted through the game's <see cref="LocString" /> pipeline with the owning card's
        ///         and capability's dynamic variables.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="context" /> 指定的卡牌返回额外的本地化描述片段。片段会携带所属卡牌及能力的动态变量，
        ///         经由游戏原版 <see cref="LocString" /> 格式化流程处理。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">
        ///         Description formatting context, including the card, pile, target, and upgrade-preview state.
        ///     </para>
        ///     <para xml:lang="zh-CN">描述格式化上下文，包含卡牌、牌堆、目标及升级预览状态。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Description fragments to insert around the card's base description, or an empty sequence when none
        ///         apply.
        ///     </para>
        ///     <para xml:lang="zh-CN">要插入到卡牌基础描述前后的描述片段；无需追加时返回空序列。</para>
        /// </returns>
        IEnumerable<CardDescriptionFragment> GetDescriptionFragments(CardDescriptionContext context);
    }

    /// <summary>
    ///     <para xml:lang="en">Optional model capability that contributes card hover tips.</para>
    ///     <para xml:lang="zh-CN">可选模型能力：贡献卡牌悬停提示。</para>
    /// </summary>
    public interface ICardHoverTipContributor
    {
        /// <summary>
        ///     <para xml:lang="en">Returns additional hover tips to display for <paramref name="card" />.</para>
        ///     <para xml:lang="zh-CN">返回要为 <paramref name="card" /> 显示的额外悬停提示。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card model whose hover tips are being collected.</para>
        ///     <para xml:lang="zh-CN">正在收集悬停提示的所属卡牌模型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Additional hover tips to append to the card's hover-tip list, or an empty sequence when none apply.
        ///     </para>
        ///     <para xml:lang="zh-CN">要追加到卡牌悬停提示列表中的额外提示；无额外提示时返回空序列。</para>
        /// </returns>
        IEnumerable<IHoverTip> GetHoverTips(CardModel card);
    }

    /// <summary>
    ///     <para xml:lang="en">Runtime context passed when creating capability-provided card overlays.</para>
    ///     <para xml:lang="zh-CN">创建能力所提供卡牌覆盖层时传入的运行时上下文。</para>
    /// </summary>
    /// <param name="Card">
    ///     <para xml:lang="en">The card model currently bound to <paramref name="CardNode" />.</para>
    ///     <para xml:lang="zh-CN">当前绑定到 <paramref name="CardNode" /> 的卡牌模型。</para>
    /// </param>
    /// <param name="CardNode">
    ///     <para xml:lang="en">The visual <see cref="NCard" /> node rendering the card.</para>
    ///     <para xml:lang="zh-CN">负责渲染该卡牌的可视 <see cref="NCard" /> 节点。</para>
    /// </param>
    /// <param name="OverlayContainer">
    ///     <para xml:lang="en">The container node that hosts capability overlays on the card node.</para>
    ///     <para xml:lang="zh-CN">卡牌节点上承载能力覆盖层的容器节点。</para>
    /// </param>
    public readonly record struct CardOverlayContext(
        CardModel Card,
        NCard CardNode,
        Node OverlayContainer);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes one visual overlay contributed by a card or card capability. Set exactly one creation source:
    ///         <see cref="ScenePath" />, <see cref="Scene" />, or <see cref="Factory" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述由卡牌或卡牌能力贡献的一个可视覆盖层。应且仅应设置一个创建来源：
    ///         <see cref="ScenePath" />、<see cref="Scene" /> 或 <see cref="Factory" />。
    ///     </para>
    /// </summary>
    public sealed record CardOverlayContribution
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Stable identifier used for diagnostics and ordering within the contributing capability.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于诊断以及贡献能力内部排序的稳定标识符。</para>
        /// </summary>
        public required string Id { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Draw order among capability overlays. Larger values are added later and render above smaller
        ///         values.
        ///     </para>
        ///     <para xml:lang="zh-CN">能力覆盖层之间的绘制顺序。数值越大越晚加入，因此显示在更上层。</para>
        /// </summary>
        public int Order { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, applies a full-rectangle layout preset after creating the overlay node.
        ///         Defaults to <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，会在创建覆盖层节点后应用全矩形布局预设。默认为 <see langword="true" />。
        ///     </para>
        /// </summary>
        public bool FullRect { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">
        ///         <see cref="PackedScene" /> resource path loaded through the game's preload cache, matching base-game
        ///         card-overlay creation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过游戏预加载缓存加载的 <see cref="PackedScene" /> 资源路径，与游戏原版卡牌覆盖层的创建方式一致。
        ///     </para>
        /// </summary>
        public string? ScenePath { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Pre-resolved <see cref="PackedScene" /> instantiated to create the overlay node.</para>
        ///     <para xml:lang="zh-CN">已解析的 <see cref="PackedScene" />，实例化后作为覆盖层节点。</para>
        /// </summary>
        public PackedScene? Scene { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Factory that creates a fresh overlay <see cref="Control" /> for each card node. It must return a new
        ///         node per call because one <see cref="CardModel" /> can be displayed by multiple <see cref="NCard" />
        ///         nodes simultaneously.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于为每个卡牌节点创建全新覆盖层 <see cref="Control" /> 的工厂。每次调用都必须返回新节点，因为同一
        ///         <see cref="CardModel" /> 可能同时由多个 <see cref="NCard" /> 节点显示。
        ///     </para>
        /// </summary>
        public Func<CardOverlayContext, Control?>? Factory { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an overlay contribution backed by a <see cref="PackedScene" /> resource path.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建基于 <see cref="PackedScene" /> 资源路径的覆盖层贡献项。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">Stable identifier for diagnostics and ordering within the contributor.</para>
        ///     <para xml:lang="zh-CN">用于诊断和贡献者内部排序的稳定标识符。</para>
        /// </param>
        /// <param name="scenePath">
        ///     <para xml:lang="en">
        ///         Resource path of the <see cref="PackedScene" /> to load through the game's preload cache.
        ///     </para>
        ///     <para xml:lang="zh-CN">要通过游戏预加载缓存加载的 <see cref="PackedScene" /> 资源路径。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Draw order among capability overlays; larger values render on top.</para>
        ///     <para xml:lang="zh-CN">能力覆盖层之间的绘制顺序；数值越大越靠上层。</para>
        /// </param>
        /// <param name="fullRect">
        ///     <para xml:lang="en">Whether to apply a full-rectangle layout preset to the created overlay control.</para>
        ///     <para xml:lang="zh-CN">是否为创建的覆盖层控件应用全矩形布局预设。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A new <see cref="CardOverlayContribution" /> configured with <paramref name="scenePath" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置为使用 <paramref name="scenePath" /> 的新 <see cref="CardOverlayContribution" /> 实例。
        ///     </para>
        /// </returns>
        public static CardOverlayContribution FromScenePath(
            string id,
            string scenePath,
            int order = 0,
            bool fullRect = true)
        {
            return new()
            {
                Id = id,
                ScenePath = scenePath,
                Order = order,
                FullRect = fullRect,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an overlay contribution backed by an already resolved <see cref="PackedScene" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建基于已解析 <see cref="PackedScene" /> 的覆盖层贡献项。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">Stable identifier for diagnostics and ordering within the contributor.</para>
        ///     <para xml:lang="zh-CN">用于诊断和贡献者内部排序的稳定标识符。</para>
        /// </param>
        /// <param name="scene">
        ///     <para xml:lang="en">Pre-resolved <see cref="PackedScene" /> to instantiate for each card node.</para>
        ///     <para xml:lang="zh-CN">要为每个卡牌节点实例化的已解析 <see cref="PackedScene" />。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Draw order among capability overlays; larger values render on top.</para>
        ///     <para xml:lang="zh-CN">能力覆盖层之间的绘制顺序；数值越大越靠上层。</para>
        /// </param>
        /// <param name="fullRect">
        ///     <para xml:lang="en">Whether to apply a full-rectangle layout preset to the created overlay control.</para>
        ///     <para xml:lang="zh-CN">是否为创建的覆盖层控件应用全矩形布局预设。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A new <see cref="CardOverlayContribution" /> configured with <paramref name="scene" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置为使用 <paramref name="scene" /> 的新 <see cref="CardOverlayContribution" /> 实例。
        ///     </para>
        /// </returns>
        public static CardOverlayContribution FromScene(
            string id,
            PackedScene scene,
            int order = 0,
            bool fullRect = true)
        {
            return new()
            {
                Id = id,
                Scene = scene,
                Order = order,
                FullRect = fullRect,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an overlay contribution backed by a <see cref="Control" /> factory.</para>
        ///     <para xml:lang="zh-CN">创建基于 <see cref="Control" /> 工厂的覆盖层贡献项。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">Stable identifier for diagnostics and ordering within the contributor.</para>
        ///     <para xml:lang="zh-CN">用于诊断和贡献者内部排序的稳定标识符。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">
        ///         Factory delegate that returns a fresh <see cref="Control" /> instance for the given context, or
        ///         <see langword="null" /> to skip creating an overlay.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         根据上下文返回全新 <see cref="Control" /> 实例的工厂委托；返回 <see langword="null" /> 表示跳过该覆盖层。
        ///     </para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Draw order among capability overlays; larger values render on top.</para>
        ///     <para xml:lang="zh-CN">能力覆盖层之间的绘制顺序；数值越大越靠上层。</para>
        /// </param>
        /// <param name="fullRect">
        ///     <para xml:lang="en">Whether to apply a full-rectangle layout preset to the created overlay control.</para>
        ///     <para xml:lang="zh-CN">是否为创建的覆盖层控件应用全矩形布局预设。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A new <see cref="CardOverlayContribution" /> configured with <paramref name="factory" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置为使用 <paramref name="factory" /> 的新 <see cref="CardOverlayContribution" /> 实例。
        ///     </para>
        /// </returns>
        public static CardOverlayContribution FromFactory(
            string id,
            Func<CardOverlayContext, Control?> factory,
            int order = 0,
            bool fullRect = true)
        {
            return new()
            {
                Id = id,
                Factory = factory,
                Order = order,
                FullRect = fullRect,
            };
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional card model or capability hook that contributes visual overlays to the owning card node.
    ///         Contributions are added after base-game affliction and built-in overlay handling, so they stack without
    ///         replacing the base-game overlay slot.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         可选的卡牌模型或能力钩子，用于向所属卡牌节点提供可视覆盖层。贡献项会在游戏原版的苦痛及内置
    ///         覆盖层处理完成后加入，因此会叠加显示，而不会替换原版覆盖层槽位。
    ///     </para>
    /// </summary>
    public interface ICardOverlayContributor
    {
        /// <summary>
        ///     <para xml:lang="en">Returns visual overlays to attach for <paramref name="context" />.</para>
        ///     <para xml:lang="zh-CN">返回要为 <paramref name="context" /> 附加的可视覆盖层。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">
        ///         Runtime overlay context containing the card model, visual card node, and overlay container.
        ///     </para>
        ///     <para xml:lang="zh-CN">包含卡牌模型、可视卡牌节点及覆盖层容器的运行时上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Non-null overlay contributions to mount on the card node, or an empty sequence when no overlay should
        ///         be shown.
        ///     </para>
        ///     <para xml:lang="zh-CN">要挂载到卡牌节点上的非空覆盖层贡献序列；无需显示覆盖层时返回空序列。</para>
        /// </returns>
        IEnumerable<CardOverlayContribution> GetCardOverlays(CardOverlayContext context);
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional card capability that reports overlay asset paths for preloading and diagnostics.
    ///         Factory-created overlays that load resources internally should report those paths here or through
    ///         <see cref="IModelAssetPathContributor{TModel}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         可选卡牌能力：报告覆盖层用于预加载或诊断的资源路径。通过工厂创建且在内部加载资源的覆盖层，应在此处或通过
    ///         <see cref="IModelAssetPathContributor{TModel}" /> 报告这些路径。
    ///     </para>
    /// </summary>
    public interface ICardOverlayAssetPathContributor
    {
        /// <summary>
        ///     <para xml:lang="en">Returns additional overlay asset paths required by <paramref name="card" />.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="card" /> 所需的额外覆盖层资源路径。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card model whose overlay assets are being gathered.</para>
        ///     <para xml:lang="zh-CN">正在收集覆盖层资源的所属卡牌模型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Resource paths to include in preloading and asset diagnostics.</para>
        ///     <para xml:lang="zh-CN">要纳入预加载和资源诊断的资源路径序列。</para>
        /// </returns>
        IEnumerable<string> GetCardOverlayAssetPaths(CardModel card);
    }

    /// <summary>
    ///     <para xml:lang="en">Context passed to card-title contributors while composing a card's displayed title.</para>
    ///     <para xml:lang="zh-CN">组合卡牌显示标题时传给卡牌标题贡献者的上下文。</para>
    /// </summary>
    /// <param name="Card">
    ///     <para xml:lang="en">The card whose title is being composed.</para>
    ///     <para xml:lang="zh-CN">正在组合标题的卡牌。</para>
    /// </param>
    /// <param name="BaseTitleLocString">
    ///     <para xml:lang="en">
    ///         Localized string for the card's base title before upgrade suffixes and capability fragments.
    ///     </para>
    ///     <para xml:lang="zh-CN">附加升级后缀和能力片段之前的卡牌基础标题本地化字符串。</para>
    /// </param>
    /// <param name="BaseTitle">
    ///     <para xml:lang="en">Formatted base title text without the upgrade suffix.</para>
    ///     <para xml:lang="zh-CN">不含升级后缀的已格式化基础标题文本。</para>
    /// </param>
    /// <param name="UpgradeSuffix">
    ///     <para xml:lang="en">
    ///         Vanilla upgrade suffix appended to the base title, or an empty string when the card is not upgraded.
    ///     </para>
    ///     <para xml:lang="zh-CN">追加在基础标题后的原版升级后缀；卡牌未升级时为空字符串。</para>
    /// </param>
    /// <param name="VanillaTitle">
    ///     <para xml:lang="en">
    ///         Full vanilla title composed from <paramref name="BaseTitle" /> and <paramref name="UpgradeSuffix" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         由 <paramref name="BaseTitle" /> 与 <paramref name="UpgradeSuffix" /> 组合而成的完整原版标题。
    ///     </para>
    /// </param>
    public readonly record struct CardTitleContext(
        CardModel Card,
        LocString BaseTitleLocString,
        string BaseTitle,
        string UpgradeSuffix,
        string VanillaTitle);

    /// <summary>
    ///     <para xml:lang="en">Placement for capability-provided card title fragments.</para>
    ///     <para xml:lang="zh-CN">能力所提供卡牌标题片段的插入位置。</para>
    /// </summary>
    public enum CardTitleFragmentPlacement
    {
        /// <summary>
        ///     <para xml:lang="en">Insert before the card's base title.</para>
        ///     <para xml:lang="zh-CN">插入在卡牌基础标题之前。</para>
        /// </summary>
        BeforeBase,

        /// <summary>
        ///     <para xml:lang="en">Replace the card's base title. The first replacement wins.</para>
        ///     <para xml:lang="zh-CN">替换卡牌基础标题；首个替换生效。</para>
        /// </summary>
        ReplaceBase,

        /// <summary>
        ///     <para xml:lang="en">Insert after the selected base title and before the vanilla upgrade suffix.</para>
        ///     <para xml:lang="zh-CN">插入在选定基础标题之后、原版升级后缀之前。</para>
        /// </summary>
        AfterBase,

        /// <summary>
        ///     <para xml:lang="en">Insert after the vanilla upgrade suffix.</para>
        ///     <para xml:lang="zh-CN">插入在原版升级后缀之后。</para>
        /// </summary>
        AfterTitle,
    }

    /// <summary>
    ///     <para xml:lang="en">Localized card title fragment contributed by a capability.</para>
    ///     <para xml:lang="zh-CN">由能力贡献的本地化卡牌标题片段。</para>
    /// </summary>
    /// <param name="Text">
    ///     <para xml:lang="en">
    ///         Localized title fragment formatted with the owning card's and contributing capability's dynamic
    ///         variables.
    ///     </para>
    ///     <para xml:lang="zh-CN">携带所属卡牌及贡献能力动态变量进行格式化的本地化标题片段。</para>
    /// </param>
    /// <param name="Placement">
    ///     <para xml:lang="en">
    ///         Position relative to the base title and vanilla upgrade suffix. Defaults to
    ///         <see cref="CardTitleFragmentPlacement.AfterBase" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         相对基础标题与原版升级后缀的插入位置；默认为 <see cref="CardTitleFragmentPlacement.AfterBase" />。
    ///     </para>
    /// </param>
    /// <param name="Order">
    ///     <para xml:lang="en">
    ///         Relative ordering among fragments sharing the same placement. Smaller values appear first; ties preserve
    ///         contributor order.
    ///     </para>
    ///     <para xml:lang="zh-CN">同一插入位置内片段之间的排序值。较小值排在前面；相等时保持贡献者顺序。</para>
    /// </param>
    public readonly record struct CardTitleFragment(
        LocString Text,
        CardTitleFragmentPlacement Placement = CardTitleFragmentPlacement.AfterBase,
        int Order = 0);

    /// <summary>
    ///     <para xml:lang="en">Optional model capability that contributes localized card-title fragments.</para>
    ///     <para xml:lang="zh-CN">可选模型能力：贡献本地化的卡牌标题片段。</para>
    /// </summary>
    public interface ICardTitleContributor
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns title fragments for the card described by <paramref name="context" />. Fragments are formatted
        ///         through the game's <see cref="LocString" /> pipeline with the owning card's and capability's dynamic
        ///         variables.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="context" /> 对应卡牌的标题片段。片段会携带所属卡牌及能力的动态变量，经由游戏原版
        ///         <see cref="LocString" /> 格式化流程处理。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Multiple prefix or suffix fragments compose in order; when multiple contributors return
        ///         <see cref="CardTitleFragmentPlacement.ReplaceBase" />, the first replacement wins and additional
        ///         replacements are reported when <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         多个前缀或后缀片段会按顺序组合；当多个贡献者均返回
        ///         <see cref="CardTitleFragmentPlacement.ReplaceBase" /> 时，首个替换生效，其余替换会在启用
        ///         <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> 时记录冲突诊断。
        ///     </para>
        /// </remarks>
        /// <param name="context">
        ///     <para xml:lang="en">Title composition context containing the card and its vanilla title parts.</para>
        ///     <para xml:lang="zh-CN">包含卡牌及其原版标题各部分的标题组合上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Title fragments to apply to the card's title, or an empty sequence to leave the title unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">要应用到卡牌标题的片段序列；不修改标题时返回空序列。</para>
        /// </returns>
        IEnumerable<CardTitleFragment> GetTitleFragments(CardTitleContext context);
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional card interface for visually modifying its own type text. Returned strings follow BaseLib's
    ///         composition contract: entries containing <c>{Type}</c> wrap the current type text, while entries without
    ///         it replace the current text.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         可选卡牌接口：用于修改卡牌自身显示的类型文本。返回文本遵循与 BaseLib 相同的组合契约：包含 <c>{Type}</c> 的条目
    ///         会包裹当前类型文本，不包含该占位符的条目则会替换当前文本。
    ///     </para>
    /// </summary>
    public interface ICustomTypeTextCard
    {
        /// <summary>
        ///     <para xml:lang="en">Returns localized type text modifiers in application order.</para>
        ///     <para xml:lang="zh-CN">按应用顺序返回本地化类型文本修改器。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Ordered sequence of localized type text modifiers for this card.</para>
        ///     <para xml:lang="zh-CN">按顺序应用于此卡牌的本地化类型文本修改器序列。</para>
        /// </returns>
        IEnumerable<LocString> GetTypeModifiers();
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional model or model-capability hook for visually modifying a card's type text. The method signature
    ///         and composition contract match BaseLib's <c>ICardTypeTextModifier</c>.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         可选的模型或模型能力钩子，用于修改卡牌显示的类型文本。方法签名与组合契约均与 BaseLib 的
    ///         <c>ICardTypeTextModifier</c> 保持一致。
    ///     </para>
    /// </summary>
    public interface ICardTypeTextModifier
    {
        /// <summary>
        ///     <para xml:lang="en">Returns localized type text modifiers for <paramref name="card" /> in application order.</para>
        ///     <para xml:lang="zh-CN">按应用顺序返回适用于 <paramref name="card" /> 的本地化类型文本修改器。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card whose displayed type text is being composed.</para>
        ///     <para xml:lang="zh-CN">正在组合显示类型文本的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Ordered sequence of localized type text modifiers to apply to <paramref name="card" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">要按顺序应用到 <paramref name="card" /> 的本地化类型文本修改器序列。</para>
        /// </returns>
        IEnumerable<LocString> GetTypeModifiers(CardModel card);
    }

    /// <summary>
    ///     <para xml:lang="en">Optional model capability that contributes hand glow predicates for its owning card.</para>
    ///     <para xml:lang="zh-CN">可选模型能力：为所属卡牌贡献手牌发光判定。</para>
    /// </summary>
    public interface ICardGlowContributor
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether <paramref name="card" /> should display a gold hand glow. Results across contributors
        ///         are combined with logical OR.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判定 <paramref name="card" /> 是否应在手牌中显示金色发光。多个贡献者的结果按逻辑“或”合并。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card being evaluated for gold hand glow.</para>
        ///     <para xml:lang="zh-CN">正在评估金色手牌发光的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to make the card glow gold; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="true" /> 表示使卡牌显示金色发光；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        bool ShouldGlowGold(CardModel card)
        {
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether <paramref name="card" /> should display a red hand glow. Results across contributors
        ///         are combined with logical OR.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判定 <paramref name="card" /> 是否应在手牌中显示红色发光。多个贡献者的结果按逻辑“或”合并。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card being evaluated for red hand glow.</para>
        ///     <para xml:lang="zh-CN">正在评估红色手牌发光的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to make the card glow red; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="true" /> 表示使卡牌显示红色发光；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        bool ShouldGlowRed(CardModel card)
        {
            return false;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional card capability that contributes card-facing property overrides and additional tags.
    ///     </para>
    ///     <para xml:lang="zh-CN">可选卡牌能力：贡献卡牌属性覆盖与额外卡牌标签。</para>
    /// </summary>
    public interface ICardPropertyContributor
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a card type override for <paramref name="card" />, or <see langword="null" /> to leave the
        ///         current value unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="card" /> 的卡牌类型覆盖；返回 <see langword="null" /> 表示保持当前值不变。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         The first non-null contributor result wins; additional overrides are reported when
        ///         <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         首个非空结果生效；启用 <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> 后会记录其余覆盖结果。
        ///     </para>
        /// </remarks>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card whose type is being queried.</para>
        ///     <para xml:lang="zh-CN">正在查询卡牌类型的所属卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The overriding <see cref="CardType" />, or <see langword="null" /> to keep the existing type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         覆盖后的 <see cref="CardType" />；保持现有类型时返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        CardType? GetCardType(CardModel card)
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a card rarity override for <paramref name="card" />, or <see langword="null" /> to leave the
        ///         current value unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="card" /> 的卡牌稀有度覆盖；返回 <see langword="null" /> 表示保持当前值不变。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         The first non-null contributor result wins; additional overrides are reported when
        ///         <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         首个非空结果生效；启用 <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> 后会记录其余覆盖结果。
        ///     </para>
        /// </remarks>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card whose rarity is being queried.</para>
        ///     <para xml:lang="zh-CN">正在查询卡牌稀有度的所属卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The overriding <see cref="CardRarity" />, or <see langword="null" /> to keep the existing rarity.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         覆盖后的 <see cref="CardRarity" />；保持现有稀有度时返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        CardRarity? GetCardRarity(CardModel card)
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a target type override for <paramref name="card" />, or <see langword="null" /> to leave the
        ///         current value unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="card" /> 的目标类型覆盖；返回 <see langword="null" /> 表示保持当前值不变。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         The first non-null contributor result wins; additional overrides are reported when
        ///         <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         首个非空结果生效；启用 <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> 后会记录其余覆盖结果。
        ///     </para>
        /// </remarks>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card whose target type is being queried.</para>
        ///     <para xml:lang="zh-CN">正在查询目标类型的所属卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The overriding <see cref="TargetType" />, or <see langword="null" /> to keep the existing target type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         覆盖后的 <see cref="TargetType" />；保持现有目标类型时返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        TargetType? GetTargetType(CardModel card)
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns additional card tags for <paramref name="card" />. Tags from all contributors are appended to
        ///         the existing tags and then deduplicated.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="card" /> 的额外卡牌标签。所有贡献者的标签都会追加到现有标签之后并去重。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card whose tags are being collected.</para>
        ///     <para xml:lang="zh-CN">正在收集卡牌标签的所属卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Additional <see cref="CardTag" /> values to merge into the card's tag set.</para>
        ///     <para xml:lang="zh-CN">要合并到卡牌标签集合中的额外 <see cref="CardTag" /> 序列。</para>
        /// </returns>
        IEnumerable<CardTag> GetTags(CardModel card)
        {
            return [];
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Optional card capability that contributes local energy-cost modifications.</para>
    ///     <para xml:lang="zh-CN">可选卡牌能力：贡献卡牌本地能量费用修正。</para>
    /// </summary>
    public interface ICardEnergyCostContributor
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Modifies the owning card's current local energy cost. This runs when
        ///         <see cref="CostModifiers.Local" /> is requested, including normal
        ///         <see cref="CostModifiers.All" /> card display and playability checks.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         修改所属卡牌当前的本地能量费用。在请求 <see cref="CostModifiers.Local" /> 时调用，
        ///         包括常规 <see cref="CostModifiers.All" /> 卡牌显示与可打出检查。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card whose energy cost is being evaluated.</para>
        ///     <para xml:lang="zh-CN">正在计算能量费用的所属卡牌。</para>
        /// </param>
        /// <param name="currentCost">
        ///     <para xml:lang="en">The running energy cost produced by base calculation and earlier contributors.</para>
        ///     <para xml:lang="zh-CN">由基础计算及先前贡献者得出的当前能量费用。</para>
        /// </param>
        /// <param name="modifiers">
        ///     <para xml:lang="en">The active <see cref="CostModifiers" /> flags for the current query.</para>
        ///     <para xml:lang="zh-CN">当前费用查询使用的 <see cref="CostModifiers" /> 标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The modified energy cost; the final aggregate result is clamped to at least zero.
        ///     </para>
        ///     <para xml:lang="zh-CN">修正后的能量费用；最终汇总结果会被限制为不小于零。</para>
        /// </returns>
        int ModifyEnergyCost(CardModel card, int currentCost, CostModifiers modifiers)
        {
            return currentCost;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Optional card capability that contributes local star-cost modifications.</para>
    ///     <para xml:lang="zh-CN">可选卡牌能力：贡献卡牌本地辉星费用修正。</para>
    /// </summary>
    public interface ICardStarCostContributor
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Modifies the owning card's current local star cost. Return a negative value to keep the
        ///         star cost hidden.
        ///     </para>
        ///     <para xml:lang="zh-CN">修改所属卡牌当前的本地辉星费用。返回负数可保持辉星费用隐藏。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card whose star cost is being evaluated.</para>
        ///     <para xml:lang="zh-CN">正在计算辉星费用的所属卡牌。</para>
        /// </param>
        /// <param name="currentCost">
        ///     <para xml:lang="en">The running star cost produced by base calculation and earlier contributors.</para>
        ///     <para xml:lang="zh-CN">由基础计算及先前贡献者得出的当前辉星费用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified star cost, or a negative value to hide the star cost.</para>
        ///     <para xml:lang="zh-CN">修正后的辉星费用；返回负数表示隐藏辉星费用。</para>
        /// </returns>
        int ModifyStarCost(CardModel card, int currentCost)
        {
            return currentCost;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional card capability that contributes playability overrides and turn-end-in-hand checks.
    ///     </para>
    ///     <para xml:lang="zh-CN">可选卡牌能力：贡献出牌可用性覆盖及手牌回合结束效果判定。</para>
    /// </summary>
    public interface ICardPlayStateContributor
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns <see langword="null" /> to leave current playability unchanged, or a boolean value to override
        ///         whether <paramref name="card" /> can be played.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="null" /> 表示不修改当前可打出状态；否则返回布尔值以覆盖 <paramref name="card" />
        ///         是否可打出。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Contributors run in capability order and later non-null results replace earlier results. Multiple
        ///         overrides are reported when <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         贡献者按能力顺序运行，后续非空结果会覆盖先前结果。启用
        ///         <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> 后会记录多次覆盖。
        ///     </para>
        /// </remarks>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card whose playability is being checked.</para>
        ///     <para xml:lang="zh-CN">正在检查是否可打出的所属卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to allow playing, <see langword="false" /> to prevent playing, or
        ///         <see langword="null" /> to leave the current decision unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="true" /> 允许打出，返回 <see langword="false" /> 禁止打出，返回
        ///         <see langword="null" /> 保持当前判定不变。
        ///     </para>
        /// </returns>
        bool? CanPlay(CardModel card)
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether <paramref name="card" /> should receive turn-end-in-hand handling. Results across
        ///         contributors are combined using logical OR.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判定 <paramref name="card" /> 是否应接收手牌回合结束处理。所有贡献者的结果按逻辑“或”合并。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card being checked for turn-end-in-hand effects.</para>
        ///     <para xml:lang="zh-CN">正在检查是否具有手牌回合结束效果的所属卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the card should trigger turn-end-in-hand handling; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若卡牌应触发手牌回合结束处理则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        bool HasTurnEndInHandEffect(CardModel card)
        {
            return false;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional card capability that routes the owning card to a custom destination pile after play.
    ///     </para>
    ///     <para xml:lang="zh-CN">可选卡牌能力：自定义所属卡牌打出后的去向牌堆。</para>
    /// </summary>
    public interface ICardPlayResultContributor
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a destination pile override for <paramref name="card" /> after play, or
        ///         <see langword="null" /> to keep the current result pile.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="card" /> 打出后的目标牌堆覆盖；返回 <see langword="null" /> 表示保持当前目标牌堆。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         The first non-null contributor result wins; additional overrides are reported when
        ///         <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         首个非空结果生效；启用 <see cref="ModelCapabilityDiagnostics.ConflictLogs" /> 后会记录其余覆盖结果。
        ///     </para>
        /// </remarks>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card whose post-play destination pile is being resolved.</para>
        ///     <para xml:lang="zh-CN">正在解析打出后去向牌堆的所属卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The overriding <see cref="PileType" />, or <see langword="null" /> to leave the destination unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         覆盖后的 <see cref="PileType" />；保持默认去向时返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        PileType? GetResultPileTypeForCardPlay(CardModel card)
        {
            return null;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Optional card capability that can carry itself over from an original card to its transform result.
    ///     </para>
    ///     <para xml:lang="zh-CN">可选卡牌能力：可将自身从转化前的原卡牌延续到转化后的结果卡牌。</para>
    /// </summary>
    public interface ICardTransformCarryOverCapability
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether this capability should be carried over from <paramref name="original" /> to
        ///         <paramref name="replacement" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判定此能力是否应从 <paramref name="original" /> 延续到 <paramref name="replacement" />。
        ///     </para>
        /// </summary>
        /// <param name="original">
        ///     <para xml:lang="en">The card being transformed away.</para>
        ///     <para xml:lang="zh-CN">被转化替换的原卡牌。</para>
        /// </param>
        /// <param name="replacement">
        ///     <para xml:lang="en">The new card produced by the transformation.</para>
        ///     <para xml:lang="zh-CN">转化产生的新卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to carry this capability over to <paramref name="replacement" />; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="true" /> 表示延续到 <paramref name="replacement" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        bool ShouldCarryOverToTransformResult(CardModel original, CardModel replacement)
        {
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates the capability instance to attach to <paramref name="replacement" />. By default, delegates to
        ///         <see cref="IModelCapabilityCloneHandler.CloneFor" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建要附加到 <paramref name="replacement" /> 的能力实例。默认委托给
        ///         <see cref="IModelCapabilityCloneHandler.CloneFor" />。
        ///     </para>
        /// </summary>
        /// <param name="original">
        ///     <para xml:lang="en">The card being transformed away.</para>
        ///     <para xml:lang="zh-CN">被转化替换的原卡牌。</para>
        /// </param>
        /// <param name="replacement">
        ///     <para xml:lang="en">The new card receiving the carried-over capability.</para>
        ///     <para xml:lang="zh-CN">接收延续能力的新卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A capability instance ready to be applied to <paramref name="replacement" />.</para>
        ///     <para xml:lang="zh-CN">可直接应用到 <paramref name="replacement" /> 的能力实例。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown by the default implementation when this capability does not implement
        ///         <see cref="IModelCapabilityCloneHandler" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         默认实现中，若此能力未实现 <see cref="IModelCapabilityCloneHandler" />，则抛出此异常。
        ///     </para>
        /// </exception>
        IModelCapability CreateCarryOverCapability(CardModel original, CardModel replacement)
        {
            if (this is IModelCapabilityCloneHandler cloneHandler)
                return cloneHandler.CloneFor(replacement);

            throw new InvalidOperationException(
                $"Capability '{GetType().FullName}' must implement IModelCapabilityCloneHandler to carry over through transform.");
        }
    }

    internal static class CardModelCapabilityHost
    {
        private const string CardTypeSurface = "card property/type";
        private const string CardRaritySurface = "card property/rarity";
        private const string TargetTypeSurface = "card property/target-type";
        private const string TagsSurface = "card property/tags";
        private const string CanPlaySurface = "card play/can-play";
        private const string TurnEndInHandSurface = "card play/turn-end-in-hand";
        private const string ResultPileSurface = "card play/result-pile";
        private const string DynamicVarPreviewSurface = "card dynamic-var/preview";
        private const string DescriptionSurface = "card description/fragments";
        private const string EnergyCostSurface = "card energy-cost/local";
        private const string StarCostSurface = "card star-cost/local";
        private const string TitleSurface = "card display/title";
        private const string HoverTipsSurface = "card display/hover-tips";
        private const string OverlaySurface = "card display/overlay";
        private const string OverlayAssetPathsSurface = "card asset/overlay-paths";
        private const string GoldGlowSurface = "card display/gold-glow";
        private const string RedGlowSurface = "card display/red-glow";

        internal static bool HasTitleContributors(CardModel card)
        {
            return ModelCapabilityHost.HasCapabilities(card, ModelCapabilityInterfaceFlags.CardTitle);
        }

        internal static void ApplyTitleFragments(CardTitleContext context, ref string title)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    context.Card,
                    ModelCapabilityInterfaceFlags.CardTitle,
                    out var snapshot))
                return;

            List<OrderedTitleFragment> beforeFragments = [];
            List<OrderedTitleFragment> afterBaseFragments = [];
            List<OrderedTitleFragment> afterTitleFragments = [];
            OrderedTitleFragment? replacementFragment = null;
            ICardTitleContributor? replacementSource = null;
            var capabilityIndex = 0;
            foreach (var item in snapshot)
            {
                if (item is not ICardTitleContributor capability)
                    continue;

                var currentSourceIndex = capabilityIndex++;
                IReadOnlyList<CardTitleFragment> fragments;
                try
                {
                    fragments = [.. capability.GetTitleFragments(context) ?? []];
                }
                catch (Exception ex)
                {
                    LogFailure(capability, context.Card, TitleSurface, ex);
                    continue;
                }

                foreach (var (locString, placement, order) in fragments)
                    try
                    {
                        PrepareTitleFragment(context, locString, capability);
                        var text = locString.GetFormattedText();
                        if (text.Length == 0) continue;

                        var orderedFragment = new OrderedTitleFragment(
                            text,
                            order,
                            currentSourceIndex);
                        switch (placement)
                        {
                            case CardTitleFragmentPlacement.BeforeBase:
                                beforeFragments.Add(orderedFragment);
                                break;
                            case CardTitleFragmentPlacement.ReplaceBase:
                                if (replacementFragment == null)
                                {
                                    replacementFragment = orderedFragment;
                                    replacementSource = capability;
                                    break;
                                }

                                ModelCapabilityDiagnostics.WarnSurfaceConflict(
                                    TitleSurface,
                                    context.Card,
                                    replacementSource!,
                                    replacementFragment.Value.Text,
                                    capability,
                                    text);
                                break;
                            case CardTitleFragmentPlacement.AfterTitle:
                                afterTitleFragments.Add(orderedFragment);
                                break;
                            default:
                                afterBaseFragments.Add(orderedFragment);
                                break;
                        }
                    }
                    catch (Exception ex)
                    {
                        LogFailure(capability, context.Card, TitleSurface, ex);
                    }
            }

            if (beforeFragments.Count == 0 &&
                replacementFragment == null &&
                afterBaseFragments.Count == 0 &&
                afterTitleFragments.Count == 0)
                return;

            title = string.Concat(
                beforeFragments
                    .OrderBy(static fragment => fragment.Order)
                    .ThenBy(static fragment => fragment.SourceIndex)
                    .Select(static fragment => fragment.Text)
                    .Concat([replacementFragment?.Text ?? context.BaseTitle])
                    .Concat(afterBaseFragments
                        .OrderBy(static fragment => fragment.Order)
                        .ThenBy(static fragment => fragment.SourceIndex)
                        .Select(static fragment => fragment.Text))
                    .Concat([context.UpgradeSuffix])
                    .Concat(afterTitleFragments
                        .OrderBy(static fragment => fragment.Order)
                        .ThenBy(static fragment => fragment.SourceIndex)
                        .Select(static fragment => fragment.Text)));
        }

        internal static CardType ApplyCardType(CardModel card, CardType current)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardProperty,
                    out var snapshot))
                return current;

            var hasWinner = false;
            var winnerValue = default(CardType);
            ICardPropertyContributor? winner = null;

            foreach (var item in snapshot)
            {
                if (item is not ICardPropertyContributor capability)
                    continue;

                CardType? value;
                try
                {
                    value = capability.GetCardType(card);
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, CardTypeSurface, ex);
                    continue;
                }

                if (!value.HasValue)
                    continue;

                if (!hasWinner)
                {
                    hasWinner = true;
                    winnerValue = value.Value;
                    winner = capability;
                    if (!ModelCapabilityDiagnostics.ShouldInspectConflicts)
                        return winnerValue;
                    continue;
                }

                ModelCapabilityDiagnostics.WarnSurfaceConflict(
                    CardTypeSurface,
                    card,
                    winner!,
                    winnerValue,
                    capability,
                    value.Value);
            }

            return hasWinner ? winnerValue : current;
        }

        internal static CardRarity ApplyCardRarity(CardModel card, CardRarity current)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardProperty,
                    out var snapshot))
                return current;

            var hasWinner = false;
            var winnerValue = default(CardRarity);
            ICardPropertyContributor? winner = null;

            foreach (var item in snapshot)
            {
                if (item is not ICardPropertyContributor capability)
                    continue;

                CardRarity? value;
                try
                {
                    value = capability.GetCardRarity(card);
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, CardRaritySurface, ex);
                    continue;
                }

                if (!value.HasValue)
                    continue;

                if (!hasWinner)
                {
                    hasWinner = true;
                    winnerValue = value.Value;
                    winner = capability;
                    if (!ModelCapabilityDiagnostics.ShouldInspectConflicts)
                        return winnerValue;
                    continue;
                }

                ModelCapabilityDiagnostics.WarnSurfaceConflict(
                    CardRaritySurface,
                    card,
                    winner!,
                    winnerValue,
                    capability,
                    value.Value);
            }

            return hasWinner ? winnerValue : current;
        }

        internal static TargetType ApplyTargetType(CardModel card, TargetType current)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardProperty,
                    out var snapshot))
                return current;

            var hasWinner = false;
            var winnerValue = default(TargetType);
            ICardPropertyContributor? winner = null;

            foreach (var item in snapshot)
            {
                if (item is not ICardPropertyContributor capability)
                    continue;

                TargetType? value;
                try
                {
                    value = capability.GetTargetType(card);
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, TargetTypeSurface, ex);
                    continue;
                }

                if (!value.HasValue)
                    continue;

                if (!hasWinner)
                {
                    hasWinner = true;
                    winnerValue = value.Value;
                    winner = capability;
                    if (!ModelCapabilityDiagnostics.ShouldInspectConflicts)
                        return winnerValue;
                    continue;
                }

                ModelCapabilityDiagnostics.WarnSurfaceConflict(
                    TargetTypeSurface,
                    card,
                    winner!,
                    winnerValue,
                    capability,
                    value.Value);
            }

            return hasWinner ? winnerValue : current;
        }

        internal static IEnumerable<CardTag> ApplyTags(CardModel card, IEnumerable<CardTag> current)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardProperty,
                    out var snapshot))
                return current;

            List<CardTag>? extraTags = null;
            foreach (var item in snapshot)
            {
                if (item is not ICardPropertyContributor capability)
                    continue;

                IReadOnlyList<CardTag> tags = [];
                try
                {
                    tags = capability.GetTags(card)?.ToArray() ?? [];
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, TagsSurface, ex);
                }

                foreach (var tag in tags)
                {
                    extraTags ??= [];
                    extraTags.Add(tag);
                }
            }

            return extraTags is not { Count: > 0 } ? current : MergeTags(current, extraTags);
        }

        internal static bool HasEnergyCostContributors(CardModel card)
        {
            return ModelCapabilityHost.HasCapabilities(card, ModelCapabilityInterfaceFlags.CardEnergyCost);
        }

        internal static bool HasStarCostContributors(CardModel card)
        {
            return ModelCapabilityHost.HasCapabilities(card, ModelCapabilityInterfaceFlags.CardStarCost);
        }

        internal static int ApplyEnergyCost(CardModel card, CostModifiers modifiers, int current)
        {
            if (!modifiers.HasFlag(CostModifiers.Local) ||
                card.EnergyCost.CostsX ||
                current < 0 ||
                !ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardEnergyCost,
                    out var snapshot))
                return current;

            var result = current;
            foreach (var item in snapshot)
            {
                if (item is not ICardEnergyCostContributor capability)
                    continue;

                try
                {
                    result = capability.ModifyEnergyCost(card, result, modifiers);
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, EnergyCostSurface, ex);
                }
            }

            return Math.Max(0, result);
        }

        internal static int ApplyStarCost(CardModel card, int current)
        {
            if (card.HasStarCostX ||
                !ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardStarCost,
                    out var snapshot))
                return current;

            var result = current;
            foreach (var item in snapshot)
            {
                if (item is not ICardStarCostContributor capability)
                    continue;

                try
                {
                    result = capability.ModifyStarCost(card, result);
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, StarCostSurface, ex);
                }
            }

            return result < 0 ? result : Math.Max(0, result);
        }

        internal static bool ApplyCanPlay(CardModel card, bool current)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardPlayState,
                    out var snapshot))
                return current;

            var result = current;
            var hasPrevious = false;
            var previousValue = false;
            ICardPlayStateContributor? previous = null;

            foreach (var item in snapshot)
            {
                if (item is not ICardPlayStateContributor capability)
                    continue;

                bool? value;
                try
                {
                    value = capability.CanPlay(card);
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, CanPlaySurface, ex);
                    continue;
                }

                if (!value.HasValue)
                    continue;

                if (hasPrevious)
                    ModelCapabilityDiagnostics.WarnSurfaceConflict(
                        CanPlaySurface,
                        card,
                        previous!,
                        previousValue,
                        capability,
                        value.Value);

                result = value.Value;
                previousValue = result;
                previous = capability;
                hasPrevious = true;
            }

            return result;
        }

        internal static bool HasTurnEndInHandEffect(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardPlayState,
                    out var snapshot))
                return false;

            foreach (var item in snapshot)
            {
                if (item is not ICardPlayStateContributor capability)
                    continue;

                try
                {
                    if (capability.HasTurnEndInHandEffect(card))
                        return true;
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, TurnEndInHandSurface, ex);
                }
            }

            return false;
        }

        internal static PileType ApplyResultPileTypeForCardPlay(CardModel card, PileType current)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardPlayResult,
                    out var snapshot))
                return current;

            var hasWinner = false;
            var winnerValue = default(PileType);
            ICardPlayResultContributor? winner = null;

            foreach (var item in snapshot)
            {
                if (item is not ICardPlayResultContributor capability)
                    continue;

                PileType? value;
                try
                {
                    value = capability.GetResultPileTypeForCardPlay(card);
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, ResultPileSurface, ex);
                    continue;
                }

                if (!value.HasValue)
                    continue;

                if (!hasWinner)
                {
                    hasWinner = true;
                    winnerValue = value.Value;
                    winner = capability;
                    if (!ModelCapabilityDiagnostics.ShouldInspectConflicts)
                        return winnerValue;
                    continue;
                }

                ModelCapabilityDiagnostics.WarnSurfaceConflict(
                    ResultPileSurface,
                    card,
                    winner!,
                    winnerValue,
                    capability,
                    value.Value);
            }

            return hasWinner ? winnerValue : current;
        }

        internal static void CarryOverTransformCapabilities(CardModel original, CardModel? replacement)
        {
            if (replacement == null || ReferenceEquals(original, replacement))
                return;

            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    original,
                    ModelCapabilityInterfaceFlags.CardTransformCarryOver,
                    out var snapshot))
                return;

            foreach (var item in snapshot)
            {
                if (item is not ICardTransformCarryOverCapability capability)
                    continue;

                if (!capability.ShouldCarryOverToTransformResult(original, replacement))
                    continue;

                var carried = capability.CreateCarryOverCapability(original, replacement);
                if (carried.Owner != null)
                {
                    if (!ReferenceEquals(carried.Owner, replacement))
                        throw new InvalidOperationException(
                            $"Transform carry-over capability '{carried.CapabilityId}' was attached to an " +
                            "unexpected model.");

                    carried.Detach(true);
                }

                replacement.Capabilities().Apply(carried);
            }
        }

        internal static void UpdateDynamicVarPreviews(
            CardModel card,
            CardPreviewMode previewMode,
            Creature? target)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.ModelDynamicVar,
                    out var snapshot))
                return;

            foreach (var item in snapshot)
            {
                if (item is not IModelDynamicVarContributor capability)
                    continue;

                DynamicVarSet? dynamicVars = null;
                try
                {
                    dynamicVars = capability.GetDynamicVars(card);
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, DynamicVarPreviewSurface, ex);
                }

                if (dynamicVars == null)
                    continue;

                dynamicVars.ClearPreview();
                card.UpdateDynamicVarPreview(previewMode, target, dynamicVars);
            }
        }

        internal static void ApplyDescriptionFragments(
            CardModel card,
            PileType pileType,
            object? previewType,
            Creature? target,
            List<string> lines)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardDescription,
                    out var snapshot))
                return;

            var context = new CardDescriptionContext(
                card,
                pileType,
                target,
                string.Equals(previewType?.ToString(), "Upgrade", StringComparison.Ordinal));

            List<OrderedDescriptionFragment> beforeFragments = [];
            List<OrderedDescriptionFragment> afterFragments = [];
            var capabilityIndex = 0;
            foreach (var item in snapshot)
            {
                if (item is not ICardDescriptionContributor capability)
                    continue;

                var currentSourceIndex = capabilityIndex++;
                IReadOnlyList<CardDescriptionFragment> fragments;
                try
                {
                    fragments = [.. capability.GetDescriptionFragments(context) ?? []];
                }
                catch (Exception ex)
                {
                    LogFailure(capability, context.Card, DescriptionSurface, ex);
                    continue;
                }

                foreach (var (locString, cardDescriptionFragmentPlacement, order) in fragments)
                    try
                    {
                        PrepareDescriptionFragment(context, locString, capability);

                        var text = locString.GetFormattedText();
                        if (string.IsNullOrWhiteSpace(text)) continue;
                        var orderedFragment = new OrderedDescriptionFragment(
                            text,
                            order,
                            currentSourceIndex);
                        if (cardDescriptionFragmentPlacement == CardDescriptionFragmentPlacement.BeforeBase)
                            beforeFragments.Add(orderedFragment);
                        else
                            afterFragments.Add(orderedFragment);
                    }
                    catch (Exception ex)
                    {
                        LogFailure(capability, context.Card, DescriptionSurface, ex);
                    }
            }

            if (beforeFragments.Count == 0 && afterFragments.Count == 0)
                return;

            var beforeText = beforeFragments
                .OrderBy(static fragment => fragment.Order)
                .ThenBy(static fragment => fragment.SourceIndex)
                .Select(static fragment => fragment.Text)
                .ToArray();
            var afterText = afterFragments
                .OrderBy(static fragment => fragment.Order)
                .ThenBy(static fragment => fragment.SourceIndex)
                .Select(static fragment => fragment.Text)
                .ToArray();

            if (beforeText.Length > 0)
                lines.InsertRange(0, beforeText);

            if (afterText.Length <= 0)
                return;

            var afterBaseIndex = lines.Count == 0 ? 0 : beforeText.Length + 1;
            lines.InsertRange(Math.Min(afterBaseIndex, lines.Count), afterText);
        }

        internal static void ResetOwnerCardDynamicVarsForDowngrade(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardCapability,
                    out var snapshot))
                return;

            foreach (var item in snapshot)
                if (item is CardCapability capability && IsStillAttachedToCard(capability, card))
                    capability.ResetDynamicVarsForDowngrade();
        }

        internal static void AfterOwnerCardUpgraded(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardCapability,
                    out var snapshot))
                return;

            foreach (var item in snapshot)
            {
                if (item is not CardCapability capability || !IsStillAttachedToCard(capability, card))
                    continue;

                capability.NotifyOwnerCardUpgraded(card);
                if (!IsStillAttachedToCard(capability, card))
                    continue;

                capability.RecalculateDynamicVarsForUpgradeOrEnchant();
            }
        }

        internal static void AfterOwnerCardUpgradeFinalized(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardCapability,
                    out var snapshot))
                return;

            foreach (var item in snapshot)
            {
                if (item is not CardCapability capability || !IsStillAttachedToCard(capability, card))
                    continue;

                capability.FinalizeDynamicVarUpgrade();
                if (!IsStillAttachedToCard(capability, card))
                    continue;

                capability.NotifyOwnerCardUpgradeFinalized(card);
            }
        }

        internal static void AfterOwnerCardDowngraded(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardCapability,
                    out var snapshot))
                return;

            foreach (var item in snapshot)
            {
                if (item is not CardCapability capability || !IsStillAttachedToCard(capability, card))
                    continue;

                capability.NotifyOwnerCardDowngraded(card);
            }
        }

        internal static void AfterOwnerCardTransformedFrom(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardCapability,
                    out var snapshot))
                return;

            foreach (var item in snapshot)
            {
                if (item is not CardCapability capability || !IsStillAttachedToCard(capability, card))
                    continue;

                capability.NotifyOwnerCardTransformedFrom(card);
            }
        }

        internal static void AfterOwnerCardTransformedTo(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardCapability,
                    out var snapshot))
                return;

            foreach (var item in snapshot)
            {
                if (item is not CardCapability capability || !IsStillAttachedToCard(capability, card))
                    continue;

                capability.NotifyOwnerCardTransformedTo(card);
            }
        }

        private static void PrepareDescriptionFragment(
            CardDescriptionContext context,
            LocString locString,
            ICardDescriptionContributor source)
        {
            var card = context.Card;

            card.DynamicVars.AddTo(locString);
            if (source is IModelDynamicVarContributor dynamicVarCapability and IModelCapability capability)
                ModelCapabilityHost.AddDynamicVarsTo(
                    card,
                    capability,
                    dynamicVarCapability.LocStringVariableScope,
                    dynamicVarCapability.GetDynamicVars(card),
                    locString);

            var upgradeDisplay = context.IsUpgradePreview
                ? UpgradeDisplay.UpgradePreview
                : card.IsUpgraded
                    ? UpgradeDisplay.Upgraded
                    : UpgradeDisplay.Normal;
            locString.Add(new IfUpgradedVar(upgradeDisplay));

            var onTable = context.PileType is PileType.Hand or PileType.Play;
            locString.Add("OnTable", onTable);
            locString.Add("InCombat",
                CombatManager.Instance.IsInProgress && (card.Pile?.IsCombatPile ?? context.PileType.IsCombatPile()));
            locString.Add("IsTargeting", context.Target != null);
            locString.Add("TargetType", card.TargetType.ToString());
            locString.Add("GainsBlock", card.GainsBlock);
            locString.Add("IsOstyAlive", card.IsMutable && (card.Owner?.IsOstyAlive ?? false));
            StandardLocStringTokens.AddStandardIconTokens(card, locString);

            var energyPrefix = EnergyIconHelper.GetPrefix(card);
            foreach (var value in locString.Variables.Values)
                if (value is EnergyVar energyVar)
                    energyVar.ColorPrefix = energyPrefix;
        }

        private static void PrepareTitleFragment(
            CardTitleContext context,
            LocString locString,
            ICardTitleContributor source)
        {
            var card = context.Card;

            card.DynamicVars.AddTo(locString);
            if (source is IModelDynamicVarContributor dynamicVarCapability and IModelCapability capability)
                ModelCapabilityHost.AddDynamicVarsTo(
                    card,
                    capability,
                    dynamicVarCapability.LocStringVariableScope,
                    dynamicVarCapability.GetDynamicVars(card),
                    locString);

            var upgradeDisplay = card.IsUpgraded
                ? UpgradeDisplay.Upgraded
                : UpgradeDisplay.Normal;
            locString.Add(new IfUpgradedVar(upgradeDisplay));
            locString.Add("BaseTitle", context.BaseTitle);
            locString.Add("UpgradeSuffix", context.UpgradeSuffix);
            locString.Add("VanillaTitle", context.VanillaTitle);
            StandardLocStringTokens.AddStandardIconTokens(card, locString);
        }

        internal static IEnumerable<IHoverTip> GetHoverTips(CardModel card)
        {
            if (!ModelCapabilityHost.HasCapabilities(
                    card,
                    ModelCapabilityInterfaceFlags.ModelHoverTip | ModelCapabilityInterfaceFlags.CardHoverTip))
                yield break;

            foreach (var tip in ModelCapabilityHost.GetHoverTips(card))
                yield return tip;

            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardHoverTip,
                    out var snapshot))
                yield break;

            foreach (var item in snapshot)
            {
                if (item is not ICardHoverTipContributor capability)
                    continue;

                IReadOnlyList<IHoverTip> tips = [];
                try
                {
                    tips = capability.GetHoverTips(card)?.ToArray() ?? [];
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, HoverTipsSurface, ex);
                }

                foreach (var tip in tips)
                    yield return tip;
            }
        }

        internal static bool HasHoverTipContributors(CardModel card)
        {
            return ModelCapabilityHost.HasCapabilities(
                card,
                ModelCapabilityInterfaceFlags.ModelHoverTip | ModelCapabilityInterfaceFlags.CardHoverTip);
        }

        internal static IEnumerable<OrderedCardOverlayContribution> GetOverlayContributions(
            CardOverlayContext context)
        {
            var sourceIndex = 0;
            if (context.Card is ICardOverlayContributor cardContributor)
                foreach (var contribution in GetOverlayContributions(context, cardContributor, sourceIndex++))
                    yield return contribution;

            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    context.Card,
                    ModelCapabilityInterfaceFlags.CardOverlay,
                    out var snapshot))
                yield break;

            foreach (var item in snapshot)
                if (item is ICardOverlayContributor capability)
                    foreach (var contribution in GetOverlayContributions(context, capability, sourceIndex++))
                        yield return contribution;
        }

        private static IEnumerable<OrderedCardOverlayContribution> GetOverlayContributions(
            CardOverlayContext context,
            ICardOverlayContributor source,
            int sourceIndex)
        {
            IReadOnlyList<CardOverlayContribution> contributions = [];
            TryRun(source, context.Card, OverlaySurface,
                () => contributions = [.. source.GetCardOverlays(context) ?? []]);

            foreach (var contribution in contributions)
            {
                if (contribution == null)
                {
                    LogFailure(
                        source,
                        context.Card,
                        OverlaySurface,
                        new InvalidOperationException("Card overlay contributors cannot return null entries."));
                    continue;
                }

                yield return new(source, contribution, sourceIndex);
            }
        }

        internal static IEnumerable<string> GetOverlayAssetPaths(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardOverlayAssetPath,
                    out var snapshot))
                yield break;

            foreach (var item in snapshot)
            {
                if (item is not ICardOverlayAssetPathContributor capability)
                    continue;

                IReadOnlyList<string> paths = [];
                try
                {
                    paths = capability.GetCardOverlayAssetPaths(card)?.ToArray() ?? [];
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, OverlayAssetPathsSurface, ex);
                }

                foreach (var path in paths)
                    yield return path;
            }
        }

        internal static bool ShouldGlowGold(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardGlow,
                    out var snapshot))
                return false;

            foreach (var item in snapshot)
            {
                if (item is not ICardGlowContributor capability)
                    continue;

                try
                {
                    if (capability.ShouldGlowGold(card))
                        return true;
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, GoldGlowSurface, ex);
                }
            }

            return false;
        }

        internal static bool ShouldGlowRed(CardModel card)
        {
            if (!ModelCapabilityHost.TryGetCapabilitySnapshot(
                    card,
                    ModelCapabilityInterfaceFlags.CardGlow,
                    out var snapshot))
                return false;

            foreach (var item in snapshot)
            {
                if (item is not ICardGlowContributor capability)
                    continue;

                try
                {
                    if (capability.ShouldGlowRed(card))
                        return true;
                }
                catch (Exception ex)
                {
                    LogFailure(capability, card, RedGlowSurface, ex);
                }
            }

            return false;
        }

        private static IEnumerable<CardTag> MergeTags(
            IEnumerable<CardTag> current,
            IReadOnlyList<CardTag> extraTags)
        {
            HashSet<CardTag> seen = [];
            foreach (var tag in current)
                if (seen.Add(tag))
                    yield return tag;

            foreach (var tag in extraTags)
                if (seen.Add(tag))
                    yield return tag;
        }

        private static void TryRun<TCapability>(
            TCapability capability,
            CardModel card,
            string surface,
            Action action)
            where TCapability : class
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                LogFailure(capability, card, surface, ex);
            }
        }

        private static void LogFailure<TCapability>(
            TCapability capability,
            CardModel card,
            string surface,
            Exception ex)
            where TCapability : class
        {
            ModelCapabilityDiagnostics.WarnFailure(surface, card, capability, ex);
        }

        private static bool IsStillAttachedToCard(CardCapability capability, CardModel card)
        {
            return ReferenceEquals(capability.Owner, card);
        }

        private readonly record struct OrderedTitleFragment(string Text, int Order, int SourceIndex);

        private readonly record struct OrderedDescriptionFragment(string Text, int Order, int SourceIndex);

        internal readonly record struct OrderedCardOverlayContribution(
            ICardOverlayContributor Source,
            CardOverlayContribution Contribution,
            int SourceIndex);
    }
}
