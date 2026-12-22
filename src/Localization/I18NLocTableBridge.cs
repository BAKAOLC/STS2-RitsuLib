using System.Collections.Concurrent;
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib.Content;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Localization
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Registers virtual localization-table IDs that expose RitsuLib <see cref="I18N" /> dictionaries
    ///         through the game's <see cref="LocString" /> and <see cref="LocTable" /> pipeline.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         注册虚拟本地化表 ID，使 RitsuLib 的 <see cref="I18N" /> 字典可通过游戏的 <see cref="LocString" /> 和
    ///         <see cref="LocTable" /> 管线访问。
    ///     </para>
    /// </summary>
    public static class I18NLocTableBridge
    {
        private static readonly ConcurrentDictionary<string, I18NLocTableRegistration> LocTables =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Lock RegistrationLock = new();

        /// <summary>
        ///     <para xml:lang="en">Builds a virtual localization-table ID in the standard <c>MODID_I18N_STEM</c> form.</para>
        ///     <para xml:lang="zh-CN">按标准的 <c>MODID_I18N_STEM</c> 形式构建虚拟本地化表 ID。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod's manifest ID.</para>
        ///     <para xml:lang="zh-CN">所属模组的清单 ID。</para>
        /// </param>
        /// <param name="stem">
        ///     <para xml:lang="en">Table stem differentiating multiple tables within the same mod. Defaults to <c>DEFAULT</c>.</para>
        ///     <para xml:lang="zh-CN">用于区分同一模组下多张表的词干；默认为 <c>DEFAULT</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Compound virtual localization-table ID for use with <see cref="LocString" />.</para>
        ///     <para xml:lang="zh-CN">可供 <see cref="LocString" /> 使用的复合虚拟本地化表 ID。</para>
        /// </returns>
        public static string GetTableId(string modId, string stem = "DEFAULT")
        {
            return ModContentRegistry.GetCompoundId(modId, "I18N", stem);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <paramref name="i18N" /> as the translation source for the virtual table ID
        ///         <c>MODID_I18N_STEM</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <paramref name="i18N" /> 注册为虚拟表 ID <c>MODID_I18N_STEM</c> 的翻译来源。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod's manifest ID.</para>
        ///     <para xml:lang="zh-CN">所属模组的清单 ID。</para>
        /// </param>
        /// <param name="i18N">
        ///     <para xml:lang="en">Active <see cref="I18N" /> instance supplying translations for the virtual table.</para>
        ///     <para xml:lang="zh-CN">为该虚拟表提供翻译内容的活动 <see cref="I18N" /> 实例。</para>
        /// </param>
        /// <param name="stem">
        ///     <para xml:lang="en">Table stem differentiating multiple tables within the same mod. Defaults to <c>DEFAULT</c>.</para>
        ///     <para xml:lang="zh-CN">用于区分同一模组下多张表的词干；默认为 <c>DEFAULT</c>。</para>
        /// </param>
        /// <param name="replaceExisting">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to replace and dispose any existing registration for the same table ID;
        ///         <see langword="false" /> to leave an existing registration intact. Defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时替换并释放同表 ID 的已有注册；为 <see langword="false" /> 时保留已有注册；默认为
        ///         <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the table was registered or replaced; <see langword="false" /> if
        ///         the ID already existed and <paramref name="replaceExisting" /> was <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功注册或替换表时为 <see langword="true" />；ID 已存在且 <paramref name="replaceExisting" /> 为
        ///         <see langword="false" /> 时为 <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         The bridge owns a localization snapshot outside the game's table collection. It refreshes that
        ///         snapshot before public <see cref="I18N.Changed" /> subscribers run and unregisters it when
        ///         <paramref name="i18N" /> is disposed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         桥接在游戏表集合之外持有本地化快照；会在公开 <see cref="I18N.Changed" /> 订阅者执行前刷新快照，且
        ///         <paramref name="i18N" /> 释放时会自动注销。
        ///     </para>
        /// </remarks>
        /// <exception cref="ObjectDisposedException">
        ///     <para xml:lang="en"><paramref name="i18N" /> has already been disposed.</para>
        ///     <para xml:lang="zh-CN"><paramref name="i18N" /> 已被释放。</para>
        /// </exception>
        public static bool TryRegister(string modId, I18N i18N, string stem = "DEFAULT", bool replaceExisting = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(stem);
            ArgumentNullException.ThrowIfNull(i18N);
            ObjectDisposedException.ThrowIf(i18N.IsDisposed, i18N);

            var tableId = GetTableId(modId, stem);
            if (!replaceExisting)
                lock (RegistrationLock)
                {
                    if (LocTables.ContainsKey(tableId))
                        return false;
                }

            // Construct outside RegistrationLock so EnsureLoaded/Changed callbacks cannot re-enter under lock.
            var registration = new I18NLocTableRegistration(tableId, i18N);
            I18NLocTableRegistration? previous;
            var rejected = false;

            lock (RegistrationLock)
            {
                if (LocTables.TryGetValue(tableId, out previous) && !replaceExisting)
                    rejected = true;
                else
                    LocTables[tableId] = registration;
            }

            if (rejected)
            {
                registration.Dispose();
                return false;
            }

            previous?.Dispose();

            if (!i18N.IsDisposed)
            {
                // Re-sync after publishing outside RegistrationLock so an interleaving LocManager.Initialize()
                // cannot leave this newly published registration unsubscribed or on an earlier language.
                SyncPublishedRegistrationIfCurrent(tableId, registration);
                if (!i18N.IsDisposed)
                    return true;
            }

            RemoveIfCurrent(tableId, registration);
            throw new ObjectDisposedException(nameof(i18N));
        }

        /// <summary>
        ///     <para xml:lang="en">Unregisters a virtual table ID previously registered through <see cref="TryRegister" />.</para>
        ///     <para xml:lang="zh-CN">注销先前通过 <see cref="TryRegister" /> 注册的虚拟表 ID。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod's manifest ID.</para>
        ///     <para xml:lang="zh-CN">所属模组的清单 ID。</para>
        /// </param>
        /// <param name="stem">
        ///     <para xml:lang="en">Table stem registered with <paramref name="modId" />. Defaults to <c>DEFAULT</c>.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 一同注册的表词干；默认为 <c>DEFAULT</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the table was removed; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">成功移除表时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryUnregister(string modId, string stem = "DEFAULT")
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(stem);

            var tableId = GetTableId(modId, stem);
            I18NLocTableRegistration? registration;

            lock (RegistrationLock)
            {
                if (!LocTables.TryRemove(tableId, out registration))
                    return false;
            }

            registration.Dispose();
            return true;
        }

        internal static void SyncRegisteredSources()
        {
            I18N.EnsureLocaleHubAttached();

            // EnsureLoaded can raise Changed and run mod callbacks, so release the lock before syncing.
            KeyValuePair<string, I18NLocTableRegistration>[] registrations;
            lock (RegistrationLock)
                registrations = [.. LocTables];

            // LocString reads snapshots directly, so early sources never retry their locale subscription on lookup.
            var seen = new HashSet<I18N>(ReferenceEqualityComparer.Instance);
            foreach (var (tableId, registration) in registrations)
            {
                lock (RegistrationLock)
                {
                    if (!LocTables.TryGetValue(tableId, out var current) || !ReferenceEquals(current, registration))
                        continue;
                }

                var source = registration.I18N;
                if (source.IsDisposed || !seen.Add(source))
                    continue;

                try
                {
                    source.EnsureLoaded();
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.ErrorNoTrace($"[I18N] Failed to synchronize table '{tableId}': {ex}");
                }
            }
        }

        internal static bool TryGetLocTable(string tableId, out LocTable locTable)
        {
            lock (RegistrationLock)
            {
                if (!LocTables.TryGetValue(tableId, out var registration))
                {
                    locTable = null!;
                    return false;
                }

                locTable = registration.CurrentTable;
                return true;
            }
        }

        internal static void RemoveIfCurrent(string tableId, I18NLocTableRegistration registration)
        {
            I18NLocTableRegistration? removed = null;

            lock (RegistrationLock)
            {
                if (LocTables.TryGetValue(tableId, out var current) && ReferenceEquals(current, registration))
                    LocTables.TryRemove(tableId, out removed);
            }

            removed?.Dispose();
        }

        private static void SyncPublishedRegistrationIfCurrent(
            string tableId,
            I18NLocTableRegistration registration)
        {
            lock (RegistrationLock)
            {
                if (!LocTables.TryGetValue(tableId, out var current) || !ReferenceEquals(current, registration))
                    return;
            }

            var source = registration.I18N;
            if (source.IsDisposed)
                return;

            try
            {
                source.EnsureLoaded();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.ErrorNoTrace(
                    $"[I18N] Failed to synchronize newly registered table '{tableId}': {ex}");
            }
        }
    }
}
