using Godot;

namespace STS2RitsuLib.Diagnostics.Ui
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Main-thread scene-tree node that pumps pending diagnostic toast alerts while the framework is active.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在框架处于活动状态时于主线程场景树中驱动待发诊断浮动通知的节点。
    ///     </para>
    /// </summary>
    internal sealed partial class RitsuDiagnosticAlertPumpNode : Node
    {
        public override void _Process(double delta)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                QueueFree();
                return;
            }

            RuntimeDiagnosticAlertCoordinator.PumpFrame();
        }
    }
}
