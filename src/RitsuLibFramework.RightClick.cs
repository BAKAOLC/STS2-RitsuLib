using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interactions.RightClick;

namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        /// <summary>
        ///     <para xml:lang="en">Registers a synchronized right-click binding for models of type <typeparamref name="TModel" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TModel" /> 类型的模型注册同步右键绑定。</para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">The model type handled by this binding.</para>
        ///     <para xml:lang="zh-CN">此绑定处理的模型类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">The identifier of the mod that owns the binding.</para>
        ///     <para xml:lang="zh-CN">拥有该绑定的模组标识符。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">The mod-local identifier stem used to form the binding's qualified ID.</para>
        ///     <para xml:lang="zh-CN">用于构成绑定限定 ID 的模组内局部标识名。</para>
        /// </param>
        /// <param name="canHandle">
        ///     <para xml:lang="en">
        ///         The execution-time guard invoked after each peer resolves the synchronized model. Do not use it for
        ///         local-only UI filtering.
        ///     </para>
        ///     <para xml:lang="zh-CN">执行阶段的判断条件，在各端解析出同步模型后调用。请勿将其用于仅限本地的界面筛选。</para>
        /// </param>
        /// <param name="execute">
        ///     <para xml:lang="en">The synchronized right-click behavior executed when the binding triggers.</para>
        ///     <para xml:lang="zh-CN">绑定触发时同步执行的右键操作。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">The binding priority; bindings with higher values run first.</para>
        ///     <para xml:lang="zh-CN">绑定优先级；数值越高，运行越早。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A disposable handle that unregisters the binding when disposed.</para>
        ///     <para xml:lang="zh-CN">可释放的注册句柄；释放后将注销该绑定。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="modId" /> or <paramref name="localStem" /> is <see langword="null" /> or
        ///         whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="modId" /> 或 <paramref name="localStem" /> 为 <see langword="null" /> 或空白字符串时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="canHandle" /> or <paramref name="execute" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="canHandle" /> 或 <paramref name="execute" /> 为 <see langword="null" /> 时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when a binding with the same qualified ID derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" /> is already registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当由 <paramref name="modId" /> 与 <paramref name="localStem" /> 构成的限定 ID 已被注册时抛出。
        ///     </para>
        /// </exception>
        public static IDisposable RegisterRightClick<TModel>(
            string modId,
            string localStem,
            Func<ModRightClickContext, bool> canHandle,
            Func<ModRightClickExecutionContext, Task> execute,
            int priority = 0)
            where TModel : AbstractModel
        {
            return ModRightClickRegistry.Register<TModel>(modId, localStem, canHandle, execute, priority);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a synchronized right-click binding for models of type <typeparamref name="TModel" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TModel" /> 类型的模型注册同步右键绑定。</para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">The model type handled by this binding.</para>
        ///     <para xml:lang="zh-CN">此绑定处理的模型类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">The identifier of the mod that owns the binding.</para>
        ///     <para xml:lang="zh-CN">拥有该绑定的模组标识符。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">The mod-local identifier stem used to form the binding's qualified ID.</para>
        ///     <para xml:lang="zh-CN">用于构成绑定限定 ID 的模组内局部标识名。</para>
        /// </param>
        /// <param name="execute">
        ///     <para xml:lang="en">The synchronized right-click behavior executed when the binding triggers.</para>
        ///     <para xml:lang="zh-CN">绑定触发时同步执行的右键操作。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">The binding priority; bindings with higher values run first.</para>
        ///     <para xml:lang="zh-CN">绑定优先级；数值越高，运行越早。</para>
        /// </param>
        /// <param name="canHandleLocal">
        ///     <para xml:lang="en">
        ///         An optional local-only fast filter. Check only stable local UI facts here; mutable gameplay state
        ///         should be checked in <paramref name="canExecute" /> or <paramref name="execute" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选且仅在本地运行的快速筛选。此处只应检查稳定的本地界面信息；可变的游戏状态应在 <paramref name="canExecute" /> 或
        ///         <paramref name="execute" /> 中检查。
        ///     </para>
        /// </param>
        /// <param name="canExecute">
        ///     <para xml:lang="en">
        ///         An optional execution-time guard invoked after each peer resolves the synchronized model.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的执行阶段判断条件，在各端解析出同步模型后调用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A disposable handle that unregisters the binding when disposed.</para>
        ///     <para xml:lang="zh-CN">可释放的注册句柄；释放后将注销该绑定。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="modId" /> or <paramref name="localStem" /> is <see langword="null" /> or
        ///         whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="modId" /> 或 <paramref name="localStem" /> 为 <see langword="null" /> 或空白字符串时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="execute" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="execute" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when a binding with the same qualified ID derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" /> is already registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当由 <paramref name="modId" /> 与 <paramref name="localStem" /> 构成的限定 ID 已被注册时抛出。
        ///     </para>
        /// </exception>
        public static IDisposable RegisterRightClick<TModel>(
            string modId,
            string localStem,
            Func<ModRightClickExecutionContext, Task> execute,
            int priority = 0,
            Func<ModRightClickContext, bool>? canHandleLocal = null,
            Func<ModRightClickExecutionContext, bool>? canExecute = null)
            where TModel : AbstractModel
        {
            return ModRightClickRegistry.Register<TModel>(
                modId,
                localStem,
                execute,
                priority,
                canHandleLocal,
                canExecute);
        }
    }
}
