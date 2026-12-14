using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SmartFormat.Core.Extensions;
using STS2RitsuLib.Localization;
using STS2RitsuLib.Localization.SmartFormat;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Carries a secondary-resource ID and numeric value for
    ///         <see cref="SecondaryResourceIconsFormatter" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see cref="SecondaryResourceIconsFormatter" /> 携带次级资源 ID 和数值。
    ///     </para>
    /// </summary>
    public class SecondaryResourceVar : DynamicVar
    {
        /// <summary>
        ///     <para xml:lang="en">Initializes a secondary-resource dynamic variable.</para>
        ///     <para xml:lang="zh-CN">初始化次级资源动态变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">The dynamic variable name referenced by localization templates.</para>
        ///     <para xml:lang="zh-CN">本地化模板引用的动态变量名称。</para>
        /// </param>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered secondary-resource ID (or unique local ID).</para>
        ///     <para xml:lang="zh-CN">已注册次级资源的完整 ID（或唯一的模组内 ID）。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">The base numeric value formatted alongside the resource icon.</para>
        ///     <para xml:lang="zh-CN">与资源图标一并格式化的基础数值。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="resourceId" /> is empty or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="resourceId" /> 为空或仅包含空白字符。</para>
        /// </exception>
        public SecondaryResourceVar(string name, string resourceId, decimal baseValue)
            : base(name, baseValue)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);
            ResourceId = resourceId.Trim();
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the trimmed secondary-resource ID associated with this variable.</para>
        ///     <para xml:lang="zh-CN">获取与此变量关联且已去除首尾空白的次级资源 ID。</para>
        /// </summary>
        public string ResourceId { get; }
    }

    /// <summary>
    ///     <para xml:lang="en">Creates secondary-resource localization variables.</para>
    ///     <para xml:lang="zh-CN">创建次级资源本地化变量。</para>
    /// </summary>
    public static class SecondaryResourceVars
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a secondary-resource dynamic variable from a full resource ID.</para>
        ///     <para xml:lang="zh-CN">使用完整资源 ID 创建次级资源动态变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">The dynamic variable name referenced by localization templates.</para>
        ///     <para xml:lang="zh-CN">本地化模板引用的动态变量名称。</para>
        /// </param>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered secondary-resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册次级资源的完整 ID。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">The base numeric value formatted alongside the resource icon.</para>
        ///     <para xml:lang="zh-CN">与资源图标一并格式化的基础数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SecondaryResourceVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新的 <see cref="SecondaryResourceVar" /> 实例。</para>
        /// </returns>
        public static SecondaryResourceVar For(string name, string resourceId, decimal baseValue)
        {
            return new(name, resourceId, baseValue);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a secondary-resource dynamic variable from a mod ID and mod-local resource ID.</para>
        ///     <para xml:lang="zh-CN">使用模组 ID 和模组内资源 ID 创建次级资源动态变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">The dynamic variable name referenced by localization templates.</para>
        ///     <para xml:lang="zh-CN">本地化模板引用的动态变量名称。</para>
        /// </param>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组 ID。</para>
        /// </param>
        /// <param name="localId">
        ///     <para xml:lang="en">The mod-local resource ID.</para>
        ///     <para xml:lang="zh-CN">模组内资源 ID。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">The base numeric value formatted alongside the resource icon.</para>
        ///     <para xml:lang="zh-CN">与资源图标一并格式化的基础数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SecondaryResourceVar" /> bound to the resolved full resource ID.</para>
        ///     <para xml:lang="zh-CN">绑定到解析后完整资源 ID 的新 <see cref="SecondaryResourceVar" /> 实例。</para>
        /// </returns>
        public static SecondaryResourceVar ForLocal(
            string name,
            string modId,
            string localId,
            decimal baseValue)
        {
            return new(name, ModSecondaryResourceRegistry.GetResourceId(modId, localId), baseValue);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides the fixed secondary-resource selector to SmartFormat.</para>
    ///     <para xml:lang="zh-CN">向 SmartFormat 提供固定的次级资源选择器。</para>
    /// </summary>
    public sealed class SecondaryResourceLocStringSource : ISource
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         The selector used by localization JSON, for example
        ///         <c>{secondaryResource:secondaryResourceIcons(charge,1)}</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         本地化 JSON 使用的选择器，例如
        ///         <c>{secondaryResource:secondaryResourceIcons(charge,1)}</c>。
        ///     </para>
        /// </summary>
        public const string SelectorName = "secondaryResource";

        /// <inheritdoc />
        public bool TryEvaluateSelector(ISelectorInfo selectorInfo)
        {
            ArgumentNullException.ThrowIfNull(selectorInfo);

            if (selectorInfo.SelectorIndex != 0
                || !StringComparer.Ordinal.Equals(selectorInfo.SelectorText, SelectorName))
                return false;

            selectorInfo.Result = SecondaryResourceLocStringMarker.Instance;
            return true;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Formats secondary-resource rich-text icons for SmartFormat.</para>
    ///     <para xml:lang="zh-CN">为 SmartFormat 格式化次级资源富文本图标。</para>
    /// </summary>
    public sealed class SecondaryResourceIconsFormatter : IFormatter
    {
        /// <inheritdoc />
        public string Name
        {
            get => "secondaryResourceIcons";
            set => throw new NotImplementedException();
        }

        /// <inheritdoc />
        public bool CanAutoDetect { get; set; }

        /// <inheritdoc />
        public bool TryEvaluateFormat(IFormattingInfo formattingInfo)
        {
            if (!TryResolve(formattingInfo, out var resourceId, out var amount, out var dynamicVar))
                return false;

            if (!SecondaryResourceText.TryGetIconTag(resourceId, out var iconTag))
                throw new LocException($"Unknown secondary resource icon id='{resourceId}'");

            var text = amount is > 0 and < 4
                ? string.Concat(Enumerable.Repeat(iconTag, amount))
                : dynamicVar == null
                    ? $"{amount}{iconTag}"
                    : dynamicVar.ToHighlightedString(false) + iconTag;

            formattingInfo.Write(text);
            return true;
        }

        private static bool TryResolve(
            IFormattingInfo formattingInfo,
            out string resourceId,
            out int amount,
            out DynamicVar? dynamicVar)
        {
            resourceId = string.Empty;
            amount = 0;
            dynamicVar = null;

            var options = formattingInfo.FormatterOptions?.Trim() ?? string.Empty;
            switch (formattingInfo.CurrentValue)
            {
                case SecondaryResourceLocStringMarker:
                    return TryResolveMarkerOptions(formattingInfo.FormatterOptions, out resourceId, out amount);
                case SecondaryResourceVar secondaryResourceVar:
                    resourceId = secondaryResourceVar.ResourceId;
                    amount = SecondaryResourceAmountMath.RoundAndClamp(
                        secondaryResourceVar.PreviewValue,
                        int.MinValue,
                        int.MaxValue);
                    dynamicVar = secondaryResourceVar;
                    return true;
                case DynamicVar value:
                    if (string.IsNullOrWhiteSpace(options))
                        return false;

                    resourceId = options;
                    amount = SecondaryResourceAmountMath.RoundAndClamp(
                        value.PreviewValue,
                        int.MinValue,
                        int.MaxValue);
                    dynamicVar = value;
                    return true;
                case SecondaryResourceDefinition definition:
                    resourceId = definition.Id;
                    amount = TryParseAmount(options, out var definitionAmount) ? definitionAmount : 1;
                    return true;
                case string value:
                    resourceId = value;
                    amount = TryParseAmount(options, out var stringAmount) ? stringAmount : 1;
                    return true;
                case decimal value:
                    if (string.IsNullOrWhiteSpace(options))
                        return false;

                    resourceId = options;
                    amount = SecondaryResourceAmountMath.TruncateAndClamp(value, int.MinValue, int.MaxValue);
                    return true;
                case int value:
                    if (string.IsNullOrWhiteSpace(options))
                        return false;

                    resourceId = options;
                    amount = value;
                    return true;
                case SecondaryResourcePaymentLine line:
                    resourceId = line.ResourceId;
                    amount = line.CostsX ? line.Value : line.Cost;
                    return true;
                default:
                    throw new LocException(
                        $"Unknown value='{formattingInfo.CurrentValue}' type={formattingInfo.CurrentValue?.GetType()}");
            }
        }

        private static bool TryParseAmount(string value, out int amount)
        {
            if (int.TryParse(value, out amount))
            {
                amount = Math.Max(0, amount);
                return true;
            }

            amount = 0;
            return false;
        }

        private static bool TryResolveMarkerOptions(string? options, out string resourceId, out int amount)
        {
            resourceId = string.Empty;
            amount = 1;

            var parts = (options ?? string.Empty)
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length is < 1 or > 2)
                return false;

            resourceId = parts[0];
            return parts.Length != 2 || TryParseAmount(parts[1], out amount);
        }
    }

    internal sealed class SecondaryResourceLocStringMarker
    {
        public static readonly SecondaryResourceLocStringMarker Instance = new();

        private SecondaryResourceLocStringMarker()
        {
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides localized text and rich-text icons for secondary resources.</para>
    ///     <para xml:lang="zh-CN">提供次级资源的本地化文本和富文本图标。</para>
    /// </summary>
    public static class SecondaryResourceText
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the BBCode rich-text icon tag for a registered resource.</para>
        ///     <para xml:lang="zh-CN">获取已注册资源的 BBCode 富文本图标标签。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID, or an unambiguous mod-local resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID，或无歧义的模组内资源 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <c>[img]...[/img]</c> tag pointing to the resource's small (or fallback large) icon.</para>
        ///     <para xml:lang="zh-CN">指向该资源小图标（未配置时回退至大图标）的 <c>[img]...[/img]</c> 标签。</para>
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en">No unique registered resource matches <paramref name="resourceId" />, or the resource has no configured icon path.</para>
        ///     <para xml:lang="zh-CN">找不到与 <paramref name="resourceId" /> 唯一匹配的已注册资源，或该资源未配置图标路径。</para>
        /// </exception>
        public static string GetIconTag(string resourceId)
        {
            return TryGetIconTag(resourceId, out var iconTag)
                ? iconTag
                : throw new KeyNotFoundException($"Secondary resource is not registered or has no icon: {resourceId}");
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to get the BBCode rich-text icon tag for a registered resource.</para>
        ///     <para xml:lang="zh-CN">尝试获取已注册资源的 BBCode 富文本图标标签。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID, or an unambiguous mod-local resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID，或无歧义的模组内资源 ID。</para>
        /// </param>
        /// <param name="iconTag">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the <c>[img]...[/img]</c> tag; otherwise,
        ///         <see cref="string.Empty" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时接收 <c>[img]...[/img]</c> 标签；否则为 <see cref="string.Empty" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a unique registered resource with a configured icon path was found;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果找到配置了图标路径的唯一已注册资源，则返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetIconTag(string resourceId, out string iconTag)
        {
            iconTag = string.Empty;
            if (!TryResolveDefinition(resourceId, out var definition))
                return false;

            var path = definition.SmallIconPath ?? definition.LargeIconPath;
            if (string.IsNullOrWhiteSpace(path))
                return false;

            iconTag = $"[img]{path.Trim()}[/img]";
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the resource title when its effective localization key exists.</para>
        ///     <para xml:lang="zh-CN">实际本地化键存在时获取资源标题。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition whose localized title is requested.</para>
        ///     <para xml:lang="zh-CN">要获取本地化标题的次级资源定义。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="LocString" />, or <see langword="null" /> if the localization entry does not exist.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="LocString" />；如果对应的本地化条目不存在，则返回 <see langword="null" />。</para>
        /// </returns>
        public static LocString? GetTitle(SecondaryResourceDefinition definition)
        {
            ArgumentNullException.ThrowIfNull(definition);
            return TryGetLocString(definition.EffectiveLocTable, definition.EffectiveTitleKey);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the resource title populated with <c>Amount</c>, <c>HasMaxAmount</c>, and optional
        ///         <c>MaxAmount</c> variables.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取填充了 <c>Amount</c>、<c>HasMaxAmount</c> 及可选 <c>MaxAmount</c> 变量的资源标题。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition whose localized title is requested.</para>
        ///     <para xml:lang="zh-CN">要获取本地化标题的次级资源定义。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The current resource amount bound to the <c>Amount</c> variable.</para>
        ///     <para xml:lang="zh-CN">绑定到 <c>Amount</c> 变量的当前资源数量。</para>
        /// </param>
        /// <param name="maxAmount">
        ///     <para xml:lang="en">The optional maximum resource amount bound to <c>MaxAmount</c>, or <see langword="null" /> when uncapped.</para>
        ///     <para xml:lang="zh-CN">绑定到 <c>MaxAmount</c> 变量的可选最大资源数量；无上限时为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The populated <see cref="LocString" />, or <see langword="null" /> if the localization entry does not exist.</para>
        ///     <para xml:lang="zh-CN">填充变量后的 <see cref="LocString" />；如果对应的本地化条目不存在，则返回 <see langword="null" />。</para>
        /// </returns>
        public static LocString? GetTitle(
            SecondaryResourceDefinition definition,
            int amount,
            int? maxAmount = null)
        {
            var title = GetTitle(definition);
            AddAmountVariables(title, amount, maxAmount);
            return title;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets formatted title text, falling back to the effective localization key.</para>
        ///     <para xml:lang="zh-CN">获取格式化标题文本；没有文本时回退到实际本地化键。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition whose title text is requested.</para>
        ///     <para xml:lang="zh-CN">要获取标题文本的次级资源定义。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The formatted title string, or <see cref="SecondaryResourceDefinition.EffectiveTitleKey" /> if no localization entry exists.</para>
        ///     <para xml:lang="zh-CN">格式化后的标题文本；若不存在对应本地化条目，则返回 <see cref="SecondaryResourceDefinition.EffectiveTitleKey" />。</para>
        /// </returns>
        public static string GetTitleText(SecondaryResourceDefinition definition)
        {
            ArgumentNullException.ThrowIfNull(definition);
            return GetTitle(definition)?.GetFormattedText() ?? definition.EffectiveTitleKey;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the resource description when its effective localization key exists.</para>
        ///     <para xml:lang="zh-CN">实际本地化键存在时获取资源说明。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition whose localized description is requested.</para>
        ///     <para xml:lang="zh-CN">要获取本地化说明的次级资源定义。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="LocString" />, or <see langword="null" /> if the localization entry does not exist.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="LocString" />；如果对应的本地化条目不存在，则返回 <see langword="null" />。</para>
        /// </returns>
        public static LocString? GetDescription(SecondaryResourceDefinition definition)
        {
            ArgumentNullException.ThrowIfNull(definition);
            return TryGetLocString(definition.EffectiveLocTable, definition.EffectiveDescriptionKey);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the resource description populated with <c>Amount</c>, <c>HasMaxAmount</c>, and optional
        ///         <c>MaxAmount</c> variables.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取填充了 <c>Amount</c>、<c>HasMaxAmount</c> 及可选 <c>MaxAmount</c> 变量的资源说明。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition whose localized description is requested.</para>
        ///     <para xml:lang="zh-CN">要获取本地化说明的次级资源定义。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The current resource amount bound to the <c>Amount</c> variable.</para>
        ///     <para xml:lang="zh-CN">绑定到 <c>Amount</c> 变量的当前资源数量。</para>
        /// </param>
        /// <param name="maxAmount">
        ///     <para xml:lang="en">The optional maximum resource amount bound to <c>MaxAmount</c>, or <see langword="null" /> when uncapped.</para>
        ///     <para xml:lang="zh-CN">绑定到 <c>MaxAmount</c> 变量的可选最大资源数量；无上限时为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The populated <see cref="LocString" />, or <see langword="null" /> if the localization entry does not exist.</para>
        ///     <para xml:lang="zh-CN">填充变量后的 <see cref="LocString" />；如果对应的本地化条目不存在，则返回 <see langword="null" />。</para>
        /// </returns>
        public static LocString? GetDescription(
            SecondaryResourceDefinition definition,
            int amount,
            int? maxAmount = null)
        {
            var description = GetDescription(definition);
            AddAmountVariables(description, amount, maxAmount);
            return description;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets formatted description text, falling back to the effective localization key.</para>
        ///     <para xml:lang="zh-CN">获取格式化说明文本；没有文本时回退到实际本地化键。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition whose description text is requested.</para>
        ///     <para xml:lang="zh-CN">要获取说明文本的次级资源定义。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The formatted description string, or <see cref="SecondaryResourceDefinition.EffectiveDescriptionKey" /> if no localization entry exists.</para>
        ///     <para xml:lang="zh-CN">格式化后的说明文本；若不存在对应本地化条目，则返回 <see cref="SecondaryResourceDefinition.EffectiveDescriptionKey" />。</para>
        /// </returns>
        public static string GetDescriptionText(SecondaryResourceDefinition definition)
        {
            ArgumentNullException.ThrowIfNull(definition);
            return GetDescription(definition)?.GetFormattedText() ?? definition.EffectiveDescriptionKey;
        }

        private static bool TryResolveDefinition(string resourceId, out SecondaryResourceDefinition definition)
        {
            definition = null!;
            if (string.IsNullOrWhiteSpace(resourceId))
                return false;

            var id = resourceId.Trim();
            if (ModSecondaryResourceRegistry.TryGet(id, out definition))
                return true;

            var matches = ModSecondaryResourceRegistry.GetDefinitionsSnapshot()
                .Where(candidate => string.Equals(candidate.LocalId, id, StringComparison.OrdinalIgnoreCase))
                .Take(2)
                .ToArray();
            if (matches.Length != 1)
                return false;

            definition = matches[0];
            return true;
        }

        private static LocString? TryGetLocString(string table, string key)
        {
            try
            {
                var locString = LocManager.Instance.GetTable(table).GetLocString(key);
                return StandardLocStringTokens.AddStandardIconTokens(locString);
            }
            catch
            {
                return null;
            }
        }

        private static void AddAmountVariables(LocString? locString, int amount, int? maxAmount)
        {
            if (locString == null)
                return;

            locString.Add("Amount", amount);
            locString.Add("HasMaxAmount", maxAmount.HasValue);
            if (maxAmount.HasValue)
                locString.Add("MaxAmount", maxAmount.Value);
        }
    }

    internal static class SecondaryResourceLocalizationBootstrap
    {
        private static bool _initialized;

        public static void Initialize()
        {
            if (_initialized)
                return;

            _initialized = true;
            var registry = ModSmartFormatExtensionRegistry.For(Const.ModId);
            registry.RegisterSource<SecondaryResourceLocStringSource>();
            registry.Register<SecondaryResourceIconsFormatter>();
        }
    }
}
