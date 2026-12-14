using System.Diagnostics.CodeAnalysis;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Badges;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Saves;
using STS2RitsuLib.Content;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Scaffolding.Content.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides externally registered badge icon-path overrides, keyed by provider registration key.
    ///     </para>
    ///     <para xml:lang="zh-CN">提供外部注册的徽章图标路径覆盖，并按提供器注册键索引。</para>
    /// </summary>
    public static class ExternalBadgeIconOverrideRegistry
    {
        private static readonly Lock SyncRoot = new();

        private static readonly Dictionary<string, Func<string, string?>> IconPathProviders =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a badge icon-path provider under the specified key.</para>
        ///     <para xml:lang="zh-CN">以指定键注册或替换徽章图标路径提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">The non-empty, case-insensitive registration key identifying the provider.</para>
        ///     <para xml:lang="zh-CN">标识该提供器的非空注册键（不区分大小写）。</para>
        /// </param>
        /// <param name="provider">
        ///     <para xml:lang="en">
        ///         A delegate that receives a badge ID and returns a replacement icon resource path, or
        ///         <see langword="null" /> or whitespace to fall through to subsequent providers.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收徽章 ID 并返回替换图标资源路径的委托；返回 <see langword="null" /> 或空白字符串时回退到后续提供器。
        ///     </para>
        /// </param>
        public static void RegisterIconPathProvider(string key, Func<string, string?> provider)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(provider);
            lock (SyncRoot)
            {
                IconPathProviders[key] = provider;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Removes the badge icon-path provider registered under the specified key.</para>
        ///     <para xml:lang="zh-CN">移除以指定键注册的徽章图标路径提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">The non-empty, case-insensitive registration key to remove.</para>
        ///     <para xml:lang="zh-CN">要移除的非空注册键（不区分大小写）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a matching provider was found and removed; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">找到并移除了匹配的提供器时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool UnregisterIconPathProvider(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            lock (SyncRoot)
            {
                return IconPathProviders.Remove(key);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Removes all registered badge icon-path providers.</para>
        ///     <para xml:lang="zh-CN">移除所有已注册的徽章图标路径提供器。</para>
        /// </summary>
        public static void Clear()
        {
            lock (SyncRoot)
            {
                IconPathProviders.Clear();
            }
        }

        internal static bool TryGetIconPath(string badgeId, [NotNullWhen(true)] out string? iconPath)
        {
            foreach (var pair in Snapshot())
            {
                string? value;
                try
                {
                    value = pair.Value(badgeId);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] Badge icon provider '{pair.Key}' failed for '{badgeId}': {ex.Message}");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(value))
                    continue;

                iconPath = value;
                return true;
            }

            iconPath = string.Empty;
            return false;
        }

        private static KeyValuePair<string, Func<string, string?>>[] Snapshot()
        {
            lock (SyncRoot)
            {
                return [.. IconPathProviders];
            }
        }
    }

    internal static class ModBadgeRegistry
    {
        private static readonly Lock SyncRoot = new();
        private static List<Type> _badgeTypes = [];

        internal static IReadOnlyList<Type> GetRegisteredBadgeTypes()
        {
            lock (SyncRoot)
            {
                _badgeTypes = [.. ModContentRegistry.GetRegisteredBadgeTypes()];
                return [.. _badgeTypes];
            }
        }

        internal static bool TryGetBadgeTemplateByRegistrationId(string id, out ModBadgeTemplate template)
        {
            foreach (var type in GetRegisteredBadgeTypes())
            {
                var current = CreateTemplateInstance(type);
                if (current == null)
                    continue;
                if (!string.Equals(current.Id, id, StringComparison.OrdinalIgnoreCase))
                    continue;

                template = current;
                return true;
            }

            template = null!;
            return false;
        }

        internal static ModBadgeTemplate? CreateTemplateInstance(Type type)
        {
            try
            {
                return Activator.CreateInstance(type, true) as ModBadgeTemplate;
            }
            catch
            {
                return null;
            }
        }
    }

    internal sealed class RuntimeTemplateBadge : Badge
    {
        internal RuntimeTemplateBadge(ModBadgeTemplate template, SerializableRun run, ulong playerId, bool won)
            : base(run, won, playerId, template.Id, template.RequiresWin, template.MultiplayerOnly)
        {
            Template = template;
        }

        internal ModBadgeTemplate Template { get; }

        public override BadgeRarity Rarity => Template.Rarity(_run, _localPlayer);

        public override bool IsObtained()
        {
            return Template.IsObtained(_run, _localPlayer);
        }
    }

    internal class BadgePoolCreateAllPatch : IPatchMethod
    {
        public static string PatchId => "content_asset_override_badge_pool_create_all";
        public static string Description => "Append mod badges to BadgePool.CreateAll";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(BadgePool), nameof(BadgePool.CreateAll))];
        }

        public static IReadOnlyCollection<Badge> Postfix(IReadOnlyCollection<Badge> __result, SerializableRun run,
            ulong playerId, bool won)
        {
            var list = __result.ToList();
            list.AddRange(ModBadgeRegistry.GetRegisteredBadgeTypes()
                .Select(ModBadgeRegistry.CreateTemplateInstance).OfType<ModBadgeTemplate>()
                .Select(template => new RuntimeTemplateBadge(template, run, playerId, won)));

            return list;
        }
    }

    internal class AssetCacheLoadBadgeFallbackPatch : IPatchMethod
    {
        public static string PatchId => "content_asset_override_badge_asset_cache_fallback";
        public static string Description => "Provide placeholder resource for missing badge icon assets";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(AssetCache), "LoadAsset")];
        }

        public static bool Prefix(string path, ref Resource __result)
        {
            if (ResourceLoader.Exists(path))
                return true;
            if (!path.Contains("game_over_screen/badge_", StringComparison.OrdinalIgnoreCase))
                return true;

            __result = ResourceLoader.Load<Resource>(ImageHelper.GetImagePath("debug/placeholder_64.png"));
            return false;
        }
    }

    internal class NBadgeCreateIconPatch : IPatchMethod
    {
        public static string PatchId => "content_asset_override_nbadge_create_icon";
        public static string Description => "Apply mod badge icon overrides for NBadge.Create";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NBadge), nameof(NBadge.Create), [typeof(string), typeof(BadgeRarity)], true)];
        }

        public static void Postfix(NBadge __result, string id)
        {
            if (__result == null || string.IsNullOrWhiteSpace(id))
                return;
            if (!TryResolveCustomIconPath(id, out var iconPath))
                return;
            if (!ResourceLoader.Exists(iconPath))
                return;

            var texture = ResourceLoader.Load<Texture2D>(iconPath);
            if (texture == null)
                return;
            __result.GetNode<TextureRect>("%Icon").Texture = texture;
        }

        private static bool TryResolveCustomIconPath(string badgeId, [NotNullWhen(true)] out string? iconPath)
        {
            if (ExternalBadgeIconOverrideRegistry.TryGetIconPath(badgeId, out iconPath))
                return true;

            if (!ModBadgeRegistry.TryGetBadgeTemplateByRegistrationId(badgeId, out var template) ||
                string.IsNullOrWhiteSpace(template.CustomBadgeIconPath))
            {
                iconPath = string.Empty;
                return false;
            }

            iconPath = template.CustomBadgeIconPath;
            return true;
        }
    }

    internal class BadgeIconGetterPatch : IPatchMethod
    {
        public static string PatchId => "content_asset_override_badge_icon_getter";
        public static string Description => "Allow runtime mod badges to override BadgeIcon texture";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(Badge), "BadgeIcon", null, true, MethodType.Getter)];
        }

        public static bool Prefix(Badge __instance, ref Texture2D __result)
        {
            if (!TryResolveCustomIconPath(__instance, out var iconPath))
                return true;
            if (!ResourceLoader.Exists(iconPath))
                return true;

            var texture = ResourceLoader.Load<Texture2D>(iconPath);
            if (texture == null)
                return true;

            __result = texture;
            return false;
        }

        private static bool TryResolveCustomIconPath(Badge badge, [NotNullWhen(true)] out string? iconPath)
        {
            if (ExternalBadgeIconOverrideRegistry.TryGetIconPath(badge.Id, out iconPath))
                return true;

            if (badge is not RuntimeTemplateBadge runtimeBadge ||
                string.IsNullOrWhiteSpace(runtimeBadge.Template.CustomBadgeIconPath))
            {
                iconPath = string.Empty;
                return false;
            }

            iconPath = runtimeBadge.Template.CustomBadgeIconPath;
            return true;
        }
    }
}
