using STS2RitsuLib.Patching.Diagnostics;

namespace STS2RitsuLib.Patching.Models
{
    /// <summary>
    ///     <para xml:lang="en">Represents the result of applying one <see cref="ModPatchInfo" />.</para>
    ///     <para xml:lang="zh-CN">表示应用一个 <see cref="ModPatchInfo" /> 的结果。</para>
    /// </summary>
    /// <param name="modPatchInfo">
    ///     <para xml:lang="en">Patch metadata.</para>
    ///     <para xml:lang="zh-CN">补丁元数据。</para>
    /// </param>
    /// <param name="success">
    ///     <para xml:lang="en">Whether the patch was applied or intentionally ignored.</para>
    ///     <para xml:lang="zh-CN">补丁是否已应用或被有意忽略。</para>
    /// </param>
    /// <param name="errorMessage">
    ///     <para xml:lang="en">Failure or ignore explanation message. Defaults to an empty string.</para>
    ///     <para xml:lang="zh-CN">失败或忽略原因的说明信息。默认为空字符串。</para>
    /// </param>
    /// <param name="exception">
    ///     <para xml:lang="en">Exception thrown while applying the patch, or <see langword="null" /> if none occurred.</para>
    ///     <para xml:lang="zh-CN">应用补丁时抛出的异常；未发生异常时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="ignored">
    ///     <para xml:lang="en">Whether the patch was ignored because its target was missing. Defaults to <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">补丁是否因目标缺失而被忽略。默认值为 <see langword="false" />。</para>
    /// </param>
    public class ModPatchResult(
        ModPatchInfo modPatchInfo,
        bool success,
        string errorMessage = "",
        Exception? exception = null,
        bool ignored = false)
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the patch metadata that was processed.</para>
        ///     <para xml:lang="zh-CN">获取已处理的补丁元数据。</para>
        /// </summary>
        public ModPatchInfo ModPatchInfo { get; } = modPatchInfo;

        /// <summary>
        ///     <para xml:lang="en">Gets whether the patch was applied or intentionally ignored.</para>
        ///     <para xml:lang="zh-CN">获取补丁是否已应用或被有意忽略。</para>
        /// </summary>
        public bool Success { get; } = success;

        /// <summary>
        ///     <para xml:lang="en">Gets the failure or informational message, or an empty string on a plain success.</para>
        ///     <para xml:lang="zh-CN">获取失败或说明性消息；普通成功结果为空字符串。</para>
        /// </summary>
        public string ErrorMessage { get; } = errorMessage;

        /// <summary>
        ///     <para xml:lang="en">Gets the Harmony or reflection exception thrown while applying the patch, or <see langword="null" /> if none occurred.</para>
        ///     <para xml:lang="zh-CN">获取应用补丁时抛出的 Harmony 或反射异常；未发生异常时为 <see langword="null" />。</para>
        /// </summary>
        public Exception? Exception { get; } = exception;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether the patch was skipped because its target was missing and
        ///         <see cref="ModPatchInfo.IgnoreIfTargetMissing" /> was set.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取补丁是否因目标缺失且已设置 <see cref="ModPatchInfo.IgnoreIfTargetMissing" /> 而被跳过。
        ///     </para>
        /// </summary>
        public bool Ignored { get; } = ignored;

        internal PatchFailureDiagnosticReport? DiagnosticReport { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Creates a successful, non-ignored result.</para>
        ///     <para xml:lang="zh-CN">创建表示补丁已成功应用且未被忽略的结果。</para>
        /// </summary>
        /// <param name="modPatchInfo">
        ///     <para xml:lang="en">Metadata of the patch that succeeded.</para>
        ///     <para xml:lang="zh-CN">应用成功的补丁元数据。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="ModPatchResult" /> with <see cref="Success" /> set to <see langword="true" /> and <see cref="Ignored" /> set to <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="Success" /> 为 <see langword="true" /> 且 <see cref="Ignored" /> 为 <see langword="false" /> 的 <see cref="ModPatchResult" />。</para>
        /// </returns>
        public static ModPatchResult CreateSuccess(ModPatchInfo modPatchInfo)
        {
            return new(modPatchInfo, true);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a failure result with an explanation message and optional exception.</para>
        ///     <para xml:lang="zh-CN">创建带有失败说明和可选异常的失败结果。</para>
        /// </summary>
        /// <param name="modPatchInfo">
        ///     <para xml:lang="en">Metadata of the patch that failed.</para>
        ///     <para xml:lang="zh-CN">应用失败的补丁元数据。</para>
        /// </param>
        /// <param name="errorMessage">
        ///     <para xml:lang="en">Explanation of why applying the patch failed.</para>
        ///     <para xml:lang="zh-CN">补丁应用失败原因的说明。</para>
        /// </param>
        /// <param name="exception">
        ///     <para xml:lang="en">Exception thrown during patch application, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">应用补丁期间抛出的异常；无异常时为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="ModPatchResult" /> with <see cref="Success" /> set to <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="Success" /> 为 <see langword="false" /> 的 <see cref="ModPatchResult" />。</para>
        /// </returns>
        public static ModPatchResult CreateFailure(ModPatchInfo modPatchInfo, string errorMessage,
            Exception? exception = null)
        {
            return new(modPatchInfo, false, errorMessage, exception);
        }

        internal static ModPatchResult CreateFailure(
            ModPatchInfo modPatchInfo,
            string errorMessage,
            Exception? exception,
            PatchFailureDiagnosticReport? diagnosticReport)
        {
            return new(modPatchInfo, false, errorMessage, exception)
            {
                DiagnosticReport = diagnosticReport,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a successful ignored result for a missing optional target.</para>
        ///     <para xml:lang="zh-CN">为缺失的可选目标创建成功且已忽略的结果。</para>
        /// </summary>
        /// <param name="modPatchInfo">
        ///     <para xml:lang="en">Metadata of the patch whose optional target was missing.</para>
        ///     <para xml:lang="zh-CN">可选目标缺失的补丁元数据。</para>
        /// </param>
        /// <param name="message">
        ///     <para xml:lang="en">Informational explanation describing why the target was ignored.</para>
        ///     <para xml:lang="zh-CN">描述目标被忽略原因的说明信息。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="ModPatchResult" /> with both <see cref="Success" /> and <see cref="Ignored" /> set to <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="Success" /> 与 <see cref="Ignored" /> 均为 <see langword="true" /> 的 <see cref="ModPatchResult" />。</para>
        /// </returns>
        public static ModPatchResult CreateIgnored(ModPatchInfo modPatchInfo, string message)
        {
            return new(modPatchInfo, true, message, null, true);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Success
                ? Ignored ? $"- {ModPatchInfo.Id}: {ErrorMessage}" : $"✓ {ModPatchInfo.Id}"
                : $"✗ {ModPatchInfo.Id}: {ErrorMessage}";
        }
    }
}
