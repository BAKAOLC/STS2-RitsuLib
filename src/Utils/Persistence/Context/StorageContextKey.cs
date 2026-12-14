namespace STS2RitsuLib.Utils.Persistence.Context
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Represents a strongly typed key used to store and retrieve a value in
    ///         <see cref="StorageContext" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">表示在 <see cref="StorageContext" /> 中存取值时使用的强类型键。</para>
    /// </summary>
    /// <typeparam name="TValue">
    ///     <para xml:lang="en">Type of value associated with this context key.</para>
    ///     <para xml:lang="zh-CN">与此上下文键关联的值类型。</para>
    /// </typeparam>
    /// <param name="id">
    ///     <para xml:lang="en">Non-empty stable identifier for this context key; leading and trailing whitespace is trimmed.</para>
    ///     <para xml:lang="zh-CN">此上下文键的非空稳定标识符；首尾空白会被自动去除。</para>
    /// </param>
    /// <exception cref="ArgumentException">
    ///     <para xml:lang="en">Thrown when <paramref name="id" /> is <see langword="null" />, empty, or whitespace.</para>
    ///     <para xml:lang="zh-CN">当 <paramref name="id" /> 为 <see langword="null" />、空字符串或仅包含空白字符时引发。</para>
    /// </exception>
    /// <remarks>
    ///     <para xml:lang="en">Each key has a stable string identifier for cross-assembly lookup and diagnostics.</para>
    ///     <para xml:lang="zh-CN">每个键都有稳定的字符串标识符，可用于跨程序集查找和诊断。</para>
    /// </remarks>
    // ReSharper disable once UnusedTypeParameter
    public sealed class StorageContextKey<TValue>(string id)
    {
        /// <summary>
        ///     <para xml:lang="en">Trimmed stable string identifier for this context key.</para>
        ///     <para xml:lang="zh-CN">此上下文键去除首尾空白后的稳定字符串标识符。</para>
        /// </summary>
        public string Id { get; } = string.IsNullOrWhiteSpace(id)
            ? throw new ArgumentException("Context key id must not be empty.", nameof(id))
            : id.Trim();
    }
}
