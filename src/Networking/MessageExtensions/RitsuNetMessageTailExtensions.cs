using System.Collections.Concurrent;
using System.Text;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Networking.Sidecar;

namespace STS2RitsuLib.Networking.MessageExtensions
{
    internal enum TailContainerReadStatus
    {
        Absent = 0,
        Valid = 1,
        Invalid = 2,
    }

    internal enum RequiredTailWriteKind
    {
        Omit = 0,
        Payload = 1,
        Failed = 2,
    }

    internal readonly record struct RequiredTailWriteResult(
        RequiredTailWriteKind Kind,
        byte[]? Payload,
        string? FailureReason)
    {
        internal static RequiredTailWriteResult Omit()
        {
            return new(RequiredTailWriteKind.Omit, null, null);
        }

        internal static RequiredTailWriteResult FromBytes(byte[] payload)
        {
            ArgumentNullException.ThrowIfNull(payload);
            return payload.Length == 0
                ? Omit()
                : new(RequiredTailWriteKind.Payload, payload, null);
        }

        internal static RequiredTailWriteResult Failed(string reason)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(reason);
            return new(RequiredTailWriteKind.Failed, null, reason);
        }
    }

    internal sealed class RequiredTailPayloadWriteException(
        string extensionId,
        string messageTypeName,
        string reason,
        Exception? innerException = null)
        : InvalidOperationException(
            $"Required network message tail '{extensionId}' for {messageTypeName} could not be written: {reason}",
            innerException)
    {
        internal string ExtensionId { get; } = extensionId;

        internal string MessageTypeName { get; } = messageTypeName;

        internal string Reason { get; } = reason;
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Registers and dispatches bounded, versioned extension payloads appended to vanilla network messages.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         注册并分发追加到原版网络消息末尾的有界版本化扩展载荷。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Registrations are process-wide and case-sensitive per message type. Each extension ID may be registered
    ///         only once, with at most 64 registrations per message type. Registrations remain active for the process
    ///         lifetime. The owner of a message's serialization patches must call <see cref="Write{TMessage}" /> and
    ///         <see cref="Read{TMessage}" /> exactly once after the vanilla body; other mods extending the same message
    ///         should only register their entries. Patch a stable outer serialization boundary: small message
    ///         <c>Serialize</c> and <c>Deserialize</c> methods may be inlined before Harmony can intercept them.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         注册在进程内按消息类型共享，扩展 ID 区分大小写且只能注册一次，每种消息类型最多注册 64 个扩展，
    ///         并在当前进程的生命周期内持续有效。消息序列化补丁的所有者必须在原版消息体之后各调用一次
    ///         <see cref="Write{TMessage}" /> 与 <see cref="Read{TMessage}" />；扩展同一消息的其他模组只应注册
    ///         各自条目。补丁应放在稳定的外层序列化边界；较短的消息 <c>Serialize</c> 与
    ///         <c>Deserialize</c> 方法可能在 Harmony 拦截前被内联。
    ///     </para>
    /// </remarks>
    public static class RitsuNetMessageTailExtensions
    {
        private const string Magic = "ritsulib.net.tail";
        private const int ContainerVersion = 2;
        private const int LegacyStringContainerVersion = 1;
        private const int ByteBits = 8;
        private const int IntBits = sizeof(int) * ByteBits;
        private const int MaxTailEntryCount = 64;
        private const int MaxTailIdentifierBytes = 256;
        private const int MaxTailPayloadBytes = (int)RitsuLibSidecarWire.MaxPayloadBytes;
        private const int MaxTailEncodedBytes = 8 * 1024 * 1024;

        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private static readonly ConcurrentDictionary<Type, SortedDictionary<string, ExtensionRegistration>>
            Registrations =
                new();

        internal sealed record TailEntry(string ExtensionId, int Version, byte[] Payload);

        internal static void Register<TMessage>(
            string extensionId,
            int version,
            Func<TMessage, string?> writePayload,
            Action<int, string> readPayload)
        {
            ValidateExtensionId(extensionId);
            ArgumentNullException.ThrowIfNull(writePayload);
            ArgumentNullException.ThrowIfNull(readPayload);
            if (version is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(version), version, "Version must fit in 8 bits.");

            AddRegistration<TMessage>(extensionId, new(
                version,
                message =>
                {
                    var payload = writePayload((TMessage)message);
                    if (string.IsNullOrWhiteSpace(payload))
                        return RequiredTailWriteResult.Omit();

                    EnsureStringLength(payload, MaxTailPayloadBytes, "Payload", nameof(payload));
                    return RequiredTailWriteResult.FromBytes(StrictUtf8.GetBytes(payload));
                },
                (payloadVersion, payload) => readPayload(payloadVersion, DecodePayloadString(payload.Span)),
                false));
        }

        internal static void RegisterRequiredBytes<TMessage>(
            string extensionId,
            int version,
            Func<TMessage, byte[]?> writePayload,
            Action<int, ReadOnlyMemory<byte>> readPayload,
            Func<TMessage, bool>? hasPendingPayload = null)
        {
            ValidateExtensionId(extensionId);
            ArgumentNullException.ThrowIfNull(writePayload);
            ArgumentNullException.ThrowIfNull(readPayload);
            if (version is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(version), version, "Version must fit in 8 bits.");

            AddRegistration<TMessage>(extensionId,
                new(
                    version,
                    message =>
                    {
                        var payload = writePayload((TMessage)message);
                        return payload is { Length: > 0 }
                            ? RequiredTailWriteResult.FromBytes(payload)
                            : RequiredTailWriteResult.Omit();
                    },
                    readPayload,
                    true,
                    hasPendingPayload == null ? null : message => hasPendingPayload((TMessage)message)));
        }

        internal static bool TryRegisterRequiredResultBytes<TMessage>(
            string extensionId,
            int version,
            Func<TMessage, RequiredTailWriteResult> writePayload,
            Action<int, ReadOnlyMemory<byte>> readPayload,
            Func<TMessage, bool>? hasPendingPayload = null)
        {
            ValidateExtensionId(extensionId);
            ArgumentNullException.ThrowIfNull(writePayload);
            ArgumentNullException.ThrowIfNull(readPayload);
            if (version is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(version), version, "Version must fit in 8 bits.");

            return TryAddRegistration<TMessage>(
                extensionId,
                new(
                    version,
                    message => writePayload((TMessage)message),
                    readPayload,
                    true,
                    hasPendingPayload == null ? null : message => hasPendingPayload((TMessage)message)));
        }

        internal static bool TryRegisterBytes<TMessage>(
            string extensionId,
            int version,
            Func<TMessage, byte[]?> writePayload,
            Action<int, ReadOnlyMemory<byte>> readPayload)
        {
            ValidateExtensionId(extensionId);
            ArgumentNullException.ThrowIfNull(writePayload);
            ArgumentNullException.ThrowIfNull(readPayload);
            if (version is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(version), version, "Version must fit in 8 bits.");

            return TryAddRegistration<TMessage>(
                extensionId,
                new(
                    version,
                    message =>
                    {
                        var payload = writePayload((TMessage)message);
                        return payload is { Length: > 0 }
                            ? RequiredTailWriteResult.FromBytes(payload)
                            : RequiredTailWriteResult.Omit();
                    },
                    readPayload,
                    false));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a bounded binary extension for <typeparamref name="TMessage" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TMessage" /> 注册有界二进制扩展。
        ///     </para>
        /// </summary>
        /// <typeparam name="TMessage">
        ///     <para xml:lang="en">The vanilla network message type being extended.</para>
        ///     <para xml:lang="zh-CN">要扩展的原版网络消息类型。</para>
        /// </typeparam>
        /// <param name="extensionId">
        ///     <para xml:lang="en">
        ///         A case-sensitive, UTF-8 ID owned by the registering mod and unique for this message type. Whitespace
        ///         and control characters are not allowed; the encoded ID is limited to 256 bytes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         归属于注册模组、使用 UTF-8 编码且在此消息类型中唯一并区分大小写的 ID；不得包含空白或控制
        ///         字符，编码后不得超过 256 字节。
        ///     </para>
        /// </param>
        /// <param name="version">
        ///     <para xml:lang="en">The payload version in the range 0 through 255.</para>
        ///     <para xml:lang="zh-CN">0 到 255 范围内的载荷版本。</para>
        /// </param>
        /// <param name="writePayload">
        ///     <para xml:lang="en">
        ///         Creates the outgoing payload; <see langword="null" /> or an empty array omits the entry. Payloads over
        ///         4 MiB are logged and omitted.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建发出载荷；返回 <see langword="null" /> 或空数组时省略此条目。超过 4 MiB 的载荷会被记录并省略。
        ///     </para>
        /// </param>
        /// <param name="readPayload">
        ///     <para xml:lang="en">
        ///         Consumes the received payload version and read-only bytes synchronously during deserialization.
        ///     </para>
        ///     <para xml:lang="zh-CN">在反序列化期间同步消费接收到的载荷版本与只读字节。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The extension ID is empty, malformed, or contains a disallowed character.</para>
        ///     <para xml:lang="zh-CN">扩展 ID 为空、格式无效或包含不允许的字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">The extension ID or a payload callback is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">扩展 ID 或载荷回调为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">The extension ID exceeds 256 encoded bytes, or the version does not fit in one byte.</para>
        ///     <para xml:lang="zh-CN">扩展 ID 编码后超过 256 字节，或版本无法用一个字节表示。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         The same ID is already registered for this message type, or its registration limit was reached.
        ///     </para>
        ///     <para xml:lang="zh-CN">同一 ID 已为此消息类型注册，或此消息类型已达到注册数量上限。</para>
        /// </exception>
        public static void RegisterBytes<TMessage>(
            string extensionId,
            int version,
            Func<TMessage, byte[]?> writePayload,
            Action<int, ReadOnlyMemory<byte>> readPayload)
        {
            ValidateExtensionId(extensionId);
            ArgumentNullException.ThrowIfNull(writePayload);
            ArgumentNullException.ThrowIfNull(readPayload);
            if (version is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(version), version, "Version must fit in 8 bits.");

            AddRegistration<TMessage>(extensionId,
                new(
                    version,
                    message =>
                    {
                        var payload = writePayload((TMessage)message);
                        return payload is { Length: > 0 }
                            ? RequiredTailWriteResult.FromBytes(payload)
                            : RequiredTailWriteResult.Omit();
                    },
                    readPayload,
                    false));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends all registered extensions for <typeparamref name="TMessage" /> after its vanilla body.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <typeparamref name="TMessage" /> 的原版消息体后追加所有已注册扩展。
        ///     </para>
        /// </summary>
        /// <typeparam name="TMessage">
        ///     <para xml:lang="en">The message type whose registered extensions are written.</para>
        ///     <para xml:lang="zh-CN">要写入已注册扩展的消息类型。</para>
        /// </typeparam>
        /// <param name="writer">
        ///     <para xml:lang="en">The writer positioned immediately after the vanilla message body.</para>
        ///     <para xml:lang="zh-CN">位于原版消息体末尾之后的写入器。</para>
        /// </param>
        /// <param name="message">
        ///     <para xml:lang="en">The message supplied to registered payload writers.</para>
        ///     <para xml:lang="zh-CN">提供给已注册载荷写入回调的消息。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">The writer or message is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">写入器或消息为 <see langword="null" />。</para>
        /// </exception>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Call this exactly once for each serialized message. Payload writers run synchronously in ordinal ID
        ///         order. Recoverable writer failures and payloads over 4 MiB are logged and omitted. If the complete
        ///         tail exceeds 8 MiB, it is logged and entirely omitted. Non-recoverable exceptions propagate.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每次序列化消息时只能调用一次。载荷写入回调按 ID 的序号顺序同步执行。可恢复的写入回调失败及
        ///         超过 4 MiB 的载荷会被记录并省略；完整消息尾超过 8 MiB 时会被记录并整体省略。不可恢复异常会
        ///         继续传播。
        ///     </para>
        /// </remarks>
        public static void Write<TMessage>(PacketWriter writer, TMessage message)
        {
            WriteCore(writer, message, false);
        }

        internal static void WriteWithRequiredEnforcement<TMessage>(
            PacketWriter writer,
            TMessage message,
            bool omitEmptyTail = false,
            int? maxTotalPacketBytes = null)
        {
            WriteCore(writer, message, true, omitEmptyTail, maxTotalPacketBytes);
        }

        internal static bool TryGetPendingRequiredExtensionIds<TMessage>(
            TMessage message,
            out IReadOnlyList<string> pendingExtensionIds)
        {
            ArgumentNullException.ThrowIfNull(message);
            if (!TryGetRegistrations<TMessage>(out var registrations))
            {
                pendingExtensionIds = [];
                return false;
            }

            List<string>? pending = null;
            foreach (var (id, registration) in registrations)
            {
                if (!registration.IsRequired)
                    continue;

                if (!HasPendingRequiredPayloadForMessage(registration, message))
                    continue;

                pending ??= [];
                pending.Add(id);
            }

            pendingExtensionIds = pending ?? (IReadOnlyList<string>)[];
            return pending is { Count: > 0 };
        }

        private static bool HasPendingRequiredPayloadForMessage(ExtensionRegistration registration, object message)
        {
            if (registration.HasPendingRequiredPayload is { } predicate)
                try
                {
                    return predicate(message);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    return true;
                }

            try
            {
                var result = registration.WritePayload(message);
                return result.Kind != RequiredTailWriteKind.Omit;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return true;
            }
        }

        internal static List<TailEntry> CollectEntries<TMessage>(TMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);

            if (!TryGetRegistrations<TMessage>(out var registrations))
                return [];

            var entries = new List<TailEntry>(registrations.Count);
            foreach (var (id, registration) in registrations)
            {
                RequiredTailWriteResult writeResult;
                try
                {
                    writeResult = registration.WritePayload(message);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Writer '{id}' failed for {typeof(TMessage).Name}: {ex.Message}");
                    continue;
                }

                if (writeResult.Kind != RequiredTailWriteKind.Payload ||
                    writeResult.Payload is not { Length: > 0 } payload)
                    continue;

                if (payload.Length > MaxTailPayloadBytes)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Writer '{id}' payload is {payload.Length} bytes; " +
                        $"maximum is {MaxTailPayloadBytes} bytes.");
                    continue;
                }

                entries.Add(new(id, registration.Version, payload));
            }

            return entries;
        }

        internal static void WriteCollectedEntries<TMessage>(
            PacketWriter writer,
            IReadOnlyList<TailEntry> entries,
            bool omitEmptyTail = false)
        {
            ArgumentNullException.ThrowIfNull(writer);
            ArgumentNullException.ThrowIfNull(entries);

            if (entries.Count == 0)
            {
                WriteEmptyTail(writer, omitEmptyTail);
                return;
            }

            var headerBits = ComputeHeaderBits();
            var maxTailBits = ComputeEffectiveTailBitBudget(writer, null);
            var selected = new List<TailEntry>(entries.Count);
            var encodedBits = headerBits;
            foreach (var entry in entries)
            {
                if (selected.Count >= MaxTailEntryCount)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Trailer for {typeof(TMessage).Name} exceeds " +
                        $"{MaxTailEntryCount} entries.");
                    RecordOptionalTrailerDegradation(typeof(TMessage).Name,
                        $"Optional trailer entry '{entry.ExtensionId}' omitted because entry limit ({MaxTailEntryCount}) was reached.");
                    break;
                }

                var entryBits = ComputeEntryBits(entry.ExtensionId, entry.Payload.Length);
                if (encodedBits + entryBits > maxTailBits)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Trailer entry '{entry.ExtensionId}' for {typeof(TMessage).Name} exceeds encoded budget.");
                    RecordOptionalTrailerDegradation(typeof(TMessage).Name,
                        $"Optional trailer entry '{entry.ExtensionId}' omitted because trailer budget was exceeded.");
                    continue;
                }

                selected.Add(entry);
                encodedBits += entryBits;
            }

            if (selected.Count == 0)
            {
                WriteEmptyTail(writer, omitEmptyTail);
                return;
            }

            WriteContainerEntries(writer, selected);
        }

        private static void WriteCore<TMessage>(
            PacketWriter writer,
            TMessage message,
            bool enforceRequired,
            bool omitEmptyTail = false,
            int? maxTotalPacketBytes = null)
        {
            ArgumentNullException.ThrowIfNull(writer);
            ArgumentNullException.ThrowIfNull(message);

            if (!TryGetRegistrations<TMessage>(out var registrations))
            {
                WriteEmptyTail(writer, omitEmptyTail);
                return;
            }

            var requiredEntries = new List<TailEntry>();
            var optionalEntries = new List<TailEntry>();
            foreach (var (id, registration) in registrations)
            {
                RequiredTailWriteResult writeResult;
                try
                {
                    writeResult = registration.WritePayload(message);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    if (enforceRequired && registration.IsRequired)
                        throw new RequiredTailPayloadWriteException(
                            id,
                            typeof(TMessage).Name,
                            $"Payload writer threw {ex.GetBaseException().GetType().Name}: {ex.GetBaseException().Message}",
                            ex);

                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Writer '{id}' failed for {typeof(TMessage).Name}: {ex.Message}");
                    continue;
                }

                if (writeResult.Kind == RequiredTailWriteKind.Failed)
                {
                    var failureReason = writeResult.FailureReason ?? "Required payload writer reported failure.";
                    if (enforceRequired && registration.IsRequired)
                        throw new RequiredTailPayloadWriteException(
                            id,
                            typeof(TMessage).Name,
                            failureReason);

                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Writer '{id}' reported failure for {typeof(TMessage).Name}: {failureReason}");
                    continue;
                }

                if (writeResult.Kind != RequiredTailWriteKind.Payload ||
                    writeResult.Payload is not { Length: > 0 } payload)
                    continue;

                if (payload.Length > MaxTailPayloadBytes)
                {
                    if (enforceRequired && registration.IsRequired)
                        throw new RequiredTailPayloadWriteException(
                            id,
                            typeof(TMessage).Name,
                            $"Payload is {payload.Length} bytes; maximum is {MaxTailPayloadBytes} bytes.");

                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Writer '{id}' payload is {payload.Length} bytes; " +
                        $"maximum is {MaxTailPayloadBytes} bytes.");
                    continue;
                }

                var entry = new TailEntry(id, registration.Version, payload);
                if (registration.IsRequired)
                    requiredEntries.Add(entry);
                else
                    optionalEntries.Add(entry);
            }

            if (requiredEntries.Count == 0 && optionalEntries.Count == 0)
            {
                WriteEmptyTail(writer, omitEmptyTail);
                return;
            }

            var headerBits = ComputeHeaderBits();
            var effectiveTailBitBudget = ComputeEffectiveTailBitBudget(writer, maxTotalPacketBytes);
            var selected = new List<TailEntry>(requiredEntries.Count + optionalEntries.Count);
            var encodedBits = headerBits;

            foreach (var entry in requiredEntries)
            {
                var entryBits = ComputeEntryBits(entry.ExtensionId, entry.Payload.Length);
                if (selected.Count >= MaxTailEntryCount || encodedBits + entryBits > effectiveTailBitBudget)
                {
                    if (enforceRequired)
                        throw new RequiredTailPayloadWriteException(
                            entry.ExtensionId,
                            typeof(TMessage).Name,
                            "Required trailer entry exceeds the allowed trailer or packet budget.");

                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Trailer for {typeof(TMessage).Name} exceeds budget.");
                    RecordOptionalTrailerDegradation(typeof(TMessage).Name,
                        "Trailer exceeded the allowed budget and was omitted.");
                    WriteEmptyTail(writer, omitEmptyTail);
                    return;
                }

                selected.Add(entry);
                encodedBits += entryBits;
            }

            foreach (var entry in optionalEntries)
            {
                if (selected.Count >= MaxTailEntryCount)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Optional trailer entry '{entry.ExtensionId}' for {typeof(TMessage).Name} omitted due to {MaxTailEntryCount}-entry limit.");
                    RecordOptionalTrailerDegradation(typeof(TMessage).Name,
                        $"Optional trailer entry '{entry.ExtensionId}' omitted due to entry limit.");
                    break;
                }

                var entryBits = ComputeEntryBits(entry.ExtensionId, entry.Payload.Length);
                if (encodedBits + entryBits > effectiveTailBitBudget)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Optional trailer entry '{entry.ExtensionId}' for {typeof(TMessage).Name} omitted due to encoded budget.");
                    RecordOptionalTrailerDegradation(typeof(TMessage).Name,
                        $"Optional trailer entry '{entry.ExtensionId}' omitted due to trailer or packet budget.");
                    continue;
                }

                selected.Add(entry);
                encodedBits += entryBits;
            }

            if (selected.Count == 0)
            {
                WriteEmptyTail(writer, omitEmptyTail);
                return;
            }

            selected.Sort(static (left, right) =>
                StringComparer.Ordinal.Compare(left.ExtensionId, right.ExtensionId));
            WriteContainerEntries(writer, selected);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Reads and dispatches all registered extensions following the vanilla
        ///         <typeparamref name="TMessage" /> body.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         读取并分发原版 <typeparamref name="TMessage" /> 消息体之后的所有已注册扩展。
        ///     </para>
        /// </summary>
        /// <typeparam name="TMessage">
        ///     <para xml:lang="en">The message type whose registered extensions are read.</para>
        ///     <para xml:lang="zh-CN">要读取已注册扩展的消息类型。</para>
        /// </typeparam>
        /// <param name="reader">
        ///     <para xml:lang="en">The reader positioned immediately after the vanilla message body.</para>
        ///     <para xml:lang="zh-CN">位于原版消息体末尾之后的读取器。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">The reader is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">读取器为 <see langword="null" />。</para>
        /// </exception>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Call this exactly once for each deserialized message. Unknown entries are skipped. Malformed data
        ///         and recoverable reader failures are logged without escaping; non-recoverable exceptions propagate.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每次反序列化消息时只能调用一次。未知条目会被跳过；格式错误的数据和可恢复的读取回调失败会被
        ///         记录而不向外抛出，不可恢复异常则继续传播。
        ///     </para>
        /// </remarks>
        public static void Read<TMessage>(PacketReader reader)
        {
            _ = ReadCore<TMessage>(reader);
        }

        internal static TailContainerReadStatus ReadCore<TMessage>(PacketReader reader, long? payloadBitLimit = null)
        {
            ArgumentNullException.ThrowIfNull(reader);

            var bitLimit = ResolveBitLimit(reader, payloadBitLimit);
            if (!HasRemainingBits(reader, 1, bitLimit))
                return TailContainerReadStatus.Absent;

            var registrationsById = TryGetRegistrations<TMessage>(out var registrations)
                ? registrations.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
                : new(StringComparer.Ordinal);

            try
            {
                if (!reader.ReadBool())
                    return TailContainerReadStatus.Absent;

                var magic = ReadBoundedString(reader, MaxTailIdentifierBytes, "Tail magic", bitLimit);
                if (!string.Equals(magic, Magic, StringComparison.Ordinal))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Unknown trailer magic '{magic}' for {typeof(TMessage).Name}.");
                    return TailContainerReadStatus.Invalid;
                }

                return ReadContainerAfterMagic<TMessage>(reader, magic, registrationsById, bitLimit);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetMessageTailExtensions] Failed to read trailer for {typeof(TMessage).Name}: {ex.Message}");
                return TailContainerReadStatus.Invalid;
            }
        }

        internal static TailContainerReadStatus ReadOrLegacySingleBytesCore<TMessage>(
            PacketReader reader,
            string legacyExtensionId,
            int legacyBytesVersion,
            int legacyStringVersion,
            Action<byte[], bool> readLegacy,
            long? payloadBitLimit = null)
        {
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentException.ThrowIfNullOrWhiteSpace(legacyExtensionId);
            ArgumentNullException.ThrowIfNull(readLegacy);
            if (legacyBytesVersion is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(legacyBytesVersion), legacyBytesVersion,
                    "Version must fit in 8 bits.");
            if (legacyStringVersion is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(legacyStringVersion), legacyStringVersion,
                    "Version must fit in 8 bits.");

            var bitLimit = ResolveBitLimit(reader, payloadBitLimit);
            if (!HasRemainingBits(reader, 1, bitLimit))
                return TailContainerReadStatus.Absent;

            try
            {
                if (!reader.ReadBool())
                    return TailContainerReadStatus.Absent;

                if (!HasRemainingBits(reader, ByteBits, bitLimit))
                    throw new InvalidDataException("Trailer tag byte is missing.");

                var firstByte = reader.ReadInt(ByteBits);
                if (firstByte == legacyBytesVersion)
                {
                    var legacyPayload = ReadPayloadBytes(reader, bitLimit);
                    readLegacy(legacyPayload, false);
                    return TailContainerReadStatus.Valid;
                }

                if (firstByte == legacyStringVersion)
                {
                    var legacyString = ReadBoundedString(reader, MaxTailPayloadBytes, "Legacy string payload",
                        bitLimit);
                    readLegacy(StrictUtf8.GetBytes(legacyString), true);
                    return TailContainerReadStatus.Valid;
                }

                if (!HasRemainingBits(reader, IntBits - ByteBits, bitLimit))
                    throw new InvalidDataException("Tail magic length is truncated.");

                var magicLength = firstByte | (reader.ReadInt(IntBits - ByteBits) << ByteBits);
                if (magicLength is < 0 or > MaxTailIdentifierBytes)
                    throw new InvalidDataException(
                        $"Tail magic length {magicLength} is outside the allowed range 0..{MaxTailIdentifierBytes}.");
                if (!HasRemainingBits(reader, (long)magicLength * ByteBits, bitLimit))
                    throw new InvalidDataException("Tail magic exceeds the remaining packet bytes.");

                var magicBytes = new byte[magicLength];
                reader.ReadBytes(magicBytes, magicLength);
                var magic = StrictUtf8.GetString(magicBytes);
                if (!string.Equals(magic, Magic, StringComparison.Ordinal))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Unknown trailer magic '{magic}' for {typeof(TMessage).Name}.");
                    return TailContainerReadStatus.Invalid;
                }

                var registrationsById = TryGetRegistrations<TMessage>(out var registrations)
                    ? registrations.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
                    : new(StringComparer.Ordinal);
                return ReadContainerAfterMagic<TMessage>(reader, magic, registrationsById, bitLimit);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetMessageTailExtensions] Failed to read trailer for {typeof(TMessage).Name} (legacy '{legacyExtensionId}'): {ex.Message}");
                return TailContainerReadStatus.Invalid;
            }
        }

        private static TailContainerReadStatus ReadContainerAfterMagic<TMessage>(
            PacketReader reader,
            string magic,
            Dictionary<string, ExtensionRegistration> registrationsById,
            long bitLimit)
        {
            if (!HasRemainingBits(reader, ByteBits, bitLimit))
                throw new InvalidDataException("Tail container version is missing.");

            var containerVersion = reader.ReadInt(ByteBits);
            if (containerVersion != LegacyStringContainerVersion && containerVersion != ContainerVersion)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetMessageTailExtensions] Unsupported trailer version {containerVersion} for {typeof(TMessage).Name}.");
                return TailContainerReadStatus.Invalid;
            }

            if (!HasRemainingBits(reader, IntBits, bitLimit))
                throw new InvalidDataException("Tail entry count is missing.");

            var count = reader.ReadInt();
            ValidateEntryCount(reader, count, bitLimit);
            var remainingEncodedBytes = MaxTailEncodedBytes;
            ConsumeEncodedBudget(ref remainingEncodedBytes, sizeof(int) + StrictUtf8.GetByteCount(magic));
            ConsumeEncodedBudget(ref remainingEncodedBytes, sizeof(byte) + sizeof(int));

            var parsedEntries = new List<TailEntry>(count);
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < count; i++)
            {
                var id = ReadBoundedString(
                    reader,
                    MaxTailIdentifierBytes,
                    "Tail extension ID",
                    ref remainingEncodedBytes,
                    bitLimit);
                if (!seenIds.Add(id))
                    throw new InvalidDataException($"Duplicate tail extension ID '{id}' in container.");
                if (!HasRemainingBits(reader, ByteBits, bitLimit))
                    throw new InvalidDataException("Tail entry version is missing.");

                var version = reader.ReadInt(ByteBits);
                ConsumeEncodedBudget(ref remainingEncodedBytes, sizeof(byte));
                var payload = containerVersion == LegacyStringContainerVersion
                    ? StrictUtf8.GetBytes(ReadBoundedString(
                        reader,
                        MaxTailPayloadBytes,
                        "Tail string payload",
                        ref remainingEncodedBytes,
                        bitLimit))
                    : ReadPayloadBytes(reader, ref remainingEncodedBytes, bitLimit);
                parsedEntries.Add(new(id, version, payload));
            }

            foreach (var entry in parsedEntries)
            {
                if (!registrationsById.TryGetValue(entry.ExtensionId, out var registration))
                    continue;

                try
                {
                    registration.ReadPayload(entry.Version, entry.Payload);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[NetMessageTailExtensions] Reader '{entry.ExtensionId}' failed for {typeof(TMessage).Name}: {ex.Message}");
                }
            }

            return TailContainerReadStatus.Valid;
        }

        private static long ComputeHeaderBits()
        {
            return 1L + (long)(sizeof(int) + StrictUtf8.GetByteCount(Magic)) * ByteBits + ByteBits + IntBits;
        }

        private static long ComputeEntryBits(string extensionId, int payloadLength)
        {
            return (long)(sizeof(int) + StrictUtf8.GetByteCount(extensionId)) * ByteBits +
                   ByteBits +
                   (long)(sizeof(int) + payloadLength) * ByteBits;
        }

        private static long ComputeEffectiveTailBitBudget(PacketWriter writer, int? maxTotalPacketBytes)
        {
            const long maxEncodedBits = (long)MaxTailEncodedBytes * ByteBits;
            var remainingWriterBits = Math.Max(0L, int.MaxValue - (long)writer.BitPosition);
            var budget = Math.Min(maxEncodedBits, remainingWriterBits);
            if (!maxTotalPacketBytes.HasValue)
                return budget;

            var packetRemainingBits = Math.Max(0L, (long)maxTotalPacketBytes.Value * ByteBits - writer.BitPosition);
            return Math.Min(budget, packetRemainingBits);
        }

        private static void WriteEmptyTail(PacketWriter writer, bool omitEmptyTail)
        {
            if (omitEmptyTail)
            {
                writer.ZeroByteRemainder();
                return;
            }

            writer.WriteBool(false);
        }

        private static void WriteContainerEntries(PacketWriter writer, IReadOnlyList<TailEntry> entries)
        {
            writer.WriteBool(true);
            writer.WriteString(Magic);
            writer.WriteInt(ContainerVersion, 8);
            writer.WriteInt(entries.Count);
            foreach (var entry in entries)
            {
                writer.WriteString(entry.ExtensionId);
                writer.WriteInt(entry.Version, 8);
                writer.WriteInt(entry.Payload.Length);
                writer.WriteBytes(entry.Payload, entry.Payload.Length);
            }
        }

        private static byte[] ReadPayloadBytes(PacketReader reader)
        {
            return ReadPayloadBytes(reader, ResolveBitLimit(reader, null));
        }

        private static byte[] ReadPayloadBytes(PacketReader reader, long bitLimit)
        {
            var remainingEncodedBytes = MaxTailPayloadBytes + sizeof(int);
            return ReadPayloadBytes(reader, ref remainingEncodedBytes, bitLimit);
        }

        private static byte[] ReadPayloadBytes(PacketReader reader, ref int remainingEncodedBytes, long bitLimit)
        {
            if (!HasRemainingBits(reader, IntBits, bitLimit))
                throw new InvalidDataException("Tail payload length is missing.");

            var length = reader.ReadInt();
            if (length is < 0 or > MaxTailPayloadBytes)
                throw new InvalidDataException(
                    $"Tail payload length {length} is outside the allowed range 0..{MaxTailPayloadBytes}.");
            ConsumeEncodedBudget(ref remainingEncodedBytes, sizeof(int) + length);
            if (!HasRemainingBits(reader, (long)length * ByteBits, bitLimit))
                throw new InvalidDataException("Tail payload exceeds the remaining packet bytes.");

            var payload = new byte[length];
            reader.ReadBytes(payload, length);
            return payload;
        }

        internal static void WriteLegacySingle(PacketWriter writer, string extensionId, int version, string? payload)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(extensionId);
            if (version is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(version), version, "Version must fit in 8 bits.");
            if (string.IsNullOrWhiteSpace(payload) ||
                !TryEnsureStringLength(payload, MaxTailPayloadBytes, "Payload"))
            {
                writer.WriteBool(false);
                return;
            }

            writer.WriteBool(true);
            writer.WriteInt(version, 8);
            writer.WriteString(payload);
        }

        internal static void WriteLegacySingleBytes(PacketWriter writer, string extensionId, int version,
            byte[]? payload)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(extensionId);
            if (version is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(version), version, "Version must fit in 8 bits.");
            if (payload is not { Length: > 0 })
            {
                writer.WriteBool(false);
                return;
            }

            if (payload.Length > MaxTailPayloadBytes)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetMessageTailExtensions] Legacy payload is {payload.Length} bytes; " +
                    $"maximum is {MaxTailPayloadBytes} bytes.");
                writer.WriteBool(false);
                return;
            }

            writer.WriteBool(true);
            writer.WriteInt(version, 8);
            writer.WriteInt(payload.Length);
            writer.WriteBytes(payload, payload.Length);
        }

        internal static string? TryReadLegacySingle(PacketReader reader, string extensionId, int expectedVersion)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(extensionId);
            if (expectedVersion is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(expectedVersion), expectedVersion,
                    "Version must fit in 8 bits.");
            if (!HasRemainingBits(reader, 1))
                return null;

            try
            {
                if (!HasRemainingBits(reader, 1) || !reader.ReadBool())
                    return null;

                if (!HasRemainingBits(reader, ByteBits))
                    throw new InvalidDataException("Legacy tail version is missing.");

                var version = reader.ReadInt(ByteBits);
                if (version == expectedVersion)
                    return ReadBoundedString(reader, MaxTailPayloadBytes, "Legacy tail payload");

                RitsuLibFramework.Logger.Warn(
                    $"[NetMessageTailExtensions] Unsupported legacy trailer version {version} for '{extensionId}'.");
                return null;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetMessageTailExtensions] Failed to read legacy trailer '{extensionId}': {ex.Message}");
                return null;
            }
        }

        internal static byte[]? TryReadLegacySingleBytes(
            PacketReader reader,
            string extensionId,
            int expectedVersion,
            int legacyStringVersion,
            out bool wasLegacyString)
        {
            wasLegacyString = false;
            ArgumentException.ThrowIfNullOrWhiteSpace(extensionId);
            if (expectedVersion is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(expectedVersion), expectedVersion,
                    "Version must fit in 8 bits.");
            if (legacyStringVersion is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(legacyStringVersion), legacyStringVersion,
                    "Version must fit in 8 bits.");
            if (!HasRemainingBits(reader, 1))
                return null;

            try
            {
                if (!HasRemainingBits(reader, 1) || !reader.ReadBool())
                    return null;

                if (!HasRemainingBits(reader, ByteBits))
                    throw new InvalidDataException("Legacy tail version is missing.");

                var version = reader.ReadInt(ByteBits);
                if (version == expectedVersion)
                    return ReadPayloadBytes(reader);

                if (version == legacyStringVersion)
                {
                    wasLegacyString = true;
                    return StrictUtf8.GetBytes(ReadBoundedString(reader, MaxTailPayloadBytes,
                        "Legacy string payload"));
                }

                RitsuLibFramework.Logger.Warn(
                    $"[NetMessageTailExtensions] Unsupported legacy trailer version {version} for '{extensionId}'.");
                return null;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[NetMessageTailExtensions] Failed to read legacy trailer '{extensionId}': {ex.Message}");
                return null;
            }
        }

        private static void AddRegistration<TMessage>(
            string extensionId,
            ExtensionRegistration registration)
        {
            var map = Registrations.GetOrAdd(typeof(TMessage),
                _ => new(StringComparer.Ordinal));
            lock (map)
            {
                if (map.ContainsKey(extensionId))
                    throw new InvalidOperationException(
                        $"Extension '{extensionId}' is already registered for {typeof(TMessage).FullName}.");
                if (map.Count >= MaxTailEntryCount)
                    throw new InvalidOperationException(
                        $"Message type {typeof(TMessage).FullName} already has the maximum of " +
                        $"{MaxTailEntryCount} registered extensions.");

                map.Add(extensionId, registration);
            }
        }

        private static bool TryAddRegistration<TMessage>(
            string extensionId,
            ExtensionRegistration registration)
        {
            var map = Registrations.GetOrAdd(typeof(TMessage),
                _ => new(StringComparer.Ordinal));
            lock (map)
            {
                if (map.ContainsKey(extensionId))
                    return false;
                if (map.Count >= MaxTailEntryCount)
                    return false;

                map.Add(extensionId, registration);
                return true;
            }
        }

        private static void ValidateExtensionId(string extensionId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(extensionId);
            if (extensionId.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)))
                throw new ArgumentException("Extension ID must not contain whitespace or control characters.",
                    nameof(extensionId));

            try
            {
                EnsureStringLength(extensionId, MaxTailIdentifierBytes, "Extension ID", nameof(extensionId));
            }
            catch (EncoderFallbackException exception)
            {
                throw new ArgumentException("Extension ID must be valid UTF-16 text.", nameof(extensionId), exception);
            }
        }

        private static bool TryGetRegistrations<TMessage>(
            out IReadOnlyList<KeyValuePair<string, ExtensionRegistration>> registrations)
        {
            if (!Registrations.TryGetValue(typeof(TMessage), out var map))
            {
                registrations = [];
                return false;
            }

            lock (map)
            {
                registrations = [.. map];
            }

            return registrations.Count > 0;
        }

        private static void ValidateEntryCount(PacketReader reader, int count, long bitLimit)
        {
            if (count is < 0 or > MaxTailEntryCount)
                throw new InvalidDataException(
                    $"Tail entry count {count} is outside the allowed range 0..{MaxTailEntryCount}.");

            const int minimumEntryBits = IntBits + ByteBits + IntBits;
            if (!HasRemainingBits(reader, (long)count * minimumEntryBits, bitLimit))
                throw new InvalidDataException("Tail entry count exceeds the remaining packet bytes.");
        }

        private static string ReadBoundedString(PacketReader reader, int maxBytes, string fieldName)
        {
            return ReadBoundedString(reader, maxBytes, fieldName, ResolveBitLimit(reader, null));
        }

        private static string ReadBoundedString(PacketReader reader, int maxBytes, string fieldName, long bitLimit)
        {
            var remainingEncodedBytes = maxBytes + sizeof(int);
            return ReadBoundedString(reader, maxBytes, fieldName, ref remainingEncodedBytes, bitLimit);
        }

        private static string ReadBoundedString(
            PacketReader reader,
            int maxBytes,
            string fieldName,
            ref int remainingEncodedBytes,
            long bitLimit)
        {
            if (!HasRemainingBits(reader, IntBits, bitLimit))
                throw new InvalidDataException($"{fieldName} length is missing.");

            var length = reader.ReadInt();
            if (length < 0 || length > maxBytes)
                throw new InvalidDataException(
                    $"{fieldName} length {length} is outside the allowed range 0..{maxBytes}.");
            ConsumeEncodedBudget(ref remainingEncodedBytes, sizeof(int) + length);
            if (!HasRemainingBits(reader, (long)length * ByteBits, bitLimit))
                throw new InvalidDataException($"{fieldName} exceeds the remaining packet bytes.");

            var data = new byte[length];
            reader.ReadBytes(data, length);
            return StrictUtf8.GetString(data);
        }

        private static void ConsumeEncodedBudget(ref int remainingBytes, int consumedBytes)
        {
            if (consumedBytes < 0 || consumedBytes > remainingBytes)
                throw new InvalidDataException(
                    $"Tail container exceeds the {MaxTailEncodedBytes}-byte encoded budget.");

            remainingBytes -= consumedBytes;
        }

        private static string DecodePayloadString(ReadOnlySpan<byte> payload)
        {
            if (payload.Length > MaxTailPayloadBytes)
                throw new InvalidDataException(
                    $"Tail string payload exceeds {MaxTailPayloadBytes} bytes.");

            return StrictUtf8.GetString(payload);
        }

        private static void EnsureStringLength(string value, int maxBytes, string fieldName, string parameterName)
        {
            if (StrictUtf8.GetByteCount(value) > maxBytes)
                throw new ArgumentOutOfRangeException(parameterName,
                    $"{fieldName} must not exceed {maxBytes} bytes.");
        }

        private static bool TryEnsureStringLength(string value, int maxBytes, string fieldName)
        {
            var byteCount = StrictUtf8.GetByteCount(value);
            if (byteCount <= maxBytes)
                return true;

            RitsuLibFramework.Logger.Warn(
                $"[NetMessageTailExtensions] {fieldName} is {byteCount} bytes; maximum is {maxBytes} bytes.");
            return false;
        }

        private static bool HasRemainingBits(PacketReader reader, long bitCount)
        {
            return HasRemainingBits(reader, bitCount, ResolveBitLimit(reader, null));
        }

        private static bool HasRemainingBits(PacketReader reader, long bitCount, long bitLimit)
        {
            return bitCount >= 0 &&
                   reader.BitPosition >= 0 &&
                   bitLimit - reader.BitPosition >= bitCount;
        }

        private static long ResolveBitLimit(PacketReader reader, long? payloadBitLimit)
        {
            var bufferBitLimit = (long)reader.Buffer.Length * ByteBits;
            if (!payloadBitLimit.HasValue)
                return bufferBitLimit;

            return Math.Clamp(payloadBitLimit.Value, 0L, bufferBitLimit);
        }

        private static void RecordOptionalTrailerDegradation(string messageTypeName, string reason)
        {
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.Medium,
                false,
                $"optional_net_tail_degraded|{messageTypeName}",
                "NetMessageTailExtensions",
                $"Optional network trailer degraded ({messageTypeName})",
                reason));
        }

        private sealed record ExtensionRegistration(
            int Version,
            Func<object, RequiredTailWriteResult> WritePayload,
            Action<int, ReadOnlyMemory<byte>> ReadPayload,
            bool IsRequired,
            Func<object, bool>? HasPendingRequiredPayload = null);
    }
}
