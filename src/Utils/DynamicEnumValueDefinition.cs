namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes an immutable mod-owned dynamic enum value registered through
    ///         <see cref="DynamicEnumValueRegistry{TEnum}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">表示通过 <see cref="DynamicEnumValueRegistry{TEnum}" /> 注册的模组归属动态枚举值定义。</para>
    /// </summary>
    /// <typeparam name="TEnum">
    ///     <para xml:lang="en">The 32-bit-backed enum type extended by this definition.</para>
    ///     <para xml:lang="zh-CN">此定义所扩展的 32 位底层枚举类型。</para>
    /// </typeparam>
    /// <param name="ModId">
    ///     <para xml:lang="en">Identifier of the mod that owns and registered this dynamic enum value.</para>
    ///     <para xml:lang="zh-CN">拥有并注册此动态枚举值的模组标识符。</para>
    /// </param>
    /// <param name="Id">
    ///     <para xml:lang="en">Normalized canonical string identifier associated with the enum value.</para>
    ///     <para xml:lang="zh-CN">与该枚举值关联的规范化字符串标识符。</para>
    /// </param>
    /// <param name="Value">
    ///     <para xml:lang="en">Deterministically minted <typeparamref name="TEnum" /> value.</para>
    ///     <para xml:lang="zh-CN">确定性生成的 <typeparamref name="TEnum" /> 枚举值。</para>
    /// </param>
    public sealed record DynamicEnumValueDefinition<TEnum>(string ModId, string Id, TEnum Value)
        where TEnum : struct, Enum;
}
