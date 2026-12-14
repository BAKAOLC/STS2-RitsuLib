using System.Text.Json;
using System.Text.Json.Nodes;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Cards.DynamicVars;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Base class for model-backed capabilities. Register subclasses as model capabilities when they need a
    ///         stable <see cref="ModelId" /> and persistence identity.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         基于模型的能力基类。当子类需要稳定的 <see cref="ModelId" /> 和持久化身份时，应将其注册为模型能力。
    ///     </para>
    /// </summary>
    public abstract class ModelCapability : AbstractModel, IModelCapability, IModelCapabilityJsonState,
        IModelCapabilityCloneHandler, IModelDynamicVarContributor
    {
        private const string DynamicVarsStateKey = "dynamicVars";
        private const string AdditionalStateKey = "state";
        private DynamicVarSet? _dynamicVars;

        /// <inheritdoc />
        public override bool ShouldReceiveCombatHooks =>
            this is IModelCapabilityHookListener { ShouldReceiveOwnerHooks: true };

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets capability-owned dynamic variables used by localized text, gameplay commands, and card previews
        ///         when the owner is a card.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取能力自有的动态变量；这些变量可用于本地化文本、游戏指令，并在所属模型为卡牌时用于卡牌预览。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         This set is independent of the owner's dynamic variables; read owner variables through
        ///         <see cref="Owner" /> when capability behavior depends on them.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此集合独立于所属模型的动态变量；当能力行为依赖所属模型变量时，应通过 <see cref="Owner" /> 读取。
        ///     </para>
        /// </remarks>
        public DynamicVarSet DynamicVars
        {
            get
            {
                _dynamicVars ??= CreateDynamicVars();
                if (Owner != null)
                    _dynamicVars.InitializeWithOwner(Owner);

                return _dynamicVars;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the capability's canonical dynamic variable definitions. Override this property to declare
        ///         variables owned directly by the capability.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取能力的规范动态变量定义。重写此属性可直接声明由能力自有的变量。
        ///     </para>
        /// </summary>
        protected virtual IEnumerable<DynamicVar> CanonicalVars => [];

        /// <inheritdoc />
        public virtual string CapabilityId => ModelCapabilityRegistry.GetCapabilityId(GetType()) ?? Id.ToString();

        /// <inheritdoc />
        public AbstractModel? Owner { get; private set; }

        /// <inheritdoc />
        public virtual void Attach(AbstractModel owner, bool isInternal = false)
        {
            ArgumentNullException.ThrowIfNull(owner);
            Owner = owner;
            if (!isInternal)
                OnAttach(owner);
        }

        /// <inheritdoc />
        public virtual void Detach(bool isInternal = false)
        {
            var oldOwner = Owner;
            if (!isInternal && oldOwner != null)
                OnDetach(oldOwner);
            Owner = null;
        }

        /// <inheritdoc />
        public virtual IModelCapability CloneFor(AbstractModel clonedOwner)
        {
            var clone = (ModelCapability)MutableClone();
            clone.Owner = null;
            clone._dynamicVars = CloneDynamicVars(clonedOwner);
            clone.Attach(clonedOwner, true);
            return clone;
        }

        /// <inheritdoc />
        public JsonNode? SaveState()
        {
            var dynamicVarState = SaveDynamicVarState();
            var additionalState = SaveAdditionalState();
            if (dynamicVarState == null && additionalState == null)
                return null;

            var state = new JsonObject();
            if (dynamicVarState != null)
                state[DynamicVarsStateKey] = dynamicVarState;
            if (additionalState != null)
                state[AdditionalStateKey] = additionalState.DeepClone();

            return state;
        }

        /// <inheritdoc />
        public void LoadState(JsonNode? state, int schemaVersion)
        {
            if (state is not JsonObject obj)
            {
                LoadAdditionalState(null, schemaVersion);
                return;
            }

            LoadDynamicVarState(obj[DynamicVarsStateKey]);
            LoadAdditionalState(obj[AdditionalStateKey], schemaVersion);
        }

        /// <inheritdoc />
        public virtual string? LocStringVariableScope => null;

        DynamicVarSet IModelDynamicVarContributor.GetDynamicVars(AbstractModel model)
        {
            var dynamicVars = DynamicVars;
            dynamicVars.InitializeWithOwner(model);
            return dynamicVars;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Invokes <paramref name="modifier" /> against this capability and marks the owning capability set dirty
        ///         even if the callback throws.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         对此能力调用 <paramref name="modifier" />；即使回调抛出异常，也会将所属能力集合标记为脏。
        ///     </para>
        /// </summary>
        /// <param name="modifier">
        ///     <para xml:lang="en">
        ///         The mutation callback to run. External callers can use it to update capability-owned
        ///         <see cref="DynamicVars" /> without separately marking the owner dirty.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要执行的修改回调。外部调用方可借此更新能力自有的 <see cref="DynamicVars" />，无需另行将所属模型标记为脏。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="modifier" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="modifier" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public void Modify(Action<ModelCapability> modifier)
        {
            ArgumentNullException.ThrowIfNull(modifier);
            try
            {
                modifier(this);
            }
            finally
            {
                MarkDirty();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Marks the owning capability set dirty after an in-place state change when attached.
        ///     </para>
        ///     <para xml:lang="zh-CN">在已附加且发生原地状态变更后，将所属能力集合标记为脏。</para>
        /// </summary>
        protected void MarkDirty()
        {
            if (Owner != null)
                ModelCapabilities.MarkDirty(Owner);
        }

        /// <summary>
        ///     <para xml:lang="en">Saves capability state beyond its capability-owned <see cref="DynamicVars" />.</para>
        ///     <para xml:lang="zh-CN">保存能力自有 <see cref="DynamicVars" /> 之外的额外状态。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A JSON node representing the additional state, or <see langword="null" /> if there is no extra state
        ///         to persist.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         表示额外状态的 JSON 节点；若无额外状态需要持久化则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        protected virtual JsonNode? SaveAdditionalState()
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">Restores capability state beyond its capability-owned <see cref="DynamicVars" />.</para>
        ///     <para xml:lang="zh-CN">恢复能力自有 <see cref="DynamicVars" /> 之外的额外状态。</para>
        /// </summary>
        /// <param name="state">
        ///     <para xml:lang="en">
        ///         The serialized additional state node, or <see langword="null" /> when none was saved.
        ///     </para>
        ///     <para xml:lang="zh-CN">序列化后的额外状态节点；未保存额外状态时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="schemaVersion">
        ///     <para xml:lang="en">Schema version recorded when <paramref name="state" /> was written.</para>
        ///     <para xml:lang="zh-CN">写入 <paramref name="state" /> 时记录的架构版本。</para>
        /// </param>
        protected virtual void LoadAdditionalState(JsonNode? state, int schemaVersion)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resets capability-owned <see cref="DynamicVars" /> to their canonical definitions and marks the owner
        ///         dirty.
        ///     </para>
        ///     <para xml:lang="zh-CN">将能力自有的 <see cref="DynamicVars" /> 重置为规范定义，并将所属模型标记为脏。</para>
        /// </summary>
        protected void ResetDynamicVarsToCanonical()
        {
            _dynamicVars = CreateDynamicVars();
            MarkDirty();
        }

        internal void ResetDynamicVarsForDowngrade()
        {
            ResetDynamicVarsToCanonical();
        }

        internal void RecalculateDynamicVarsForUpgradeOrEnchant()
        {
            DynamicVars.RecalculateForUpgradeOrEnchant();
            MarkDirty();
        }

        internal void FinalizeDynamicVarUpgrade()
        {
            DynamicVars.FinalizeUpgrade();
        }

        internal void MarkDynamicVarsJustUpgraded()
        {
            foreach (var dynamicVar in DynamicVars.Values)
                dynamicVar.UpgradeValueBy(0m);
        }

        internal void NotifyLoadedFromSave()
        {
            OnLoadedFromSave();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes this capability from its owner's capability set if currently attached.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若此能力当前已附加，则将其从所属模型的能力集合中移除。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the capability was attached and removed; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若此能力原本已附加并成功移除则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool RemoveFromOwner()
        {
            var owner = Owner;
            return owner != null && ModelCapabilities.Get(owner).Remove(this);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called after this capability is attached to <paramref name="owner" /> through a non-internal attach
        ///         operation.
        ///     </para>
        ///     <para xml:lang="zh-CN">在非内部附加操作将此能力附加到 <paramref name="owner" /> 之后调用。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">The model that now owns this capability.</para>
        ///     <para xml:lang="zh-CN">当前拥有此能力的模型。</para>
        /// </param>
        protected virtual void OnAttach(AbstractModel owner)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called before this capability is detached from <paramref name="owner" /> through a non-internal detach
        ///         operation.
        ///     </para>
        ///     <para xml:lang="zh-CN">在非内部移除操作将此能力从 <paramref name="owner" /> 分离之前调用。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">The model from which this capability is being detached.</para>
        ///     <para xml:lang="zh-CN">正在分离此能力的原所属模型。</para>
        /// </param>
        protected virtual void OnDetach(AbstractModel owner)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called after this capability's owner is restored while loading a saved run.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         读取一局游戏的存档并恢复此能力的所属模型后调用。
        ///     </para>
        /// </summary>
        protected virtual void OnLoadedFromSave()
        {
        }

        private DynamicVarSet CreateDynamicVars()
        {
            var dynamicVars = new DynamicVarSet(CanonicalVars.Select(CloneDynamicVar));
            if (Owner != null)
                dynamicVars.InitializeWithOwner(Owner);

            return dynamicVars;
        }

        private JsonObject? SaveDynamicVarState()
        {
            var defaults = new DynamicVarSet(CanonicalVars.Select(CloneDynamicVar));
            var state = default(JsonObject);

            foreach (var dynamicVar in DynamicVars.Values)
            {
                defaults.TryGetValue(dynamicVar.Name, out var defaultVar);
                if (!TryCreateDynamicVarState(dynamicVar, defaultVar, out var value))
                    continue;

                state ??= [];
                state[dynamicVar.Name] = value;
            }

            return state;
        }

        private void LoadDynamicVarState(JsonNode? state)
        {
            if (state is not JsonObject obj)
                return;

            var dynamicVars = DynamicVars;
            foreach (var entry in obj)
            {
                if (entry.Value == null || !dynamicVars.TryGetValue(entry.Key, out var dynamicVar))
                    continue;

                LoadDynamicVarValue(dynamicVar, entry.Value);
            }
        }

        private DynamicVarSet? CloneDynamicVars(AbstractModel clonedOwner)
        {
            if (_dynamicVars == null)
                return null;

            var set = new DynamicVarSet(_dynamicVars.Values.Select(CloneDynamicVar));
            set.InitializeWithOwner(clonedOwner);
            return set;
        }

        private static DynamicVar CloneDynamicVar(DynamicVar dynamicVar)
        {
            var clone = dynamicVar.Clone();
            DynamicVarTooltipRegistry.CopyTo(dynamicVar, clone);
            return clone;
        }

        private static bool TryCreateDynamicVarState(
            DynamicVar dynamicVar,
            DynamicVar? defaultVar,
            out JsonNode? value)
        {
            if (dynamicVar is StringVar stringVar)
            {
                var current = stringVar.StringValue ?? "";
                var defaultValue = defaultVar is StringVar defaultString ? defaultString.StringValue ?? "" : "";
                if (string.Equals(current, defaultValue, StringComparison.Ordinal))
                {
                    value = null;
                    return false;
                }

                value = JsonValue.Create(current);
                return true;
            }

            if (dynamicVar.BaseValue == (defaultVar?.BaseValue ?? 0m))
            {
                value = null;
                return false;
            }

            value = JsonValue.Create(dynamicVar.BaseValue);
            return true;
        }

        private static void LoadDynamicVarValue(DynamicVar dynamicVar, JsonNode value)
        {
            if (dynamicVar is StringVar stringVar)
            {
                stringVar.StringValue = value.GetValue<string>() ?? "";
                return;
            }

            dynamicVar.BaseValue = value.GetValue<decimal>();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Typed base class for model-backed capabilities that can attach only to <typeparamref name="TModel" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         仅可附加到 <typeparamref name="TModel" /> 的类型化模型能力基类。
    ///     </para>
    /// </summary>
    /// <typeparam name="TModel">
    ///     <para xml:lang="en">The model type this capability can attach to.</para>
    ///     <para xml:lang="zh-CN">此能力可附加的模型类型。</para>
    /// </typeparam>
    public abstract class ModelCapability<TModel> : ModelCapability, IModelCapability<TModel>
        where TModel : AbstractModel
    {
        /// <inheritdoc />
        public new TModel? Owner => (TModel?)base.Owner;

        /// <inheritdoc />
        public override void Attach(AbstractModel owner, bool isInternal = false)
        {
            ArgumentNullException.ThrowIfNull(owner);
            if (owner is not TModel)
                throw new ArgumentException(
                    $"Capability '{GetType().FullName}' can only attach to '{typeof(TModel).FullName}'.",
                    nameof(owner));

            base.Attach(owner, isInternal);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called after this capability is attached to a typed owner through a non-internal attach operation.
        ///     </para>
        ///     <para xml:lang="zh-CN">在非内部附加操作将此能力附加到类型化所属模型之后调用。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">The typed model that now owns this capability.</para>
        ///     <para xml:lang="zh-CN">当前拥有此能力的类型化模型。</para>
        /// </param>
        protected virtual void OnAttach(TModel owner)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called before this capability is detached from a typed owner through a non-internal detach operation.
        ///     </para>
        ///     <para xml:lang="zh-CN">在非内部移除操作将此能力从类型化所属模型分离之前调用。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">The typed model from which this capability is being detached.</para>
        ///     <para xml:lang="zh-CN">正在分离此能力的原类型化所属模型。</para>
        /// </param>
        protected virtual void OnDetach(TModel owner)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called after this capability's typed owner is restored while loading a saved run.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         读取一局游戏的存档并恢复此能力的类型化所属模型后调用。
        ///     </para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">The restored typed owning model.</para>
        ///     <para xml:lang="zh-CN">已恢复的类型化所属模型。</para>
        /// </param>
        protected virtual void OnLoadedFromSave(TModel owner)
        {
        }

        /// <inheritdoc />
        protected sealed override void OnAttach(AbstractModel owner)
        {
            OnAttach((TModel)owner);
        }

        /// <inheritdoc />
        protected sealed override void OnDetach(AbstractModel owner)
        {
            OnDetach((TModel)owner);
        }

        /// <inheritdoc />
        protected sealed override void OnLoadedFromSave()
        {
            if (Owner is { } owner)
                OnLoadedFromSave(owner);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Base class for model-backed capabilities with a typed JSON state payload.</para>
    ///     <para xml:lang="zh-CN">带类型化 JSON 状态负载的模型能力基类。</para>
    /// </summary>
    /// <typeparam name="TState">
    ///     <para xml:lang="en">The serializable state object type persisted alongside dynamic variables.</para>
    ///     <para xml:lang="zh-CN">与动态变量一并持久化的可序列化状态对象类型。</para>
    /// </typeparam>
    public abstract class StatefulModelCapability<TState> : ModelCapability
        where TState : class, new()
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the current mutable capability state payload.</para>
        ///     <para xml:lang="zh-CN">获取当前可变的能力状态负载。</para>
        /// </summary>
        protected TState State { get; private set; } = new();

        /// <inheritdoc />
        protected override JsonNode? SaveAdditionalState()
        {
            return JsonSerializer.SerializeToNode(State, ModelSavedDataJson.Options);
        }

        /// <inheritdoc />
        protected override void LoadAdditionalState(JsonNode? state, int schemaVersion)
        {
            State = ReadState(state, schemaVersion);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces <see cref="State" /> with <paramref name="state" /> and marks the owning capability set dirty.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="State" /> 替换为 <paramref name="state" />，并将所属能力集合标记为脏。
        ///     </para>
        /// </summary>
        /// <param name="state">
        ///     <para xml:lang="en">The new state object to store.</para>
        ///     <para xml:lang="zh-CN">要保存的新状态对象。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="state" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="state" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        protected void SetState(TState state)
        {
            ArgumentNullException.ThrowIfNull(state);
            State = state;
            MarkDirty();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Invokes <paramref name="mutate" /> against <see cref="State" /> and marks the owning capability set
        ///         dirty even if the callback throws.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         对 <see cref="State" /> 调用 <paramref name="mutate" />；即使回调抛出异常，也会将所属能力集合标记为脏。
        ///     </para>
        /// </summary>
        /// <param name="mutate">
        ///     <para xml:lang="en">The mutation callback applied to <see cref="State" />.</para>
        ///     <para xml:lang="zh-CN">应用于 <see cref="State" /> 的修改回调。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="mutate" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="mutate" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        protected void MutateState(Action<TState> mutate)
        {
            ArgumentNullException.ThrowIfNull(mutate);
            try
            {
                mutate(State);
            }
            finally
            {
                MarkDirty();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Deserializes <paramref name="state" /> into a <typeparamref name="TState" /> instance; override to
        ///         migrate older schema versions.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <paramref name="state" /> 反序列化为 <typeparamref name="TState" /> 实例；重写此方法可迁移旧版架构。
        ///     </para>
        /// </summary>
        /// <param name="state">
        ///     <para xml:lang="en">The serialized JSON state node, or <see langword="null" /> when absent.</para>
        ///     <para xml:lang="zh-CN">序列化后的 JSON 状态节点；不存在时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="schemaVersion">
        ///     <para xml:lang="en">Schema version recorded when <paramref name="state" /> was saved.</para>
        ///     <para xml:lang="zh-CN">保存 <paramref name="state" /> 时记录的架构版本。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deserialized <typeparamref name="TState" />, or a fresh default instance when
        ///         <paramref name="state" /> is <see langword="null" /> or deserializes to <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         反序列化后的 <typeparamref name="TState" />；当 <paramref name="state" /> 为 <see langword="null" />
        ///         或反序列化结果为 <see langword="null" /> 时返回新的默认实例。
        ///     </para>
        /// </returns>
        protected virtual TState ReadState(JsonNode? state, int schemaVersion)
        {
            return state?.Deserialize<TState>(ModelSavedDataJson.Options) ?? new TState();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Typed base class for model-backed capabilities restricted to <typeparamref name="TModel" /> with a
    ///         typed JSON state payload.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         仅适用于 <typeparamref name="TModel" /> 且带类型化 JSON 状态负载的模型能力基类。
    ///     </para>
    /// </summary>
    /// <typeparam name="TModel">
    ///     <para xml:lang="en">The model type this capability can attach to.</para>
    ///     <para xml:lang="zh-CN">此能力可附加的模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TState">
    ///     <para xml:lang="en">The serializable state object type persisted alongside dynamic variables.</para>
    ///     <para xml:lang="zh-CN">与动态变量一并持久化的可序列化状态对象类型。</para>
    /// </typeparam>
    public abstract class StatefulModelCapability<TModel, TState> : ModelCapability<TModel>
        where TModel : AbstractModel
        where TState : class, new()
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the current mutable capability state payload.</para>
        ///     <para xml:lang="zh-CN">获取当前可变的能力状态负载。</para>
        /// </summary>
        protected TState State { get; private set; } = new();

        /// <inheritdoc />
        protected override JsonNode? SaveAdditionalState()
        {
            return JsonSerializer.SerializeToNode(State, ModelSavedDataJson.Options);
        }

        /// <inheritdoc />
        protected override void LoadAdditionalState(JsonNode? state, int schemaVersion)
        {
            State = ReadState(state, schemaVersion);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces <see cref="State" /> with <paramref name="state" /> and marks the owning capability set dirty.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="State" /> 替换为 <paramref name="state" />，并将所属能力集合标记为脏。
        ///     </para>
        /// </summary>
        /// <param name="state">
        ///     <para xml:lang="en">The new state object to store.</para>
        ///     <para xml:lang="zh-CN">要保存的新状态对象。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="state" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="state" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        protected void SetState(TState state)
        {
            ArgumentNullException.ThrowIfNull(state);
            State = state;
            MarkDirty();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Invokes <paramref name="mutate" /> against <see cref="State" /> and marks the owning capability set
        ///         dirty even if the callback throws.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         对 <see cref="State" /> 调用 <paramref name="mutate" />；即使回调抛出异常，也会将所属能力集合标记为脏。
        ///     </para>
        /// </summary>
        /// <param name="mutate">
        ///     <para xml:lang="en">The mutation callback applied to <see cref="State" />.</para>
        ///     <para xml:lang="zh-CN">应用于 <see cref="State" /> 的修改回调。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="mutate" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="mutate" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        protected void MutateState(Action<TState> mutate)
        {
            ArgumentNullException.ThrowIfNull(mutate);
            try
            {
                mutate(State);
            }
            finally
            {
                MarkDirty();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Deserializes <paramref name="state" /> into a <typeparamref name="TState" /> instance; override to
        ///         migrate older schema versions.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <paramref name="state" /> 反序列化为 <typeparamref name="TState" /> 实例；重写此方法可迁移旧版架构。
        ///     </para>
        /// </summary>
        /// <param name="state">
        ///     <para xml:lang="en">The serialized JSON state node, or <see langword="null" /> when absent.</para>
        ///     <para xml:lang="zh-CN">序列化后的 JSON 状态节点；不存在时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="schemaVersion">
        ///     <para xml:lang="en">Schema version recorded when <paramref name="state" /> was saved.</para>
        ///     <para xml:lang="zh-CN">保存 <paramref name="state" /> 时记录的架构版本。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deserialized <typeparamref name="TState" />, or a fresh default instance when
        ///         <paramref name="state" /> is <see langword="null" /> or deserializes to <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         反序列化后的 <typeparamref name="TState" />；当 <paramref name="state" /> 为 <see langword="null" />
        ///         或反序列化结果为 <see langword="null" /> 时返回新的默认实例。
        ///     </para>
        /// </returns>
        protected virtual TState ReadState(JsonNode? state, int schemaVersion)
        {
            return state?.Deserialize<TState>(ModelSavedDataJson.Options) ?? new TState();
        }
    }
}
