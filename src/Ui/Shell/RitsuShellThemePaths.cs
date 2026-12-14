using System.Security.Cryptography;
using System.Text;
using Godot;
using STS2RitsuLib.Utils.Persistence;

namespace STS2RitsuLib.Ui.Shell
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides paths to the shell-theme directory within global mod data.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供全局模组数据中 Shell 主题目录的路径。
    ///     </para>
    /// </summary>
    public static class RitsuShellThemePaths
    {
        private static readonly HashSet<string> ReservedWindowsNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the virtual <c>user://</c> path to the shell-theme directory.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 Shell 主题目录的虚拟 <c>user://</c> 路径。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The virtual path to the shell-theme directory.</para>
        ///     <para xml:lang="zh-CN">Shell 主题目录的虚拟路径。</para>
        /// </returns>
        public static string GetShellThemesDirectoryVirtual()
        {
            var basePath = ProfileManager.GetBasePath(SaveScope.Global, 0);
            return $"{basePath}/{Const.ShellThemesDirectoryName}";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves the shell-theme directory to an absolute path and creates the directory when necessary.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 Shell 主题目录解析为绝对路径，并在需要时创建该目录。
        ///     </para>
        /// </summary>
        /// <param name="absolutePath">
        ///     <para xml:lang="en">
        ///         Receives the resolved absolute path. The value may contain the attempted path when the method
        ///         returns <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收解析后的绝对路径。方法返回 <see langword="false" /> 时，该值仍可能包含尝试使用的路径。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the directory is available; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若目录可用，则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryEnsureShellThemesDirectory(out string absolutePath)
        {
            absolutePath = "";
            try
            {
                var virtualPath = GetShellThemesDirectoryVirtual();
                absolutePath = ProjectSettings.GlobalizePath(virtualPath);
                Directory.CreateDirectory(absolutePath);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the virtual <c>user://</c> path to the disk themes directory for a specific module.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取指定模块的磁盘主题目录的虚拟 <c>user://</c> 路径。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Module identifier whose theme directory path is requested.</para>
        ///     <para xml:lang="zh-CN">要获取主题目录路径的模块标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The virtual path to the module's disk theme directory.</para>
        ///     <para xml:lang="zh-CN">该模块磁盘主题目录的虚拟路径。</para>
        /// </returns>
        public static string GetModuleThemesDirectoryVirtual(string moduleId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
            return $"{GetShellThemesDirectoryVirtual()}/modules/{NormalizeModuleDirectorySlug(moduleId)}";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves a module's theme directory to an absolute path and optionally creates it.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将模块的磁盘主题目录解析为绝对路径，并可选择自动创建该目录。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Module identifier whose theme directory is resolved.</para>
        ///     <para xml:lang="zh-CN">要解析主题目录的模块标识符。</para>
        /// </param>
        /// <param name="absolutePath">
        ///     <para xml:lang="en">
        ///         Receives the resolved absolute directory path. The value may contain the attempted path when
        ///         directory creation fails and the method returns <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收解析后的绝对目录路径。目录创建失败且方法返回 <see langword="false" /> 时，该值仍可能包含尝试使用的路径。
        ///     </para>
        /// </param>
        /// <param name="createDirectory">
        ///     <para xml:lang="en">When <see langword="true" />, ensures the directory exists on disk.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时确保该目录在磁盘上存在。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the path was resolved safely; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若路径安全解析成功则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryResolveModuleThemesDirectory(
            string moduleId,
            out string absolutePath,
            bool createDirectory = false)
        {
            absolutePath = "";
            if (string.IsNullOrWhiteSpace(moduleId))
                return false;

            try
            {
                var virtualPath = GetModuleThemesDirectoryVirtual(moduleId);
                absolutePath = ProjectSettings.GlobalizePath(virtualPath);
                if (createDirectory)
                    Directory.CreateDirectory(absolutePath);

                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static string NormalizeModuleDirectorySlug(string moduleId)
        {
            var normalized = moduleId.Trim().ToLowerInvariant();
            var builder = new StringBuilder(normalized.Length);
            var transformed = false;

            foreach (var ch in normalized)
                if (ch is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_')
                {
                    builder.Append(ch);
                }
                else
                {
                    builder.Append('_');
                    transformed = true;
                }

            var rawSlug = builder.ToString();
            var slug = rawSlug.Trim('_');
            if (slug.Length != rawSlug.Length)
                transformed = true;
            if (slug.Length == 0 || ReservedWindowsNames.Contains(slug))
            {
                transformed = true;
                slug = slug.Length == 0 ? "module" : $"mod_{slug}";
            }

            if (!transformed)
                return slug;

            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
            var suffix = Convert.ToHexString(hashBytes.AsSpan(0, 4)).ToLowerInvariant();
            return $"{slug}_{suffix}";
        }
    }
}
