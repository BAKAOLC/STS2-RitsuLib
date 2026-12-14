using STS2RitsuLib.Settings;

namespace STS2RitsuLib.RuntimeInput
{
    /// <summary>
    ///     <para xml:lang="en">Represents fixed or dynamically resolved runtime hotkey metadata text.</para>
    ///     <para xml:lang="zh-CN">表示固定或动态解析的运行时热键元数据文本。</para>
    /// </summary>
    public abstract class RuntimeHotkeyText
    {
        /// <summary>
        ///     <para xml:lang="en">Resolves the text for the current locale and runtime state.</para>
        ///     <para xml:lang="zh-CN">根据当前区域设置与运行时状态解析文本。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The resolved display string.</para>
        ///     <para xml:lang="zh-CN">解析后的显示字符串。</para>
        /// </returns>
        public abstract string Resolve();

        /// <summary>
        ///     <para xml:lang="en">Creates a fixed <see cref="RuntimeHotkeyText" /> wrapping a literal string.</para>
        ///     <para xml:lang="zh-CN">创建包装固定字面字符串的 <see cref="RuntimeHotkeyText" />。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The fixed string returned by <see cref="Resolve" />.</para>
        ///     <para xml:lang="zh-CN">由 <see cref="Resolve" /> 返回的固定字符串。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="RuntimeHotkeyText" /> that always resolves to <paramref name="text" />.</para>
        ///     <para xml:lang="zh-CN">始终解析为 <paramref name="text" /> 的 <see cref="RuntimeHotkeyText" /> 实例。</para>
        /// </returns>
        public static RuntimeHotkeyText Literal(string text)
        {
            return new LiteralRuntimeHotkeyText(text);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates text that is resolved each time the metadata is read.</para>
        ///     <para xml:lang="zh-CN">创建每次读取元数据时动态解析的文本。</para>
        /// </summary>
        /// <param name="resolver">
        ///     <para xml:lang="en">Delegate invoked on every <see cref="Resolve" /> call to produce the text.</para>
        ///     <para xml:lang="zh-CN">每次调用 <see cref="Resolve" /> 时用于生成文本的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A dynamically evaluated <see cref="RuntimeHotkeyText" /> backed by <paramref name="resolver" />.</para>
        ///     <para xml:lang="zh-CN">由 <paramref name="resolver" /> 驱动的动态 <see cref="RuntimeHotkeyText" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="resolver" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="resolver" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static RuntimeHotkeyText Dynamic(Func<string> resolver)
        {
            ArgumentNullException.ThrowIfNull(resolver);
            return new DynamicRuntimeHotkeyText(resolver);
        }

        /// <summary>
        ///     <para xml:lang="en">Implicitly wraps a fixed string as a <see cref="RuntimeHotkeyText" />.</para>
        ///     <para xml:lang="zh-CN">将固定字符串隐式包装为 <see cref="RuntimeHotkeyText" />。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The fixed string to wrap.</para>
        ///     <para xml:lang="zh-CN">要包装的固定字符串。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A literal <see cref="RuntimeHotkeyText" /> returning <paramref name="text" />.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="text" /> 的固定 <see cref="RuntimeHotkeyText" /> 实例。</para>
        /// </returns>
        public static implicit operator RuntimeHotkeyText(string text)
        {
            return Literal(text);
        }

        /// <summary>
        ///     <para xml:lang="en">Implicitly wraps a <see cref="ModSettingsText" /> as a dynamically resolved <see cref="RuntimeHotkeyText" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModSettingsText" /> 隐式包装为动态解析的 <see cref="RuntimeHotkeyText" />。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The mod settings text to delegate resolution to.</para>
        ///     <para xml:lang="zh-CN">要委托解析的模组设置文本。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A dynamic <see cref="RuntimeHotkeyText" /> that calls <see cref="ModSettingsText.Resolve" />.</para>
        ///     <para xml:lang="zh-CN">调用 <see cref="ModSettingsText.Resolve" /> 的动态 <see cref="RuntimeHotkeyText" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="text" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="text" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static implicit operator RuntimeHotkeyText(ModSettingsText text)
        {
            ArgumentNullException.ThrowIfNull(text);
            return Dynamic(text.Resolve);
        }

        /// <summary>
        ///     <para xml:lang="en">Implicitly wraps a string resolver delegate as a dynamic <see cref="RuntimeHotkeyText" />.</para>
        ///     <para xml:lang="zh-CN">将字符串解析委托隐式包装为动态 <see cref="RuntimeHotkeyText" />。</para>
        /// </summary>
        /// <param name="resolver">
        ///     <para xml:lang="en">Delegate invoked on every <see cref="Resolve" /> call.</para>
        ///     <para xml:lang="zh-CN">每次调用 <see cref="Resolve" /> 时执行的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A dynamic <see cref="RuntimeHotkeyText" /> backed by <paramref name="resolver" />.</para>
        ///     <para xml:lang="zh-CN">由 <paramref name="resolver" /> 驱动的动态 <see cref="RuntimeHotkeyText" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="resolver" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="resolver" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static implicit operator RuntimeHotkeyText(Func<string> resolver)
        {
            return Dynamic(resolver);
        }

        private sealed class LiteralRuntimeHotkeyText(string text) : RuntimeHotkeyText
        {
            public override string Resolve()
            {
                return text;
            }
        }

        private sealed class DynamicRuntimeHotkeyText(Func<string> resolver) : RuntimeHotkeyText
        {
            public override string Resolve()
            {
                return resolver();
            }
        }
    }
}
