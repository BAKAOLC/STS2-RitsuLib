using Godot;

namespace STS2RitsuLib.Compat
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Exposes version-safe input action names and controller navigation queries across supported STS2 versions.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在受支持的 STS2 版本之间提供跨版本兼容的输入动作名与手柄导航状态查询。
    ///     </para>
    /// </summary>
    public static class Sts2InputCompat
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the confirm input action name for the running STS2 version.</para>
        ///     <para xml:lang="zh-CN">获取当前运行 STS2 版本对应的确认输入动作名称。</para>
        /// </summary>
        public static StringName ConfirmAction => RitsuLibFramework.Host.ConfirmAction;

        /// <summary>
        ///     <para xml:lang="en">Gets the cancel-card-play input action name for the running STS2 version.</para>
        ///     <para xml:lang="zh-CN">获取当前运行 STS2 版本对应的取消出牌输入动作名称。</para>
        /// </summary>
        public static StringName CancelCardPlayAction => RitsuLibFramework.Host.CancelCardPlayAction;

        /// <summary>
        ///     <para xml:lang="en">Gets whether directional navigation (controller or keyboard focus) is active.</para>
        ///     <para xml:lang="zh-CN">获取当前是否处于方向导航（手柄或键盘焦点）模式。</para>
        /// </summary>
        public static bool IsUsingDirectionalNavigation => RitsuLibFramework.Host.IsUsingDirectionalNavigation;

        /// <summary>
        ///     <para xml:lang="en">Gets whether the active input device is a game controller.</para>
        ///     <para xml:lang="zh-CN">获取当前活动输入设备是否为游戏手柄。</para>
        /// </summary>
        public static bool IsUsingController => RitsuLibFramework.Host.IsUsingController;
    }
}
