using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Models.Capabilities
{
    internal readonly record struct ModelCapabilityRegistration(string Id, Type CapabilityType);

    /// <summary>
    ///     <para xml:lang="en">Registry mapping stable capability IDs to capability types and creation factories.</para>
    ///     <para xml:lang="zh-CN">将稳定能力 ID 映射到能力类型和创建工厂的注册表。</para>
    /// </summary>
    public static class ModelCapabilityRegistry
    {
        private static readonly Lock SyncRoot = new();

        private static readonly Dictionary<string, Func<IModelCapability>> Factories =
            new(StringComparer.Ordinal);

        private static readonly Dictionary<string, Type> TypesById =
            new(StringComparer.Ordinal);

        private static readonly Dictionary<Type, string> TypeIds = [];

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers or replaces a capability factory for <paramref name="capabilityId" /> and
        ///         <paramref name="capabilityType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="capabilityId" /> 与 <paramref name="capabilityType" /> 注册或替换能力工厂。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Also initializes capability persistence on first use. Register factories during mod initialization,
        ///         before model saved-data registration is finalized. Re-registering the same ID for a different type or
        ///         the same type with a different ID is rejected.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         首次注册工厂时同时初始化能力持久化。请在模组初始化期间、模型存档数据注册定稿之前注册工厂。
        ///         将同一 ID 注册为其他类型或将同一类型注册为其他 ID 均会抛出异常。
        ///     </para>
        /// </remarks>
        /// <param name="capabilityId">
        ///     <para xml:lang="en">Non-empty stable identifier for the capability.</para>
        ///     <para xml:lang="zh-CN">非空的稳定能力标识符。</para>
        /// </param>
        /// <param name="capabilityType">
        ///     <para xml:lang="en">Closed runtime type implementing <see cref="IModelCapability" />.</para>
        ///     <para xml:lang="zh-CN">实现 <see cref="IModelCapability" /> 的封闭运行时类型。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">
        ///         Factory delegate returning a new capability instance whose
        ///         <see cref="IModelCapability.CapabilityId" /> matches <paramref name="capabilityId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于返回新能力实例的工厂委托，所返回实例的 <see cref="IModelCapability.CapabilityId" /> 必须与
        ///         <paramref name="capabilityId" /> 一致。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="capabilityId" /> is null or whitespace, or
        ///         <paramref name="capabilityType" /> is open-generic or does not implement
        ///         <see cref="IModelCapability" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="capabilityId" /> 为空或空白，或者 <paramref name="capabilityType" /> 包含未绑定泛型参数或未实现
        ///         <see cref="IModelCapability" /> 时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="capabilityType" /> or <paramref name="factory" /> is
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="capabilityType" /> 或 <paramref name="factory" /> 为 <see langword="null" /> 时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="capabilityId" /> is already mapped to a different type or
        ///         <paramref name="capabilityType" /> is already mapped to a different ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="capabilityId" /> 已映射到其他类型，或 <paramref name="capabilityType" /> 已映射到其他 ID 时抛出。
        ///     </para>
        /// </exception>
        public static void Register(string capabilityId, Type capabilityType, Func<IModelCapability> factory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(capabilityId);
            ArgumentNullException.ThrowIfNull(capabilityType);
            ArgumentNullException.ThrowIfNull(factory);

            if (capabilityType.ContainsGenericParameters ||
                !typeof(IModelCapability).IsAssignableFrom(capabilityType))
                throw new ArgumentException(
                    "Capability type must be closed and implement IModelCapability.",
                    nameof(capabilityType));

            lock (SyncRoot)
            {
                if (TypesById.TryGetValue(capabilityId, out var existingType) &&
                    existingType != capabilityType)
                    throw new InvalidOperationException(
                        $"Model capability id is already registered for '{existingType.FullName}': {capabilityId}");

                if (TypeIds.TryGetValue(capabilityType, out var existingId) &&
                    !string.Equals(existingId, capabilityId, StringComparison.Ordinal))
                    throw new InvalidOperationException($"Model capability id is already registered: {capabilityId}");

                ModelCapabilities.EnsureInitialized();
                Factories[capabilityId] = factory;
                TypesById[capabilityId] = capabilityType;
                TypeIds[capabilityType] = capabilityId;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a typed capability factory for <paramref name="capabilityId" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="capabilityId" /> 注册或替换类型化能力工厂。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type produced by <paramref name="factory" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="factory" /> 生成的能力类型。</para>
        /// </typeparam>
        /// <param name="capabilityId">
        ///     <para xml:lang="en">Non-empty stable identifier for the capability.</para>
        ///     <para xml:lang="zh-CN">非空的稳定能力标识符。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Factory delegate creating a new <typeparamref name="TCapability" /> instance.</para>
        ///     <para xml:lang="zh-CN">创建新 <typeparamref name="TCapability" /> 实例的工厂委托。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="factory" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="factory" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static void Register<TCapability>(string capabilityId, Func<TCapability> factory)
            where TCapability : IModelCapability
        {
            ArgumentNullException.ThrowIfNull(factory);
            Register(capabilityId, typeof(TCapability), () => factory());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a capability type that can be instantiated with its public parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册可通过公共无参构造函数实例化的能力类型。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">The capability type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的能力类型。</para>
        /// </typeparam>
        /// <param name="capabilityId">
        ///     <para xml:lang="en">Non-empty stable identifier for the capability.</para>
        ///     <para xml:lang="zh-CN">非空的稳定能力标识符。</para>
        /// </param>
        public static void Register<TCapability>(string capabilityId)
            where TCapability : IModelCapability, new()
        {
            Register(capabilityId, static () => new TCapability());
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to create a capability instance registered under <paramref name="capabilityId" />.</para>
        ///     <para xml:lang="zh-CN">尝试创建以 <paramref name="capabilityId" /> 注册的能力实例。</para>
        /// </summary>
        /// <param name="capabilityId">
        ///     <para xml:lang="en">Registered capability ID to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的已注册能力 ID。</para>
        /// </param>
        /// <param name="capability">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the newly created capability; otherwise
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时包含新创建的能力实例；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a factory was registered and produced a valid instance;
        ///         <see langword="false" /> if <paramref name="capabilityId" /> is not registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若存在已注册工厂并成功创建有效实例则返回 <see langword="true" />；若 <paramref name="capabilityId" /> 未注册则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown if the registered factory returns <see langword="null" />, an incompatible type, or an instance
        ///         with a mismatched <see cref="IModelCapability.CapabilityId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当已注册工厂返回 <see langword="null" />、不兼容类型，或 <see cref="IModelCapability.CapabilityId" />
        ///         不匹配的实例时抛出。
        ///     </para>
        /// </exception>
        public static bool TryCreate(string capabilityId, out IModelCapability capability)
        {
            Type capabilityType;
            Func<IModelCapability> factory;
            lock (SyncRoot)
            {
                if (!Factories.TryGetValue(capabilityId, out factory!) ||
                    !TypesById.TryGetValue(capabilityId, out capabilityType!))
                {
                    capability = null!;
                    return false;
                }
            }

            capability = factory()
                         ?? throw new InvalidOperationException(
                             $"Model capability factory returned null: {capabilityId}");
            if (!capabilityType.IsInstanceOfType(capability))
                throw new InvalidOperationException(
                    $"Model capability factory for '{capabilityId}' returned '{capability.GetType().FullName}', " +
                    $"which is not assignable to '{capabilityType.FullName}'.");
            if (!string.Equals(capability.CapabilityId, capabilityId, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Model capability factory for '{capabilityId}' returned a capability with id " +
                    $"'{capability.CapabilityId}'.");

            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to create a capability instance by its registered type <typeparamref name="TCapability" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">尝试按已注册类型 <typeparamref name="TCapability" /> 创建能力实例。</para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">Registered capability type to instantiate.</para>
        ///     <para xml:lang="zh-CN">要实例化的已注册能力类型。</para>
        /// </typeparam>
        /// <param name="capability">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the newly created
        ///         <typeparamref name="TCapability" />; otherwise <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时包含新创建的 <typeparamref name="TCapability" />；否则为
        ///         <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <typeparamref name="TCapability" /> is registered and was instantiated;
        ///         otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <typeparamref name="TCapability" /> 已注册并成功实例化则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryCreate<TCapability>(out TCapability capability)
            where TCapability : class, IModelCapability
        {
            var capabilityId = GetCapabilityId<TCapability>();
            if (capabilityId == null ||
                !TryCreate(capabilityId, out var created) ||
                created is not TCapability typed)
            {
                capability = null!;
                return false;
            }

            capability = typed;
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a capability instance registered under <paramref name="capabilityId" />, throwing if no
        ///         factory is registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建以 <paramref name="capabilityId" /> 注册的能力实例；若未注册工厂则抛出异常。</para>
        /// </summary>
        /// <param name="capabilityId">
        ///     <para xml:lang="en">Registered capability ID to instantiate.</para>
        ///     <para xml:lang="zh-CN">要实例化的已注册能力 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly created capability instance.</para>
        ///     <para xml:lang="zh-CN">新创建的能力实例。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="capabilityId" /> is not registered or its factory returns an invalid
        ///         instance.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="capabilityId" /> 未注册或工厂返回无效实例时抛出。</para>
        /// </exception>
        public static IModelCapability Create(string capabilityId)
        {
            return TryCreate(capabilityId, out var capability)
                ? capability
                : throw new InvalidOperationException($"Model capability id is not registered: {capabilityId}");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a capability instance for the registered type <typeparamref name="TCapability" />, throwing
        ///         if no matching factory is registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为已注册类型 <typeparamref name="TCapability" /> 创建能力实例；若未注册匹配工厂则抛出异常。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">Registered capability type to instantiate.</para>
        ///     <para xml:lang="zh-CN">要实例化的已注册能力类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">The newly created <typeparamref name="TCapability" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的 <typeparamref name="TCapability" /> 实例。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when <typeparamref name="TCapability" /> is not registered or the registered factory does not
        ///         produce a <typeparamref name="TCapability" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <typeparamref name="TCapability" /> 未注册，或已注册工厂未生成 <typeparamref name="TCapability" />
        ///         实例时抛出。
        ///     </para>
        /// </exception>
        public static TCapability Create<TCapability>()
            where TCapability : class, IModelCapability
        {
            var capabilityId = GetCapabilityId<TCapability>();
            if (capabilityId == null)
                throw new InvalidOperationException(
                    $"Model capability type is not registered: {typeof(TCapability).FullName}");

            var capability = Create(capabilityId) as TCapability;
            return capability ?? throw new InvalidOperationException(
                $"Registered capability '{capabilityId}' is not a '{typeof(TCapability).FullName}'.");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the registered capability ID for <paramref name="capabilityType" />, or <see langword="null" />
        ///         if unregistered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="capabilityType" /> 对应的已注册能力 ID；未注册时返回 <see langword="null" />。
        ///     </para>
        /// </summary>
        /// <param name="capabilityType">
        ///     <para xml:lang="en">Capability type to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的能力类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The registered capability ID, or <see langword="null" /> if <paramref name="capabilityType" /> has
        ///         not been registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已注册的能力 ID；若 <paramref name="capabilityType" /> 尚未注册则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="capabilityType" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="capabilityType" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static string? GetCapabilityId(Type capabilityType)
        {
            ArgumentNullException.ThrowIfNull(capabilityType);
            lock (SyncRoot)
            {
                return TypeIds.GetValueOrDefault(capabilityType);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the registered capability ID for <typeparamref name="TCapability" />, or
        ///         <see langword="null" /> if unregistered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <typeparamref name="TCapability" /> 对应的已注册能力 ID；未注册时返回 <see langword="null" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCapability">
        ///     <para xml:lang="en">Capability type to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的能力类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The registered capability ID, or <see langword="null" /> if <typeparamref name="TCapability" /> has
        ///         not been registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已注册的能力 ID；若 <typeparamref name="TCapability" /> 尚未注册则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public static string? GetCapabilityId<TCapability>() where TCapability : IModelCapability
        {
            return GetCapabilityId(typeof(TCapability));
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to resolve the capability type registered for <paramref name="capabilityId" />.</para>
        ///     <para xml:lang="zh-CN">尝试解析 <paramref name="capabilityId" /> 对应的已注册能力类型。</para>
        /// </summary>
        /// <param name="capabilityId">
        ///     <para xml:lang="en">Non-empty capability ID to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的非空能力 ID。</para>
        /// </param>
        /// <param name="capabilityType">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the registered capability
        ///         <see cref="Type" />; otherwise <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时包含已注册的能力 <see cref="Type" />；否则为
        ///         <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="capabilityId" /> is registered; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="capabilityId" /> 已注册则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="capabilityId" /> is null or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="capabilityId" /> 为空或空白时抛出。</para>
        /// </exception>
        public static bool TryGetCapabilityType(string capabilityId, out Type capabilityType)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(capabilityId);
            lock (SyncRoot)
            {
                return TypesById.TryGetValue(capabilityId, out capabilityType!);
            }
        }

        internal static IReadOnlyList<ModelCapabilityRegistration> GetRegistrationsSnapshot()
        {
            lock (SyncRoot)
            {
                return Array.AsReadOnly(
                [
                    .. TypesById
                        .Select(static pair => new ModelCapabilityRegistration(pair.Key, pair.Value))
                        .OrderBy(static registration => registration.Id, StringComparer.Ordinal),
                ]);
            }
        }

        internal static bool IsCompatibleWith(Type capabilityType, AbstractModel owner)
        {
            ArgumentNullException.ThrowIfNull(capabilityType);
            ArgumentNullException.ThrowIfNull(owner);
            var typedOwnerTypes = capabilityType.GetInterfaces()
                .Where(static candidate => candidate.IsGenericType &&
                                           candidate.GetGenericTypeDefinition() == typeof(IModelCapability<>))
                .Select(static candidate => candidate.GetGenericArguments()[0])
                .Distinct()
                .ToArray();
            return typedOwnerTypes.Length == 0 || typedOwnerTypes.Any(ownerType => ownerType.IsInstanceOfType(owner));
        }

        internal static void RegisterModelCapability(Type capabilityType, string capabilityId)
        {
            if (!typeof(ModelCapability).IsAssignableFrom(capabilityType))
                throw new ArgumentException("Capability type must inherit ModelCapability.", nameof(capabilityType));

            Register(capabilityId, capabilityType, () => (IModelCapability)ModelDb.Get(capabilityType).MutableClone());
        }

        internal static string GetModelCapabilityId(Type capabilityType)
        {
            return GetCapabilityId(capabilityType) ??
                   throw new InvalidOperationException(
                       $"Model capability type is not registered: {capabilityType.FullName}");
        }
    }
}
