using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace STS2RitsuLib.Utils.HarmonyIl
{
    /// <summary>
    ///     <para xml:lang="en">Method context used for IL queries that need local variable metadata.</para>
    ///     <para xml:lang="zh-CN">需要本地变量元数据的 IL 查询使用的方法上下文。</para>
    /// </summary>
    public sealed class HarmonyIlContext
    {
        private HarmonyIlContext(MethodBase? originalMethod, IReadOnlyList<LocalVariableInfo> locals)
        {
            OriginalMethod = originalMethod;
            Locals = locals;
        }

        /// <summary>
        ///     <para xml:lang="en">Original method supplied by Harmony, when available.</para>
        ///     <para xml:lang="zh-CN">Harmony 提供的原始方法（如果可用）。</para>
        /// </summary>
        public MethodBase? OriginalMethod { get; }

        /// <summary>
        ///     <para xml:lang="en">Local variables declared by the original method body.</para>
        ///     <para xml:lang="zh-CN">原始方法体声明的本地变量。</para>
        /// </summary>
        public IReadOnlyList<LocalVariableInfo> Locals { get; }

        /// <summary>
        ///     <para xml:lang="en">Creates context from an original method.</para>
        ///     <para xml:lang="zh-CN">根据原始方法创建上下文。</para>
        /// </summary>
        /// <param name="originalMethod">
        ///     <para xml:lang="en">Original method whose local variable metadata should be captured, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要捕获本地变量元数据的原始方法，或 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="HarmonyIlContext" /> populated with local metadata when available.</para>
        ///     <para xml:lang="zh-CN">包含可用本地变量元数据的 <see cref="HarmonyIlContext" /> 实例。</para>
        /// </returns>
        public static HarmonyIlContext From(MethodBase? originalMethod)
        {
            var locals = originalMethod?.GetMethodBody()?.LocalVariables.ToList() ?? [];
            return new(originalMethod, locals);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to resolve a local variable type by index.</para>
        ///     <para xml:lang="zh-CN">尝试按索引解析本地变量类型。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based local variable index.</para>
        ///     <para xml:lang="zh-CN">零基本地变量索引。</para>
        /// </param>
        /// <param name="localType">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the declared local variable type; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收声明的本地变量类型；否则为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when a local variable with <paramref name="index" /> exists in
        ///         <see cref="Locals" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN"><see cref="Locals" /> 中存在索引为 <paramref name="index" /> 的本地变量时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryGetLocalType(int index, out Type localType)
        {
            var local = Locals.FirstOrDefault(variable => variable.LocalIndex == index);
            if (local != null)
            {
                localType = local.LocalType;
                return true;
            }

            localType = null!;
            return false;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Mutable instruction-list wrapper for small, auditable Harmony transpiler rewrites.</para>
    ///     <para xml:lang="zh-CN">用于小型、可审计 Harmony 转译器改写的可变指令列表包装器。</para>
    /// </summary>
    public sealed class HarmonyIlRewriter
    {
        private readonly List<CodeInstruction> _code;

        private HarmonyIlRewriter(IEnumerable<CodeInstruction> instructions, HarmonyIlContext? context = null)
        {
            ArgumentNullException.ThrowIfNull(instructions);
            _code = [.. instructions];
            Context = context;
        }

        /// <summary>
        ///     <para xml:lang="en">Current mutable instruction list.</para>
        ///     <para xml:lang="zh-CN">当前可变指令列表。</para>
        /// </summary>
        public IReadOnlyList<CodeInstruction> Code => _code;

        /// <summary>
        ///     <para xml:lang="en">Optional method context used by type-aware local queries.</para>
        ///     <para xml:lang="zh-CN">类型感知本地变量查询使用的可选方法上下文。</para>
        /// </summary>
        public HarmonyIlContext? Context { get; }

        /// <summary>
        ///     <para xml:lang="en">Creates a rewriter over <paramref name="instructions" />.</para>
        ///     <para xml:lang="zh-CN">基于 <paramref name="instructions" /> 创建改写器。</para>
        /// </summary>
        /// <param name="instructions">
        ///     <para xml:lang="en">Initial instruction sequence to copy into the rewriter.</para>
        ///     <para xml:lang="zh-CN">要复制到改写器中的初始指令序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="HarmonyIlRewriter" /> initialized with <paramref name="instructions" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="instructions" /> 初始化的新 <see cref="HarmonyIlRewriter" /> 实例。</para>
        /// </returns>
        public static HarmonyIlRewriter From(IEnumerable<CodeInstruction> instructions)
        {
            return new(instructions);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rewriter with method context from Harmony's original method parameter.</para>
        ///     <para xml:lang="zh-CN">使用 Harmony 原始方法参数提供的方法上下文创建改写器。</para>
        /// </summary>
        /// <param name="instructions">
        ///     <para xml:lang="en">Initial instruction sequence to copy into the rewriter.</para>
        ///     <para xml:lang="zh-CN">要复制到改写器中的初始指令序列。</para>
        /// </param>
        /// <param name="originalMethod">
        ///     <para xml:lang="en">Original method used to build local-variable metadata context, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用于构建本地变量元数据上下文的原始方法，或 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="HarmonyIlRewriter" /> with derived method context.</para>
        ///     <para xml:lang="zh-CN">附带派生方法上下文的新 <see cref="HarmonyIlRewriter" /> 实例。</para>
        /// </returns>
        public static HarmonyIlRewriter From(IEnumerable<CodeInstruction> instructions, MethodBase? originalMethod)
        {
            return new(instructions, HarmonyIlContext.From(originalMethod));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rewriter with explicit method context.</para>
        ///     <para xml:lang="zh-CN">使用显式方法上下文创建改写器。</para>
        /// </summary>
        /// <param name="instructions">
        ///     <para xml:lang="en">Initial instruction sequence to copy into the rewriter.</para>
        ///     <para xml:lang="zh-CN">要复制到改写器中的初始指令序列。</para>
        /// </param>
        /// <param name="context">
        ///     <para xml:lang="en">Explicit method context for type-aware local queries, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用于类型感知本地变量查询的显式方法上下文，或 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="HarmonyIlRewriter" /> bound to <paramref name="context" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="context" /> 的新 <see cref="HarmonyIlRewriter" /> 实例。</para>
        /// </returns>
        public static HarmonyIlRewriter From(IEnumerable<CodeInstruction> instructions, HarmonyIlContext? context)
        {
            return new(instructions, context);
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the rewritten instruction list.</para>
        ///     <para xml:lang="zh-CN">返回改写后的指令列表。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The underlying mutable instruction list.</para>
        ///     <para xml:lang="zh-CN">底层的可变指令列表。</para>
        /// </returns>
        public List<CodeInstruction> Instructions()
        {
            return _code;
        }

        /// <summary>
        ///     <para xml:lang="en">Validates and returns the rewritten instruction list.</para>
        ///     <para xml:lang="zh-CN">验证并返回改写后的指令列表。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation label included in validation failure messages.</para>
        ///     <para xml:lang="zh-CN">验证失败消息中包含的操作名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The validated instruction list.</para>
        ///     <para xml:lang="zh-CN">通过验证的指令列表。</para>
        /// </returns>
        public List<CodeInstruction> InstructionsChecked(string operation = "Harmony IL rewrite")
        {
            Validate(operation).ThrowIfInvalid();
            return _code;
        }

        /// <summary>
        ///     <para xml:lang="en">Validates required rewrite reports and the resulting instruction list, then returns it.</para>
        ///     <para xml:lang="zh-CN">验证所需改写报告与最终指令列表，然后返回该列表。</para>
        /// </summary>
        /// <param name="reports">
        ///     <para xml:lang="en">Rewrite reports that must each match <paramref name="expectedSites" /> or be already satisfied.</para>
        ///     <para xml:lang="zh-CN">各自必须匹配 <paramref name="expectedSites" /> 处或已处于满足状态的改写报告集合。</para>
        /// </param>
        /// <param name="expectedSites">
        ///     <para xml:lang="en">Expected number of applied rewrite sites per report.</para>
        ///     <para xml:lang="zh-CN">每份报告预期的已应用改写站点数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The validated instruction list.</para>
        ///     <para xml:lang="zh-CN">通过验证的指令列表。</para>
        /// </returns>
        public List<CodeInstruction> InstructionsChecked(
            IEnumerable<HarmonyIlRewriteReport> reports,
            int expectedSites = 1)
        {
            ArgumentNullException.ThrowIfNull(reports);

            var requiredReports = reports.ToArray();
            foreach (var report in requiredReports)
                report.RequireExactSitesOrAlreadySatisfied(expectedSites);

            var operation = requiredReports.Length == 0
                ? "Harmony IL rewrite"
                : string.Join("; ", requiredReports.Select(static report => report.Operation));
            return InstructionsChecked(operation);
        }

        /// <summary>
        ///     <para xml:lang="en">Validates one required rewrite report and the resulting instruction list, then returns it.</para>
        ///     <para xml:lang="zh-CN">验证一个所需改写报告与最终指令列表，然后返回该列表。</para>
        /// </summary>
        /// <param name="report">
        ///     <para xml:lang="en">Rewrite report that must match <paramref name="expectedSites" /> or be already satisfied.</para>
        ///     <para xml:lang="zh-CN">必须匹配 <paramref name="expectedSites" /> 处或已处于满足状态的改写报告。</para>
        /// </param>
        /// <param name="expectedSites">
        ///     <para xml:lang="en">Expected number of applied rewrite sites.</para>
        ///     <para xml:lang="zh-CN">预期的已应用改写站点数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The validated instruction list.</para>
        ///     <para xml:lang="zh-CN">通过验证的指令列表。</para>
        /// </returns>
        public List<CodeInstruction> InstructionsChecked(
            HarmonyIlRewriteReport report,
            int expectedSites = 1)
        {
            return InstructionsChecked([report], expectedSites);
        }

        /// <summary>
        ///     <para xml:lang="en">Validates the current instruction list.</para>
        ///     <para xml:lang="zh-CN">验证当前指令列表。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation label recorded in the validation report.</para>
        ///     <para xml:lang="zh-CN">记录在验证报告中的操作名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="HarmonyIlValidationReport" /> summarizing any structural IL issues.</para>
        ///     <para xml:lang="zh-CN">汇总所有 IL 结构问题的 <see cref="HarmonyIlValidationReport" /> 实例。</para>
        /// </returns>
        public HarmonyIlValidationReport Validate(string operation = "Harmony IL rewrite")
        {
            return HarmonyIlValidation.Validate(_code, operation);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether any instruction satisfies <paramref name="predicate" />.</para>
        ///     <para xml:lang="zh-CN">判断是否存在任一指令满足 <paramref name="predicate" />。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate tested against each instruction.</para>
        ///     <para xml:lang="zh-CN">针对每条指令求值的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when at least one instruction satisfies <paramref name="predicate" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">至少有一条指令满足 <paramref name="predicate" /> 时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool Contains(Func<CodeInstruction, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return _code.Any(predicate);
        }

        /// <summary>
        ///     <para xml:lang="en">Counts instructions that satisfy <paramref name="predicate" />.</para>
        ///     <para xml:lang="zh-CN">统计满足 <paramref name="predicate" /> 的指令数量。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate tested against each instruction.</para>
        ///     <para xml:lang="zh-CN">针对每条指令求值的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Number of matching instructions.</para>
        ///     <para xml:lang="zh-CN">匹配的指令数量。</para>
        /// </returns>
        public int Count(Func<CodeInstruction, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return _code.Count(predicate);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds a sequential pattern.</para>
        ///     <para xml:lang="zh-CN">查找顺序模式。</para>
        /// </summary>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the first matched span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收第一个匹配区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="pattern" /> was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到 <paramref name="pattern" /> 时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFind(HarmonyIlPattern pattern, out HarmonyIlMatch match)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return pattern.TryFind(_code, out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds a sequential pattern at or after <paramref name="startIndex" />.</para>
        ///     <para xml:lang="zh-CN">从 <paramref name="startIndex" /> 起查找顺序模式。</para>
        /// </summary>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="startIndex">
        ///     <para xml:lang="en">Inclusive zero-based index at which to start searching.</para>
        ///     <para xml:lang="zh-CN">开始搜索的包含式零基索引。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the first matched span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收第一个匹配区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="pattern" /> was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到 <paramref name="pattern" /> 时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFind(HarmonyIlPattern pattern, int startIndex, out HarmonyIlMatch match)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return pattern.TryFind(_code, startIndex, out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the last occurrence of a sequential pattern.</para>
        ///     <para xml:lang="zh-CN">查找顺序模式最后一次出现的位置。</para>
        /// </summary>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the last matched span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收最后一个匹配区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="pattern" /> was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到 <paramref name="pattern" /> 时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindLast(HarmonyIlPattern pattern, out HarmonyIlMatch match)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return pattern.TryFindLast(_code, out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds a pattern after an anchor match, optionally within a limited instruction distance.</para>
        ///     <para xml:lang="zh-CN">在锚点匹配之后查找模式，可限制最大指令距离。</para>
        /// </summary>
        /// <param name="anchor">
        ///     <para xml:lang="en">Anchor span immediately before the search window.</para>
        ///     <para xml:lang="zh-CN">位于搜索窗口紧前方的锚点区间。</para>
        /// </param>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the first matched span in the window;
        ///         otherwise, <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收窗口内的第一个匹配区间；否则为默认值。</para>
        /// </param>
        /// <param name="maxDistance">
        ///     <para xml:lang="en">Maximum number of instructions after <paramref name="anchor" /> to include in the search window.</para>
        ///     <para xml:lang="zh-CN"><paramref name="anchor" /> 之后纳入搜索窗口的最大指令数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="pattern" /> was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到 <paramref name="pattern" /> 时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindAfter(
            HarmonyIlMatch anchor,
            HarmonyIlPattern pattern,
            out HarmonyIlMatch match,
            int maxDistance = int.MaxValue)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            ValidateMatch(anchor);

            var start = anchor.EndExclusive;
            var end = maxDistance == int.MaxValue
                ? _code.Count
                : Math.Min(_code.Count, start + Math.Max(0, maxDistance));
            return pattern.TryFind(_code, start, end, out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds a pattern before an anchor match, optionally within a limited instruction distance.</para>
        ///     <para xml:lang="zh-CN">在锚点匹配之前查找模式，可限制最大指令距离。</para>
        /// </summary>
        /// <param name="anchor">
        ///     <para xml:lang="en">Anchor span immediately after the search window.</para>
        ///     <para xml:lang="zh-CN">位于搜索窗口紧后方的锚点区间。</para>
        /// </param>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the first matched span in the window;
        ///         otherwise, <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收窗口内的第一个匹配区间；否则为默认值。</para>
        /// </param>
        /// <param name="maxDistance">
        ///     <para xml:lang="en">Maximum number of instructions before <paramref name="anchor" /> to include in the search window.</para>
        ///     <para xml:lang="zh-CN"><paramref name="anchor" /> 之前纳入搜索窗口的最大指令数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="pattern" /> was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到 <paramref name="pattern" /> 时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindBefore(
            HarmonyIlMatch anchor,
            HarmonyIlPattern pattern,
            out HarmonyIlMatch match,
            int maxDistance = int.MaxValue)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            ValidateMatch(anchor);

            var start = maxDistance == int.MaxValue
                ? 0
                : Math.Max(0, anchor.Index - Math.Max(0, maxDistance));
            return pattern.TryFind(_code, start, anchor.Index, out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the nearest instruction before an anchor that satisfies <paramref name="predicate" />.</para>
        ///     <para xml:lang="zh-CN">查找锚点前最近一条满足 <paramref name="predicate" /> 的指令。</para>
        /// </summary>
        /// <param name="anchor">
        ///     <para xml:lang="en">Anchor span immediately after the search window.</para>
        ///     <para xml:lang="zh-CN">位于搜索窗口紧后方的锚点区间。</para>
        /// </param>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate tested backwards from the instruction immediately preceding <paramref name="anchor" />.</para>
        ///     <para xml:lang="zh-CN">从紧邻 <paramref name="anchor" /> 之前的指令起逆向求值的谓词。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the one-instruction match; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收单指令匹配区间；否则为默认值。</para>
        /// </param>
        /// <param name="maxDistance">
        ///     <para xml:lang="en">Maximum number of instructions before <paramref name="anchor" /> to inspect.</para>
        ///     <para xml:lang="zh-CN"><paramref name="anchor" /> 之前最多检查的指令数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindBefore(
            HarmonyIlMatch anchor,
            Func<CodeInstruction, bool> predicate,
            out HarmonyIlMatch match,
            int maxDistance = int.MaxValue)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            ValidateMatch(anchor);

            var start = maxDistance == int.MaxValue
                ? 0
                : Math.Max(0, anchor.Index - Math.Max(0, maxDistance));
            for (var i = anchor.Index - 1; i >= start; i--)
            {
                if (!predicate(_code[i]))
                    continue;

                match = new(i, 1);
                return true;
            }

            match = default;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first instruction that satisfies <paramref name="predicate" />.</para>
        ///     <para xml:lang="zh-CN">查找第一条满足 <paramref name="predicate" /> 的指令。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate tested against each instruction.</para>
        ///     <para xml:lang="zh-CN">针对每条指令求值的谓词。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the one-instruction match; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收单指令匹配区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindFirst(Func<CodeInstruction, bool> predicate, out HarmonyIlMatch match)
        {
            ArgumentNullException.ThrowIfNull(predicate);

            for (var i = 0; i < _code.Count; i++)
            {
                if (!predicate(_code[i]))
                    continue;

                match = new(i, 1);
                return true;
            }

            match = default;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the last instruction that satisfies <paramref name="predicate" />.</para>
        ///     <para xml:lang="zh-CN">查找最后一条满足 <paramref name="predicate" /> 的指令。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate tested against each instruction from end to start.</para>
        ///     <para xml:lang="zh-CN">从末尾向开头针对每条指令求值的谓词。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the one-instruction match; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收单指令匹配区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindLast(Func<CodeInstruction, bool> predicate, out HarmonyIlMatch match)
        {
            ArgumentNullException.ThrowIfNull(predicate);

            for (var i = _code.Count - 1; i >= 0; i--)
            {
                if (!predicate(_code[i]))
                    continue;

                match = new(i, 1);
                return true;
            }

            match = default;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Finds all instructions that satisfy <paramref name="predicate" />.</para>
        ///     <para xml:lang="zh-CN">查找所有满足 <paramref name="predicate" /> 的指令。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate tested against each instruction.</para>
        ///     <para xml:lang="zh-CN">针对每条指令求值的谓词。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Human-readable description used in assertion error messages.</para>
        ///     <para xml:lang="zh-CN">断言错误信息中使用的可读描述。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="HarmonyIlMatches" /> collection of all matching single-instruction spans.</para>
        ///     <para xml:lang="zh-CN">包含所有匹配单指令区间的 <see cref="HarmonyIlMatches" /> 集合。</para>
        /// </returns>
        public HarmonyIlMatches FindAll(Func<CodeInstruction, bool> predicate, string description = "IL instruction")
        {
            ArgumentNullException.ThrowIfNull(predicate);

            var matches = new List<HarmonyIlMatch>();
            for (var i = 0; i < _code.Count; i++)
                if (predicate(_code[i]))
                    matches.Add(new(i, 1));

            return new(description, matches);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds all occurrences of a sequential pattern.</para>
        ///     <para xml:lang="zh-CN">查找顺序模式的所有匹配。</para>
        /// </summary>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Human-readable description used in assertion error messages.</para>
        ///     <para xml:lang="zh-CN">断言错误信息中使用的可读描述。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="HarmonyIlMatches" /> collection of all non-overlapping matches.</para>
        ///     <para xml:lang="zh-CN">包含所有非重叠匹配的 <see cref="HarmonyIlMatches" /> 集合。</para>
        /// </returns>
        public HarmonyIlMatches FindMatches(HarmonyIlPattern pattern, string description = "IL pattern")
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return pattern.FindMatches(_code, description);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first local-load instruction for a local index.</para>
        ///     <para xml:lang="zh-CN">查找指定本地变量索引的第一条读取指令。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based local variable index.</para>
        ///     <para xml:lang="zh-CN">零基本地变量索引。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matched instruction span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收匹配的指令区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching local-load instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配的本地变量读取指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindLdloc(int index, out HarmonyIlMatch match)
        {
            return TryFindFirst(HarmonyIl.IsLdloc(index), out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first local-store instruction for a local index.</para>
        ///     <para xml:lang="zh-CN">查找指定本地变量索引的第一条存储指令。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based local variable index.</para>
        ///     <para xml:lang="zh-CN">零基本地变量索引。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matched instruction span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收匹配的指令区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching local-store instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配的本地变量存储指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindStloc(int index, out HarmonyIlMatch match)
        {
            return TryFindFirst(HarmonyIl.IsStloc(index), out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first local-load instruction for a local type.</para>
        ///     <para xml:lang="zh-CN">查找指定本地变量类型的第一条读取指令。</para>
        /// </summary>
        /// <param name="localType">
        ///     <para xml:lang="en">Exact declared type of the local variable to match.</para>
        ///     <para xml:lang="zh-CN">要精确匹配的本地变量声明类型。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matched instruction span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收匹配的指令区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching local-load instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配的本地变量读取指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindLdlocOfType(Type localType, out HarmonyIlMatch match)
        {
            ArgumentNullException.ThrowIfNull(localType);
            return TryFindFirst(
                instruction => TryGetLocalLoad(instruction, out var local) && local.LocalType == localType,
                out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first local-load instruction for a local type.</para>
        ///     <para xml:lang="zh-CN">查找指定本地变量类型的第一条读取指令。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Exact declared type of the local variable to match.</para>
        ///     <para xml:lang="zh-CN">要精确匹配的本地变量声明类型。</para>
        /// </typeparam>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matched instruction span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收匹配的指令区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching local-load instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配的本地变量读取指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindLdlocOfType<T>(out HarmonyIlMatch match)
        {
            return TryFindLdlocOfType(typeof(T), out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first local-store instruction for a local type.</para>
        ///     <para xml:lang="zh-CN">查找指定本地变量类型的第一条存储指令。</para>
        /// </summary>
        /// <param name="localType">
        ///     <para xml:lang="en">Exact declared type of the local variable to match.</para>
        ///     <para xml:lang="zh-CN">要精确匹配的本地变量声明类型。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matched instruction span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收匹配的指令区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching local-store instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配的本地变量存储指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindStlocOfType(Type localType, out HarmonyIlMatch match)
        {
            ArgumentNullException.ThrowIfNull(localType);
            return TryFindFirst(
                instruction => TryGetLocalStore(instruction, out var local) && local.LocalType == localType,
                out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first local-store instruction for a local type.</para>
        ///     <para xml:lang="zh-CN">查找指定本地变量类型的第一条存储指令。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Exact declared type of the local variable to match.</para>
        ///     <para xml:lang="zh-CN">要精确匹配的本地变量声明类型。</para>
        /// </typeparam>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matched instruction span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收匹配的指令区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching local-store instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配的本地变量存储指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindStlocOfType<T>(out HarmonyIlMatch match)
        {
            return TryFindStlocOfType(typeof(T), out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first <c>call</c> or <c>callvirt</c> instruction targeting <paramref name="method" />.</para>
        ///     <para xml:lang="zh-CN">查找目标为 <paramref name="method" /> 的第一条 <c>call</c> 或 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="method">
        ///     <para xml:lang="en">Target method to match, or <see langword="null" /> to match nothing.</para>
        ///     <para xml:lang="zh-CN">要匹配的目标方法；为 <see langword="null" /> 时不匹配任何指令。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matched call instruction span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收匹配的调用指令区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching call instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配的调用指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindCall(MethodInfo? method, out HarmonyIlMatch match)
        {
            return TryFindFirst(HarmonyIl.IsCall(method), out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first <c>call</c> or <c>callvirt</c> instruction using a method predicate.</para>
        ///     <para xml:lang="zh-CN">使用方法谓词查找第一条 <c>call</c> 或 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate tested against each called <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">针对每个被调用 <see cref="MethodInfo" /> 求值的谓词。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matched call instruction span; otherwise,
        ///         <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收匹配的调用指令区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching call instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配的调用指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindCall(Func<MethodInfo, bool> predicate, out HarmonyIlMatch match)
        {
            return TryFindFirst(HarmonyIl.IsCall(predicate), out match);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds all <c>call</c> and <c>callvirt</c> instructions using a method predicate.</para>
        ///     <para xml:lang="zh-CN">使用方法谓词查找所有 <c>call</c> 与 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate tested against each called <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">针对每个被调用 <see cref="MethodInfo" /> 求值的谓词。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Human-readable description used in assertion error messages.</para>
        ///     <para xml:lang="zh-CN">断言错误信息中使用的可读描述。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="HarmonyIlMatches" /> collection of all matching call instructions.</para>
        ///     <para xml:lang="zh-CN">包含所有匹配调用指令的 <see cref="HarmonyIlMatches" /> 集合。</para>
        /// </returns>
        public HarmonyIlMatches FindCalls(Func<MethodInfo, bool> predicate, string description = "IL call")
        {
            return FindAll(HarmonyIl.IsCall(predicate), description);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds a logical void call, including stack-compatible static replacements.</para>
        ///     <para xml:lang="zh-CN">查找逻辑上的无返回值调用，包括堆栈兼容的静态替代调用。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Direct calls take precedence. When there are several compatible replacements, direct forwarding
        ///         to the target distinguishes candidates. Unresolved ambiguity is returned to the caller.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         优先匹配直接调用。有多个兼容的替代调用时，用是否直接转发至目标区分候选，并返回仍存在的歧义。
        ///     </para>
        /// </remarks>
        /// <param name="target">
        ///     <para xml:lang="en">The closed void method to find. Instance receivers must be reference types.</para>
        ///     <para xml:lang="zh-CN">要查找的封闭无返回值方法。实例接收者必须是引用类型。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The description used in match diagnostics.</para>
        ///     <para xml:lang="zh-CN">匹配诊断中使用的描述。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The best available matches, possibly empty or ambiguous.</para>
        ///     <para xml:lang="zh-CN">最符合条件的匹配结果，可能为空或存在多处匹配。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The target or description is invalid, or the call has unsupported operands.</para>
        ///     <para xml:lang="zh-CN">目标或描述无效，或调用包含不受支持的操作数。</para>
        /// </exception>
        public HarmonyIlMatches FindCompatibleVoidCalls(MethodInfo target, string description = "IL void call")
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(description);
            var targets = GetVoidCallInputs(target);
            var direct = FindCalls(target.Equals, description);
            if (direct.Any)
                return direct;

            var compatible = FindCalls(IsCompatibleReplacement, description);
            if (compatible.Count < 2)
                return compatible;

            var forwarding = new HarmonyIlMatches(description, compatible.Items.Where(ForwardsToTarget));
            return forwarding.Any ? forwarding : compatible;

            bool IsCompatibleReplacement(MethodInfo candidate)
            {
                if (!candidate.IsStatic || candidate.ReturnType != typeof(void) ||
                    candidate.ContainsGenericParameters ||
                    candidate.CallingConvention.HasFlag(CallingConventions.VarArgs))
                    return false;

                var parameters = candidate.GetParameters();
                return parameters.Length == targets.Length &&
                       parameters.Select(static parameter => parameter.ParameterType)
                           .Zip(targets, static (parameter, source) => CanPass(source, parameter))
                           .All(static matches => matches);
            }

            bool ForwardsToTarget(HarmonyIlMatch match)
            {
                var candidate = match.GetMethodOperand(_code, 0);
                return candidate is not DynamicMethod && candidate.GetMethodBody() != null &&
                       candidate.HasOriginalIlCall(target.Equals, resolveAsync: false);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries a handler before the selected void call and runs the existing call when the handler returns
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">先尝试处理选中的无返回值调用，处理函数返回 <see langword="false" /> 时执行现有调用。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Arguments are evaluated once. References incompatible with a narrower handler flow to the existing call.
        ///         The handler's own method attributes govern inlining.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         实参只求值一次。遇到无法传给更窄处理函数的引用时继续执行现有调用。内联由处理函数自身的方法属性控制。
        ///     </para>
        /// </remarks>
        /// <param name="match">
        ///     <para xml:lang="en">A one-instruction match for a closed, unprefixed void call.</para>
        ///     <para xml:lang="zh-CN">对封闭、无 IL 前缀的无返回值调用的单指令匹配。</para>
        /// </param>
        /// <param name="generator">
        ///     <para xml:lang="en">The IL generator for the method being rewritten.</para>
        ///     <para xml:lang="zh-CN">正在改写的方法所用的 IL 生成器。</para>
        /// </param>
        /// <param name="tryHandle">
        ///     <para xml:lang="en">
        ///         A closed static <c>bool</c> method accepting the receiver, when present, followed by the call parameters.
        ///     </para>
        ///     <para xml:lang="zh-CN">封闭的静态 <c>bool</c> 方法，依次接收调用接收者（若存在）及调用参数。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The match or handler has an unsupported or incompatible signature.</para>
        ///     <para xml:lang="zh-CN">匹配或处理函数的签名不受支持或不兼容。</para>
        /// </exception>
        public void InsertCallGuard(HarmonyIlMatch match, ILGenerator generator, MethodInfo tryHandle)
        {
            ValidateMatch(match);
            ArgumentNullException.ThrowIfNull(generator);
            ArgumentNullException.ThrowIfNull(tryHandle);

            var call = _code[match.Index];
            if (match.Length != 1 || !HarmonyIl.TryGetCalledMethod(call, out var called) ||
                (match.Index > 0 && _code[match.Index - 1].opcode.OpCodeType == OpCodeType.Prefix))
                throw new ArgumentException("Expected one unprefixed void call.", nameof(match));

            var inputs = GetVoidCallInputs(called);
            var parameters = tryHandle.GetParameters();
            if (!tryHandle.IsStatic || tryHandle.ReturnType != typeof(bool) || tryHandle.ContainsGenericParameters ||
                tryHandle.CallingConvention.HasFlag(CallingConventions.VarArgs) || parameters.Length != inputs.Length ||
                !parameters.Select(static parameter => parameter.ParameterType)
                    .Zip(inputs, static (parameter, input) => CanPass(input, parameter) || CanPass(parameter, input))
                    .All(static compatible => compatible))
                throw new ArgumentException("Expected a static bool handler with compatible call inputs.",
                    nameof(tryHandle));

            var locals = inputs.Select(type => HarmonyIl.DeclareLocal(generator, type)).ToArray();
            var preparation = locals.Reverse().Select(static local => local.Store()).ToList();
            var handlerInputs = (HarmonyIlLocalRef[])locals.Clone();
            var fallback = generator.DefineLabel();
            var handled = generator.DefineLabel();
            for (var i = 0; i < parameters.Length; i++)
            {
                var parameter = parameters[i].ParameterType;
                if (CanPass(inputs[i], parameter))
                    continue;

                var available = generator.DefineLabel();
                var typed = HarmonyIl.DeclareLocal(generator, parameter);
                var local = locals[i];
                preparation.AddRange(
                [
                    local.Load(),
                    new(OpCodes.Isinst, parameter),
                    typed.Store(),
                    local.Load(),
                    new(OpCodes.Brfalse, available),
                    typed.Load(),
                    new(OpCodes.Brfalse, fallback),
                    new CodeInstruction(OpCodes.Nop).WithLabels(available),
                ]);
                handlerInputs[i] = typed;
            }

            preparation.AddRange(handlerInputs.Select(static local => local.Load()));
            preparation.Add(HarmonyIl.Call(tryHandle));
            preparation.Add(new(OpCodes.Brtrue, handled));
            var loads = locals.Select(static local => local.Load()).ToArray();
            if (loads.Length > 0)
            {
                loads[0].labels.Add(fallback);
                preparation.AddRange(loads);
            }

            var resume = new CodeInstruction(OpCodes.Nop).WithLabels(handled);
            resume.blocks.AddRange(call.blocks.Where(static block =>
                block.blockType == ExceptionBlockType.EndExceptionBlock));
            call.blocks.RemoveAll(static block => block.blockType == ExceptionBlockType.EndExceptionBlock);
            InsertAfter(match, [resume]);
            InsertBefore(match, preparation, moveLabelsAndBlocksToInserted: true);
        }

        /// <summary>
        ///     <para xml:lang="en">Finds one compatible void call and adds a handler with the original call as fallback.</para>
        ///     <para xml:lang="zh-CN">查找唯一兼容的无返回值调用并添加处理函数，保留现有调用作为回退。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">The operation used in match diagnostics.</para>
        ///     <para xml:lang="zh-CN">匹配诊断中使用的操作名称。</para>
        /// </param>
        /// <param name="generator">
        ///     <para xml:lang="en">The IL generator for the method being rewritten.</para>
        ///     <para xml:lang="zh-CN">正在改写的方法所用的 IL 生成器。</para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">The logical void call to match.</para>
        ///     <para xml:lang="zh-CN">要匹配的逻辑无返回值调用。</para>
        /// </param>
        /// <param name="tryHandle">
        ///     <para xml:lang="en">The static <c>bool</c> handler called before the original call.</para>
        ///     <para xml:lang="zh-CN">在现有调用之前调用的静态 <c>bool</c> 处理函数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing the match and insertion, or a report with no insertion on ambiguity.</para>
        ///     <para xml:lang="zh-CN">描述匹配与插入结果的报告。匹配有歧义时，报告中没有插入结果。</para>
        /// </returns>
        public HarmonyIlRewriteReport GuardVoidCall(
            string operation, ILGenerator generator, MethodInfo target, MethodInfo tryHandle)
        {
            ArgumentNullException.ThrowIfNull(generator);
            ArgumentNullException.ThrowIfNull(tryHandle);
            var before = _code.Count;
            var matches = FindCompatibleVoidCalls(target, operation);
            var indexes = matches.Items.Select(static match => match.Index).ToArray();
            if (matches.Count != 1)
                return new(operation, matches.Count, 0, before, before, MatchedIndexes: indexes);

            InsertCallGuard(matches.First(), generator, tryHandle);
            return new(operation, 1, 1, before, _code.Count, MatchedIndexes: indexes, AppliedIndexes: indexes);
        }

        private static Type[] GetVoidCallInputs(MethodInfo method)
        {
            ArgumentNullException.ThrowIfNull(method);
            var parameters = method.GetParameters().Select(static parameter => parameter.ParameterType).ToArray();
            if (method.ReturnType != typeof(void) || method.ContainsGenericParameters ||
                method.CallingConvention.HasFlag(CallingConventions.VarArgs) ||
                method is { IsStatic: false, DeclaringType: not { IsValueType: false } } ||
                parameters.Any(static type => type.IsByRef || type.IsPointer || type.IsFunctionPointer))
                throw new ArgumentException("Expected a closed void call with by-value managed inputs.",
                    nameof(method));

            return method.IsStatic ? parameters : [method.DeclaringType!, .. parameters];
        }

        private static bool CanPass(Type source, Type destination)
        {
            return source == destination ||
                   (!source.IsValueType && !destination.IsValueType && !source.IsByRef && !destination.IsByRef &&
                    !source.IsPointer && !destination.IsPointer &&
                    !source.IsFunctionPointer && !destination.IsFunctionPointer &&
                    destination.IsAssignableFrom(source));
        }

        /// <summary>
        ///     <para xml:lang="en">Finds the first field access instruction for a field.</para>
        ///     <para xml:lang="zh-CN">查找指定字段的第一条字段访问指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Target field to match, or <see langword="null" /> to match nothing.</para>
        ///     <para xml:lang="zh-CN">要匹配的目标字段；为 <see langword="null" /> 时不匹配任何指令。</para>
        /// </param>
        /// <param name="match">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the matched field-access instruction span;
        ///         otherwise, <see langword="default" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收匹配的字段访问指令区间；否则为默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a matching field-access instruction was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到匹配的字段访问指令时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryFindFieldAccess(FieldInfo? field, out HarmonyIlMatch match)
        {
            return TryFindFirst(HarmonyIl.IsFieldAccess(field), out match);
        }

        private bool TryGetLocalLoad(CodeInstruction instruction, out HarmonyIlLocalRef local)
        {
            return HarmonyIl.TryGetLocalLoad(instruction, out local) && TryEnrichLocal(ref local);
        }

        private bool TryGetLocalStore(CodeInstruction instruction, out HarmonyIlLocalRef local)
        {
            return HarmonyIl.TryGetLocalStore(instruction, out local) && TryEnrichLocal(ref local);
        }

        private bool TryEnrichLocal(ref HarmonyIlLocalRef local)
        {
            if (local.LocalType != null || Context?.TryGetLocalType(local.Index, out var localType) != true)
                return true;

            local = local with { LocalType = localType };
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts instructions immediately before a matched span.</para>
        ///     <para xml:lang="zh-CN">在已匹配区间前插入指令。</para>
        /// </summary>
        /// <param name="match">
        ///     <para xml:lang="en">Matched span immediately after the insertion point.</para>
        ///     <para xml:lang="zh-CN">位于插入点紧后方的已匹配区间。</para>
        /// </param>
        /// <param name="instructions">
        ///     <para xml:lang="en">Instructions to insert.</para>
        ///     <para xml:lang="zh-CN">要插入的指令序列。</para>
        /// </param>
        /// <param name="moveLabelsAndBlocksToInserted">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, moves labels and exception blocks from the first instruction of
        ///         <paramref name="match" /> onto the first inserted instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，将 <paramref name="match" /> 第一条指令上的标签与异常块迁移到第一条插入指令上。</para>
        /// </param>
        public void InsertBefore(
            HarmonyIlMatch match,
            IEnumerable<CodeInstruction> instructions,
            bool moveLabelsAndBlocksToInserted = false)
        {
            ValidateMatch(match);
            InsertAt(match.Index, instructions, moveLabelsAndBlocksToInserted ? _code[match.Index] : null);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts instructions immediately after a matched span.</para>
        ///     <para xml:lang="zh-CN">在已匹配区间后插入指令。</para>
        /// </summary>
        /// <param name="match">
        ///     <para xml:lang="en">Matched span immediately before the insertion point.</para>
        ///     <para xml:lang="zh-CN">位于插入点紧前方的已匹配区间。</para>
        /// </param>
        /// <param name="instructions">
        ///     <para xml:lang="en">Instructions to insert.</para>
        ///     <para xml:lang="zh-CN">要插入的指令序列。</para>
        /// </param>
        public void InsertAfter(HarmonyIlMatch match, IEnumerable<CodeInstruction> instructions)
        {
            ValidateMatch(match);
            InsertAt(match.EndExclusive, instructions, null);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts before the first matched pattern and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">在第一个匹配模式前插入并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="instructions">
        ///     <para xml:lang="en">Instructions to insert before the first matched span.</para>
        ///     <para xml:lang="zh-CN">要插入到第一个匹配区间之前的指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present.</para>
        ///     <para xml:lang="zh-CN">用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <param name="moveLabelsAndBlocksToInserted">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, moves labels and exception blocks from the first matched instruction onto
        ///         the first inserted instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，将第一条匹配指令上的标签与异常块迁移到第一条插入指令上。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing the matched sites and whether the insertion was applied.</para>
        ///     <para xml:lang="zh-CN">描述匹配站点及是否应用插入的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport TryInsertBeforeFirst(
            string operation,
            HarmonyIlPattern pattern,
            IEnumerable<CodeInstruction> instructions,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null,
            bool moveLabelsAndBlocksToInserted = false)
        {
            return TryInsertAroundFirst(
                operation,
                pattern,
                instructions,
                false,
                alreadySatisfied,
                moveLabelsAndBlocksToInserted);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts after the first matched pattern and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">在第一个匹配模式后插入并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="instructions">
        ///     <para xml:lang="en">Instructions to insert after the first matched span.</para>
        ///     <para xml:lang="zh-CN">要插入到第一个匹配区间之后的指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present.</para>
        ///     <para xml:lang="zh-CN">用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing the matched sites and whether the insertion was applied.</para>
        ///     <para xml:lang="zh-CN">描述匹配站点及是否应用插入的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport TryInsertAfterFirst(
            string operation,
            HarmonyIlPattern pattern,
            IEnumerable<CodeInstruction> instructions,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            return TryInsertAroundFirst(operation, pattern, instructions, true, alreadySatisfied);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts before every matched pattern in reverse order and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">按逆序在每个匹配模式前插入指令并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="instructions">
        ///     <para xml:lang="en">Template instructions cloned and inserted before each matched span.</para>
        ///     <para xml:lang="zh-CN">克隆并插入到每个匹配区间之前的模板指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present.</para>
        ///     <para xml:lang="zh-CN">用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <param name="moveLabelsAndBlocksToInserted">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, moves labels and exception blocks from each matched span's first
        ///         instruction onto the first inserted instruction at that site.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，将每个匹配区间首条指令上的标签与异常块迁移到该处的第一条插入指令上。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing all matched and inserted sites.</para>
        ///     <para xml:lang="zh-CN">描述所有匹配与插入站点的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport TryInsertBeforeAll(
            string operation,
            HarmonyIlPattern pattern,
            IEnumerable<CodeInstruction> instructions,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null,
            bool moveLabelsAndBlocksToInserted = false)
        {
            return TryInsertAroundAll(
                operation,
                pattern,
                instructions,
                false,
                alreadySatisfied,
                moveLabelsAndBlocksToInserted);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts after every matched pattern in reverse order and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">按逆序在每个匹配模式后插入指令并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="pattern">
        ///     <para xml:lang="en">Sequential IL pattern to locate.</para>
        ///     <para xml:lang="zh-CN">要定位的顺序 IL 模式。</para>
        /// </param>
        /// <param name="instructions">
        ///     <para xml:lang="en">Template instructions cloned and inserted after each matched span.</para>
        ///     <para xml:lang="zh-CN">克隆并插入到每个匹配区间之后的模板指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present.</para>
        ///     <para xml:lang="zh-CN">用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing all matched and inserted sites.</para>
        ///     <para xml:lang="zh-CN">描述所有匹配与插入站点的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport TryInsertAfterAll(
            string operation,
            HarmonyIlPattern pattern,
            IEnumerable<CodeInstruction> instructions,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            return TryInsertAroundAll(operation, pattern, instructions, true, alreadySatisfied);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Inserts an entry-point early-return guard at instruction #0 while keeping existing labels and exception
        ///         blocks on the original first instruction. When <paramref name="loadCondition" /> evaluates to
        ///         <see langword="true" />, executes <paramref name="loadReturnValue" /> (if provided) and returns
        ///         immediately.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在指令 #0 处插入入口早返回守卫，同时保留原首条指令上的标签与异常块。当
        ///         <paramref name="loadCondition" /> 求值为 <see langword="true" /> 时，执行 <paramref name="loadReturnValue" />（若提供）
        ///         并立即返回。
        ///     </para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="generator">
        ///     <para xml:lang="en">IL generator used to define the branch label into the original method body.</para>
        ///     <para xml:lang="zh-CN">用于定义跳转至原方法体标签的 IL 生成器。</para>
        /// </param>
        /// <param name="loadCondition">
        ///     <para xml:lang="en">Instructions that push a boolean condition onto the evaluation stack.</para>
        ///     <para xml:lang="zh-CN">将布尔条件压入求值栈的指令序列。</para>
        /// </param>
        /// <param name="loadReturnValue">
        ///     <para xml:lang="en">Optional instructions that push the early return value for non-void methods, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">非 void 方法用于压入早返回值的可选指令序列，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the early-return guard is already present.</para>
        ///     <para xml:lang="zh-CN">用于检测早返回守卫是否已经存在的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing whether the entry-point guard was inserted.</para>
        ///     <para xml:lang="zh-CN">描述是否插入了入口守卫的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport TryInsertEntryEarlyReturn(
            string operation,
            ILGenerator generator,
            IEnumerable<CodeInstruction> loadCondition,
            IEnumerable<CodeInstruction>? loadReturnValue = null,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(generator);
            ArgumentNullException.ThrowIfNull(loadCondition);

            var before = _code.Count;
            if (before == 0 || alreadySatisfied?.Invoke(_code) == true)
                return new(operation, 0, 0, before, before, before > 0);

            var continueLabel = generator.DefineLabel();
            var guard = new List<CodeInstruction>(loadCondition) { new(OpCodes.Brfalse, continueLabel) };
            if (loadReturnValue != null)
                guard.AddRange(loadReturnValue);
            guard.Add(new(OpCodes.Ret));

            // Keep both labels and exception blocks on the original first instruction so
            // any internal back-edge to instruction #0 stays inside its original try region.
            _code.InsertRange(0, guard);
            _code[guard.Count].labels.Add(continueLabel);
            return new(operation, 1, 1, before, _code.Count, MatchedIndexes: [0], AppliedIndexes: [0]);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Wraps a verified self-contained control-flow span with a conditional skip branch. When
        ///         <paramref name="loadSkipCondition" /> evaluates to <see langword="true" />, execution jumps to the
        ///         instruction immediately after <paramref name="span" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为已验证的自包含控制流区间包裹条件跳过分支。当 <paramref name="loadSkipCondition" /> 求值为
        ///         <see langword="true" /> 时，执行直接跳转到 <paramref name="span" /> 之后的第一条指令。
        ///     </para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="span">
        ///     <para xml:lang="en">Self-contained instruction span to guard.</para>
        ///     <para xml:lang="zh-CN">要包裹守卫的自包含指令区间。</para>
        /// </param>
        /// <param name="generator">
        ///     <para xml:lang="en">IL generator used to define the skip target label.</para>
        ///     <para xml:lang="zh-CN">用于定义跳过目标标签的 IL 生成器。</para>
        /// </param>
        /// <param name="loadSkipCondition">
        ///     <para xml:lang="en">Instructions that push a boolean skip condition onto the evaluation stack.</para>
        ///     <para xml:lang="zh-CN">将布尔跳过条件压入求值栈的指令序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report indicating whether the skip guard was applied.</para>
        ///     <para xml:lang="zh-CN">指示是否应用跳过守卫的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport TryGuardSpan(
            string operation,
            HarmonyIlMatch span,
            ILGenerator generator,
            IEnumerable<CodeInstruction> loadSkipCondition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(generator);
            ArgumentNullException.ThrowIfNull(loadSkipCondition);

            var before = _code.Count;
            if (!HarmonyIlValidation.CanGuardSpan(_code, span, out _))
                return NewReport(operation, [], [], before, null);

            var afterLabel = generator.DefineLabel();
            var guard = new List<CodeInstruction>(loadSkipCondition) { new(OpCodes.Brtrue, afterLabel) };
            _code[span.EndExclusive].labels.Add(afterLabel);
            // Move only labels onto the guard so any exception block starting at span.Index
            // stays bound to the guarded span rather than wrapping the skip branch.
            MoveLabelsToFirst(_code[span.Index], guard);
            _code.InsertRange(span.Index, guard);
            return new(operation, 1, 1, before, _code.Count, MatchedIndexes: [span.Index],
                AppliedIndexes: [span.Index]);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces a self-contained control-flow region (such as a loop or balanced <c>try</c>/<c>finally</c>
        ///         block) after verifying no external branches enter its interior and no exception blocks cross its
        ///         boundary.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在验证不存在外部跳转进入区间内部且不存在跨边界异常块后，替换自包含控制流区间（如循环或配对
        ///         <c>try</c>/<c>finally</c> 块）。
        ///     </para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="region">
        ///     <para xml:lang="en">Self-contained control-flow region to replace.</para>
        ///     <para xml:lang="zh-CN">要替换的自包含控制流区间。</para>
        /// </param>
        /// <param name="replacement">
        ///     <para xml:lang="en">Replacement instructions substituted for <paramref name="region" />.</para>
        ///     <para xml:lang="zh-CN">用于替代 <paramref name="region" /> 的替换指令序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report indicating whether the region replacement succeeded.</para>
        ///     <para xml:lang="zh-CN">指示区间替换是否成功的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport TryReplaceControlFlowRegion(
            string operation,
            HarmonyIlMatch region,
            IEnumerable<CodeInstruction> replacement)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(replacement);

            var before = _code.Count;
            if (!HarmonyIlValidation.CanReplaceControlFlowRegion(_code, region, out _))
                return NewReport(operation, [], [], before, null);

            var replacements = replacement.ToList();
            if (replacements.Count > 0)
            {
                // All exception blocks on region.Index are verified to be closed inside the
                // replaced region, so migrate only entry labels onto the replacement.
                MoveLabelsToFirst(_code[region.Index], replacements);
            }
            else if (_code[region.Index].labels.Count > 0)
            {
                return NewReport(operation, [], [], before, null);
            }

            _code.RemoveRange(region.Index, region.Length);
            _code.InsertRange(region.Index, replacements);
            return new(operation, 1, 1, before, _code.Count, MatchedIndexes: [region.Index],
                AppliedIndexes: [region.Index]);
        }

        private static void MoveLabelsToFirst(CodeInstruction source, List<CodeInstruction> targets)
        {
            if (targets.Count == 0 || source.labels.Count == 0)
                return;

            targets[0].labels.AddRange(source.labels);
            source.labels.Clear();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces a matched span with new instructions. For a non-empty replacement, labels and exception
        ///         blocks on the first replaced instruction move to the first replacement instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用新指令替换已匹配区间。替换指令非空时，第一条被替换指令上的标签和异常块会转移到
        ///         第一条替换指令。
        ///     </para>
        /// </summary>
        /// <param name="match">
        ///     <para xml:lang="en">The non-empty span to replace.</para>
        ///     <para xml:lang="zh-CN">要替换的非空区间。</para>
        /// </param>
        /// <param name="replacement">
        ///     <para xml:lang="en">The replacement instructions.</para>
        ///     <para xml:lang="zh-CN">替换指令。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="replacement" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="replacement" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="match" /> is outside the current instruction list or is empty.</para>
        ///     <para xml:lang="zh-CN"><paramref name="match" /> 超出当前指令列表范围或为空。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         The span contains control-flow metadata that cannot be preserved, or an empty replacement would
        ///         remove metadata from its first instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         区间包含无法保留的控制流元数据，或空替换会移除其第一条指令上的元数据。
        ///     </para>
        /// </exception>
        public void Replace(HarmonyIlMatch match, IEnumerable<CodeInstruction> replacement)
        {
            ValidateMatch(match);
            ArgumentNullException.ThrowIfNull(replacement);
            EnsureSafeToReplace(match);

            var replacements = replacement.ToList();
            // The empty and non-empty replacement paths perform different ordered side effects.
            // ReSharper disable once ConvertIfStatementToSwitchStatement
            if (replacements.Count == 0 && HarmonyIl.HasMetadata(_code[match.Index]))
                throw new InvalidOperationException(
                    "Cannot remove a replacement span whose first instruction has labels or exception blocks.");

            if (replacements.Count > 0)
                HarmonyIl.MoveMetadataToFirst(_code[match.Index], replacements);

            _code.RemoveRange(match.Index, match.Length);
            _code.InsertRange(match.Index, replacements);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces the first span matched by <paramref name="pattern" /> and reports the rewrite result.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         替换 <paramref name="pattern" /> 匹配的第一个区间，并报告改写结果。
        ///     </para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">The operation name recorded in the report.</para>
        ///     <para xml:lang="zh-CN">记录在报告中的操作名称。</para>
        /// </param>
        /// <param name="pattern">
        ///     <para xml:lang="en">The pattern used to find replacement spans.</para>
        ///     <para xml:lang="zh-CN">用于查找替换区间的模式。</para>
        /// </param>
        /// <param name="replacement">
        ///     <para xml:lang="en">The instructions used to replace the first matching span.</para>
        ///     <para xml:lang="zh-CN">用于替换第一个匹配区间的指令。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">An optional predicate that detects an already-applied rewrite.</para>
        ///     <para xml:lang="zh-CN">用于检测改写是否已经应用的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing the matches and whether a replacement was applied.</para>
        ///     <para xml:lang="zh-CN">描述匹配情况及是否应用替换的报告。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="operation" /> is empty or consists only of white-space characters.</para>
        ///     <para xml:lang="zh-CN"><paramref name="operation" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="operation" /> or <paramref name="pattern" /> is <see langword="null" />, or a match
        ///         is found and <paramref name="replacement" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="operation" /> 或 <paramref name="pattern" /> 为 <see langword="null" />，
        ///         或找到匹配项时 <paramref name="replacement" /> 为 <see langword="null" />。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         The matched span contains control-flow metadata that cannot be preserved, or an empty replacement
        ///         would remove metadata from its first instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         匹配区间包含无法保留的控制流元数据，或空替换会移除其第一条指令上的元数据。
        ///     </para>
        /// </exception>
        public HarmonyIlRewriteReport TryReplaceFirst(
            string operation,
            HarmonyIlPattern pattern,
            IEnumerable<CodeInstruction> replacement,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(pattern);

            var before = _code.Count;
            if (alreadySatisfied?.Invoke(_code) == true)
                return new(operation, 0, 0, before, before, true);

            var found = pattern.FindAll(_code);
            if (found.Count == 0)
                return NewReport(operation, [], [], before, alreadySatisfied);

            var match = found[0];
            Replace(match, replacement);
            return new(operation, found.Count, 1, before, _code.Count, MatchedIndexes: MatchIndexes(found),
                AppliedIndexes: [match.Index]);
        }

        /// <summary>
        ///     <para xml:lang="en">Replaces every instruction whose site predicate matches.</para>
        ///     <para xml:lang="zh-CN">替换每个满足站点谓词的指令。</para>
        /// </summary>
        /// <param name="isMatch">
        ///     <para xml:lang="en">Predicate receiving the instruction list and current index to test whether to replace that site.</para>
        ///     <para xml:lang="zh-CN">接收指令列表与当前索引以判断是否替换该站点的谓词。</para>
        /// </param>
        /// <param name="buildReplacement">
        ///     <para xml:lang="en">Factory producing replacement instructions for each matched site; returning an empty list leaves the site unchanged.</para>
        ///     <para xml:lang="zh-CN">为每个匹配站点生成替换指令的工厂；返回空列表时保持该站点不变。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Number of sites that were replaced.</para>
        ///     <para xml:lang="zh-CN">实际完成替换的站点数量。</para>
        /// </returns>
        public int ReplaceEach(
            Func<IReadOnlyList<CodeInstruction>, int, bool> isMatch,
            Func<IReadOnlyList<CodeInstruction>, int, IReadOnlyList<CodeInstruction>> buildReplacement)
        {
            return ReplaceEach("Harmony IL replace-each", isMatch, buildReplacement).Applied;
        }

        /// <summary>
        ///     <para xml:lang="en">Replaces every instruction whose site predicate matches and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">替换每个满足站点谓词的指令并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="isMatch">
        ///     <para xml:lang="en">Predicate receiving the instruction list and current index to test whether to replace that site.</para>
        ///     <para xml:lang="zh-CN">接收指令列表与当前索引以判断是否替换该站点的谓词。</para>
        /// </param>
        /// <param name="buildReplacement">
        ///     <para xml:lang="en">Factory producing replacement instructions for each matched site; returning an empty list leaves the site unchanged.</para>
        ///     <para xml:lang="zh-CN">为每个匹配站点生成替换指令的工厂；返回空列表时保持该站点不变。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present when no sites were applied.</para>
        ///     <para xml:lang="zh-CN">在未应用任何站点时用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing all matched and replaced sites.</para>
        ///     <para xml:lang="zh-CN">描述所有匹配与替换站点的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport ReplaceEach(
            string operation,
            Func<IReadOnlyList<CodeInstruction>, int, bool> isMatch,
            Func<IReadOnlyList<CodeInstruction>, int, IReadOnlyList<CodeInstruction>> buildReplacement,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(isMatch);
            ArgumentNullException.ThrowIfNull(buildReplacement);

            var before = _code.Count;
            var matchedIndexes = new List<int>();
            var appliedIndexes = new List<int>();
            for (var i = 0; i < _code.Count; i++)
            {
                if (!isMatch(_code, i))
                    continue;

                matchedIndexes.Add(i);
                var replacement = buildReplacement(_code, i).ToList();
                if (replacement.Count == 0)
                    continue;

                appliedIndexes.Add(i);
                HarmonyIl.MoveMetadataToFirst(_code[i], replacement);
                _code.RemoveAt(i);
                _code.InsertRange(i, replacement);
                i += replacement.Count - 1;
            }

            return NewReport(operation, matchedIndexes, appliedIndexes, before, alreadySatisfied);
        }

        /// <summary>
        ///     <para xml:lang="en">Redirects <c>call</c> and <c>callvirt</c> instructions using <paramref name="resolveReplacement" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="resolveReplacement" /> 重定向 <c>call</c> 与 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="resolveReplacement">
        ///     <para xml:lang="en">
        ///         Resolver returning the replacement <see cref="MethodInfo" /> for a called method, or
        ///         <see langword="null" /> to leave the call unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">为被调用方法返回替换 <see cref="MethodInfo" /> 的解析器；返回 <see langword="null" /> 时保持原调用不变。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Number of call sites redirected.</para>
        ///     <para xml:lang="zh-CN">被重定向的调用站点数量。</para>
        /// </returns>
        public int RedirectCalls(Func<MethodInfo, MethodInfo?> resolveReplacement)
        {
            return RedirectCalls("Harmony IL redirect-calls", resolveReplacement).Applied;
        }

        /// <summary>
        ///     <para xml:lang="en">Redirects <c>call</c> and <c>callvirt</c> instructions and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">重定向 <c>call</c> 与 <c>callvirt</c> 指令并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="resolveReplacement">
        ///     <para xml:lang="en">
        ///         Resolver returning the replacement <see cref="MethodInfo" /> for a called method, or
        ///         <see langword="null" /> to leave the call unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">为被调用方法返回替换 <see cref="MethodInfo" /> 的解析器；返回 <see langword="null" /> 时保持原调用不变。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the redirection is already present when no sites were applied.</para>
        ///     <para xml:lang="zh-CN">在未应用任何站点时用于检测重定向是否已经存在的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing all redirected call sites.</para>
        ///     <para xml:lang="zh-CN">描述所有被重定向调用站点的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport RedirectCalls(
            string operation,
            Func<MethodInfo, MethodInfo?> resolveReplacement,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(resolveReplacement);

            var before = _code.Count;
            var matchedIndexes = new List<int>();
            var appliedIndexes = new List<int>();
            for (var i = 0; i < _code.Count; i++)
            {
                var instruction = _code[i];
                if (instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt)
                    continue;
                if (instruction.operand is not MethodInfo called)
                    continue;

                var replacement = resolveReplacement(called);
                if (replacement == null)
                    continue;

                matchedIndexes.Add(i);
                appliedIndexes.Add(i);
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }

            return NewReport(operation, matchedIndexes, appliedIndexes, before, alreadySatisfied);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts instructions before the first <see cref="OpCodes.Ret" /> instruction.</para>
        ///     <para xml:lang="zh-CN">在第一条 <see cref="OpCodes.Ret" /> 指令前插入指令。</para>
        /// </summary>
        /// <param name="prefix">
        ///     <para xml:lang="en">Instructions to insert before the return instruction.</para>
        ///     <para xml:lang="zh-CN">要插入到返回指令之前的指令序列。</para>
        /// </param>
        /// <param name="moveLabelsAndBlocksToInserted">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, moves labels and exception blocks from the return instruction onto the
        ///         first inserted instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，将返回指令上的标签与异常块迁移到第一条插入指令上。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the insertion was applied; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">应用了插入时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryInsertBeforeFirstRet(
            IReadOnlyList<CodeInstruction> prefix,
            bool moveLabelsAndBlocksToInserted = false)
        {
            return InsertBeforeFirstRet(
                "Harmony IL insert-before-ret",
                prefix,
                moveLabelsAndBlocksToInserted: moveLabelsAndBlocksToInserted).Applied > 0;
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts instructions before the first <see cref="OpCodes.Ret" /> instruction and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">在第一条 <see cref="OpCodes.Ret" /> 指令前插入指令并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Instructions to insert before the first return instruction.</para>
        ///     <para xml:lang="zh-CN">要插入到第一条返回指令之前的指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present when no insertion was applied.</para>
        ///     <para xml:lang="zh-CN">在未应用插入时用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <param name="moveLabelsAndBlocksToInserted">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, moves labels and exception blocks from the return instruction onto the
        ///         first inserted instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，将返回指令上的标签与异常块迁移到第一条插入指令上。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing the return site and whether the insertion was applied.</para>
        ///     <para xml:lang="zh-CN">描述返回站点及是否应用插入的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport InsertBeforeFirstRet(
            string operation,
            IReadOnlyList<CodeInstruction> prefix,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null,
            bool moveLabelsAndBlocksToInserted = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(prefix);

            var before = _code.Count;
            if (prefix.Count == 0)
                return NewReport(operation, [], [], before, alreadySatisfied);

            var matchedIndexes = new List<int>();
            for (var i = 0; i < _code.Count; i++)
            {
                if (_code[i].opcode != OpCodes.Ret)
                    continue;

                matchedIndexes.Add(i);
                InsertAt(i, prefix, moveLabelsAndBlocksToInserted ? _code[i] : null);
                return new(operation, matchedIndexes.Count, 1, before, _code.Count,
                    MatchedIndexes: matchedIndexes, AppliedIndexes: [i]);
            }

            return NewReport(operation, matchedIndexes, [], before, alreadySatisfied);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts instructions before every <see cref="OpCodes.Ret" /> instruction and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">在每条 <see cref="OpCodes.Ret" /> 指令前插入指令并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Template instructions cloned and inserted before each return instruction.</para>
        ///     <para xml:lang="zh-CN">克隆并插入到每条返回指令之前的模板指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present when no insertion was applied.</para>
        ///     <para xml:lang="zh-CN">在未应用插入时用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <param name="moveLabelsAndBlocksToInserted">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, moves labels and exception blocks from each return instruction onto the
        ///         first inserted instruction at that site.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，将每条返回指令上的标签与异常块迁移到该处第一条插入指令上。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing all matched and inserted return sites.</para>
        ///     <para xml:lang="zh-CN">描述所有匹配与插入返回站点的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport InsertBeforeEachRet(
            string operation,
            IReadOnlyList<CodeInstruction> prefix,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null,
            bool moveLabelsAndBlocksToInserted = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(prefix);

            var before = _code.Count;
            if (prefix.Count == 0)
                return NewReport(operation, [], [], before, alreadySatisfied);

            var matchedIndexes = new List<int>();
            var appliedIndexes = new List<int>();
            for (var i = 0; i < _code.Count; i++)
            {
                if (_code[i].opcode != OpCodes.Ret)
                    continue;

                matchedIndexes.Add(i);
                appliedIndexes.Add(i);
                InsertAt(i, HarmonyIl.CloneAll(prefix), moveLabelsAndBlocksToInserted ? _code[i] : null);
                i += prefix.Count;
            }

            return NewReport(operation, matchedIndexes, appliedIndexes, before, alreadySatisfied);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts instructions before the last <see cref="OpCodes.Ret" /> instruction and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">在最后一条 <see cref="OpCodes.Ret" /> 指令前插入指令并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Instructions to insert before the last return instruction.</para>
        ///     <para xml:lang="zh-CN">要插入到最后一条返回指令之前的指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present when no insertion was applied.</para>
        ///     <para xml:lang="zh-CN">在未应用插入时用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <param name="moveLabelsAndBlocksToInserted">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, moves labels and exception blocks from the last return instruction onto
        ///         the first inserted instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，将最后一条返回指令上的标签与异常块迁移到第一条插入指令上。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing all return sites and whether the insertion was applied.</para>
        ///     <para xml:lang="zh-CN">描述所有返回站点及是否应用插入的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport InsertBeforeLastRet(
            string operation,
            IReadOnlyList<CodeInstruction> prefix,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null,
            bool moveLabelsAndBlocksToInserted = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(prefix);

            var before = _code.Count;
            if (prefix.Count == 0)
                return NewReport(operation, [], [], before, alreadySatisfied);

            var matchedIndexes = FindAll(HarmonyIl.IsRet(), operation).Items.Select(static match => match.Index)
                .ToList();
            if (matchedIndexes.Count == 0)
                return NewReport(operation, matchedIndexes, [], before, alreadySatisfied);

            var index = matchedIndexes[^1];
            InsertAt(index, prefix, moveLabelsAndBlocksToInserted ? _code[index] : null);
            return new(operation, matchedIndexes.Count, 1, before, _code.Count,
                MatchedIndexes: matchedIndexes, AppliedIndexes: [index]);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts instructions before the only <see cref="OpCodes.Ret" /> instruction and returns a rewrite report.</para>
        ///     <para xml:lang="zh-CN">在唯一一条 <see cref="OpCodes.Ret" /> 指令前插入指令并返回改写报告。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Instructions to insert before the single return instruction.</para>
        ///     <para xml:lang="zh-CN">要插入到唯一返回指令之前的指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present when <paramref name="prefix" /> is empty.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="prefix" /> 为空时用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <param name="moveLabelsAndBlocksToInserted">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, moves labels and exception blocks from the return instruction onto the
        ///         first inserted instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，将返回指令上的标签与异常块迁移到第一条插入指令上。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing the insertion before the single return site.</para>
        ///     <para xml:lang="zh-CN">描述在唯一返回点之前插入结果的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport InsertBeforeSingleRet(
            string operation,
            IReadOnlyList<CodeInstruction> prefix,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null,
            bool moveLabelsAndBlocksToInserted = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(prefix);

            var before = _code.Count;
            if (prefix.Count == 0)
                return NewReport(operation, [], [], before, alreadySatisfied);

            var retMatches = FindAll(HarmonyIl.IsRet(), operation);
            var ret = retMatches.RequireSingle();
            InsertAt(ret.Index, prefix, moveLabelsAndBlocksToInserted ? _code[ret.Index] : null);
            return new(operation, retMatches.Count, 1, before, _code.Count,
                MatchedIndexes: [.. retMatches.Items.Select(static match => match.Index)],
                AppliedIndexes: [ret.Index]);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts instructions before the first <c>call</c> or <c>callvirt</c> to <paramref name="method" />.</para>
        ///     <para xml:lang="zh-CN">在第一次以 <c>call</c> 或 <c>callvirt</c> 调用 <paramref name="method" /> 前插入指令。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="method">
        ///     <para xml:lang="en">Target method whose first call site is matched.</para>
        ///     <para xml:lang="zh-CN">要匹配首次调用站点的目标方法。</para>
        /// </param>
        /// <param name="instructions">
        ///     <para xml:lang="en">Instructions to insert before the matched call.</para>
        ///     <para xml:lang="zh-CN">要插入到匹配调用之前的指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present.</para>
        ///     <para xml:lang="zh-CN">用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <param name="moveLabelsAndBlocksToInserted">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, moves labels and exception blocks from the call instruction onto the first
        ///         inserted instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，将调用指令上的标签与异常块迁移到第一条插入指令上。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing the matched call sites and whether the insertion was applied.</para>
        ///     <para xml:lang="zh-CN">描述匹配调用站点及是否应用插入的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport InsertBeforeCall(
            string operation,
            MethodInfo method,
            IEnumerable<CodeInstruction> instructions,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null,
            bool moveLabelsAndBlocksToInserted = false)
        {
            ArgumentNullException.ThrowIfNull(method);
            return TryInsertBeforeFirst(operation, HarmonyIlPattern.Sequence(HarmonyIl.IsCall(method)), instructions,
                alreadySatisfied, moveLabelsAndBlocksToInserted);
        }

        /// <summary>
        ///     <para xml:lang="en">Inserts instructions after the first <c>call</c> or <c>callvirt</c> to <paramref name="method" />.</para>
        ///     <para xml:lang="zh-CN">在第一次以 <c>call</c> 或 <c>callvirt</c> 调用 <paramref name="method" /> 后插入指令。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="method">
        ///     <para xml:lang="en">Target method whose first call site is matched.</para>
        ///     <para xml:lang="zh-CN">要匹配首次调用站点的目标方法。</para>
        /// </param>
        /// <param name="instructions">
        ///     <para xml:lang="en">Instructions to insert after the matched call.</para>
        ///     <para xml:lang="zh-CN">要插入到匹配调用之后的指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the rewrite is already present.</para>
        ///     <para xml:lang="zh-CN">用于检测改写是否已经存在的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing the matched call sites and whether the insertion was applied.</para>
        ///     <para xml:lang="zh-CN">描述匹配调用站点及是否应用插入的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport InsertAfterCall(
            string operation,
            MethodInfo method,
            IEnumerable<CodeInstruction> instructions,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            ArgumentNullException.ThrowIfNull(method);
            return TryInsertAfterFirst(operation, HarmonyIlPattern.Sequence(HarmonyIl.IsCall(method)), instructions,
                alreadySatisfied);
        }

        /// <summary>
        ///     <para xml:lang="en">Replaces calls to one method with calls to another method.</para>
        ///     <para xml:lang="zh-CN">将一个方法调用替换为另一个方法调用。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="fromMethod">
        ///     <para xml:lang="en">Original called method to match.</para>
        ///     <para xml:lang="zh-CN">要匹配的原被调用方法。</para>
        /// </param>
        /// <param name="toMethod">
        ///     <para xml:lang="en">Replacement method invoked via <see cref="OpCodes.Call" />.</para>
        ///     <para xml:lang="zh-CN">改由 <see cref="OpCodes.Call" /> 调用的替换方法。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the replacement is already present when no sites were applied.</para>
        ///     <para xml:lang="zh-CN">在未应用任何站点时用于检测替换是否已经存在的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing all redirected call sites.</para>
        ///     <para xml:lang="zh-CN">描述所有被重定向调用站点的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport ReplaceCall(
            string operation,
            MethodInfo fromMethod,
            MethodInfo toMethod,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            ArgumentNullException.ThrowIfNull(fromMethod);
            ArgumentNullException.ThrowIfNull(toMethod);
            return RedirectCalls(operation, called => called == fromMethod ? toMethod : null, alreadySatisfied);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces every instruction that satisfies <paramref name="isMatch" /> with the supplied
        ///         replacement instructions.
        ///     </para>
        ///     <para xml:lang="zh-CN">将每条满足 <paramref name="isMatch" /> 的指令替换为指定指令。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="isMatch">
        ///     <para xml:lang="en">Predicate identifying instructions to replace.</para>
        ///     <para xml:lang="zh-CN">用于识别待替换指令的谓词。</para>
        /// </param>
        /// <param name="replacement">
        ///     <para xml:lang="en">Template instructions cloned for each replaced site.</para>
        ///     <para xml:lang="zh-CN">为每个替换站点克隆的模板指令序列。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the replacement is already present when no sites were applied.</para>
        ///     <para xml:lang="zh-CN">在未应用任何站点时用于检测替换是否已经存在的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing all matched and replaced sites.</para>
        ///     <para xml:lang="zh-CN">描述所有匹配与替换站点的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport ReplaceInstructions(
            string operation,
            Func<CodeInstruction, bool> isMatch,
            IEnumerable<CodeInstruction> replacement,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(isMatch);
            ArgumentNullException.ThrowIfNull(replacement);

            var template = replacement.ToList();
            return ReplaceEach(operation,
                (code, index) => isMatch(code[index]),
                (_, _) => HarmonyIl.CloneAll(template),
                alreadySatisfied);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces every instruction that satisfies <paramref name="isMatch" /> using a per-instruction
        ///         replacement builder.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用逐指令替换构造器替换每条满足 <paramref name="isMatch" /> 的指令。</para>
        /// </summary>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name recorded in the rewrite report.</para>
        ///     <para xml:lang="zh-CN">记录在改写报告中的操作名称。</para>
        /// </param>
        /// <param name="isMatch">
        ///     <para xml:lang="en">Predicate identifying instructions to replace.</para>
        ///     <para xml:lang="zh-CN">用于识别待替换指令的谓词。</para>
        /// </param>
        /// <param name="buildReplacement">
        ///     <para xml:lang="en">Factory producing replacement instructions for each matched instruction.</para>
        ///     <para xml:lang="zh-CN">为每条匹配指令生成替换指令的工厂函数。</para>
        /// </param>
        /// <param name="alreadySatisfied">
        ///     <para xml:lang="en">Optional predicate detecting whether the replacement is already present when no sites were applied.</para>
        ///     <para xml:lang="zh-CN">在未应用任何站点时用于检测替换是否已经存在的可选谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A report describing all matched and replaced sites.</para>
        ///     <para xml:lang="zh-CN">描述所有匹配与替换站点的改写报告。</para>
        /// </returns>
        public HarmonyIlRewriteReport ReplaceInstructions(
            string operation,
            Func<CodeInstruction, bool> isMatch,
            Func<CodeInstruction, IReadOnlyList<CodeInstruction>> buildReplacement,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(isMatch);
            ArgumentNullException.ThrowIfNull(buildReplacement);

            return ReplaceEach(operation,
                (code, index) => isMatch(code[index]),
                (code, index) => buildReplacement(code[index]),
                alreadySatisfied);
        }

        private HarmonyIlRewriteReport TryInsertAroundFirst(
            string operation,
            HarmonyIlPattern pattern,
            IEnumerable<CodeInstruction> instructions,
            bool insertAfter,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null,
            bool moveLabelsAndBlocksToInserted = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(pattern);

            var before = _code.Count;
            if (alreadySatisfied?.Invoke(_code) == true)
                return new(operation, 0, 0, before, before, true);

            var found = pattern.FindAll(_code);
            if (found.Count == 0)
                return NewReport(operation, [], [], before, alreadySatisfied);

            var match = found[0];
            if (insertAfter)
                InsertAfter(match, instructions);
            else
                InsertBefore(match, instructions, moveLabelsAndBlocksToInserted);

            return new(operation, found.Count, 1, before, _code.Count, MatchedIndexes: MatchIndexes(found),
                AppliedIndexes: [match.Index]);
        }

        private HarmonyIlRewriteReport TryInsertAroundAll(
            string operation,
            HarmonyIlPattern pattern,
            IEnumerable<CodeInstruction> instructions,
            bool insertAfter,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied = null,
            bool moveLabelsAndBlocksToInserted = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(pattern);
            ArgumentNullException.ThrowIfNull(instructions);

            var before = _code.Count;
            if (alreadySatisfied?.Invoke(_code) == true)
                return new(operation, 0, 0, before, before, true);

            var found = pattern.FindAll(_code);
            if (found.Count == 0)
                return NewReport(operation, [], [], before, alreadySatisfied);

            var template = instructions.ToList();
            var matchedIndexes = MatchIndexes(found);
            for (var i = found.Count - 1; i >= 0; i--)
            {
                var match = found[i];
                var cloned = HarmonyIl.CloneAll(template);
                if (insertAfter)
                    InsertAfter(match, cloned);
                else
                    InsertBefore(match, cloned, moveLabelsAndBlocksToInserted);
            }

            return new(operation, found.Count, found.Count, before, _code.Count,
                MatchedIndexes: matchedIndexes,
                AppliedIndexes: matchedIndexes);
        }

        private HarmonyIlRewriteReport NewReport(
            string operation,
            IReadOnlyList<int> matchedIndexes,
            IReadOnlyList<int> appliedIndexes,
            int before,
            Func<IReadOnlyList<CodeInstruction>, bool>? alreadySatisfied)
        {
            return new(
                operation,
                matchedIndexes.Count,
                appliedIndexes.Count,
                before,
                _code.Count,
                appliedIndexes.Count == 0 && alreadySatisfied?.Invoke(_code) == true,
                matchedIndexes,
                appliedIndexes);
        }

        private static int[] MatchIndexes(IReadOnlyList<HarmonyIlMatch> matches)
        {
            return [.. matches.Select(static match => match.Index)];
        }

        private void InsertAt(
            int index,
            IEnumerable<CodeInstruction> instructions,
            CodeInstruction? metadataSource)
        {
            ArgumentNullException.ThrowIfNull(instructions);
            if (index < 0 || index > _code.Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            var insertion = instructions.ToList();
            if (insertion.Count == 0)
                return;

            if (metadataSource != null)
                HarmonyIl.MoveEntryMetadataToFirst(metadataSource, insertion);

            _code.InsertRange(index, insertion);
        }

        private void ValidateMatch(HarmonyIlMatch match)
        {
            if (match.Index < 0 || match.Length <= 0 || match.EndExclusive > _code.Count)
                throw new ArgumentOutOfRangeException(nameof(match),
                    $"Invalid IL match span index={match.Index}, length={match.Length}, codeCount={_code.Count}.");
        }

        private void EnsureSafeToReplace(HarmonyIlMatch match)
        {
            if (HarmonyIlValidation.CanReplaceSpan(_code, match, out var reason))
                return;

            throw new InvalidOperationException(reason);
        }
    }
}
