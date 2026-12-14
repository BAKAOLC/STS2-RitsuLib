using System.Collections.ObjectModel;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Mutable list used while assembling a model's default capabilities.</para>
    ///     <para xml:lang="zh-CN">组装模型默认能力时使用的可变列表。</para>
    /// </summary>
    public sealed class ModelCapabilityList
    {
        private readonly List<IModelCapability> _capabilities = [];
        private ReadOnlyCollection<IModelCapability>? _readOnlyCapabilities;

        /// <summary>
        ///     <para xml:lang="en">Read-only view of all capabilities in default execution order.</para>
        ///     <para xml:lang="zh-CN">按默认执行顺序排列的所有能力的只读视图。</para>
        /// </summary>
        public IReadOnlyList<IModelCapability> All => _readOnlyCapabilities ??= _capabilities.AsReadOnly();

        /// <summary>
        ///     <para xml:lang="en">Number of capabilities currently in the list.</para>
        ///     <para xml:lang="zh-CN">列表中的当前能力数量。</para>
        /// </summary>
        public int Count => _capabilities.Count;

        /// <summary>
        ///     <para xml:lang="en">Adds an already-created capability instance to the end of the list.</para>
        ///     <para xml:lang="zh-CN">将已创建的能力实例添加到列表末尾。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Use this overload for plain, non-model-backed <see cref="IModelCapability" /> implementations or
        ///         for instances that already came from <see cref="ModelCapabilityRegistry" />. Do not call constructors
        ///         for types inheriting <see cref="ModelCapability" /> here; register the type with
        ///         <c>RegisterModelCapability</c> and add it with <see cref="Add{TCapability}()" /> or
        ///         <see cref="Add(Type)" /> so creation goes through <see cref="ModelDb" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此重载用于普通的非模型化 <see cref="IModelCapability" /> 实现，或已由
        ///         <see cref="ModelCapabilityRegistry" /> 创建的实例。不要在此处直接构造继承
        ///         <see cref="ModelCapability" /> 的类型；应先使用
        ///         <c>RegisterModelCapability</c> 注册类型，再通过 <see cref="Add{TCapability}()" /> 或
        ///         <see cref="Add(Type)" /> 添加，使创建流程经过 <see cref="ModelDb" />。
        ///     </para>
        /// </remarks>
        /// <param name="capability">
        ///     <para xml:lang="en">Unattached capability instance to append.</para>
        ///     <para xml:lang="zh-CN">要追加的未附加能力实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The added <paramref name="capability" /> instance.</para>
        ///     <para xml:lang="zh-CN">已添加的 <paramref name="capability" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="capability" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="capability" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="capability" /> is already attached, already present in this list, or is
        ///         an unregistered <see cref="ModelCapability" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="capability" /> 已被附加、已存在于此列表，或是未注册的 <see cref="ModelCapability" /> 时抛出。
        ///     </para>
        /// </exception>
        public IModelCapability Add(IModelCapability capability)
        {
            ValidateCapability(capability);
            EnsureInstanceNotPresent(capability);

            _capabilities.Add(capability);
            return capability;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a capability of type <typeparamref name="TCapability" /> and adds it to the end of the list.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建 <typeparamref name="TCapability" /> 类型的能力并添加到列表末尾。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         This is the preferred default-capability path for registered <see cref="ModelCapability" /> types.
        ///         Registered model-backed capabilities are created through <see cref="ModelDb" /> rather than direct
        ///         constructors.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         这是已注册 <see cref="ModelCapability" /> 类型在默认能力中的首选入口。
        ///         已注册的模型化能力会通过 <see cref="ModelDb" /> 创建，而不是直接调用构造函数。
        ///     </para>
        /// </remarks>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to create and append.</para>
        ///     <para xml:lang="zh-CN">要创建并追加的能力类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">The newly created and added <typeparamref name="TCapability" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建并添加的 <typeparamref name="TCapability" /> 实例。</para>
        /// </returns>
        public TCapability Add<TCapability>() where TCapability : class, IModelCapability
        {
            var capability = CreateCapability<TCapability>();
            Add(capability);
            return capability;
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a capability of <paramref name="capabilityType" /> and adds it to the end of the list.</para>
        ///     <para xml:lang="zh-CN">创建 <paramref name="capabilityType" /> 类型的能力并添加到列表末尾。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Use this overload when the capability type is only known at runtime. Registered
        ///         <see cref="ModelCapability" /> types are created through <see cref="ModelDb" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当能力类型仅在运行时已知时使用此重载。已注册的 <see cref="ModelCapability" /> 类型会通过
        ///         <see cref="ModelDb" /> 创建。
        ///     </para>
        /// </remarks>
        /// <param name="capabilityType">
        ///     <para xml:lang="en">Concrete <see cref="IModelCapability" /> type to create and append.</para>
        ///     <para xml:lang="zh-CN">要创建并追加的具体 <see cref="IModelCapability" /> 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly created and added capability instance.</para>
        ///     <para xml:lang="zh-CN">新创建并添加的能力实例。</para>
        /// </returns>
        public IModelCapability Add(Type capabilityType)
        {
            var capability = CreateCapability(capabilityType);
            Add(capability);
            return capability;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a registered capability of type <typeparamref name="TCapability" /> from
        ///         <see cref="ModelCapabilityRegistry" /> and adds it to the end of the list.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="ModelCapabilityRegistry" /> 创建已注册的 <typeparamref name="TCapability" />
        ///         能力并添加到列表末尾。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The registered capability type to instantiate and append.</para>
        ///     <para xml:lang="zh-CN">要实例化并追加的已注册能力类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">The newly created and added <typeparamref name="TCapability" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建并添加的 <typeparamref name="TCapability" /> 实例。</para>
        /// </returns>
        public TCapability AddFromRegistry<TCapability>() where TCapability : class, IModelCapability
        {
            var capability = CreateFromRegistry<TCapability>();
            Add(capability);
            return capability;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a capability of type <typeparamref name="TCapability" /> and inserts it at
        ///         <paramref name="index" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建 <typeparamref name="TCapability" /> 类型的能力并插入到 <paramref name="index" /> 处。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to create and insert.</para>
        ///     <para xml:lang="zh-CN">要创建并插入的能力类型。</para>
        /// </typeparam>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based insertion position within the list.</para>
        ///     <para xml:lang="zh-CN">列表中从零开始的插入索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly created and inserted <typeparamref name="TCapability" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建并插入的 <typeparamref name="TCapability" /> 实例。</para>
        /// </returns>
        public TCapability Insert<TCapability>(int index) where TCapability : class, IModelCapability
        {
            var capability = CreateCapability<TCapability>();
            Insert(index, capability);
            return capability;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a capability of <paramref name="capabilityType" /> and inserts it at
        ///         <paramref name="index" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建 <paramref name="capabilityType" /> 类型的能力并插入到 <paramref name="index" /> 处。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based insertion position within the list.</para>
        ///     <para xml:lang="zh-CN">列表中从零开始的插入索引。</para>
        /// </param>
        /// <param name="capabilityType">
        ///     <para xml:lang="en">Concrete <see cref="IModelCapability" /> type to create and insert.</para>
        ///     <para xml:lang="zh-CN">要创建并插入的具体 <see cref="IModelCapability" /> 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly created and inserted capability instance.</para>
        ///     <para xml:lang="zh-CN">新创建并插入的能力实例。</para>
        /// </returns>
        public IModelCapability Insert(int index, Type capabilityType)
        {
            var capability = CreateCapability(capabilityType);
            Insert(index, capability);
            return capability;
        }

        private static TCapability CreateCapability<TCapability>() where TCapability : class, IModelCapability
        {
            var capabilityId = ModelCapabilityRegistry.GetCapabilityId<TCapability>();
            if (capabilityId != null)
                return CreateFromRegistry<TCapability>(capabilityId);

            if (typeof(ModelCapability).IsAssignableFrom(typeof(TCapability)))
                throw new InvalidOperationException(
                    $"Model capability type is not registered: {typeof(TCapability).FullName}. " +
                    "Register it with RegisterModelCapability before adding it to a default capability list.");

            var capability = Activator.CreateInstance<TCapability>();
            return capability ?? throw new InvalidOperationException(
                $"Capability type must have a public parameterless constructor: {typeof(TCapability).FullName}");
        }

        private static IModelCapability CreateCapability(Type capabilityType)
        {
            ArgumentNullException.ThrowIfNull(capabilityType);
            if (capabilityType.ContainsGenericParameters ||
                capabilityType.IsAbstract ||
                capabilityType.IsInterface ||
                !typeof(IModelCapability).IsAssignableFrom(capabilityType))
                throw new ArgumentException(
                    $"Type '{capabilityType.FullName}' must be a concrete implementation of IModelCapability.",
                    nameof(capabilityType));

            var capabilityId = ModelCapabilityRegistry.GetCapabilityId(capabilityType);
            if (capabilityId != null)
                return ModelCapabilityRegistry.Create(capabilityId);

            if (typeof(ModelCapability).IsAssignableFrom(capabilityType))
                throw new InvalidOperationException(
                    $"Model capability type is not registered: {capabilityType.FullName}. " +
                    "Register it with RegisterModelCapability before adding it to a default capability list.");

            var capability = Activator.CreateInstance(capabilityType) as IModelCapability;
            return capability ?? throw new InvalidOperationException(
                $"Capability type must have a public parameterless constructor: {capabilityType.FullName}");
        }

        private static TCapability CreateFromRegistry<TCapability>(string? capabilityId = null)
            where TCapability : class, IModelCapability
        {
            return capabilityId == null
                ? ModelCapabilityRegistry.Create<TCapability>()
                : ModelCapabilityRegistry.Create(capabilityId) as TCapability ??
                  throw new InvalidOperationException(
                      $"Registered capability '{capabilityId}' is not a '{typeof(TCapability).FullName}'.");
        }

        /// <summary>
        ///     <para xml:lang="en">Validates and adds all <paramref name="capabilities" /> to the end of the list.</para>
        ///     <para xml:lang="zh-CN">校验并将所有 <paramref name="capabilities" /> 添加到列表末尾。</para>
        /// </summary>
        /// <param name="capabilities">
        ///     <para xml:lang="en">Sequence of unattached, distinct capability instances to append.</para>
        ///     <para xml:lang="zh-CN">要追加的未附加且互不重复的能力实例序列。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="capabilities" /> or any entry is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="capabilities" /> 或其中任意条目为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when any entry is duplicated, already attached, or an unregistered
        ///         <see cref="ModelCapability" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当任意条目重复、已被附加，或是未注册的 <see cref="ModelCapability" /> 时抛出。
        ///     </para>
        /// </exception>
        public void AddRange(IEnumerable<IModelCapability> capabilities)
        {
            ArgumentNullException.ThrowIfNull(capabilities);
            var additions = capabilities.ToArray();
            HashSet<IModelCapability> instances = new(_capabilities, ReferenceEqualityComparer.Instance);
            foreach (var capability in additions)
            {
                ValidateCapability(capability);
                if (!instances.Add(capability))
                    throw new InvalidOperationException(
                        $"The same capability instance cannot appear more than once: {capability.CapabilityId}");
            }

            _capabilities.AddRange(additions);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts <paramref name="capability" /> at <paramref name="index" />.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="index" /> 处插入 <paramref name="capability" />。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based insertion position within the list.</para>
        ///     <para xml:lang="zh-CN">列表中从零开始的插入索引。</para>
        /// </param>
        /// <param name="capability">
        ///     <para xml:lang="en">Unattached capability instance to insert.</para>
        ///     <para xml:lang="zh-CN">要插入的未附加能力实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The inserted <paramref name="capability" /> instance.</para>
        ///     <para xml:lang="zh-CN">已插入的 <paramref name="capability" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="index" /> is less than zero or greater than <see cref="Count" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="index" /> 小于零或大于 <see cref="Count" /> 时抛出。</para>
        /// </exception>
        public IModelCapability Insert(int index, IModelCapability capability)
        {
            ValidateCapability(capability);
            EnsureInstanceNotPresent(capability);
            if (index < 0 || index > _capabilities.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, "Index is outside the list bounds.");

            _capabilities.Insert(index, capability);
            return capability;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Inserts <paramref name="capability" /> immediately before the first capability of type
        ///         <typeparamref name="TExisting" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <paramref name="capability" /> 插入到第一个 <typeparamref name="TExisting" /> 类型能力之前。</para>
        /// </summary>
        /// <typeparam name="TExisting">
        ///     <para xml:lang="en">Anchor capability type to search for.</para>
        ///     <para xml:lang="zh-CN">要查找的锚点能力类型。</para>
        /// </typeparam>
        /// <param name="capability">
        ///     <para xml:lang="en">Unattached capability instance to insert.</para>
        ///     <para xml:lang="zh-CN">要插入的未附加能力实例。</para>
        /// </param>
        /// <param name="missingAnchorPolicy">
        ///     <para xml:lang="en">
        ///         Fallback policy applied when no <typeparamref name="TExisting" /> is present in the list.
        ///     </para>
        ///     <para xml:lang="zh-CN">列表中不存在 <typeparamref name="TExisting" /> 时采用的回退策略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The inserted <paramref name="capability" />, or <see langword="null" /> when
        ///         <paramref name="missingAnchorPolicy" /> is <see cref="MissingModelCapabilityAnchorPolicy.Skip" /> and
        ///         the anchor is absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已插入的 <paramref name="capability" />；若未找到锚点且 <paramref name="missingAnchorPolicy" /> 为
        ///         <see cref="MissingModelCapabilityAnchorPolicy.Skip" />，则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public IModelCapability? InsertBefore<TExisting>(
            IModelCapability capability,
            MissingModelCapabilityAnchorPolicy missingAnchorPolicy = MissingModelCapabilityAnchorPolicy.Append)
            where TExisting : class, IModelCapability
        {
            return InsertRelativeTo<TExisting>(capability, false, missingAnchorPolicy);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Inserts <paramref name="capability" /> immediately after the first capability of type
        ///         <typeparamref name="TExisting" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <paramref name="capability" /> 插入到第一个 <typeparamref name="TExisting" /> 类型能力之后。</para>
        /// </summary>
        /// <typeparam name="TExisting">
        ///     <para xml:lang="en">Anchor capability type to search for.</para>
        ///     <para xml:lang="zh-CN">要查找的锚点能力类型。</para>
        /// </typeparam>
        /// <param name="capability">
        ///     <para xml:lang="en">Unattached capability instance to insert.</para>
        ///     <para xml:lang="zh-CN">要插入的未附加能力实例。</para>
        /// </param>
        /// <param name="missingAnchorPolicy">
        ///     <para xml:lang="en">
        ///         Fallback policy applied when no <typeparamref name="TExisting" /> is present in the list.
        ///     </para>
        ///     <para xml:lang="zh-CN">列表中不存在 <typeparamref name="TExisting" /> 时采用的回退策略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The inserted <paramref name="capability" />, or <see langword="null" /> when
        ///         <paramref name="missingAnchorPolicy" /> is <see cref="MissingModelCapabilityAnchorPolicy.Skip" /> and
        ///         the anchor is absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已插入的 <paramref name="capability" />；若未找到锚点且 <paramref name="missingAnchorPolicy" /> 为
        ///         <see cref="MissingModelCapabilityAnchorPolicy.Skip" />，则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public IModelCapability? InsertAfter<TExisting>(
            IModelCapability capability,
            MissingModelCapabilityAnchorPolicy missingAnchorPolicy = MissingModelCapabilityAnchorPolicy.Append)
            where TExisting : class, IModelCapability
        {
            return InsertRelativeTo<TExisting>(capability, true, missingAnchorPolicy);
        }

        /// <summary>
        ///     <para xml:lang="en">Shorthand for <see cref="InsertBefore{TExisting}" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="InsertBefore{TExisting}" /> 的简写形式。</para>
        /// </summary>
        /// <typeparam name="TExisting">
        ///     <para xml:lang="en">Anchor capability type to search for.</para>
        ///     <para xml:lang="zh-CN">要查找的锚点能力类型。</para>
        /// </typeparam>
        /// <param name="capability">
        ///     <para xml:lang="en">Unattached capability instance to insert.</para>
        ///     <para xml:lang="zh-CN">要插入的未附加能力实例。</para>
        /// </param>
        /// <param name="missingAnchorPolicy">
        ///     <para xml:lang="en">
        ///         Fallback policy applied when no <typeparamref name="TExisting" /> is present in the list.
        ///     </para>
        ///     <para xml:lang="zh-CN">列表中不存在 <typeparamref name="TExisting" /> 时采用的回退策略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The inserted <paramref name="capability" />, or <see langword="null" /> when
        ///         <paramref name="missingAnchorPolicy" /> is <see cref="MissingModelCapabilityAnchorPolicy.Skip" /> and
        ///         the anchor is absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已插入的 <paramref name="capability" />；若未找到锚点且 <paramref name="missingAnchorPolicy" /> 为
        ///         <see cref="MissingModelCapabilityAnchorPolicy.Skip" />，则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public IModelCapability? Before<TExisting>(
            IModelCapability capability,
            MissingModelCapabilityAnchorPolicy missingAnchorPolicy = MissingModelCapabilityAnchorPolicy.Append)
            where TExisting : class, IModelCapability
        {
            return InsertBefore<TExisting>(capability, missingAnchorPolicy);
        }

        /// <summary>
        ///     <para xml:lang="en">Shorthand for <see cref="InsertAfter{TExisting}" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="InsertAfter{TExisting}" /> 的简写形式。</para>
        /// </summary>
        /// <typeparam name="TExisting">
        ///     <para xml:lang="en">Anchor capability type to search for.</para>
        ///     <para xml:lang="zh-CN">要查找的锚点能力类型。</para>
        /// </typeparam>
        /// <param name="capability">
        ///     <para xml:lang="en">Unattached capability instance to insert.</para>
        ///     <para xml:lang="zh-CN">要插入的未附加能力实例。</para>
        /// </param>
        /// <param name="missingAnchorPolicy">
        ///     <para xml:lang="en">
        ///         Fallback policy applied when no <typeparamref name="TExisting" /> is present in the list.
        ///     </para>
        ///     <para xml:lang="zh-CN">列表中不存在 <typeparamref name="TExisting" /> 时采用的回退策略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The inserted <paramref name="capability" />, or <see langword="null" /> when
        ///         <paramref name="missingAnchorPolicy" /> is <see cref="MissingModelCapabilityAnchorPolicy.Skip" /> and
        ///         the anchor is absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已插入的 <paramref name="capability" />；若未找到锚点且 <paramref name="missingAnchorPolicy" /> 为
        ///         <see cref="MissingModelCapabilityAnchorPolicy.Skip" />，则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public IModelCapability? After<TExisting>(
            IModelCapability capability,
            MissingModelCapabilityAnchorPolicy missingAnchorPolicy = MissingModelCapabilityAnchorPolicy.Append)
            where TExisting : class, IModelCapability
        {
            return InsertAfter<TExisting>(capability, missingAnchorPolicy);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes the first capability of type <typeparamref name="TCapability" /> from the list.</para>
        ///     <para xml:lang="zh-CN">从列表中移除第一个 <typeparamref name="TCapability" /> 类型的能力。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to remove.</para>
        ///     <para xml:lang="zh-CN">要移除的能力类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The removed <typeparamref name="TCapability" />, or <see langword="null" /> if none was found.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         被移除的 <typeparamref name="TCapability" />；若未找到则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public TCapability? Remove<TCapability>() where TCapability : class, IModelCapability
        {
            var index = _capabilities.FindIndex(static capability => capability is TCapability);
            if (index < 0)
                return null;

            var removed = (TCapability)_capabilities[index];
            _capabilities.RemoveAt(index);
            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">Removes every capability of type <typeparamref name="TCapability" /> from the list.</para>
        ///     <para xml:lang="zh-CN">从列表中移除所有 <typeparamref name="TCapability" /> 类型的能力。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to remove.</para>
        ///     <para xml:lang="zh-CN">要移除的能力类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">Read-only list of removed capabilities in their original order.</para>
        ///     <para xml:lang="zh-CN">按原始顺序排列的已移除能力只读列表。</para>
        /// </returns>
        public IReadOnlyList<TCapability> RemoveAll<TCapability>() where TCapability : class, IModelCapability
        {
            List<TCapability> removed = [];
            for (var i = _capabilities.Count - 1; i >= 0; i--)
            {
                if (_capabilities[i] is not TCapability capability)
                    continue;

                _capabilities.RemoveAt(i);
                removed.Add(capability);
            }

            removed.Reverse();
            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces the first capability of type <typeparamref name="TCapability" /> in place with
        ///         <paramref name="replacement" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将列表中第一个 <typeparamref name="TCapability" /> 类型的能力原地替换为 <paramref name="replacement" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to replace.</para>
        ///     <para xml:lang="zh-CN">要替换的能力类型。</para>
        /// </typeparam>
        /// <param name="replacement">
        ///     <para xml:lang="en">Unattached replacement capability instance.</para>
        ///     <para xml:lang="zh-CN">未附加的替换能力实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a matching capability was found and replaced; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若找到匹配能力并完成替换则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool Replace<TCapability>(IModelCapability replacement) where TCapability : class, IModelCapability
        {
            ValidateCapability(replacement);

            var index = _capabilities.FindIndex(static capability => capability is TCapability);
            if (index < 0)
                return false;
            if (_capabilities.Where((_, candidateIndex) => candidateIndex != index)
                .Any(candidate => ReferenceEquals(candidate, replacement)))
                throw new InvalidOperationException(
                    $"The same capability instance cannot appear more than once: {replacement.CapabilityId}");

            _capabilities[index] = replacement;
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the first capability of type <typeparamref name="TCapability" /> in the list.</para>
        ///     <para xml:lang="zh-CN">获取列表中第一个 <typeparamref name="TCapability" /> 类型的能力。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to retrieve.</para>
        ///     <para xml:lang="zh-CN">要获取的能力类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The first matching <typeparamref name="TCapability" />, or <see langword="null" /> if absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         第一个匹配的 <typeparamref name="TCapability" />；不存在时返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public TCapability? Get<TCapability>() where TCapability : class, IModelCapability
        {
            return _capabilities.OfType<TCapability>().FirstOrDefault();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets all capabilities of type <typeparamref name="TCapability" /> in execution order.
        ///     </para>
        ///     <para xml:lang="zh-CN">按执行顺序获取列表中所有 <typeparamref name="TCapability" /> 类型的能力。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to retrieve.</para>
        ///     <para xml:lang="zh-CN">要获取的能力类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">Read-only list of all matching capabilities.</para>
        ///     <para xml:lang="zh-CN">所有匹配能力的只读列表。</para>
        /// </returns>
        public IReadOnlyList<TCapability> GetAll<TCapability>() where TCapability : class, IModelCapability
        {
            return [.. _capabilities.OfType<TCapability>()];
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether the list contains at least one capability of type
        ///         <typeparamref name="TCapability" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判定列表中是否至少包含一个 <typeparamref name="TCapability" /> 类型的能力。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to check for.</para>
        ///     <para xml:lang="zh-CN">要检查的能力类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when a matching capability is present; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         包含匹配能力时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool Contains<TCapability>() where TCapability : class, IModelCapability
        {
            return _capabilities.Any(static capability => capability is TCapability);
        }

        private IModelCapability? InsertRelativeTo<TExisting>(
            IModelCapability capability,
            bool after,
            MissingModelCapabilityAnchorPolicy missingAnchorPolicy)
            where TExisting : class, IModelCapability
        {
            ArgumentNullException.ThrowIfNull(capability);

            var index = _capabilities.FindIndex(static existing => existing is TExisting);
            if (index >= 0)
                return Insert(after ? index + 1 : index, capability);

            return missingAnchorPolicy switch
            {
                MissingModelCapabilityAnchorPolicy.Append => Insert(_capabilities.Count, capability),
                MissingModelCapabilityAnchorPolicy.Prepend => Insert(0, capability),
                MissingModelCapabilityAnchorPolicy.Skip => null,
                MissingModelCapabilityAnchorPolicy.Throw => throw new InvalidOperationException(
                    $"Cannot find capability anchor '{typeof(TExisting).FullName}' in the default capability list."),
                _ => throw new ArgumentOutOfRangeException(
                    nameof(missingAnchorPolicy),
                    missingAnchorPolicy,
                    "Unknown missing anchor policy."),
            };
        }

        internal IModelCapability[] ToArray()
        {
            return [.. _capabilities];
        }

        internal void Restore(IReadOnlyList<IModelCapability> capabilities)
        {
            _capabilities.Clear();
            _capabilities.AddRange(capabilities);
        }

        private void EnsureInstanceNotPresent(IModelCapability capability)
        {
            if (_capabilities.Any(existing => ReferenceEquals(existing, capability)))
                throw new InvalidOperationException(
                    $"The same capability instance cannot appear more than once: {capability.CapabilityId}");
        }

        private static void ValidateCapability(IModelCapability capability)
        {
            ArgumentNullException.ThrowIfNull(capability);
            if (capability.Owner != null)
                throw new InvalidOperationException(
                    $"Capability '{capability.CapabilityId}' is already attached to model '{capability.Owner.Id}'.");
            if (capability is ModelCapability &&
                ModelCapabilityRegistry.GetCapabilityId(capability.GetType()) == null)
                throw new InvalidOperationException(
                    $"Model-backed capability type is not registered: {capability.GetType().FullName}. " +
                    "Register it with RegisterModelCapability and add it by type instead of passing a constructed instance.");
        }
    }

    internal static class ModelCapabilityDefaults
    {
        private static readonly Lock SyncRoot = new();
        private static readonly List<ModelDefaultCapabilityModifierEntry> Modifiers = [];
        private static Dictionary<Type, ModelDefaultCapabilityModifierEntry[]> _modifiersByOwnerType = [];
        private static bool _hasAnyModifiers;
        private static long _nextOrder;

        internal static bool HasAnyModifiers => Volatile.Read(ref _hasAnyModifiers);

        public static void Modify<TModel>(
            string modId,
            string modifierId,
            Action<TModel, ModelCapabilityList> modifier,
            int order = 0)
            where TModel : AbstractModel
        {
            ArgumentNullException.ThrowIfNull(modifier);
            Modify(
                modId,
                modifierId,
                typeof(TModel),
                (model, capabilities) => modifier((TModel)model, capabilities),
                order);
        }

        public static void Modify(
            string modId,
            string modifierId,
            Type ownerType,
            Action<AbstractModel, ModelCapabilityList> modifier,
            int order = 0)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(modifierId);
            ArgumentNullException.ThrowIfNull(ownerType);
            ArgumentNullException.ThrowIfNull(modifier);

            if (ownerType.ContainsGenericParameters ||
                ownerType.IsInterface ||
                !typeof(AbstractModel).IsAssignableFrom(ownerType))
                throw new ArgumentException(
                    $"Type '{ownerType.FullName}' must be an abstract model type or a concrete model type.",
                    nameof(ownerType));

            lock (SyncRoot)
            {
                if (Modifiers.Any(entry =>
                        string.Equals(entry.ModId, modId, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(entry.ModifierId, modifierId, StringComparison.Ordinal)))
                    throw new InvalidOperationException(
                        $"Default capability modifier is already registered: {modId}/{modifierId}");

                Modifiers.Add(new(
                    modId,
                    modifierId,
                    ownerType,
                    order,
                    _nextOrder++,
                    modifier));
                Volatile.Write(ref _hasAnyModifiers, true);
                Volatile.Write(ref _modifiersByOwnerType, []);
            }

            ModelCapabilityHookListeners.InvalidateDefaultCapabilitySourceCache();
        }

        internal static bool HasDefaultCapabilitySource(AbstractModel owner)
        {
            ArgumentNullException.ThrowIfNull(owner);
            if (owner is IModelCapabilitySource)
                return true;
            if (!Volatile.Read(ref _hasAnyModifiers))
                return false;

            return GetModifiers(owner.GetType()).Length > 0;
        }

        internal static IReadOnlyList<IModelCapability> Create(AbstractModel owner)
        {
            ArgumentNullException.ThrowIfNull(owner);

            var capabilities = new ModelCapabilityList();
            if (owner is IModelCapabilitySource provider)
                RunProvider(provider, capabilities);

            foreach (var modifier in GetModifiers(owner))
                RunModifier(owner, modifier, capabilities);

            return capabilities.ToArray();
        }

        private static ModelDefaultCapabilityModifierEntry[] GetModifiers(AbstractModel owner)
        {
            return GetModifiers(owner.GetType());
        }

        private static ModelDefaultCapabilityModifierEntry[] GetModifiers(Type ownerType)
        {
            var cache = Volatile.Read(ref _modifiersByOwnerType);
            if (cache.TryGetValue(ownerType, out var modifiers))
                return modifiers;

            lock (SyncRoot)
            {
                cache = Volatile.Read(ref _modifiersByOwnerType);
                if (cache.TryGetValue(ownerType, out modifiers))
                    return modifiers;

                modifiers =
                [
                    .. Modifiers
                        .Where(entry => entry.OwnerType.IsAssignableFrom(ownerType))
                        .OrderBy(static entry => entry.Order)
                        .ThenBy(static entry => entry.RegistrationOrder),
                ];
                var updatedCache = new Dictionary<Type, ModelDefaultCapabilityModifierEntry[]>(cache)
                {
                    [ownerType] = modifiers,
                };
                Volatile.Write(ref _modifiersByOwnerType, updatedCache);
                return modifiers;
            }
        }

        private static void RunProvider(
            IModelCapabilitySource provider,
            ModelCapabilityList capabilities)
        {
            var snapshot = capabilities.ToArray();
            try
            {
                provider.BuildDefaultCapabilities(capabilities);
            }
            catch
            {
                capabilities.Restore(snapshot);
                throw;
            }
        }

        private static void RunModifier(
            AbstractModel owner,
            ModelDefaultCapabilityModifierEntry modifier,
            ModelCapabilityList capabilities)
        {
            var snapshot = capabilities.ToArray();
            try
            {
                modifier.Modify(owner, capabilities);
            }
            catch
            {
                capabilities.Restore(snapshot);
                throw;
            }
        }

        private readonly record struct ModelDefaultCapabilityModifierEntry(
            string ModId,
            string ModifierId,
            Type OwnerType,
            int Order,
            long RegistrationOrder,
            // ReSharper disable once MemberHidesStaticFromOuterClass
            Action<AbstractModel, ModelCapabilityList> Modify);
    }
}
