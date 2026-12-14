using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Provides a per-mod registry for model-saved-data slots.</para>
    ///     <para xml:lang="zh-CN">提供按模组划分的模型保存数据槽位注册表。</para>
    /// </summary>
    public sealed class ModelSavedDataStore
    {
        private static readonly Lock StoresLock = new();

        private static readonly Dictionary<string, ModelSavedDataStore> Stores =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, IModelSavedDataSlot> _slots =
            new(StringComparer.OrdinalIgnoreCase);

        private ModelSavedDataStore(string modId)
        {
            ModId = modId;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the ID of the mod that owns this store.</para>
        ///     <para xml:lang="zh-CN">获取拥有此存储的模组 ID。</para>
        /// </summary>
        public string ModId { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the process-wide store for <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">获取 <paramref name="modId" /> 的进程级存储。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Non-blank mod identifier matched case-insensitively.</para>
        ///     <para xml:lang="zh-CN">不区分大小写匹配的非空白模组 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The singleton <see cref="ModelSavedDataStore" /> associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的单例 <see cref="ModelSavedDataStore" />。</para>
        /// </returns>
        public static ModelSavedDataStore For(string modId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            lock (StoresLock)
            {
                if (Stores.TryGetValue(modId, out var store))
                    return store;

                store = new(modId);
                Stores[modId] = store;
                return store;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Registers saved data attached to mutable model instances.</para>
        ///     <para xml:lang="zh-CN">注册附加到可变模型实例的保存数据。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Model type whose mutable instances hold this slot.</para>
        ///     <para xml:lang="zh-CN">持有此槽位数据的可变模型类型。</para>
        /// </typeparam>
        /// <typeparam name="TPayload">
        ///     <para xml:lang="en">Serializable payload type stored in the slot.</para>
        ///     <para xml:lang="zh-CN">槽位中存储的可序列化载荷类型。</para>
        /// </typeparam>
        /// <param name="key">
        ///     <para xml:lang="en">Unique slot key within this mod store.</para>
        ///     <para xml:lang="zh-CN">在此模组存储内唯一的槽位键。</para>
        /// </param>
        /// <param name="defaultFactory">
        ///     <para xml:lang="en">
        ///         Optional factory producing default payload instances; when <see langword="null" />, uses the
        ///         parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于创建默认载荷实例的可选工厂委托；为 <see langword="null" /> 时使用无参构造函数。
        ///     </para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">Optional persistence, cloning, and migration configuration for this slot.</para>
        ///     <para xml:lang="zh-CN">此槽位可选的持久化、复制与迁移配置。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Typed handle for reading and mutating values in the registered slot.</para>
        ///     <para xml:lang="zh-CN">用于读写已注册槽位数据的类型化句柄。</para>
        /// </returns>
        public ModelSavedData<TTarget, TPayload> Register<TTarget, TPayload>(
            string key,
            Func<TPayload>? defaultFactory = null,
            ModelSavedDataOptions? options = null)
            where TTarget : AbstractModel
            where TPayload : class, new()
        {
            var slot = new StoredModelSavedDataSlot<TTarget, TPayload>(ModId, key, defaultFactory, options);
            RegisterSlot(slot);
            return new(slot);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers computed saved data whose value is exported from and imported into the model directly.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册直接从模型导出值并将值导入模型的计算型保存数据。
        ///     </para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Model type whose state is exported and imported.</para>
        ///     <para xml:lang="zh-CN">要导出与导入状态的模型类型。</para>
        /// </typeparam>
        /// <typeparam name="TPayload">
        ///     <para xml:lang="en">Serializable payload type representing the computed state.</para>
        ///     <para xml:lang="zh-CN">表示计算状态的可序列化载荷类型。</para>
        /// </typeparam>
        /// <param name="key">
        ///     <para xml:lang="en">Unique slot key within this mod store.</para>
        ///     <para xml:lang="zh-CN">在此模组存储内唯一的槽位键。</para>
        /// </param>
        /// <param name="exporter">
        ///     <para xml:lang="en">Callback that reads the current payload to save from a model, or returns <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">从模型读取待保存载荷的回调，无数据可保存时返回 <see langword="null" />。</para>
        /// </param>
        /// <param name="importer">
        ///     <para xml:lang="en">Callback that applies a loaded payload (or <see langword="null" />) back onto a model.</para>
        ///     <para xml:lang="zh-CN">将读取到的载荷（或 <see langword="null" />）应用回模型的回调。</para>
        /// </param>
        /// <param name="defaultFactory">
        ///     <para xml:lang="en">
        ///         Optional factory producing default payload instances for comparison; when <see langword="null" />, uses
        ///         the parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于默认值比较的可选默认载荷工厂委托；为 <see langword="null" /> 时使用无参构造函数。
        ///     </para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">Optional persistence, cloning, and migration configuration for this slot.</para>
        ///     <para xml:lang="zh-CN">此槽位可选的持久化、复制与迁移配置。</para>
        /// </param>
        public void RegisterComputed<TTarget, TPayload>(
            string key,
            Func<TTarget, TPayload?> exporter,
            Action<TTarget, TPayload?> importer,
            Func<TPayload>? defaultFactory = null,
            ModelSavedDataOptions? options = null)
            where TTarget : AbstractModel
            where TPayload : class, new()
        {
            ArgumentNullException.ThrowIfNull(exporter);
            ArgumentNullException.ThrowIfNull(importer);

            RegisterSlot(new ComputedModelSavedDataSlot<TTarget, TPayload>(
                ModId,
                key,
                exporter,
                importer,
                defaultFactory,
                options));
        }

        private void RegisterSlot(IModelSavedDataSlot slot)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(slot.Key);
            lock (_slots)
            {
                if (_slots.ContainsKey(slot.Key))
                    throw new InvalidOperationException(
                        $"ModelSavedData key is already registered: {ModId}::{slot.Key}");

                ModelSavedDataRegistry.Register(slot);
                _slots.Add(slot.Key, slot);
            }
        }
    }
}
