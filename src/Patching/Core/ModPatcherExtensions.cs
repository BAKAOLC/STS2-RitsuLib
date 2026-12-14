using System.Reflection;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Builders;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Patching.Rules;

namespace STS2RitsuLib.Patching.Core
{
    /// <summary>
    ///     <para xml:lang="en">Provides extension methods for registering and applying patches through <see cref="ModPatcher" />.</para>
    ///     <para xml:lang="zh-CN">提供通过 <see cref="ModPatcher" /> 注册和应用补丁的扩展方法。</para>
    /// </summary>
    public static class ModPatcherExtensions
    {
        /// <summary>
        ///     <para xml:lang="en">Generates patches from <paramref name="rule" /> across <paramref name="assemblies" /> and registers them on <paramref name="patcher" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="rule" /> 扫描 <paramref name="assemblies" /> 生成补丁，并注册到 <paramref name="patcher" />。</para>
        /// </summary>
        /// <param name="patcher">
        ///     <para xml:lang="en">Patcher instance that receives the generated patches.</para>
        ///     <para xml:lang="zh-CN">接收生成补丁的补丁器实例。</para>
        /// </param>
        /// <param name="rule">
        ///     <para xml:lang="en">Rule used to match target methods and build patch metadata.</para>
        ///     <para xml:lang="zh-CN">用于匹配目标方法并生成补丁元数据的规则。</para>
        /// </param>
        /// <param name="assemblies">
        ///     <para xml:lang="en">Assemblies scanned by <paramref name="rule" />.</para>
        ///     <para xml:lang="zh-CN">供 <paramref name="rule" /> 扫描的程序集。</para>
        /// </param>
        public static void RegisterFromRule(this ModPatcher patcher, ModPatchRule rule,
            params ReadOnlySpan<Assembly> assemblies)
        {
            var patches = rule.GeneratePatches(assemblies);
            patcher.RegisterPatches(patches);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers the patch group defined by <typeparamref name="T" /> on <paramref name="patcher" />.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="patcher" /> 上注册由 <typeparamref name="T" /> 定义的补丁组。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Patch group type implementing <see cref="IModPatches" />.</para>
        ///     <para xml:lang="zh-CN">实现 <see cref="IModPatches" /> 的补丁组类型。</para>
        /// </typeparam>
        /// <param name="patcher">
        ///     <para xml:lang="en">Patcher instance that receives the patches.</para>
        ///     <para xml:lang="zh-CN">接收补丁的补丁器实例。</para>
        /// </param>
        public static void RegisterPatches<T>(this ModPatcher patcher) where T : IModPatches
        {
            T.AddTo(patcher);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates and registers all patches declared by <typeparamref name="TPatch" /> on <paramref name="patcher" />.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="patcher" /> 上创建并注册由 <typeparamref name="TPatch" /> 声明的所有补丁。</para>
        /// </summary>
        /// <typeparam name="TPatch">
        ///     <para xml:lang="en">Patch type implementing <see cref="IPatchMethod" />.</para>
        ///     <para xml:lang="zh-CN">实现 <see cref="IPatchMethod" /> 的补丁类型。</para>
        /// </typeparam>
        /// <param name="patcher">
        ///     <para xml:lang="en">Patcher instance that receives the patches.</para>
        ///     <para xml:lang="zh-CN">接收补丁的补丁器实例。</para>
        /// </param>
        public static void RegisterPatch<TPatch>(this ModPatcher patcher) where TPatch : IPatchMethod
        {
            var patchInfos = IPatchMethod.CreatePatchInfos<TPatch>();
            patcher.RegisterPatches(patchInfos);
        }

        internal static bool RegisterOptionalPatch<TPatch>(this ModPatcher patcher) where TPatch : IPatchMethod
        {
            try
            {
                var patchInfos = IPatchMethod.CreatePatchInfos<TPatch>();
                patcher.RegisterPatches(patchInfos);
                return true;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                var patchId = SafeGetOptionalPatchId<TPatch>();
                var root = ex.GetBaseException();
                patcher.Logger.Warn(
                    $"[Patcher] Skipped optional patch registration '{patchId}' ({typeof(TPatch).FullName}): {root.GetType().Name}: {root.Message}");
                RitsuDiagnosticStore.RecordIssue(new(
                    RitsuDiagnosticSeverity.Warning,
                    RitsuDiagnosticCategory.FrameworkDegradedFeature,
                    RitsuDiagnosticConfidence.Medium,
                    false,
                    $"optional_patch_registration_failed|{patchId}",
                    "ModPatcher.RegisterOptionalPatch",
                    $"Optional feature patch '{patchId}' unavailable",
                    $"Failed to resolve targets during optional patch registration for {typeof(TPatch).Name}: {root.Message}",
                    TechnicalDetails: ex.ToString()));
                return false;
            }
        }

        private static string SafeGetOptionalPatchId<TPatch>() where TPatch : IPatchMethod
        {
            try
            {
                return TPatch.PatchId;
            }
            catch
            {
                return typeof(TPatch).Name;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Registers and immediately applies the runtime-discovered patches collected by <paramref name="builder" />.</para>
        ///     <para xml:lang="zh-CN">注册并立即应用由 <paramref name="builder" /> 收集的运行时补丁。</para>
        /// </summary>
        /// <param name="patcher">
        ///     <para xml:lang="en">Patcher instance used to apply the dynamic patches.</para>
        ///     <para xml:lang="zh-CN">用于应用动态补丁的补丁器实例。</para>
        /// </param>
        /// <param name="builder">
        ///     <para xml:lang="en">Builder holding the dynamic patches to apply.</para>
        ///     <para xml:lang="zh-CN">保存待应用动态补丁的构建器。</para>
        /// </param>
        /// <param name="rollbackOnCriticalFailure">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, attempts to remove all patches owned by <paramref name="patcher" /> if
        ///         any critical patch fails. Defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，若任意严重补丁应用失败，则尝试移除 <paramref name="patcher" /> 拥有的所有补丁。默认值为
        ///         <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if no critical patch failed; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">未发生严重补丁失败时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="builder" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="builder" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static bool ApplyDynamic(this ModPatcher patcher, DynamicPatchBuilder builder,
            bool rollbackOnCriticalFailure = false)
        {
            ArgumentNullException.ThrowIfNull(builder);
            return patcher.ApplyDynamicPatches(builder.Patches, rollbackOnCriticalFailure);
        }
    }
}
