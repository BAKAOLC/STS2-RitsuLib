namespace STS2RitsuLib.Content
{
    public sealed partial class ModContentRegistry
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Normalizes a character entry key by trimming it and converting it to invariant uppercase.
        ///     </para>
        ///     <para xml:lang="zh-CN">通过去除首尾空白并转换为固定区域性大写来规范化角色条目键。</para>
        /// </summary>
        /// <param name="characterEntry">
        ///     <para xml:lang="en">The raw character entry key to normalize.</para>
        ///     <para xml:lang="zh-CN">要规范化的原始角色条目键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The trimmed, invariant-uppercase character entry key.</para>
        ///     <para xml:lang="zh-CN">去除首尾空白并转换为固定区域性大写后的角色条目键。</para>
        /// </returns>
        public static string NormalizeCharacterAssetEntryKey(string characterEntry)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(characterEntry);
            return characterEntry.Trim().ToUpperInvariant();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Normalizes a model <c>Id.Entry</c> segment by trimming it and converting it to invariant
        ///         uppercase.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过去除首尾空白并转换为固定区域性大写来规范化模型 <c>Id.Entry</c> 段。
        ///     </para>
        /// </summary>
        /// <param name="modelIdEntry">
        ///     <para xml:lang="en">The raw model <c>Id.Entry</c> segment to normalize.</para>
        ///     <para xml:lang="zh-CN">要规范化的原始模型 <c>Id.Entry</c> 段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The trimmed, invariant-uppercase model entry key.</para>
        ///     <para xml:lang="zh-CN">去除首尾空白并转换为固定区域性大写后的模型条目键。</para>
        /// </returns>
        public static string NormalizeOwnedModelIdEntry(string modelIdEntry)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modelIdEntry);
            return modelIdEntry.Trim().ToUpperInvariant();
        }
    }
}
