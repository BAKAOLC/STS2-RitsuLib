using STS2RitsuLib.Telemetry.Diagnostics;

namespace STS2RitsuLib.Telemetry
{
    internal static class TelemetryCaptureFilter
    {
        internal static bool ShouldCapture(
            TelemetryRequest request,
            TelemetryCaptureContext context,
            string applicantId)
        {
            if (ShouldCaptureNoLog(request, context, out var errorMessage))
                return true;

            if (errorMessage != null)
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Capture filter failed for applicant '{applicantId}' and event '{context.EventName}': {errorMessage}");
            return false;
        }

        internal static bool ShouldCaptureNoLog(
            TelemetryRequest request,
            TelemetryCaptureContext context,
            out string? errorMessage)
        {
            errorMessage = null;
            using var diagnosticsScope = new TelemetryDiagnosticsScope();
            var captureFilter = request.CaptureFilter;
            if (captureFilter == null)
                return true;

            try
            {
                return captureFilter(context);
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
    }
}
