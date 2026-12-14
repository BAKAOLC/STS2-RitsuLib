using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Content;

namespace STS2RitsuLib.Scaffolding.Ancients.Options
{
    /// <summary>
    ///     <para xml:lang="en">Registers rules that append choices to an Ancient's initial option list.</para>
    ///     <para xml:lang="zh-CN">注册向先古之民初始选项列表追加选项的规则。</para>
    /// </summary>
    public static class ModAncientOptionRegistry
    {
        private static readonly Lock SyncRoot = new();
        private static readonly Dictionary<Type, List<RegisteredRule>> RulesByAncientType = [];
        private static long _registrationCounter;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an option rule for <typeparamref name="TAncient" /> and its derived types. Must be called before
        ///         content registration freezes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TAncient" /> 及其派生类型注册选项规则；必须在内容注册冻结前调用。
        ///     </para>
        /// </summary>
        /// <typeparam name="TAncient">
        ///     <para xml:lang="en">
        ///         The closed, concrete <see cref="AncientEventModel" /> subtype whose initial options receive the rule.
        ///     </para>
        ///     <para xml:lang="zh-CN">要接收该规则的封闭具体 <see cref="AncientEventModel" /> 子类型。</para>
        /// </typeparam>
        /// <param name="ownerModId">
        ///     <para xml:lang="en">The owning mod identifier used for diagnostics and warning attribution.</para>
        ///     <para xml:lang="zh-CN">用于诊断与警告归属的所属模组标识符。</para>
        /// </param>
        /// <param name="rule">
        ///     <para xml:lang="en">
        ///         The option rule defining the generated choices, condition, priority, and duplicate-key handling.
        ///     </para>
        ///     <para xml:lang="zh-CN">定义生成选项、触发条件、优先级及重复键处理方式的选项规则。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="ownerModId" /> or <paramref name="rule" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="ownerModId" /> 或 <paramref name="rule" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="ownerModId" /> is empty or whitespace, or <typeparamref name="TAncient" /> is not a
        ///         closed, concrete subtype of <see cref="AncientEventModel" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="ownerModId" /> 为空或仅包含空白字符，或 <typeparamref name="TAncient" /> 不是
        ///         <see cref="AncientEventModel" /> 的封闭具体子类型。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en"><see cref="ModContentRegistry.IsFrozen" /> is <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="ModContentRegistry.IsFrozen" /> 为 <see langword="true" />。</para>
        /// </exception>
        public static void Register<TAncient>(string ownerModId, ModAncientOptionRule rule)
            where TAncient : AncientEventModel
        {
            Register(typeof(TAncient), ownerModId, rule);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an option rule for <paramref name="ancientType" /> and its derived types. Must be called before
        ///         content registration freezes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="ancientType" /> 及其派生类型注册选项规则；必须在内容注册冻结前调用。
        ///     </para>
        /// </summary>
        /// <param name="ancientType">
        ///     <para xml:lang="en">
        ///         The closed, concrete <see cref="AncientEventModel" /> subtype whose initial options receive the rule.
        ///     </para>
        ///     <para xml:lang="zh-CN">要接收该规则的封闭具体 <see cref="AncientEventModel" /> 子类型。</para>
        /// </param>
        /// <param name="ownerModId">
        ///     <para xml:lang="en">The owning mod identifier used for diagnostics and warning attribution.</para>
        ///     <para xml:lang="zh-CN">用于诊断与警告归属的所属模组标识符。</para>
        /// </param>
        /// <param name="rule">
        ///     <para xml:lang="en">
        ///         The option rule defining the generated choices, condition, priority, and duplicate-key handling.
        ///     </para>
        ///     <para xml:lang="zh-CN">定义生成选项、触发条件、优先级及重复键处理方式的选项规则。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="ancientType" />, <paramref name="ownerModId" />, or <paramref name="rule" /> is
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="ancientType" />、<paramref name="ownerModId" /> 或 <paramref name="rule" /> 为
        ///         <see langword="null" />。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="ownerModId" /> is empty or whitespace, or <paramref name="ancientType" /> is not a
        ///         closed, concrete subtype of <see cref="AncientEventModel" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="ownerModId" /> 为空或仅包含空白字符，或 <paramref name="ancientType" /> 不是
        ///         <see cref="AncientEventModel" /> 的封闭具体子类型。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en"><see cref="ModContentRegistry.IsFrozen" /> is <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="ModContentRegistry.IsFrozen" /> 为 <see langword="true" />。</para>
        /// </exception>
        public static void Register(Type ancientType, string ownerModId, ModAncientOptionRule rule)
        {
            ArgumentNullException.ThrowIfNull(ancientType);
            ArgumentException.ThrowIfNullOrWhiteSpace(ownerModId);
            ArgumentNullException.ThrowIfNull(rule);

            if (ModContentRegistry.IsFrozen)
                throw new InvalidOperationException(
                    "Cannot register ancient option rules after content registration has been frozen. " +
                    "Register from your mod initializer before ModelDb initializes.");

            if (ancientType.IsAbstract || ancientType.IsInterface || ancientType.ContainsGenericParameters ||
                !typeof(AncientEventModel).IsAssignableFrom(ancientType))
                throw new ArgumentException(
                    $"Type '{ancientType.FullName}' must be a closed concrete subtype of " +
                    $"{typeof(AncientEventModel).FullName}.",
                    nameof(ancientType));

            var registered = new RegisteredRule(
                ownerModId.Trim(),
                rule,
                Interlocked.Increment(ref _registrationCounter));

            lock (SyncRoot)
            {
                if (!RulesByAncientType.TryGetValue(ancientType, out var list))
                {
                    list = [];
                    RulesByAncientType[ancientType] = list;
                }

                list.Add(registered);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Clears all registered Ancient option rules for tests or hot-reload tooling.</para>
        ///     <para xml:lang="zh-CN">清除所有已注册的先古之民选项规则，供测试或热重载工具使用。</para>
        /// </summary>
        public static void ClearForTests()
        {
            lock (SyncRoot)
            {
                RulesByAncientType.Clear();
                _registrationCounter = 0;
            }
        }

        internal static void AppendRegisteredOptions(AncientEventModel ancient, List<EventOption> options)
        {
            ArgumentNullException.ThrowIfNull(ancient);
            ArgumentNullException.ThrowIfNull(options);

            var existingTextKeys = new HashSet<string>(
                options
                    .Select(static option => option.TextKey)
                    .Where(static textKey => !string.IsNullOrWhiteSpace(textKey)),
                StringComparer.OrdinalIgnoreCase);

            var snapshot = GetApplicableRulesSnapshot(ancient.GetType());
            foreach (var registration in snapshot)
            {
                if (!ShouldApply(registration, ancient))
                    continue;

                EventOption[]? generated;
                try
                {
                    generated = registration.Rule.OptionFactory(ancient)?.ToArray();
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.CreateLogger(registration.OwnerModId).Warn(
                        $"[AncientOption] OptionFactory threw for ancient '{ancient.Id.Entry}': {ex}");
                    continue;
                }

                if (generated == null)
                    continue;

                foreach (var option in generated)
                {
                    if (option == null)
                        continue;

                    if (!string.IsNullOrWhiteSpace(option.TextKey))
                    {
                        var isNewTextKey = existingTextKeys.Add(option.TextKey);
                        if (registration.Rule.SkipDuplicateTextKeys && !isNewTextKey)
                            continue;
                    }

                    options.Add(option);
                }
            }
        }

        private static bool ShouldApply(RegisteredRule registration, AncientEventModel ancient)
        {
            var condition = registration.Rule.Condition;
            if (condition == null)
                return true;

            try
            {
                return condition(ancient);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.CreateLogger(registration.OwnerModId).Warn(
                    $"[AncientOption] Condition threw for ancient '{ancient.Id.Entry}': {ex}");
                return false;
            }
        }

        private static RegisteredRule[] GetApplicableRulesSnapshot(Type ancientType)
        {
            var collected = new List<RegisteredRule>();

            lock (SyncRoot)
            {
                for (var type = ancientType;
                     type != null && typeof(AncientEventModel).IsAssignableFrom(type);
                     type = type.BaseType)
                    if (RulesByAncientType.TryGetValue(type, out var list))
                        collected.AddRange(list);
            }

            return
            [
                .. collected
                    .OrderByDescending(static rule => rule.Rule.Priority)
                    .ThenBy(static rule => rule.RegistrationOrder),
            ];
        }

        private readonly record struct RegisteredRule(
            string OwnerModId,
            ModAncientOptionRule Rule,
            long RegistrationOrder);
    }
}
