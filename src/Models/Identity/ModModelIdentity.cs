using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Models.Identity
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Runtime-only identity assigned to mutable models when they enter synchronized base-game ownership.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         可变模型进入游戏原版的同步所有关系时，为其分配的仅限运行时身份。
    ///     </para>
    /// </summary>
    /// <param name="Value">
    ///     <para xml:lang="en">Non-zero runtime identity value, or <c>0</c> for <see cref="None" />.</para>
    ///     <para xml:lang="zh-CN">非零的运行时身份值；<see cref="None" /> 时为 <c>0</c>。</para>
    /// </param>
    public readonly record struct ModModelIdentity(uint Value)
    {
        /// <summary>
        ///     <para xml:lang="en">Represents an empty identity.</para>
        ///     <para xml:lang="zh-CN">表示空身份。</para>
        /// </summary>
        public static readonly ModModelIdentity None = new(0);

        /// <summary>
        ///     <para xml:lang="en">Gets whether this identity can be used to resolve a model.</para>
        ///     <para xml:lang="zh-CN">获取此身份是否可用于解析模型。</para>
        /// </summary>
        public bool IsValid => Value != 0;
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Wire token that resolves a model identity while validating the expected model ID.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         用于解析模型身份并验证预期模型 ID 的传输令牌。
    ///     </para>
    /// </summary>
    /// <param name="Identity">
    ///     <para xml:lang="en">Runtime model identity assigned to the target mutable model.</para>
    ///     <para xml:lang="zh-CN">分配给目标可变模型的运行时模型身份。</para>
    /// </param>
    /// <param name="ModelId">
    ///     <para xml:lang="en">Expected canonical <see cref="ModelId" /> validated during resolution.</para>
    ///     <para xml:lang="zh-CN">解析时用于校验的预期规范 <see cref="ModelId" />。</para>
    /// </param>
    public readonly record struct ModModelIdentityToken(ModModelIdentity Identity, ModelId ModelId)
    {
        /// <summary>
        ///     <para xml:lang="en">Gets whether this token can be used to resolve a model.</para>
        ///     <para xml:lang="zh-CN">获取此令牌是否可用于解析模型。</para>
        /// </summary>
        public bool IsValid => Identity.IsValid;
    }
}
