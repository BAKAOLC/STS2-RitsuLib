namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Controls whether a registered mod act can appear in vanilla act-list randomization.
    ///     </para>
    ///     <para xml:lang="zh-CN">控制已注册的模组阶段是否可出现在游戏本体随机生成的阶段列表中。</para>
    /// </summary>
    public interface IModActRandomListPolicy
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when this act is safe to appear organically in generated run act lists;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，该阶段可以自然出现在一局游戏随机生成的阶段列表中；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </summary>
        bool AllowInRandomActList { get; }
    }
}
