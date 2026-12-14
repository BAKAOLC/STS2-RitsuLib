using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;

namespace STS2RitsuLib.Diagnostics.DevConsole
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides the public entry points for registering, resolving, and applying developer-console autocomplete
    ///         enhancements.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供用于注册、解析及应用开发者控制台自动补全增强功能的公共入口。
    ///     </para>
    /// </summary>
    public static class DevConsoleAutocomplete
    {
        /// <summary>
        ///     <para xml:lang="en">Registers a command-argument autocomplete binding.</para>
        ///     <para xml:lang="zh-CN">注册一条命令参数自动补全绑定。</para>
        /// </summary>
        /// <param name="binding">
        ///     <para xml:lang="en">
        ///         The binding specifying the target command, optional argument index or predicate, and enhancement flags.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         指定目标命令、可选参数索引或谓词及增强标志的绑定对象。
        ///     </para>
        /// </param>
        public static void Register(DevConsoleAutocompleteBinding binding)
        {
            DevConsoleAutocompleteRegistry.Register(binding);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers autocomplete enhancements for a specific zero-based argument index of a command.
        ///     </para>
        ///     <para xml:lang="zh-CN">为命令的指定从零开始参数索引注册自动补全增强功能。</para>
        /// </summary>
        /// <param name="commandName">
        ///     <para xml:lang="en">The case-insensitive developer-console command name, such as <c>card</c>.</para>
        ///     <para xml:lang="zh-CN">忽略大小写的开发者控制台命令名称，例如 <c>card</c>。</para>
        /// </param>
        /// <param name="argumentIndex">
        ///     <para xml:lang="en">The non-negative zero-based index of the argument slot to enhance.</para>
        ///     <para xml:lang="zh-CN">要增强参数位置的非负从零开始索引。</para>
        /// </param>
        /// <param name="enhancements">
        ///     <para xml:lang="en">The enhancement flags to apply when the binding matches.</para>
        ///     <para xml:lang="zh-CN">绑定匹配时要应用的增强标志。</para>
        /// </param>
        /// <param name="appliesWhen">
        ///     <para xml:lang="en">
        ///         An optional predicate evaluated against the completion context; pass <see langword="null" /> to match
        ///         unconditionally at <paramref name="argumentIndex" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         针对补全上下文求值的可选谓词；传入 <see langword="null" /> 时在 <paramref name="argumentIndex" />
        ///         处无条件匹配。
        ///     </para>
        /// </param>
        public static void Register(
            string commandName,
            int argumentIndex,
            DevConsoleAutocompleteEnhancements enhancements,
            Func<DevConsoleAutocompleteContext, bool>? appliesWhen = null)
        {
            DevConsoleAutocompleteRegistry.Register(commandName, argumentIndex, enhancements, appliesWhen);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers autocomplete enhancements for any argument position of a command when
        ///         <paramref name="appliesWhen" /> returns <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册在 <paramref name="appliesWhen" /> 返回 <see langword="true" /> 时对命令任意参数位置生效的自动补全增强功能。
        ///     </para>
        /// </summary>
        /// <param name="commandName">
        ///     <para xml:lang="en">The case-insensitive developer-console command name.</para>
        ///     <para xml:lang="zh-CN">忽略大小写的开发者控制台命令名称。</para>
        /// </param>
        /// <param name="enhancements">
        ///     <para xml:lang="en">The enhancement flags to apply when the binding matches.</para>
        ///     <para xml:lang="zh-CN">绑定匹配时要应用的增强标志。</para>
        /// </param>
        /// <param name="appliesWhen">
        ///     <para xml:lang="en">
        ///         The predicate evaluated against the completion context to decide whether the binding applies.
        ///     </para>
        ///     <para xml:lang="zh-CN">针对补全上下文求值以决定该绑定是否生效的谓词。</para>
        /// </param>
        public static void Register(
            string commandName,
            DevConsoleAutocompleteEnhancements enhancements,
            Func<DevConsoleAutocompleteContext, bool> appliesWhen)
        {
            DevConsoleAutocompleteRegistry.Register(commandName, enhancements, appliesWhen);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves and combines all registered enhancements applicable to a completion request.</para>
        ///     <para xml:lang="zh-CN">解析并合并适用于指定补全请求的所有已注册增强功能。</para>
        /// </summary>
        /// <param name="command">
        ///     <para xml:lang="en">The console command producing completions.</para>
        ///     <para xml:lang="zh-CN">生成补全结果的控制台命令。</para>
        /// </param>
        /// <param name="completedArgs">
        ///     <para xml:lang="en">The arguments already entered before the token being completed.</para>
        ///     <para xml:lang="zh-CN">待补全标记之前已输入的参数数组。</para>
        /// </param>
        /// <param name="argumentIndex">
        ///     <para xml:lang="en">The zero-based index of the argument being completed.</para>
        ///     <para xml:lang="zh-CN">待补全参数的从零开始索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The bitwise combination of all matching <see cref="DevConsoleAutocompleteEnhancements" /> flags, or
        ///         <see cref="DevConsoleAutocompleteEnhancements.None" /> if no bindings match.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         所有匹配绑定的 <see cref="DevConsoleAutocompleteEnhancements" /> 按位组合；无匹配绑定时返回
        ///         <see cref="DevConsoleAutocompleteEnhancements.None" />。
        ///     </para>
        /// </returns>
        public static DevConsoleAutocompleteEnhancements Resolve(
            AbstractConsoleCmd command,
            string[] completedArgs,
            int argumentIndex)
        {
            return DevConsoleAutocompleteRegistry.Resolve(command, completedArgs, argumentIndex);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a candidate match-predicate chain for mod commands that invoke
        ///         <see cref="AbstractConsoleCmd.CompleteArgument" /> directly.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为直接调用 <see cref="AbstractConsoleCmd.CompleteArgument" /> 的模组命令构建候选项匹配谓词链。
        ///     </para>
        /// </summary>
        /// <param name="command">
        ///     <para xml:lang="en">The console command producing completions.</para>
        ///     <para xml:lang="zh-CN">生成补全结果的控制台命令。</para>
        /// </param>
        /// <param name="completedArgs">
        ///     <para xml:lang="en">
        ///         The arguments already entered before the token being completed; its length determines the argument
        ///         index being resolved.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         待补全标记之前已输入的参数数组；其长度决定要解析的参数索引。
        ///     </para>
        /// </param>
        /// <param name="inner">
        ///     <para xml:lang="en">
        ///         An optional base matcher receiving <c>(candidate, partial)</c> to wrap, or <see langword="null" /> to
        ///         use the default prefix or owned-ID matcher.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的基础匹配器（接收候选项与已输入前缀）；传入 <see langword="null" /> 时使用默认前缀或所属 ID 匹配器。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The composed match predicate, or <paramref name="inner" /> when no match-side enhancements apply.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         组合后的匹配谓词；若无适用的匹配侧增强，则原样返回 <paramref name="inner" />。
        ///     </para>
        /// </returns>
        public static Func<string, string, bool>? BuildMatchPredicate(
            AbstractConsoleCmd command,
            string[] completedArgs,
            Func<string, string, bool>? inner = null)
        {
            return DevConsoleAutocompleteEnhancer.BuildMatchPredicate(
                Resolve(command, completedArgs, completedArgs.Length),
                inner,
                completedArgs);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies result-side autocomplete enhancements (such as extra candidates, localized labels, and
        ///         deduplication) for mod commands that invoke <see cref="AbstractConsoleCmd.CompleteArgument" />
        ///         directly.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为直接调用 <see cref="AbstractConsoleCmd.CompleteArgument" /> 的模组命令应用结果侧自动补全增强（如附加候选项、本地化标签及去重）。
        ///     </para>
        /// </summary>
        /// <param name="command">
        ///     <para xml:lang="en">The console command that produced <paramref name="result" />.</para>
        ///     <para xml:lang="zh-CN">生成 <paramref name="result" /> 的控制台命令。</para>
        /// </param>
        /// <param name="completedArgs">
        ///     <para xml:lang="en">The arguments already entered before the token being completed.</para>
        ///     <para xml:lang="zh-CN">待补全标记之前已输入的参数数组。</para>
        /// </param>
        /// <param name="result">
        ///     <para xml:lang="en">The completion result updated in place with applicable result-side enhancements.</para>
        ///     <para xml:lang="zh-CN">将就地应用结果侧增强的补全结果。</para>
        /// </param>
        public static void ApplyToResult(
            AbstractConsoleCmd command,
            string[] completedArgs,
            ref CompletionResult result)
        {
            DevConsoleAutocompleteEnhancer.ApplyToResult(
                ref result,
                Resolve(command, completedArgs, result.ArgumentIndex),
                completedArgs);
        }
    }
}
