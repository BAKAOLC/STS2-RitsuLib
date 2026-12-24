using Godot;

namespace STS2RitsuLib.Diagnostics.Ui
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Main-thread scene-tree node that pumps pending diagnostic toast alerts, including when framework
    ///         patches are halted so failure diagnostics remain reachable.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在主线程场景树中驱动待发诊断浮动通知的节点（即便框架补丁停用仍保持可用，确保故障诊断可达）。
    ///     </para>
    /// </summary>
    internal sealed partial class RitsuDiagnosticAlertPumpNode : Node
    {
        public override void _Process(double delta)
        {
            RuntimeDiagnosticAlertCoordinator.PumpFrame();
        }
    }
}
