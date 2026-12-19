using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Networking.Sidecar;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Networking.MessageExtensions
{
    internal readonly record struct RitsuNetMessageTailReadContext(
        NetMessageBus MessageBus,
        INetMessage BoxedMessage,
        ulong? OverrideSenderId);

    internal static class RitsuNetMessageBusTailPatches
    {
        private const int ByteBits = 8;

        private static readonly AccessTools.FieldRef<NetMessageBus, PacketReader>? ReaderRef =
            TryCreateFieldRef<PacketReader>("_reader");

        private static readonly AccessTools.FieldRef<NetMessageBus, PacketWriter>? WriterRef =
            TryCreateFieldRef<PacketWriter>("_writer");

        private static readonly MethodInfo SerializePostfixFactoryMethod =
            AccessTools.DeclaredMethod(typeof(RitsuNetMessageBusTailPatches), nameof(CreateSerializePostfix))
            ?? throw new MissingMethodException(typeof(RitsuNetMessageBusTailPatches).FullName,
                nameof(CreateSerializePostfix));

        private static readonly Lock RegistrationLock = new();
        private static readonly Dictionary<Type, TailOwnerRegistration> Registrations = [];
        private static Dictionary<Type, TailOwnerRegistration> _activeRegistrations = [];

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
            where TMessage : INetMessage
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

        internal static bool IsMessageTailActive<TMessage>() where TMessage : INetMessage
        {
            return !RitsuLibFramework.IsExecutionHalted &&
                   Volatile.Read(ref _activeRegistrations).ContainsKey(typeof(TMessage));
        }

        internal static void ClearActiveRegistrationsOnHalt()
        {
            Volatile.Write(ref _activeRegistrations, []);
        }

        internal static MethodInfo CreateSerializePostfix(MethodBase original)
        {
            ArgumentNullException.ThrowIfNull(original);
            var genericArgs = original.GetGenericArguments();
            if (genericArgs.Length != 1 || !typeof(INetMessage).IsAssignableFrom(genericArgs[0]))
                throw new InvalidOperationException(
                    $"Expected closed NetMessageBus.SerializeMessage<TMessage> target, got '{original}'.");

            var patchType = typeof(SerializePatch<>).MakeGenericType(genericArgs[0]);
            const string postfixName = nameof(SerializePatch<INetMessage>.Postfix);
            return AccessTools.DeclaredMethod(patchType, postfixName)
                   ?? throw new MissingMethodException(patchType.FullName, postfixName);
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
            var criticalConstructionFailed = false;
            foreach (var registration in registrations)
                try
                {
                    var closedSerialize = serializeDefinition.MakeGenericMethod(registration.MessageType);
                    var postfixFactory = new HarmonyMethod(SerializePostfixFactoryMethod)
                    {
                        priority = Priority.Last,
                    };
                    patches.Add(new(
                        registration.PatchId,
                        closedSerialize,
                        postfix: postfixFactory,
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

        private static class SerializePatch<TMessage> where TMessage : INetMessage
        {
            [HarmonyPriority(Priority.Last)]
            internal static void Postfix(
                NetMessageBus __instance,
                TMessage message,
                ref int length,
                ref byte[] __result)
            {
                if (RitsuLibFramework.IsExecutionHalted)
                    return;

                if (!Volatile.Read(ref _activeRegistrations).TryGetValue(typeof(TMessage), out var registration))
                    return;

                var writer = WriterRef?.Invoke(__instance)
                             ?? throw new InvalidOperationException("NetMessageBus has no active packet writer.");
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
