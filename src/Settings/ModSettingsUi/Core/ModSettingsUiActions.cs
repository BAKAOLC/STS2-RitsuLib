using System.Collections.Concurrent;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides the refresh and persistence operations available to settings UI actions registered through
    ///         <see cref="ModSettingsUiActionRegistry" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供通过 <see cref="ModSettingsUiActionRegistry" /> 注册的设置界面操作可用的刷新与持久化功能。
    ///     </para>
    /// </summary>
    public interface IModSettingsUiActionHost
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Requests a deferred refresh of the active settings UI, synchronizing bound controls, dynamic
        ///         visibility, and layout.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         请求延迟刷新当前设置界面，重新同步绑定控件、动态可见性与布局。
        ///     </para>
        /// </summary>
        void RequestRefresh();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Marks a binding as modified so its updated value is saved during the next persistence flush.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将绑定标记为已修改，使其更新后的值在下一次持久化刷新时保存。
        ///     </para>
        /// </summary>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding whose value was modified.</para>
        ///     <para xml:lang="zh-CN">值已修改的绑定。</para>
        /// </param>
        void MarkDirty(IModSettingsBinding binding);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Requests a deferred full-pass UI refresh that runs every registered refresh callback on the active
        ///         page once, even when only specific bindings were marked dirty. Use this after mutating multiple fields
        ///         or a shared data model in one operation.
        ///     </para>
        ///     <para xml:lang="en">
        ///         This does not schedule persistence; call <see cref="MarkDirty" /> for each modified binding that must
        ///         be saved. The default interface implementation delegates to <see cref="RequestRefresh" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         请求延迟执行一次完整遍历的界面刷新，使当前页面上每个已注册的刷新回调都运行一次，即使仅有部分绑定
        ///         被标记为已修改。适用于单次操作修改多个字段或共享数据模型之后。
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法不会安排持久化；需要保存的每个已修改绑定仍须调用 <see cref="MarkDirty" />。默认接口实现会委托给
        ///         <see cref="RequestRefresh" />。
        ///     </para>
        /// </summary>
        void RequestRefreshAfterDataModelBatchChange()
        {
            RequestRefresh();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines stable IDs for built-in settings menu actions. Extensions may use these IDs by convention, but
    ///         the registry does not enforce uniqueness.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         定义内置设置菜单操作的稳定 ID。扩展可按约定引用或复用这些 ID，但注册表不强制要求唯一。
    ///     </para>
    /// </summary>
    public static class ModSettingsStandardActionIds
    {
        /// <summary>
        ///     <para xml:lang="en">Identifies the action that resets a setting binding to its default value.</para>
        ///     <para xml:lang="zh-CN">标识将设置绑定重置为默认值的操作。</para>
        /// </summary>
        public const string ResetToDefault = "ritsulib.settings.resetDefault";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that copies a setting binding or list item value to the clipboard.</para>
        ///     <para xml:lang="zh-CN">标识将设置绑定或列表项的值复制到剪贴板的操作。</para>
        /// </summary>
        public const string Copy = "ritsulib.settings.copy";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that pastes a compatible clipboard value into a setting binding or list item.</para>
        ///     <para xml:lang="zh-CN">标识将兼容的剪贴板值粘贴到设置绑定或列表项的操作。</para>
        /// </summary>
        public const string Paste = "ritsulib.settings.paste";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that moves a list item up by one position.</para>
        ///     <para xml:lang="zh-CN">标识将列表项上移一位的操作。</para>
        /// </summary>
        public const string MoveUp = "ritsulib.settings.moveUp";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that moves a list item down by one position.</para>
        ///     <para xml:lang="zh-CN">标识将列表项下移一位的操作。</para>
        /// </summary>
        public const string MoveDown = "ritsulib.settings.moveDown";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that duplicates a list item.</para>
        ///     <para xml:lang="zh-CN">标识复制列表项的操作。</para>
        /// </summary>
        public const string Duplicate = "ritsulib.settings.duplicate";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that removes a list item.</para>
        ///     <para xml:lang="zh-CN">标识移除列表项的操作。</para>
        /// </summary>
        public const string Remove = "ritsulib.settings.remove";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that copies all supported setting values on a page to the clipboard.</para>
        ///     <para xml:lang="zh-CN">标识将页面中所有受支持的设置值复制到剪贴板的操作。</para>
        /// </summary>
        public const string PageCopy = "ritsulib.settings.page.copy";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that pastes compatible setting values from the clipboard into a page.</para>
        ///     <para xml:lang="zh-CN">标识将剪贴板中兼容的设置值批量粘贴到页面的操作。</para>
        /// </summary>
        public const string PagePaste = "ritsulib.settings.page.paste";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that resets all editable, resettable settings on a page to their defaults.</para>
        ///     <para xml:lang="zh-CN">标识将页面中所有可编辑且支持重置的设置恢复为默认值的操作。</para>
        /// </summary>
        public const string PageResetToDefault = "ritsulib.settings.page.resetDefault";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that copies all supported setting values in a section to the clipboard.</para>
        ///     <para xml:lang="zh-CN">标识将一个设置节中所有受支持的设置值复制到剪贴板的操作。</para>
        /// </summary>
        public const string SectionCopy = "ritsulib.settings.section.copy";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that pastes compatible setting values from the clipboard into a section.</para>
        ///     <para xml:lang="zh-CN">标识将剪贴板中兼容的设置值批量粘贴到设置节的操作。</para>
        /// </summary>
        public const string SectionPaste = "ritsulib.settings.section.paste";

        /// <summary>
        ///     <para xml:lang="en">Identifies the action that resets all editable, resettable settings in a section to their defaults.</para>
        ///     <para xml:lang="zh-CN">标识将设置节中所有可编辑且支持重置的设置恢复为默认值的操作。</para>
        /// </summary>
        public const string SectionResetToDefault = "ritsulib.settings.section.resetDefault";
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides the target page and host for a page-level settings UI action.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供页面级设置界面操作的目标页面与宿主。
    ///     </para>
    /// </summary>
    /// <param name="page">
    ///     <para xml:lang="en">The target settings page.</para>
    ///     <para xml:lang="zh-CN">目标设置页面。</para>
    /// </param>
    /// <param name="host">
    ///     <para xml:lang="en">The action host used for UI refresh and persistence operations.</para>
    ///     <para xml:lang="zh-CN">用于界面刷新与持久化操作的宿主。</para>
    /// </param>
    /// <exception cref="ArgumentNullException">
    ///     <para xml:lang="en"><paramref name="page" /> or <paramref name="host" /> is <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN"><paramref name="page" /> 或 <paramref name="host" /> 为 <see langword="null" />。</para>
    /// </exception>
    public sealed class ModSettingsPageUiContext(ModSettingsPage page, IModSettingsUiActionHost host)
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the settings page targeted by the action.</para>
        ///     <para xml:lang="zh-CN">获取操作指向的设置页面。</para>
        /// </summary>
        public ModSettingsPage Page { get; } = page ?? throw new ArgumentNullException(nameof(page));

        /// <summary>
        ///     <para xml:lang="en">Gets the action host used for UI refresh and persistence operations.</para>
        ///     <para xml:lang="zh-CN">获取用于界面刷新与持久化操作的宿主。</para>
        /// </summary>
        public IModSettingsUiActionHost Host { get; } = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides the target page, section, and host for a section-level settings UI action.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供设置节级界面操作的目标页面、设置节与宿主。
    ///     </para>
    /// </summary>
    /// <param name="page">
    ///     <para xml:lang="en">The page that owns the target section.</para>
    ///     <para xml:lang="zh-CN">目标设置节所属的页面。</para>
    /// </param>
    /// <param name="section">
    ///     <para xml:lang="en">The target settings section.</para>
    ///     <para xml:lang="zh-CN">目标设置节。</para>
    /// </param>
    /// <param name="host">
    ///     <para xml:lang="en">The action host used for UI refresh and persistence operations.</para>
    ///     <para xml:lang="zh-CN">用于界面刷新与持久化操作的宿主。</para>
    /// </param>
    /// <exception cref="ArgumentNullException">
    ///     <para xml:lang="en">
    ///         <paramref name="page" />, <paramref name="section" />, or <paramref name="host" /> is
    ///         <see langword="null" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <paramref name="page" />、<paramref name="section" /> 或 <paramref name="host" /> 为
    ///         <see langword="null" />。
    ///     </para>
    /// </exception>
    public sealed class ModSettingsSectionUiContext(
        ModSettingsPage page,
        ModSettingsSection section,
        IModSettingsUiActionHost host)
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the page that owns the target section.</para>
        ///     <para xml:lang="zh-CN">获取目标设置节所属的页面。</para>
        /// </summary>
        public ModSettingsPage Page { get; } = page ?? throw new ArgumentNullException(nameof(page));

        /// <summary>
        ///     <para xml:lang="en">Gets the settings section targeted by the action.</para>
        ///     <para xml:lang="zh-CN">获取操作指向的设置节。</para>
        /// </summary>
        public ModSettingsSection Section { get; } = section ?? throw new ArgumentNullException(nameof(section));

        /// <summary>
        ///     <para xml:lang="en">Gets the action host used for UI refresh and persistence operations.</para>
        ///     <para xml:lang="zh-CN">获取用于界面刷新与持久化操作的宿主。</para>
        /// </summary>
        public IModSettingsUiActionHost Host { get; } = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Specifies whether a clipboard operation covers only a binding's immediate value or also includes
    ///         supported nested structured data.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         指定剪贴板操作仅涵盖绑定的直接值，还是同时包含受支持的嵌套结构化数据。
    ///     </para>
    /// </summary>
    public enum ModSettingsClipboardScope
    {
        /// <summary>
        ///     <para xml:lang="en">Covers only the binding's immediate value.</para>
        ///     <para xml:lang="zh-CN">仅涵盖绑定的直接值。</para>
        /// </summary>
        Self = 0,

        /// <summary>
        ///     <para xml:lang="en">Includes supported nested structured data beneath the binding.</para>
        ///     <para xml:lang="zh-CN">包含绑定下受支持的嵌套结构化数据。</para>
        /// </summary>
        Subtree = 1,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Registers callbacks that append custom actions to menus for setting rows, list items, pages, and
    ///         sections.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         注册用于向设置行、列表项、页面与设置节菜单追加自定义操作的回调。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Registration is thread-safe. Each menu build invokes a snapshot of callbacks registered before the
    ///         build starts, so callbacks registered during an invocation take effect on subsequent builds. Exceptions
    ///         thrown by appenders propagate to the caller.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         注册过程是线程安全的。每次构建菜单时都会按构建开始前的回调快照依次调用，因此在回调执行期间新注册的回调
    ///         会从后续构建开始生效。追加回调抛出的异常会继续向调用方传播。
    ///     </para>
    /// </remarks>
    public static class ModSettingsUiActionRegistry
    {
        private static readonly ConcurrentDictionary<Type, BindingAppenderBag> BindingAppenders = new();
        private static readonly ConcurrentDictionary<Type, ListItemAppenderBag> ListItemAppenders = new();
        private static readonly PageAppenderBag PageAppenders = new();
        private static readonly SectionAppenderBag SectionAppenders = new();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a callback that appends menu actions for setting bindings whose exact value type is
        ///         <typeparamref name="TValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个回调，为值类型精确匹配 <typeparamref name="TValue" /> 的设置绑定追加菜单操作。
        ///     </para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The exact value type handled by the callback.</para>
        ///     <para xml:lang="zh-CN">回调处理的确切值类型。</para>
        /// </typeparam>
        /// <param name="append">
        ///     <para xml:lang="en">
        ///         The callback that receives the host, target binding, and mutable action list when a menu is built.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         构建菜单时接收宿主、目标绑定与可变操作列表的回调。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="append" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="append" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static void RegisterBindingActionAppender<TValue>(
            Action<IModSettingsUiActionHost, IModSettingsValueBinding<TValue>, List<ModSettingsMenuAction>> append)
        {
            ArgumentNullException.ThrowIfNull(append);
            BindingAppenders.GetOrAdd(typeof(TValue), _ => new()).Add(append);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a callback that appends menu actions for list rows whose exact item type is
        ///         <typeparamref name="TItem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个回调，为元素类型精确匹配 <typeparamref name="TItem" /> 的列表行追加菜单操作。
        ///     </para>
        /// </summary>
        /// <typeparam name="TItem">
        ///     <para xml:lang="en">The exact list item type handled by the callback.</para>
        ///     <para xml:lang="zh-CN">回调处理的确切列表元素类型。</para>
        /// </typeparam>
        /// <param name="append">
        ///     <para xml:lang="en">
        ///         The callback that receives the host, target item context, and mutable action list when a menu is
        ///         built.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         构建菜单时接收宿主、目标元素上下文与可变操作列表的回调。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="append" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="append" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static void RegisterListItemActionAppender<TItem>(
            Action<IModSettingsUiActionHost, ModSettingsListItemContext<TItem>, List<ModSettingsMenuAction>> append)
        {
            ArgumentNullException.ThrowIfNull(append);
            ListItemAppenders.GetOrAdd(typeof(TItem), _ => new()).Add(append);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a callback that appends page-level menu actions.</para>
        ///     <para xml:lang="zh-CN">注册用于追加页面级菜单操作的回调。</para>
        /// </summary>
        /// <param name="append">
        ///     <para xml:lang="en">
        ///         The callback that receives the host, target page context, and mutable action list when a menu is
        ///         built.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         构建菜单时接收宿主、目标页面上下文与可变操作列表的回调。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="append" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="append" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static void RegisterPageActionAppender(
            Action<IModSettingsUiActionHost, ModSettingsPageUiContext, List<ModSettingsMenuAction>> append)
        {
            ArgumentNullException.ThrowIfNull(append);
            PageAppenders.Add(append);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a callback that appends section-level menu actions.</para>
        ///     <para xml:lang="zh-CN">注册用于追加设置节级菜单操作的回调。</para>
        /// </summary>
        /// <param name="append">
        ///     <para xml:lang="en">
        ///         The callback that receives the host, target section context, and mutable action list when a menu is
        ///         built.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         构建菜单时接收宿主、目标设置节上下文与可变操作列表的回调。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="append" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="append" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static void RegisterSectionActionAppender(
            Action<IModSettingsUiActionHost, ModSettingsSectionUiContext, List<ModSettingsMenuAction>> append)
        {
            ArgumentNullException.ThrowIfNull(append);
            SectionAppenders.Add(append);
        }

        internal static void AppendBindingActions<TValue>(IModSettingsUiActionHost host,
            IModSettingsValueBinding<TValue> binding, List<ModSettingsMenuAction> list)
        {
            if (BindingAppenders.TryGetValue(typeof(TValue), out var bag))
                bag.Invoke(host, binding, list);
        }

        internal static bool HasBindingActionAppender<TValue>()
        {
            return BindingAppenders.ContainsKey(typeof(TValue));
        }

        internal static void AppendListItemActions<TItem>(IModSettingsUiActionHost host,
            ModSettingsListItemContext<TItem> itemContext, List<ModSettingsMenuAction> list)
        {
            if (ListItemAppenders.TryGetValue(typeof(TItem), out var bag))
                bag.Invoke(host, itemContext, list);
        }

        internal static void AppendPageActions(IModSettingsUiActionHost host, ModSettingsPageUiContext pageContext,
            List<ModSettingsMenuAction> list)
        {
            PageAppenders.Invoke(host, pageContext, list);
        }

        internal static void AppendSectionActions(IModSettingsUiActionHost host,
            ModSettingsSectionUiContext sectionContext,
            List<ModSettingsMenuAction> list)
        {
            SectionAppenders.Invoke(host, sectionContext, list);
        }

        private sealed class BindingAppenderBag
        {
            private readonly List<Delegate> _delegates = [];
            private readonly Lock _lock = new();

            public void Add<TValue>(
                Action<IModSettingsUiActionHost, IModSettingsValueBinding<TValue>, List<ModSettingsMenuAction>> d)
            {
                lock (_lock)
                {
                    _delegates.Add(d);
                }
            }

            public void Invoke<TValue>(IModSettingsUiActionHost host, IModSettingsValueBinding<TValue> binding,
                List<ModSettingsMenuAction> sink)
            {
                Delegate[] snapshot;
                lock (_lock)
                {
                    snapshot = [.. _delegates];
                }

                foreach (var d in snapshot)
                    ((Action<IModSettingsUiActionHost, IModSettingsValueBinding<TValue>, List<ModSettingsMenuAction>>)d)
                        (host, binding, sink);
            }
        }

        private sealed class ListItemAppenderBag
        {
            private readonly List<Delegate> _delegates = [];
            private readonly Lock _lock = new();

            public void Add<TItem>(
                Action<IModSettingsUiActionHost, ModSettingsListItemContext<TItem>, List<ModSettingsMenuAction>> d)
            {
                lock (_lock)
                {
                    _delegates.Add(d);
                }
            }

            public void Invoke<TItem>(IModSettingsUiActionHost host, ModSettingsListItemContext<TItem> itemContext,
                List<ModSettingsMenuAction> sink)
            {
                Delegate[] snapshot;
                lock (_lock)
                {
                    snapshot = [.. _delegates];
                }

                foreach (var d in snapshot)
                    ((Action<IModSettingsUiActionHost, ModSettingsListItemContext<TItem>, List<ModSettingsMenuAction>>)
                            d)
                        (host, itemContext, sink);
            }
        }

        private sealed class PageAppenderBag
        {
            private readonly
                List<Action<IModSettingsUiActionHost, ModSettingsPageUiContext, List<ModSettingsMenuAction>>>
                _delegates = [];

            private readonly Lock _lock = new();

            public void Add(Action<IModSettingsUiActionHost, ModSettingsPageUiContext, List<ModSettingsMenuAction>> d)
            {
                lock (_lock)
                {
                    _delegates.Add(d);
                }
            }

            public void Invoke(IModSettingsUiActionHost host, ModSettingsPageUiContext pageContext,
                List<ModSettingsMenuAction> sink)
            {
                Action<IModSettingsUiActionHost, ModSettingsPageUiContext, List<ModSettingsMenuAction>>[] snapshot;
                lock (_lock)
                {
                    snapshot = [.. _delegates];
                }

                foreach (var d in snapshot)
                    d(host, pageContext, sink);
            }
        }

        private sealed class SectionAppenderBag
        {
            private readonly List<Action<IModSettingsUiActionHost, ModSettingsSectionUiContext,
                    List<ModSettingsMenuAction>>>
                _delegates = [];

            private readonly Lock _lock = new();

            public void Add(
                Action<IModSettingsUiActionHost, ModSettingsSectionUiContext, List<ModSettingsMenuAction>> d)
            {
                lock (_lock)
                {
                    _delegates.Add(d);
                }
            }

            public void Invoke(IModSettingsUiActionHost host, ModSettingsSectionUiContext sectionContext,
                List<ModSettingsMenuAction> sink)
            {
                Action<IModSettingsUiActionHost, ModSettingsSectionUiContext,
                    List<ModSettingsMenuAction>>[] snapshot;
                lock (_lock)
                {
                    snapshot = [.. _delegates];
                }

                foreach (var d in snapshot)
                    d(host, sectionContext, sink);
            }
        }
    }
}
