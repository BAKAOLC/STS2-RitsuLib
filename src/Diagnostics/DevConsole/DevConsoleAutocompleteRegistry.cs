using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;

namespace STS2RitsuLib.Diagnostics.DevConsole
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Stores developer-console autocomplete enhancement bindings by command.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         按命令存储开发者控制台自动补全增强绑定。
    ///     </para>
    /// </summary>
    public static class DevConsoleAutocompleteRegistry
    {
        private static readonly Lock SyncRoot = new();
        private static readonly List<DevConsoleAutocompleteBinding> Bindings = [];

        private static readonly HashSet<DevConsoleAutocompleteBinding> FaultedBindings =
            new(ReferenceEqualityComparer.Instance);

        private static bool _builtInRegistered;

        static DevConsoleAutocompleteRegistry()
        {
            RegisterBuiltInBindings();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a binding. When multiple bindings match the same argument slot, their enhancements are
        ///         combined.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个绑定。多个绑定匹配同一参数位置时，会合并其增强标志。
        ///     </para>
        /// </summary>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding describing the target command, optional slot or predicate, and enhancements.</para>
        ///     <para xml:lang="zh-CN">描述目标命令、可选参数位置或谓词及增强标志的绑定。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="binding" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="binding" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <see cref="DevConsoleAutocompleteBinding.CommandName" /> is blank.</para>
        ///     <para xml:lang="zh-CN">当 <see cref="DevConsoleAutocompleteBinding.CommandName" /> 为空或空白时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         Thrown when <see cref="DevConsoleAutocompleteBinding.ArgumentIndex" /> is negative or
        ///         <see cref="DevConsoleAutocompleteBinding.Enhancements" /> contains unsupported flags.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <see cref="DevConsoleAutocompleteBinding.ArgumentIndex" /> 为负数或
        ///         <see cref="DevConsoleAutocompleteBinding.Enhancements" /> 包含不受支持的标志时抛出。
        ///     </para>
        /// </exception>
        public static void Register(DevConsoleAutocompleteBinding binding)
        {
            ArgumentNullException.ThrowIfNull(binding);
            ArgumentException.ThrowIfNullOrWhiteSpace(binding.CommandName);
            if (binding.ArgumentIndex is < 0)
                throw new ArgumentOutOfRangeException(nameof(binding), binding.ArgumentIndex,
                    "The autocomplete argument index cannot be negative.");
            ValidateEnhancements(binding.Enhancements, nameof(binding));

            binding = new()
            {
                CommandName = binding.CommandName.Trim(),
                ArgumentIndex = binding.ArgumentIndex,
                AppliesWhen = binding.AppliesWhen,
                Enhancements = binding.Enhancements,
            };

            lock (SyncRoot)
            {
                Bindings.Add(binding);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Registers enhancements for a command argument slot.</para>
        ///     <para xml:lang="zh-CN">为命令的指定参数位置注册增强。</para>
        /// </summary>
        /// <param name="commandName">
        ///     <para xml:lang="en">The case-insensitive developer-console command name.</para>
        ///     <para xml:lang="zh-CN">忽略大小写的开发者控制台命令名称。</para>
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
        ///         An optional context predicate further constraining when the binding matches, or
        ///         <see langword="null" /> to match unconditionally at <paramref name="argumentIndex" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         进一步限制绑定匹配条件的可选上下文谓词；传入 <see langword="null" /> 时在
        ///         <paramref name="argumentIndex" /> 处无条件匹配。
        ///     </para>
        /// </param>
        public static void Register(
            string commandName,
            int argumentIndex,
            DevConsoleAutocompleteEnhancements enhancements,
            Func<DevConsoleAutocompleteContext, bool>? appliesWhen = null)
        {
            Register(new()
            {
                CommandName = commandName,
                ArgumentIndex = argumentIndex,
                Enhancements = enhancements,
                AppliesWhen = appliesWhen,
            });
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers enhancements that apply when <paramref name="appliesWhen" /> returns <see langword="true" />;
        ///         the binding applies to every argument position.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册在 <paramref name="appliesWhen" /> 返回 <see langword="true" /> 时生效的增强；该绑定适用于所有
        ///         参数位置。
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
        ///     <para xml:lang="en">The context predicate deciding whether this binding applies.</para>
        ///     <para xml:lang="zh-CN">决定此绑定是否生效的上下文谓词。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="appliesWhen" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="appliesWhen" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static void Register(
            string commandName,
            DevConsoleAutocompleteEnhancements enhancements,
            Func<DevConsoleAutocompleteContext, bool> appliesWhen)
        {
            ArgumentNullException.ThrowIfNull(appliesWhen);

            Register(new()
            {
                CommandName = commandName,
                Enhancements = enhancements,
                AppliesWhen = appliesWhen,
            });
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves and combines all enhancements that apply to an autocomplete call.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析并合并适用于一次自动补全调用的所有增强。
        ///     </para>
        /// </summary>
        /// <param name="command">
        ///     <para xml:lang="en">The console command producing completions.</para>
        ///     <para xml:lang="zh-CN">生成补全结果的控制台命令。</para>
        /// </param>
        /// <param name="completedArgs">
        ///     <para xml:lang="en">The arguments preceding the token being completed.</para>
        ///     <para xml:lang="zh-CN">待补全标记之前已有的参数数组。</para>
        /// </param>
        /// <param name="argumentIndex">
        ///     <para xml:lang="en">The non-negative zero-based index of the argument being completed.</para>
        ///     <para xml:lang="zh-CN">待补全参数的非负从零开始索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The bitwise OR of all matching bindings' <see cref="DevConsoleAutocompleteEnhancements" /> flags, or
        ///         <see cref="DevConsoleAutocompleteEnhancements.None" /> when none match.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         所有匹配绑定的 <see cref="DevConsoleAutocompleteEnhancements" /> 按位组合结果；无匹配项时返回
        ///         <see cref="DevConsoleAutocompleteEnhancements.None" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="command" /> or <paramref name="completedArgs" /> is
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="command" /> 或 <paramref name="completedArgs" /> 为 <see langword="null" /> 时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">Thrown when <paramref name="argumentIndex" /> is negative.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="argumentIndex" /> 为负数时抛出。</para>
        /// </exception>
        public static DevConsoleAutocompleteEnhancements Resolve(
            AbstractConsoleCmd command,
            string[] completedArgs,
            int argumentIndex)
        {
            ArgumentNullException.ThrowIfNull(command);
            ArgumentNullException.ThrowIfNull(completedArgs);

            var context = new DevConsoleAutocompleteContext(command, completedArgs, argumentIndex);
            var merged = DevConsoleAutocompleteEnhancements.None;
            DevConsoleAutocompleteBinding[] bindings;

            lock (SyncRoot)
            {
                bindings = [.. Bindings];
            }

            // ReSharper disable once LoopCanBeConvertedToQuery
            foreach (var binding in bindings)
                if (BindingMatches(binding, context))
                    merged |= binding.Enhancements;

            return merged;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns whether any enhancements apply to an autocomplete call.</para>
        ///     <para xml:lang="zh-CN">返回是否有任何增强适用于一次自动补全调用。</para>
        /// </summary>
        /// <param name="command">
        ///     <para xml:lang="en">The console command producing completions.</para>
        ///     <para xml:lang="zh-CN">生成补全结果的控制台命令。</para>
        /// </param>
        /// <param name="completedArgs">
        ///     <para xml:lang="en">The arguments preceding the token being completed.</para>
        ///     <para xml:lang="zh-CN">待补全标记之前已有的参数数组。</para>
        /// </param>
        /// <param name="argumentIndex">
        ///     <para xml:lang="en">The non-negative zero-based index of the argument being completed.</para>
        ///     <para xml:lang="zh-CN">待补全参数的非负从零开始索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if at least one enhancement flag applies; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当至少有一项增强标志适用时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool HasEnhancements(
            AbstractConsoleCmd command,
            string[] completedArgs,
            int argumentIndex)
        {
            return Resolve(command, completedArgs, argumentIndex) != DevConsoleAutocompleteEnhancements.None;
        }

        private static bool BindingMatches(DevConsoleAutocompleteBinding binding, DevConsoleAutocompleteContext context)
        {
            if (!binding.CommandName.Equals(context.CommandName, StringComparison.OrdinalIgnoreCase))
                return false;

            if (binding.ArgumentIndex is { } index && index != context.ArgumentIndex)
                return false;

            try
            {
                return binding.AppliesWhen?.Invoke(context) ?? true;
            }
            catch (Exception ex)
            {
                bool shouldLog;
                lock (SyncRoot)
                {
                    shouldLog = FaultedBindings.Add(binding);
                }

                if (shouldLog)
                    RitsuLibFramework.Logger.Warn(
                        $"[DevConsole] Autocomplete predicate for '{binding.CommandName}' failed: {ex.Message}");
                return false;
            }
        }

        private static void ValidateEnhancements(
            DevConsoleAutocompleteEnhancements enhancements,
            string paramName)
        {
            const DevConsoleAutocompleteEnhancements allSupported =
                DevConsoleAutocompleteEnhancements.LocalizedTitleMatch |
                DevConsoleAutocompleteEnhancements.LocalizedDisplayLabels |
                DevConsoleAutocompleteEnhancements.RitsuLibOwnedIdShorthandMatch |
                DevConsoleAutocompleteEnhancements.DeduplicateCandidates |
                DevConsoleAutocompleteEnhancements.IncludeModPileCandidates |
                DevConsoleAutocompleteEnhancements.PileNameLocalizedTitleMatch |
                DevConsoleAutocompleteEnhancements.PileNameDisplayLabels |
                DevConsoleAutocompleteEnhancements.AncientChoiceLocalizedTitleMatch |
                DevConsoleAutocompleteEnhancements.AncientChoiceDisplayLabels |
                DevConsoleAutocompleteEnhancements.IncludeSecondaryResourceCandidates |
                DevConsoleAutocompleteEnhancements.SecondaryResourceLocalizedTitleMatch |
                DevConsoleAutocompleteEnhancements.SecondaryResourceDisplayLabels;
            if ((enhancements & ~allSupported) != 0)
                throw new ArgumentOutOfRangeException(paramName, enhancements,
                    "The autocomplete binding contains unsupported enhancement flags.");
        }

        private static void RegisterBuiltInBindings()
        {
            lock (SyncRoot)
            {
                if (_builtInRegistered)
                    return;

                DevConsoleAutocompleteDefaults.Register();
                _builtInRegistered = true;
            }
        }
    }
}
