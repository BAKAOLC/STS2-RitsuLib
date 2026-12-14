using System.Text.Json;
using System.Text.Json.Nodes;

namespace STS2RitsuLib.Utils.Json
{
    /// <summary>
    ///     <para xml:lang="en">Provides RFC 7386 JSON Merge Patch operations for <see cref="JsonNode" /> DOM values.</para>
    ///     <para xml:lang="zh-CN">为 <see cref="JsonNode" /> DOM 值提供 RFC 7386 JSON 合并补丁操作。</para>
    /// </summary>
    public static class JsonMergePatch
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies an RFC 7386 merge patch to <paramref name="target" /> and returns the merged result. A
        ///         non-object <paramref name="patch" /> replaces the target.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 RFC 7386 合并补丁应用于 <paramref name="target" /> 并返回合并结果。非对象的 <paramref name="patch" /> 会替换目标。</para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Target JSON DOM value to patch, or <see langword="null" />; the input node is never mutated.</para>
        ///     <para xml:lang="zh-CN">要应用补丁的目标 JSON DOM 值，或 <see langword="null" />；输入节点不会被原地修改。</para>
        /// </param>
        /// <param name="patch">
        ///     <para xml:lang="en">RFC 7386 merge patch document, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">RFC 7386 合并补丁文档，或 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A newly cloned merged <see cref="JsonNode" />, or <see langword="null" /> when the resulting value is
        ///         JSON <c>null</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">全新克隆的合并后 <see cref="JsonNode" />；当结果为 JSON <c>null</c> 时返回 <see langword="null" />。</para>
        /// </returns>
        public static JsonNode? Apply(JsonNode? target, JsonNode? patch)
        {
            if (!TryGetObject(patch, out var patchObj))
                return IsJsonNull(patch) ? null : patch?.DeepClone();

            var output = TryGetObject(target, out var targetObj)
                ? targetObj.DeepClone() as JsonObject ?? []
                : [];
            ApplyInPlace(output, patchObj);
            return output;
        }

        /// <summary>
        ///     <para xml:lang="en">Applies an RFC 7386 merge patch to <paramref name="target" /> in place.</para>
        ///     <para xml:lang="zh-CN">将 RFC 7386 合并补丁原地应用于 <paramref name="target" />。</para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Target JSON object mutated in place by the merge patch.</para>
        ///     <para xml:lang="zh-CN">由合并补丁原地修改的目标 JSON 对象。</para>
        /// </param>
        /// <param name="patch">
        ///     <para xml:lang="en">
        ///         RFC 7386 merge patch object; properties with JSON <c>null</c> values remove matching keys from
        ///         <paramref name="target" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">RFC 7386 合并补丁对象；值为 JSON <c>null</c> 的属性会从 <paramref name="target" /> 中移除对应键。</para>
        /// </param>
        public static void ApplyInPlace(JsonObject target, JsonObject patch)
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentNullException.ThrowIfNull(patch);

            foreach (var kv in patch)
            {
                if (IsJsonNull(kv.Value))
                {
                    target.Remove(kv.Key);
                    continue;
                }

                if (TryGetObject(kv.Value, out var patchChild))
                {
                    JsonObject targetChild;
                    if (target.TryGetPropertyValue(kv.Key, out var existing) &&
                        TryGetObject(existing, out var existingObj))
                    {
                        targetChild = existingObj;
                    }
                    else
                    {
                        targetChild = [];
                        target[kv.Key] = targetChild;
                    }

                    ApplyInPlace(targetChild, patchChild);
                    continue;
                }

                target[kv.Key] = kv.Value!.DeepClone();
            }
        }

        private static bool TryGetObject(JsonNode? node, out JsonObject obj)
        {
            obj = node as JsonObject ?? null!;
            return node is JsonObject;
        }

        private static bool IsJsonNull(JsonNode? node)
        {
            if (node == null)
                return true;

            return node.GetValueKind() == JsonValueKind.Null;
        }
    }
}
