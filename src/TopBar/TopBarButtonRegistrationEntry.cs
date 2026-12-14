using STS2RitsuLib.Content;

namespace STS2RitsuLib.TopBar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Declares a top-bar button registration row for content packs. Registering the row with
    ///         <see cref="ModTopBarButtonRegistry" /> performs the corresponding button registration.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         声明内容包的顶部栏按钮注册行。将该行注册到 <see cref="ModTopBarButtonRegistry" /> 时会执行对应的按钮注册。
    ///     </para>
    /// </summary>
    public sealed record TopBarButtonRegistrationEntry
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a registration row for a provided global top-bar button ID.</para>
        ///     <para xml:lang="zh-CN">为给定的全局顶部栏按钮 ID 创建注册行。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The button ID to register.</para>
        ///     <para xml:lang="zh-CN">要注册的按钮 ID。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">The button metadata and click behavior.</para>
        ///     <para xml:lang="zh-CN">按钮元数据和点击行为。</para>
        /// </param>
        public TopBarButtonRegistrationEntry(string id, ModTopBarButtonSpec spec)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentNullException.ThrowIfNull(spec);

            Id = id;
            Spec = spec;
        }

        /// <summary>
        ///     <para xml:lang="en">Global button ID supplied by this registration row.</para>
        ///     <para xml:lang="zh-CN">此注册行提供的全局按钮 ID。</para>
        /// </summary>
        public string Id { get; }

        /// <summary>
        ///     <para xml:lang="en">Button metadata and callbacks applied during registration.</para>
        ///     <para xml:lang="zh-CN">注册期间应用的按钮元数据与回调行为。</para>
        /// </summary>
        public ModTopBarButtonSpec Spec { get; }

        /// <summary>
        ///     <para xml:lang="en">Registers this row with <paramref name="registry" />.</para>
        ///     <para xml:lang="zh-CN">将此行注册到 <paramref name="registry" />。</para>
        /// </summary>
        /// <param name="registry">
        ///     <para xml:lang="en">Target top-bar button registry receiving this entry.</para>
        ///     <para xml:lang="zh-CN">接收此条目的目标顶部栏按钮注册表。</para>
        /// </param>
        public void Register(ModTopBarButtonRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(Id, Spec);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a registration row whose global button ID is qualified from <paramref name="modId" /> and
        ///         <paramref name="localButtonStem" /> through <see cref="ModContentRegistry.GetQualifiedTopBarButtonId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="ModContentRegistry.GetQualifiedTopBarButtonId" />，使用 <paramref name="modId" />
        ///         和 <paramref name="localButtonStem" /> 限定全局按钮 ID 后创建注册行。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Non-empty owning mod identifier used as the ID prefix.</para>
        ///     <para xml:lang="zh-CN">用作 ID 前缀的非空所属模组 ID。</para>
        /// </param>
        /// <param name="localButtonStem">
        ///     <para xml:lang="en">Mod-local button stem combined with <paramref name="modId" /> to derive the global ID.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 组合以派生全局 ID 的模组本地按钮标识符片段。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">Button presentation metadata and callbacks.</para>
        ///     <para xml:lang="zh-CN">按钮的呈现元数据与回调配置。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="TopBarButtonRegistrationEntry" /> with the derived mod-qualified ID.</para>
        ///     <para xml:lang="zh-CN">带有派生模组限定 ID 的新 <see cref="TopBarButtonRegistrationEntry" /> 实例。</para>
        /// </returns>
        public static TopBarButtonRegistrationEntry Owned(
            string modId,
            string localButtonStem,
            ModTopBarButtonSpec spec)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localButtonStem);
            ArgumentNullException.ThrowIfNull(spec);

            return new(ModContentRegistry.GetQualifiedTopBarButtonId(modId, localButtonStem), spec);
        }
    }
}
