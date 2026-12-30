using STS2RitsuLib.Patching.Diagnostics;
using STS2RitsuLib.Telemetry.Diagnostics;

namespace STS2RitsuLib.Utils.HarmonyIl
{
    /// <summary>
    ///     <para xml:lang="en">Safe wrappers for Harmony patches that replace or compose asynchronous return values.</para>
    ///     <para xml:lang="zh-CN">用于 Harmony 补丁替换或组合异步返回值的安全包装器。</para>
    /// </summary>
    public static class HarmonyAsyncTaskBridge
    {
        private const string TelemetrySurface = "ritsulib_harmony_async_task_bridge";

        /// <summary>
        ///     <para xml:lang="en">Awaits <paramref name="continuation" /> before awaiting the original task.</para>
        ///     <para xml:lang="zh-CN">在等待原始任务前等待 <paramref name="continuation" /> 完成。</para>
        /// </summary>
        /// <param name="originalTask">
        ///     <para xml:lang="en">Original task returned by the patched method.</para>
        ///     <para xml:lang="zh-CN">被补丁方法返回的原始任务。</para>
        /// </param>
        /// <param name="continuation">
        ///     <para xml:lang="en">Asynchronous callback awaited before <paramref name="originalTask" />.</para>
        ///     <para xml:lang="zh-CN">在等待 <paramref name="originalTask" /> 之前执行的异步回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after both <paramref name="continuation" /> and <paramref name="originalTask" /> finish.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="continuation" /> 与 <paramref name="originalTask" /> 均完成后结束的任务。</para>
        /// </returns>
        public static async Task Before(Task originalTask, Func<Task> continuation)
        {
            HarmonyNullTaskResultDiagnostics.ThrowIfNull(originalTask);
            ArgumentNullException.ThrowIfNull(continuation);

            await InvokeContinuation(continuation);
            await originalTask;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs <paramref name="continuation" /> before awaiting the original task and returns the
        ///         original result.
        ///     </para>
        ///     <para xml:lang="zh-CN">在等待原始任务前运行 <paramref name="continuation" />，并返回原始结果。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Result type of <paramref name="originalTask" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="originalTask" /> 的结果类型。</para>
        /// </typeparam>
        /// <param name="originalTask">
        ///     <para xml:lang="en">Original task returned by the patched method.</para>
        ///     <para xml:lang="zh-CN">被补丁方法返回的原始任务。</para>
        /// </param>
        /// <param name="continuation">
        ///     <para xml:lang="en">Asynchronous callback awaited before <paramref name="originalTask" />.</para>
        ///     <para xml:lang="zh-CN">在等待 <paramref name="originalTask" /> 之前执行的异步回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A task that completes after <paramref name="continuation" /> and <paramref name="originalTask" />,
        ///         yielding the original task's result.
        ///     </para>
        ///     <para xml:lang="zh-CN">在 <paramref name="continuation" /> 与 <paramref name="originalTask" /> 完成后结束并返回原始结果的任务。</para>
        /// </returns>
        public static async Task<T> Before<T>(Task<T> originalTask, Func<Task> continuation)
        {
            HarmonyNullTaskResultDiagnostics.ThrowIfNull(originalTask);
            ArgumentNullException.ThrowIfNull(continuation);

            await InvokeContinuation(continuation);
            return await originalTask;
        }

        /// <summary>
        ///     <para xml:lang="en">Runs <paramref name="continuation" /> after the original task completes.</para>
        ///     <para xml:lang="zh-CN">在原始任务完成后运行 <paramref name="continuation" />。</para>
        /// </summary>
        /// <param name="originalTask">
        ///     <para xml:lang="en">Original task returned by the patched method.</para>
        ///     <para xml:lang="zh-CN">被补丁方法返回的原始任务。</para>
        /// </param>
        /// <param name="continuation">
        ///     <para xml:lang="en">Synchronous callback invoked after <paramref name="originalTask" /> completes.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="originalTask" /> 完成后执行的同步回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after <paramref name="originalTask" /> and <paramref name="continuation" /> finish.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="originalTask" /> 与 <paramref name="continuation" /> 均完成后结束的任务。</para>
        /// </returns>
        public static async Task After(Task originalTask, Action continuation)
        {
            HarmonyNullTaskResultDiagnostics.ThrowIfNull(originalTask);
            ArgumentNullException.ThrowIfNull(continuation);

            await originalTask;
            InvokeContinuation(continuation);
        }

        /// <summary>
        ///     <para xml:lang="en">Runs <paramref name="continuation" /> after the original task completes.</para>
        ///     <para xml:lang="zh-CN">在原始任务完成后运行 <paramref name="continuation" />。</para>
        /// </summary>
        /// <param name="originalTask">
        ///     <para xml:lang="en">Original task returned by the patched method.</para>
        ///     <para xml:lang="zh-CN">被补丁方法返回的原始任务。</para>
        /// </param>
        /// <param name="continuation">
        ///     <para xml:lang="en">Asynchronous callback awaited after <paramref name="originalTask" /> completes.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="originalTask" /> 完成后等待执行的异步回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after <paramref name="originalTask" /> and <paramref name="continuation" /> finish.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="originalTask" /> 与 <paramref name="continuation" /> 均完成后结束的任务。</para>
        /// </returns>
        public static async Task After(Task originalTask, Func<Task> continuation)
        {
            HarmonyNullTaskResultDiagnostics.ThrowIfNull(originalTask);
            ArgumentNullException.ThrowIfNull(continuation);

            await originalTask;
            await InvokeContinuation(continuation);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs <paramref name="continuation" /> after the original task completes and returns the
        ///         original result.
        ///     </para>
        ///     <para xml:lang="zh-CN">在原始任务完成后运行 <paramref name="continuation" />，并返回原始结果。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Result type of <paramref name="originalTask" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="originalTask" /> 的结果类型。</para>
        /// </typeparam>
        /// <param name="originalTask">
        ///     <para xml:lang="en">Original task returned by the patched method.</para>
        ///     <para xml:lang="zh-CN">被补丁方法返回的原始任务。</para>
        /// </param>
        /// <param name="continuation">
        ///     <para xml:lang="en">Synchronous callback receiving the completed result of <paramref name="originalTask" />.</para>
        ///     <para xml:lang="zh-CN">接收 <paramref name="originalTask" /> 完成结果的同步回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A task that completes after <paramref name="originalTask" /> and <paramref name="continuation" />,
        ///         yielding the original task's result.
        ///     </para>
        ///     <para xml:lang="zh-CN">在 <paramref name="originalTask" /> 与 <paramref name="continuation" /> 完成后结束并返回原始结果的任务。</para>
        /// </returns>
        public static async Task<T> After<T>(Task<T> originalTask, Action<T> continuation)
        {
            HarmonyNullTaskResultDiagnostics.ThrowIfNull(originalTask);
            ArgumentNullException.ThrowIfNull(continuation);

            var result = await originalTask;
            InvokeContinuation(() => continuation(result));
            return result;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs <paramref name="continuation" /> after the original task completes and returns the
        ///         original result.
        ///     </para>
        ///     <para xml:lang="zh-CN">在原始任务完成后运行 <paramref name="continuation" />，并返回原始结果。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Result type of <paramref name="originalTask" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="originalTask" /> 的结果类型。</para>
        /// </typeparam>
        /// <param name="originalTask">
        ///     <para xml:lang="en">Original task returned by the patched method.</para>
        ///     <para xml:lang="zh-CN">被补丁方法返回的原始任务。</para>
        /// </param>
        /// <param name="continuation">
        ///     <para xml:lang="en">Asynchronous callback receiving the completed result of <paramref name="originalTask" />.</para>
        ///     <para xml:lang="zh-CN">接收 <paramref name="originalTask" /> 完成结果的异步回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A task that completes after <paramref name="originalTask" /> and <paramref name="continuation" />,
        ///         yielding the original task's result.
        ///     </para>
        ///     <para xml:lang="zh-CN">在 <paramref name="originalTask" /> 与 <paramref name="continuation" /> 完成后结束并返回原始结果的任务。</para>
        /// </returns>
        public static async Task<T> After<T>(Task<T> originalTask, Func<T, Task> continuation)
        {
            HarmonyNullTaskResultDiagnostics.ThrowIfNull(originalTask);
            ArgumentNullException.ThrowIfNull(continuation);

            var result = await originalTask;
            await InvokeContinuation(() => continuation(result));
            return result;
        }

        /// <summary>
        ///     <para xml:lang="en">Replaces the original task with <paramref name="replacement" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="replacement" /> 替换原始任务。</para>
        /// </summary>
        /// <param name="originalTask">
        ///     <para xml:lang="en">Original task passed to <paramref name="replacement" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <paramref name="replacement" /> 的原始任务。</para>
        /// </param>
        /// <param name="replacement">
        ///     <para xml:lang="en">Callback that produces the replacement task from <paramref name="originalTask" />.</para>
        ///     <para xml:lang="zh-CN">根据 <paramref name="originalTask" /> 生成替换任务的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the completion of the task returned by <paramref name="replacement" />.</para>
        ///     <para xml:lang="zh-CN">表示 <paramref name="replacement" /> 所返回任务完成状态的任务。</para>
        /// </returns>
        public static async Task Replace(Task originalTask, Func<Task, Task> replacement)
        {
            HarmonyNullTaskResultDiagnostics.ThrowIfNull(originalTask);
            ArgumentNullException.ThrowIfNull(replacement);

            await InvokeContinuation(() => replacement(originalTask));
        }

        /// <summary>
        ///     <para xml:lang="en">Replaces the original task with <paramref name="replacement" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="replacement" /> 替换原始任务。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Result type of <paramref name="originalTask" /> and the replacement task.</para>
        ///     <para xml:lang="zh-CN"><paramref name="originalTask" /> 及替换任务的结果类型。</para>
        /// </typeparam>
        /// <param name="originalTask">
        ///     <para xml:lang="en">Original task passed to <paramref name="replacement" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <paramref name="replacement" /> 的原始任务。</para>
        /// </param>
        /// <param name="replacement">
        ///     <para xml:lang="en">Callback that produces the replacement task from <paramref name="originalTask" />.</para>
        ///     <para xml:lang="zh-CN">根据 <paramref name="originalTask" /> 生成替换任务的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task yielding the result of the task returned by <paramref name="replacement" />.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="replacement" /> 所生成任务结果的任务。</para>
        /// </returns>
        public static async Task<T> Replace<T>(Task<T> originalTask, Func<Task<T>, Task<T>> replacement)
        {
            HarmonyNullTaskResultDiagnostics.ThrowIfNull(originalTask);
            ArgumentNullException.ThrowIfNull(replacement);

            return await InvokeContinuation(() => replacement(originalTask));
        }

        private static void InvokeContinuation(Action continuation)
        {
            try
            {
                continuation();
            }
            catch (Exception ex)
            {
                DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(ex, TelemetrySurface);
                throw;
            }
        }

        private static async Task InvokeContinuation(Func<Task> continuation)
        {
            try
            {
                await continuation();
            }
            catch (Exception ex)
            {
                DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(ex, TelemetrySurface);
                throw;
            }
        }

        private static async Task<T> InvokeContinuation<T>(Func<Task<T>> continuation)
        {
            try
            {
                return await continuation();
            }
            catch (Exception ex)
            {
                DiagnosticsTelemetryCollector.CaptureExceptionForAuthorizedApplicants(ex, TelemetrySurface);
                throw;
            }
        }
    }
}
