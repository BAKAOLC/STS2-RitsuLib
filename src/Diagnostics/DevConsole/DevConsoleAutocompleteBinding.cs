namespace STS2RitsuLib.Diagnostics.DevConsole
{
    /// <summary>
    ///     <para xml:lang="en">Binds autocomplete enhancements to a console-command argument.</para>
    ///     <para xml:lang="zh-CN">将自动补全增强功能绑定到控制台命令参数。</para>
    /// </summary>
    public sealed class DevConsoleAutocompleteBinding
    {
        /// <summary>
        ///     <para xml:lang="en">The case-insensitive developer-console command name, such as <c>card</c>.</para>
        ///     <para xml:lang="zh-CN">忽略大小写的开发者控制台命令名称，例如 <c>card</c>。</para>
        /// </summary>
        public required string CommandName { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         The zero-based argument index to enhance, or <see langword="null" /> to match any argument position.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要增强的从零开始参数索引；为 <see langword="null" /> 时可匹配任意参数位置。
        ///     </para>
        /// </summary>
        public int? ArgumentIndex { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         An optional predicate evaluated against the current completion context; when <see langword="null" />,
        ///         matching depends only on <see cref="CommandName" /> and <see cref="ArgumentIndex" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         针对当前补全上下文求值的可选谓词；为 <see langword="null" /> 时仅依据 <see cref="CommandName" /> 与
        ///         <see cref="ArgumentIndex" /> 进行匹配。
        ///     </para>
        /// </summary>
        public Func<DevConsoleAutocompleteContext, bool>? AppliesWhen { get; init; }

        /// <summary>
        ///     <para xml:lang="en">The enhancement flags combined when this binding matches.</para>
        ///     <para xml:lang="zh-CN">此绑定匹配时要合并应用的增强标志。</para>
        /// </summary>
        public DevConsoleAutocompleteEnhancements Enhancements { get; init; }
    }
}
