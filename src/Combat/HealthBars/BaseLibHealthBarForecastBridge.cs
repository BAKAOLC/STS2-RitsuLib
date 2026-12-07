using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using STS2RitsuLib.Combat.HealthBars.Patches;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Combat.HealthBars
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Imports BaseLib forecast segments into the RitsuLib renderer, which positions vanilla poison and
    ///         timed damage together. The BaseLib renderer yields once its segment format can be read.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将 BaseLib 的预测片段导入 RitsuLib，由同一个渲染器排列原版中毒和标注时机的伤害。
    ///         确认可读取 BaseLib 的片段格式后，接管其预测绘制。
    ///     </para>
    /// </summary>
    internal static class BaseLibHealthBarForecastBridge
    {
        private static readonly Lock Gate = new();
        private static Func<Creature, IReadOnlyList<BaseLibImportedHealthBarForecastSegment>>? _import;
        private static int _lastProbeAssemblyVersion = -1;
        private static bool _loggedImportFailure;

        public static bool ShouldSuppressBaseLibRenderer()
        {
            return Volatile.Read(ref _import) != null;
        }

        internal static IReadOnlyList<BaseLibImportedHealthBarForecastSegment> GetImportedSegments(Creature creature)
        {
            var import = ResolveImport();
            if (import == null)
                return [];

            try
            {
                return import(creature);
            }
            catch (Exception ex)
            {
                lock (Gate)
                {
                    if (_loggedImportFailure)
                        return [];
                    _loggedImportFailure = true;
                }

                RitsuLibFramework.Logger.Warn($"[HealthBarForecast] Failed to import BaseLib forecast segments: {ex}");
                return [];
            }
        }

        public static void TryRegister()
        {
            ResolveImport();
        }

        private static Func<Creature, IReadOnlyList<BaseLibImportedHealthBarForecastSegment>>? ResolveImport()
        {
            var import = Volatile.Read(ref _import);
            if (import != null)
                return import;
            if (Volatile.Read(ref _lastProbeAssemblyVersion) == ExternalFrameworkRegistry.AssemblyVersion)
                return Volatile.Read(ref _import);

            lock (Gate)
            {
                var assemblyVersion = ExternalFrameworkRegistry.AssemblyVersion;
                if (_import != null || _lastProbeAssemblyVersion == assemblyVersion)
                    return _import;

                try
                {
                    var registryType = ExternalFrameworkRegistry.ResolveType("BaseLib.Hooks.HealthBarForecastRegistry");
                    if (registryType != null)
                    {
                        var getSegments = registryType.GetMethod(
                            "GetSegments",
                            BindingFlags.Static | BindingFlags.NonPublic,
                            null,
                            [typeof(Creature)],
                            null);
                        var candidate = getSegments == null ? null : CreateImporter(getSegments);
                        if (candidate != null && BaseLibForecastRendererOwnershipPatch.TryInstall(registryType.Assembly))
                        {
                            import = candidate;
                            RitsuLibFramework.Logger.Info(
                                "[HealthBarForecast] Importing BaseLib segments for timed layout.");
                        }
                        else
                        {
                            RitsuLibFramework.Logger.Warn(
                                "[HealthBarForecast] Unsupported BaseLib forecast registry or renderer.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[HealthBarForecast] Failed to resolve the BaseLib forecast registry: {ex}");
                }

                Volatile.Write(ref _import, import);
                Volatile.Write(ref _lastProbeAssemblyVersion, assemblyVersion);
                return import;
            }
        }

        private static Func<Creature, IReadOnlyList<BaseLibImportedHealthBarForecastSegment>>? CreateImporter(
            MethodInfo getSegments)
        {
            var entryType = ResolveEnumerableElementType(getSegments.ReturnType);
            var segment = entryType?.GetProperty("Segment", BindingFlags.Instance | BindingFlags.Public);
            var sequenceOrder = entryType?.GetProperty("SequenceOrder", BindingFlags.Instance | BindingFlags.Public);
            if (entryType == null || segment == null || sequenceOrder?.PropertyType != typeof(long))
                return null;

            var method = typeof(BaseLibHealthBarForecastBridge)
                .GetMethod(nameof(CreateTypedImporter), BindingFlags.Static | BindingFlags.NonPublic)!
                .MakeGenericMethod(entryType, segment.PropertyType);
            return (Func<Creature, IReadOnlyList<BaseLibImportedHealthBarForecastSegment>>?)
                method.Invoke(null, [getSegments, segment, sequenceOrder]);
        }

        private static Func<Creature, IReadOnlyList<BaseLibImportedHealthBarForecastSegment>>? CreateTypedImporter<
            TEntry, TSegment>(
            MethodInfo getSegments,
            PropertyInfo segmentProperty,
            PropertyInfo sequenceOrderProperty)
        {
            var segmentReader = CreateTypedSegmentReader<TSegment>();
            if (segmentReader == null)
                return null;

            var getEntries = getSegments.CreateDelegate<Func<Creature, IEnumerable<TEntry>>>();
            var readSegment = FastMethodInvoker.CreateInstanceGetter<TEntry, TSegment>(segmentProperty);
            var readSequenceOrder = FastMethodInvoker.CreateInstanceGetter<TEntry, long>(sequenceOrderProperty);
            return creature => ImportTypedSegments(getEntries(creature), readSegment, readSequenceOrder, segmentReader);
        }

        private static IReadOnlyList<BaseLibImportedHealthBarForecastSegment> ImportTypedSegments<TEntry, TSegment>(
            IEnumerable<TEntry> entries,
            Func<TEntry, TSegment> readSegment,
            Func<TEntry, long> readSequenceOrder,
            TypedSegmentReader<TSegment> segmentReader)
        {
            List<BaseLibImportedHealthBarForecastSegment> segments = [];

            if (entries is IReadOnlyList<TEntry> list)
                foreach (var entry in list)
                    AddImportedSegment(entry);
            else
                foreach (var entry in entries)
                    AddImportedSegment(entry);

            return segments;

            void AddImportedSegment(TEntry entry)
            {
                var segment = readSegment(entry);
                var amount = segmentReader.ReadAmount(segment);
                var direction = (HealthBarForecastGrowthDirection)segmentReader.ReadDirection(segment);
                if (amount <= 0 || !Enum.IsDefined(direction))
                    return;

                segments.Add(new(
                    amount,
                    segmentReader.ReadColor(segment),
                    direction,
                    segmentReader.ReadOrder(segment),
                    readSequenceOrder(entry),
                    segmentReader.ReadOverlayMaterial(segment),
                    segmentReader.ReadOverlaySelfModulate(segment),
                    ToLeftOriginLayout(segmentReader.ReadLeftOriginLayout(segment)),
                    segmentReader.ReadLeftExclusiveZGroup(segment),
                    segmentReader.ReadAffectsHpLabel(segment)));
            }
        }

        private static TypedSegmentReader<TSegment>? CreateTypedSegmentReader<TSegment>()
        {
            var type = typeof(TSegment);
            var amount = type.GetProperty("Amount", BindingFlags.Instance | BindingFlags.Public);
            var color = type.GetProperty("Color", BindingFlags.Instance | BindingFlags.Public);
            var direction = type.GetProperty("Direction", BindingFlags.Instance | BindingFlags.Public);
            var order = type.GetProperty("Order", BindingFlags.Instance | BindingFlags.Public);
            var overlayMaterial = type.GetProperty("OverlayMaterial", BindingFlags.Instance | BindingFlags.Public);
            var overlaySelfModulate =
                type.GetProperty("OverlaySelfModulate", BindingFlags.Instance | BindingFlags.Public);
            var leftOriginLayout = type.GetProperty("LeftOriginLayout", BindingFlags.Instance | BindingFlags.Public);
            var leftExclusiveZGroup =
                type.GetProperty("LeftExclusiveZGroup", BindingFlags.Instance | BindingFlags.Public);
            var affectsHpLabel = type.GetProperty("AffectsHpLabel", BindingFlags.Instance | BindingFlags.Public);

            if (amount?.PropertyType != typeof(int) ||
                color?.PropertyType != typeof(Color) ||
                direction == null ||
                !CanReadEnumOrdinal(direction))
                return null;

            var readAmount = FastMethodInvoker.CreateInstanceGetter<TSegment, int>(amount);
            var readColor = FastMethodInvoker.CreateInstanceGetter<TSegment, Color>(color);
            var readDirection = FastMethodInvoker.CreateInstanceGetter<TSegment, int>(direction);
            var readOrder = order?.PropertyType == typeof(int)
                ? FastMethodInvoker.CreateInstanceGetter<TSegment, int>(order)
                : null;
            var readOverlayMaterial =
                overlayMaterial != null && typeof(Material).IsAssignableFrom(overlayMaterial.PropertyType)
                    ? FastMethodInvoker.CreateInstanceGetter<TSegment, Material?>(overlayMaterial)
                    : null;
            var readOverlaySelfModulate = overlaySelfModulate?.PropertyType == typeof(Color?)
                ? FastMethodInvoker.CreateInstanceGetter<TSegment, Color?>(overlaySelfModulate)
                : null;
            var readLeftOriginLayout = leftOriginLayout != null && CanReadEnumOrdinal(leftOriginLayout)
                ? FastMethodInvoker.CreateInstanceGetter<TSegment, int>(leftOriginLayout)
                : null;
            var readLeftExclusiveZGroup = leftExclusiveZGroup?.PropertyType == typeof(int)
                ? FastMethodInvoker.CreateInstanceGetter<TSegment, int>(leftExclusiveZGroup)
                : null;
            var readAffectsHpLabel = affectsHpLabel?.PropertyType == typeof(bool)
                ? FastMethodInvoker.CreateInstanceGetter<TSegment, bool>(affectsHpLabel)
                : null;

            return new(
                readAmount,
                readColor,
                readDirection,
                readOrder ?? (_ => 0),
                readOverlayMaterial ?? (_ => null),
                readOverlaySelfModulate ?? (_ => null),
                readLeftOriginLayout ?? (_ => 0),
                readLeftExclusiveZGroup ?? (_ => 0),
                readAffectsHpLabel ?? (_ => true));
        }

        private static Type? ResolveEnumerableElementType(Type collectionType)
        {
            if (collectionType.IsArray)
                return collectionType.GetElementType();

            return collectionType.GetInterfaces()
                .Append(collectionType)
                .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                .Select(type => type.GetGenericArguments()[0])
                .FirstOrDefault();
        }

        private static bool CanReadEnumOrdinal(PropertyInfo property)
        {
            return property.PropertyType.IsEnum || property.PropertyType == typeof(int);
        }

        private static HealthBarForecastLeftOriginLayout ToLeftOriginLayout(int value)
        {
            return value == 1
                ? HealthBarForecastLeftOriginLayout.OverlapFromOrigin
                : HealthBarForecastLeftOriginLayout.Chained;
        }

        internal readonly record struct BaseLibImportedHealthBarForecastSegment(
            int Amount,
            Color Color,
            HealthBarForecastGrowthDirection Direction,
            int Order,
            long SequenceOrder,
            Material? OverlayMaterial,
            Color? OverlaySelfModulate,
            HealthBarForecastLeftOriginLayout LeftOriginLayout,
            int LeftExclusiveZGroup,
            bool AffectsHpLabel);

        private sealed record TypedSegmentReader<TSegment>(
            Func<TSegment, int> ReadAmount,
            Func<TSegment, Color> ReadColor,
            Func<TSegment, int> ReadDirection,
            Func<TSegment, int> ReadOrder,
            Func<TSegment, Material?> ReadOverlayMaterial,
            Func<TSegment, Color?> ReadOverlaySelfModulate,
            Func<TSegment, int> ReadLeftOriginLayout,
            Func<TSegment, int> ReadLeftExclusiveZGroup,
            Func<TSegment, bool> ReadAffectsHpLabel);
    }
}
