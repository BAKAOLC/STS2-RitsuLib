namespace STS2RitsuLib.RuntimeInput
{
    /// <summary>
    ///     <para xml:lang="en">Configures runtime hotkey routing and presentation for one registration.</para>
    ///     <para xml:lang="zh-CN">配置单个运行时热键注册的路由与显示方式。</para>
    /// </summary>
    public sealed class RuntimeHotkeyOptions
    {
        /// <summary>
        ///     <para xml:lang="en">Optional stable identifier used to look up this registration by ID.</para>
        ///     <para xml:lang="zh-CN">用于按 ID 查找此注册的可选稳定标识符。</para>
        /// </summary>
        public string? Id { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Optional display name shown in UI overlays and help text.</para>
        ///     <para xml:lang="zh-CN">在界面与帮助文本中显示的可选名称。</para>
        /// </summary>
        public RuntimeHotkeyText? DisplayName { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Optional description explaining what the hotkey triggers.</para>
        ///     <para xml:lang="zh-CN">说明此热键触发行为的可选描述。</para>
        /// </summary>
        public RuntimeHotkeyText? Description { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Optional semantic purpose tag used for grouping or formatting.</para>
        ///     <para xml:lang="zh-CN">用于分组或格式化的可选语义用途标签。</para>
        /// </summary>
        public string? Purpose { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Optional UI category label used to group related hotkeys.</para>
        ///     <para xml:lang="zh-CN">用于在界面中归类相关热键的可选类别标签。</para>
        /// </summary>
        public RuntimeHotkeyText? Category { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether <c>action:&lt;name&gt;</c> bindings are exposed as optional Steam Input digital actions when
        ///         the game runs through Steam; defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         游戏通过 Steam 运行时，是否将 <c>action:&lt;name&gt;</c> 绑定公开为可选的 Steam Input 数字动作；默认为
        ///         <see langword="false" />。
        ///     </para>
        /// </summary>
        public bool ExposeToSteamInput { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether the viewport input event is marked as handled after the callback runs; defaults to
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         回调执行后是否将视口输入事件标记为已处理；默认为 <see langword="false" />。
        ///     </para>
        /// </summary>
        public bool MarkInputHandled { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether the hotkey is suppressed while a text input control is being edited; defaults to
        ///         <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         文本输入控件处于编辑状态时是否抑制此热键；默认为 <see langword="true" />。
        ///     </para>
        /// </summary>
        public bool SuppressWhenTextInputFocused { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether the hotkey is suppressed while the developer console is visible; defaults to
        ///         <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         开发者控制台可见时是否抑制此热键；默认为 <see langword="true" />。
        ///     </para>
        /// </summary>
        public bool SuppressWhenDevConsoleVisible { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">Optional debug label included in registration log entries.</para>
        ///     <para xml:lang="zh-CN">写入注册日志的可选调试名称。</para>
        /// </summary>
        public string? DebugName { get; init; }
    }
}
