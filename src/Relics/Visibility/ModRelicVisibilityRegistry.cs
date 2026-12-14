using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Relics.Visibility
{
    /// <summary>
    ///     <para xml:lang="en">Provides a runtime registry of mod-defined relic visibility rules.</para>
    ///     <para xml:lang="zh-CN">提供模组自定义遗物可见性规则的运行时注册表。</para>
    /// </summary>
    public static class ModRelicVisibilityRegistry
    {
        private static readonly Lock SyncRoot = new();
        private static readonly List<VisibilityRuleRegistration> Rules = [];

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a visibility rule. Returning <see langword="false" /> from the rule hides the relic from
        ///         ordinary relic UI.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册遗物可见性规则。规则返回 <see langword="false" /> 时会在常规遗物界面中隐藏相应遗物。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Identifier of the mod registering the rule, used for diagnostics.</para>
        ///     <para xml:lang="zh-CN">注册该规则的模组标识符，用于诊断日志。</para>
        /// </param>
        /// <param name="isVisible">
        ///     <para xml:lang="en">
        ///         Predicate evaluated for each relic; return <see langword="false" /> to hide the relic from ordinary
        ///         relic UI.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         针对每个遗物求值的谓词；返回 <see langword="false" /> 可在常规遗物界面中隐藏该遗物。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A disposable handle that unregisters the rule when disposed.</para>
        ///     <para xml:lang="zh-CN">释放时用于注销该规则的句柄。</para>
        /// </returns>
        public static IDisposable Register(string modId, Func<RelicModel, bool> isVisible)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentNullException.ThrowIfNull(isVisible);

            var registration = new VisibilityRuleRegistration(modId, isVisible);
            lock (SyncRoot)
            {
                Rules.Add(registration);
            }

            return registration;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Evaluates <see cref="IModRelicVisibility" /> and all registered rules to determine whether
        ///         <paramref name="relic" /> should appear in ordinary relic UI.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         结合 <see cref="IModRelicVisibility" /> 与所有已注册规则，判断 <paramref name="relic" />
        ///         是否应显示在常规遗物界面中。
        ///     </para>
        /// </summary>
        /// <param name="relic">
        ///     <para xml:lang="en">Relic instance to evaluate.</para>
        ///     <para xml:lang="zh-CN">待判定的遗物实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the relic should appear in ordinary relic UI; <see langword="false" /> if
        ///         hidden by <see cref="IModRelicVisibility.IsRelicVisible" /> or any registered rule.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         遗物应显示在常规遗物界面中时为 <see langword="true" />；若被
        ///         <see cref="IModRelicVisibility.IsRelicVisible" /> 或任一已注册规则隐藏，则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool IsVisible(RelicModel relic)
        {
            ArgumentNullException.ThrowIfNull(relic);

            if (relic is IModRelicVisibility { IsRelicVisible: false })
                return false;

            VisibilityRuleRegistration[] snapshot;
            lock (SyncRoot)
            {
                snapshot = [.. Rules];
            }

            foreach (var rule in snapshot)
                try
                {
                    if (!rule.IsVisible(relic))
                        return false;
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[RelicVisibility] Rule from '{rule.ModId}' failed for relic '{relic.Id}': {ex.Message}");
                }

            return true;
        }

        internal static int GetVisibleIndex(RelicModel relic, int vanillaIndex)
        {
            if (vanillaIndex <= 0)
                return vanillaIndex;

            try
            {
                var relics = relic.Owner.Relics;
                var limit = Math.Min(vanillaIndex, relics.Count);
                var visibleIndex = 0;
                for (var i = 0; i < limit; i++)
                    if (IsVisible(relics[i]))
                        visibleIndex++;

                return visibleIndex;
            }
            catch
            {
                return vanillaIndex;
            }
        }

        private sealed class VisibilityRuleRegistration(string modId, Func<RelicModel, bool> isVisible) : IDisposable
        {
            private bool _disposed;

            public string ModId { get; } = modId;

            // ReSharper disable once MemberHidesStaticFromOuterClass
            public Func<RelicModel, bool> IsVisible { get; } = isVisible;

            public void Dispose()
            {
                if (_disposed)
                    return;

                _disposed = true;
                lock (SyncRoot)
                {
                    Rules.Remove(this);
                }
            }
        }
    }
}
