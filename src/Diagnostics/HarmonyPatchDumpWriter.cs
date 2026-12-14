using System.Reflection;
using System.Text;
using Godot;
using HarmonyLib;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Patching.Diagnostics;
using FileAccess = System.IO.FileAccess;

namespace STS2RitsuLib.Diagnostics
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Writes a UTF-8 text report of all methods patched through Harmony.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将所有通过 Harmony 补丁的方法写入 UTF-8 文本报告。
    ///     </para>
    /// </summary>
    internal static class HarmonyPatchDumpWriter
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves <c>user://</c> and <c>res://</c> paths through Godot and returns an absolute filesystem path.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 Godot 解析 <c>user://</c> 和 <c>res://</c> 路径，并返回绝对文件系统路径。
        ///     </para>
        /// </summary>
        internal static string? TryResolveFilesystemPath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
                return null;

            var trimmed = rawPath.Trim();
            try
            {
                if (trimmed.StartsWith("user://", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
                    return ProjectSettings.GlobalizePath(trimmed);

                return Path.GetFullPath(trimmed);
            }
            catch
            {
                return null;
            }
        }

        internal static bool TryWrite(string filesystemPath, out string? errorMessage)
        {
            errorMessage = null;
            try
            {
                var dir = Path.GetDirectoryName(filesystemPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                using var fileStream =
                    new FileStream(filesystemPath, FileMode.Create, FileAccess.Write, FileShare.Read);
                using var streamWriter = new StreamWriter(fileStream, Encoding.UTF8);
                WriteReport(streamWriter);
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        private static void WriteReport(StreamWriter streamWriter)
        {
            streamWriter.WriteLine("=======================================================");
            streamWriter.WriteLine("===          Harmony Patch Dump Report             ===");
            streamWriter.WriteLine("=======================================================");
            streamWriter.WriteLine($"Generated at: {DateTime.Now:O}");
            streamWriter.WriteLine($"User data dir: {OS.GetUserDataDir()}");
            streamWriter.WriteLine("=======================================================");
            streamWriter.WriteLine();

            var allPatchedMethods = Harmony.GetAllPatchedMethods()
                .OrderBy(m => m.DeclaringType?.FullName ?? "Unknown")
                .ThenBy(m => m.Name)
                .ToList();
            var attributionSnapshot = Sts2ModManagerCompat.CaptureModAttributionSnapshot();

            var methodCount = 0;
            var totalPrefixes = 0;
            var totalPostfixes = 0;
            var totalTranspilers = 0;
            var totalFinalizers = 0;
            var totalInnerPrefixes = 0;
            var totalInnerPostfixes = 0;

            foreach (var patchedMethod in allPatchedMethods)
            {
                methodCount++;
                var counts = LogPatchedMethodInfo(patchedMethod, attributionSnapshot, streamWriter);
                totalPrefixes += counts.Prefixes;
                totalPostfixes += counts.Postfixes;
                totalTranspilers += counts.Transpilers;
                totalFinalizers += counts.Finalizers;
                totalInnerPrefixes += counts.InnerPrefixes;
                totalInnerPostfixes += counts.InnerPostfixes;
                streamWriter.WriteLine();
            }

            var totalAll = totalPrefixes + totalPostfixes + totalTranspilers + totalFinalizers +
                           totalInnerPrefixes + totalInnerPostfixes;
            streamWriter.WriteLine("=======================================================");
            streamWriter.WriteLine("===                   Summary                      ===");
            streamWriter.WriteLine("=======================================================");
            streamWriter.WriteLine($"Total Patched Methods:  {methodCount}");
            streamWriter.WriteLine($"  - Prefix patches:     {totalPrefixes}");
            streamWriter.WriteLine($"  - Postfix patches:    {totalPostfixes}");
            streamWriter.WriteLine($"  - Transpiler patches: {totalTranspilers}");
            streamWriter.WriteLine($"  - Finalizer patches:  {totalFinalizers}");
            streamWriter.WriteLine($"  - InnerPrefix:        {totalInnerPrefixes}");
            streamWriter.WriteLine($"  - InnerPostfix:       {totalInnerPostfixes}");
            streamWriter.WriteLine($"  - Total patches:      {totalAll}");
            streamWriter.WriteLine("=======================================================");
        }

        private static PatchCollectionCounts LogPatchedMethodInfo(
            MethodBase methodBase,
            Sts2ModAttributionSnapshot attributionSnapshot,
            StreamWriter streamWriter)
        {
            var snapshot = HarmonyPatchDiagnostics.InspectTargetPatches(methodBase, attributionSnapshot);
            if (snapshot.Entries.Count == 0 && snapshot.IsComplete)
                return default;

            var declaringType = methodBase.DeclaringType?.FullName ?? "Unknown";
            streamWriter.WriteLine($"┌─ [{declaringType}]");
            streamWriter.WriteLine($"│  Method: {snapshot.TargetSignature}");
            if (!snapshot.IsComplete)
                streamWriter.WriteLine(
                    $"│  Warning: Patch snapshot incomplete ({snapshot.ReadError ?? "read failure"})");
            streamWriter.WriteLine("│");

            var sb = new StringBuilder();
            HarmonyPatchDiagnostics.AppendSixCollectionDetails(sb, snapshot, "│  ");
            if (sb.Length > 0)
                streamWriter.Write(sb.ToString());

            streamWriter.WriteLine("└─────────────────────────────────────────────────────────────────");

            return new(
                snapshot.CountByKind(HarmonyPatchKind.Prefix),
                snapshot.CountByKind(HarmonyPatchKind.Postfix),
                snapshot.CountByKind(HarmonyPatchKind.Transpiler),
                snapshot.CountByKind(HarmonyPatchKind.Finalizer),
                snapshot.CountByKind(HarmonyPatchKind.InnerPrefix),
                snapshot.CountByKind(HarmonyPatchKind.InnerPostfix));
        }

        private readonly record struct PatchCollectionCounts(
            int Prefixes,
            int Postfixes,
            int Transpilers,
            int Finalizers,
            int InnerPrefixes,
            int InnerPostfixes);
    }
}
