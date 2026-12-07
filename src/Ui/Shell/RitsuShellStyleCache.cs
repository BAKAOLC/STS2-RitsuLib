using Godot;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Ui.Shell
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Caches parameter-free style boxes and a small number of fixed variants directly on the owning
    ///         immutable <see cref="RitsuShellTheme" /> snapshot, so entries from a replaced theme become
    ///         eligible for collection with that snapshot.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将无参数样式框及少量固定变体直接缓存于所属的不可变 <see cref="RitsuShellTheme" /> 快照上，
    ///         主题替换后旧缓存项会随对应快照一起进入可回收状态。
    ///     </para>
    ///     <para xml:lang="en">
    ///         Callers must treat the returned instance as read-only. Any factory whose result is subsequently
    ///         modified, such as when deriving a hover variant, must not use this cache.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         调用方必须将返回的实例视为只读。若工厂的结果之后还会被修改（例如用于派生悬停变体），则不得使用此缓存。
    ///     </para>
    /// </summary>
    internal static class RitsuShellStyleCache
    {
        internal static StyleBoxFlat GetOrBuild(string key, Func<StyleBoxFlat> build)
        {
            return RitsuShellTheme.Current.StyleStore.GetOrAdd(key, build);
        }

        internal static StyleBoxFlat GetOrBuild(string key, Func<RitsuShellTheme, StyleBoxFlat> build)
        {
            var theme = RitsuShellTheme.Current;
            return theme.StyleStore.GetOrAdd(key, theme, build);
        }

        internal static StyleBoxFlat GetOrBuild(
            RitsuShellTheme theme,
            string key,
            Func<RitsuShellTheme, StyleBoxFlat> build)
        {
            return theme.StyleStore.GetOrAdd(key, theme, build);
        }
    }
}
