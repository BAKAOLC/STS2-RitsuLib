using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace STS2RitsuLib.Utils.HarmonyIl
{
    /// <summary>
    ///     <para xml:lang="en">One structural IL validation issue.</para>
    ///     <para xml:lang="zh-CN">一个结构性 IL 验证问题。</para>
    /// </summary>
    /// <param name="Index">
    ///     <para xml:lang="en">Zero-based instruction index where the issue was detected.</para>
    ///     <para xml:lang="zh-CN">检测到该问题的零基指令索引。</para>
    /// </param>
    /// <param name="Message">
    ///     <para xml:lang="en">Human-readable description of the validation issue.</para>
    ///     <para xml:lang="zh-CN">验证问题的可读描述信息。</para>
    /// </param>
    public readonly record struct HarmonyIlValidationIssue(int Index, string Message);

    /// <summary>
    ///     <para xml:lang="en">Structural validation report for a Harmony instruction list.</para>
    ///     <para xml:lang="zh-CN">Harmony 指令列表的结构性验证报告。</para>
    /// </summary>
    public sealed class HarmonyIlValidationReport
    {
        internal HarmonyIlValidationReport(string operation, IReadOnlyList<HarmonyIlValidationIssue> issues)
        {
            Operation = operation;
            Issues = issues;
        }

        /// <summary>
        ///     <para xml:lang="en">Operation name supplied by the caller.</para>
        ///     <para xml:lang="zh-CN">调用方提供的操作名称。</para>
        /// </summary>
        public string Operation { get; }

        /// <summary>
        ///     <para xml:lang="en">Validation issues found in the instruction list.</para>
        ///     <para xml:lang="zh-CN">在指令列表中发现的验证问题。</para>
        /// </summary>
        public IReadOnlyList<HarmonyIlValidationIssue> Issues { get; }

        /// <summary>
        ///     <para xml:lang="en"><see langword="true" /> when no structural issues were found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">未发现结构性问题时为 <see langword="true" />，否则为 <see langword="false" />。</para>
        /// </summary>
        public bool IsValid => Issues.Count == 0;

        /// <summary>
        ///     <para xml:lang="en">Throws when the report contains structural issues.</para>
        ///     <para xml:lang="zh-CN">当报告包含结构性问题时抛出异常。</para>
        /// </summary>
        public void ThrowIfInvalid()
        {
            if (IsValid)
                return;

            var preview = string.Join("; ", Issues.Take(5).Select(static issue => $"#{issue.Index}: {issue.Message}"));
            throw new InvalidOperationException($"{Operation} produced invalid IL: {preview}");
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Structural checks for Harmony instruction lists produced by wrapper-based transpilers.</para>
    ///     <para xml:lang="zh-CN">面向包装式转译器输出的 Harmony 指令列表结构检查。</para>
    /// </summary>
    public static class HarmonyIlValidation
    {
        /// <summary>
        ///     <para xml:lang="en">Validates branch labels, exception blocks, and common reflection operands.</para>
        ///     <para xml:lang="zh-CN">验证分支标签、异常块以及常见反射操作数。</para>
        /// </summary>
        /// <param name="code">
        ///     <para xml:lang="en">Instruction list to validate.</para>
        ///     <para xml:lang="zh-CN">要验证的指令列表。</para>
        /// </param>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation label recorded in the returned report.</para>
        ///     <para xml:lang="zh-CN">记录在返回报告中的操作名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="HarmonyIlValidationReport" /> containing all detected structural issues.</para>
        ///     <para xml:lang="zh-CN">包含所有已检测结构性问题的 <see cref="HarmonyIlValidationReport" /> 实例。</para>
        /// </returns>
        public static HarmonyIlValidationReport Validate(
            IReadOnlyList<CodeInstruction> code,
            string operation = "Harmony IL rewrite")
        {
            ArgumentNullException.ThrowIfNull(code);

            var issues = new List<HarmonyIlValidationIssue>();
            var definedLabels = new HashSet<Label>();
            for (var i = 0; i < code.Count; i++)
            {
                if (code[i] == null)
                {
                    issues.Add(new(i, "Instruction is null."));
                    continue;
                }

                foreach (var label in code[i].labels)
                    definedLabels.Add(label);
            }

            for (var i = 0; i < code.Count; i++)
            {
                var instruction = code[i];
                if (instruction == null)
                    continue;

                ValidateOperand(i, instruction, definedLabels, issues);
            }

            ValidateExceptionBlocks(code, issues);

            return new(operation, issues);
        }

        private static void ValidateExceptionBlocks(
            IReadOnlyList<CodeInstruction> code,
            List<HarmonyIlValidationIssue> issues)
        {
            var depth = 0;
            for (var i = 0; i < code.Count; i++)
            {
                var instruction = code[i];
                if (instruction == null)
                    continue;

                foreach (var block in instruction.blocks)
                    switch (block.blockType)
                    {
                        case ExceptionBlockType.BeginExceptionBlock:
                            depth++;
                            break;
                        case ExceptionBlockType.BeginCatchBlock:
                        case ExceptionBlockType.BeginExceptFilterBlock:
                        case ExceptionBlockType.BeginFinallyBlock:
                        case ExceptionBlockType.BeginFaultBlock:
                            if (depth <= 0)
                                issues.Add(new(i,
                                    $"Exception handler marker {block.blockType} appears outside an open exception block."));
                            break;
                        case ExceptionBlockType.EndExceptionBlock:
                            if (depth <= 0)
                                issues.Add(new(i,
                                    "EndExceptionBlock appears without a matching BeginExceptionBlock."));
                            else
                                depth--;
                            break;
                    }
            }

            if (depth > 0)
                issues.Add(new(Math.Max(0, code.Count - 1),
                    $"Method ends with {depth} unclosed exception block(s)."));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether a matched span can be replaced without moving labels or exception blocks from
        ///         the interior of the span.
        ///     </para>
        ///     <para xml:lang="zh-CN">判断匹配区间是否可在不移动其内部标签或异常块的情况下安全替换。</para>
        /// </summary>
        /// <param name="code">
        ///     <para xml:lang="en">Instruction list containing <paramref name="match" />.</para>
        ///     <para xml:lang="zh-CN">包含 <paramref name="match" /> 的指令列表。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">Candidate replacement span to check.</para>
        ///     <para xml:lang="zh-CN">要检查的候选替换区间。</para>
        /// </param>
        /// <param name="reason">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="false" />, receives a diagnostic explanation; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="false" /> 时接收诊断说明；否则为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> when the span can be safely replaced; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">该区间可以安全替换时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool CanReplaceSpan(
            IReadOnlyList<CodeInstruction> code,
            HarmonyIlMatch match,
            out string? reason)
        {
            ArgumentNullException.ThrowIfNull(code);

            if (match.Index < 0 || match.Length <= 0 || match.EndExclusive > code.Count)
            {
                reason = $"Invalid match span index={match.Index}, length={match.Length}, codeCount={code.Count}.";
                return false;
            }

            for (var i = match.Index + 1; i < match.EndExclusive; i++)
            {
                if (!HarmonyIl.HasMetadata(code[i]))
                    continue;

                reason =
                    $"Instruction #{i} inside the replacement span has labels or exception blocks. " +
                    "Use a narrower anchor, insert around the span, or rewrite the pattern to preserve control-flow metadata.";
                return false;
            }

            reason = null;
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether a control-flow region (which may contain internal loops or balanced exception
        ///         blocks) has no branches from outside targeting its interior and no exception-block boundaries
        ///         crossing out of the region.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判断控制流区间（可包含内部循环或配对异常块）是否不存在来自区间外部指向其内部的跳转，且不存在跨越区间
        ///         边界的异常块。
        ///     </para>
        /// </summary>
        /// <param name="code">
        ///     <para xml:lang="en">Instruction list containing <paramref name="match" />.</para>
        ///     <para xml:lang="zh-CN">包含 <paramref name="match" /> 的指令列表。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">Candidate control-flow region to check.</para>
        ///     <para xml:lang="zh-CN">要检查的候选控制流区间。</para>
        /// </param>
        /// <param name="reason">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="false" />, receives a diagnostic explanation; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="false" /> 时接收诊断说明；否则为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when the control-flow region is self-contained and replaceable; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">该控制流区间自包含且可替换时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool CanReplaceControlFlowRegion(
            IReadOnlyList<CodeInstruction> code,
            HarmonyIlMatch match,
            out string? reason)
        {
            ArgumentNullException.ThrowIfNull(code);

            if (match.Index < 0 || match.Length <= 0 || match.EndExclusive > code.Count)
            {
                reason = $"Invalid region span index={match.Index}, length={match.Length}, codeCount={code.Count}.";
                return false;
            }

            var interiorLabels = new HashSet<Label>();
            var exceptionDepth = 0;
            for (var i = match.Index; i < match.EndExclusive; i++)
            {
                var instruction = code[i];
                if (i > match.Index)
                    foreach (var label in instruction.labels)
                        interiorLabels.Add(label);

                foreach (var block in instruction.blocks)
                {
                    switch (block.blockType)
                    {
                        case ExceptionBlockType.BeginExceptionBlock:
                            exceptionDepth++;
                            break;
                        case ExceptionBlockType.BeginCatchBlock:
                        case ExceptionBlockType.BeginExceptFilterBlock:
                        case ExceptionBlockType.BeginFinallyBlock:
                        case ExceptionBlockType.BeginFaultBlock:
                            if (exceptionDepth <= 0)
                            {
                                reason =
                                    $"Instruction #{i} transitions an outer exception block ({block.blockType}) started before region #{match.Index}.";
                                return false;
                            }

                            break;
                        case ExceptionBlockType.EndExceptionBlock:
                        {
                            exceptionDepth--;
                            if (exceptionDepth < 0)
                            {
                                reason =
                                    $"Instruction #{i} closes an exception block started before region #{match.Index}.";
                                return false;
                            }

                            break;
                        }
                    }
                }
            }

            if (exceptionDepth != 0)
            {
                reason = $"Control-flow region [{match.Index}..{match.EndExclusive}) has unbalanced exception blocks.";
                return false;
            }

            if (interiorLabels.Count > 0)
                for (var i = 0; i < code.Count; i++)
                {
                    if (i >= match.Index && i < match.EndExclusive)
                        continue;

                    if (code[i].operand is Label target && interiorLabels.Contains(target))
                    {
                        reason = $"External instruction #{i} branches into region interior.";
                        return false;
                    }

                    if (code[i].operand is Label[] targets && targets.Any(interiorLabels.Contains))
                    {
                        reason = $"External switch instruction #{i} branches into region interior.";
                        return false;
                    }
                }

            reason = null;
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether <paramref name="span" /> is a self-contained control-flow region whose reachable
        ///         exits all arrive at <see cref="HarmonyIlMatch.EndExclusive" /> with a net zero evaluation-stack delta
        ///         and without underflowing the stack.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判断 <paramref name="span" /> 是否为自包含控制流区间、所有可达出口均以净 0 求值栈增量到达
        ///         <see cref="HarmonyIlMatch.EndExclusive" /> 且不发生栈下溢。
        ///     </para>
        /// </summary>
        /// <param name="code">
        ///     <para xml:lang="en">Instruction list containing <paramref name="span" />.</para>
        ///     <para xml:lang="zh-CN">包含 <paramref name="span" /> 的指令列表。</para>
        /// </param>
        /// <param name="span">
        ///     <para xml:lang="en">Candidate span to guard with a conditional skip branch.</para>
        ///     <para xml:lang="zh-CN">要使用条件跳过分支包裹的候选区间。</para>
        /// </param>
        /// <param name="reason">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="false" />, receives a diagnostic explanation; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="false" /> 时接收诊断说明；否则为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="span" /> can be safely skipped by a guard branch;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="span" /> 可安全通过守卫分支跳过时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool CanGuardSpan(
            IReadOnlyList<CodeInstruction> code,
            HarmonyIlMatch span,
            out string? reason)
        {
            ArgumentNullException.ThrowIfNull(code);
            if (span.EndExclusive >= code.Count)
            {
                reason = "Guarded span must be followed by a continuation instruction.";
                return false;
            }

            if (!CanReplaceControlFlowRegion(code, span, out reason))
                return false;

            for (var i = span.Index; i < span.EndExclusive; i++)
                if (code[i].blocks.Count > 0)
                {
                    reason = $"Guarded span instruction #{i} contains an exception block marker.";
                    return false;
                }

            var labelToIndex = new Dictionary<Label, int>();
            for (var i = 0; i < code.Count; i++)
                foreach (var label in code[i].labels)
                    labelToIndex.TryAdd(label, i);

            var depthByIndex = new Dictionary<int, int> { [span.Index] = 0 };
            var worklist = new Queue<int>();
            worklist.Enqueue(span.Index);
            var reachedExit = false;

            while (worklist.Count > 0)
            {
                var index = worklist.Dequeue();
                var depth = depthByIndex[index];
                var instruction = code[index];

                if (!TryGetStackEffect(instruction, out var pop, out var push))
                {
                    reason = $"Cannot prove evaluation-stack effect of instruction #{index} ({instruction.opcode}).";
                    return false;
                }

                if (depth < pop)
                {
                    reason =
                        $"Guarded span instruction #{index} ({instruction.opcode}) consumes values pushed before the span.";
                    return false;
                }

                var nextDepth = depth - pop + push;
                var opcode = instruction.opcode;
                if (opcode == OpCodes.Leave || opcode == OpCodes.Leave_S)
                {
                    if (instruction.operand is not Label leaveTarget ||
                        !labelToIndex.TryGetValue(leaveTarget, out var targetIndex) ||
                        !TryEnqueueTarget(targetIndex, 0, span, depthByIndex, worklist, ref reachedExit, out reason))
                        return false;
                    continue;
                }

                switch (opcode.FlowControl)
                {
                    case FlowControl.Next:
                    case FlowControl.Call:
                    case FlowControl.Meta:
                        if (!TryEnqueueTarget(index + 1, nextDepth, span, depthByIndex, worklist, ref reachedExit,
                                out reason))
                            return false;
                        break;
                    case FlowControl.Branch:
                        if (instruction.operand is not Label branchTarget ||
                            !labelToIndex.TryGetValue(branchTarget, out var branchIndex) ||
                            !TryEnqueueTarget(branchIndex, nextDepth, span, depthByIndex, worklist, ref reachedExit,
                                out reason))
                        {
                            reason ??= $"Unresolvable branch at guarded instruction #{index}.";
                            return false;
                        }

                        break;
                    case FlowControl.Cond_Branch:
                        if (!TryEnqueueTarget(index + 1, nextDepth, span, depthByIndex, worklist, ref reachedExit,
                                out reason))
                            return false;

                        switch (instruction.operand)
                        {
                            case Label condTarget:
                            {
                                if (!labelToIndex.TryGetValue(condTarget, out var condIndex) ||
                                    !TryEnqueueTarget(condIndex, nextDepth, span, depthByIndex, worklist,
                                        ref reachedExit, out reason))
                                {
                                    reason ??= $"Unresolvable conditional branch at guarded instruction #{index}.";
                                    return false;
                                }

                                break;
                            }
                            case Label[] switchTargets:
                            {
                                foreach (var switchTarget in switchTargets)
                                    if (!labelToIndex.TryGetValue(switchTarget, out var targetIdx) ||
                                        !TryEnqueueTarget(targetIdx, nextDepth, span, depthByIndex, worklist,
                                            ref reachedExit, out reason))
                                    {
                                        reason ??= $"Unresolvable switch target at guarded instruction #{index}.";
                                        return false;
                                    }

                                break;
                            }
                            default:
                                reason = $"Unsupported conditional branch operand at guarded instruction #{index}.";
                                return false;
                        }

                        break;
                    default:
                        reason =
                            $"Guarded span instruction #{index} ({opcode}) has non-skippable flow control {opcode.FlowControl}.";
                        return false;
                }
            }

            if (!reachedExit)
            {
                reason = "Guarded span has no reachable continuation at EndExclusive.";
                return false;
            }

            reason = null;
            return true;
        }

        private static bool TryEnqueueTarget(
            int targetIndex,
            int targetDepth,
            HarmonyIlMatch span,
            Dictionary<int, int> depthByIndex,
            Queue<int> worklist,
            ref bool reachedExit,
            out string? reason)
        {
            if (targetIndex == span.EndExclusive)
            {
                if (targetDepth != 0)
                {
                    reason = $"Guarded span exits with non-zero stack depth ({targetDepth}).";
                    return false;
                }

                reachedExit = true;
                reason = null;
                return true;
            }

            if (targetIndex < span.Index || targetIndex > span.EndExclusive)
            {
                reason = $"Guarded span branches outside [{span.Index}..{span.EndExclusive}] to #{targetIndex}.";
                return false;
            }

            if (depthByIndex.TryGetValue(targetIndex, out var existingDepth))
            {
                if (existingDepth != targetDepth)
                {
                    reason =
                        $"Inconsistent stack depth at guarded instruction #{targetIndex} ({existingDepth} vs {targetDepth}).";
                    return false;
                }

                reason = null;
                return true;
            }

            depthByIndex[targetIndex] = targetDepth;
            worklist.Enqueue(targetIndex);
            reason = null;
            return true;
        }

        private static bool TryGetStackEffect(CodeInstruction instruction, out int pop, out int push)
        {
            var opcode = instruction.opcode;
            switch (opcode.StackBehaviourPop)
            {
                case StackBehaviour.Pop0:
                    pop = 0;
                    break;
                case StackBehaviour.Pop1:
                case StackBehaviour.Popi:
                case StackBehaviour.Popref:
                    pop = 1;
                    break;
                case StackBehaviour.Pop1_pop1:
                case StackBehaviour.Popi_pop1:
                case StackBehaviour.Popi_popi:
                case StackBehaviour.Popi_popi8:
                case StackBehaviour.Popi_popr4:
                case StackBehaviour.Popi_popr8:
                case StackBehaviour.Popref_pop1:
                case StackBehaviour.Popref_popi:
                    pop = 2;
                    break;
                case StackBehaviour.Popi_popi_popi:
                case StackBehaviour.Popref_popi_popi:
                case StackBehaviour.Popref_popi_popi8:
                case StackBehaviour.Popref_popi_popr4:
                case StackBehaviour.Popref_popi_popr8:
                case StackBehaviour.Popref_popi_popref:
                case StackBehaviour.Popref_popi_pop1:
                    pop = 3;
                    break;
                case StackBehaviour.Varpop:
                    if ((opcode == OpCodes.Call || opcode == OpCodes.Callvirt || opcode == OpCodes.Newobj) &&
                        instruction.operand is MethodBase called &&
                        !called.CallingConvention.HasFlag(CallingConventions.VarArgs))
                    {
                        pop = called.GetParameters().Length +
                              (called.IsStatic || opcode == OpCodes.Newobj ? 0 : 1);
                        break;
                    }

                    pop = 0;
                    push = 0;
                    return false;
                default:
                    pop = 0;
                    push = 0;
                    return false;
            }

            switch (opcode.StackBehaviourPush)
            {
                case StackBehaviour.Push0:
                    push = 0;
                    break;
                case StackBehaviour.Push1:
                case StackBehaviour.Pushi:
                case StackBehaviour.Pushi8:
                case StackBehaviour.Pushr4:
                case StackBehaviour.Pushr8:
                case StackBehaviour.Pushref:
                    push = 1;
                    break;
                case StackBehaviour.Push1_push1:
                    push = 2;
                    break;
                case StackBehaviour.Varpush:
                    if (opcode == OpCodes.Call || opcode == OpCodes.Callvirt)
                    {
                        if (instruction.operand is MethodInfo calledMethod)
                        {
                            push = calledMethod.ReturnType == typeof(void) ? 0 : 1;
                            break;
                        }

                        if (instruction.operand is ConstructorInfo)
                        {
                            push = 0;
                            break;
                        }
                    }

                    push = 0;
                    return false;
                default:
                    push = 0;
                    return false;
            }

            return true;
        }

        private static void ValidateOperand(
            int index,
            CodeInstruction instruction,
            HashSet<Label> definedLabels,
            List<HarmonyIlValidationIssue> issues)
        {
            var opcode = instruction.opcode;
            if (opcode == OpCodes.Call && instruction.operand is not MethodBase)
            {
                issues.Add(new(index, "call operand must be MethodBase."));
                return;
            }

            if (opcode == OpCodes.Callvirt && instruction.operand is not MethodInfo)
            {
                issues.Add(new(index, "callvirt operand must be MethodInfo."));
                return;
            }

            if (opcode == OpCodes.Newobj && instruction.operand is not ConstructorInfo)
            {
                issues.Add(new(index, "newobj operand must be ConstructorInfo."));
                return;
            }

            if ((opcode == OpCodes.Ldfld || opcode == OpCodes.Ldflda || opcode == OpCodes.Ldsfld ||
                 opcode == OpCodes.Stfld || opcode == OpCodes.Stsfld) &&
                instruction.operand is not FieldInfo)
            {
                issues.Add(new(index, $"{opcode} operand must be FieldInfo."));
                return;
            }

            if (opcode == OpCodes.Ldstr && instruction.operand is not string)
            {
                issues.Add(new(index, "ldstr operand must be string."));
                return;
            }

            if (opcode == OpCodes.Ldc_I4 && instruction.operand is not int)
            {
                issues.Add(new(index, "ldc.i4 operand must be int."));
                return;
            }

            if (opcode == OpCodes.Ldc_I4_S && instruction.operand is not sbyte)
            {
                issues.Add(new(index, "ldc.i4.s operand must be sbyte."));
                return;
            }

            switch (opcode.OperandType)
            {
                case OperandType.InlineBrTarget or OperandType.ShortInlineBrTarget:
                    ValidateBranchTarget(index, instruction.operand, definedLabels, issues);
                    return;
                case OperandType.InlineSwitch:
                    ValidateSwitchTargets(index, instruction.operand, definedLabels, issues);
                    break;
            }
        }

        private static void ValidateBranchTarget(
            int index,
            object? operand,
            HashSet<Label> definedLabels,
            List<HarmonyIlValidationIssue> issues)
        {
            if (operand is not Label label)
            {
                issues.Add(new(index, "Branch operand must be a Label."));
                return;
            }

            if (!definedLabels.Contains(label))
                issues.Add(new(index, "Branch target label is not attached to any instruction."));
        }

        private static void ValidateSwitchTargets(
            int index,
            object? operand,
            HashSet<Label> definedLabels,
            List<HarmonyIlValidationIssue> issues)
        {
            if (operand is not Label[] labels)
            {
                issues.Add(new(index, "switch operand must be a Label array."));
                return;
            }

            issues.AddRange(from label in labels
                where !definedLabels.Contains(label)
                select new HarmonyIlValidationIssue(index, "Switch target label is not attached to any instruction."));
        }
    }
}
