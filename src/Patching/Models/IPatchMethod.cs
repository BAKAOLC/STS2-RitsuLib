namespace STS2RitsuLib.Patching.Models
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines a patch type that can create <see cref="ModPatchInfo" /> instances for one or more targets.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         定义可为一个或多个目标创建 <see cref="ModPatchInfo" /> 实例的补丁类型。
    ///     </para>
    /// </summary>
    public interface IPatchMethod
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the unique patch ID, or the ID prefix when <see cref="GetTargets" /> returns multiple targets.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取此补丁的唯一 ID；当 <see cref="GetTargets" /> 返回多个目标时，该值作为 ID 前缀。
        ///     </para>
        /// </summary>
        static abstract string PatchId { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets whether failure to apply this patch is critical. The default is <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">获取补丁应用失败是否属于严重错误。默认值为 <see langword="true" />。</para>
        /// </summary>
        static virtual bool IsCritical => true;

        /// <summary>
        ///     <para xml:lang="en">Gets a human-readable description prefix for generated patches. Defaults to <c>"Patch"</c>.</para>
        ///     <para xml:lang="zh-CN">获取生成补丁时使用的便于阅读的描述前缀。默认值为 <c>"Patch"</c>。</para>
        /// </summary>
        static virtual string Description => "Patch";

        /// <summary>
        ///     <para xml:lang="en">Returns all target methods to which this patch applies.</para>
        ///     <para xml:lang="zh-CN">返回此补丁要应用到的所有目标方法。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Array of <see cref="ModPatchTarget" /> descriptors representing every target method to patch.</para>
        ///     <para xml:lang="zh-CN">表示所有待应用补丁的目标方法的 <see cref="ModPatchTarget" /> 描述符数组。</para>
        /// </returns>
        static abstract ModPatchTarget[] GetTargets();

        /// <summary>
        ///     <para xml:lang="en">Creates patch metadata for all targets declared by <typeparamref name="TPatch" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TPatch" /> 声明的所有目标创建补丁元数据。</para>
        /// </summary>
        /// <typeparam name="TPatch">
        ///     <para xml:lang="en">Patch type implementing <see cref="IPatchMethod" /> whose targets are materialized into patch metadata.</para>
        ///     <para xml:lang="zh-CN">实现 <see cref="IPatchMethod" /> 的补丁类型，其声明的目标将被转换为补丁元数据。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">Array of <see cref="ModPatchInfo" /> entries, one for each target returned by <see cref="GetTargets" />.</para>
        ///     <para xml:lang="zh-CN">与 <see cref="GetTargets" /> 返回的每个目标一一对应的 <see cref="ModPatchInfo" /> 条目数组。</para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         When <see cref="GetTargets" /> would generate the same base ID for multiple entries, such as
        ///         several <c>.ctor</c> overloads or compiler-generated types that share a simple name, the generated
        ///         <see cref="ModPatchInfo.Id" /> values receive <c>__1</c>, <c>__2</c>, and subsequent suffixes in
        ///         declaration order. This prevents
        ///         <see cref="Patching.Core.ModPatcher.RegisterPatch(ModPatchInfo)" /> from treating them as duplicates.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <see cref="GetTargets" /> 中多个条目会生成相同基础 ID 时（例如多个 <c>.ctor</c> 重载，
        ///         或简单名称相同的编译器生成类型），生成的 <see cref="ModPatchInfo.Id" /> 会按声明顺序追加
        ///         <c>__1</c>、<c>__2</c> 等后缀，
        ///         以免 <see cref="Patching.Core.ModPatcher.RegisterPatch(ModPatchInfo)" /> 将它们视为重复项。
        ///     </para>
        /// </remarks>
        static ModPatchInfo[] CreatePatchInfos<TPatch>() where TPatch : IPatchMethod
        {
            var targets = TPatch.GetTargets();
            var patchInfos = new ModPatchInfo[targets.Length];

            for (var i = 0; i < targets.Length; i++)
            {
                var target = targets[i];
                string id;
                if (targets.Length == 1)
                {
                    id = TPatch.PatchId;
                }
                else
                {
                    var baseId = $"{TPatch.PatchId}_{target.TargetType.Name}_{target.MethodName}";
                    var sameBaseId = targets.Count(candidate =>
                        $"{TPatch.PatchId}_{candidate.TargetType.Name}_{candidate.MethodName}" == baseId);

                    if (sameBaseId > 1)
                    {
                        var ordinal = 0;
                        for (var j = 0; j <= i; j++)
                            if ($"{TPatch.PatchId}_{targets[j].TargetType.Name}_{targets[j].MethodName}" == baseId)
                                ordinal++;

                        id = $"{baseId}__{ordinal}";
                    }
                    else
                    {
                        id = baseId;
                    }
                }

                patchInfos[i] = new(
                    id,
                    target.TargetType,
                    target.MethodName,
                    typeof(TPatch),
                    TPatch.IsCritical,
                    $"{TPatch.Description} -> {target}",
                    target.ParameterTypes,
                    target.IgnoreIfMissing,
                    target.HarmonyMethodType
                );
            }

            return patchInfos;
        }
    }
}
