using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using HarmonyLib;
using STS2RitsuLib.Compat;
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
        private const int MaxConsecutivePriorityReads = 4;
        private const int MaxLoggedExceptionKeys = 128;

        private static readonly Channel<CapturedDiagnosticItem> PriorityChannel =
            Channel.CreateBounded<CapturedDiagnosticItem>(
                new(PriorityChannelCapacity)
                {
                    SingleReader = true,
                    FullMode = BoundedChannelFullMode.DropOldest,
                },
                OnChannelItemDropped);

        private static readonly Channel<CapturedDiagnosticItem> StandardChannel =
            Channel.CreateBounded<CapturedDiagnosticItem>(
                new(StandardChannelCapacity)
                {
                    SingleReader = true,
                    FullMode = BoundedChannelFullMode.DropOldest,
                },
                OnChannelItemDropped);

        private static readonly Lock ConsumerLock = new();
        private static readonly Queue<CorrelationEvent> RecentCorrelations = new();

        private static readonly ConcurrentDictionary<string, string> RecordedFailedModFingerprints =
            new(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, int> LoggedExceptionCounts =
            new(StringComparer.Ordinal);

        private static int _loggedExceptionKeyCount;
        private static Sts2ModAttributionSnapshot _modAttributionSnapshot = Sts2ModAttributionSnapshot.Empty;
        private static int _consumerStarted;
        private static int _queuedWorkCount;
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

        internal static Sts2ModAttributionSnapshot GetModAttributionSnapshot()
        {
            return Volatile.Read(ref _modAttributionSnapshot);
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
                    if (root is HarmonyNullTaskResultException nullTaskEx)
                        return nullTaskEx.AttributionReport;

                    var isPriorityRoot = IsPriorityBinaryOrLoadException(root);
                    var analysis = AnalyzeStackAndWrappers(root, modSnapshot);
                    var confidence = DetermineConfidence(isPriorityRoot, analysis);
                    var primaryTarget = analysis.PrimaryOriginalSignature ?? analysis.PrimaryFrameSignature;
                    return new(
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

        private static void OnChannelItemDropped(CapturedDiagnosticItem _)
        {
            Interlocked.Decrement(ref _queuedWorkCount);
            RitsuDiagnosticStore.IncrementDroppedExceptionEvents();
        }

        private static async Task ConsumeLoopAsync()
        {
            Task<bool>? priorityWait = null;
            Task<bool>? standardWait = null;
            var consecutivePriorityReads = 0;

            while (true)
            {
                try
                {
                    if (consecutivePriorityReads >= MaxConsecutivePriorityReads &&
                        StandardChannel.Reader.TryRead(out var fairStandardItem))
                    {
                        consecutivePriorityReads = 0;
                        ProcessItemSafe(fairStandardItem);
                        continue;
                    }

                    if (PriorityChannel.Reader.TryRead(out var priorityItem))
                    {
                        consecutivePriorityReads++;
                        ProcessItemSafe(priorityItem);
                        continue;
                    }

                    if (StandardChannel.Reader.TryRead(out var standardItem))
                    {
                        consecutivePriorityReads = 0;
                        ProcessItemSafe(standardItem);
                        continue;
                    }

                    consecutivePriorityReads = 0;
                    if (priorityWait is { IsCompleted: true })
                        priorityWait = null;
                    if (standardWait is { IsCompleted: true })
                        standardWait = null;

                    priorityWait ??= PriorityChannel.Reader.WaitToReadAsync().AsTask();
                    standardWait ??= StandardChannel.Reader.WaitToReadAsync().AsTask();
                    await Task.WhenAny(priorityWait, standardWait).ConfigureAwait(false);

                    if (priorityWait.IsCompleted)
                        priorityWait = null;
                    if (standardWait.IsCompleted)
                        standardWait = null;
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    if (priorityWait is { IsCompleted: true })
                        priorityWait = null;
                    if (standardWait is { IsCompleted: true })
                        standardWait = null;
                    _ = ex;
                }
            }
        }

        private static void ProcessItemSafe(CapturedDiagnosticItem item)
        {
            try
            {
                ProcessException(item.Exception, item.Source, item.ObservedUtc);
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
                if (root is HarmonyNullTaskResultException nullTaskEx)
                {
                    HandleAttributedNullTaskException(nullTaskEx, source, observedUtc);
                    continue;
                }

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

                LogAttributedExceptionDiagnostic(dedupKey, root, source, stackAnalysis, correlationHint);
            }
        }

        private static void HandleAttributedNullTaskException(
            HarmonyNullTaskResultException nullTaskEx,
            string source,
            DateTimeOffset observedUtc)
        {
            var report = nullTaskEx.AttributionReport;
            FindAndRecordCorrelationHint(
                observedUtc,
                report.IsPriorityRootError,
                report.ExceptionType,
                report.SuspectedModId,
                report.SuspectedAssemblyName,
                report.PrimaryTarget);

            if (nullTaskEx.AlreadyRecordedInDiagnostics)
                return;

            var dedupKey = BuildCrossSourceDedupKey(report.ExceptionType, report.Message, report.PrimaryTarget);
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Error,
                RitsuDiagnosticCategory.PatchConflict,
                report.Confidence,
                false,
                dedupKey,
                source,
                "Patched async method returned null Task",
                report.Message,
                report.SuspectedModId,
                report.SuspectedModName,
                report.SuspectedAssemblyName,
                report.SuspectedHarmonyOwner,
                report.PrimaryTarget,
                nullTaskEx.ToString(),
                Ownership: string.IsNullOrWhiteSpace(report.SuspectedModId) &&
                           string.IsNullOrWhiteSpace(report.SuspectedAssemblyName) &&
                           string.IsNullOrWhiteSpace(report.SuspectedHarmonyOwner)
                    ? RitsuDiagnosticOwnership.Auto
                    : RitsuDiagnosticOwnership.External));
        }

        private static void RecordFailedModsFromSnapshot(Sts2ModAttributionSnapshot snapshot)
        {
            if (snapshot.FailedMods.Count == 0)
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
                var assemblyDiscriminator =
                    !string.IsNullOrWhiteSpace(failedMod.AssemblyFullName)
                        ? failedMod.AssemblyFullName
                        : !string.IsNullOrWhiteSpace(failedMod.AssemblyName) &&
                          !string.Equals(failedMod.AssemblyName, "<unknown>", StringComparison.Ordinal)
                            ? failedMod.AssemblyName
                            : null;
                var identityKey =
                    !failedMod.HasManifest && string.Equals(failedMod.ModId, "<unknown>", StringComparison.Ordinal)
                        ? $"<unknown>|{failedMod.Source}|{failedMod.WorkshopItemId?.ToString() ?? "none"}|{assemblyDiscriminator ?? errorText}"
                        : failedMod.ModId;

                if (RecordedFailedModFingerprints.TryGetValue(identityKey, out var recordedError) &&
                    string.Equals(recordedError, errorText, StringComparison.Ordinal))
                    continue;

                var stored = RitsuDiagnosticStore.RecordIssue(new(
                    RitsuDiagnosticSeverity.Error,
                    RitsuDiagnosticCategory.ModLoadFailure,
                    RitsuDiagnosticConfidence.High,
                    true,
                    $"mod_load_failure|{identityKey}",
                    "ModManager",
                    $"Mod failed to load: {label}",
                    errorText,
                    failedMod.ModId,
                    failedMod.ModName,
                    failedMod.AssemblyName,
                    TechnicalDetails:
                    $"ModId={failedMod.ModId}, Name={failedMod.ModName}, Version={failedMod.Version ?? "unknown"}, State={failedMod.LoadState}, Source={failedMod.Source}, WorkshopId={failedMod.WorkshopItemId?.ToString() ?? "none"}, Errors={errorText}",
                    ToastDedupKey: $"mod_load_failed|{identityKey}",
                    ToastTitle: "Mod Failed to Load",
                    ToastBody: $"{label} failed to load ({TruncateShort(errorText, 120)})."));
                if (stored)
                    RecordedFailedModFingerprints[identityKey] = errorText;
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
            int? firstRitsuLibVanillaFramesAbove = null;
            var traversedVanillaGameFrames = 0;
            var hasAttributionAmbiguity = false;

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
                            primaryAttribution =
                                CreatePatchEntryAttribution(executingPatch, traversedVanillaGameFrames);
                            if (executingPatch.ModCandidates.Count != 1 &&
                                !RitsuDiagnosticStore.IsRitsuLibAssemblyName(executingPatch.AssemblyName))
                                hasAttributionAmbiguity = true;
                        }
                        else if (TryAttributeMethodAssembly(
                                     original,
                                     modSnapshot,
                                     ref firstRitsuLibAssembly,
                                     ref firstRitsuLibVanillaFramesAbove,
                                     traversedVanillaGameFrames,
                                     out var originalAssemblyName,
                                     out _) is { } originalMatch)
                        {
                            if (!patchSnapshot.IsComplete)
                                hasAttributionAmbiguity = true;

                            ModAttributionMatch? transpiler = null;
                            if (patchSnapshot.IsComplete &&
                                i == 0 &&
                                (IsPriorityBinaryOrLoadException(exception) ||
                                 exception is InvalidProgramException))
                            {
                                transpiler = TryAttributeExternalTranspiler(
                                    patchSnapshot.Entries,
                                    hasStrongEvidence: true,
                                    isDistantCallerFrame: false,
                                    out var transpilerAmbiguous);
                                if (transpilerAmbiguous)
                                    hasAttributionAmbiguity = true;
                            }

                            primaryAttribution = transpiler != null &&
                                                 !string.Equals(
                                                     transpiler.Value.ModId,
                                                     originalMatch.ModId,
                                                     StringComparison.OrdinalIgnoreCase)
                                ? transpiler
                                : originalMatch;
                        }
                        else
                        {
                            if (!string.IsNullOrWhiteSpace(originalAssemblyName) && unknownAssemblyName == null)
                                unknownAssemblyName = originalAssemblyName;

                            if (!patchSnapshot.IsComplete)
                            {
                                hasAttributionAmbiguity = true;
                            }
                            else if (i == 0)
                            {
                                primaryAttribution = TryAttributeFromWrapperPatches(
                                    patchSnapshot.Entries,
                                    IsPriorityBinaryOrLoadException(exception),
                                    out var wrapperAmbiguous);
                                if (wrapperAmbiguous)
                                    hasAttributionAmbiguity = true;
                            }
                            else
                            {
                                if (wrapperFallback == null)
                                {
                                    wrapperFallback = TryAttributeExternalTranspiler(patchSnapshot.Entries,
                                        hasStrongEvidence: false,
                                        isDistantCallerFrame: traversedVanillaGameFrames > 0,
                                        out var fallbackAmbiguous);
                                    if (fallbackAmbiguous)
                                        hasAttributionAmbiguity = true;
                                }
                            }
                        }
                    }

                    if (IsVanillaGameAssembly(original))
                        traversedVanillaGameFrames++;

                    continue;
                }

                seenNonWrapperMethods.Add(method);

                if (primaryAttribution != null)
                    continue;

                var methodMatch = TryAttributeMethodAssembly(
                    method,
                    modSnapshot,
                    ref firstRitsuLibAssembly,
                    ref firstRitsuLibVanillaFramesAbove,
                    traversedVanillaGameFrames,
                    out var methodAssemblyName,
                    out var isVanillaGameFrame);
                if (methodMatch != null)
                {
                    primaryAttribution = methodMatch;
                    if (methodMatch.Value.ModCandidateCount != 1)
                        hasAttributionAmbiguity = true;
                }
                else if (!string.IsNullOrWhiteSpace(methodAssemblyName) && unknownAssemblyName == null)
                {
                    unknownAssemblyName = methodAssemblyName;
                    hasAttributionAmbiguity = true;
                }

                if (isVanillaGameFrame)
                    traversedVanillaGameFrames++;
            }

            var resolved = primaryAttribution ?? wrapperFallback;
            if (resolved == null &&
                unknownAssemblyName == null &&
                firstRitsuLibAssembly != null &&
                firstRitsuLibVanillaFramesAbove == 0)
                resolved = new("STS2-RitsuLib", "RitsuLib", firstRitsuLibAssembly, null, 1, true, false);

            return new(
                primaryOriginalSignature,
                primaryFrameSignature,
                resolved?.ModId,
                resolved?.ModName,
                resolved?.AssemblyName ?? unknownAssemblyName,
                resolved?.HarmonyOwner,
                resolved?.ModCandidateCount ?? 0,
                hasAttributionAmbiguity,
                resolved?.HasStrongEvidence ?? false,
                resolved?.IsDistantCallerFrame ?? false,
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

        private static ModAttributionMatch CreatePatchEntryAttribution(
            PatchEntrySnapshot entry,
            int traversedVanillaGameFrames)
        {
            var hasStrongEvidence = traversedVanillaGameFrames == 0;
            var isDistantCallerFrame = traversedVanillaGameFrames >= 2;
            return entry.ModCandidates.Count switch
            {
                1 => new(
                    entry.ModCandidates[0].ModId,
                    entry.ModCandidates[0].ModName,
                    entry.AssemblyName,
                    entry.Owner,
                    1,
                    hasStrongEvidence,
                    isDistantCallerFrame),
                > 1 => new(
                    string.Join(", ", entry.ModCandidates.Select(static c => c.ModId)),
                    string.Join(", ", entry.ModCandidates.Select(static c => c.ModName)),
                    entry.AssemblyName,
                    entry.Owner,
                    entry.ModCandidates.Count,
                    hasStrongEvidence,
                    isDistantCallerFrame),
                _ => RitsuDiagnosticStore.IsRitsuLibAssemblyName(entry.AssemblyName)
                    ? new("STS2-RitsuLib", "RitsuLib", entry.AssemblyName, entry.Owner, 1, hasStrongEvidence,
                        isDistantCallerFrame)
                    : new(null, null, entry.AssemblyName, entry.Owner, 0, hasStrongEvidence, isDistantCallerFrame),
            };
        }

        private static ModAttributionMatch? TryAttributeFromWrapperPatches(
            IReadOnlyList<PatchEntrySnapshot> entries,
            bool allowNonTranspilerFallback,
            out bool ambiguous)
        {
            var transpilerMatch = TryAttributeExternalTranspiler(
                entries,
                hasStrongEvidence: true,
                isDistantCallerFrame: false,
                out ambiguous);
            if (transpilerMatch != null || ambiguous)
                return transpilerMatch;

            if (!allowNonTranspilerFallback)
                return null;

            var externalEntries = entries
                .Where(static e => !IsInfrastructureAssemblyName(e.AssemblyName))
                .ToArray();
            return TryAttributeSoleDistinctMod(
                externalEntries,
                hasStrongEvidence: false,
                isDistantCallerFrame: false,
                out ambiguous);
        }

        private static ModAttributionMatch? TryAttributeExternalTranspiler(
            IReadOnlyList<PatchEntrySnapshot> entries,
            bool hasStrongEvidence,
            bool isDistantCallerFrame,
            out bool ambiguous)
        {
            var externalTranspilers = entries
                .Where(static e =>
                    e.Kind == HarmonyPatchKind.Transpiler && !IsInfrastructureAssemblyName(e.AssemblyName))
                .ToArray();
            return TryAttributeSoleDistinctMod(
                externalTranspilers,
                hasStrongEvidence,
                isDistantCallerFrame,
                out ambiguous);
        }

        private static ModAttributionMatch? TryAttributeMethodAssembly(
            MethodBase method,
            Sts2ModAttributionSnapshot modSnapshot,
            ref string? firstRitsuLibAssembly,
            ref int? firstRitsuLibVanillaFramesAbove,
            int traversedVanillaGameFrames,
            out string? unknownAssemblyName,
            out bool isVanillaGameFrame)
        {
            unknownAssemblyName = null;
            isVanillaGameFrame = false;
            var assembly = method.Module.Assembly;
            if (assembly.IsCollectible)
                return null;

            var asmName = SafeGetAssemblySimpleName(assembly);
            if (RitsuDiagnosticStore.IsRitsuLibAssemblyName(asmName))
            {
                if (firstRitsuLibAssembly == null)
                {
                    firstRitsuLibAssembly = asmName;
                    firstRitsuLibVanillaFramesAbove = traversedVanillaGameFrames;
                }

                return null;
            }

            if (string.Equals(asmName, "sts2", StringComparison.OrdinalIgnoreCase))
            {
                isVanillaGameFrame = true;
                return null;
            }

            if (string.IsNullOrWhiteSpace(asmName) || IsInfrastructureAssemblyName(asmName))
                return null;

            var hasStrongEvidence = traversedVanillaGameFrames == 0;
            var isDistantCallerFrame = traversedVanillaGameFrames >= 2;
            var candidates = modSnapshot.FindByAssemblyName(asmName);
            switch (candidates.Count)
            {
                case 1:
                    return new(
                        candidates[0].ModId,
                        candidates[0].ModName,
                        asmName,
                        null,
                        1,
                        hasStrongEvidence,
                        isDistantCallerFrame);
                case > 1:
                    return new(
                        string.Join(", ", candidates.Select(static c => c.ModId)),
                        string.Join(", ", candidates.Select(static c => c.ModName)),
                        asmName,
                        null,
                        candidates.Count,
                        hasStrongEvidence,
                        isDistantCallerFrame);
                default:
                    if (!string.IsNullOrWhiteSpace(asmName))
                        unknownAssemblyName = asmName;
                    return null;
            }
        }

        private static bool IsVanillaGameAssembly(MethodBase method)
        {
            try
            {
                var asmName = SafeGetAssemblySimpleName(method.Module.Assembly);
                return string.Equals(asmName, "sts2", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static ModAttributionMatch? TryAttributeSoleDistinctMod(
            PatchEntrySnapshot[] entries,
            bool hasStrongEvidence,
            bool isDistantCallerFrame,
            out bool ambiguous)
        {
            ambiguous = false;
            if (entries.Length == 0)
                return null;

            foreach (var entry in entries)
                if (entry.ModCandidates.Count != 1)
                {
                    ambiguous = true;
                    return null;
                }

            var distinctMods = entries
                .Select(static e => e.ModCandidates[0].ModId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (distinctMods.Length != 1)
            {
                ambiguous = true;
                return null;
            }

            var matched = entries[0];
            var candidate = matched.ModCandidates[0];
            return new(
                candidate.ModId,
                candidate.ModName,
                matched.AssemblyName,
                matched.Owner,
                1,
                hasStrongEvidence,
                isDistantCallerFrame);
        }

        private static RitsuDiagnosticConfidence DetermineConfidence(
            bool isPriorityRoot,
            StackAttributionAnalysis analysis)
        {
            if (isPriorityRoot &&
                analysis is { HasStrongEvidence: true, ModCandidateCount: 1, HasAttributionAmbiguity: false } &&
                !string.IsNullOrWhiteSpace(analysis.SuspectedModId))
                return RitsuDiagnosticConfidence.High;

            if (!analysis.IsDistantCallerFrame &&
                (analysis.ModCandidateCount == 1 ||
                 (isPriorityRoot && !string.IsNullOrWhiteSpace(analysis.SuspectedAssemblyName))))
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
                var retained = new List<CorrelationEvent>(RecentCorrelations.Count);
                while (RecentCorrelations.Count > 0)
                {
                    var item = RecentCorrelations.Dequeue();
                    if (Math.Abs((observedUtc - item.ObservedUtc).TotalSeconds) <= MaxCorrelationWindowSeconds)
                        retained.Add(item);
                }

                foreach (var item in retained)
                    RecentCorrelations.Enqueue(item);

                string? hint = null;
                if (!isPriorityRoot)
                    foreach (var recent in RecentCorrelations)
                    {
                        if (!recent.IsPriorityRoot)
                            continue;

                        var elapsed = observedUtc - recent.ObservedUtc;
                        if (elapsed < TimeSpan.Zero || elapsed.TotalSeconds > MaxCorrelationWindowSeconds)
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

                        var delta = (int)elapsed.TotalSeconds;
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
            string dedupKey,
            Exception root,
            string source,
            StackAttributionAnalysis analysis,
            string? correlationHint)
        {
            if (analysis.WrapperExpansions.Count == 0 && !IsPriorityBinaryOrLoadException(root))
                return;

            if (!ShouldLogAttributedException(dedupKey, out var occurrenceCount))
                return;

            var prev = _inObserve;
            _inObserve = true;
            try
            {
                var sb = new StringBuilder(512);
                var suffix = occurrenceCount > 1 ? $" (occurrence #{occurrenceCount})" : string.Empty;
                sb.AppendLine(
                    $"[Diagnostics] Runtime {root.GetType().Name} from '{source}'{suffix}: {root.Message}");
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

        private static bool ShouldLogAttributedException(string dedupKey, out int occurrenceCount)
        {
            if (LoggedExceptionCounts.ContainsKey(dedupKey))
            {
                occurrenceCount = LoggedExceptionCounts.AddOrUpdate(
                    dedupKey,
                    1,
                    static (_, current) => current < int.MaxValue ? current + 1 : int.MaxValue);
                return occurrenceCount is 10 or 50 or 250;
            }

            if (Interlocked.Increment(ref _loggedExceptionKeyCount) > MaxLoggedExceptionKeys)
            {
                Interlocked.Decrement(ref _loggedExceptionKeyCount);
                occurrenceCount = 0;
                return false;
            }

            if (LoggedExceptionCounts.TryAdd(dedupKey, 1))
            {
                occurrenceCount = 1;
                return true;
            }

            Interlocked.Decrement(ref _loggedExceptionKeyCount);
            occurrenceCount = LoggedExceptionCounts.AddOrUpdate(
                dedupKey,
                1,
                static (_, current) => current < int.MaxValue ? current + 1 : int.MaxValue);
            return occurrenceCount is 10 or 50 or 250;
        }

        private static string BuildCrossSourceDedupKey(string typeName, string message, string? target)
        {
            var firstLine = message.Split('\n', '\r')[0].Trim();
            if (firstLine.Length > 120)
            {
                var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(firstLine)))[..12];
                var cut = 107;
                if (char.IsHighSurrogate(firstLine[cut - 1]))
                    cut--;
                firstLine = $"{firstLine[..cut]}#{hash}";
            }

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
                return false;

            return assemblyName.Equals("sts2", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("0Harmony", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("GodotSharp", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("mscorlib", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("netstandard", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("MonoMod.", StringComparison.OrdinalIgnoreCase) ||
                   RitsuDiagnosticStore.IsRitsuLibAssemblyName(assemblyName);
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

        private sealed record CapturedDiagnosticItem(
            Exception Exception,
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
            bool HasAttributionAmbiguity,
            bool HasStrongEvidence,
            bool IsDistantCallerFrame,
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
            int ModCandidateCount,
            bool HasStrongEvidence,
            bool IsDistantCallerFrame);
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
