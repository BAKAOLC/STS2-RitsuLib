namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Identifies where a shell theme definition was loaded from.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         标识 Shell 主题定义的加载来源。
    ///     </para>
    /// </summary>
    public enum RitsuShellThemeSourceKind
    {
        /// <summary>
        ///     <para xml:lang="en">A global theme bundled with RitsuLib.</para>
        ///     <para xml:lang="zh-CN">RitsuLib 内置的全局主题。</para>
        /// </summary>
        Bundled,

        /// <summary>
        ///     <para xml:lang="en">A global theme loaded from the user themes directory on disk.</para>
        ///     <para xml:lang="zh-CN">从磁盘用户主题目录加载的全局主题。</para>
        /// </summary>
        Disk,

        /// <summary>
        ///     <para xml:lang="en">A global theme registered at runtime by a mod.</para>
        ///     <para xml:lang="zh-CN">由模组在运行时注册的全局主题。</para>
        /// </summary>
        ModGlobal,

        /// <summary>
        ///     <para xml:lang="en">A module-scoped theme registered at runtime by a mod.</para>
        ///     <para xml:lang="zh-CN">由模组在运行时注册的模块作用域主题。</para>
        /// </summary>
        ModuleEmbedded,

        /// <summary>
        ///     <para xml:lang="en">A module-scoped theme loaded from the module's disk themes directory.</para>
        ///     <para xml:lang="zh-CN">从模块磁盘主题目录加载的模块作用域主题。</para>
        /// </summary>
        ModuleDisk,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes a registered or discovered theme in <see cref="RitsuShellThemeCatalog" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述 <see cref="RitsuShellThemeCatalog" /> 中已注册或发现的主题元数据。
    ///     </para>
    /// </summary>
    /// <param name="Id">
    ///     <para xml:lang="en">Normalized lowercase theme identifier.</para>
    ///     <para xml:lang="zh-CN">规范化的全小写主题标识符。</para>
    /// </param>
    /// <param name="DisplayName">
    ///     <para xml:lang="en">Optional human-readable display name.</para>
    ///     <para xml:lang="zh-CN">可选的易读显示名称。</para>
    /// </param>
    /// <param name="OwnerModId">
    ///     <para xml:lang="en">Registering mod identifier, or <see langword="null" /> for built-in or user disk themes.</para>
    ///     <para xml:lang="zh-CN">注册该主题的模组标识符；内置或用户磁盘主题为 <see langword="null" />。</para>
    /// </param>
    /// <param name="ModuleId">
    ///     <para xml:lang="en">Owning module identifier for module-scoped themes, or <see langword="null" /> for global themes.</para>
    ///     <para xml:lang="zh-CN">模块主题所属的模块标识符；全局主题为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">Where this theme definition came from.</para>
    ///     <para xml:lang="zh-CN">该主题定义的来源分类。</para>
    /// </param>
    /// <param name="Inherits">
    ///     <para xml:lang="en">Optional parent theme identifier declared by the document.</para>
    ///     <para xml:lang="zh-CN">主题文档声明的可选父主题标识符。</para>
    /// </param>
    public sealed record RitsuShellThemeDescriptor(
        string Id,
        string? DisplayName,
        string? OwnerModId,
        string? ModuleId,
        RitsuShellThemeSourceKind Source,
        string? Inherits)
    {
        /// <summary>
        ///     <para xml:lang="en">Gets whether this descriptor belongs to a module-scoped theme.</para>
        ///     <para xml:lang="zh-CN">获取该描述符是否属于模块作用域主题。</para>
        /// </summary>
        public bool IsModuleTheme => ModuleId != null;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the scope-qualified identifier (<c>module:&lt;id&gt;</c> or <c>global:&lt;id&gt;</c>) that
        ///         unambiguously selects this theme even when a module theme shares an identifier with a global theme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取带作用域前缀的标识符（<c>module:&lt;id&gt;</c> 或 <c>global:&lt;id&gt;</c>），
        ///         即使模块主题与全局主题同名也能无歧义地选中该主题。
        ///     </para>
        /// </summary>
        public string QualifiedId => IsModuleTheme ? $"module:{Id}" : $"global:{Id}";
    }
}
