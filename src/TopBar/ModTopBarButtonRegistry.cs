using STS2RitsuLib.Content;
using Logger = MegaCrit.Sts2.Core.Logging.Logger;

namespace STS2RitsuLib.TopBar
{
    /// <summary>
    ///     <para xml:lang="en">Registers mod-owned action buttons in the vanilla top bar.</para>
    ///     <para xml:lang="zh-CN">在原版顶部栏中注册归属于模组的操作按钮。</para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         <see cref="RegisterOwned" /> derives IDs through
    ///         <see cref="ModContentRegistry.GetQualifiedTopBarButtonId" />. The resulting ID is also used
    ///         for <c>static_hover_tips</c> keys <c>{id}.title</c> and <c>{id}.description</c>.
    ///     </para>
    ///     <para xml:lang="en">
    ///         Register buttons before <see cref="MegaCrit.Sts2.Core.Nodes.CommonUi.NTopBar._Ready" /> creates
    ///         the current top bar. Repeating an ID for the same mod returns its existing definition; a
    ///         different mod cannot claim that ID.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <see cref="RegisterOwned" /> 通过
    ///         <see cref="ModContentRegistry.GetQualifiedTopBarButtonId" /> 派生 ID。所得 ID 同时用于
    ///         <c>static_hover_tips</c> 中的 <c>{id}.title</c> 和 <c>{id}.description</c> 键。
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         请在 <see cref="MegaCrit.Sts2.Core.Nodes.CommonUi.NTopBar._Ready" /> 创建当前顶部栏前完成注册。
    ///         同一模组重复注册同一 ID 时返回已有定义；其他模组不能占用该 ID。
    ///     </para>
    /// </remarks>
    public sealed class ModTopBarButtonRegistry
    {
        private static readonly Lock SyncRoot = new();

        private static readonly Dictionary<string, ModTopBarButtonRegistry> Registries =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, ModTopBarButtonDefinition> Definitions =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly Logger _logger;
        private readonly string _modId;

        private ModTopBarButtonRegistry(string modId)
        {
            _modId = modId;
            _logger = RitsuLibFramework.CreateLogger(modId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the registry for <paramref name="modId" />, creating it on first use.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="modId" /> 对应的注册表；首次使用时自动创建。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Non-empty mod identifier used to scope registered buttons.</para>
        ///     <para xml:lang="zh-CN">用于限定已注册按钮归属的非空模组 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModTopBarButtonRegistry" /> instance bound to <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="modId" /> 的 <see cref="ModTopBarButtonRegistry" /> 实例。</para>
        /// </returns>
        public static ModTopBarButtonRegistry For(string modId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            modId = modId.Trim();

            lock (SyncRoot)
            {
                if (Registries.TryGetValue(modId, out var existing))
                    return existing;

                var created = new ModTopBarButtonRegistry(modId);
                Registries[modId] = created;
                return created;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a button whose global ID is derived from this registry's mod ID and
        ///         <paramref name="localStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个全局 ID 由当前注册表的模组 ID 和 <paramref name="localStem" /> 派生的按钮。
        ///     </para>
        /// </summary>
        /// <param name="localStem">
        ///     <para xml:lang="en">Mod-local stem combined with the owning mod ID to produce the global button ID.</para>
        ///     <para xml:lang="zh-CN">与所属模组 ID 组合生成全局按钮 ID 的模组本地标识符片段。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">Button presentation metadata, callbacks, and layout options.</para>
        ///     <para xml:lang="zh-CN">按钮的呈现元数据、回调与布局选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly registered or existing <see cref="ModTopBarButtonDefinition" /> owned by this mod.</para>
        ///     <para xml:lang="zh-CN">新注册的或已归属当前模组的 <see cref="ModTopBarButtonDefinition" /> 实例。</para>
        /// </returns>
        public ModTopBarButtonDefinition RegisterOwned(string localStem, ModTopBarButtonSpec spec)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(localStem);
            ArgumentNullException.ThrowIfNull(spec);

            var id = ModContentRegistry.GetQualifiedTopBarButtonId(_modId, localStem);
            return RegisterCore(id, spec);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a top-bar button with a global ID. Prefer <see cref="RegisterOwned" /> to derive
        ///         a mod-qualified ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用全局 ID 注册顶部栏按钮。建议使用 <see cref="RegisterOwned" /> 派生带模组限定的 ID。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">Non-empty global button ID.</para>
        ///     <para xml:lang="zh-CN">非空的全局按钮 ID。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">Button presentation metadata, callbacks, and layout options.</para>
        ///     <para xml:lang="zh-CN">按钮的呈现元数据、回调与布局选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly registered or existing <see cref="ModTopBarButtonDefinition" /> owned by this mod.</para>
        ///     <para xml:lang="zh-CN">新注册的或已归属当前模组的 <see cref="ModTopBarButtonDefinition" /> 实例。</para>
        /// </returns>
        public ModTopBarButtonDefinition Register(string id, ModTopBarButtonSpec spec)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentNullException.ThrowIfNull(spec);

            return RegisterCore(id, spec);
        }

        /// <summary>
        ///     <para xml:lang="en">Looks up a definition by ID.</para>
        ///     <para xml:lang="zh-CN">按 ID 查找定义。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">Global top-bar button ID to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的全局顶部栏按钮 ID。</para>
        /// </param>
        /// <param name="definition">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matching button definition;
        ///         otherwise <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收匹配的按钮定义；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a button with <paramref name="id" /> is registered; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若存在以 <paramref name="id" /> 注册的按钮则返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGet(string id, out ModTopBarButtonDefinition definition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

            lock (SyncRoot)
            {
                return Definitions.TryGetValue(id.Trim(), out definition!);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a snapshot of all registered buttons, ordered by
        ///         <see cref="ModTopBarButtonDefinition.Order" /> and then ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回所有已注册按钮的快照，依次按 <see cref="ModTopBarButtonDefinition.Order" /> 和 ID 排序。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         An array containing all registered <see cref="ModTopBarButtonDefinition" /> entries in display order.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按显示顺序排列的全部已注册 <see cref="ModTopBarButtonDefinition" /> 数组。
        ///     </para>
        /// </returns>
        public static ModTopBarButtonDefinition[] GetDefinitionsSnapshot()
        {
            lock (SyncRoot)
            {
                return
                [
                    .. Definitions.Values
                        .OrderBy(def => def.Order)
                        .ThenBy(def => def.Id, StringComparer.Ordinal),
                ];
            }
        }

        private ModTopBarButtonDefinition RegisterCore(string id, ModTopBarButtonSpec spec)
        {
            var normalizedId = id.Trim();
            if (spec.OnClick == null)
                throw new InvalidOperationException(
                    $"Top-bar button '{normalizedId}' must provide a non-null OnClick handler.");

            var definition = new ModTopBarButtonDefinition(
                _modId,
                normalizedId,
                spec.IconPath,
                spec.Order,
                spec.Offset,
                spec.OnClick,
                spec.VisibleWhen,
                spec.IsOpenWhen,
                spec.CountProvider);

            lock (SyncRoot)
            {
                if (Definitions.TryGetValue(normalizedId, out var existing))
                {
                    if (!StringComparer.OrdinalIgnoreCase.Equals(existing.ModId, definition.ModId))
                        throw new InvalidOperationException(
                            $"Top-bar button '{normalizedId}' is already registered by mod '{existing.ModId}'; "
                            + $"mod '{definition.ModId}' cannot re-register it.");

                    return existing;
                }

                Definitions[normalizedId] = definition;
            }

            _logger.Info($"[TopBar] Registered top-bar button: {normalizedId} (Order={spec.Order})");
            return definition;
        }
    }
}
