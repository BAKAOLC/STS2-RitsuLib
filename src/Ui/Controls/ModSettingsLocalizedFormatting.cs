using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace STS2RitsuLib.Settings
{
    internal static class ModSettingsLocalizedFormatting
    {
        private static readonly ConcurrentDictionary<string, CompositeFormat> Cache =
            new(StringComparer.Ordinal);

        internal static string Format(string format, object? argument)
        {
            var compositeFormat = Cache.GetOrAdd(format, static value => CompositeFormat.Parse(value));
            return string.Format(CultureInfo.CurrentCulture, compositeFormat, argument);
        }

        internal static string Format(string format, object? arg0, object? arg1)
        {
            var compositeFormat = Cache.GetOrAdd(format, static value => CompositeFormat.Parse(value));
            return string.Format(CultureInfo.CurrentCulture, compositeFormat, arg0, arg1);
        }

        internal static string Format(string format, object? arg0, object? arg1, object? arg2)
        {
            var compositeFormat = Cache.GetOrAdd(format, static value => CompositeFormat.Parse(value));
            return string.Format(CultureInfo.CurrentCulture, compositeFormat, arg0, arg1, arg2);
        }
    }
}
