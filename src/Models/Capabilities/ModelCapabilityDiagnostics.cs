using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Controls diagnostic logging for conflicts between capability-provided values.</para>
    ///     <para xml:lang="zh-CN">控制能力所提供值之间冲突的诊断日志记录模式。</para>
    /// </summary>
    public enum ModelCapabilityConflictLogMode
    {
        /// <summary>
        ///     <para xml:lang="en">Does not log conflicts between capability-provided values.</para>
        ///     <para xml:lang="zh-CN">不记录能力所提供值之间的冲突。</para>
        /// </summary>
        Off,

        /// <summary>
        ///     <para xml:lang="en">
        ///         Logs each distinct conflict once until
        ///         <see cref="ModelCapabilityDiagnostics.ClearConflictLogCache" /> is called.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每个不同的冲突仅记录一次，直到调用 <see cref="ModelCapabilityDiagnostics.ClearConflictLogCache" />。
        ///     </para>
        /// </summary>
        WarnOnce,

        /// <summary>
        ///     <para xml:lang="en">Logs every observed conflict.</para>
        ///     <para xml:lang="zh-CN">每次检测到冲突都记录警告日志。</para>
        /// </summary>
        WarnEveryTime,
    }

    /// <summary>
    ///     <para xml:lang="en">Runtime diagnostic settings and helpers for model capabilities.</para>
    ///     <para xml:lang="zh-CN">模型能力的运行时诊断设置与辅助方法。</para>
    /// </summary>
    public static class ModelCapabilityDiagnostics
    {
        private static readonly Lock ConflictGate = new();
        private static readonly HashSet<string> SeenConflicts = new(StringComparer.Ordinal);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Controls conflict logging for single-winner or override capability surfaces such as card type,
        ///         rarity, target type, playability, base-title replacement, and result pile. Defaults to
        ///         <see cref="ModelCapabilityConflictLogMode.Off" /> to avoid hot-path log spam.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         控制单值胜出或覆盖类能力接口（如卡牌类型、稀有度、目标类型、可打出状态、基础标题替换及目标牌堆）的冲突日志记录。
        ///         默认为 <see cref="ModelCapabilityConflictLogMode.Off" />，以避免在热路径产生大量日志。
        ///     </para>
        /// </summary>
        public static ModelCapabilityConflictLogMode ConflictLogs { get; set; } =
            ModelCapabilityConflictLogMode.Off;

        internal static bool ShouldInspectConflicts => ConflictLogs != ModelCapabilityConflictLogMode.Off;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Clears the deduplication cache of conflicts already logged under
        ///         <see cref="ModelCapabilityConflictLogMode.WarnOnce" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         清空在 <see cref="ModelCapabilityConflictLogMode.WarnOnce" /> 模式下已记录冲突的去重缓存。
        ///     </para>
        /// </summary>
        public static void ClearConflictLogCache()
        {
            lock (ConflictGate)
            {
                SeenConflicts.Clear();
            }
        }

        internal static void WarnFailure(
            string surface,
            AbstractModel model,
            object source,
            Exception exception)
        {
            RitsuLibFramework.Logger.Warn(
                $"[ModelCapabilities] Surface='{surface}' failed. " +
                $"{FormatModel(model)} {FormatSource(source)} Error='{exception.Message}'");
        }

        internal static void WarnSurfaceConflict(
            string surface,
            AbstractModel model,
            object winningSource,
            object? winningValue,
            object ignoredSource,
            object? ignoredValue)
        {
            if (ConflictLogs == ModelCapabilityConflictLogMode.Off)
                return;

            var key = string.Join("|",
                surface,
                model.GetType().FullName,
                model.Id,
                FormatSourceKey(winningSource),
                FormatSourceKey(ignoredSource),
                winningValue?.ToString() ?? "<null>",
                ignoredValue?.ToString() ?? "<null>");

            if (ConflictLogs == ModelCapabilityConflictLogMode.WarnOnce)
                lock (ConflictGate)
                {
                    if (!SeenConflicts.Add(key))
                        return;
                }

            RitsuLibFramework.Logger.Warn(
                $"[ModelCapabilities] Surface='{surface}' conflict. " +
                $"{FormatModel(model)} First=({FormatSource(winningSource)}, Value='{winningValue}') " +
                $"Later=({FormatSource(ignoredSource)}, Value='{ignoredValue}')");
        }

        private static string FormatModel(AbstractModel model)
        {
            return $"ModelId='{model.Id}' OwnerType='{model.GetType().FullName}'";
        }

        private static string FormatSource(object source)
        {
            if (source is IModelCapability capability)
                return $"CapabilityId='{capability.CapabilityId}' CapabilityType='{source.GetType().FullName}'";

            return $"SourceType='{source.GetType().FullName}'";
        }

        private static string FormatSourceKey(object source)
        {
            return source is IModelCapability capability
                ? $"{capability.CapabilityId}:{source.GetType().FullName}"
                : source.GetType().FullName ?? "<unknown>";
        }
    }
}
