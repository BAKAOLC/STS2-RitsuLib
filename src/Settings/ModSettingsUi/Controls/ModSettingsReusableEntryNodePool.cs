using Godot;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    internal enum ModSettingsReusableEntryKind
    {
        Toggle,
        TextButton,
    }

    internal sealed class ModSettingsReusableEntryNodePool
    {
        private const int WarmRetainedPerKind = 24;
        private const int MaxRetainedPerKind = 48;
        private const ulong IdleReleaseMsec = 20_000;
        private const ulong SweepIntervalMsec = 2_000;

        private readonly Dictionary<ModSettingsReusableEntryKind, Queue<ModSettingsUiFactory.ReusableSettingLine>>
            _buckets = [];

        private ulong _lastSweepMsec;
        private RitsuShellTheme? _lastThemeSnapshot;

        internal ModSettingsUiFactory.ReusableSettingLine Rent(ModSettingsReusableEntryKind kind)
        {
            var now = Time.GetTicksMsec();
            var currentTheme = RitsuShellTheme.Current;
            SweepIfDue(now, currentTheme);

            if (!_buckets.TryGetValue(kind, out var bucket)) return new(kind);
            while (bucket.Count > 0)
            {
                var candidate = bucket.Dequeue();
                if (!GodotObject.IsInstanceValid(candidate))
                    continue;
                if (!ReferenceEquals(candidate.ThemeSnapshot, currentTheme) ||
                    (bucket.Count >= WarmRetainedPerKind &&
                     now >= candidate.LastUsedMsec &&
                     now - candidate.LastUsedMsec >= IdleReleaseMsec))
                {
                    candidate.QueueFree();
                    continue;
                }

                return candidate;
            }

            return new(kind);
        }

        internal void Return(ModSettingsUiFactory.ReusableSettingLine line)
        {
            if (!GodotObject.IsInstanceValid(line))
                return;

            line.ReleaseForPool();
            var now = Time.GetTicksMsec();
            var currentTheme = RitsuShellTheme.Current;
            if (!ReferenceEquals(line.ThemeSnapshot, currentTheme))
            {
                line.QueueFree();
                SweepIfDue(now, currentTheme);
                return;
            }

            if (!_buckets.TryGetValue(line.Kind, out var bucket))
            {
                bucket = new();
                _buckets[line.Kind] = bucket;
            }

            if (bucket.Count >= MaxRetainedPerKind)
            {
                TrimBucketHead(bucket, now, currentTheme);
                if (bucket.Count >= MaxRetainedPerKind)
                {
                    line.QueueFree();
                    return;
                }
            }

            line.LastUsedMsec = now;
            bucket.Enqueue(line);
            SweepIfDue(now, currentTheme);
        }

        internal void Sweep()
        {
            SweepCore(Time.GetTicksMsec(), RitsuShellTheme.Current);
        }

        private void SweepIfDue(ulong now, RitsuShellTheme currentTheme)
        {
            var themeChanged = !ReferenceEquals(_lastThemeSnapshot, currentTheme);
            if (!themeChanged && now >= _lastSweepMsec && now - _lastSweepMsec < SweepIntervalMsec)
                return;

            SweepCore(now, currentTheme);
        }

        private void SweepCore(ulong now, RitsuShellTheme currentTheme)
        {
            _lastSweepMsec = now;
            var themeChanged = !ReferenceEquals(_lastThemeSnapshot, currentTheme);
            _lastThemeSnapshot = currentTheme;

            foreach (var bucket in _buckets.Values)
            {
                if (bucket.Count == 0)
                    continue;

                if (themeChanged)
                {
                    var count = bucket.Count;
                    for (var i = 0; i < count; i++)
                    {
                        var line = bucket.Dequeue();
                        if (!GodotObject.IsInstanceValid(line))
                            continue;
                        if (!ReferenceEquals(line.ThemeSnapshot, currentTheme))
                        {
                            line.QueueFree();
                            continue;
                        }

                        bucket.Enqueue(line);
                    }
                }

                TrimBucketHead(bucket, now, currentTheme);
            }
        }

        private static void TrimBucketHead(
            Queue<ModSettingsUiFactory.ReusableSettingLine> bucket,
            ulong now,
            RitsuShellTheme currentTheme)
        {
            while (bucket.Count > 0)
            {
                var head = bucket.Peek();
                if (!GodotObject.IsInstanceValid(head))
                {
                    bucket.Dequeue();
                    continue;
                }

                if (!ReferenceEquals(head.ThemeSnapshot, currentTheme) ||
                    bucket.Count > MaxRetainedPerKind ||
                    (bucket.Count > WarmRetainedPerKind &&
                     now >= head.LastUsedMsec &&
                     now - head.LastUsedMsec >= IdleReleaseMsec))
                {
                    bucket.Dequeue();
                    head.QueueFree();
                    continue;
                }

                break;
            }
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Creates the reusable layout, page chrome, and controls used by RitsuLib settings pages.</para>
    ///     <para xml:lang="zh-CN">创建 RitsuLib 设置页面使用的可复用布局、页面框架与控件。</para>
    /// </summary>
    public static partial class ModSettingsUiFactory
    {
        internal sealed partial class ReusableSettingLine : FastSettingLine
        {
            public ReusableSettingLine(ModSettingsReusableEntryKind kind)
                : base(kind switch
                {
                    ModSettingsReusableEntryKind.Toggle => new ModSettingsToggleControl(false, null),
                    ModSettingsReusableEntryKind.TextButton => new ModSettingsTextButton(
                        string.Empty, ModSettingsButtonTone.Normal, null),
                    _ => null,
                })
            {
                Kind = kind;
                Name = $"Reusable{kind}EntryLine";
            }

            public ReusableSettingLine()
            {
            }

            internal ModSettingsReusableEntryKind Kind { get; }

            internal RitsuShellTheme ThemeSnapshot { get; } = RitsuShellTheme.Current;

            internal ulong LastUsedMsec { get; set; }
        }
    }
}
