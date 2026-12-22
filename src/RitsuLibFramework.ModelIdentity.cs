using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Models.Identity;

namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        /// <summary>
        ///     <para xml:lang="en">Ensures a mutable model has a runtime identity at a deterministic synchronization entry point.</para>
        ///     <para xml:lang="zh-CN">在确定性的同步入口确保可变模型拥有运行时身份。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance to register or look up.</para>
        ///     <para xml:lang="zh-CN">要注册或查找的模型实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The model's existing or newly assigned <see cref="ModModelIdentity" />, or
        ///         <see cref="ModModelIdentity.None" /> if the model is immutable, local-only, not yet attached to a run or
        ///         combat scope, or registration is currently deferred.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         该模型已有或新分配的 <see cref="ModModelIdentity" />；若模型不可变、仅限本地、尚未归属于任何对局或战斗作用域，或当前处于延迟注册状态，则返回
        ///         <see cref="ModModelIdentity.None" />。
        ///     </para>
        /// </returns>
        public static ModModelIdentity EnsureModelIdentity(AbstractModel model)
        {
            ArgumentNullException.ThrowIfNull(model);
            return ModModelIdentityRegistry.EnsureRegistered(model);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to retrieve the runtime identity token assigned to <paramref name="model" />.</para>
        ///     <para xml:lang="zh-CN">尝试获取已分配给 <paramref name="model" /> 的运行时身份令牌。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance to inspect.</para>
        ///     <para xml:lang="zh-CN">要查询的模型实例。</para>
        /// </param>
        /// <param name="token">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the runtime identity token for
        ///         <paramref name="model" />; otherwise, the default token.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时接收 <paramref name="model" /> 的运行时身份令牌；否则为默认值。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="model" /> has an active runtime identity; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="model" /> 具有有效的运行时身份则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Returned tokens are scoped to the lifetime of the originating run or combat scope and must not be
        ///         reused across run restarts or separate unbound scopes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回的令牌仅在所属对局或战斗作用域的生命周期内有效，不应跨对局重启或在不同的未绑定作用域之间复用。
        ///     </para>
        /// </remarks>
        public static bool TryGetModelIdentity(AbstractModel model, out ModModelIdentityToken token)
        {
            ArgumentNullException.ThrowIfNull(model);
            return ModModelIdentityRegistry.TryGetToken(model, out token);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to resolve a runtime identity token to the matching local model instance.</para>
        ///     <para xml:lang="zh-CN">尝试将运行时身份令牌解析为匹配的本地模型实例。</para>
        /// </summary>
        /// <param name="token">
        ///     <para xml:lang="en">Runtime identity token to resolve.</para>
        ///     <para xml:lang="zh-CN">待解析的运行时身份令牌。</para>
        /// </param>
        /// <param name="model">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the resolved local model instance; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时接收解析出的本地模型实例；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="token" /> resolved to an active local model whose model ID
        ///         matches; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="token" /> 成功解析为模型 ID 相符的活动本地模型则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Tokens are only meaningful within the lifetime of the run or combat scope that created them; reusing
        ///         a stale token after a scope is replaced can match an unrelated model with the same numeric identity
        ///         and model ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         令牌仅在创建它的对局或战斗作用域生命周期内具有确定语义；在作用域替换后继续复用旧令牌，可能命中另一作用域中具有相同编号与模型 ID
        ///         的无关模型。
        ///     </para>
        /// </remarks>
        public static bool TryResolveModelIdentity(ModModelIdentityToken token, out AbstractModel model)
        {
            return ModModelIdentityRegistry.TryResolve(token, out model);
        }
    }
}
