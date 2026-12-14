using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Ui.Shell;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">A Godot button that accepts Slay the Spire 2's select and version-appropriate confirm actions.</para>
    ///     <para xml:lang="zh-CN">同时响应《杀戮尖塔 2》选择动作与当前游戏版本确认动作的 Godot 按钮。</para>
    /// </summary>
    public partial class ModSettingsGamepadCompatibleButton : Button
    {
        /// <summary>
        ///     <para xml:lang="en">Initializes a button without clipping content outside its bounds.</para>
        ///     <para xml:lang="zh-CN">初始化一个不会裁剪边界外内容的按钮。</para>
        /// </summary>
        public ModSettingsGamepadCompatibleButton()
        {
            ClipContents = false;
        }

        /// <inheritdoc />
        public override Control _MakeCustomTooltip(string forText)
        {
            return RitsuShellTooltipCard.Create(forText);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Handles non-mouse, non-repeated select and confirm inputs while enabled by updating toggle state when
        ///         applicable, emitting <see cref="BaseButton.SignalName.Pressed" />, and accepting the event.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按钮启用时处理非鼠标、非重复的选择或确认输入：按需更新切换状态，发出
        ///         <see cref="BaseButton.SignalName.Pressed" /> 信号并消费该事件。
        ///     </para>
        /// </summary>
        /// <param name="event">
        ///     <para xml:lang="en">The GUI input event to process.</para>
        ///     <para xml:lang="zh-CN">要处理的 GUI 输入事件。</para>
        /// </param>
        public override void _GuiInput(InputEvent @event)
        {
            if (!Disabled && @event is not InputEventMouse && !@event.IsEcho() &&
                (@event.IsActionPressed(MegaInput.select) ||
                 @event.IsActionPressed(Sts2InputCompat.ConfirmAction)))
            {
                if (ToggleMode)
                {
                    if (ButtonGroup != null)
                    {
                        if (!ButtonPressed)
                            ButtonPressed = true;
                        else if (ButtonGroup.AllowUnpress)
                            ButtonPressed = false;
                    }
                    else
                    {
                        ButtonPressed = !ButtonPressed;
                    }
                }

                EmitSignal(BaseButton.SignalName.Pressed);
                AcceptEvent();
                return;
            }

            base._GuiInput(@event);
        }
    }
}
