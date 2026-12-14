using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Entry point for accessing and initializing model capability hosts attached to
    ///         <see cref="AbstractModel" /> instances.
    ///     </para>
    ///     <para xml:lang="zh-CN">访问并初始化附加到 <see cref="AbstractModel" /> 实例的模型能力宿主的入口。</para>
    /// </summary>
    public static class ModelCapabilities
    {
        private const string SavedDataKey = "model_capabilities";
        private static readonly Lock InitializationLock = new();
        private static readonly ModelSavedDataSlotKey SavedDataSlotKey = new(Const.ModId, SavedDataKey);
        private static readonly ConditionalWeakTable<AbstractModel, ModelCapabilitySet> Collections = [];
        private static ulong _everAttachedInterfaceMask;
        private static int _anyCapabilityEverAttached;

        internal static bool IsInitialized { get; private set; }

        internal static bool HasAnyAttachedCapabilities => Volatile.Read(ref _anyCapabilityEverAttached) != 0;

        internal static bool HasEverAttached(ModelCapabilityInterfaceFlags mask)
        {
            return (Volatile.Read(ref _everAttachedInterfaceMask) & (ulong)mask) != 0;
        }

        internal static void RecordAttachedCapabilities(ModelCapabilityInterfaceFlags mask)
        {
            if (Volatile.Read(ref _anyCapabilityEverAttached) == 0)
                Volatile.Write(ref _anyCapabilityEverAttached, 1);

            if (mask != ModelCapabilityInterfaceFlags.None)
                Interlocked.Or(ref _everAttachedInterfaceMask, (ulong)mask);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Initializes the built-in saved-data persistence slot for model capabilities. Safe to call multiple
        ///         times.
        ///     </para>
        ///     <para xml:lang="zh-CN">初始化模型能力内置的存档数据持久化槽位；可安全重复调用。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Call during mod initialization before model saved-data registration is finalized if capabilities will
        ///         be mutated or persisted.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果需要在运行时修改或持久化能力，请在模组初始化期间、模型存档数据注册定稿之前调用。
        ///     </para>
        /// </remarks>
        public static void EnsureInitialized()
        {
            lock (InitializationLock)
            {
                if (IsInitialized)
                    return;

                ModelSavedDataStore.For(Const.ModId).RegisterComputed<AbstractModel, ModelCapabilitySaveDocument>(
                    SavedDataKey,
                    Export,
                    Import,
                    () => new(),
                    new()
                    {
                        ClonePolicy = ModelSavedDataClonePolicy.Copy,
                        WritePolicy = ModelSavedDataWritePolicy.AlwaysWhenPresent,
                    });
                IsInitialized = true;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the <see cref="ModelCapabilitySet" /> attached to <paramref name="model" />, creating and
        ///         initializing an empty set on first access.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取附加到 <paramref name="model" /> 的 <see cref="ModelCapabilitySet" />；首次访问时会创建并初始化集合。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Reading an empty capability set does not register persistence or enable save extensions.
        ///         Mutating the set requires persistence registration before saved-data registration is finalized.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         读取空能力集合不会注册持久化或启用存档扩展。
        ///         修改能力集合时必须完成持久化注册，且注册应在模型存档数据注册定稿前进行。
        ///     </para>
        /// </remarks>
        /// <param name="model">
        ///     <para xml:lang="en">The model whose capability set should be retrieved.</para>
        ///     <para xml:lang="zh-CN">要获取能力集合的模型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutable <see cref="ModelCapabilitySet" /> associated with <paramref name="model" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="model" /> 关联的可变 <see cref="ModelCapabilitySet" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="model" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="model" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static ModelCapabilitySet Get(AbstractModel model)
        {
            ArgumentNullException.ThrowIfNull(model);
            return Collections.GetValue(model, CreateCollection);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to retrieve an existing capability set for <paramref name="model" /> without creating one.
        ///     </para>
        ///     <para xml:lang="zh-CN">尝试获取 <paramref name="model" /> 已有的能力集合，且不会创建新集合。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">The model to look up.</para>
        ///     <para xml:lang="zh-CN">要查询的模型。</para>
        /// </param>
        /// <param name="collection">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the existing
        ///         <see cref="ModelCapabilitySet" />; otherwise <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时包含已有的 <see cref="ModelCapabilitySet" />；否则为
        ///         <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a capability set already exists for <paramref name="model" />; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果 <paramref name="model" /> 已存在能力集合则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="model" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="model" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static bool TryGet(AbstractModel model, out ModelCapabilitySet collection)
        {
            ArgumentNullException.ThrowIfNull(model);
            return Collections.TryGetValue(model, out collection!);
        }

        internal static void MarkDirty(AbstractModel model)
        {
            if (Collections.TryGetValue(model, out var collection))
                collection.MarkDirtyFromHost();

            MarkSavedDataDirty(model);
        }

        internal static void MarkSavedDataDirty(AbstractModel model)
        {
            EnsureInitialized();

            ModelSavedDataRuntime.GetBag(model).Set(SavedDataSlotKey, new ModelCapabilitySaveDocument());
        }

        internal static void NotifyCloned(AbstractModel prototype, AbstractModel clone)
        {
            if (!TryGet(prototype, out var source))
                return;

            var target = Get(clone);
            source.CopyTo(target);
        }

        private static ModelCapabilitySet CreateCollection(AbstractModel model)
        {
            var collection = new ModelCapabilitySet(model);
            collection.Load(null);
            if (IsInitialized)
                ModelSavedDataRuntime.GetBag(model).Set(SavedDataSlotKey, new ModelCapabilitySaveDocument(), false);
            return collection;
        }

        private static ModelCapabilitySaveDocument? Export(AbstractModel model)
        {
            // ReSharper disable once InvertIf
            if (!TryGet(model, out var collection))
            {
                if (!ModelCapabilityDefaults.HasDefaultCapabilitySource(model))
                    return null;

                collection = Get(model);
            }

            return collection.ShouldSave() ? collection.Save() : null;
        }

        private static void Import(AbstractModel model, ModelCapabilitySaveDocument? document)
        {
            if (ModelCapabilityUpgradeReplayContext.TryDeferCardCapabilityImport(model, document))
                return;

            ImportImmediate(model, document);
        }

        internal static void ImportImmediate(AbstractModel model, ModelCapabilitySaveDocument? document)
        {
            var collection = Get(model);
            collection.Load(document);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Convenience extension methods for querying and mutating capabilities on <see cref="AbstractModel" />
    ///         instances.
    ///     </para>
    ///     <para xml:lang="zh-CN">用于查询和修改 <see cref="AbstractModel" /> 实例能力的便捷扩展方法。</para>
    /// </summary>
    public static class ModelCapabilityExtensions
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the capability set for <paramref name="model" />.</para>
        ///     <para xml:lang="zh-CN">获取 <paramref name="model" /> 的能力集合。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutable <see cref="ModelCapabilitySet" /> attached to <paramref name="model" />.</para>
        ///     <para xml:lang="zh-CN">附加到 <paramref name="model" /> 的可变 <see cref="ModelCapabilitySet" />。</para>
        /// </returns>
        public static ModelCapabilitySet Capabilities(this AbstractModel model)
        {
            return ModelCapabilities.Get(model);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the first attached capability of type <typeparamref name="TCapability" /> on
        ///         <paramref name="model" />, or <see langword="null" /> if none is attached.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="model" /> 上附加的第一个 <typeparamref name="TCapability" /> 类型能力；若未附加则返回
        ///         <see langword="null" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to retrieve.</para>
        ///     <para xml:lang="zh-CN">要获取的能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The first matching <typeparamref name="TCapability" />, or <see langword="null" /> when absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         第一个匹配的 <typeparamref name="TCapability" />；不存在时返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public static TCapability? Capability<TCapability>(this AbstractModel model)
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).Get<TCapability>();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to get the first attached capability of type <typeparamref name="TCapability" /> on
        ///         <paramref name="model" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试获取 <paramref name="model" /> 上附加的第一个 <typeparamref name="TCapability" /> 类型能力。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to retrieve.</para>
        ///     <para xml:lang="zh-CN">要获取的能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <param name="capability">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the matching capability; otherwise
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时包含匹配的能力；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a matching capability is attached; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若已附加匹配的能力则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGetCapability<TCapability>(this AbstractModel model, out TCapability capability)
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).TryGet(out capability);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies <paramref name="capability" /> to <paramref name="model" /> using the capability set's merge
        ///         rules.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用能力集合的合并规则将 <paramref name="capability" /> 应用到 <paramref name="model" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type being applied and returned.</para>
        ///     <para xml:lang="zh-CN">要应用并返回的能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <param name="capability">
        ///     <para xml:lang="en">The capability instance to apply.</para>
        ///     <para xml:lang="zh-CN">要应用的能力实例。</para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">Options controlling merging, subtractive merging, upgrade metadata, and extra context.</para>
        ///     <para xml:lang="zh-CN">控制合并、减法合并、升级标记及附加数据的选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resulting <typeparamref name="TCapability" /> after application or merging, or
        ///         <see langword="null" /> if the merge removed it or produced a different type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         应用或合并后得到的 <typeparamref name="TCapability" />；若合并导致移除或产生了其他类型，则返回
        ///         <see langword="null" />。
        ///     </para>
        /// </returns>
        public static TCapability? ApplyCapability<TCapability>(
            this AbstractModel model,
            TCapability capability,
            ApplyModelCapabilityOptions options = new())
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).Apply(capability, options);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds <paramref name="capability" /> to <paramref name="model" /> without subtractive merging.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <paramref name="capability" /> 添加到 <paramref name="model" />，不执行减法合并。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type being added and returned.</para>
        ///     <para xml:lang="zh-CN">要添加并返回的能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <param name="capability">
        ///     <para xml:lang="en">The capability instance to add.</para>
        ///     <para xml:lang="zh-CN">要添加的能力实例。</para>
        /// </param>
        /// <param name="allowMerge">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to let existing merge handlers absorb <paramref name="capability" />;
        ///         <see langword="false" /> to append it directly.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时允许现有合并处理程序吸收 <paramref name="capability" />；为
        ///         <see langword="false" /> 时直接追加。
        ///     </para>
        /// </param>
        /// <param name="isUpgrade">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when adding this capability as part of an owner upgrade; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将此能力作为所属模型升级的一部分添加时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resulting <typeparamref name="TCapability" />, or <see langword="null" /> if merging removed it
        ///         or produced a different type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         最终得到的 <typeparamref name="TCapability" />；若合并导致移除或产生了其他类型，则返回
        ///         <see langword="null" />。
        ///     </para>
        /// </returns>
        public static TCapability? AddCapability<TCapability>(
            this AbstractModel model,
            TCapability capability,
            bool allowMerge = true,
            bool isUpgrade = false)
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).Add(capability, allowMerge, isUpgrade);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies <paramref name="capability" /> as a subtractive merge against existing capabilities on
        ///         <paramref name="model" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <paramref name="capability" /> 作为减法合并应用到 <paramref name="model" /> 上的已有能力。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type being subtracted and returned.</para>
        ///     <para xml:lang="zh-CN">要减去并返回的能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <param name="capability">
        ///     <para xml:lang="en">
        ///         The capability delta to subtract via
        ///         <see cref="IModelCapabilityMergeHandler.TrySubtractiveMergeWith" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="IModelCapabilityMergeHandler.TrySubtractiveMergeWith" /> 减去的能力差量。
        ///     </para>
        /// </param>
        /// <param name="isUpgrade">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when performing this subtraction as part of an owner upgrade; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将此减法操作作为所属模型升级的一部分执行时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The remaining <typeparamref name="TCapability" /> after subtraction, or <see langword="null" /> if
        ///         nothing matched, the capability was removed, or the result has a different type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         减法合并后剩余的 <typeparamref name="TCapability" />；若无匹配项、能力被移除或结果类型不同，则返回
        ///         <see langword="null" />。
        ///     </para>
        /// </returns>
        public static TCapability? SubtractCapability<TCapability>(
            this AbstractModel model,
            TCapability capability,
            bool isUpgrade = false)
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).Subtract(capability, isUpgrade) as TCapability;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the first existing <typeparamref name="TCapability" /> on <paramref name="model" />, or
        ///         creates one with <paramref name="factory" /> and applies it.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="model" /> 上已有的第一个 <typeparamref name="TCapability" />；若不存在，则调用
        ///         <paramref name="factory" /> 创建并应用。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to retrieve or create.</para>
        ///     <para xml:lang="zh-CN">要获取或创建的能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">
        ///         Factory invoked only when no <typeparamref name="TCapability" /> is currently attached.
        ///     </para>
        ///     <para xml:lang="zh-CN">仅在当前未附加 <typeparamref name="TCapability" /> 时调用的工厂委托。</para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">Application options used when applying the newly created capability.</para>
        ///     <para xml:lang="zh-CN">应用新创建能力时使用的选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing or newly applied <typeparamref name="TCapability" />.</para>
        ///     <para xml:lang="zh-CN">已有的或新应用的 <typeparamref name="TCapability" />。</para>
        /// </returns>
        public static TCapability GetOrAddCapability<TCapability>(
            this AbstractModel model,
            Func<TCapability> factory,
            ApplyModelCapabilityOptions options = new())
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).GetOrAdd(factory, options);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the first existing <typeparamref name="TCapability" /> on <paramref name="model" />, or
        ///         creates and applies a registered instance through <see cref="ModelCapabilityRegistry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="model" /> 上已有的第一个 <typeparamref name="TCapability" />；若不存在，则通过
        ///         <see cref="ModelCapabilityRegistry" /> 创建并应用已注册实例。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The registered capability type to retrieve or create.</para>
        ///     <para xml:lang="zh-CN">要获取或创建的已注册能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">Application options used when applying the newly created capability.</para>
        ///     <para xml:lang="zh-CN">应用新创建能力时使用的选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing or newly created <typeparamref name="TCapability" />.</para>
        ///     <para xml:lang="zh-CN">已有的或新创建的 <typeparamref name="TCapability" />。</para>
        /// </returns>
        public static TCapability GetOrCreateCapability<TCapability>(
            this AbstractModel model,
            ApplyModelCapabilityOptions options = new())
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).GetOrCreate<TCapability>(options);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns an existing <typeparamref name="TCapability" /> on <paramref name="model" />, or creates and
        ///         applies a registered instance as part of an owner upgrade.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="model" /> 上已有的 <typeparamref name="TCapability" />；若不存在，则创建已注册实例并将其作为所属模型升级的一部分应用。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The registered capability type to retrieve or create.</para>
        ///     <para xml:lang="zh-CN">要获取或创建的已注册能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <param name="allowMerge">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to allow merging when applying the newly created capability; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         应用新创建能力时是否允许合并；为 <see langword="true" /> 表示允许，否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing or newly created <typeparamref name="TCapability" />.</para>
        ///     <para xml:lang="zh-CN">已有的或新创建的 <typeparamref name="TCapability" />。</para>
        /// </returns>
        public static TCapability GetOrCreateUpgradeCapability<TCapability>(
            this AbstractModel model,
            bool allowMerge = true)
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).GetOrCreateUpgrade<TCapability>(allowMerge);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a registered <typeparamref name="TCapability" /> through
        ///         <see cref="ModelCapabilityRegistry" /> and applies it to <paramref name="model" /> as part of an owner
        ///         upgrade.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="ModelCapabilityRegistry" /> 创建已注册的 <typeparamref name="TCapability" />，并将其作为所属模型升级的一部分应用到
        ///         <paramref name="model" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The registered capability type to create and apply.</para>
        ///     <para xml:lang="zh-CN">要创建并应用的已注册能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <param name="allowMerge">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to allow merging with an existing capability; <see langword="false" /> to
        ///         attach it directly.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时允许与已有能力合并；为 <see langword="false" /> 时直接附加。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resulting <typeparamref name="TCapability" />, or <see langword="null" /> if merging removed it
        ///         or produced a different type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         最终得到的 <typeparamref name="TCapability" />；若合并导致移除或产生了其他类型，则返回
        ///         <see langword="null" />。
        ///     </para>
        /// </returns>
        public static TCapability? AddUpgradeCapability<TCapability>(
            this AbstractModel model,
            bool allowMerge = true)
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).AddUpgrade<TCapability>(allowMerge);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes and detaches the first attached capability of type <typeparamref name="TCapability" /> from
        ///         <paramref name="model" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 <paramref name="model" /> 移除并分离第一个已附加的 <typeparamref name="TCapability" /> 类型能力。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to remove.</para>
        ///     <para xml:lang="zh-CN">要移除的能力类型。</para>
        /// </typeparam>
        /// <param name="model">
        ///     <para xml:lang="en">The target model instance.</para>
        ///     <para xml:lang="zh-CN">目标模型实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The removed <typeparamref name="TCapability" />, or <see langword="null" /> if no matching capability
        ///         was attached.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         被移除的 <typeparamref name="TCapability" />；若未附加匹配能力则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public static TCapability? RemoveCapability<TCapability>(this AbstractModel model)
            where TCapability : class, IModelCapability
        {
            return ModelCapabilities.Get(model).Remove<TCapability>();
        }
    }
}
