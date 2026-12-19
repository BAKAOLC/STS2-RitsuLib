using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Threading.Channels;
using HarmonyLib;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Diagnostics.Logging;
using STS2RitsuLib.Patching.Diagnostics;

namespace STS2RitsuLib.Diagnostics
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Telemetry-independent local runtime exception diagnostics pipeline with dual-priority bounded channels,
    ///         background Harmony wrapper stack expansion, and high-confidence mod attribution.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         独立于遥测授权的本地运行时异常诊断管线，提供双优先级有界通道、后台 Harmony 包装器堆栈展开与高置信度模组归因。
    ///     </para>
    /// </summary>
    internal static class RuntimeExceptionDiagnostics
    {
        internal const int PriorityChannelCapacity = 16;
        internal const int StandardChannelCapacity = 64;
        private const int MaxFramesToInspect = 48;
        private const int MaxCorrelationWindowSeconds = 30;
        private const int MaxCorrelationHints = 16;

        private static readonly Channel<CapturedDiagnosticItem> PriorityChannel =
            Channel.CreateBounded<CapturedDiagnosticItem>(
                new(PriorityChannelCapacity)
                {
                    SingleReader = true,
                    FullMode = BoundedChannelFullMode.DropOldest,
                },
                static _ => RitsuDiagnosticStore.IncrementDroppedExceptionEvents());

        private static readonly Channel<CapturedDiagnosticItem> StandardChannel =
            Channel.CreateBounded<CapturedDiagnosticItem>(
                new(StandardChannelCapacity)
                {
                    SingleReader = true,
                    FullMode = BoundedChannelFullMode.DropOldest,
                },
                static _ => RitsuDiagnosticStore.IncrementDroppedExceptionEvents());

        private static readonly Lock ConsumerLock = new();
        private static readonly Queue<CorrelationEvent> RecentCorrelations = new();
        private static Sts2ModAttributionSnapshot _modAttributionSnapshot = Sts2ModAttributionSnapshot.Empty;
        private static int _consumerStarted;
        private static int _queuedWorkCount;
        private static int _hasRecordedFailedMods;
        private static int _modsLoadedSubscribed;

        [ThreadStatic] private static bool _inObserve;

        internal static void Initialize()
        {
            RefreshModAttributionSnapshot();
            if (Interlocked.CompareExchange(ref _modsLoadedSubscribed, 1, 0) == 0)
                RitsuLibFramework.SubscribeLifecycleOnce<ModsLoadedEvent>(_ => RefreshModAttributionSnapshot());
            EnsureConsumerStarted();
        }

        internal static void RefreshModAttributionSnapshot()
        {
            try
            {
                var snapshot = Sts2ModManagerCompat.CaptureModAttributionSnapshot();
                Volatile.Write(ref _modAttributionSnapshot, snapshot);
                RecordFailedModsFromSnapshot(snapshot);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }
        }

        internal static void SetModAttributionSnapshotForTesting(Sts2ModAttributionSnapshot snapshot)
        {
            Volatile.Write(ref _modAttributionSnapshot, snapshot ?? Sts2ModAttributionSnapshot.Empty);
        }

        internal static IReadOnlyList<RuntimeExceptionAttributionReport> AnalyzeExceptionForContribution(
            Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);

            var roots = UnpackRootExceptions(exception);
            var modSnapshot = Volatile.Read(ref _modAttributionSnapshot);
            return
            [
                .. roots.Select(root =>
                {
                    var isPriorityRoot = IsPriorityBinaryOrLoadException(root);
                    var analysis = AnalyzeStackAndWrappers(root, modSnapshot);
                    var confidence = DetermineConfidence(isPriorityRoot, analysis);
                    var primaryTarget = analysis.PrimaryOriginalSignature ?? analysis.PrimaryFrameSignature;
                    return new RuntimeExceptionAttributionReport(
                        root.GetType().FullName ?? root.GetType().Name,
                        string.IsNullOrWhiteSpace(root.Message) ? root.GetType().Name : root.Message.Trim(),
                        confidence,
                        isPriorityRoot,
                        analysis.SuspectedModId,
                        analysis.SuspectedModName,
                        analysis.SuspectedAssemblyName,
                        analysis.SuspectedHarmonyOwner,
                        primaryTarget,
                        analysis.WrapperExpansions);
                }),
            ];
        }

        internal static void ObserveException(Exception? exception, string source)
        {
            if (exception == null || string.IsNullOrWhiteSpace(source) || _inObserve)
                return;

            _inObserve = true;
            try
            {
                EnsureConsumerStarted();
                var isPriority = IsTopLevelPriorityException(exception);
                var item = new CapturedDiagnosticItem(
                    exception,
                    null,
                    source,
                    DateTimeOffset.UtcNow,
                    isPriority);

                Interlocked.Increment(ref _queuedWorkCount);
                var writer = isPriority ? PriorityChannel.Writer : StandardChannel.Writer;
                if (!writer.TryWrite(item))
                    Interlocked.Decrement(ref _queuedWorkCount);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }
            finally
            {
                _inObserve = false;
            }
        }

        internal static void ObserveGodotEngineError(RitsuDebugLogRecord record)
        {
            if (_inObserve)
                return;

            _inObserve = true;
            try
            {
                EnsureConsumerStarted();
                var rationale = record.Attributes.GetValueOrDefault("godot.error.rationale") as string;
                var code = record.Attributes.GetValueOrDefault("godot.error.code") as string;
                var backtrace = record.Attributes.GetValueOrDefault("godot.error.script_backtrace") as string;
                var summary = !string.IsNullOrWhiteSpace(rationale)
                    ? rationale
                    : !string.IsNullOrWhiteSpace(code)
                        ? code
                        : record.Body;
                var godotError = new CapturedGodotError(
                    string.IsNullOrWhiteSpace(summary) ? "Godot engine error" : summary,
                    record.CodeFunctionName,
                    record.CodeFilePath,
                    record.CodeLineNumber ?? 0,
                    backtrace);

                var item = new CapturedDiagnosticItem(
                    null,
                    godotError,
                    "godot_engine_error",
                    DateTimeOffset.UtcNow,
                    false);

                Interlocked.Increment(ref _queuedWorkCount);
                if (!StandardChannel.Writer.TryWrite(item))
                    Interlocked.Decrement(ref _queuedWorkCount);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }
            finally
            {
                _inObserve = false;
            }
        }

        internal static async Task FlushForTestingAsync(TimeSpan timeout)
        {
            EnsureConsumerStarted();
            var deadline = Stopwatch.GetTimestamp() + (long)(timeout.TotalSeconds * Stopwatch.Frequency);
            while (Volatile.Read(ref _queuedWorkCount) > 0 && Stopwatch.GetTimestamp() < deadline)
                await Task.Delay(10).ConfigureAwait(false);
        }

        private static void EnsureConsumerStarted()
        {
            if (Interlocked.CompareExchange(ref _consumerStarted, 1, 0) != 0)
                return;

            _ = Task.Run(ConsumeLoopAsync);
        }

        private static async Task ConsumeLoopAsync()
        {
            while (true)
            {
                try
                {
                    if (PriorityChannel.Reader.TryRead(out var priorityItem))
                    {
                        ProcessItemSafe(priorityItem);
                        continue;
                    }

                    if (StandardChannel.Reader.TryRead(out var standardItem))
                    {
                        ProcessItemSafe(standardItem);
                        continue;
                    }

                    var waitPriority = PriorityChannel.Reader.WaitToReadAsync().AsTask();
                    var waitStandard = StandardChannel.Reader.WaitToReadAsync().AsTask();
                    await Task.WhenAny(waitPriority, waitStandard).ConfigureAwait(false);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    _ = ex;
                }
            }
        }

        private static void ProcessItemSafe(CapturedDiagnosticItem item)
        {
            try
            {
                if (item.Exception != null)
                    ProcessException(item.Exception, item.Source, item.ObservedUtc);
                else if (item.GodotError != null)
                    ProcessGodotEngineError(item.GodotError, item.ObservedUtc);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }
            finally
            {
                Interlocked.Decrement(ref _queuedWorkCount);
            }
        }

        private static void ProcessException(Exception exception, string source, DateTimeOffset observedUtc)
        {
            var roots = UnpackRootExceptions(exception);
            var modSnapshot = Volatile.Read(ref _modAttributionSnapshot);

            foreach (var root in roots)
            {
                var isPriorityRoot = IsPriorityBinaryOrLoadException(root);
                var stackAnalysis = AnalyzeStackAndWrappers(root, modSnapshot);
                var exceptionTypeName = root.GetType().FullName ?? root.GetType().Name;
                var message = string.IsNullOrWhiteSpace(root.Message) ? root.GetType().Name : root.Message.Trim();
                var primaryTarget = stackAnalysis.PrimaryOriginalSignature ?? stackAnalysis.PrimaryFrameSignature;

                var dedupKey = BuildCrossSourceDedupKey(exceptionTypeName, message, primaryTarget);
                var correlationHint = FindAndRecordCorrelationHint(
                    observedUtc,
                    isPriorityRoot,
                    exceptionTypeName,
                    stackAnalysis.SuspectedModId,
                    stackAnalysis.SuspectedAssemblyName,
                    primaryTarget);

                var details = BuildTechnicalDetails(root, source, stackAnalysis, correlationHint);
                var confidence = DetermineConfidence(isPriorityRoot, stackAnalysis);

                string? toastDedupKey = null;
                string? toastTitle = null;
                string? toastBody = null;
                if (confidence == RitsuDiagnosticConfidence.High && isPriorityRoot)
                    BuildHighConfidenceExceptionToast(
                        root,
                        stackAnalysis,
                        out toastDedupKey,
                        out toastTitle,
                        out toastBody);

                var modDisplay = FormatSuspectedModDisplay(stackAnalysis);
                var summary = string.IsNullOrWhiteSpace(modDisplay)
                    ? $"{root.GetType().Name}: {message}"
                    : $"{root.GetType().Name} (suspected {modDisplay}): {message}";

                var isRitsuLibOwned = RitsuDiagnosticStore.IsRitsuLibModId(stackAnalysis.SuspectedModId) ||
                                      RitsuDiagnosticStore.IsRitsuLibAssemblyName(stackAnalysis.SuspectedAssemblyName);
                var shouldSurfaceInStore = (isRitsuLibOwned && confidence >= RitsuDiagnosticConfidence.Medium) ||
                                           (confidence == RitsuDiagnosticConfidence.High && isPriorityRoot);
                if (shouldSurfaceInStore)
                    RitsuDiagnosticStore.RecordIssue(new(
                        RitsuDiagnosticSeverity.Error,
                        RitsuDiagnosticCategory.RuntimeException,
                        confidence,
                        isPriorityRoot,
                        dedupKey,
                        source,
                        $"{root.GetType().Name}" +
                        (string.IsNullOrWhiteSpace(modDisplay) ? string.Empty : $" ({modDisplay})"),
                        summary,
                        stackAnalysis.SuspectedModId,
                        stackAnalysis.SuspectedModName,
                        stackAnalysis.SuspectedAssemblyName,
                        stackAnalysis.SuspectedHarmonyOwner,
                        primaryTarget,
                        details,
                        toastDedupKey,
                        toastTitle,
                        toastBody));

                LogAttributedExceptionDiagnostic(root, source, stackAnalysis, correlationHint);
            }
        }

        private static void ProcessGodotEngineError(CapturedGodotError error, DateTimeOffset observedUtc)
        {
            // Native Godot C++ engine errors (for example worker_thread_pool.cpp Invalid Task ID) have no reliable
            // mod attribution and remain captured in godot.log / Debug Log Viewer without polluting RitsuLib health.
            _ = error;
            _ = observedUtc;
        }

        private static void RecordFailedModsFromSnapshot(Sts2ModAttributionSnapshot snapshot)
        {
            if (snapshot.FailedMods.Count == 0)
                return;

            if (Interlocked.Exchange(ref _hasRecordedFailedMods, 1) != 0)
                return;

            foreach (var failedMod in snapshot.FailedMods)
            {
                if (string.Equals(failedMod.ModId, "STS2-RitsuLib", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(failedMod.ModId, Const.ModId, StringComparison.OrdinalIgnoreCase))
                    continue;

                var label = string.Equals(failedMod.ModName, failedMod.ModId, StringComparison.OrdinalIgnoreCase)
                    ? failedMod.ModId
                    : $"{failedMod.ModName} [{failedMod.ModId}]";
                var errorText = failedMod.ErrorSummaries.Count > 0
                    ? string.Join("; ", failedMod.ErrorSummaries)
                    : $"Mod load state: {failedMod.LoadState}";

                RitsuDiagnosticStore.RecordIssue(new(
                    RitsuDiagnosticSeverity.Error,
                    RitsuDiagnosticCategory.ModLoadFailure,
                    RitsuDiagnosticConfidence.High,
                    true,
                    $"mod_load_failure|{failedMod.ModId}",
                    "ModManager",
                    $"Mod failed to load: {label}",
                    errorText,
                    failedMod.ModId,
                    failedMod.ModName,
                    failedMod.AssemblyName,
                    TechnicalDetails:
                    $"ModId={failedMod.ModId}, Name={failedMod.ModName}, Version={failedMod.Version ?? "unknown"}, State={failedMod.LoadState}, Source={failedMod.Source}, WorkshopId={failedMod.WorkshopItemId?.ToString() ?? "none"}, Errors={errorText}",
                    ToastDedupKey: $"mod_load_failed|{failedMod.ModId}",
                    ToastTitle: "Mod Failed to Load",
                    ToastBody: $"{label} failed to load ({TruncateShort(errorText, 120)})."));
            }
        }

        private static bool IsTopLevelPriorityException(Exception exception)
        {
            if (IsPriorityBinaryOrLoadException(exception))
                return true;

            if (exception is TypeInitializationException or TargetInvocationException &&
                exception.InnerException != null)
                return IsPriorityBinaryOrLoadException(exception.InnerException);

            return false;
        }

        private static bool IsPriorityBinaryOrLoadException(Exception exception)
        {
            return exception is MissingMethodException or MissingFieldException or TypeLoadException
                or BadImageFormatException or FileLoadException;
        }

        private static List<Exception> UnpackRootExceptions(Exception exception)
        {
            var results = new List<Exception>(4);
            var visited = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
            UnpackRecursive(exception, 0);
            if (results.Count == 0)
                results.Add(exception);
            return results;

            void UnpackRecursive(Exception current, int depth)
            {
                while (true)
                {
                    if (depth > 8 || results.Count >= 4 || !visited.Add(current))
                        return;

                    switch (current)
                    {
                        case AggregateException { InnerExceptions.Count: > 0 } aggregate:
                            foreach (var inner in aggregate.InnerExceptions)
                                UnpackRecursive(inner, depth + 1);
                            return;
                        case TargetInvocationException or TypeInitializationException when
                            current.InnerException != null:
                            current = current.InnerException;
                            depth++;
                            continue;
                        default:
                            results.Add(current);
                            return;
                    }
                }
            }
        }

        private static StackAttributionAnalysis AnalyzeStackAndWrappers(
            Exception exception,
            Sts2ModAttributionSnapshot modSnapshot)
        {
            var wrapperExpansions = new List<string>();
            var seenNonWrapperMethods = new List<MethodBase>();
            string? primaryOriginalSignature = null;
            string? primaryFrameSignature = null;
            ModAttributionMatch? primaryAttribution = null;
            ModAttributionMatch? wrapperFallback = null;
            string? unknownAssemblyName = null;
            string? firstRitsuLibAssembly = null;

            StackFrame[] frames;
            try
            {
                frames = new StackTrace(exception, false).GetFrames();
            }
            catch
            {
                frames = [];
            }

            var limit = Math.Min(frames.Length, MaxFramesToInspect);
            for (var i = 0; i < limit; i++)
            {
                var frame = frames[i];
                MethodBase? method;
                try
                {
                    method = frame.GetMethod();
                }
                catch
                {
                    continue;
                }

                if (method == null)
                    continue;

                var frameSignature = HarmonyPatchDiagnostics.FormatMethodSignature(method);
                primaryFrameSignature ??= frameSignature;

                var original = TryResolveHarmonyWrapperOriginal(frame, method);
                if (original != null)
                {
                    var origSig = HarmonyPatchDiagnostics.FormatMethodSignature(original);
                    primaryOriginalSignature ??= origSig;
                    var patchSnapshot = HarmonyPatchDiagnostics.InspectTargetPatches(original, modSnapshot);

                    var sb = new StringBuilder(256);
                    sb.AppendLine(
                        $"Harmony wrapper frame '{frameSignature}' -> original '{origSig}' " +
                        "(note: '_PatchN' is Harmony's wrapper rebuild counter, not a mod index).");
                    if (patchSnapshot.Entries.Count > 0)
                        HarmonyPatchDiagnostics.AppendSixCollectionDetails(sb, patchSnapshot, "  ");
                    wrapperExpansions.Add(sb.ToString().TrimEnd());

                    if (primaryAttribution == null)
                    {
                        var executingPatch = FindExecutingPatchEntry(patchSnapshot.Entries, seenNonWrapperMethods);
                        if (executingPatch != null)
                        {
                            primaryAttribution = CreatePatchEntryAttribution(executingPatch);
                        }
                        else if (TryAttributeMethodAssembly(
                                     original,
                                     modSnapshot,
                                     ref firstRitsuLibAssembly,
                                     out var originalAssemblyName) is { } originalMatch)
                        {
                            primaryAttribution = i == 0 &&
                                                 (IsPriorityBinaryOrLoadException(exception) ||
                                                  exception is InvalidProgramException) &&
                                                 TryAttributeExternalTranspiler(patchSnapshot.Entries) is
                                                     { } transpiler &&
                                                 !string.Equals(
                                                     transpiler.ModId,
                                                     originalMatch.ModId,
                                                     StringComparison.OrdinalIgnoreCase)
                                ? transpiler
                                : originalMatch;
                        }
                        else
                        {
                            if (!string.IsNullOrWhiteSpace(originalAssemblyName) && unknownAssemblyName == null)
                                unknownAssemblyName = originalAssemblyName;

                            if (i == 0)
                                primaryAttribution = TryAttributeFromWrapperPatches(
                                    patchSnapshot.Entries,
                                    IsPriorityBinaryOrLoadException(exception));
                            else
                                wrapperFallback ??= TryAttributeExternalTranspiler(patchSnapshot.Entries);
                        }
                    }

                    continue;
                }

                seenNonWrapperMethods.Add(method);

                if (primaryAttribution != null)
                    continue;

                var methodMatch = TryAttributeMethodAssembly(
                    method,
                    modSnapshot,
                    ref firstRitsuLibAssembly,
                    out var methodAssemblyName);
                if (methodMatch != null)
                    primaryAttribution = methodMatch;
                else if (!string.IsNullOrWhiteSpace(methodAssemblyName) && unknownAssemblyName == null)
                    unknownAssemblyName = methodAssemblyName;
            }

            var resolved = primaryAttribution ?? wrapperFallback;
            if (resolved == null && unknownAssemblyName == null && firstRitsuLibAssembly != null)
                resolved = new("STS2-RitsuLib", "RitsuLib", firstRitsuLibAssembly, null, 1);

            return new(
                primaryOriginalSignature,
                primaryFrameSignature,
                resolved?.ModId,
                resolved?.ModName,
                resolved?.AssemblyName ?? unknownAssemblyName,
                resolved?.HarmonyOwner,
                resolved?.ModCandidateCount ?? 0,
                wrapperExpansions);
        }

        private static MethodBase? TryResolveHarmonyWrapperOriginal(StackFrame frame, MethodBase method)
        {
            try
            {
                MethodBase? original = null;
                if (method is MethodInfo mi)
                    original = Harmony.GetOriginalMethod(mi);

                original ??= Harmony.GetOriginalMethodFromStackframe(frame);
                if (original == null || IsSameMethod(original, method))
                    return null;

                return original;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static bool IsSameMethod(MethodBase left, MethodBase right)
        {
            if (ReferenceEquals(left, right) || left.Equals(right))
                return true;

            if (left is DynamicMethod || right is DynamicMethod ||
                left.DeclaringType == null || right.DeclaringType == null)
                return false;

            try
            {
                return left.HasSameMetadataDefinitionAs(right);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return false;
            }
        }

        private static PatchEntrySnapshot? FindExecutingPatchEntry(
            IReadOnlyList<PatchEntrySnapshot> entries,
            List<MethodBase> seenNonWrapperMethods)
        {
            if (entries.Count == 0 || seenNonWrapperMethods.Count == 0)
                return null;

            for (var i = seenNonWrapperMethods.Count - 1; i >= 0; i--)
            {
                var seen = seenNonWrapperMethods[i];
                foreach (var entry in entries)
                {
                    if (entry.Kind == HarmonyPatchKind.Transpiler || entry.PatchMethod == null)
                        continue;

                    if (IsSameMethod(entry.PatchMethod, seen))
                        return entry;
                }
            }

            return null;
        }

        private static ModAttributionMatch CreatePatchEntryAttribution(PatchEntrySnapshot entry)
        {
            return entry.ModCandidates.Count switch
            {
                1 => new(
                    entry.ModCandidates[0].ModId,
                    entry.ModCandidates[0].ModName,
                    entry.AssemblyName,
                    entry.Owner,
                    1),
                > 1 => new(
                    string.Join(", ", entry.ModCandidates.Select(static c => c.ModId)),
                    string.Join(", ", entry.ModCandidates.Select(static c => c.ModName)),
                    entry.AssemblyName,
                    entry.Owner,
                    entry.ModCandidates.Count),
                _ => RitsuDiagnosticStore.IsRitsuLibAssemblyName(entry.AssemblyName)
                    ? new("STS2-RitsuLib", "RitsuLib", entry.AssemblyName, entry.Owner, 1)
                    : new(null, null, entry.AssemblyName, entry.Owner, 0),
            };
        }

        private static ModAttributionMatch? TryAttributeFromWrapperPatches(
            IReadOnlyList<PatchEntrySnapshot> entries,
            bool allowNonTranspilerFallback)
        {
            var transpilerMatch = TryAttributeExternalTranspiler(entries);
            if (transpilerMatch != null)
                return transpilerMatch;

            if (!allowNonTranspilerFallback)
                return null;

            var externalEntries = entries
                .Where(static e => !IsInfrastructureAssemblyName(e.AssemblyName))
                .ToArray();
            return TryAttributeSoleDistinctMod(externalEntries);
        }

        private static ModAttributionMatch? TryAttributeExternalTranspiler(IReadOnlyList<PatchEntrySnapshot> entries)
        {
            var externalTranspilers = entries
                .Where(static e =>
                    e.Kind == HarmonyPatchKind.Transpiler && !IsInfrastructureAssemblyName(e.AssemblyName))
                .ToArray();
            return TryAttributeSoleDistinctMod(externalTranspilers);
        }

        private static ModAttributionMatch? TryAttributeMethodAssembly(
            MethodBase method,
            Sts2ModAttributionSnapshot modSnapshot,
            ref string? firstRitsuLibAssembly,
            out string? unknownAssemblyName)
        {
            unknownAssemblyName = null;
            var assembly = method.Module.Assembly;
            if (assembly.IsCollectible)
                return null;

            var asmName = SafeGetAssemblySimpleName(assembly);
            if (RitsuDiagnosticStore.IsRitsuLibAssemblyName(asmName))
            {
                firstRitsuLibAssembly ??= asmName;
                return null;
            }

            if (IsInfrastructureAssemblyName(asmName))
                return null;

            var candidates = modSnapshot.FindByAssemblyName(asmName);
            switch (candidates.Count)
            {
                case 1:
                    return new(candidates[0].ModId, candidates[0].ModName, asmName, null, 1);
                case > 1:
                    return new(
                        string.Join(", ", candidates.Select(static c => c.ModId)),
                        string.Join(", ", candidates.Select(static c => c.ModName)),
                        asmName,
                        null,
                        candidates.Count);
                default:
                    if (!string.IsNullOrWhiteSpace(asmName))
                        unknownAssemblyName = asmName;
                    return null;
            }
        }

        private static ModAttributionMatch? TryAttributeSoleDistinctMod(PatchEntrySnapshot[] entries)
        {
            var distinctMods = entries
                .SelectMany(static e => e.ModCandidates)
                .Select(static c => c.ModId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (distinctMods.Length != 1)
                return null;

            var matched = entries.First(e =>
                e.ModCandidates.Any(c =>
                    string.Equals(c.ModId, distinctMods[0], StringComparison.OrdinalIgnoreCase)));
            var candidate = matched.ModCandidates.First(c =>
                string.Equals(c.ModId, distinctMods[0], StringComparison.OrdinalIgnoreCase));
            return new(
                candidate.ModId,
                candidate.ModName,
                matched.AssemblyName,
                matched.Owner,
                1);
        }

        private static RitsuDiagnosticConfidence DetermineConfidence(
            bool isPriorityRoot,
            StackAttributionAnalysis analysis)
        {
            if (isPriorityRoot &&
                (analysis.ModCandidateCount == 1 || !string.IsNullOrWhiteSpace(analysis.SuspectedAssemblyName)))
                return RitsuDiagnosticConfidence.High;

            if (analysis.ModCandidateCount == 1 || analysis.WrapperExpansions.Count > 0)
                return RitsuDiagnosticConfidence.Medium;

            return RitsuDiagnosticConfidence.Low;
        }

        private static void BuildHighConfidenceExceptionToast(
            Exception root,
            StackAttributionAnalysis analysis,
            out string dedupKey,
            out string title,
            out string body)
        {
            var modLabel = FormatSuspectedModDisplay(analysis);
            if (string.IsNullOrWhiteSpace(modLabel))
                modLabel = "A loaded mod";
            var shortMsg = TruncateShort(root.Message, 120);

            switch (root)
            {
                case MissingMethodException or MissingFieldException:
                    dedupKey =
                        $"missing_member|{analysis.SuspectedModId ?? analysis.SuspectedAssemblyName ?? "unknown"}|{root.GetType().Name}|{shortMsg}";
                    title = "Incompatible Mod Detected (Missing Member)";
                    body =
                        $"{modLabel} appears incompatible with this game version ({root.GetType().Name}: {shortMsg}).";
                    return;

                case TypeLoadException:
                    dedupKey =
                        $"type_load|{analysis.SuspectedModId ?? analysis.SuspectedAssemblyName ?? "unknown"}|{shortMsg}";
                    title = "Incompatible Mod Detected (Type Load Failed)";
                    body =
                        $"{modLabel} failed to load a required type ({shortMsg}). It may need an update for this game version.";
                    return;

                case BadImageFormatException:
                    dedupKey =
                        $"bad_image|{analysis.SuspectedModId ?? analysis.SuspectedAssemblyName ?? "unknown"}|{shortMsg}";
                    title = "Corrupted or Incompatible Mod Binary";
                    body =
                        $"{modLabel} could not be loaded as a valid .NET assembly ({shortMsg}). Try reinstalling or updating the mod.";
                    return;

                default:
                    dedupKey =
                        $"load_error|{analysis.SuspectedModId ?? analysis.SuspectedAssemblyName ?? "unknown"}|{root.GetType().Name}|{shortMsg}";
                    title = "Mod Assembly Load Error";
                    body = $"{modLabel} encountered an assembly load error ({root.GetType().Name}: {shortMsg}).";
                    return;
            }
        }

        private static string? FindAndRecordCorrelationHint(
            DateTimeOffset observedUtc,
            bool isPriorityRoot,
            string exceptionTypeName,
            string? modId,
            string? assemblyName,
            string? targetSignature)
        {
            lock (ConsumerLock)
            {
                while (RecentCorrelations.Count > 0 &&
                       (observedUtc - RecentCorrelations.Peek().ObservedUtc).TotalSeconds > MaxCorrelationWindowSeconds)
                    RecentCorrelations.Dequeue();

                string? hint = null;
                if (!isPriorityRoot)
                    foreach (var recent in RecentCorrelations)
                    {
                        if (!recent.IsPriorityRoot)
                            continue;

                        var sameMod = !string.IsNullOrWhiteSpace(modId) &&
                                      string.Equals(recent.ModId, modId, StringComparison.OrdinalIgnoreCase);
                        var sameAssembly = !string.IsNullOrWhiteSpace(assemblyName) &&
                                           string.Equals(recent.AssemblyName, assemblyName,
                                               StringComparison.OrdinalIgnoreCase);
                        var sameTarget = !string.IsNullOrWhiteSpace(targetSignature) &&
                                         string.Equals(recent.TargetSignature, targetSignature,
                                             StringComparison.Ordinal);
                        if (!sameMod && !sameAssembly && !sameTarget)
                            continue;

                        var delta = Math.Max(0, (int)(observedUtc - recent.ObservedUtc).TotalSeconds);
                        hint =
                            $"Low-confidence temporal hint: occurred {delta}s after prior {recent.ExceptionType} " +
                            $"on {recent.ModId ?? recent.AssemblyName ?? recent.TargetSignature}.";
                        break;
                    }

                if (RecentCorrelations.Count >= MaxCorrelationHints)
                    RecentCorrelations.Dequeue();
                RecentCorrelations.Enqueue(new(
                    observedUtc,
                    isPriorityRoot,
                    exceptionTypeName,
                    modId,
                    assemblyName,
                    targetSignature));

                return hint;
            }
        }

        private static string BuildTechnicalDetails(
            Exception root,
            string source,
            StackAttributionAnalysis analysis,
            string? correlationHint)
        {
            var sb = new StringBuilder(1024);
            sb.AppendLine($"Source: {source}");
            if (!string.IsNullOrWhiteSpace(analysis.SuspectedModId) ||
                !string.IsNullOrWhiteSpace(analysis.SuspectedAssemblyName))
                sb.AppendLine(
                    $"Attribution: mod={analysis.SuspectedModName ?? analysis.SuspectedModId ?? "unknown"}, " +
                    $"asm={analysis.SuspectedAssemblyName ?? "unknown"}, owner={analysis.SuspectedHarmonyOwner ?? "none"}");

            if (!string.IsNullOrWhiteSpace(correlationHint))
                sb.AppendLine(correlationHint);

            foreach (var expansion in analysis.WrapperExpansions)
                sb.AppendLine(expansion);

            if (!string.IsNullOrWhiteSpace(root.StackTrace))
                sb.AppendLine(root.StackTrace);

            return sb.ToString().TrimEnd();
        }

        private static void LogAttributedExceptionDiagnostic(
            Exception root,
            string source,
            StackAttributionAnalysis analysis,
            string? correlationHint)
        {
            if (analysis.WrapperExpansions.Count == 0 && !IsPriorityBinaryOrLoadException(root))
                return;

            var prev = _inObserve;
            _inObserve = true;
            try
            {
                var sb = new StringBuilder(512);
                sb.AppendLine(
                    $"[Diagnostics] Runtime {root.GetType().Name} from '{source}': {root.Message}");
                var modDisplay = FormatSuspectedModDisplay(analysis);
                if (!string.IsNullOrWhiteSpace(modDisplay))
                    sb.AppendLine($"  Suspected origin: {modDisplay}");
                if (!string.IsNullOrWhiteSpace(correlationHint))
                    sb.AppendLine($"  {correlationHint}");
                foreach (var expansion in analysis.WrapperExpansions)
                    sb.AppendLine(expansion);

                RitsuLibFramework.Logger.Warn(sb.ToString().TrimEnd());
            }
            catch
            {
                // Never propagate logging errors from background diagnostic consumer.
            }
            finally
            {
                _inObserve = prev;
            }
        }

        private static string BuildCrossSourceDedupKey(string typeName, string message, string? target)
        {
            var firstLine = message.Split('\n', '\r')[0].Trim();
            if (firstLine.Length > 120)
                firstLine = firstLine[..120];
            return $"runtime_ex|{typeName}|{firstLine}|{target ?? string.Empty}";
        }

        private static string FormatSuspectedModDisplay(StackAttributionAnalysis analysis)
        {
            if (!string.IsNullOrWhiteSpace(analysis.SuspectedModName) &&
                !string.IsNullOrWhiteSpace(analysis.SuspectedModId) &&
                !string.Equals(analysis.SuspectedModName, analysis.SuspectedModId, StringComparison.OrdinalIgnoreCase))
                return $"{analysis.SuspectedModName} [{analysis.SuspectedModId}]";

            return analysis.SuspectedModName ??
                   analysis.SuspectedModId ??
                   analysis.SuspectedAssemblyName ??
                   string.Empty;
        }

        private static bool IsInfrastructureAssemblyName(string? assemblyName)
        {
            if (string.IsNullOrWhiteSpace(assemblyName))
                return true;

            return assemblyName.Equals("sts2", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("0Harmony", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("GodotSharp", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("mscorlib", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("netstandard", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("MonoMod.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("STS2-RitsuLib", StringComparison.OrdinalIgnoreCase);
        }

        private static string? SafeGetAssemblySimpleName(Assembly assembly)
        {
            try
            {
                return assembly.GetName().Name;
            }
            catch
            {
                return null;
            }
        }

        private static string TruncateShort(string? text, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var singleLine = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return singleLine.Length <= maxLength ? singleLine : singleLine[..(maxLength - 3)] + "...";
        }

        private sealed record CapturedGodotError(
            string Summary,
            string? Function,
            string? File,
            int Line,
            string? Backtrace);

        private sealed record CapturedDiagnosticItem(
            Exception? Exception,
            CapturedGodotError? GodotError,
            string Source,
            DateTimeOffset ObservedUtc,
            bool IsPriority);

        private sealed record StackAttributionAnalysis(
            string? PrimaryOriginalSignature,
            string? PrimaryFrameSignature,
            string? SuspectedModId,
            string? SuspectedModName,
            string? SuspectedAssemblyName,
            string? SuspectedHarmonyOwner,
            int ModCandidateCount,
            IReadOnlyList<string> WrapperExpansions);

        private sealed record CorrelationEvent(
            DateTimeOffset ObservedUtc,
            bool IsPriorityRoot,
            string ExceptionType,
            string? ModId,
            string? AssemblyName,
            string? TargetSignature);

        private readonly record struct ModAttributionMatch(
            string? ModId,
            string? ModName,
            string? AssemblyName,
            string? HarmonyOwner,
            int ModCandidateCount);
    }

    internal sealed record RuntimeExceptionAttributionReport(
        string ExceptionType,
        string Message,
        RitsuDiagnosticConfidence Confidence,
        bool IsPriorityRootError,
        string? SuspectedModId,
        string? SuspectedModName,
        string? SuspectedAssemblyName,
        string? SuspectedHarmonyOwner,
        string? PrimaryTarget,
        IReadOnlyList<string> WrapperExpansions);
}
