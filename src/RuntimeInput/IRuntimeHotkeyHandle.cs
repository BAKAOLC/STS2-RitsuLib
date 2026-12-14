namespace STS2RitsuLib.RuntimeInput
{
    /// <summary>
    ///     <para xml:lang="en">Represents a runtime hotkey registration that can be rebound or unregistered.</para>
    ///     <para xml:lang="zh-CN">表示可重新绑定或注销的运行时热键注册。</para>
    /// </summary>
    public interface IRuntimeHotkeyHandle : IDisposable
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         First normalized binding in this registration, or an empty string if the handle has been unregistered.
        ///     </para>
        ///     <para xml:lang="zh-CN">此注册中的首个规范化绑定；若句柄已注销，则为空字符串。</para>
        /// </summary>
        string CurrentBinding { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         All normalized bindings currently associated with this registration, or an empty list if unregistered.
        ///     </para>
        ///     <para xml:lang="zh-CN">此注册当前关联的所有规范化绑定；若句柄已注销，则为空列表。</para>
        /// </summary>
        IReadOnlyList<string> CurrentBindings { get; }

        /// <summary>
        ///     <para xml:lang="en">Whether this handle remains registered with the runtime hotkey router.</para>
        ///     <para xml:lang="zh-CN">此句柄当前是否仍注册于运行时热键路由器中。</para>
        /// </summary>
        bool IsRegistered { get; }

        /// <summary>
        ///     <para xml:lang="en">Replaces the current bindings with a single parsed binding.</para>
        ///     <para xml:lang="zh-CN">使用单个解析后的绑定替换当前全部绑定。</para>
        /// </summary>
        /// <param name="bindingText">
        ///     <para xml:lang="en">The binding text to parse and apply.</para>
        ///     <para xml:lang="zh-CN">要解析并应用的绑定文本。</para>
        /// </param>
        /// <param name="normalizedBinding">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the normalized binding; otherwise, an empty
        ///         string.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收规范化绑定；否则为空字符串。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if this handle is registered and the binding was parsed and applied; otherwise,
        ///         <see langword="false" /> and existing bindings remain unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若句柄仍处于注册状态且绑定已成功解析并应用，则返回 <see langword="true" />；否则返回
        ///         <see langword="false" /> 且保留原有绑定不变。
        ///     </para>
        /// </returns>
        bool TryRebind(string bindingText, out string normalizedBinding);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces all current bindings with the parsed, deduplicated bindings from
        ///         <paramref name="bindingTexts" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="bindingTexts" /> 中解析并去重后的绑定替换当前全部绑定。</para>
        /// </summary>
        /// <param name="bindingTexts">
        ///     <para xml:lang="en">Non-empty sequence of binding texts to parse and apply.</para>
        ///     <para xml:lang="zh-CN">要解析并应用的非空绑定文本序列。</para>
        /// </param>
        /// <param name="normalizedBindings">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the normalized bindings; otherwise, an empty
        ///         list.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收规范化绑定列表；否则为空列表。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if this handle is registered, at least one binding was supplied, and every
        ///         binding parsed cleanly; otherwise, <see langword="false" /> and existing bindings remain unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若句柄仍处于注册状态、至少提供了一个绑定且所有绑定均解析成功，则返回 <see langword="true" />；否则返回
        ///         <see langword="false" /> 且保留原有绑定不变。
        ///     </para>
        /// </returns>
        bool TryRebind(IEnumerable<string> bindingTexts, out IReadOnlyList<string> normalizedBindings);

        /// <summary>
        ///     <para xml:lang="en">Attempts to obtain a read-only snapshot of the current registration.</para>
        ///     <para xml:lang="zh-CN">尝试获取当前注册的只读快照。</para>
        /// </summary>
        /// <param name="registrationInfo">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the registration snapshot; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收注册快照；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if this handle remains registered; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若此句柄仍已注册，则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        bool TryGetRegistrationInfo(out RuntimeHotkeyRegistrationInfo registrationInfo);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes this registration from the runtime hotkey router. Calling this method multiple times is safe.
        ///     </para>
        ///     <para xml:lang="zh-CN">从运行时热键路由器中移除此注册；多次调用是安全的。</para>
        /// </summary>
        void Unregister();
    }
}
