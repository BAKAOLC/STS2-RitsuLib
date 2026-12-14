namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Per-mod facade for registering dynamic enum values without making the internal ID category
    ///         segment public.
    ///     </para>
    ///     <para xml:lang="zh-CN">用于注册动态枚举值的逐模组门面，不向调用方公开内部 ID 类别段。</para>
    /// </summary>
    /// <typeparam name="TEnum">
    ///     <para xml:lang="en">Enum type whose dynamic values are registered and resolved by this facade.</para>
    ///     <para xml:lang="zh-CN">此门面用于注册和解析动态值的枚举类型。</para>
    /// </typeparam>
    public sealed class ModDynamicEnumValueRegistry<TEnum> where TEnum : struct, Enum
    {
        internal ModDynamicEnumValueRegistry(string modId)
        {
            ModId = modId;
        }

        /// <summary>
        ///     <para xml:lang="en">Identifier of the mod that owns values registered through this facade.</para>
        ///     <para xml:lang="zh-CN">拥有通过此门面所注册值的模组标识符。</para>
        /// </summary>
        public string ModId { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a value owned by this registry's mod using the enum type's configured category
        ///         segment.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用该枚举类型配置的类别段注册归属此注册表模组的值。</para>
        /// </summary>
        /// <param name="localStem">
        ///     <para xml:lang="en">
        ///         Mod-local name stem combined with <see cref="ModId" /> and the enum category segment to build
        ///         the canonical ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">与 <see cref="ModId" /> 及枚举类别段组合以构建规范 ID 的模组本地名称词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Registered <see cref="DynamicEnumValueDefinition{TEnum}" /> containing the canonical ID and
        ///         minted <typeparamref name="TEnum" /> value.
        ///     </para>
        ///     <para xml:lang="zh-CN">包含规范 ID 及生成后 <typeparamref name="TEnum" /> 值的已注册 <see cref="DynamicEnumValueDefinition{TEnum}" />。</para>
        /// </returns>
        public DynamicEnumValueDefinition<TEnum> RegisterOwned(string localStem)
        {
            return DynamicEnumValueRegistry<TEnum>.RegisterOwned(ModId, localStem);
        }

        /// <summary>
        ///     <para xml:lang="en">Builds the canonical owned ID for <paramref name="localStem" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="localStem" /> 构建规范的归属 ID。</para>
        /// </summary>
        /// <param name="localStem">
        ///     <para xml:lang="en">Mod-local name stem to format into a canonical owned identifier.</para>
        ///     <para xml:lang="zh-CN">要格式化为规范归属标识符的模组本地名称词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Canonical owned identifier scoped to <see cref="ModId" /> and the enum category segment.</para>
        ///     <para xml:lang="zh-CN">限定在 <see cref="ModId" /> 和该枚举类别段下的规范归属标识符。</para>
        /// </returns>
        public string GetOwnedId(string localStem)
        {
            return DynamicEnumValueRegistry<TEnum>.GetOwnedId(ModId, localStem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns and records the deterministic value for the canonical owned ID without registering a
        ///         definition.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回并登记规范归属 ID 对应的确定性值，但不注册定义。</para>
        /// </summary>
        /// <param name="localStem">
        ///     <para xml:lang="en">Mod-local name stem identifying the target enum value.</para>
        ///     <para xml:lang="zh-CN">用于标识目标枚举值的模组本地名称词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Deterministic <typeparamref name="TEnum" /> value minted and recorded for the canonical owned ID.</para>
        ///     <para xml:lang="zh-CN">为规范归属 ID 生成并登记的确定性 <typeparamref name="TEnum" /> 值。</para>
        /// </returns>
        public TEnum GetOwnedValue(string localStem)
        {
            return DynamicEnumValueRegistry<TEnum>.GetValue(GetOwnedId(localStem));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the registered value for the canonical owned ID, or computes it without failing on hash
        ///         collisions or adding a minter reverse lookup.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回规范归属 ID 的已注册值；未注册时则直接计算，且不会因哈希碰撞而失败，也不会加入生成器的反向查找。</para>
        /// </summary>
        /// <param name="localStem">
        ///     <para xml:lang="en">Mod-local name stem identifying the target enum value.</para>
        ///     <para xml:lang="zh-CN">用于标识目标枚举值的模组本地名称词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Registered or computed <typeparamref name="TEnum" /> value for the canonical owned ID without
        ///         failing on hash collisions or mutating reverse-lookup state.
        ///     </para>
        ///     <para xml:lang="zh-CN">规范归属 ID 对应的已注册或直接计算得到的 <typeparamref name="TEnum" /> 值，不会因哈希碰撞失败或修改反向查找状态。</para>
        /// </returns>
        public TEnum GetOwnedValueIgnoringCollisions(string localStem)
        {
            return DynamicEnumValueRegistry<TEnum>.GetValueIgnoringCollisions(GetOwnedId(localStem));
        }
    }
}
