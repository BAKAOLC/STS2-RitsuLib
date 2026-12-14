using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2RitsuLib.CardPiles.Nodes;
using STS2RitsuLib.Screens;
using STS2RitsuLib.Ui.Controls;

namespace STS2RitsuLib.CardPiles
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides the pile, player, and UI state passed to <see cref="ModCardPileSpec.OnOpen" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供传给 <see cref="ModCardPileSpec.OnOpen" /> 的牌堆、玩家与界面状态。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         The UI invokes the callback only for a non-empty pile. A callback can call
    ///         <see cref="ShowDefaultPileScreen()" />, open a custom capstone screen with
    ///         <see cref="OpenCapstoneScreen(ICapstoneScreen)" />, or leave the click unhandled.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         界面仅会为非空牌堆调用回调。回调可以调用 <see cref="ShowDefaultPileScreen()" />，通过
    ///         <see cref="OpenCapstoneScreen(ICapstoneScreen)" /> 打开自定义顶层界面，也可以不处理此次点击。
    ///     </para>
    /// </remarks>
    public sealed class ModCardPileOpenContext
    {
        internal ModCardPileOpenContext(
            ModCardPileDefinition definition,
            ModCardPile pile,
            Player player,
            NModCardPileButton? button)
        {
            Definition = definition;
            Pile = pile;
            Player = player;
            Button = button;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the registered definition of the opened pile.</para>
        ///     <para xml:lang="zh-CN">获取所打开牌堆的注册定义。</para>
        /// </summary>
        public ModCardPileDefinition Definition { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the current pile instance resolved for <see cref="Player" />.</para>
        ///     <para xml:lang="zh-CN">获取为 <see cref="Player" /> 解析出的当前牌堆实例。</para>
        /// </summary>
        public ModCardPile Pile { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the local player associated with the open request.</para>
        ///     <para xml:lang="zh-CN">获取与此次打开请求关联的本地玩家。</para>
        /// </summary>
        public Player Player { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the button that initiated the request, or <see langword="null" /> for programmatic
        ///         requests.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取发起此次请求的按钮；以编程方式发起请求时为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public NModCardPileButton? Button { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Opens the current pile in the vanilla <see cref="NCardPileScreen" /> and binds any
        ///         registered hotkeys to close it on key release.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用原版 <see cref="NCardPileScreen" /> 打开当前牌堆，并在存在已注册快捷键时将其绑定为
        ///         松开按键关闭界面。
        ///     </para>
        /// </summary>
        public void ShowDefaultPileScreen()
        {
            ShowDefaultPileScreen(Definition, Pile);
        }

        internal static void OpenPile(ModCardPileDefinition definition, ModCardPile pile, Player player,
            NModCardPileButton? button)
        {
            var capstone = NCapstoneContainer.Instance;
            if (capstone?.CurrentCapstoneScreen is NCardPileScreen screen && screen.Pile == pile)
            {
                capstone.Close();
                return;
            }

            switch (pile.IsEmpty)
            {
                case true when CombatManager.Instance.IsInProgress:
                    capstone?.Close();
                    var thought = NThoughtBubbleVfx.Create(definition.EmptyPileMessage.GetFormattedText(),
                        player.Creature, 2.0);
                    NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(thought);
                    return;
                case false when definition.OnOpen is { } onOpen:
                    onOpen(new(definition, pile, player, button));
                    return;
                default:
                    ShowDefaultPileScreen(definition, pile);
                    return;
            }
        }

        private static void ShowDefaultPileScreen(ModCardPileDefinition definition, ModCardPile pile)
        {
            var screen = NCardPileScreen.ShowScreen(pile, []);
            var actions = definition.Hotkeys ?? [];
            var manager = NHotkeyManager.Instance;
            if (manager == null || actions.Length == 0)
                return;

            foreach (var action in actions)
                Sts2HotkeyBindings.PushReleased(manager, action, screen, Close);
            screen.TreeExiting += Unregister;
            return;

            void Close()
            {
                if (GodotObject.IsInstanceValid(screen) && screen.IsInsideTree()
                                                        && ActiveScreenContext.Instance.IsCurrent(screen))
                    NCapstoneContainer.Instance?.Close();
            }

            void Unregister()
            {
                if (!GodotObject.IsInstanceValid(manager))
                    return;
                foreach (var action in actions)
                    Sts2HotkeyBindings.RemoveReleased(manager, action, screen, Close);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Opens <paramref name="screen" /> through <see cref="ModScreenService.Open" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="ModScreenService.Open" /> 打开 <paramref name="screen" />。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Replaces any other currently open capstone screen. Does nothing if
        ///         <paramref name="screen" /> is already open or the capstone container is unavailable.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若当前已打开其他顶层界面，则会将其替换；如果 <paramref name="screen" /> 已是当前界面
        ///         或顶层界面容器不可用，则不执行任何操作。
        ///     </para>
        /// </remarks>
        /// <param name="screen">
        ///     <para xml:lang="en">The custom capstone screen to open.</para>
        ///     <para xml:lang="zh-CN">要打开的自定义顶层界面。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="screen" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="screen" /> 为 <see langword="null" />。</para>
        /// </exception>
        public void OpenCapstoneScreen(ICapstoneScreen screen)
        {
            ModScreenService.Open(screen);
        }
    }
}
