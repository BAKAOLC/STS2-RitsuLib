using System.Globalization;
using System.Text;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Content;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Models.Identity;
using STS2RitsuLib.Networking.ManagedActions;
using STS2RitsuLib.Networking.Sidecar;

namespace STS2RitsuLib.Interactions.RightClick
{
    /// <summary>
    ///     <para xml:lang="en">Registers and dispatches synchronized right-click interactions for models.</para>
    ///     <para xml:lang="zh-CN">注册并分发模型的同步右键交互。</para>
    /// </summary>
    public static class ModRightClickRegistry
    {
        private const string ActionModuleId = "ritsulib";
        private const string CombatActionKey = "model_right_click_combat";
        private const string NonCombatActionKey = "model_right_click_noncombat";
        private const int InitialOffset = 0;
        private const byte TriggerExtensionMarker = 0xA7;
        private const int InterfaceBindingPriority = int.MinValue;
        private const string CapabilityBindingSeparator = "\u001F";
        private const string RightClickPreflightSurface = "right-click preflight";
        private const string RightClickExecuteSurface = "right-click execute";

        private static readonly Lock Gate = new();
        private static long _nextHandlerSequence;
        private static long _nextBindingSequence;
        private static int _unsupportedProtocolWarningLogged;

        private static readonly List<RegisteredLocalRightClickHandler> Handlers =
        [
            new(new BuiltInModelRightClickHandler(), 0, true),
        ];

        private static readonly List<RegisteredRightClickBinding> Bindings = [];

        private static readonly ModRightClickBindingId InterfaceBindingId =
            new(ModContentRegistry.GetQualifiedRightClickId(Const.ModId, "model_interface"));

        private static readonly ModRightClickBindingId CapabilityBindingId =
            new(ModContentRegistry.GetQualifiedRightClickId(Const.ModId, "model_capability"));

        private static readonly RitsuLibManagedNetActionDescriptor<ModRightClickSyncPayload> CombatActionDescriptor =
            new(
                ActionModuleId,
                CombatActionKey,
                SerializePayload,
                DeserializePayload,
                ExecuteManaged,
                GameActionType.CombatPlayPhaseOnly);

        private static readonly RitsuLibManagedNetActionDescriptor<ModRightClickSyncPayload> NonCombatActionDescriptor =
            new(
                ActionModuleId,
                NonCombatActionKey,
                SerializePayload,
                DeserializePayload,
                ExecuteManaged,
                GameActionType.NonCombat);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a custom local right-click handler. Higher-priority handlers run first; duplicate
        ///         registrations of an equal handler are ignored.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册自定义本地右键处理器；优先级越高，运行越早。重复注册相等的处理器会被忽略。
        ///     </para>
        /// </summary>
        /// <param name="handler">
        ///     <para xml:lang="en">The local right-click handler to register.</para>
        ///     <para xml:lang="zh-CN">要注册的本地右键处理器。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="handler" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="handler" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static void Register(IModRightClickHandler handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            lock (Gate)
            {
                if (Handlers.Any(existing =>
                        EqualityComparer<IModRightClickHandler>.Default.Equals(existing.Handler, handler)))
                    return;

                Handlers.Add(new(handler, Interlocked.Increment(ref _nextHandlerSequence), false));
                SortHandlers();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a synchronized right-click binding for models of type <typeparamref name="TModel" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TModel" /> 类型的模型注册同步右键绑定。</para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">The model type handled by this binding.</para>
        ///     <para xml:lang="zh-CN">此绑定处理的模型类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">The ID of the mod that owns the binding.</para>
        ///     <para xml:lang="zh-CN">拥有该绑定的模组 ID。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">The binding's mod-local ID stem.</para>
        ///     <para xml:lang="zh-CN">该绑定在模组内部使用的 ID 主体。</para>
        /// </param>
        /// <param name="canHandle">
        ///     <para xml:lang="en">
        ///         The execution-time guard, invoked after each peer resolves the synchronized model. Do not use it for
        ///         local-only UI filtering.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         执行阶段的判断条件，在各端解析出同步模型后调用。请勿将其用于仅限本地的界面筛选。
        ///     </para>
        /// </param>
        /// <param name="execute">
        ///     <para xml:lang="en">The synchronized right-click behavior.</para>
        ///     <para xml:lang="zh-CN">同步执行的右键操作。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">The binding priority; bindings with higher values run first.</para>
        ///     <para xml:lang="zh-CN">绑定优先级；数值越高，运行越早。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A handle whose disposal unregisters the binding.</para>
        ///     <para xml:lang="zh-CN">释放后会注销该绑定的句柄。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="modId" /> or <paramref name="localStem" /> is <see langword="null" /> or
        ///         whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="modId" /> 或 <paramref name="localStem" /> 为 <see langword="null" /> 或空白时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="canHandle" /> or <paramref name="execute" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="canHandle" /> 或 <paramref name="execute" /> 为 <see langword="null" /> 时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when a binding with the same qualified ID derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" /> is already registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当由 <paramref name="modId" /> 与 <paramref name="localStem" /> 构成的限定 ID 已被注册时抛出。
        ///     </para>
        /// </exception>
        public static IDisposable Register<TModel>(
            string modId,
            string localStem,
            Func<ModRightClickContext, bool> canHandle,
            Func<ModRightClickExecutionContext, Task> execute,
            int priority = 0)
            where TModel : AbstractModel
        {
            ArgumentNullException.ThrowIfNull(canHandle);

            return Register<TModel>(
                modId,
                localStem,
                execute,
                priority,
                null,
                context => canHandle(new(context.Player, context.Model, context.Trigger)));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a synchronized right-click binding for models of type <typeparamref name="TModel" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TModel" /> 类型的模型注册同步右键绑定。</para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">The model type handled by this binding.</para>
        ///     <para xml:lang="zh-CN">此绑定处理的模型类型。</para>
        /// </typeparam>
        /// <param name="modId">
        ///     <para xml:lang="en">The ID of the mod that owns the binding.</para>
        ///     <para xml:lang="zh-CN">拥有该绑定的模组 ID。</para>
        /// </param>
        /// <param name="localStem">
        ///     <para xml:lang="en">The binding's mod-local ID stem.</para>
        ///     <para xml:lang="zh-CN">该绑定在模组内部使用的 ID 主体。</para>
        /// </param>
        /// <param name="execute">
        ///     <para xml:lang="en">The synchronized right-click behavior.</para>
        ///     <para xml:lang="zh-CN">同步执行的右键操作。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">The binding priority; bindings with higher values run first.</para>
        ///     <para xml:lang="zh-CN">绑定优先级；数值越高，运行越早。</para>
        /// </param>
        /// <param name="canHandleLocal">
        ///     <para xml:lang="en">
        ///         An optional local-only fast filter. Check only stable local UI facts here; mutable gameplay state should be
        ///         checked by <paramref name="canExecute" /> or <paramref name="execute" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选且仅在本地运行的快速筛选。此处只应检查稳定的本地界面信息；可变的游戏状态应由
        ///         <paramref name="canExecute" /> 或 <paramref name="execute" /> 检查。
        ///     </para>
        /// </param>
        /// <param name="canExecute">
        ///     <para xml:lang="en">
        ///         An optional execution-time guard, invoked after each peer resolves the synchronized model.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的执行阶段判断条件，在各端解析出同步模型后调用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A handle whose disposal unregisters the binding.</para>
        ///     <para xml:lang="zh-CN">释放后会注销该绑定的句柄。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="modId" /> or <paramref name="localStem" /> is <see langword="null" /> or
        ///         whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="modId" /> 或 <paramref name="localStem" /> 为 <see langword="null" /> 或空白时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="execute" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="execute" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when a binding with the same qualified ID derived from <paramref name="modId" /> and
        ///         <paramref name="localStem" /> is already registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当由 <paramref name="modId" /> 与 <paramref name="localStem" /> 构成的限定 ID 已被注册时抛出。
        ///     </para>
        /// </exception>
        public static IDisposable Register<TModel>(
            string modId,
            string localStem,
            Func<ModRightClickExecutionContext, Task> execute,
            int priority = 0,
            Func<ModRightClickContext, bool>? canHandleLocal = null,
            Func<ModRightClickExecutionContext, bool>? canExecute = null)
            where TModel : AbstractModel
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localStem);
            ArgumentNullException.ThrowIfNull(execute);

            var id = new ModRightClickBindingId(ModContentRegistry.GetQualifiedRightClickId(modId, localStem));
            var binding = new RegisteredRightClickBinding(
                id,
                typeof(TModel),
                canHandleLocal,
                canExecute,
                execute,
                priority,
                Interlocked.Increment(ref _nextBindingSequence));

            lock (Gate)
            {
                if (Bindings.Any(existing => existing.Id == id))
                    throw new InvalidOperationException($"Right-click binding is already registered: {id}");

                Bindings.Add(binding);
                SortBindings();
            }

            return binding;
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to dispatch a local right-click request.</para>
        ///     <para xml:lang="zh-CN">尝试分发本地右键请求。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The local right-click request context to dispatch.</para>
        ///     <para xml:lang="zh-CN">要分发的本地右键请求上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a registered handler accepted the request; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当任意已注册处理器接受该请求时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryDispatch(ModRightClickContext context)
        {
            RegisteredLocalRightClickHandler[] handlers;
            lock (Gate)
            {
                handlers = [.. Handlers];
            }

            foreach (var (handler, _, _) in handlers)
                try
                {
                    if (handler.TryHandle(context))
                        return true;
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[RightClick] Local handler failed. " +
                        $"HandlerType='{handler.GetType().FullName}' " +
                        $"ModelId='{context.Model.Id}' ModelType='{context.Model.GetType().FullName}' " +
                        $"Error='{ex.Message}'");
                }

            return false;
        }

        internal static void RegisterBuiltInSyncDescriptors()
        {
            RitsuLibManagedNetActions.Register(CombatActionDescriptor);
            RitsuLibManagedNetActions.Register(NonCombatActionDescriptor);
        }

        private static bool TryRequestSyncedModelAction(
            ModRightClickContext context,
            IReadOnlyList<ModRightClickBindingId> bindingIds)
        {
            if (!TryCreatePayload(context, out var payload))
                return false;
            var runManager = RunManager.Instance;
            var net = runManager?.NetService;
            if (runManager == null || net == null)
                return false;

            var combatState = runManager.ActionQueueSynchronizer.CombatState;
            var descriptor = combatState switch
            {
                ActionSynchronizerCombatState.PlayPhase => CombatActionDescriptor,
                ActionSynchronizerCombatState.NotInCombat => NonCombatActionDescriptor,
                _ => null,
            };
            if (descriptor == null || !CanRequestRightClickAction(net, payload))
                return false;

            payload = payload with { BindingIds = [.. bindingIds] };
            return RitsuLibManagedNetActions.Request(
                runManager,
                descriptor,
                payload,
                context.Player.NetId);
        }

        private static bool CanRequestRightClickAction(INetGameService net, ModRightClickSyncPayload payload)
        {
            if (!RequiresRightClickV2(payload))
                return true;

            var supported = net switch
            {
                { Type: NetGameType.Singleplayer } => true,
                NetClientGameService client => PeerSupportsRightClickV2(client.HostNetId),
                NetHostGameService host => host.ConnectedPeers
                    .Where(static peer => peer.readyForBroadcasting)
                    .All(static peer => PeerSupportsRightClickV2(peer.peerId)),
                _ => false,
            };
            if (!supported && Interlocked.Exchange(ref _unsupportedProtocolWarningLogged, 1) == 0)
                RitsuLibFramework.Logger.Warn(
                    "[RightClick] A connected peer does not support the model-right-click v2 protocol. " +
                    "The request was not sent.");

            return supported;
        }

        private static bool RequiresRightClickV2(ModRightClickSyncPayload payload)
        {
            return payload.Kind == ModRightClickModelKind.Orb ||
                   payload.Trigger.Source == ModRightClickSource.CombatPileCard;
        }

        private static bool PeerSupportsRightClickV2(ulong peerNetId)
        {
            return RitsuLibSidecarSessionManager.TryGetPeerFeatures(peerNetId, out var features) &&
                   (features & RitsuLibSidecarPeerFeatures.ModelRightClickV2) != 0;
        }

        private static bool TryCreatePayload(ModRightClickContext context, out ModRightClickSyncPayload payload)
        {
            payload = default;
            if (!TryGetModelKind(context.Model, context.Player, out var kind))
                return false;
            if (!ModModelIdentityRegistry.TryGetToken(context.Model, out var token))
                return false;

            payload = new(
                context.Player.NetId,
                kind,
                token,
                context.Trigger,
                []);
            return true;
        }

        private static bool TryGetModelKind(
            AbstractModel model,
            Player player,
            out ModRightClickModelKind kind)
        {
            kind = default;
            switch (model)
            {
                case CardModel card when card.Owner == player:
                    kind = ModRightClickModelKind.Card;
                    return true;

                case RelicModel relic when relic.Owner == player:
                    kind = ModRightClickModelKind.Relic;
                    return true;

                case PowerModel power when IsPowerReachableForPlayer(power, player):
                    kind = ModRightClickModelKind.Power;
                    return true;

                case PotionModel potion when potion.Owner == player:
                    kind = ModRightClickModelKind.Potion;
                    return true;

                case OrbModel orb when IsOrbReachableForPlayer(orb, player):
                    kind = ModRightClickModelKind.Orb;
                    return true;

                default:
                    return false;
            }
        }

        private static bool IsPowerReachableForPlayer(PowerModel power, Player player)
        {
            return power.Owner.Player == player ||
                   power.Owner.PetOwner == player ||
                   power.Owner.IsEnemy;
        }

        private static bool IsOrbReachableForPlayer(OrbModel orb, Player player)
        {
            return !orb.HasBeenRemovedFromState &&
                   orb.Owner == player &&
                   player.PlayerCombatState?.OrbQueue.Orbs.Contains(orb) == true;
        }

        private static byte[] SerializePayload(ModRightClickSyncPayload payload)
        {
            var writer = new PacketWriter { WarnOnGrow = false };
            writer.WriteULong(payload.OwnerNetId);
            writer.WriteEnum(payload.Kind);
            writer.WriteFullModelId(payload.Token.ModelId);
            writer.WriteUInt(payload.Token.Identity.Value);

            writer.WriteBool(payload.Trigger.IsController);
            writer.WriteBool(payload.Trigger.Metadata != null);
            if (payload.Trigger.Metadata != null)
                WritePayloadString(writer, payload.Trigger.Metadata, "metadata");

            SerializeBindingIds(writer, payload.BindingIds);
            writer.WriteByte(TriggerExtensionMarker);
            writer.WriteEnum(payload.Trigger.Source);
            writer.WriteBool(payload.Trigger.ExpectedCardPile.HasValue);
            if (payload.Trigger.ExpectedCardPile.HasValue)
                writer.WriteEnum(payload.Trigger.ExpectedCardPile.Value);
            EnsurePayloadWithinLimit(writer);
            writer.ZeroByteRemainder();
            return [.. writer.Buffer.AsSpan(InitialOffset, writer.BytePosition)];
        }

        private static ModRightClickSyncPayload DeserializePayload(ReadOnlySpan<byte> bytes)
        {
            var reader = new PacketReader();
            reader.Reset([.. bytes]);
            var ownerNetId = reader.ReadULong();
            var kind = reader.ReadEnum<ModRightClickModelKind>();
            var modelId = reader.ReadFullModelId();
            var identity = new ModModelIdentity(reader.ReadUInt());

            var isController = reader.ReadBool();
            var metadata = reader.ReadBool() ? ReadPayloadString(reader, "metadata") : null;
            var bindingIds = DeserializeBindingIds(reader);
            if (bindingIds.Count == 0)
                bindingIds = [InterfaceBindingId];
            var trigger = DeserializeTriggerExtension(reader, isController, metadata);
            return new(
                ownerNetId,
                kind,
                new(identity, modelId),
                trigger,
                bindingIds);
        }

        private static ModRightClickTrigger DeserializeTriggerExtension(
            PacketReader reader,
            bool isController,
            string? metadata)
        {
            var remainingBits = reader.Buffer.Length * 8 - reader.BitPosition;
            if (remainingBits < 8 || reader.ReadByte() != TriggerExtensionMarker)
                return new(isController, metadata);

            var source = reader.ReadEnum<ModRightClickSource>();
            if (!Enum.IsDefined(source))
                throw new InvalidOperationException($"Unknown right-click source: {source}");

            PileType? expectedCardPile = null;
            if (reader.ReadBool())
                expectedCardPile = reader.ReadEnum<PileType>();

            return new(isController, metadata, source, expectedCardPile);
        }

        private static async Task ExecuteManaged(
            RitsuLibManagedNetActionContext<ModRightClickSyncPayload> context)
        {
            var payload = context.Message;
            var player = context.Player;
            var action = context.Action;
            if (payload.OwnerNetId != player.NetId)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[RightClick] Action '{action.Id}' has mismatched player and payload owners.");
                return;
            }

            if (!TryResolveModel(player, payload, out var model))
            {
                RitsuLibFramework.Logger.Debug(
                    $"[RightClick] Action '{action.Id}' target is unavailable. " +
                    $"Kind='{payload.Kind}' ModelId='{payload.Token.ModelId}' Identity='{payload.Token.Identity.Value}' " +
                    $"Source='{payload.Trigger.Source}' ExpectedPile='{payload.Trigger.ExpectedCardPile}'");
                return;
            }

            var executionContext = new ModRightClickExecutionContext(
                player,
                model,
                payload.Trigger,
                context.PlayerChoiceContext,
                action);
            var completed = false;
            foreach (var bindingId in payload.BindingIds)
            {
                try
                {
                    if (await TryExecuteBinding(bindingId, model, executionContext))
                        completed = true;
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[RightClick] Binding execution failed. ActionId='{action.Id}' BindingId='{bindingId}' " +
                        $"ModelId='{model.Id}' OwnerType='{model.GetType().FullName}' Error='{ex.Message}'");
                }

                if (!IsModelStillInState(model))
                    break;
            }

            if (completed && IsModelStillInState(model))
                model.InvokeExecutionFinished();
        }

        private static bool IsModelStillInState(AbstractModel model)
        {
            try
            {
                return model switch
                {
                    CardModel card => !card.HasBeenRemovedFromState,
                    RelicModel relic => !relic.HasBeenRemovedFromState && relic.Owner.Relics.Contains(relic),
                    PowerModel power => power.Owner.Powers.Contains(power),
                    PotionModel potion => !potion.HasBeenRemovedFromState && potion.Owner.Potions.Contains(potion),
                    OrbModel orb => IsOrbReachableForPlayer(orb, orb.Owner),
                    _ => true,
                };
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[RightClick] Failed to check model state before ExecutionFinished. " +
                    $"ModelId='{model.Id}' OwnerType='{model.GetType().FullName}' Error='{ex.Message}'");
                return false;
            }
        }

        private static bool TryResolveModel(
            Player player,
            ModRightClickSyncPayload payload,
            out AbstractModel model)
        {
            model = null!;
            if (!ModModelIdentityRegistry.TryResolve(payload.Token, out var resolved))
                return false;

            switch (payload.Kind)
            {
                case ModRightClickModelKind.Card:
                    if (resolved is not CardModel card || card.Owner != player ||
                        !IsCardInExpectedLocation(card, payload.Trigger))
                        return false;

                    model = card;
                    return true;

                case ModRightClickModelKind.Relic:
                    if (resolved is not RelicModel relic || relic.Owner != player)
                        return false;

                    model = relic;
                    return true;

                case ModRightClickModelKind.Power:
                    if (resolved is not PowerModel power || !IsPowerReachableForPlayer(power, player))
                        return false;

                    model = power;
                    return true;

                case ModRightClickModelKind.Potion:
                    if (resolved is not PotionModel potion || potion.Owner != player)
                        return false;

                    model = potion;
                    return true;

                case ModRightClickModelKind.Orb:
                    if (resolved is not OrbModel orb || !IsOrbReachableForPlayer(orb, player))
                        return false;

                    model = orb;
                    return true;

                default:
                    return false;
            }
        }

        private static bool IsCardInExpectedLocation(CardModel card, ModRightClickTrigger trigger)
        {
            var pileType = card.Pile?.Type;
            return trigger.Source switch
            {
                ModRightClickSource.HandCard => pileType == PileType.Hand,
                ModRightClickSource.CombatPileCard =>
                    trigger.ExpectedCardPile is { } expectedPile &&
                    ModRightClickCardPilePolicy.IsSupported(expectedPile) &&
                    pileType == expectedPile,
                ModRightClickSource.Unknown => pileType == PileType.Hand,
                _ => false,
            };
        }

        private static async Task<bool> TryExecuteBinding(
            ModRightClickBindingId bindingId,
            AbstractModel model,
            ModRightClickExecutionContext context)
        {
            if (bindingId == InterfaceBindingId)
            {
                if (model is not IModRightClickableModel rightClickable)
                    return false;
                if (!TryCanExecuteRightClickable(rightClickable, context, out var interfaceCanExecute))
                    return false;
                if (!interfaceCanExecute)
                    return false;

                await rightClickable.OnRightClick(context);
                return true;
            }

            if (bindingId == CapabilityBindingId)
                return await TryExecuteCapabilityRightClick(model, context, null);
            if (TryParseCapabilityBindingId(bindingId, out var selectedCapabilities))
                return await TryExecuteCapabilityRightClick(model, context, selectedCapabilities);

            var binding = TryGetBinding(bindingId);
            if (binding == null || !binding.ModelType.IsInstanceOfType(model))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[RightClick] Binding is unavailable. ActionId='{context.Action?.Id}' " +
                    $"BindingId='{bindingId}' ModelId='{model.Id}'");
                return false;
            }

            if (!TryCanExecute(binding, context, out var canExecute))
                return false;
            if (!canExecute)
                return false;

            await binding.Execute(context);
            return true;
        }

        private static bool TryCanExecuteRightClickable(
            IModRightClickableModel rightClickable,
            ModRightClickExecutionContext context,
            out bool canExecute)
        {
            canExecute = false;
            try
            {
                canExecute = rightClickable.CanExecuteRightClick(context);
                return true;
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[RightClick] Interface execute guard failed. " +
                    $"ModelId='{context.Model.Id}' OwnerType='{context.Model.GetType().FullName}' " +
                    $"SourceType='{rightClickable.GetType().FullName}' Error='{ex.Message}'");
                return false;
            }
        }

        private static bool TryCanExecute(
            RegisteredRightClickBinding binding,
            ModRightClickExecutionContext context,
            out bool canExecute)
        {
            canExecute = true;
            if (binding.CanExecute == null)
                return true;

            try
            {
                canExecute = binding.CanExecute(context);
                return true;
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[RightClick] Binding execute guard failed. BindingId='{binding.Id}' " +
                    $"ModelId='{context.Model.Id}' OwnerType='{context.Model.GetType().FullName}' " +
                    $"Error='{ex.Message}'");
                return false;
            }
        }

        private static async Task<bool> TryExecuteCapabilityRightClick(
            AbstractModel model,
            ModRightClickExecutionContext context,
            IReadOnlyList<SelectedRightClickCapability>? selectedCapabilities)
        {
            var completed = false;
            foreach (var capability in GetRightClickCapabilities(context, selectedCapabilities))
            {
                if (!TryCanExecuteCapability(capability, context, out var canExecute))
                    continue;
                if (!canExecute)
                    continue;

                try
                {
                    await capability.OnRightClick(context);
                }
                catch (Exception ex)
                {
                    ModelCapabilityDiagnostics.WarnFailure(RightClickExecuteSurface, model, capability, ex);
                    continue;
                }

                completed = true;
                if (capability.RightClickRunMode == ModelRightClickCapabilityRunMode.Exclusive)
                    break;
            }

            return completed;
        }

        private static IReadOnlyList<IModelRightClickCapability> GetRightClickCapabilities(
            ModRightClickExecutionContext context,
            IReadOnlyList<SelectedRightClickCapability>? selectedCapabilities)
        {
            var capabilities = GetAllRightClickCapabilities(context.Model);
            if (selectedCapabilities == null)
                return capabilities;

            var selected = new List<IModelRightClickCapability>(selectedCapabilities.Count);
            foreach (var (index, capabilityId) in selectedCapabilities)
            {
                if (index >= 0 && index < capabilities.Count &&
                    string.Equals(GetCapabilityId(capabilities[index]), capabilityId, StringComparison.Ordinal))
                {
                    selected.Add(capabilities[index]);
                    continue;
                }

                var matches = capabilities.Where(capability =>
                        string.Equals(GetCapabilityId(capability), capabilityId, StringComparison.Ordinal)).Take(2)
                    .ToArray();
                if (matches.Length == 1 && !selected.Contains(matches[0]))
                {
                    selected.Add(matches[0]);
                    continue;
                }

                RitsuLibFramework.Logger.Warn(
                    $"[RightClick] Cannot resolve selected capability. ActionId='{context.Action?.Id}' " +
                    $"CapabilityId='{capabilityId}' Index={index} ModelId='{context.Model.Id}'");
                return [];
            }

            return selected;
        }

        private static IReadOnlyList<IModelRightClickCapability> GetAllRightClickCapabilities(AbstractModel model)
        {
            if (ModelCapabilities.TryGet(model, out var collection))
                return SortRightClickCapabilities(collection.All);
            if (!ModelCapabilityDefaults.HasDefaultCapabilitySource(model))
                return [];

            collection = ModelCapabilities.Get(model);

            return SortRightClickCapabilities(collection.All);
        }

        private static bool TryCanHandleCapability(
            IModelRightClickCapability capability,
            ModRightClickContext context)
        {
            try
            {
                return capability.CanHandleRightClickLocal(context);
            }
            catch (Exception ex)
            {
                ModelCapabilityDiagnostics.WarnFailure(RightClickPreflightSurface, context.Model, capability, ex);
                return false;
            }
        }

        private static bool TryCanExecuteCapability(
            IModelRightClickCapability capability,
            ModRightClickExecutionContext context,
            out bool canExecute)
        {
            canExecute = false;
            try
            {
                canExecute = capability.CanExecuteRightClick(context);
                return true;
            }
            catch (Exception ex)
            {
                ModelCapabilityDiagnostics.WarnFailure(RightClickExecuteSurface, context.Model, capability, ex);
                return false;
            }
        }

        private static ModRightClickBindingId CreateCapabilityBindingId(
            IReadOnlyList<SelectedRightClickCapability> selectedCapabilities)
        {
            var parts = new List<string>(2 + selectedCapabilities.Count * 2)
            {
                CapabilityBindingId.Id,
                selectedCapabilities.Count.ToString(CultureInfo.InvariantCulture),
            };
            foreach (var selectedCapability in selectedCapabilities)
            {
                parts.Add(selectedCapability.Index.ToString(CultureInfo.InvariantCulture));
                parts.Add(selectedCapability.CapabilityId);
            }

            return new(string.Join(CapabilityBindingSeparator, parts));
        }

        private static string GetCapabilityId(IModelRightClickCapability capability)
        {
            return ((IModelCapability)capability).CapabilityId;
        }

        private static bool TryParseCapabilityBindingId(
            ModRightClickBindingId bindingId,
            out IReadOnlyList<SelectedRightClickCapability> selectedCapabilities)
        {
            selectedCapabilities = [];
            var prefix = CapabilityBindingId.Id + CapabilityBindingSeparator;
            if (!bindingId.Id.StartsWith(prefix, StringComparison.Ordinal))
                return false;

            var parts = bindingId.Id.Split(CapabilityBindingSeparator);
            if (parts.Length < 4 ||
                !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var count) ||
                count <= 0 ||
                parts.Length != 2 + count * 2)
                return false;

            var capabilities = new List<SelectedRightClickCapability>(count);
            for (var i = 0; i < count; i++)
            {
                var indexPart = parts[2 + i * 2];
                var capabilityId = parts[3 + i * 2];
                if (!int.TryParse(indexPart, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ||
                    string.IsNullOrWhiteSpace(capabilityId))
                    return false;

                capabilities.Add(new(index, capabilityId));
            }

            selectedCapabilities = capabilities;
            return true;
        }

        private static IReadOnlyList<IModelRightClickCapability> SortRightClickCapabilities(
            IReadOnlyList<IModelCapability> capabilities)
        {
            return
            [
                .. capabilities
                    .Select((capability, index) => new OrderedRightClickCapability(capability, index))
                    .Where(static entry => entry.Capability is IModelRightClickCapability)
                    .OrderByDescending(static entry =>
                        ((IModelRightClickCapability)entry.Capability).RightClickPriority)
                    .ThenBy(static entry => entry.Index)
                    .Select(static entry => (IModelRightClickCapability)entry.Capability),
            ];
        }

        private static RegisteredRightClickBinding? TryGetBinding(ModRightClickBindingId bindingId)
        {
            lock (Gate)
            {
                return Bindings.FirstOrDefault(binding => binding.Id == bindingId);
            }
        }

        private static RegisteredRightClickBinding[] GetBindingsSnapshot()
        {
            lock (Gate)
            {
                return [.. Bindings];
            }
        }

        private static void SortBindings()
        {
            Bindings.Sort((a, b) =>
            {
                var priority = b.Priority.CompareTo(a.Priority);
                return priority != 0 ? priority : a.Sequence.CompareTo(b.Sequence);
            });
        }

        private static void SortHandlers()
        {
            Handlers.Sort(static (a, b) =>
            {
                var priority = b.Handler.Priority.CompareTo(a.Handler.Priority);
                if (priority != 0)
                    return priority;
                if (a.IsBuiltIn != b.IsBuiltIn)
                    return a.IsBuiltIn ? 1 : -1;

                return a.Sequence.CompareTo(b.Sequence);
            });
        }

        private static void SerializeBindingIds(
            PacketWriter writer,
            IReadOnlyList<ModRightClickBindingId> bindingIds)
        {
            writer.WriteInt(bindingIds.Count);
            foreach (var bindingId in bindingIds)
                WritePayloadString(writer, bindingId.Id, "binding id");
        }

        private static IReadOnlyList<ModRightClickBindingId> DeserializeBindingIds(PacketReader reader)
        {
            var remainingBits = reader.Buffer.Length * 8 - reader.BitPosition;
            if (remainingBits < 32)
                return [];

            var count = reader.ReadInt();
            if (count <= 0)
                return [];
            var remainingStringBits = reader.Buffer.Length * 8 - reader.BitPosition;
            if (count > remainingStringBits / 32)
                throw new InvalidOperationException(
                    $"Right-click binding count {count} exceeds the payload's minimum encoded capacity.");

            var ids = new List<ModRightClickBindingId>(count);
            var uniqueIds = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < count; i++)
            {
                var id = ReadPayloadString(reader, "binding id").Trim();
                if (id.Length == 0)
                    throw new InvalidOperationException("Right-click binding id cannot be empty.");
                if (!uniqueIds.Add(id))
                    throw new InvalidOperationException($"Duplicate right-click binding id: {id}");

                ids.Add(new(id));
            }

            return ids;
        }

        private static void WritePayloadString(PacketWriter writer, string value, string fieldName)
        {
            var byteCount = Encoding.UTF8.GetByteCount(value);
            if (byteCount > RitsuLibManagedNetActions.MaxPayloadBytes)
                throw new InvalidOperationException(
                    $"Right-click {fieldName} is {byteCount} bytes; maximum payload is " +
                    $"{RitsuLibManagedNetActions.MaxPayloadBytes} bytes.");

            writer.WriteString(value);
            EnsurePayloadWithinLimit(writer);
        }

        private static string ReadPayloadString(PacketReader reader, string fieldName)
        {
            if (!HasRemainingBits(reader, 32))
                throw new InvalidOperationException($"Missing right-click {fieldName} length.");

            var byteCount = reader.ReadInt();
            if (byteCount < 0 ||
                byteCount > RitsuLibManagedNetActions.MaxPayloadBytes ||
                !HasRemainingBits(reader, (long)byteCount * 8))
                throw new InvalidOperationException($"Invalid right-click {fieldName} length: {byteCount}.");

            if (byteCount == 0)
                return string.Empty;

            var bytes = new byte[byteCount];
            reader.ReadBytes(bytes, byteCount);
            return Encoding.UTF8.GetString(bytes);
        }

        private static void EnsurePayloadWithinLimit(PacketWriter writer)
        {
            if (writer.BytePosition > RitsuLibManagedNetActions.MaxPayloadBytes)
                throw new InvalidOperationException(
                    $"Right-click payload exceeds {RitsuLibManagedNetActions.MaxPayloadBytes} bytes.");
        }

        private static bool HasRemainingBits(PacketReader reader, long bitCount)
        {
            return bitCount >= 0 &&
                   reader.BitPosition >= 0 &&
                   (long)reader.Buffer.Length * 8 - reader.BitPosition >= bitCount;
        }

        private sealed class BuiltInModelRightClickHandler : IModRightClickHandler
        {
            public int Priority => int.MinValue;

            public bool TryHandle(ModRightClickContext context)
            {
                var bindingIds = CollectBindingIds(context);
                return bindingIds.Count > 0 && TryRequestSyncedModelAction(context, bindingIds);
            }

            private static List<ModRightClickBindingId> CollectBindingIds(ModRightClickContext context)
            {
                var bindings = GetBindingsSnapshot();
                var candidates = (from binding in bindings
                    where binding.ModelType.IsInstanceOfType(context.Model)
                    where TryCanHandleLocal(binding, context)
                    select new LocalRightClickCandidate(binding.Id, binding.Priority, binding.Sequence)).ToList();

                if (context.Model is IModRightClickableModel rightClickable &&
                    TryCanHandleRightClickable(rightClickable, context))
                    candidates.Add(new(InterfaceBindingId, InterfaceBindingPriority, long.MaxValue));

                AddCapabilityBindings(context, candidates);

                return
                [
                    .. candidates
                        .OrderByDescending(static candidate => candidate.Priority)
                        .ThenBy(static candidate => candidate.Sequence)
                        .Select(static candidate => candidate.Id),
                ];
            }

            private static void AddCapabilityBindings(
                ModRightClickContext context,
                List<LocalRightClickCandidate> candidates)
            {
                var capabilities = GetAllRightClickCapabilities(context.Model);
                var selectedCapabilities = new List<SelectedRightClickCapability>();
                var priority = int.MinValue;
                for (var index = 0; index < capabilities.Count; index++)
                {
                    var capability = capabilities[index];
                    if (!TryCanHandleCapability(capability, context))
                        continue;

                    selectedCapabilities.Add(new(index, GetCapabilityId(capability)));
                    priority = Math.Max(priority, capability.RightClickPriority);
                }

                if (selectedCapabilities.Count == 0)
                    return;

                candidates.Add(new(CreateCapabilityBindingId(selectedCapabilities), priority, long.MinValue));
            }

            private static bool TryCanHandleRightClickable(
                IModRightClickableModel rightClickable,
                ModRightClickContext context)
            {
                try
                {
                    return rightClickable.CanHandleRightClickLocal(context);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[RightClick] Interface preflight failed. " +
                        $"ModelId='{context.Model.Id}' OwnerType='{context.Model.GetType().FullName}' " +
                        $"SourceType='{rightClickable.GetType().FullName}' Error='{ex.Message}'");
                    return false;
                }
            }

            private static bool TryCanHandleLocal(RegisteredRightClickBinding binding, ModRightClickContext context)
            {
                if (binding.CanHandleLocal == null)
                    return true;

                try
                {
                    return binding.CanHandleLocal(context);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[RightClick] Binding preflight failed. BindingId='{binding.Id}' " +
                        $"ModelId='{context.Model.Id}' OwnerType='{context.Model.GetType().FullName}' " +
                        $"Error='{ex.Message}'");
                    return false;
                }
            }
        }

        private readonly record struct RegisteredLocalRightClickHandler(
            IModRightClickHandler Handler,
            long Sequence,
            bool IsBuiltIn);

        private readonly record struct LocalRightClickCandidate(ModRightClickBindingId Id, int Priority, long Sequence);

        private sealed class RegisteredRightClickBinding(
            ModRightClickBindingId id,
            Type modelType,
            Func<ModRightClickContext, bool>? canHandleLocal,
            Func<ModRightClickExecutionContext, bool>? canExecute,
            Func<ModRightClickExecutionContext, Task> execute,
            int priority,
            long sequence) : IDisposable
        {
            private bool _disposed;

            public ModRightClickBindingId Id { get; } = id;
            public Type ModelType { get; } = modelType;
            public Func<ModRightClickContext, bool>? CanHandleLocal { get; } = canHandleLocal;
            public Func<ModRightClickExecutionContext, bool>? CanExecute { get; } = canExecute;
            public Func<ModRightClickExecutionContext, Task> Execute { get; } = execute;
            public int Priority { get; } = priority;
            public long Sequence { get; } = sequence;

            public void Dispose()
            {
                if (_disposed)
                    return;

                _disposed = true;
                lock (Gate)
                {
                    Bindings.Remove(this);
                }
            }
        }

        private readonly record struct OrderedRightClickCapability(IModelCapability Capability, int Index);

        private readonly record struct SelectedRightClickCapability(int Index, string CapabilityId);

        private readonly record struct ModRightClickSyncPayload(
            ulong OwnerNetId,
            ModRightClickModelKind Kind,
            ModModelIdentityToken Token,
            ModRightClickTrigger Trigger,
            IReadOnlyList<ModRightClickBindingId> BindingIds);
    }
}
