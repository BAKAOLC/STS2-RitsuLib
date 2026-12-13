using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Diagnostics.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Observes managed exceptions routed through Godot's native interop exception logger into local
    ///         runtime diagnostics without forwarding them to telemetry.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         观察通过 Godot 原生互操作异常记录器上报的托管异常，并将其仅路由至本地运行时诊断而不上传至遥测。
    ///     </para>
    /// </summary>
    internal sealed class GodotExceptionDiagnosticsPatch : IPatchMethod
    {
        private const string ExceptionUtilsTypeName = "Godot.NativeInterop.ExceptionUtils";

        public static string PatchId => "ritsulib_godot_exception_diagnostics";

        public static string Description =>
            "Observe Godot.NativeInterop.ExceptionUtils managed exceptions for local diagnostics";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            var exceptionUtilsType = FindExceptionUtilsType();
            if (exceptionUtilsType == null)
                return [];

            return
            [
                new(exceptionUtilsType, "LogException", [typeof(Exception)], true),
                new(exceptionUtilsType, "LogUnhandledException", [typeof(Exception)], true),
            ];
        }

        public static void Prefix(Exception? __0)
        {
            if (RitsuLibFramework.IsExecutionHalted || __0 == null)
                return;

            RuntimeExceptionDiagnostics.ObserveException(__0, "godot_exception_utils");
        }

        internal static Type? FindExceptionUtilsType()
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic || assembly.IsCollectible)
                    continue;

                var name = assembly.GetName().Name;
                if (!string.Equals(name, "GodotSharp", StringComparison.OrdinalIgnoreCase))
                    continue;

                var type = assembly.GetType(ExceptionUtilsTypeName, false);
                if (type != null)
                    return type;
            }

            return Type.GetType(ExceptionUtilsTypeName + ", GodotSharp", false);
        }
    }
}
