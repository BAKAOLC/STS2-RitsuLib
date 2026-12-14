using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib.Utils;
using Snapshot = STS2RitsuLib.Combat.HealthBars.HealthBarForecastRightLayout.Snapshot;

namespace STS2RitsuLib.Combat.HealthBars
{
    /// <summary>
    ///     <para xml:lang="en">Keeps a creature's right-edge damage forecasts in place as damage resolves.</para>
    ///     <para xml:lang="zh-CN">在伤害结算期间保留生物血条上已绘制的右侧伤害预测。</para>
    /// </summary>
    public static class HealthBarForecastLocks
    {
        private static readonly ConditionalWeakTable<Creature, State> States = new();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Locks the last rendered right-edge bands, including vanilla poison, at their HP boundaries.
        ///         As HP falls, the bars clip settled damage. Once the bands are consumed, the right edge stays
        ///         empty until the lock ends.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将最近绘制的右侧色段（含原版中毒）锁定在各自的生命值边界。扣血后裁去已结算部分，
        ///         全部结算后右侧保持空白，直至锁定结束。
        ///     </para>
        /// </summary>
        /// <param name="creature">
        ///     <para xml:lang="en">The creature whose visible forecast is being confirmed.</para>
        ///     <para xml:lang="zh-CN">即将确认当前可见预测的生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The handle for this lock, or <see langword="null" /> if there is no visible right-edge forecast to lock.
        ///         Dispose the handle on action completion or cancellation to refresh the creature's bars.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回本次锁定的句柄；没有可见右侧色段时返回 <see langword="null" />。行动完成或取消时释放句柄以刷新该生物的血条。
        ///     </para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Acquire and dispose handles on the game thread. Locking again takes ownership of the bands
        ///         still visible. Disposing a superseded handle leaves its successor active. Healing, death,
        ///         a maximum HP change, or a change to the visual HP graft ends the lock.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在游戏主线程上获取和释放句柄。再次锁定时，新句柄接管仍然可见的色段。释放旧句柄后，
        ///         新句柄继续生效。治疗、死亡、最大生命值变化或血条扩展生命值变化时结束锁定。
        ///     </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="creature" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="creature" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static IDisposable? TryLock(Creature creature)
        {
            ArgumentNullException.ThrowIfNull(creature);
            return States.TryGetValue(creature, out var state) ? state.TryLock() : null;
        }

        internal static void Record(NHealthBar healthBar, Snapshot? snapshot)
        {
            var creature = healthBar._creature;
            if (!States.TryGetValue(creature, out var state))
            {
                if (snapshot == null)
                    return;
                state = States.GetValue(creature, static key => new(key));
            }

            state.Track(healthBar);
            if (creature.CurrentHp <= 0 || creature.IsInfiniteHpDisplayed())
                state.Clear();
            else if (state.Owner == null)
                state.LastRender = snapshot;
        }

        internal static Snapshot? GetLocked(NHealthBar healthBar, int graftHp)
        {
            if (!States.TryGetValue(healthBar._creature, out var state) || state.Owner == null)
                return null;

            state.Track(healthBar);
            if (state.LastRender?.GraftHp != graftHp || !state.IsValid())
            {
                state.Clear();
                return null;
            }

            return state.LastRender;
        }

        private sealed class State(Creature creature)
        {
            private readonly List<WeakReference<NHealthBar>> _bars = [];
            private int _lastHp;
            public Snapshot? LastRender { get; set; }
            public Handle? Owner { get; private set; }

            public IDisposable? TryLock()
            {
                if (LastRender == null || !_bars.Any(reference =>
                        reference.TryGetTarget(out var bar) && CanRefresh(bar)))
                    return null;

                if (Owner == null)
                    _lastHp = LastRender.CurrentHp;
                if (!IsValid() || (Owner == null && creature.CurrentHp != LastRender.CurrentHp))
                {
                    Clear();
                    return null;
                }

                if (!LastRender.HasVisibleSlice(creature.CurrentHp))
                    return null;

                if (Owner == null)
                {
                    creature.CurrentHpChanged += OnHpChanged;
                    creature.MaxHpChanged += OnHpChanged;
                }

                return Owner = new(this);
            }

            public bool IsValid()
            {
                var hp = creature.CurrentHp;
                if (hp <= 0 || hp > _lastHp || creature.MaxHp != LastRender?.MaxHp || creature.IsInfiniteHpDisplayed())
                    return false;

                _lastHp = hp;
                return true;
            }

            public void Track(NHealthBar healthBar)
            {
                for (var i = _bars.Count - 1; i >= 0; i--)
                    if (!_bars[i].TryGetTarget(out var bar) || !GodotObject.IsInstanceValid(bar))
                        _bars.RemoveAt(i);
                    else if (ReferenceEquals(bar, healthBar))
                        return;

                var reference = new WeakReference<NHealthBar>(healthBar);
                _bars.Add(reference);
                healthBar.TreeExiting += ForgetBar;
                return;

                void ForgetBar()
                {
                    healthBar.TreeExiting -= ForgetBar;
                    _bars.Remove(reference);
                    if (_bars.Count == 0 && Owner == null)
                        LastRender = null;
                }
            }

            public void Release(Handle handle)
            {
                if (Owner != handle)
                    return;

                Clear();
                foreach (var reference in _bars.ToArray())
                    if (reference.TryGetTarget(out var bar) && CanRefresh(bar))
                        bar.RefreshValues();
            }

            public void Clear()
            {
                if (Owner != null)
                {
                    creature.CurrentHpChanged -= OnHpChanged;
                    creature.MaxHpChanged -= OnHpChanged;
                    Owner = null;
                }

                LastRender = null;
            }

            private bool CanRefresh(NHealthBar bar)
            {
                return GodotObject.IsInstanceValid(bar) && !bar.IsQueuedForDeletion() && bar.IsInsideTree() &&
                       ReferenceEquals(bar._creature, creature);
            }

            private void OnHpChanged(int previous, int current)
            {
                if (Owner != null && !IsValid())
                    Clear();
            }
        }

        private sealed class Handle(State owner) : IDisposable
        {
            private readonly WeakReference<State> _owner = new(owner);

            public void Dispose()
            {
                if (_owner.TryGetTarget(out var state))
                    state.Release(this);
            }
        }
    }
}
