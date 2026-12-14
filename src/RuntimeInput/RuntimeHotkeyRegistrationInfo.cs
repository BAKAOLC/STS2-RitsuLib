namespace STS2RitsuLib.RuntimeInput
{
    /// <summary>
    ///     <para xml:lang="en">Provides an immutable snapshot of an active runtime hotkey registration.</para>
    ///     <para xml:lang="zh-CN">提供活动运行时热键注册的不可变快照。</para>
    /// </summary>
    /// <param name="CurrentBinding">
    ///     <para xml:lang="en">First normalized binding string for this registration, or an empty string if none.</para>
    ///     <para xml:lang="zh-CN">此注册的首个规范化绑定字符串；若无绑定则为空字符串。</para>
    /// </param>
    /// <param name="IsModifierOnly">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> if <paramref name="CurrentBinding" /> consists exclusively of modifier keys;
    ///         otherwise, <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         若 <paramref name="CurrentBinding" /> 仅由修饰键组成，则为 <see langword="true" />；否则为
    ///         <see langword="false" />。
    ///     </para>
    /// </param>
    /// <param name="Id">
    ///     <para xml:lang="en">Optional stable identifier configured for this registration.</para>
    ///     <para xml:lang="zh-CN">为此注册配置的可选稳定标识符。</para>
    /// </param>
    /// <param name="DisplayName">
    ///     <para xml:lang="en">Resolved display name for UI and help text, or <see langword="null" /> if unset.</para>
    ///     <para xml:lang="zh-CN">已解析的界面与帮助文本显示名称；未设置时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Description">
    ///     <para xml:lang="en">Resolved description of the hotkey action, or <see langword="null" /> if unset.</para>
    ///     <para xml:lang="zh-CN">已解析的热键行为描述；未设置时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Purpose">
    ///     <para xml:lang="en">Optional semantic purpose tag used for grouping or formatting.</para>
    ///     <para xml:lang="zh-CN">用于分组或格式化的可选语义用途标签。</para>
    /// </param>
    /// <param name="Category">
    ///     <para xml:lang="en">Resolved UI category label, or <see langword="null" /> if unset.</para>
    ///     <para xml:lang="zh-CN">已解析的界面类别标签；未设置时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="MarkInputHandled">
    ///     <para xml:lang="en">Whether the viewport input event is marked as handled after the callback runs.</para>
    ///     <para xml:lang="zh-CN">回调执行后是否将视口输入事件标记为已处理。</para>
    /// </param>
    /// <param name="SuppressWhenTextInputFocused">
    ///     <para xml:lang="en">Whether the hotkey is suppressed while a text input control is being edited.</para>
    ///     <para xml:lang="zh-CN">文本输入控件处于编辑状态时是否抑制此热键。</para>
    /// </param>
    /// <param name="SuppressWhenDevConsoleVisible">
    ///     <para xml:lang="en">Whether the hotkey is suppressed while the developer console is visible.</para>
    ///     <para xml:lang="zh-CN">开发者控制台可见时是否抑制此热键。</para>
    /// </param>
    /// <param name="DebugName">
    ///     <para xml:lang="en">Optional debug label associated with this registration.</para>
    ///     <para xml:lang="zh-CN">与此注册关联的可选调试名称。</para>
    /// </param>
    public sealed record RuntimeHotkeyRegistrationInfo(
        string CurrentBinding,
        bool IsModifierOnly,
        string? Id,
        string? DisplayName,
        string? Description,
        string? Purpose,
        string? Category,
        bool MarkInputHandled,
        bool SuppressWhenTextInputFocused,
        bool SuppressWhenDevConsoleVisible,
        string? DebugName)
    {
        /// <summary>
        ///     <para xml:lang="en">All active normalized bindings for this hotkey in display order.</para>
        ///     <para xml:lang="zh-CN">按显示顺序排列的此热键所有有效规范化绑定。</para>
        /// </summary>
        public IReadOnlyList<string> CurrentBindings { get; init; } =
            string.IsNullOrWhiteSpace(CurrentBinding) ? [] : [CurrentBinding];

        /// <summary>
        ///     <para xml:lang="en">Modifier-only flags aligned by index with <see cref="CurrentBindings" />.</para>
        ///     <para xml:lang="zh-CN">按索引与 <see cref="CurrentBindings" /> 一一对应的“仅修饰键”标志。</para>
        /// </summary>
        public IReadOnlyList<bool> BindingModifierOnlyStates { get; init; } = [IsModifierOnly];
    }

    /// <summary>
    ///     <para xml:lang="en">Provides a detailed immutable snapshot of an active hotkey and all its bindings.</para>
    ///     <para xml:lang="zh-CN">提供活动热键及其所有绑定的详细不可变快照。</para>
    /// </summary>
    /// <param name="CurrentBindings">
    ///     <para xml:lang="en">All active normalized binding strings for this registration in display order.</para>
    ///     <para xml:lang="zh-CN">按显示顺序排列的此注册所有有效规范化绑定字符串。</para>
    /// </param>
    /// <param name="BindingModifierOnlyStates">
    ///     <para xml:lang="en">Modifier-only flags aligned by index with <paramref name="CurrentBindings" />.</para>
    ///     <para xml:lang="zh-CN">按索引与 <paramref name="CurrentBindings" /> 一一对应的“仅修饰键”标志。</para>
    /// </param>
    /// <param name="Id">
    ///     <para xml:lang="en">Optional stable identifier configured for this registration.</para>
    ///     <para xml:lang="zh-CN">为此注册配置的可选稳定标识符。</para>
    /// </param>
    /// <param name="DisplayName">
    ///     <para xml:lang="en">Resolved display name for UI and help text, or <see langword="null" /> if unset.</para>
    ///     <para xml:lang="zh-CN">已解析的界面与帮助文本显示名称；未设置时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Description">
    ///     <para xml:lang="en">Resolved description of the hotkey action, or <see langword="null" /> if unset.</para>
    ///     <para xml:lang="zh-CN">已解析的热键行为描述；未设置时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Purpose">
    ///     <para xml:lang="en">Optional semantic purpose tag used for grouping or formatting.</para>
    ///     <para xml:lang="zh-CN">用于分组或格式化的可选语义用途标签。</para>
    /// </param>
    /// <param name="Category">
    ///     <para xml:lang="en">Resolved UI category label, or <see langword="null" /> if unset.</para>
    ///     <para xml:lang="zh-CN">已解析的界面类别标签；未设置时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="MarkInputHandled">
    ///     <para xml:lang="en">Whether the viewport input event is marked as handled after the callback runs.</para>
    ///     <para xml:lang="zh-CN">回调执行后是否将视口输入事件标记为已处理。</para>
    /// </param>
    /// <param name="SuppressWhenTextInputFocused">
    ///     <para xml:lang="en">Whether the hotkey is suppressed while a text input control is being edited.</para>
    ///     <para xml:lang="zh-CN">文本输入控件处于编辑状态时是否抑制此热键。</para>
    /// </param>
    /// <param name="SuppressWhenDevConsoleVisible">
    ///     <para xml:lang="en">Whether the hotkey is suppressed while the developer console is visible.</para>
    ///     <para xml:lang="zh-CN">开发者控制台可见时是否抑制此热键。</para>
    /// </param>
    /// <param name="DebugName">
    ///     <para xml:lang="en">Optional debug label associated with this registration.</para>
    ///     <para xml:lang="zh-CN">与此注册关联的可选调试名称。</para>
    /// </param>
    public sealed record RuntimeHotkeyRegistrationDetails(
        IReadOnlyList<string> CurrentBindings,
        IReadOnlyList<bool> BindingModifierOnlyStates,
        string? Id,
        string? DisplayName,
        string? Description,
        string? Purpose,
        string? Category,
        bool MarkInputHandled,
        bool SuppressWhenTextInputFocused,
        bool SuppressWhenDevConsoleVisible,
        string? DebugName)
    {
        /// <summary>
        ///     <para xml:lang="en">First active binding for compatibility with single-binding consumers, or an empty string if none.</para>
        ///     <para xml:lang="zh-CN">供单绑定调用方兼容使用的首个有效绑定；若无绑定则为空字符串。</para>
        /// </summary>
        public string CurrentBinding => CurrentBindings.FirstOrDefault() ?? string.Empty;

        /// <summary>
        ///     <para xml:lang="en">Whether the first active binding consists exclusively of modifier keys.</para>
        ///     <para xml:lang="zh-CN">首个有效绑定是否仅由修饰键组成。</para>
        /// </summary>
        public bool IsModifierOnly => BindingModifierOnlyStates.FirstOrDefault();

        /// <summary>
        ///     <para xml:lang="en">Converts this snapshot to the compatibility view used by single-binding consumers.</para>
        ///     <para xml:lang="zh-CN">将此快照转换为仅支持单个绑定的调用方所用的兼容视图。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A <see cref="RuntimeHotkeyRegistrationInfo" /> preserving all bindings and metadata from this
        ///         snapshot.
        ///     </para>
        ///     <para xml:lang="zh-CN">保留此快照全部绑定与元数据的 <see cref="RuntimeHotkeyRegistrationInfo" /> 实例。</para>
        /// </returns>
        public RuntimeHotkeyRegistrationInfo ToRegistrationInfo()
        {
            return new(
                CurrentBinding,
                IsModifierOnly,
                Id,
                DisplayName,
                Description,
                Purpose,
                Category,
                MarkInputHandled,
                SuppressWhenTextInputFocused,
                SuppressWhenDevConsoleVisible,
                DebugName)
            {
                CurrentBindings = CurrentBindings,
                BindingModifierOnlyStates = BindingModifierOnlyStates,
            };
        }
    }
}
