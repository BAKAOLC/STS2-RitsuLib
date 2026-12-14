namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Subscribes a typed callback that runs at most once for the returned subscription, automatically
        ///         unsubscribing as soon as a matching event is delivered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         订阅一个强类型回调；对于返回的订阅，该回调最多执行一次，并在匹配事件送达时自动取消订阅。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEvent">
        ///     <para xml:lang="en">Concrete lifecycle event type; must be a struct or sealed class.</para>
        ///     <para xml:lang="zh-CN">具体的生命周期事件类型；必须为结构体或密封类。</para>
        /// </typeparam>
        /// <param name="handler">
        ///     <para xml:lang="en">
        ///         Callback invoked at most once when a matching event is delivered, including synchronous replay.
        ///     </para>
        ///     <para xml:lang="zh-CN">在匹配事件送达时最多调用一次的回调，包含同步回放。</para>
        /// </param>
        /// <param name="replayCurrentState">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, immediately invokes <paramref name="handler" /> once if a replayable last
        ///         event already exists and returns an already-completed subscription.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，若已存在可回放的最近事件，则立即调用一次 <paramref name="handler" /> 并返回已完成的订阅。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A subscription handle whose disposal unsubscribes <paramref name="handler" /> if it has not yet been
        ///         invoked.
        ///     </para>
        ///     <para xml:lang="zh-CN">订阅句柄；若 <paramref name="handler" /> 尚未触发，释放该句柄将取消订阅。</para>
        /// </returns>
        /// <exception cref="NotSupportedException">
        ///     <para xml:lang="en">
        ///         Thrown when <typeparamref name="TEvent" /> is ineligible for typed dispatch, using the same rule as
        ///         <see cref="SubscribeLifecycle{TEvent}(Action{TEvent}, bool)" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <typeparamref name="TEvent" /> 不符合强类型派发条件时抛出；判定规则与
        ///         <see cref="SubscribeLifecycle{TEvent}(Action{TEvent}, bool)" /> 相同。
        ///     </para>
        /// </exception>
        public static IDisposable SubscribeLifecycleOnce<TEvent>(
            Action<TEvent> handler,
            bool replayCurrentState = true
        )
            where TEvent : IFrameworkLifecycleEvent
        {
            ArgumentNullException.ThrowIfNull(handler);

            if (!LifecycleEventTypeCache<TEvent>.SupportsTypedDispatch)
                throw new NotSupportedException(
                    "SubscribeLifecycleOnce requires a sealed or struct lifecycle event type (typed dispatch). " +
                    $"Unsupported type: {typeof(TEvent).FullName}."
                );

            var topic = GetLifecycleTopic<TEvent>();
            FrameworkLifecycleSubscription? subscription = null;
            IFrameworkLifecycleEvent? replayEvent = null;
            var invoked = 0;

            lock (SyncRoot)
            {
                if (replayCurrentState &&
                    ReplayableLifecycleEvents.TryGetValue(LifecycleEventTypeCache<TEvent>.EventType,
                        out var replayEntry))
                    replayEvent = replayEntry.Event;

                if (replayEvent is not TEvent)
                {
                    subscription = new(() =>
                    {
                        Interlocked.Exchange(ref invoked, 1);
                        lock (SyncRoot)
                        {
                            topic.Remove(Wrapped);
                        }
                    });

                    topic.Add(Wrapped);
                }
            }

            if (replayEvent is TEvent typedReplayEvent)
            {
                SafeNotify(handler, typedReplayEvent, LifecycleEventTypeCache<TEvent>.EventName);
                return NoOpLifecycleSubscription.Instance;
            }

            return subscription!;

            void Wrapped(TEvent evt)
            {
                if (Interlocked.Exchange(ref invoked, 1) != 0)
                    return;

                // The subscription is assigned before Wrapped can be published or invoked.
                // ReSharper disable once AccessToModifiedClosure
                subscription?.Dispose();
                handler(evt);
            }
        }
    }
}
