using System.Buffers.Binary;
using System.Collections;
using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Lifecycle.Patches;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Performance
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Represents a dynamically sized, ceiling-free bitmask covering virtual hook slots declared on
    ///         <see cref="AbstractModel" />. Single-hook masks require zero heap allocations and check intersection in
    ///         <c>O(1)</c> time.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         表示覆盖 <see cref="AbstractModel" /> 上所声明虚钩子槽位的动态尺寸无上限位掩码。单钩子掩码无需堆分配，并可在
    ///         <c>O(1)</c> 时间内完成交集判定。
    ///     </para>
    /// </summary>
    internal readonly struct HookBitMask : IEquatable<HookBitMask>
    {
        // 0 = empty, >0 = single slot (value - 1), -1 = multi-slot stored in _words.
        private readonly int _encodedSingleSlot;
        private readonly ulong[]? _words;

        private HookBitMask(int encodedSingleSlot, ulong[]? words)
        {
            _encodedSingleSlot = encodedSingleSlot;
            _words = words;
        }

        internal bool IsZero => _encodedSingleSlot == 0;

        internal bool TryGetSingleSlot(out int slot)
        {
            if (_encodedSingleSlot > 0)
            {
                slot = _encodedSingleSlot - 1;
                return true;
            }

            slot = -1;
            return false;
        }

        internal SlotEnumerator EnumerateSlots()
        {
            return new(_encodedSingleSlot, _words);
        }

        internal ref struct SlotEnumerator
        {
            private readonly ulong[]? _words;
            private int _singleSlot;
            private int _wordIndex;
            private ulong _currentWord;
            private int _current;

            internal SlotEnumerator(int encodedSingleSlot, ulong[]? words)
            {
                _words = words;
                _singleSlot = encodedSingleSlot > 0 ? encodedSingleSlot - 1 : -1;
                _wordIndex = 0;
                _currentWord = words is { Length: > 0 } ? words[0] : 0UL;
                _current = -1;
            }

            public readonly int Current => _current;

            public readonly SlotEnumerator GetEnumerator()
            {
                return this;
            }

            public bool MoveNext()
            {
                if (_singleSlot >= 0)
                {
                    _current = _singleSlot;
                    _singleSlot = -1;
                    return true;
                }

                if (_words == null)
                    return false;

                while (true)
                {
                    if (_currentWord != 0UL)
                    {
                        var bit = BitOperations.TrailingZeroCount(_currentWord);
                        _currentWord &= _currentWord - 1UL;
                        _current = (_wordIndex << 6) + bit;
                        return true;
                    }

                    _wordIndex++;
                    if (_wordIndex >= _words.Length)
                        return false;

                    _currentWord = _words[_wordIndex];
                }
            }
        }

        internal static HookBitMask FromSlot(int slot)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(slot);
            return new(slot + 1, null);
        }

        internal bool ContainsSlot(int slot)
        {
            if (slot < 0 || _encodedSingleSlot == 0)
                return false;

            if (_encodedSingleSlot > 0)
                return _encodedSingleSlot - 1 == slot;

            var wordIndex = slot >> 6;
            return _words != null &&
                   (uint)wordIndex < (uint)_words.Length &&
                   (_words[wordIndex] & (1UL << (slot & 63))) != 0UL;
        }

        internal HookBitMask Union(HookBitMask other)
        {
            if (IsZero)
                return other;

            if (other.IsZero || (_encodedSingleSlot > 0 && other._encodedSingleSlot == _encodedSingleSlot) ||
                (other._encodedSingleSlot > 0 && ContainsSlot(other._encodedSingleSlot - 1)))
                return this;

            if (_encodedSingleSlot > 0 && other.ContainsSlot(_encodedSingleSlot - 1))
                return other;

            var length = Math.Max(RequiredWordCount(), other.RequiredWordCount());
            var words = new ulong[length];
            OrInto(words);
            other.OrInto(words);
            return new(-1, words);
        }

        internal bool Intersects(HookBitMask other)
        {
            if (IsZero || other.IsZero)
                return false;

            if (_encodedSingleSlot > 0)
                return other.ContainsSlot(_encodedSingleSlot - 1);

            if (other._encodedSingleSlot > 0)
                return ContainsSlot(other._encodedSingleSlot - 1);

            if (_words == null || other._words == null)
                return false;

            var length = Math.Min(_words.Length, other._words.Length);
            for (var i = 0; i < length; i++)
                if ((_words[i] & other._words[i]) != 0UL)
                    return true;

            return false;
        }

        internal void OrInto(ulong[] target)
        {
            if (_encodedSingleSlot > 0)
            {
                var slot = _encodedSingleSlot - 1;
                target[slot >> 6] |= 1UL << (slot & 63);
                return;
            }

            if (_words == null)
                return;

            var length = Math.Min(_words.Length, target.Length);
            for (var i = 0; i < length; i++)
                target[i] |= _words[i];
        }

        internal bool IntersectsWords(ulong[] words)
        {
            if (IsZero)
                return false;

            if (_encodedSingleSlot > 0)
            {
                var slot = _encodedSingleSlot - 1;
                var wordIndex = slot >> 6;
                return (uint)wordIndex < (uint)words.Length &&
                       (words[wordIndex] & (1UL << (slot & 63))) != 0UL;
            }

            if (_words == null)
                return false;

            var length = Math.Min(_words.Length, words.Length);
            for (var i = 0; i < length; i++)
                if ((_words[i] & words[i]) != 0UL)
                    return true;

            return false;
        }

        internal bool IntersectsWordsVolatile(ulong[] words)
        {
            if (IsZero)
                return false;

            if (_encodedSingleSlot > 0)
            {
                var slot = _encodedSingleSlot - 1;
                var wordIndex = slot >> 6;
                return (uint)wordIndex < (uint)words.Length &&
                       (Volatile.Read(ref words[wordIndex]) & (1UL << (slot & 63))) != 0UL;
            }

            if (_words == null)
                return false;

            var length = Math.Min(_words.Length, words.Length);
            for (var i = 0; i < length; i++)
                if ((_words[i] & Volatile.Read(ref words[i])) != 0UL)
                    return true;

            return false;
        }

        private int RequiredWordCount()
        {
            if (_encodedSingleSlot > 0)
                return ((_encodedSingleSlot - 1) >> 6) + 1;

            return _words?.Length ?? 0;
        }

        public bool Equals(HookBitMask other)
        {
            if (_encodedSingleSlot != other._encodedSingleSlot)
                return false;

            if (_encodedSingleSlot >= 0)
                return true;

            if (ReferenceEquals(_words, other._words))
                return true;

            if (_words == null || other._words == null || _words.Length != other._words.Length)
                return false;

            for (var i = 0; i < _words.Length; i++)
                if (_words[i] != other._words[i])
                    return false;

            return true;
        }

        public override bool Equals(object? obj)
        {
            return obj is HookBitMask other && Equals(other);
        }

        public override int GetHashCode()
        {
            if (_encodedSingleSlot >= 0 || _words == null)
                return _encodedSingleSlot;

            var hash = new HashCode();
            foreach (var word in _words)
                hash.Add(word);
            return hash.ToHashCode();
        }
    }

    internal sealed class ModelTypeHookInfo(HookBitMask overriddenHooks, bool isCapabilitySource)
    {
        internal HookBitMask OverriddenHooks { get; } = overriddenHooks;
        internal bool HasAnyVanillaHookOverride { get; } = !overriddenHooks.IsZero;
        internal bool IsCapabilitySource { get; } = isCapabilitySource;
    }

    internal readonly struct HookQueryFilter(
        HookBitMask hookMask,
        Type? interfaceType,
        bool requiresExecutionFinishedCheck)
    {
        internal bool IsActive { get; } = true;
        internal HookBitMask HookMask { get; } = hookMask;
        internal Type? InterfaceType { get; } = interfaceType;
        internal bool RequiresExecutionFinishedCheck { get; } = requiresExecutionFinishedCheck;
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides query-specific listener classification, detour invalidation, and scoped card-pile filtering
    ///         for <see cref="MegaCrit.Sts2.Core.Hooks.Hook" /> and <see cref="ModelHookListenerDispatcher" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see cref="MegaCrit.Sts2.Core.Hooks.Hook" /> 和 <see cref="ModelHookListenerDispatcher" />
    ///         提供按查询区分的监听者分类、重路由失效检测与作用域牌堆筛选。
    ///     </para>
    /// </summary>
    internal static class ModelHookIndex
    {
        internal enum RecalculateValuesState : byte
        {
            Inactive = 0,
            SafeActive = 1,
            UnsafeActive = 2,
        }

        private static readonly HashSet<string> ExcludedNonHookNames = new(StringComparer.Ordinal)
        {
            nameof(Equals),
            nameof(GetHashCode),
            nameof(ToString),
            nameof(AbstractModel.CompareTo),
            "DeepCloneFields",
            "AfterCloned",
            "get_ShouldReceiveCombatHooks",
            "get_ShouldReceiveRunHooks",
            "get_Id",
            "get_CanonicalInstance",
            "get_IsMutable",
            "get_IsCanonical",
            "Finalize",
        };

        private static readonly Dictionary<MethodInfo, int> HookSlots;
        private static readonly MethodInfo[] SlotMethods;
        private static readonly Type[][] SlotParameterTypes;
        private static readonly ConcurrentDictionary<Type, ModelTypeHookInfo> TypeCache = [];
        private static readonly ConcurrentDictionary<(Type ModelType, Type InterfaceType), bool> InterfaceCache = [];

        private static readonly Assembly Sts2CoreAssembly = typeof(AbstractModel).Assembly;
        private static readonly Assembly RitsuLibAssembly = typeof(ModelHookIndex).Assembly;
        private static readonly Assembly CapabilityContractAssembly = typeof(IModelCapability).Assembly;
        private static readonly Assembly HarmonyAssembly = typeof(Harmony).Assembly;

        private static readonly string CapabilityContractAssemblyName =
            CapabilityContractAssembly.GetName().Name ?? "STS2-RitsuLib.Runtime";

        private const string RitsuLibFacadeAssemblyName = "STS2-RitsuLib";

        private static readonly MethodInfo? EnchantmentRecalculateValuesMethod =
            AccessTools.Method(typeof(EnchantmentModel), nameof(EnchantmentModel.RecalculateValues), Type.EmptyTypes);

        private static readonly MethodInfo? InvokeExecutionFinishedMethod =
            AccessTools.Method(typeof(AbstractModel), nameof(AbstractModel.InvokeExecutionFinished), Type.EmptyTypes);

        private static readonly AccessTools.FieldRef<AbstractModel, Action<AbstractModel>?> ExecutionFinishedFieldRef =
            AccessTools.FieldRefAccess<AbstractModel, Action<AbstractModel>?>("ExecutionFinished");

        private static readonly bool BaseEnchantmentRecalculateValuesIsEmpty =
            IsEmptyVoidMethod(EnchantmentRecalculateValuesMethod);

        private static readonly ConcurrentDictionary<Type, RecalculateValuesState> RecalculateValuesStateCache = [];
        private static readonly HashSet<MethodInfo> DetouredRecalculateValuesMethods = [];

        private static readonly ConditionalWeakTable<AbstractModel, ExecutionFinishedSubscriptionEntry>
            ExecutionFinishedSubscriptions = [];

        private static readonly Lock DetourGate = new();
        private const int StaticAssemblyIndexPruneInterval = 64;

        private static readonly object? HarmonyPatchLock =
            typeof(PatchProcessor).GetField("locker", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);

        private static readonly ulong[] BlockedHookWords;
        private static readonly HashSet<Type> ConcreteCapabilityTypes = [];
        private static readonly HashSet<Assembly> PartialLoadAssemblies = [];

        private static readonly Dictionary<string, List<WeakReference<Assembly>>> LoadedStaticAssembliesByName =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly ConditionalWeakTable<Assembly, object> IgnoredStaticAssemblies = new();
        private static readonly object IgnoredStaticAssemblyMarker = new();
        private static WeakReference<Assembly>[] _dynamicAssemblies = [];
        private static Dictionary<Type, bool> _dynamicCapabilityInterfaceCache = [];
        private static int _staticAssemblyIndexAdditionsSincePrune;
        private static int _hasForeignHarmony;
        private static int _detourObserverBroken;
        private static int _staticPartialLoadCount;
        private static int _dynamicPartialLoadCount;
        private static int _hasFatalCapabilityScanFailure;
        private static int _hasStaticOrFatalCapabilityFailure;
        private static int _enchantmentRecalculateBaseDetoured;
        private static int _invokeExecutionFinishedDetoured;
        private static int _globalEpoch = 1;
        private static int _patchInfoVersion = 1;
        private static int _patchInfoObserverActive;
        private static int _activeExecutionFinishedCount;

        private static readonly Lock QueryGate = new();
        private static HookQueryFilter[] _registeredQueries = [];

        static ModelHookIndex()
        {
            HookSlots = BuildHookSlots(out var slotMethods);
            SlotMethods = slotMethods;
            SlotParameterTypes = BuildSlotParameterTypes(slotMethods);
            MaskWordCount = Math.Max(1, (slotMethods.Length + 63) >> 6);
            BlockedHookWords = new ulong[MaskWordCount];

            var harmonyAssembly = typeof(Harmony).Assembly;
            AppDomain.CurrentDomain.AssemblyLoad +=
                (_, args) => ObserveLoadedAssembly(args.LoadedAssembly, harmonyAssembly);
            var initialAssemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var assembly in initialAssemblies)
                if (!assembly.IsDynamic)
                    IndexLoadedStaticAssembly(assembly);

            foreach (var assembly in initialAssemblies)
                ObserveLoadedAssembly(assembly, harmonyAssembly);

            SeedExistingDetours(harmonyAssembly);
        }

        internal static int MaskWordCount { get; }

        internal static int GlobalEpoch => Volatile.Read(ref _globalEpoch);

        internal static int PatchInfoVersion => Volatile.Read(ref _patchInfoVersion);

        internal static bool CanTrustPatchInfoObserver =>
            HarmonyPatchLock != null &&
            Volatile.Read(ref _hasForeignHarmony) == 0 &&
            Volatile.Read(ref _detourObserverBroken) == 0 &&
            Volatile.Read(ref _patchInfoObserverActive) != 0 &&
            EmptyModelHookDispatchPatch.IsDetourObserverActive;

        internal static bool IsCurrentThreadHoldingHarmonyPatchLock()
        {
            return HarmonyPatchLock == null || Monitor.IsEntered(HarmonyPatchLock);
        }

        internal static bool HasActiveExecutionFinishedSubscribers =>
            Volatile.Read(ref _activeExecutionFinishedCount) > 0;

        internal static bool CanUseFastRecalculateCardValues =>
            BaseEnchantmentRecalculateValuesIsEmpty &&
            Volatile.Read(ref _hasForeignHarmony) == 0 &&
            Volatile.Read(ref _detourObserverBroken) == 0 &&
            Volatile.Read(ref _enchantmentRecalculateBaseDetoured) == 0;

        [field: ThreadStatic] internal static HookQueryFilter CurrentQuery { get; private set; }

        internal static HookQueryFilter SuspendCurrentQuery()
        {
            var previous = CurrentQuery;
            if (previous.IsActive)
                CurrentQuery = default;
            return previous;
        }

        internal static void RestoreCurrentQuery(HookQueryFilter previous)
        {
            if (previous.IsActive)
                CurrentQuery = previous;
        }

        internal readonly ref struct QueryScope : IDisposable
        {
            private readonly HookQueryFilter _previous;

            internal QueryScope(HookQueryFilter query)
            {
                _previous = CurrentQuery;
                CurrentQuery = query;
            }

            public void Dispose()
            {
                CurrentQuery = _previous;
            }
        }

        internal static bool TryGetHookSlot(MethodInfo method, out int slot)
        {
            return HookSlots.TryGetValue(method, out slot);
        }

        internal static int RegisterQuery(HookBitMask mask, bool requiresExecutionFinishedCheck)
        {
            lock (QueryGate)
            {
                var id = _registeredQueries.Length;
                var next = new HookQueryFilter[id + 1];
                Array.Copy(_registeredQueries, next, id);
                next[id] = new(mask, null, requiresExecutionFinishedCheck);
                Volatile.Write(ref _registeredQueries, next);
                return id;
            }
        }

        internal static IEnumerable<AbstractModel> ScopeByQueryId(IEnumerable<AbstractModel> source, int queryId)
        {
            var queries = Volatile.Read(ref _registeredQueries);
            if ((uint)queryId >= (uint)queries.Length)
                return source;

            return new ScopedHookEnumerable(source, queries[queryId]);
        }

        internal static IEnumerable<AbstractModel> ScopeForInterface<TListener>(IEnumerable<AbstractModel> source)
            where TListener : class
        {
            return new ScopedHookEnumerable(source, new(default, typeof(TListener), false));
        }

        internal static bool CanFilterQuery(HookQueryFilter query)
        {
            if (!query.IsActive)
                return false;

            if (Volatile.Read(ref _hasForeignHarmony) != 0 ||
                Volatile.Read(ref _detourObserverBroken) != 0 ||
                Volatile.Read(ref _hasStaticOrFatalCapabilityFailure) != 0 ||
                ModelCapabilityDefaults.HasAnyModifiers)
                return false;

            if (query.RequiresExecutionFinishedCheck &&
                (HasActiveExecutionFinishedSubscribers || Volatile.Read(ref _invokeExecutionFinishedDetoured) != 0))
                return false;

            var hasInterfaceQuery = query.InterfaceType != null;
            if (!hasInterfaceQuery && query.HookMask.IntersectsWordsVolatile(BlockedHookWords))
                return false;

            if (Volatile.Read(ref _dynamicAssemblies).Length != 0)
            {
                RefreshDynamicAssemblies();

                if (Volatile.Read(ref _hasStaticOrFatalCapabilityFailure) != 0 ||
                    Volatile.Read(ref _dynamicPartialLoadCount) != 0)
                    return false;

                if (!hasInterfaceQuery &&
                    query.HookMask.IntersectsWordsVolatile(BlockedHookWords))
                    return false;
            }
            else if (Volatile.Read(ref _dynamicPartialLoadCount) != 0)
            {
                return false;
            }

            return !hasInterfaceQuery || !HasConcreteCapabilityImplementing(query.InterfaceType!);
        }

        internal static IReadOnlyList<CardModel> GetCardsForHookIteration(CardPile pile)
        {
            var query = CurrentQuery;
            return CanFilterQuery(query) ? CardContainerIndex.GetFilteredCardsForHookQuery(pile, query) : pile.Cards;
        }

        internal static ModelTypeHookInfo GetTypeInfo(Type modelType)
        {
            return TypeCache.GetOrAdd(modelType, ClassifyType);
        }

        internal static bool ImplementsInterface(Type modelType, Type interfaceType)
        {
            return InterfaceCache.GetOrAdd((modelType, interfaceType),
                static key => key.InterfaceType.IsAssignableFrom(key.ModelType));
        }

        internal static RecalculateValuesState GetEnchantmentRecalculateValuesState(EnchantmentModel? enchantment)
        {
            if (enchantment == null)
                return RecalculateValuesState.Inactive;

            if (!CanUseFastRecalculateCardValues)
                return RecalculateValuesState.UnsafeActive;

            return RecalculateValuesStateCache.GetOrAdd(enchantment.GetType(), ComputeRecalculateValuesState);
        }

        private static RecalculateValuesState ComputeRecalculateValuesState(Type enchantmentType)
        {
            if (EnchantmentRecalculateValuesMethod == null)
                return RecalculateValuesState.UnsafeActive;

            for (var current = enchantmentType;
                 current != null && typeof(EnchantmentModel).IsAssignableFrom(current);
                 current = current.BaseType)
            {
                var method = current.GetMethod(
                    nameof(EnchantmentModel.RecalculateValues),
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
                    null,
                    Type.EmptyTypes,
                    null);
                if (method == null || !method.IsVirtual ||
                    method.GetBaseDefinition() != EnchantmentRecalculateValuesMethod)
                    continue;

                if (current != typeof(EnchantmentModel))
                    lock (DetourGate)
                    {
                        return current.Assembly == Sts2CoreAssembly &&
                               !DetouredRecalculateValuesMethods.Contains(method)
                            ? RecalculateValuesState.SafeActive
                            : RecalculateValuesState.UnsafeActive;
                    }

                lock (DetourGate)
                {
                    return DetouredRecalculateValuesMethods.Contains(method)
                        ? RecalculateValuesState.UnsafeActive
                        : RecalculateValuesState.Inactive;
                }
            }

            return RecalculateValuesState.UnsafeActive;
        }

        private static bool IsEmptyVoidMethod(MethodInfo? method)
        {
            if (method == null || method.ReturnType != typeof(void))
                return false;

            try
            {
                var body = HarmonyIlMethodReader.Read(method)
                    .Where(static instruction => instruction.opcode != OpCodes.Nop)
                    .ToArray();
                return body.Length == 1 && body[0].opcode == OpCodes.Ret;
            }
            catch
            {
                return false;
            }
        }

        internal static bool HasDynamicCapabilityState(AbstractModel model)
        {
            if (ModelCapabilities.HasAnyAttachedCapabilities &&
                ModelCapabilities.TryGet(model, out var capabilities) &&
                capabilities.Count > 0)
                return true;

            return ModelCapabilityDefaults.HasAnyModifiers &&
                   ModelCapabilityDefaults.HasDefaultCapabilitySource(model);
        }

        internal static bool IsCardHookCandidate(CardModel card, out HookBitMask effectiveMask, out bool isSpecial)
        {
            var cardInfo = GetTypeInfo(card.GetType());
            effectiveMask = cardInfo.OverriddenHooks;
            isSpecial = cardInfo.IsCapabilitySource || HasDynamicCapabilityState(card);

            var enchantment = card.Enchantment;
            if (enchantment != null)
            {
                var enchInfo = GetTypeInfo(enchantment.GetType());
                effectiveMask = effectiveMask.Union(enchInfo.OverriddenHooks);
                if (!isSpecial && (enchInfo.IsCapabilitySource || HasDynamicCapabilityState(enchantment)))
                    isSpecial = true;
            }

            var affliction = card.Affliction;
            if (affliction != null)
            {
                var affInfo = GetTypeInfo(affliction.GetType());
                effectiveMask = effectiveMask.Union(affInfo.OverriddenHooks);
                if (!isSpecial && (affInfo.IsCapabilitySource || HasDynamicCapabilityState(affliction)))
                    isSpecial = true;
            }

            return !effectiveMask.IsZero || isSpecial;
        }

        internal static bool MatchesInterfaceQuery(CardModel card, Type interfaceType)
        {
            if (ImplementsInterface(card.GetType(), interfaceType) ||
                GetTypeInfo(card.GetType()).IsCapabilitySource ||
                HasDynamicCapabilityState(card))
                return true;

            var enchantment = card.Enchantment;
            if (enchantment != null &&
                (ImplementsInterface(enchantment.GetType(), interfaceType) ||
                 GetTypeInfo(enchantment.GetType()).IsCapabilitySource ||
                 HasDynamicCapabilityState(enchantment)))
                return true;

            var affliction = card.Affliction;
            return affliction != null &&
                   (ImplementsInterface(affliction.GetType(), interfaceType) ||
                    GetTypeInfo(affliction.GetType()).IsCapabilitySource ||
                    HasDynamicCapabilityState(affliction));
        }

        internal static void InvalidateGlobal()
        {
            Interlocked.Increment(ref _globalEpoch);
        }

        internal static void InvalidateCard(AbstractModel model)
        {
            RegisterAttachedCapabilityTypes(model);

            switch (model)
            {
                case CardModel card:
                    CardContainerIndex.NotifyCardDerivedStateChanged(card);
                    break;
                case EnchantmentModel enchantment:
                    if (enchantment.HasCard)
                    {
                        CardContainerIndex.NotifyCardDerivedStateChanged(enchantment.Card);
                    }
                    else
                    {
                        InvalidateGlobal();
                    }

                    break;
                case AfflictionModel affliction:
                    if (affliction.HasCard)
                    {
                        CardContainerIndex.NotifyCardDerivedStateChanged(affliction.Card);
                    }
                    else
                    {
                        InvalidateGlobal();
                    }

                    break;
            }
        }

        internal static void SyncExecutionFinishedSubscription(AbstractModel model)
        {
            var entry = ExecutionFinishedSubscriptions.GetOrCreateValue(model);
            entry.SyncFromField(model);
        }

        private static void DecrementExecutionFinishedCount()
        {
            int current;
            int next;
            do
            {
                current = Volatile.Read(ref _activeExecutionFinishedCount);
                if (current <= 0)
                    return;
                next = current - 1;
            } while (Interlocked.CompareExchange(ref _activeExecutionFinishedCount, next, current) != current);
        }

        internal static void ObserveDetour(MethodBase method)
        {
            if (method == EmptyModelHookDispatchPatch.DetourMethod)
            {
                Volatile.Write(ref _detourObserverBroken, 1);
                Interlocked.Increment(ref _patchInfoVersion);
                RecalculateValuesStateCache.Clear();
                InvalidateGlobal();
                return;
            }

            if (method == EmptyModelHookDispatchPatch.UpdatePatchInfoMethod)
                Volatile.Write(ref _patchInfoObserverActive, 0);

            Interlocked.Increment(ref _patchInfoVersion);

            if (method is not MethodInfo methodInfo)
                return;

            if (InvokeExecutionFinishedMethod != null && methodInfo == InvokeExecutionFinishedMethod)
            {
                Volatile.Write(ref _invokeExecutionFinishedDetoured, 1);
                InvalidateGlobal();
            }

            if (EnchantmentRecalculateValuesMethod != null &&
                methodInfo.IsVirtual &&
                methodInfo.GetBaseDefinition() == EnchantmentRecalculateValuesMethod)
            {
                lock (DetourGate)
                {
                    DetouredRecalculateValuesMethods.Add(methodInfo);
                    if (methodInfo == EnchantmentRecalculateValuesMethod)
                        Volatile.Write(ref _enchantmentRecalculateBaseDetoured, 1);
                }

                RecalculateValuesStateCache.Clear();
                InvalidateGlobal();
            }

            if (methodInfo.IsVirtual && HookSlots.TryGetValue(methodInfo.GetBaseDefinition(), out var slot))
                lock (DetourGate)
                {
                    MarkBlockedHookSlotLocked(slot);
                }
        }

        internal static void ObservePatchInfoUpdated()
        {
            if (EmptyModelHookDispatchPatch.IsDetourObserverActive)
                Volatile.Write(ref _patchInfoObserverActive, 1);

            Interlocked.Increment(ref _patchInfoVersion);
        }

        private static void MarkBlockedHookSlotLocked(int slot)
        {
            var wordIndex = slot >> 6;
            var bit = 1UL << (slot & 63);
            Volatile.Write(ref BlockedHookWords[wordIndex], BlockedHookWords[wordIndex] | bit);
        }

        private static void ObserveLoadedAssembly(Assembly assembly, Assembly harmonyAssembly)
        {
            if (assembly != harmonyAssembly && assembly.GetType(typeof(Harmony).FullName!, false) != null)
                if (Interlocked.Exchange(ref _hasForeignHarmony, 1) == 0)
                {
                    RecalculateValuesStateCache.Clear();
                    InvalidateGlobal();
                }

            if (assembly.IsDynamic)
            {
                if (!ShouldTrackDynamicAssembly(assembly))
                    return;

                TrackDynamicAssembly(assembly);
            }
            else
            {
                IndexLoadedStaticAssembly(assembly);
            }

            ScanAssemblyForCapabilities(assembly);
            RescanPartialLoadAssemblies();
        }

        private static bool ShouldTrackDynamicAssembly(Assembly assembly)
        {
            var name = assembly.GetName().Name;
            if (string.IsNullOrWhiteSpace(name))
                return true;

            return !name.Equals("Anonymously Hosted DynamicMethods Assembly", StringComparison.Ordinal) &&
                   !name.Equals("HarmonySharedState", StringComparison.Ordinal) &&
                   !name.StartsWith("DMDASM.", StringComparison.Ordinal) &&
                   !name.StartsWith("STS2RitsuLib.Placeholders.", StringComparison.Ordinal) &&
                   !name.Contains(".HarmonyIlPayloadFactory.", StringComparison.Ordinal) &&
                   !name.Equals("STS2RitsuLib.ManagedNetAction.Runtime", StringComparison.Ordinal);
        }

        private static bool IsExcludedIdentityAssembly(Assembly assembly)
        {
            return assembly == Sts2CoreAssembly ||
                   assembly == RitsuLibAssembly ||
                   assembly == CapabilityContractAssembly ||
                   assembly == HarmonyAssembly;
        }

        private static bool IsMicrosoftFrameworkReference(AssemblyName reference)
        {
            var token = reference.GetPublicKeyToken();
            if (token is not { Length: 8 })
                return false;

            return BinaryPrimitives.ReadUInt64BigEndian(token) is
                0xb03f5f7f11d50a3aUL or
                0xb77a5c561934e089UL or
                0xcc7b13ffcd2ddd51UL or
                0x7cec85d7bea7798eUL or
                0xadb9793829ddae60UL;
        }

        private static bool CouldStaticAssemblyDefineCapability(Assembly assembly)
        {
            if (IsExcludedIdentityAssembly(assembly))
                return false;

            if (IgnoredStaticAssemblies.TryGetValue(assembly, out _))
                return false;

            var visited = new HashSet<Assembly> { assembly };
            var resolvedBuffer = new List<Assembly>(2);
            var pending = new Queue<Assembly>();
            pending.Enqueue(assembly);

            try
            {
                while (pending.Count > 0)
                {
                    var current = pending.Dequeue();
                    var currentContext = AssemblyLoadContext.GetLoadContext(current);
                    if (currentContext == null)
                        return true;

                    foreach (var reference in current.GetReferencedAssemblies())
                    {
                        var refName = reference.Name;
                        if (string.IsNullOrWhiteSpace(refName))
                            return true;

                        if (refName.Equals(CapabilityContractAssemblyName, StringComparison.OrdinalIgnoreCase) ||
                            refName.Equals(RitsuLibFacadeAssemblyName, StringComparison.OrdinalIgnoreCase))
                            return true;

                        if (IsMicrosoftFrameworkReference(reference))
                            continue;

                        if (!TryGetLoadedStaticAssemblies(currentContext, reference, resolvedBuffer))
                            return true;

                        foreach (var resolved in resolvedBuffer)
                        {
                            if (IsExcludedIdentityAssembly(resolved) ||
                                IgnoredStaticAssemblies.TryGetValue(resolved, out _))
                                continue;

                            if (visited.Add(resolved))
                                pending.Enqueue(resolved);
                        }
                    }
                }
            }
            catch
            {
                return true;
            }

            IgnoredStaticAssemblies.AddOrUpdate(assembly, IgnoredStaticAssemblyMarker);

            return false;
        }

        private static void IndexLoadedStaticAssembly(Assembly assembly)
        {
            var name = assembly.GetName().Name;
            if (string.IsNullOrWhiteSpace(name))
                return;

            lock (DetourGate)
            {
                if (!LoadedStaticAssembliesByName.TryGetValue(name, out var bucket))
                {
                    bucket = [];
                    LoadedStaticAssembliesByName[name] = bucket;
                }

                for (var i = bucket.Count - 1; i >= 0; i--)
                    if (!bucket[i].TryGetTarget(out var existing))
                        bucket.RemoveAt(i);
                    else if (ReferenceEquals(existing, assembly))
                        return;

                bucket.Add(new(assembly));
                if (++_staticAssemblyIndexAdditionsSincePrune >= StaticAssemblyIndexPruneInterval)
                {
                    _staticAssemblyIndexAdditionsSincePrune = 0;
                    PruneDeadStaticAssembliesLocked();
                }
            }
        }

        private static void PruneDeadStaticAssembliesLocked()
        {
            List<string>? emptyNames = null;
            foreach (var (name, bucket) in LoadedStaticAssembliesByName)
            {
                for (var i = bucket.Count - 1; i >= 0; i--)
                    if (!bucket[i].TryGetTarget(out _))
                        bucket.RemoveAt(i);

                if (bucket.Count != 0)
                    continue;

                emptyNames ??= [];
                emptyNames.Add(name);
            }

            if (emptyNames == null)
                return;

            foreach (var name in emptyNames)
                LoadedStaticAssembliesByName.Remove(name);
        }

        private static bool TryGetLoadedStaticAssemblies(
            AssemblyLoadContext loadContext,
            AssemblyName reference,
            List<Assembly> results)
        {
            results.Clear();
            var name = reference.Name;
            if (string.IsNullOrWhiteSpace(name))
                return false;

            lock (DetourGate)
            {
                if (!LoadedStaticAssembliesByName.TryGetValue(name, out var bucket))
                    return false;

                for (var i = bucket.Count - 1; i >= 0; i--)
                    if (bucket[i].TryGetTarget(out var target))
                    {
                        if (ReferenceEquals(AssemblyLoadContext.GetLoadContext(target), loadContext) &&
                            MatchesAssemblyReference(reference, target.GetName()))
                            results.Add(target);
                    }
                    else
                    {
                        bucket.RemoveAt(i);
                    }

                if (bucket.Count == 0)
                    LoadedStaticAssembliesByName.Remove(name);
            }

            return results.Count > 0;
        }

        private static bool MatchesAssemblyReference(AssemblyName reference, AssemblyName candidate)
        {
            if (!string.Equals(reference.CultureName ?? string.Empty, candidate.CultureName ?? string.Empty,
                    StringComparison.OrdinalIgnoreCase))
                return false;

            var referenceToken = reference.GetPublicKeyToken();
            var candidateToken = candidate.GetPublicKeyToken();
            return referenceToken.AsSpan().SequenceEqual(candidateToken.AsSpan());
        }

        private static void TrackDynamicAssembly(Assembly assembly)
        {
            lock (DetourGate)
            {
                var current = _dynamicAssemblies;
                var alive = new List<WeakReference<Assembly>>(current.Length + 1);
                foreach (var entry in current)
                {
                    if (!entry.TryGetTarget(out var existing))
                        continue;

                    if (ReferenceEquals(existing, assembly))
                        return;

                    alive.Add(entry);
                }

                alive.Add(new(assembly));
                Volatile.Write(ref _dynamicAssemblies, [.. alive]);
            }
        }

        private static void PruneDeadDynamicAssemblies()
        {
            lock (DetourGate)
            {
                var current = _dynamicAssemblies;
                List<WeakReference<Assembly>>? alive = null;
                for (var i = 0; i < current.Length; i++)
                {
                    if (current[i].TryGetTarget(out _))
                    {
                        alive?.Add(current[i]);
                        continue;
                    }

                    if (alive != null)
                        continue;

                    alive = new(current.Length - 1);
                    for (var j = 0; j < i; j++)
                        alive.Add(current[j]);
                }

                if (alive != null)
                    Volatile.Write(ref _dynamicAssemblies, [.. alive]);
            }
        }

        private static void RefreshDynamicAssemblies()
        {
            var dynamicAssemblies = Volatile.Read(ref _dynamicAssemblies);
            if (dynamicAssemblies.Length == 0)
                return;

            var hasDeadReference = false;
            foreach (var entry in dynamicAssemblies)
                if (entry.TryGetTarget(out var assembly))
                    ScanAssemblyForCapabilities(assembly);
                else
                    hasDeadReference = true;

            if (hasDeadReference)
                PruneDeadDynamicAssemblies();
        }

        private static void RescanPartialLoadAssemblies()
        {
            Assembly[] pending;
            lock (DetourGate)
            {
                if (PartialLoadAssemblies.Count == 0)
                    return;

                pending = [.. PartialLoadAssemblies];
            }

            foreach (var assembly in pending)
                ScanAssemblyForCapabilities(assembly);
        }

        private static void UpdatePartialLoadFlagsLocked()
        {
            var staticCount = 0;
            var dynamicCount = 0;
            foreach (var pending in PartialLoadAssemblies)
                if (pending.IsDynamic)
                    dynamicCount++;
                else
                    staticCount++;

            Volatile.Write(ref _staticPartialLoadCount, staticCount);
            Volatile.Write(ref _dynamicPartialLoadCount, dynamicCount);
            Volatile.Write(ref _hasStaticOrFatalCapabilityFailure,
                Volatile.Read(ref _hasFatalCapabilityScanFailure) != 0 || staticCount > 0 ? 1 : 0);
        }

        private static void ScanAssemblyForCapabilities(Assembly assembly)
        {
            if (assembly == Sts2CoreAssembly || assembly == RitsuLibAssembly || assembly == CapabilityContractAssembly)
                return;

            if (!assembly.IsDynamic && !CouldStaticAssemblyDefineCapability(assembly))
            {
                RemovePartialLoadAssemblyIfTracked(assembly);
                return;
            }

            Type?[] types;
            var isPartial = false;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types;
                isPartial = ex.LoaderExceptions.Length > 0;
            }
            catch
            {
                lock (DetourGate)
                {
                    Volatile.Write(ref _hasFatalCapabilityScanFailure, 1);
                    UpdatePartialLoadFlagsLocked();
                }

                return;
            }

            if (isPartial)
                lock (DetourGate)
                {
                    if (PartialLoadAssemblies.Add(assembly))
                        UpdatePartialLoadFlagsLocked();
                }
            else
                RemovePartialLoadAssemblyIfTracked(assembly);

            foreach (var type in types)
            {
                if (type == null || type.IsInterface || type.IsAbstract ||
                    !typeof(IModelCapability).IsAssignableFrom(type))
                    continue;

                RegisterDynamicCapabilityType(type);
            }
        }

        private static void RemovePartialLoadAssemblyIfTracked(Assembly assembly)
        {
            if ((assembly.IsDynamic
                    ? Volatile.Read(ref _dynamicPartialLoadCount)
                    : Volatile.Read(ref _staticPartialLoadCount)) == 0)
                return;

            lock (DetourGate)
            {
                if (PartialLoadAssemblies.Remove(assembly))
                    UpdatePartialLoadFlagsLocked();
            }
        }

        private static void RegisterAttachedCapabilityTypes(AbstractModel model)
        {
            if (!ModelCapabilities.HasAnyAttachedCapabilities ||
                !ModelCapabilities.TryGet(model, out var capabilities) ||
                capabilities.Count == 0)
                return;

            foreach (var capability in capabilities.GetAttachedSnapshot())
                RegisterDynamicCapabilityType(capability.GetType());
        }

        private static void RegisterDynamicCapabilityType(Type capabilityType)
        {
            lock (DetourGate)
            {
                if (!ConcreteCapabilityTypes.Add(capabilityType))
                    return;

                if (typeof(IModelCapabilityHookListener).IsAssignableFrom(capabilityType) &&
                    typeof(AbstractModel).IsAssignableFrom(capabilityType))
                {
                    var info = GetTypeInfo(capabilityType);
                    var slots = info.OverriddenHooks.EnumerateSlots();
                    while (slots.MoveNext())
                    {
                        var slot = slots.Current;
                        MarkBlockedHookSlotLocked(slot);
                    }
                }

                Volatile.Write(ref _dynamicCapabilityInterfaceCache, []);
            }
        }

        private static bool HasConcreteCapabilityImplementing(Type interfaceType)
        {
            var cache = Volatile.Read(ref _dynamicCapabilityInterfaceCache);
            if (cache.TryGetValue(interfaceType, out var cached))
                return cached;

            lock (DetourGate)
            {
                if (_dynamicCapabilityInterfaceCache.TryGetValue(interfaceType, out cached))
                    return cached;

                var result = ComputeHasConcreteCapabilityImplementingLocked(interfaceType);
                var next = new Dictionary<Type, bool>(_dynamicCapabilityInterfaceCache)
                {
                    [interfaceType] = result,
                };
                Volatile.Write(ref _dynamicCapabilityInterfaceCache, next);
                return result;
            }
        }

        private static bool ComputeHasConcreteCapabilityImplementingLocked(Type target)
        {
            var targetGenericDef = target.IsGenericType ? target.GetGenericTypeDefinition() : null;
            foreach (var capabilityType in ConcreteCapabilityTypes)
            {
                if (target.IsAssignableFrom(capabilityType))
                    return true;

                if (!capabilityType.ContainsGenericParameters)
                    continue;

                for (var baseType = capabilityType; baseType != null; baseType = baseType.BaseType)
                {
                    if (baseType == target)
                        return true;

                    if (targetGenericDef != null &&
                        baseType.IsGenericType &&
                        baseType.GetGenericTypeDefinition() == targetGenericDef)
                        return true;
                }

                foreach (var iface in capabilityType.GetInterfaces())
                {
                    if (iface == target)
                        return true;

                    if (targetGenericDef != null &&
                        iface.IsGenericType &&
                        iface.GetGenericTypeDefinition() == targetGenericDef)
                        return true;
                }
            }

            return false;
        }

        private static void SeedExistingDetours(Assembly harmonyAssembly)
        {
            try
            {
                var detoursField = harmonyAssembly.GetType("HarmonyLib.PatchTools", false)?
                    .GetField("detours", BindingFlags.Static | BindingFlags.NonPublic);
                if (detoursField?.GetValue(null) is not IDictionary detours)
                    return;

                lock (detours)
                {
                    lock (DetourGate)
                    {
                        if (InvokeExecutionFinishedMethod != null && detours.Contains(InvokeExecutionFinishedMethod))
                            Volatile.Write(ref _invokeExecutionFinishedDetoured, 1);

                        foreach (var key in detours.Keys)
                        {
                            if (key is not MethodInfo { IsVirtual: true } mi)
                                continue;

                            var baseDef = mi.GetBaseDefinition();
                            if (HookSlots.TryGetValue(baseDef, out var slot))
                                MarkBlockedHookSlotLocked(slot);

                            if (EnchantmentRecalculateValuesMethod != null &&
                                baseDef == EnchantmentRecalculateValuesMethod)
                            {
                                DetouredRecalculateValuesMethods.Add(mi);
                                if (mi == EnchantmentRecalculateValuesMethod)
                                    Volatile.Write(ref _enchantmentRecalculateBaseDetoured, 1);
                            }
                        }
                    }
                }
            }
            catch
            {
                Volatile.Write(ref _detourObserverBroken, 1);
            }
        }

        private static Dictionary<MethodInfo, int> BuildHookSlots(out MethodInfo[] orderedMethods)
        {
            var methods = new List<MethodInfo>();
            foreach (var method in typeof(AbstractModel).GetMethods(
                         BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                         BindingFlags.DeclaredOnly))
            {
                if (!method.IsVirtual || method.IsAbstract || method.IsSpecialName)
                    continue;

                if (ExcludedNonHookNames.Contains(method.Name))
                    continue;

                methods.Add(method);
            }

            methods.Sort(static (a, b) =>
            {
                var nameCompare = string.CompareOrdinal(a.Name, b.Name);
                return nameCompare != 0 ? nameCompare : a.GetParameters().Length.CompareTo(b.GetParameters().Length);
            });

            orderedMethods = [.. methods];
            var map = new Dictionary<MethodInfo, int>(orderedMethods.Length);
            for (var i = 0; i < orderedMethods.Length; i++)
                map[orderedMethods[i]] = i;

            return map;
        }

        private static Type[][] BuildSlotParameterTypes(MethodInfo[] methods)
        {
            var result = new Type[methods.Length][];
            for (var i = 0; i < methods.Length; i++)
                result[i] = [.. methods[i].GetParameters().Select(static p => p.ParameterType)];
            return result;
        }

        private static ModelTypeHookInfo ClassifyType(Type type)
        {
            HookBitMask mask = default;
            var isCapabilitySource = typeof(IModelCapabilitySource).IsAssignableFrom(type);

            for (var current = type;
                 current != typeof(AbstractModel) && current != null;
                 current = current.BaseType)
            {
                foreach (var method in current.GetMethods(
                             BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                             BindingFlags.DeclaredOnly))
                {
                    if (!method.IsVirtual || method.IsSpecialName)
                        continue;

                    var baseDef = method.GetBaseDefinition();
                    if (HookSlots.TryGetValue(baseDef, out var slot))
                    {
                        mask = mask.Union(HookBitMask.FromSlot(slot));
                        continue;
                    }

                    if (!method.IsDefined(typeof(PreserveBaseOverridesAttribute), false))
                        continue;

                    var parameters = method.GetParameters();
                    for (var i = 0; i < SlotMethods.Length; i++)
                    {
                        if (SlotMethods[i].Name != method.Name || SlotParameterTypes[i].Length != parameters.Length)
                            continue;

                        var match = true;
                        for (var p = 0; p < parameters.Length; p++)
                        {
                            if (parameters[p].ParameterType != SlotParameterTypes[i][p])
                            {
                                match = false;
                                break;
                            }
                        }

                        if (match)
                            mask = mask.Union(HookBitMask.FromSlot(i));
                    }
                }
            }

            return new(mask, isCapabilitySource);
        }

        private sealed class ExecutionFinishedSubscriptionEntry
        {
            private readonly Lock _gate = new();
            private bool _isSubscribed;

            ~ExecutionFinishedSubscriptionEntry()
            {
                if (_isSubscribed)
                    DecrementExecutionFinishedCount();
            }

            internal void SyncFromField(AbstractModel model)
            {
                lock (_gate)
                {
                    var hasSubscribers = ExecutionFinishedFieldRef(model) != null;
                    if (_isSubscribed == hasSubscribers)
                        return;

                    _isSubscribed = hasSubscribers;
                    if (hasSubscribers)
                    {
                        Interlocked.Increment(ref _activeExecutionFinishedCount);
                        return;
                    }

                    DecrementExecutionFinishedCount();
                }
            }
        }

        private sealed class ScopedHookEnumerable(IEnumerable<AbstractModel> inner, HookQueryFilter query)
            : IEnumerable<AbstractModel>
        {
            public IEnumerator<AbstractModel> GetEnumerator()
            {
                var previous = CurrentQuery;
                CurrentQuery = query;
                try
                {
                    return new ScopedHookEnumerator(inner.GetEnumerator(), query);
                }
                finally
                {
                    CurrentQuery = previous;
                }
            }

            IEnumerator IEnumerable.GetEnumerator()
            {
                return GetEnumerator();
            }
        }

        private sealed class ScopedHookEnumerator(IEnumerator<AbstractModel> inner, HookQueryFilter query)
            : IEnumerator<AbstractModel>
        {
            private bool _disposed;

            public AbstractModel Current => inner.Current;

            object IEnumerator.Current => Current;

            public bool MoveNext()
            {
                var previous = CurrentQuery;
                CurrentQuery = query;
                try
                {
                    return inner.MoveNext();
                }
                finally
                {
                    CurrentQuery = previous;
                }
            }

            public void Reset()
            {
                inner.Reset();
            }

            public void Dispose()
            {
                if (_disposed)
                    return;
                _disposed = true;

                var previous = CurrentQuery;
                CurrentQuery = query;
                try
                {
                    inner.Dispose();
                }
                finally
                {
                    CurrentQuery = previous;
                }
            }
        }
    }
}
