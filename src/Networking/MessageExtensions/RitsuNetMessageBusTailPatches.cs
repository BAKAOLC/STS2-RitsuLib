using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Networking.Sidecar;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Networking.MessageExtensions
{
    internal enum SerializeBoundaryGuardState
    {
        NotObserved = 0,
        Confirmed = 1,
        Unmatched = 2,
        MultipleMatches = 3,
    }

    internal readonly record struct RitsuNetMessageTailReadContext(
        NetMessageBus MessageBus,
        INetMessage BoxedMessage,
        ulong? OverrideSenderId);

    internal static class RitsuNetMessageBusTailPatches
    {
        private const int ByteBits = 8;
        private const string SerializePostfixMethodName = "Postfix";
        private const string InvokeSerializeMethodName = "InvokeSerialize";

        private static readonly MethodInfo PacketSerializeContractMethod =
            AccessTools.DeclaredMethod(typeof(IPacketSerializable), nameof(IPacketSerializable.Serialize),
                [typeof(PacketWriter)])
            ?? throw new MissingMethodException(typeof(IPacketSerializable).FullName,
                nameof(IPacketSerializable.Serialize));

        private static readonly AccessTools.FieldRef<NetMessageBus, PacketReader>? ReaderRef =
            TryCreateFieldRef<PacketReader>("_reader");

        private static readonly AccessTools.FieldRef<NetMessageBus, PacketWriter>? WriterRef =
            TryCreateFieldRef<PacketWriter>("_writer");

        private static readonly MethodInfo SerializePostfixFactoryMethod =
            AccessTools.DeclaredMethod(typeof(RitsuNetMessageBusTailPatches), nameof(CreateSerializePostfix))
            ?? throw new MissingMethodException(typeof(RitsuNetMessageBusTailPatches).FullName,
                nameof(CreateSerializePostfix));

        private static readonly MethodInfo SerializeTranspilerMethod =
            AccessTools.DeclaredMethod(typeof(RitsuNetMessageBusTailPatches), nameof(TranspileSerializeMessage))
            ?? throw new MissingMethodException(typeof(RitsuNetMessageBusTailPatches).FullName,
                nameof(TranspileSerializeMessage));

        private static readonly Lock RegistrationLock = new();
        private static readonly Dictionary<Type, TailOwnerRegistration> Registrations = [];
        private static Dictionary<Type, TailOwnerRegistration> _activeRegistrations = [];
        private static readonly ConcurrentDictionary<Type, SerializeBoundaryGuardState> SerializeBoundaryStates = new();

        private static readonly ConcurrentDictionary<(Type MessageType, SerializeBoundaryGuardState State), byte>
            ReportedBoundaryAnomalies = new();

        [ThreadStatic] private static Stack<RitsuNetMessageTailReadContext>? _readContextStack;

        internal static bool TryGetCurrentReadContext(out RitsuNetMessageTailReadContext context)
        {
            if (_readContextStack is { Count: > 0 } stack)
            {
                context = stack.Peek();
                return true;
            }

            context = default;
            return false;
        }

        internal static void Register<TMessage>(
            string patchId,
            string description,
            Action? beforeRead = null,
            bool isCritical = false,
            Action? onRequiredWriteFailure = null,
            bool omitEmptyTail = false,
            int? maxTotalPacketBytes = null,
            Action<INetMessage, ulong?, TailContainerReadStatus>? afterRead = null)
            where TMessage : struct, INetMessage
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(patchId);
            ArgumentException.ThrowIfNullOrWhiteSpace(description);

            lock (RegistrationLock)
            {
                if (Registrations.ContainsKey(typeof(TMessage)))
                    throw new InvalidOperationException(
                        $"A RitsuLib message-tail owner is already registered for {typeof(TMessage).FullName}.");

                Registrations.Add(typeof(TMessage), new(
                    typeof(TMessage),
                    patchId,
                    description,
                    isCritical,
                    omitEmptyTail,
                    maxTotalPacketBytes,
                    beforeRead,
                    afterRead,
                    onRequiredWriteFailure,
                    static (reader, payloadBitLimit) =>
                        RitsuNetMessageTailExtensions.ReadCore<TMessage>(reader, payloadBitLimit)));
            }
        }

        internal static bool IsMessageTailActive<TMessage>() where TMessage : struct, INetMessage
        {
            return !RitsuLibFramework.IsExecutionHalted &&
                   Volatile.Read(ref _activeRegistrations).ContainsKey(typeof(TMessage));
        }

        internal static SerializeBoundaryGuardState GetSerializeBoundaryGuardState<TMessage>()
            where TMessage : struct, INetMessage
        {
            return SerializeBoundaryStates.GetValueOrDefault(typeof(TMessage), SerializeBoundaryGuardState.NotObserved);
        }

        internal static bool IsSerializeBoundaryConfirmed<TMessage>() where TMessage : struct, INetMessage
        {
            return GetSerializeBoundaryGuardState<TMessage>() == SerializeBoundaryGuardState.Confirmed;
        }

        internal static bool IsGuardedSerializeForwarder(MethodBase method)
        {
            return method is
                   {
                       Name: InvokeSerializeMethodName,
                       DeclaringType: { IsGenericType: true } declaringType,
                   } &&
                   declaringType.GetGenericTypeDefinition() == typeof(SerializePatch<>);
        }

        private static bool IsGuardedSerializeForwarderFor(MethodBase candidate, MethodInfo expectedInvoker)
        {
            if (candidate == expectedInvoker)
                return true;

            if (candidate is DynamicMethod ||
                candidate.Name != InvokeSerializeMethodName ||
                candidate.DeclaringType != expectedInvoker.DeclaringType)
                return false;

            return candidate.Module == expectedInvoker.Module &&
                   candidate.MetadataToken == expectedInvoker.MetadataToken;
        }

        internal static void ClearActiveRegistrationsOnHalt()
        {
            Volatile.Write(ref _activeRegistrations, []);
            SerializeBoundaryStates.Clear();
            ReportedBoundaryAnomalies.Clear();
        }

        internal static MethodInfo CreateSerializePostfix(MethodBase original)
        {
            ArgumentNullException.ThrowIfNull(original);
            var genericArgs = original.GetGenericArguments();
            if (genericArgs.Length != 1 ||
                !genericArgs[0].IsValueType ||
                !typeof(INetMessage).IsAssignableFrom(genericArgs[0]))
                throw new InvalidOperationException(
                    $"Expected closed struct NetMessageBus.SerializeMessage<TMessage> target, got '{original}'.");

            var patchType = typeof(SerializePatch<>).MakeGenericType(genericArgs[0]);
            return AccessTools.DeclaredMethod(patchType, SerializePostfixMethodName)
                   ?? throw new MissingMethodException(patchType.FullName, SerializePostfixMethodName);
        }

        [HarmonyPriority(Priority.Last)]
        internal static IEnumerable<CodeInstruction> TranspileSerializeMessage(
            IEnumerable<CodeInstruction> instructions,
            MethodBase original)
        {
            ArgumentNullException.ThrowIfNull(instructions);
            ArgumentNullException.ThrowIfNull(original);

            var genericArgs = original.GetGenericArguments();
            if (genericArgs.Length != 1 ||
                !genericArgs[0].IsValueType ||
                !typeof(INetMessage).IsAssignableFrom(genericArgs[0]))
                return instructions;

            var messageType = genericArgs[0];
            var patchType = typeof(SerializePatch<>).MakeGenericType(messageType);
            var invoker = AccessTools.DeclaredMethod(patchType, InvokeSerializeMethodName)
                          ?? throw new MissingMethodException(patchType.FullName, InvokeSerializeMethodName);

            var list = instructions.ToList();
            var rewritten = 0;
            var alreadyGuarded = 0;
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].opcode == OpCodes.Call &&
                    list[i].operand is MethodBase existingTarget &&
                    IsGuardedSerializeForwarderFor(existingTarget, invoker))
                {
                    alreadyGuarded++;
                    continue;
                }

                if (i >= list.Count - 1 ||
                    list[i].opcode != OpCodes.Constrained ||
                    list[i].operand is not Type constrainedType ||
                    !MatchesMessageGenericParameter(constrainedType, messageType, original) ||
                    list[i + 1].opcode != OpCodes.Callvirt ||
                    list[i + 1].operand is not MethodInfo callee ||
                    !IsPacketSerializeInterfaceCall(callee))
                    continue;

                list[i].opcode = OpCodes.Nop;
                list[i].operand = null;
                list[i + 1].opcode = OpCodes.Call;
                list[i + 1].operand = invoker;
                rewritten++;
                i++;
            }

            var totalBoundaries = rewritten + alreadyGuarded;
            switch (totalBoundaries)
            {
                case 0:
                {
                    SerializeBoundaryStates[messageType] = SerializeBoundaryGuardState.Unmatched;
                    if (ReportedBoundaryAnomalies.TryAdd((messageType, SerializeBoundaryGuardState.Unmatched), 0))
                    {
                        var reason =
                            $"No constrained IPacketSerializable.Serialize call site was found in {original}; " +
                            "another transpiler or game update may have altered packet serialization.";
                        RitsuLibFramework.Logger.Warn($"[NetMessageTailExtensions] {reason}");
                        RitsuDiagnosticStore.RecordIssue(new(
                            RitsuDiagnosticSeverity.Warning,
                            RitsuDiagnosticCategory.CompatibilityWarning,
                            RitsuDiagnosticConfidence.Medium,
                            false,
                            $"net_message_tail_serialize_boundary_unmatched|{messageType.Name}",
                            "RitsuNetMessageBusTailPatches.TranspileSerializeMessage",
                            $"Packet serialization boundary not matched ({messageType.Name})",
                            reason));
                    }

                    break;
                }
                case 1:
                    SerializeBoundaryStates[messageType] = SerializeBoundaryGuardState.Confirmed;
                    break;
                case > 1:
                {
                    SerializeBoundaryStates[messageType] = SerializeBoundaryGuardState.MultipleMatches;
                    if (ReportedBoundaryAnomalies.TryAdd((messageType, SerializeBoundaryGuardState.MultipleMatches), 0))
                    {
                        var reason =
                            $"Observed {totalBoundaries} packet serialization call sites (rewritten={rewritten}, alreadyGuarded={alreadyGuarded}) in {original}; " +
                            "expected 1 in vanilla IL.";
                        RitsuLibFramework.Logger.Warn($"[NetMessageTailExtensions] {reason}");
                        RitsuDiagnosticStore.RecordIssue(new(
                            RitsuDiagnosticSeverity.Warning,
                            RitsuDiagnosticCategory.CompatibilityWarning,
                            RitsuDiagnosticConfidence.Low,
                            false,
                            $"net_message_tail_serialize_boundary_multiple|{messageType.Name}",
                            "RitsuNetMessageBusTailPatches.TranspileSerializeMessage",
                            $"Multiple packet serialization call sites matched ({messageType.Name})",
                            reason));
                    }

                    break;
                }
            }

            return list;
        }

        internal static bool ApplySerializePatches(ModPatcher patcher)
        {
            ArgumentNullException.ThrowIfNull(patcher);

            if (WriterRef == null)
            {
                Volatile.Write(ref _activeRegistrations, []);
                RitsuLibFramework.Logger.Warn(
                    "[NetMessageTailExtensions] NetMessageBus._writer is unavailable; message tails cannot be serialized.");
                RecordTailDegradation("writer_unavailable",
                    "NetMessageBus._writer is unavailable; message tail serialization disabled.");
                return true;
            }

            var serializeDefinition = AccessTools.DeclaredMethod(
                typeof(NetMessageBus),
                nameof(NetMessageBus.SerializeMessage));
            if (serializeDefinition is not { IsGenericMethodDefinition: true })
            {
                Volatile.Write(ref _activeRegistrations, []);
                RitsuLibFramework.Logger.Warn(
                    "[NetMessageTailExtensions] NetMessageBus serialization surface is unavailable; " +
                    "message tails cannot be serialized.");
                RecordTailDegradation("serialize_method_unavailable",
                    "NetMessageBus.SerializeMessage<T> is unavailable; message tail serialization disabled.");
                return true;
            }

            TailOwnerRegistration[] registrations;
            lock (RegistrationLock)
            {
                registrations = [.. Registrations.Values];
            }

            var patches = new List<DynamicPatchInfo>(registrations.Length);
            SerializeBoundaryStates.Clear();
            ReportedBoundaryAnomalies.Clear();
            var criticalConstructionFailed = false;
            foreach (var registration in registrations)
                try
                {
                    var closedSerialize = serializeDefinition.MakeGenericMethod(registration.MessageType);
                    var postfixFactory = new HarmonyMethod(SerializePostfixFactoryMethod)
                    {
                        priority = Priority.Last,
                    };
                    var serializeBoundaryTranspiler = new HarmonyMethod(SerializeTranspilerMethod)
                    {
                        priority = Priority.Last,
                    };
                    patches.Add(new(
                        registration.PatchId,
                        closedSerialize,
                        postfix: postfixFactory,
                        transpiler: serializeBoundaryTranspiler,
                        isCritical: registration.IsCritical,
                        description: registration.Description));
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    var message =
                        $"Failed to construct message tail serialize patch '{registration.PatchId}' for {registration.MessageType.Name}: {ex.GetBaseException().Message}";
                    RitsuLibFramework.Logger.Warn($"[NetMessageTailExtensions] {message}");
                    RecordTailDegradation(registration.PatchId, message);
                    if (registration.IsCritical)
                        criticalConstructionFailed = true;
                }

            var applyResult = patches.Count == 0 ||
                              patcher.ApplyDynamicPatchesInternal(patches, false);
            var deserializeApplied = ReaderRef != null &&
                                     patcher.TryGetPatchApplyState(
                                         new(PatchRegistrationKind.Static,
                                             RitsuNetMessageBusTailDeserializePatch.PatchId),
                                         out var deserializeState) &&
                                     deserializeState == PatchApplyState.Applied;

            var nextActive = new Dictionary<Type, TailOwnerRegistration>();
            if (deserializeApplied)
            {
                foreach (var registration in registrations)
                {
                    var serializeApplied = patcher.TryGetPatchApplyState(
                                               new(PatchRegistrationKind.Dynamic, registration.PatchId),
                                               out var serializeState) &&
                                           serializeState == PatchApplyState.Applied;
                    if (serializeApplied)
                    {
                        nextActive[registration.MessageType] = registration;
                        var boundaryState = SerializeBoundaryStates.GetValueOrDefault(
                            registration.MessageType,
                            SerializeBoundaryGuardState.NotObserved);
                        if (boundaryState == SerializeBoundaryGuardState.NotObserved)
                            RitsuLibFramework.Logger.Warn(
                                $"[NetMessageTailExtensions] Message tail '{registration.PatchId}' for {registration.MessageType.Name} is active, " +
                                $"but serialize inlining boundary state is {boundaryState}.");
                    }
                    else
                    {
                        var reason =
                            $"Disabled message tail '{registration.PatchId}' for {registration.MessageType.Name} because serialize patch state is {serializeState}.";
                        RitsuLibFramework.Logger.Warn($"[NetMessageTailExtensions] {reason}");
                        RecordTailDegradation(registration.PatchId, reason);
                    }
                }
            }
            else
            {
                const string reason =
                    "Disabled all message tails because RitsuNetMessageBusTailDeserializePatch or NetMessageBus._reader is not active.";
                RitsuLibFramework.Logger.Warn($"[NetMessageTailExtensions] {reason}");
                RecordTailDegradation("deserialize_inactive", reason);
            }

            Volatile.Write(ref _activeRegistrations, nextActive);
            return applyResult && !criticalConstructionFailed;
        }

        internal static void ValidateReaderAccess()
        {
            if (ReaderRef == null)
                throw new MissingFieldException(typeof(NetMessageBus).FullName, "_reader");
        }

        internal static void Read(NetMessageBus messageBus, INetMessage message, ulong? overrideSenderId)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (!Volatile.Read(ref _activeRegistrations).TryGetValue(message.GetType(), out var registration))
                return;

            var reader = ReaderRef?.Invoke(messageBus)
                         ?? throw new InvalidOperationException("NetMessageBus has no active packet reader.");
            var effectivePayloadBytes = RitsuLibSidecarNativeTrailerEvidence.GetEffectivePayloadByteLength(
                reader.Buffer);
            var payloadBitLimit = (long)effectivePayloadBytes * ByteBits;

            var stack = _readContextStack ??= new();
            stack.Push(new(messageBus, message, overrideSenderId));
            try
            {
                registration.BeforeRead?.Invoke();
                var status = registration.ReadTail(reader, payloadBitLimit);
                registration.AfterRead?.Invoke(message, overrideSenderId, status);
            }
            finally
            {
                stack.Pop();
            }
        }

        private static void RecordTailDegradation(string key, string message)
        {
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.Medium,
                false,
                $"net_message_tail_degraded|{key}",
                "RitsuNetMessageBusTailPatches",
                "Network message tail feature degraded",
                message));
        }

        private static AccessTools.FieldRef<NetMessageBus, TField>? TryCreateFieldRef<TField>(string fieldName)
        {
            try
            {
                return AccessTools.FieldRefAccess<NetMessageBus, TField>(fieldName);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static bool MatchesMessageGenericParameter(Type constrainedType, Type messageType, MethodBase original)
        {
            if (constrainedType == messageType)
                return true;

            if (constrainedType is not { IsGenericMethodParameter: true, GenericParameterPosition: 0 })
                return false;

            var originalDefinition = original is MethodInfo { IsGenericMethod: true } methodInfo
                ? methodInfo.GetGenericMethodDefinition()
                : original;
            return constrainedType.DeclaringMethod is { } declaringMethod &&
                   declaringMethod.MetadataToken == originalDefinition.MetadataToken &&
                   declaringMethod.Module == originalDefinition.Module;
        }

        private static bool IsPacketSerializeInterfaceCall(MethodInfo callee)
        {
            if (callee == PacketSerializeContractMethod)
                return true;

            if (callee is DynamicMethod ||
                callee.DeclaringType != typeof(IPacketSerializable) ||
                callee.Name != nameof(IPacketSerializable.Serialize))
                return false;

            return callee.Module == PacketSerializeContractMethod.Module &&
                   callee.MetadataToken == PacketSerializeContractMethod.MetadataToken;
        }

        private static class SerializePatch<TMessage> where TMessage : struct, INetMessage
        {
            [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
            internal static void InvokeSerialize(ref TMessage message, PacketWriter writer)
            {
                message.Serialize(writer);
            }

            [HarmonyPriority(Priority.Last)]
            internal static void Postfix(
                NetMessageBus __instance,
                TMessage message,
                bool __runOriginal,
                ref int length,
                ref byte[] __result)
            {
                if (RitsuLibFramework.IsExecutionHalted)
                    return;

                if (!Volatile.Read(ref _activeRegistrations).TryGetValue(typeof(TMessage), out var registration))
                    return;

                var writer = WriterRef?.Invoke(__instance)
                             ?? throw new InvalidOperationException("NetMessageBus has no active packet writer.");

                if (!__runOriginal || !ReferenceEquals(__result, writer.Buffer))
                {
                    HandleForeignSerializationResult(registration, message, __runOriginal);
                    return;
                }

                try
                {
                    var effectiveMaxPacketBytes = registration.MaxTotalPacketBytes.HasValue
                        ? Math.Max(0,
                            registration.MaxTotalPacketBytes.Value - RitsuLibSidecarNativeTrailerLayout.TrailerSize)
                        : (int?)null;
                    RitsuNetMessageTailExtensions.WriteWithRequiredEnforcement(
                        writer,
                        message,
                        registration.OmitEmptyTail,
                        effectiveMaxPacketBytes);
                }
                catch (RequiredTailPayloadWriteException ex)
                {
                    try
                    {
                        registration.OnRequiredWriteFailure?.Invoke();
                    }
                    catch (Exception cleanupEx) when (RitsuLibExceptionPolicy.IsRecoverable(cleanupEx))
                    {
                        _ = cleanupEx;
                    }

                    RitsuLibFramework.Logger.ErrorNoTrace(
                        $"[NetMessageTailExtensions] Aborting {typeof(TMessage).Name} serialization to prevent multiplayer desync: {ex.Message}");
                    RitsuDiagnosticStore.RecordIssue(new(
                        RitsuDiagnosticSeverity.Error,
                        RitsuDiagnosticCategory.FrameworkDegradedFeature,
                        RitsuDiagnosticConfidence.High,
                        false,
                        $"required_net_tail_write_failed|{typeof(TMessage).Name}|{ex.ExtensionId}",
                        "RitsuNetMessageBusTailPatches.SerializePatch",
                        $"Required multiplayer sync payload failed ({typeof(TMessage).Name})",
                        ex.Message));
                    throw;
                }

                length = checked((int)(((long)writer.BitPosition + ByteBits - 1) / ByteBits));
                __result = writer.Buffer;
            }

            private static void HandleForeignSerializationResult(
                TailOwnerRegistration registration,
                TMessage message,
                bool runOriginal)
            {
                if (RitsuNetMessageTailExtensions.TryGetPendingRequiredExtensionIds(message, out var pendingIds))
                {
                    try
                    {
                        registration.OnRequiredWriteFailure?.Invoke();
                    }
                    catch (Exception cleanupEx) when (RitsuLibExceptionPolicy.IsRecoverable(cleanupEx))
                    {
                        _ = cleanupEx;
                    }

                    var detail = !runOriginal
                        ? $"Aborted {typeof(TMessage).Name} serialization because another patch bypassed NetMessageBus.SerializeMessage while required RitsuLib sync payload(s) [{string.Join(", ", pendingIds)}] were pending."
                        : $"Aborted {typeof(TMessage).Name} serialization because another patch replaced the returned buffer outside NetMessageBus._writer while required RitsuLib sync payload(s) [{string.Join(", ", pendingIds)}] were pending.";
                    RitsuLibFramework.Logger.ErrorNoTrace($"[NetMessageTailExtensions] {detail}");
                    RitsuDiagnosticStore.RecordIssue(new(
                        RitsuDiagnosticSeverity.Error,
                        RitsuDiagnosticCategory.CompatibilityWarning,
                        RitsuDiagnosticConfidence.High,
                        false,
                        $"net_message_tail_bypassed_required|{typeof(TMessage).Name}",
                        "RitsuNetMessageBusTailPatches.SerializePatch",
                        $"Required multiplayer sync tail bypassed ({typeof(TMessage).Name})",
                        detail));
                    throw new RequiredTailPayloadWriteException(
                        string.Join(", ", pendingIds),
                        typeof(TMessage).Name,
                        detail);
                }

                var warning = !runOriginal
                    ? $"Preserved replacement packet for {typeof(TMessage).Name} because another patch skipped NetMessageBus.SerializeMessage."
                    : $"Preserved custom packet buffer for {typeof(TMessage).Name} because it does not match NetMessageBus._writer.Buffer.";
                RitsuLibFramework.Logger.Warn($"[NetMessageTailExtensions] {warning}");
                RitsuDiagnosticStore.RecordIssue(new(
                    RitsuDiagnosticSeverity.Warning,
                    RitsuDiagnosticCategory.CompatibilityWarning,
                    RitsuDiagnosticConfidence.Medium,
                    false,
                    $"net_message_tail_preserved_foreign_buffer|{typeof(TMessage).Name}",
                    "RitsuNetMessageBusTailPatches.SerializePatch",
                    $"Network message tail skipped for custom packet ({typeof(TMessage).Name})",
                    warning));
            }
        }

        private sealed record TailOwnerRegistration(
            Type MessageType,
            string PatchId,
            string Description,
            bool IsCritical,
            bool OmitEmptyTail,
            int? MaxTotalPacketBytes,
            Action? BeforeRead,
            Action<INetMessage, ulong?, TailContainerReadStatus>? AfterRead,
            Action? OnRequiredWriteFailure,
            Func<PacketReader, long?, TailContainerReadStatus> ReadTail);
    }

    internal sealed class RitsuNetMessageBusTailDeserializePatch : IPatchMethod
    {
        public static string PatchId => "ritsulib_message_tail_bus_deserialize";
        public static bool IsCritical => false;

        public static string Description =>
            "Read RitsuLib-owned message tails at the non-inlined message-bus boundary";

        public static ModPatchTarget[] GetTargets()
        {
            RitsuNetMessageBusTailPatches.ValidateReaderAccess();
            return
            [
                new(
                    typeof(NetMessageBus),
                    nameof(NetMessageBus.TryDeserializeMessage),
                    [typeof(byte[]), typeof(INetMessage).MakeByRefType(), typeof(ulong?).MakeByRefType()]),
            ];
        }

        [HarmonyPriority(Priority.First)]
        private static void Postfix(
            NetMessageBus __instance,
            bool __result,
            INetMessage? message,
            ulong? overrideSenderId)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return;

            if (__result && message != null)
                RitsuNetMessageBusTailPatches.Read(__instance, message, overrideSenderId);
        }
    }
}
