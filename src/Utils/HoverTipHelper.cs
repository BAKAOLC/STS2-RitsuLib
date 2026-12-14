using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace STS2RitsuLib
{
    /// <summary>
    ///     <para xml:lang="en">Provides helpers for appending hover tips to active game UI controls.</para>
    ///     <para xml:lang="zh-CN">提供用于向活动游戏界面控件追加悬停提示的辅助方法。</para>
    /// </summary>
    public static class HoverTipHelper
    {
        private const float HoverTipSpacing = 5f;
        private const float HoverTipWidth = 360f;

        /// <summary>
        ///     <para xml:lang="en">Appends a text hover tip to <paramref name="owner" />'s active hover-tip set.</para>
        ///     <para xml:lang="zh-CN">向 <paramref name="owner" /> 的活动悬停提示集合追加文本悬停提示。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">UI control owning the active hover-tip set.</para>
        ///     <para xml:lang="zh-CN">持有活动悬停提示集合的界面控件。</para>
        /// </param>
        /// <param name="title">
        ///     <para xml:lang="en">Header text for the appended hover tip; when empty or <see langword="null" />, the title label is hidden.</para>
        ///     <para xml:lang="zh-CN">追加悬停提示的标题文本；为空或 <see langword="null" /> 时隐藏标题标签。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Rich-text body content of the appended hover tip.</para>
        ///     <para xml:lang="zh-CN">追加悬停提示的富文本正文内容。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when the text hover tip was appended; <see langword="false" /> when no
        ///         hover-tip set is bound to <paramref name="owner" /> or the set has no text-tip container.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功追加文本悬停提示时返回 <see langword="true" />；<paramref name="owner" /> 未绑定悬停提示集合或集合缺少文本提示容器时返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool AddTipToOwner(Control owner, string title, string description)
        {
            return NHoverTipSet._activeHoverTips.TryGetValue(owner, out var hoverTipSet) &&
                   AddTipToSet(hoverTipSet, owner, title, description);
        }

        /// <summary>
        ///     <para xml:lang="en">Appends card-preview hover tips for <paramref name="cards" /> to <paramref name="owner" />.</para>
        ///     <para xml:lang="zh-CN">向 <paramref name="owner" /> 追加 <paramref name="cards" /> 的卡牌预览悬停提示。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">UI control owning the active hover-tip set.</para>
        ///     <para xml:lang="zh-CN">持有活动悬停提示集合的界面控件。</para>
        /// </param>
        /// <param name="cards">
        ///     <para xml:lang="en">Cards to preview; duplicate entries sharing the same card ID and upgrade level are skipped.</para>
        ///     <para xml:lang="zh-CN">要预览的卡牌集合；具有相同卡牌 ID 与升级等级的重复项会被跳过。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when at least one card-preview hover tip was appended;
        ///         <see langword="false" /> when no hover-tip set is bound, the set has no card container, or no tip was
        ///         added.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         至少追加了一个卡牌预览悬停提示时返回 <see langword="true" />；未绑定悬停提示集合、集合缺少卡牌容器或未追加任何提示时返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool AddCardTipsToOwner(Control owner, IEnumerable<CardModel> cards)
        {
            return NHoverTipSet._activeHoverTips.TryGetValue(owner, out var hoverTipSet) &&
                   AddCardTipsToSet(hoverTipSet, owner, cards);
        }

        private static bool AddTipToSet(NHoverTipSet hoverTipSet, Control owner, string title, string description)
        {
            var container = hoverTipSet._textHoverTipContainer;
            if (container == null) return false;

            var tipScene = PreloadManager.Cache.GetScene("res://scenes/ui/hover_tip.tscn");
            var tipControl = tipScene.Instantiate<Control>();

            container.AddChildSafely(tipControl);

            var titleLabel = tipControl.GetNode<MegaLabel>("%Title");
            if (string.IsNullOrEmpty(title))
                titleLabel.Visible = false;
            else
                titleLabel.SetTextAutoSize(title);

            tipControl.GetNode<MegaRichTextLabel>("%Description").Text = description;
            tipControl.GetNode<TextureRect>("%Icon").Texture = null;
            tipControl.ResetSize();

            if (NGame.Instance == null) return true;

            var viewportHeight = NGame.Instance.GetViewportRect().Size.Y;
            if (container.Size.Y + tipControl.Size.Y + HoverTipSpacing < viewportHeight - 50f)
                container.Size = new(HoverTipWidth, container.Size.Y + tipControl.Size.Y + HoverTipSpacing);
            else
                container.Alignment = FlowContainer.AlignmentMode.Center;

            hoverTipSet.SetAlignment(owner, HoverTipAlignment.None);

            return true;
        }

        private static bool AddCardTipsToSet(NHoverTipSet hoverTipSet, Control owner, IEnumerable<CardModel> cards)
        {
            var cardContainer = hoverTipSet._cardHoverTipContainer;
            if (cardContainer == null) return false;

            var seen = new HashSet<string>();
            var added = false;
            foreach (var card in cards)
            {
                var key = card.CurrentUpgradeLevel <= 0
                    ? card.Id.ToString()
                    : card.MaxUpgradeLevel > 1
                        ? $"{card.Id}+{card.CurrentUpgradeLevel}"
                        : $"{card.Id}+";
                if (!seen.Add(key)) continue;

                cardContainer.Add(new(card));
                added = true;
            }

            if (!added) return false;

            hoverTipSet.SetAlignment(owner, HoverTipAlignment.None);
            return true;
        }
    }
}
