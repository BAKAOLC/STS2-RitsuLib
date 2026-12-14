using System.IO.Hashing;
using System.Runtime.CompilerServices;
using System.Text;

namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Deterministically mints 32-bit integer values for string IDs and casts them into
    ///         <typeparamref name="TEnum" />. Minted values occupy the reserved high-value band at or above
    ///         <see cref="ReservedFloor" />, leaving the low range for vanilla enum members.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为字符串 ID 确定性地生成 32 位整数值并将其转换为 <typeparamref name="TEnum" />。生成值位于不低于
    ///         <see cref="ReservedFloor" /> 的保留高值区间，低值范围留给原版枚举成员。
    ///     </para>
    /// </summary>
    /// <typeparam name="TEnum">
    ///     <para xml:lang="en">The 32-bit-backed enum type whose dynamic values are minted.</para>
    ///     <para xml:lang="zh-CN">要生成动态值的 32 位底层枚举类型。</para>
    /// </typeparam>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Values use <c>ReservedFloor + (XxHash32(utf8(id)) mod (int.MaxValue - ReservedFloor + 1))</c>,
    ///         so the same ID has a stable value across processes and runs. Recording a distinct ID that collides with an
    ///         existing one is rejected.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         值使用 <c>ReservedFloor + (XxHash32(utf8(id)) mod (int.MaxValue - ReservedFloor + 1))</c>
    ///         计算，因此同一 ID 在不同进程和运行中保持稳定。登记不同 ID 时若与现有 ID 发生哈希碰撞，该操作会被拒绝。
    ///     </para>
    ///     <para xml:lang="en">Only 32-bit-backed <c>int</c> or <c>uint</c> enums are supported.</para>
    ///     <para xml:lang="zh-CN">仅支持底层类型为 32 位 <c>int</c> 或 <c>uint</c> 的枚举。</para>
    /// </remarks>
    public sealed class DynamicEnumValueMinter<TEnum> where TEnum : struct, Enum
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Default reserved floor. Minted values land in <c>[0x4000_0000, 0x7FFF_FFFF]</c>, reserving the
        ///         lower positive range for vanilla enum members.
        ///     </para>
        ///     <para xml:lang="zh-CN">默认保留下界。生成值落在 <c>[0x4000_0000, 0x7FFF_FFFF]</c>，为原版枚举成员保留较低的正值范围。</para>
        /// </summary>
        public const int DefaultReservedFloor = 0x4000_0000;

        private readonly Dictionary<string, TEnum> _byId = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<TEnum, string> _byValue = [];
        private readonly Lock _sync = new();

        /// <summary>
        ///     <para xml:lang="en">Creates a minter using <see cref="DefaultReservedFloor" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="DefaultReservedFloor" /> 创建生成器。</para>
        /// </summary>
        public DynamicEnumValueMinter() : this(DefaultReservedFloor)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a minter whose minted integer values are always greater than or equal to
        ///         <paramref name="reservedFloor" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建一个生成器，其生成的整数值始终不小于 <paramref name="reservedFloor" />。</para>
        /// </summary>
        /// <param name="reservedFloor">
        ///     <para xml:lang="en">
        ///         Inclusive lower bound for minted values. Must be non-negative; the range
        ///         <c>[0, reservedFloor)</c> remains available to vanilla enum members.
        ///     </para>
        ///     <para xml:lang="zh-CN">生成值的包含下界，必须为非负整数；<c>[0, reservedFloor)</c> 区间留给原版枚举成员。</para>
        /// </param>
        /// <exception cref="NotSupportedException">
        ///     <para xml:lang="en"><typeparamref name="TEnum" /> is not backed by a 32-bit integer type.</para>
        ///     <para xml:lang="zh-CN"><typeparamref name="TEnum" /> 的底层类型不是 32 位整数。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="reservedFloor" /> is negative.</para>
        ///     <para xml:lang="zh-CN"><paramref name="reservedFloor" /> 为负数。</para>
        /// </exception>
        public DynamicEnumValueMinter(int reservedFloor)
        {
            if (Unsafe.SizeOf<TEnum>() != sizeof(int))
                throw new NotSupportedException(
                    $"DynamicEnumValueMinter only supports 32-bit backed enums; '{typeof(TEnum).FullName}' is "
                    + $"{Unsafe.SizeOf<TEnum>() * 8}-bit.");

            if (reservedFloor < 0)
                throw new ArgumentOutOfRangeException(nameof(reservedFloor),
                    "Reserved floor must be non-negative.");

            ReservedFloor = reservedFloor;
        }

        /// <summary>
        ///     <para xml:lang="en">Inclusive lower bound for all minted values; vanilla members below it never collide.</para>
        ///     <para xml:lang="zh-CN">所有生成值的包含下界；低于该值的原版成员永不碰撞。</para>
        /// </summary>
        public int ReservedFloor { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the <typeparamref name="TEnum" /> value for <paramref name="id" />, recording it on
        ///         first call. Subsequent case-insensitive uses of the same ID return the same value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="id" /> 对应的 <typeparamref name="TEnum" /> 值，并在首次调用时登记。之后以不区分大小写的相同 ID
        ///         调用会返回同一值。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">String identifier to mint and record.</para>
        ///     <para xml:lang="zh-CN">要生成并登记的字符串标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The deterministic <typeparamref name="TEnum" /> value assigned to <paramref name="id" />.</para>
        ///     <para xml:lang="zh-CN">分配给 <paramref name="id" /> 的确定性 <typeparamref name="TEnum" /> 值。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="id" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为 <see langword="null" /> 或空白。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Two distinct IDs hash to the same <typeparamref name="TEnum" /> value; collision detection
        ///         occurs while recording the ID, and callers must choose non-colliding IDs.
        ///     </para>
        ///     <para xml:lang="zh-CN">两个不同 ID 哈希到同一个 <typeparamref name="TEnum" /> 值；登记 ID 时会检测此碰撞，调用方必须改用不冲突的 ID。</para>
        /// </exception>
        public TEnum Mint(string id)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            var normalized = Normalize(id);

            lock (_sync)
            {
                if (_byId.TryGetValue(normalized, out var existing))
                    return existing;

                var value = Compute(normalized);

                if (_byValue.TryGetValue(value, out var conflict))
                    throw new InvalidOperationException(
                        $"DynamicEnumValueMinter<{typeof(TEnum).Name}> hash collision: "
                        + $"'{normalized}' and '{conflict}' both map to the same numeric value. "
                        + "Change one of the ids to resolve the clash.");

                _byId[normalized] = value;
                _byValue[value] = normalized;
                return value;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes the deterministic <typeparamref name="TEnum" /> value for <paramref name="id" />
        ///         without registering it or checking whether another ID already owns the numeric value.
        ///     </para>
        ///     <para xml:lang="zh-CN">计算 <paramref name="id" /> 的确定性 <typeparamref name="TEnum" /> 值，但不注册，也不检查其他 ID 是否已占用该数值。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">String identifier whose raw deterministic enum value is computed.</para>
        ///     <para xml:lang="zh-CN">要计算原始确定性枚举值的字符串标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The computed <typeparamref name="TEnum" /> value for <paramref name="id" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="id" /> 计算得到的 <typeparamref name="TEnum" /> 值。</para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Use this only when the raw pre-validation value is required. Its result is not visible to
        ///         <see cref="TryGetId" /> or <see cref="IsDynamic" /> unless <see cref="Mint" /> also records it.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         仅在需要碰撞校验前的原始值时使用。除非也通过 <see cref="Mint" /> 登记，否则结果不会出现在 <see cref="TryGetId" /> 或
        ///         <see cref="IsDynamic" /> 中。
        ///     </para>
        /// </remarks>
        public TEnum ComputeValue(string id)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            return Compute(Normalize(id));
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to resolve the string ID that minted <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">尝试解析生成 <paramref name="value" /> 的字符串 ID。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">Enum value to look up in the reverse-lookup table.</para>
        ///     <para xml:lang="zh-CN">要在反向查找表中查询的枚举值。</para>
        /// </param>
        /// <param name="id">
        ///     <para xml:lang="en">
        ///         When this method returns, contains the normalized string ID if found; otherwise, an empty string.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回时，若找到则包含规范化字符串 ID；否则为空字符串。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="value" /> was produced by an earlier
        ///         <see cref="Mint" /> call; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="value" /> 由先前的 <see cref="Mint" /> 调用生成时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool TryGetId(TEnum value, out string id)
        {
            lock (_sync)
            {
                if (_byValue.TryGetValue(value, out var found))
                {
                    id = found;
                    return true;
                }
            }

            id = string.Empty;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to retrieve the <typeparamref name="TEnum" /> value currently bound to
        ///         <paramref name="id" /> without registering a new one.
        ///     </para>
        ///     <para xml:lang="zh-CN">尝试获取当前绑定到 <paramref name="id" /> 的 <typeparamref name="TEnum" /> 值，且不会注册新值。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">String identifier to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的字符串标识符。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns, contains the bound enum value if found; otherwise,
        ///         <c>default(TEnum)</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回时，若找到则包含已绑定的枚举值；否则为 <c>default(TEnum)</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="id" /> was previously minted; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">若 <paramref name="id" /> 此前已生成则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool TryGetValue(string id, out TEnum value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            var normalized = Normalize(id);

            lock (_sync)
            {
                return _byId.TryGetValue(normalized, out value);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether <paramref name="value" /> is present in this minter's reverse-lookup table.
        ///     </para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="value" /> 是否存在于此生成器的反向查找表中。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">Enum value to check.</para>
        ///     <para xml:lang="zh-CN">要检查的枚举值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="value" /> was recorded by <see cref="Mint" />;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">若 <paramref name="value" /> 已由 <see cref="Mint" /> 登记则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool IsDynamic(TEnum value)
        {
            lock (_sync)
            {
                return _byValue.ContainsKey(value);
            }
        }

        internal (string Id, TEnum Value)[] GetMintedValuesSnapshot()
        {
            lock (_sync)
            {
                return
                [
                    .. _byId
                        .OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                        .Select(static pair => (pair.Key, pair.Value)),
                ];
            }
        }

        private TEnum Compute(string normalizedId)
        {
            var bytes = Encoding.UTF8.GetBytes(normalizedId);
            var hash = XxHash32.HashToUInt32(bytes);

            var floor = (uint)ReservedFloor;
            var range = int.MaxValue - floor + 1u;
            var raw = unchecked((int)(floor + hash % range));
            return Unsafe.As<int, TEnum>(ref raw);
        }

        private static string Normalize(string id)
        {
            return id.Trim().ToLowerInvariant();
        }
    }
}
