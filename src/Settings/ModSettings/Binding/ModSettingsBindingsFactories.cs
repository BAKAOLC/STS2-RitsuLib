using System.Text.Json;
using STS2RitsuLib.Utils.Persistence;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Creates settings value bindings and composes their persistence, default-value, projection, and structured
    ///         data decorators.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         创建设置值绑定，并组合其持久化、默认值、投影与结构化数据装饰器。
    ///     </para>
    /// </summary>
    public static class ModSettingsBindings
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a data-store binding that reads and writes a value within a persisted
        ///         <typeparamref name="TModel" /> using an explicit <see cref="SaveScope" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建数据存储绑定，通过显式 <see cref="SaveScope" /> 读写持久化
        ///         <typeparamref name="TModel" /> 中的值。
        ///     </para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">The persisted settings model type.</para>
        ///     <para xml:lang="zh-CN">持久化设置模型类型。</para>
        /// </typeparam>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The setting value type read from and written to the model.</para>
        ///     <para xml:lang="zh-CN">从模型读取并写回模型的设置值类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">The ID of the mod that owns the persisted model.</para>
        ///     <para xml:lang="zh-CN">拥有该持久化模型的模组 ID。</para>
        /// </param>
        /// <param name="dataKey">
        ///     <para xml:lang="en">The data key that identifies the persisted model in the mod's data store.</para>
        ///     <para xml:lang="zh-CN">在模组数据存储中标识该持久化模型的数据键。</para>
        /// </param>
        /// <param name="scope">
        ///     <para xml:lang="en">The save scope of the backing data-store entry.</para>
        ///     <para xml:lang="zh-CN">底层数据存储条目的保存作用域。</para>
        /// </param>
        /// <param name="getter">
        ///     <para xml:lang="en">The delegate that reads the setting value from the model.</para>
        ///     <para xml:lang="zh-CN">从模型读取设置值的委托。</para>
        /// </param>
        /// <param name="setter">
        ///     <para xml:lang="en">The delegate that writes the updated setting value into the model.</para>
        ///     <para xml:lang="zh-CN">将更新后的设置值写入模型的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new data-store value binding for the specified model entry.</para>
        ///     <para xml:lang="zh-CN">针对指定模型条目的新数据存储值绑定。</para>
        /// </returns>
        public static ModSettingsValueBinding<TModel, TValue> Create<TModel, TValue>(
            string modId,
            string dataKey,
            SaveScope scope,
            Func<TModel, TValue> getter,
            Action<TModel, TValue> setter)
            where TModel : class, new()
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(dataKey);
            ArgumentNullException.ThrowIfNull(getter);
            ArgumentNullException.ThrowIfNull(setter);
            return new(modId, dataKey, scope, getter, setter);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a data-store binding in <see cref="SaveScope.Global" />.</para>
        ///     <para xml:lang="zh-CN">创建使用 <see cref="SaveScope.Global" /> 的数据存储绑定。</para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">The persisted settings model type.</para>
        ///     <para xml:lang="zh-CN">持久化设置模型类型。</para>
        /// </typeparam>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The setting value type read from and written to the model.</para>
        ///     <para xml:lang="zh-CN">从模型读取并写回模型的设置值类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">The ID of the mod that owns the persisted model.</para>
        ///     <para xml:lang="zh-CN">拥有该持久化模型的模组 ID。</para>
        /// </param>
        /// <param name="dataKey">
        ///     <para xml:lang="en">The data key that identifies the persisted model in the mod's data store.</para>
        ///     <para xml:lang="zh-CN">在模组数据存储中标识该持久化模型的数据键。</para>
        /// </param>
        /// <param name="getter">
        ///     <para xml:lang="en">The delegate that reads the setting value from the model.</para>
        ///     <para xml:lang="zh-CN">从模型读取设置值的委托。</para>
        /// </param>
        /// <param name="setter">
        ///     <para xml:lang="en">The delegate that writes the updated setting value into the model.</para>
        ///     <para xml:lang="zh-CN">将更新后的设置值写入模型的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new global-scoped data-store value binding.</para>
        ///     <para xml:lang="zh-CN">新的全局作用域数据存储值绑定。</para>
        /// </returns>
        public static ModSettingsValueBinding<TModel, TValue> Global<TModel, TValue>(
            string modId,
            string dataKey,
            Func<TModel, TValue> getter,
            Action<TModel, TValue> setter)
            where TModel : class, new()
        {
            return Create(modId, dataKey, SaveScope.Global, getter, setter);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a data-store binding in <see cref="SaveScope.Profile" />.</para>
        ///     <para xml:lang="zh-CN">创建使用 <see cref="SaveScope.Profile" /> 的数据存储绑定。</para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">The persisted settings model type.</para>
        ///     <para xml:lang="zh-CN">持久化设置模型类型。</para>
        /// </typeparam>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The setting value type read from and written to the model.</para>
        ///     <para xml:lang="zh-CN">从模型读取并写回模型的设置值类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">The ID of the mod that owns the persisted model.</para>
        ///     <para xml:lang="zh-CN">拥有该持久化模型的模组 ID。</para>
        /// </param>
        /// <param name="dataKey">
        ///     <para xml:lang="en">The data key that identifies the persisted model in the mod's data store.</para>
        ///     <para xml:lang="zh-CN">在模组数据存储中标识该持久化模型的数据键。</para>
        /// </param>
        /// <param name="getter">
        ///     <para xml:lang="en">The delegate that reads the setting value from the model.</para>
        ///     <para xml:lang="zh-CN">从模型读取设置值的委托。</para>
        /// </param>
        /// <param name="setter">
        ///     <para xml:lang="en">The delegate that writes the updated setting value into the model.</para>
        ///     <para xml:lang="zh-CN">将更新后的设置值写入模型的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new profile-scoped data-store value binding.</para>
        ///     <para xml:lang="zh-CN">新的档案作用域数据存储值绑定。</para>
        /// </returns>
        public static ModSettingsValueBinding<TModel, TValue> Profile<TModel, TValue>(
            string modId,
            string dataKey,
            Func<TModel, TValue> getter,
            Action<TModel, TValue> setter)
            where TModel : class, new()
        {
            return Create(modId, dataKey, SaveScope.Profile, getter, setter);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a non-persisted in-memory binding for previews, tests, or transient UI.
        ///     </para>
        ///     <para xml:lang="zh-CN">为预览、测试或临时界面创建不持久化的内存绑定。</para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The setting value type.</para>
        ///     <para xml:lang="zh-CN">设置值类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">The logical owning mod ID used for UI identity.</para>
        ///     <para xml:lang="zh-CN">用于界面标识的逻辑所属模组 ID。</para>
        /// </param>
        /// <param name="dataKey">
        ///     <para xml:lang="en">The logical data key used for UI identity.</para>
        ///     <para xml:lang="zh-CN">用于界面标识的逻辑数据键。</para>
        /// </param>
        /// <param name="initialValue">
        ///     <para xml:lang="en">The initial value, which also serves as the source for future default-value clones.</para>
        ///     <para xml:lang="zh-CN">初始值，同时作为后续创建默认值副本的来源。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new transient in-memory value binding.</para>
        ///     <para xml:lang="zh-CN">新的瞬时内存值绑定。</para>
        /// </returns>
        public static InMemoryModSettingsValueBinding<TValue> InMemory<TValue>(
            string modId,
            string dataKey,
            TValue initialValue)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(dataKey);
            return new(modId, dataKey, initialValue);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a value binding backed by caller-provided read, write, and save callbacks, such as for legacy
        ///         configurations or external persistence. The default scope is <see cref="SaveScope.Global" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建由调用方提供的读取、写入和保存回调支持的值绑定，可用于旧版配置或外部持久化。
        ///         默认作用域为 <see cref="SaveScope.Global" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The setting value type.</para>
        ///     <para xml:lang="zh-CN">设置值类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">The ID of the mod that owns the setting.</para>
        ///     <para xml:lang="zh-CN">拥有该设置的模组 ID。</para>
        /// </param>
        /// <param name="dataKey">
        ///     <para xml:lang="en">The stable key that identifies the setting within the mod.</para>
        ///     <para xml:lang="zh-CN">在模组内标识该设置的稳定键。</para>
        /// </param>
        /// <param name="read">
        ///     <para xml:lang="en">The callback that reads the current setting value.</para>
        ///     <para xml:lang="zh-CN">读取当前设置值的回调。</para>
        /// </param>
        /// <param name="write">
        ///     <para xml:lang="en">The callback that writes an updated setting value.</para>
        ///     <para xml:lang="zh-CN">写入更新后设置值的回调。</para>
        /// </param>
        /// <param name="save">
        ///     <para xml:lang="en">The callback that persists the current setting state.</para>
        ///     <para xml:lang="zh-CN">持久化当前设置状态的回调。</para>
        /// </param>
        /// <param name="scope">
        ///     <para xml:lang="en">The save scope represented by the binding. Defaults to <see cref="SaveScope.Global" />.</para>
        ///     <para xml:lang="zh-CN">该绑定表示的保存作用域；默认为 <see cref="SaveScope.Global" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new callback-backed value binding.</para>
        ///     <para xml:lang="zh-CN">新的回调式值绑定。</para>
        /// </returns>
        public static ModSettingsCallbackValueBinding<TValue> Callback<TValue>(
            string modId,
            string dataKey,
            Func<TValue> read,
            Action<TValue> write,
            Action save,
            SaveScope scope = SaveScope.Global)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(dataKey);
            ArgumentNullException.ThrowIfNull(read);
            ArgumentNullException.ThrowIfNull(write);
            ArgumentNullException.ThrowIfNull(save);

            return new(modId, dataKey, scope, read, write, save);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Wraps a binding with a structured value adapter used by cloning and clipboard operations.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用结构化值适配器包装绑定，供克隆与剪贴板操作使用。</para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The bound value type.</para>
        ///     <para xml:lang="zh-CN">绑定值类型。</para>
        /// </typeparam>
        /// <param name="inner">
        ///     <para xml:lang="en">The binding to wrap.</para>
        ///     <para xml:lang="zh-CN">要包装的绑定。</para>
        /// </param>
        /// <param name="adapter">
        ///     <para xml:lang="en">The structured value adapter used for cloning, serialization, and clipboard operations.</para>
        ///     <para xml:lang="zh-CN">用于克隆、序列化与剪贴板操作的结构化值适配器。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A structured value binding that delegates storage operations to <paramref name="inner" />.</para>
        ///     <para xml:lang="zh-CN">将存储操作委托给 <paramref name="inner" /> 的结构化值绑定。</para>
        /// </returns>
        public static StructuredModSettingsValueBinding<TValue> WithAdapter<TValue>(
            IModSettingsValueBinding<TValue> inner,
            IStructuredModSettingsValueAdapter<TValue> adapter)
        {
            ArgumentNullException.ThrowIfNull(inner);
            ArgumentNullException.ThrowIfNull(adapter);
            return new(inner, adapter);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Wraps a binding with a default-value factory for reset operations and, when needed, a structured value
        ///         adapter.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用供重置操作使用的默认值工厂包装绑定，并可在需要时提供结构化值适配器。
        ///     </para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The bound value type.</para>
        ///     <para xml:lang="zh-CN">绑定值类型。</para>
        /// </typeparam>
        /// <param name="inner">
        ///     <para xml:lang="en">The binding to wrap.</para>
        ///     <para xml:lang="zh-CN">要包装的绑定。</para>
        /// </param>
        /// <param name="defaultValueFactory">
        ///     <para xml:lang="en">The factory invoked to create a fresh default value for each reset operation.</para>
        ///     <para xml:lang="zh-CN">在每次重置操作时调用、用于创建新默认值的工厂委托。</para>
        /// </param>
        /// <param name="adapter">
        ///     <para xml:lang="en">
        ///         An optional fallback structured adapter used when <paramref name="inner" /> does not already expose
        ///         one; defaults to the built-in JSON adapter when omitted.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="inner" /> 尚未提供结构化适配器时使用的可选回退适配器；省略时默认使用内置 JSON 适配器。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A value binding with reset-to-default support.</para>
        ///     <para xml:lang="zh-CN">支持恢复默认值的值绑定。</para>
        /// </returns>
        public static DefaultModSettingsValueBinding<TValue> WithDefault<TValue>(
            IModSettingsValueBinding<TValue> inner,
            Func<TValue> defaultValueFactory,
            IStructuredModSettingsValueAdapter<TValue>? adapter = null)
        {
            ArgumentNullException.ThrowIfNull(inner);
            ArgumentNullException.ThrowIfNull(defaultValueFactory);
            return new(inner, defaultValueFactory, adapter);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a child binding that projects one value from a parent binding and writes changes back through
        ///         a caller-provided transformation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建从父绑定投影单个值的子绑定，并通过调用方提供的转换将更改写回父绑定。
        ///     </para>
        /// </summary>
        /// <typeparam name="TSource">
        ///     <para xml:lang="en">The parent binding's value type.</para>
        ///     <para xml:lang="zh-CN">父绑定的值类型。</para>
        /// </typeparam>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The projected child value type.</para>
        ///     <para xml:lang="zh-CN">投影后的子值类型。</para>
        /// </typeparam>
        /// <param name="parent">
        ///     <para xml:lang="en">The parent binding whose value is projected.</para>
        ///     <para xml:lang="zh-CN">被投影其值的父绑定。</para>
        /// </param>
        /// <param name="dataKey">
        ///     <para xml:lang="en">The optional child segment appended to the parent binding's data key.</para>
        ///     <para xml:lang="zh-CN">追加到父绑定数据键末尾的可选子片段。</para>
        /// </param>
        /// <param name="getter">
        ///     <para xml:lang="en">The delegate that extracts the projected value from the parent value.</para>
        ///     <para xml:lang="zh-CN">从父值中提取投影值的委托。</para>
        /// </param>
        /// <param name="setter">
        ///     <para xml:lang="en">The delegate that combines the current parent value and a new child value into an updated parent value.</para>
        ///     <para xml:lang="zh-CN">将当前父值与新的子值组合为更新后父值的委托。</para>
        /// </param>
        /// <param name="adapter">
        ///     <para xml:lang="en">
        ///         An optional structured adapter for the projected value type; defaults to the built-in JSON adapter
        ///         when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         投影值类型的可选结构化适配器；为 <see langword="null" /> 时默认使用内置 JSON 适配器。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A projected child value binding backed by <paramref name="parent" />.</para>
        ///     <para xml:lang="zh-CN">以 <paramref name="parent" /> 为底层来源的投影子值绑定。</para>
        /// </returns>
        public static ProjectedModSettingsValueBinding<TSource, TValue> Project<TSource, TValue>(
            IModSettingsValueBinding<TSource> parent,
            string dataKey,
            Func<TSource, TValue> getter,
            Func<TSource, TValue, TSource> setter,
            IStructuredModSettingsValueAdapter<TValue>? adapter = null)
        {
            ArgumentNullException.ThrowIfNull(parent);
            ArgumentNullException.ThrowIfNull(getter);
            ArgumentNullException.ThrowIfNull(setter);
            return new(parent, dataKey, getter, setter, adapter);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Creates the built-in structured value adapters used for cloning, serialization, and clipboard operations.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         创建用于克隆、序列化与剪贴板操作的内置结构化值适配器。
    ///     </para>
    /// </summary>
    public static class ModSettingsStructuredData
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a JSON adapter using optional custom <see cref="JsonSerializerOptions" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建使用可选自定义 <see cref="JsonSerializerOptions" /> 的 JSON 适配器。
        ///     </para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The structured setting value type.</para>
        ///     <para xml:lang="zh-CN">结构化设置值类型。</para>
        /// </typeparam>
        /// <param name="options">
        ///     <para xml:lang="en">
        ///         Optional JSON serialization options; uses <see cref="JsonSerializer" /> defaults when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的 JSON 序列化选项；为 <see langword="null" /> 时使用 <see cref="JsonSerializer" /> 的默认选项。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A JSON-backed structured value adapter for <typeparamref name="TValue" />.</para>
        ///     <para xml:lang="zh-CN">用于 <typeparamref name="TValue" /> 的 JSON 结构化值适配器。</para>
        /// </returns>
        public static IStructuredModSettingsValueAdapter<TValue> Json<TValue>(JsonSerializerOptions? options = null)
        {
            return new JsonStructuredValueAdapter<TValue>(options);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a list adapter. Cloning uses <paramref name="itemAdapter" /> for each item when supplied;
        ///         otherwise, it performs one JSON round trip for the entire list.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建列表适配器。提供 <paramref name="itemAdapter" /> 时逐项克隆；否则对整个列表执行一次
        ///         JSON 往返。
        ///     </para>
        /// </summary>
        /// <typeparam name="TItem">
        ///     <para xml:lang="en">The list element type.</para>
        ///     <para xml:lang="zh-CN">列表元素类型。</para>
        /// </typeparam>
        /// <param name="itemAdapter">
        ///     <para xml:lang="en">
        ///         An optional element adapter used to clone each list item individually; when <see langword="null" />,
        ///         cloning serializes and deserializes the list as JSON.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于逐项克隆列表元素的可选元素适配器；为 <see langword="null" /> 时，克隆将对整个列表执行 JSON 序列化与反序列化。
        ///     </para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">
        ///         Optional JSON serialization options used for list serialization, deserialization, and fallback
        ///         cloning.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于列表序列化、反序列化及回退克隆的可选 JSON 序列化选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A structured value adapter for lists of <typeparamref name="TItem" />.</para>
        ///     <para xml:lang="zh-CN">用于 <typeparamref name="TItem" /> 列表的结构化值适配器。</para>
        /// </returns>
        public static IStructuredModSettingsValueAdapter<List<TItem>> List<TItem>(
            IStructuredModSettingsValueAdapter<TItem>? itemAdapter = null,
            JsonSerializerOptions? options = null)
        {
            return new ListStructuredValueAdapter<TItem>(itemAdapter, options);
        }
    }
}
