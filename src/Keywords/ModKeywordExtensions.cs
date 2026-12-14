using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Keywords
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides helpers for applying runtime keywords and creating their hover tips. Operations on
    ///         <see cref="CardModel" /> use deterministic <see cref="CardKeyword" /> values directly in the native
    ///         <see cref="CardModel.Keywords" /> set, so native add, remove, clone, and canonical-seeding paths carry mod
    ///         keywords without parallel state.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供应用运行时关键词和创建对应悬停提示的辅助方法。对 <see cref="CardModel" /> 的操作会使用确定性的
    ///         <see cref="CardKeyword" /> 值直接读写原版 <see cref="CardModel.Keywords" /> 集合，因此原版的添加、移除、
    ///         克隆和初始关键词填充流程均可携带模组关键词，无需并行状态。
    ///     </para>
    /// </summary>
    public static class ModKeywordExtensions
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a pre-minted mod <see cref="CardKeyword" /> value to the native card keyword set. The set is
        ///         materialized through its native getter before <see cref="CardModel.AddKeyword" /> runs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将预先生成的模组 <see cref="CardKeyword" /> 值加入原版卡牌关键词集合。调用
        ///         <see cref="CardModel.AddKeyword" /> 前会先通过原版 getter 初始化该集合。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">Target card whose keyword set will be updated.</para>
        ///     <para xml:lang="zh-CN">要更新关键词集合的目标卡牌。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Deterministic mod <see cref="CardKeyword" /> value to add.</para>
        ///     <para xml:lang="zh-CN">要添加的确定性模组 <see cref="CardKeyword" /> 值。</para>
        /// </param>
        public static void AddModKeyword(this CardModel card, CardKeyword value)
        {
            ArgumentNullException.ThrowIfNull(card);
            _ = card.Keywords;
            card.AddKeyword(value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves the registered mod keyword identified by <paramref name="keywordId" /> and adds its
        ///         deterministic value to the native card keyword set.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析 <paramref name="keywordId" /> 标识的已注册模组关键词，并将其确定性枚举值加入原版卡牌
        ///         关键词集合。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">Target card whose keyword set will be updated.</para>
        ///     <para xml:lang="zh-CN">要更新关键词集合的目标卡牌。</para>
        /// </param>
        /// <param name="keywordId">
        ///     <para xml:lang="en">Registered mod keyword ID to resolve and add.</para>
        ///     <para xml:lang="zh-CN">要解析并添加的已注册模组关键词 ID。</para>
        /// </param>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en">No mod keyword with the specified ID is registered.</para>
        ///     <para xml:lang="zh-CN">未注册具有指定 ID 的模组关键词。</para>
        /// </exception>
        public static void AddModKeyword(this CardModel card, string keywordId)
        {
            ArgumentNullException.ThrowIfNull(card);
            card.AddModKeyword(ModKeywordRegistry.Get(keywordId).CardKeywordValue);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes <paramref name="value" /> from the native card keyword set.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从原版卡牌关键词集合中移除 <paramref name="value" />。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">Target card whose keyword set will be updated.</para>
        ///     <para xml:lang="zh-CN">要更新关键词集合的目标卡牌。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Mod <see cref="CardKeyword" /> value to remove.</para>
        ///     <para xml:lang="zh-CN">要移除的模组 <see cref="CardKeyword" /> 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the keyword was present on <paramref name="card" /> and removed; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="card" /> 包含该关键词并已成功移除则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool RemoveModKeyword(this CardModel card, CardKeyword value)
        {
            ArgumentNullException.ThrowIfNull(card);
            if (!card.Keywords.Contains(value))
                return false;

            card.RemoveKeyword(value);
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether <paramref name="card" /> currently contains <paramref name="value" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="card" /> 当前是否包含 <paramref name="value" />。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">Card to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的卡牌。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Mod <see cref="CardKeyword" /> value to check for.</para>
        ///     <para xml:lang="zh-CN">要检查的模组 <see cref="CardKeyword" /> 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="card" /> contains <paramref name="value" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="card" /> 包含 <paramref name="value" /> 则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool HasModKeyword(this CardModel card, CardKeyword value)
        {
            ArgumentNullException.ThrowIfNull(card);
            return card.Keywords.Contains(value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether <paramref name="card" /> currently contains the registered mod keyword identified
        ///         by <paramref name="keywordId" />. An unregistered ID returns <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="card" /> 当前是否包含 <paramref name="keywordId" /> 标识的已注册模组
        ///         关键词；ID 未注册时返回 <see langword="false" />。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">Card to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的卡牌。</para>
        /// </param>
        /// <param name="keywordId">
        ///     <para xml:lang="en">Mod keyword ID to resolve and check for.</para>
        ///     <para xml:lang="zh-CN">要解析并检查的模组关键词 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="keywordId" /> is registered and present on
        ///         <paramref name="card" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="keywordId" /> 已注册且存在于 <paramref name="card" /> 上则为
        ///         <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool HasModKeyword(this CardModel card, string keywordId)
        {
            ArgumentNullException.ThrowIfNull(card);
            ArgumentException.ThrowIfNullOrWhiteSpace(keywordId);

            return ModKeywordRegistry.TryGet(keywordId, out var definition) &&
                   card.Keywords.Contains(definition.CardKeywordValue);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the target's effective runtime mod keyword IDs in stable order. For a
        ///         <see cref="CardModel" />, this reverse-maps registered minted values from the native keyword set and
        ///         skips native or unregistered values.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按确定性顺序返回目标当前生效的运行时模组关键词 ID。目标为 <see cref="CardModel" /> 时，此方法
        ///         会从原版关键词集合反向映射已注册的动态值，并忽略原版值和未注册值。
        ///     </para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Object to inspect for runtime mod keywords.</para>
        ///     <para xml:lang="zh-CN">要检查运行时模组关键词的目标对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Ordinal-sorted list of registered mod keyword IDs active on <paramref name="target" />, or an empty
        ///         list if <paramref name="target" /> is not a <see cref="CardModel" /> or has none.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按序号排序的、当前在 <paramref name="target" /> 上生效的已注册模组关键词 ID 列表；若
        ///         <paramref name="target" /> 不是 <see cref="CardModel" /> 或不含任何模组关键词，则返回空列表。
        ///     </para>
        /// </returns>
        public static IReadOnlyList<string> GetModKeywordIds(this object target)
        {
            ArgumentNullException.ThrowIfNull(target);

            if (target is not CardModel card)
                return [];

            var ids = new List<string>();
            foreach (var keyword in card.Keywords)
                if (ModKeywordRegistry.TryGetByCardKeyword(keyword, out var def))
                    ids.Add(def.Id);

            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns hover tips for all effective runtime keyword IDs on <paramref name="target" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="target" /> 上所有生效运行时关键词 ID 对应的悬停提示。
        ///     </para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Object whose active runtime mod keywords will be converted to hover tips.</para>
        ///     <para xml:lang="zh-CN">要将生效运行时模组关键词转换为悬停提示的目标对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Sequence of <see cref="IHoverTip" /> instances for hover-tip-enabled mod keywords on
        ///         <paramref name="target" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="target" /> 上启用悬停提示的模组关键词对应的 <see cref="IHoverTip" /> 序列。
        ///     </para>
        /// </returns>
        public static IEnumerable<IHoverTip> GetModKeywordHoverTips(this object target)
        {
            ArgumentNullException.ThrowIfNull(target);
            return target.GetModKeywordIds().ToHoverTips();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Checks whether <paramref name="keywords" /> contains <paramref name="keywordId" />, ignoring
        ///         surrounding whitespace and case.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         检查 <paramref name="keywords" /> 序列是否包含 <paramref name="keywordId" />；比较时忽略首尾空白且不区分大小写。
        ///     </para>
        /// </summary>
        /// <param name="keywords">
        ///     <para xml:lang="en">Sequence of keyword IDs to search.</para>
        ///     <para xml:lang="zh-CN">要搜索的关键词 ID 序列。</para>
        /// </param>
        /// <param name="keywordId">
        ///     <para xml:lang="en">Keyword ID to look for.</para>
        ///     <para xml:lang="zh-CN">要查找的关键词 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a matching keyword ID is found; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若找到匹配的关键词 ID 则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ContainsModKeyword(this IEnumerable<string> keywords, string keywordId)
        {
            ArgumentNullException.ThrowIfNull(keywords);
            ArgumentException.ThrowIfNullOrWhiteSpace(keywordId);

            return keywords.Any(id =>
                string.Equals(id?.Trim(), keywordId.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Converts each distinct, non-empty keyword ID into an <see cref="IHoverTip" />. Registered mod
        ///         keywords honor <see cref="ModKeywordDefinition.IncludeInCardHoverTip" />; other resolvable values use
        ///         the native hover-tip factory.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将每个不重复的非空关键词 ID 转换为 <see cref="IHoverTip" />。已注册模组关键词会遵循
        ///         <see cref="ModKeywordDefinition.IncludeInCardHoverTip" />；其他可解析值使用原版悬停提示工厂。
        ///     </para>
        /// </summary>
        /// <param name="keywords">
        ///     <para xml:lang="en">Sequence of mod keyword IDs or native keyword names to convert.</para>
        ///     <para xml:lang="zh-CN">要转换的模组关键词 ID 或原版关键词名称序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Distinct <see cref="IHoverTip" /> instances produced for all resolvable, hover-tip-enabled entries.
        ///     </para>
        ///     <para xml:lang="zh-CN">为所有可解析且启用悬停提示的条目生成的去重 <see cref="IHoverTip" /> 集合。</para>
        /// </returns>
        public static IEnumerable<IHoverTip> ToHoverTips(this IEnumerable<string> keywords)
        {
            ArgumentNullException.ThrowIfNull(keywords);

            var tips = new List<IHoverTip>();
            foreach (var id in keywords
                         .Where(static id => !string.IsNullOrWhiteSpace(id))
                         .Select(static id => id.Trim())
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!ModKeywordRegistry.TryResolveCardKeyword(id, out var value) || value == CardKeyword.None)
                    continue;

                if (ModKeywordRegistry.TryGetByCardKeyword(value, out var def))
                {
                    if (def.IncludeInCardHoverTip)
                        tips.Add(ModKeywordRegistry.CreateHoverTip(def.Id));
                    continue;
                }

                tips.Add(HoverTipFactory.FromKeyword(value));
            }

            return tips;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the registered keyword ID's inline card BBCode.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取已注册关键词 ID 对应的内联卡牌 BBCode。
        ///     </para>
        /// </summary>
        /// <param name="keywordId">
        ///     <para xml:lang="en">Registered mod keyword ID.</para>
        ///     <para xml:lang="zh-CN">已注册的模组关键词 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Formatted BBCode string containing the gold keyword title and localized period.</para>
        ///     <para xml:lang="zh-CN">包含金色关键词标题及本地化句号的格式化 BBCode 字符串。</para>
        /// </returns>
        public static string GetModKeywordCardText(this string keywordId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(keywordId);
            return ModKeywordRegistry.GetCardText(keywordId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the registered mod <see cref="CardKeyword" /> value's inline card BBCode.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取已注册模组 <see cref="CardKeyword" /> 值对应的内联卡牌 BBCode。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">Registered mod <see cref="CardKeyword" /> value.</para>
        ///     <para xml:lang="zh-CN">已注册的模组 <see cref="CardKeyword" /> 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Formatted BBCode string containing the gold keyword title and localized period.</para>
        ///     <para xml:lang="zh-CN">包含金色关键词标题及本地化句号的格式化 BBCode 字符串。</para>
        /// </returns>
        public static string GetModKeywordCardText(this CardKeyword value)
        {
            return ModKeywordRegistry.GetCardText(value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the registered mod <see cref="CardKeyword" /> value's title as a <see cref="LocString" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取已注册模组 <see cref="CardKeyword" /> 值的标题 <see cref="LocString" />。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">Registered mod <see cref="CardKeyword" /> value.</para>
        ///     <para xml:lang="zh-CN">已注册的模组 <see cref="CardKeyword" /> 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Localized title <see cref="LocString" /> configured with standard icon tokens.</para>
        ///     <para xml:lang="zh-CN">已配置标准图标占位符的本地化标题 <see cref="LocString" />。</para>
        /// </returns>
        public static LocString GetModKeywordTitle(this CardKeyword value)
        {
            return ModKeywordRegistry.GetTitle(value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the registered mod <see cref="CardKeyword" /> value's description as a
        ///         <see cref="LocString" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取已注册模组 <see cref="CardKeyword" /> 值的描述 <see cref="LocString" />。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">Registered mod <see cref="CardKeyword" /> value.</para>
        ///     <para xml:lang="zh-CN">已注册的模组 <see cref="CardKeyword" /> 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Localized description <see cref="LocString" /> configured with standard icon tokens.
        ///     </para>
        ///     <para xml:lang="zh-CN">已配置标准图标占位符的本地化描述 <see cref="LocString" />。</para>
        /// </returns>
        public static LocString GetModKeywordDescription(this CardKeyword value)
        {
            return ModKeywordRegistry.GetDescription(value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the deterministic <see cref="CardKeyword" /> value for <paramref name="keywordId" /> for use
        ///         with native keyword APIs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="keywordId" /> 对应的确定性 <see cref="CardKeyword" /> 值，供原版关键词 API
        ///         使用。
        ///     </para>
        /// </summary>
        /// <param name="keywordId">
        ///     <para xml:lang="en">Keyword ID whose deterministic enum value will be computed.</para>
        ///     <para xml:lang="zh-CN">要计算确定性枚举值的关键词 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Deterministic <see cref="CardKeyword" /> value for <paramref name="keywordId" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="keywordId" /> 对应的确定性 <see cref="CardKeyword" /> 值。</para>
        /// </returns>
        public static CardKeyword GetModCardKeyword(this string keywordId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(keywordId);
            return ModKeywordRegistry.GetCardKeyword(keywordId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Provides a compatibility alias for <see cref="GetModCardKeyword" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         提供 <see cref="GetModCardKeyword" /> 的兼容别名。
        ///     </para>
        /// </summary>
        /// <param name="keywordId">
        ///     <para xml:lang="en">Keyword ID whose deterministic enum value will be computed.</para>
        ///     <para xml:lang="zh-CN">要计算确定性枚举值的关键词 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Deterministic <see cref="CardKeyword" /> value for <paramref name="keywordId" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="keywordId" /> 对应的确定性 <see cref="CardKeyword" /> 值。</para>
        /// </returns>
        public static CardKeyword GetModKeywordCardKeyword(this string keywordId)
        {
            return keywordId.GetModCardKeyword();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to reverse-map a minted mod <see cref="CardKeyword" /> value to its registered string ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试将动态生成的模组 <see cref="CardKeyword" /> 值反向映射为已注册的字符串 ID。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">Minted <see cref="CardKeyword" /> value to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态生成 <see cref="CardKeyword" /> 值。</para>
        /// </param>
        /// <param name="id">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the registered string ID; otherwise,
        ///         <see cref="string.Empty" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="true" /> 时接收已注册的字符串 ID；否则为 <see cref="string.Empty" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="value" /> maps to a registered mod keyword; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="value" /> 对应已注册的模组关键词则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGetModKeywordId(this CardKeyword value, out string id)
        {
            return ModKeywordRegistry.TryGetId(value, out id);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Reverse-maps a minted mod <see cref="CardKeyword" /> value to its registered string ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将动态生成的模组 <see cref="CardKeyword" /> 值反向映射为已注册的字符串 ID。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">Minted <see cref="CardKeyword" /> value to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态生成 <see cref="CardKeyword" /> 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Registered string ID associated with <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="value" /> 关联的已注册字符串 ID。</para>
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en">
        ///         The value is not a registered mod keyword.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         该值不是已注册的模组关键词。
        ///     </para>
        /// </exception>
        public static string GetModKeywordId(this CardKeyword value)
        {
            return ModKeywordRegistry.TryGetId(value, out var id)
                ? id
                : throw new KeyNotFoundException($"CardKeyword '0x{(int)value:X8}' is not a registered mod keyword.");
        }
    }
}
