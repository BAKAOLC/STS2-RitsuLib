namespace STS2RitsuLib.TopBar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines the behavior of a type registered with
    ///         <see cref="Interop.AutoRegistration.RegisterOwnedTopBarButtonAttribute" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         定义带有 <see cref="Interop.AutoRegistration.RegisterOwnedTopBarButtonAttribute" />
    ///         特性的类型在自动注册顶部栏按钮时使用的行为。
    ///     </para>
    /// </summary>
    public interface IModTopBarButtonHandler
    {
        /// <summary>
        ///     <para xml:lang="en">Invoked when the button is released, after its click animation starts.</para>
        ///     <para xml:lang="zh-CN">按钮释放且点击动画开始后调用。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Callback context providing the button definition, local player, and screen helpers.</para>
        ///     <para xml:lang="zh-CN">提供按钮定义、本地玩家和界面辅助方法的回调上下文。</para>
        /// </param>
        void OnClick(ModTopBarButtonContext context);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether the button should be visible. This method runs during
        ///         <see cref="Godot.Node._Process" /> and should remain inexpensive. The default is <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回按钮是否应当可见。此方法会在 <see cref="Godot.Node._Process" /> 中调用，应避免耗时操作。
        ///         默认返回 <see langword="true" />。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Callback context for evaluating button visibility.</para>
        ///     <para xml:lang="zh-CN">用于评估按钮可见性的回调上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> to display the button; <see langword="false" /> to hide it.</para>
        ///     <para xml:lang="zh-CN">返回 <see langword="true" /> 显示按钮，返回 <see langword="false" /> 隐藏按钮。</para>
        /// </returns>
        bool IsVisible(ModTopBarButtonContext context)
        {
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether the associated screen or mode is open. An open button uses the selected-state
        ///         tilt of vanilla top-bar buttons. This method runs during <see cref="Godot.Node._Process" />; the
        ///         default is <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回关联界面或模式是否打开。打开的按钮会使用原版顶部栏按钮的选中状态倾斜效果。
        ///         此方法会在 <see cref="Godot.Node._Process" /> 中调用；默认返回 <see langword="false" />。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Callback context for evaluating the open state.</para>
        ///     <para xml:lang="zh-CN">用于评估打开状态的回调上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> when the button should display its open visual state; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若按钮应显示打开状态的视觉效果则返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        bool IsOpen(ModTopBarButtonContext context)
        {
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the count displayed below the icon. Negative values hide the label. This method runs
        ///         during <see cref="Godot.Node._Process" />; the default is <c>-1</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回显示在图标下方的数量。负数会隐藏标签。此方法会在 <see cref="Godot.Node._Process" /> 中调用；
        ///         默认值为 <c>-1</c>。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Callback context for computing the displayed count.</para>
        ///     <para xml:lang="zh-CN">用于计算显示数量的回调上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A nonnegative count to render below the icon, or a negative value to hide the count label.</para>
        ///     <para xml:lang="zh-CN">显示在图标下方的非负数量；返回负值则隐藏数量标签。</para>
        /// </returns>
        int GetCount(ModTopBarButtonContext context)
        {
            return -1;
        }
    }
}
