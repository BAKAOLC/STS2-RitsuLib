using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace STS2RitsuLib.Utils.HarmonyIl
{
    /// <summary>
    ///     <para xml:lang="en">A local variable reference decoded from Harmony IL.</para>
    ///     <para xml:lang="zh-CN">从 Harmony IL 解码出的本地变量引用。</para>
    /// </summary>
    /// <param name="Index">
    ///     <para xml:lang="en">Zero-based local variable slot index within the method body.</para>
    ///     <para xml:lang="zh-CN">方法体中从零开始的本地变量槽位索引。</para>
    /// </param>
    /// <param name="Builder">
    ///     <para xml:lang="en">
    ///         Optional <see cref="LocalBuilder" /> associated with this local when declared via an
    ///         <see cref="ILGenerator" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">通过 <see cref="ILGenerator" /> 声明时关联的可选 <see cref="LocalBuilder" />。</para>
    /// </param>
    /// <param name="LocalType">
    ///     <para xml:lang="en">Known CLR type of the local variable, or <see langword="null" /> when unavailable.</para>
    ///     <para xml:lang="zh-CN">已知的本地变量 CLR 类型；不可用时为 <see langword="null" />。</para>
    /// </param>
    public readonly record struct HarmonyIlLocalRef(int Index, LocalBuilder? Builder = null, Type? LocalType = null)
    {
        /// <summary>
        ///     <para xml:lang="en"><see langword="true" /> when <see cref="LocalType" /> is known; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">已知 <see cref="LocalType" /> 时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </summary>
        public bool HasKnownType => LocalType != null;

        /// <summary>
        ///     <para xml:lang="en">Creates a load instruction for this local.</para>
        ///     <para xml:lang="zh-CN">为此本地变量创建读取指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="CodeInstruction" /> that loads this local onto the evaluation stack.</para>
        ///     <para xml:lang="zh-CN">用于将该本地变量加载到求值栈的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public CodeInstruction Load()
        {
            return HarmonyIl.LoadLocal(this);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a store instruction for this local.</para>
        ///     <para xml:lang="zh-CN">为此本地变量创建存储指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="CodeInstruction" /> that pops the top of the stack into this local.</para>
        ///     <para xml:lang="zh-CN">用于将栈顶值存入该本地变量的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public CodeInstruction Store()
        {
            return HarmonyIl.StoreLocal(this);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a load-address (<c>ldloca</c>) instruction for this local.</para>
        ///     <para xml:lang="zh-CN">为此本地变量创建取地址（<c>ldloca</c>）指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="CodeInstruction" /> that pushes the managed address of this local.</para>
        ///     <para xml:lang="zh-CN">用于压入该本地变量托管地址的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public CodeInstruction LoadAddress()
        {
            return Builder != null ? new(OpCodes.Ldloca, Builder) : new(OpCodes.Ldloca, Index);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether this reference and <paramref name="other" /> point to the same local index.</para>
        ///     <para xml:lang="zh-CN">判断此引用与 <paramref name="other" /> 是否指向同一个本地变量索引。</para>
        /// </summary>
        /// <param name="other">
        ///     <para xml:lang="en">Local variable reference to compare against.</para>
        ///     <para xml:lang="zh-CN">要比较的另一个本地变量引用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> when both references share the same <see cref="Index" />; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">两个引用具有相同 <see cref="Index" /> 时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool IsSameLocal(HarmonyIlLocalRef other)
        {
            return Index == other.Index;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Small instruction factories and predicates for RitsuLib Harmony transpilers.</para>
    ///     <para xml:lang="zh-CN">供 RitsuLib Harmony 转译器使用的小型指令工厂与谓词。</para>
    /// </summary>
    public static class HarmonyIl
    {
        /// <summary>
        ///     <para xml:lang="en">Returns a required reflected method or throws a consistent IL rewrite error.</para>
        ///     <para xml:lang="zh-CN">返回必需的反射方法，或抛出统一的 IL 改写错误。</para>
        /// </summary>
        /// <param name="method">
        ///     <para xml:lang="en">Reflected method to validate as non-<see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要校验非 <see langword="null" /> 的反射方法。</para>
        /// </param>
        /// <param name="operation">
        ///     <para xml:lang="en">Operation name included in the error message when <paramref name="method" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="method" /> 为 <see langword="null" /> 时写入错误消息的操作名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The non-<see langword="null" /> <paramref name="method" />.</para>
        ///     <para xml:lang="zh-CN">非 <see langword="null" /> 的 <paramref name="method" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en"><paramref name="method" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="method" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static MethodInfo RequireMethod(MethodInfo? method, string operation)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            return method ?? throw new MissingMethodException($"{operation}: required method could not be resolved.");
        }

        /// <summary>
        ///     <para xml:lang="en">Declares a typed local and returns a reference for emitting its loads and stores.</para>
        ///     <para xml:lang="zh-CN">声明带类型的本地变量并返回可生成读写指令的引用。</para>
        /// </summary>
        /// <param name="generator">
        ///     <para xml:lang="en">The IL generator for the method being rewritten.</para>
        ///     <para xml:lang="zh-CN">正在改写的方法所用的 IL 生成器。</para>
        /// </param>
        /// <param name="localType">
        ///     <para xml:lang="en">The type stored in the local.</para>
        ///     <para xml:lang="zh-CN">本地变量存储的类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The local reference, which belongs to the supplied generator.</para>
        ///     <para xml:lang="zh-CN">归属所传生成器的本地变量引用。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="generator" /> or <paramref name="localType" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="generator" /> 或 <paramref name="localType" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static HarmonyIlLocalRef DeclareLocal(ILGenerator generator, Type localType)
        {
            ArgumentNullException.ThrowIfNull(generator);
            ArgumentNullException.ThrowIfNull(localType);
            var local = generator.DeclareLocal(localType);
            return new(local.LocalIndex, local, localType);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a local-load instruction using the short opcode where possible.</para>
        ///     <para xml:lang="zh-CN">创建本地变量加载指令；可用时使用短操作码。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based local variable index.</para>
        ///     <para xml:lang="zh-CN">从零开始的本地变量索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A compact <c>ldloc</c>-family <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN">紧凑形式的 <c>ldloc</c> 系列 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Ldloc(int index)
        {
            return index switch
            {
                0 => new(OpCodes.Ldloc_0),
                1 => new(OpCodes.Ldloc_1),
                2 => new(OpCodes.Ldloc_2),
                3 => new(OpCodes.Ldloc_3),
                >= 0 and <= byte.MaxValue => new(OpCodes.Ldloc_S, (byte)index),
                _ => new(OpCodes.Ldloc, index),
            };
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a local-store instruction using the short opcode where possible.</para>
        ///     <para xml:lang="zh-CN">创建本地变量存储指令；可用时使用短操作码。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based local variable index.</para>
        ///     <para xml:lang="zh-CN">从零开始的本地变量索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A compact <c>stloc</c>-family <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN">紧凑形式的 <c>stloc</c> 系列 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Stloc(int index)
        {
            return index switch
            {
                0 => new(OpCodes.Stloc_0),
                1 => new(OpCodes.Stloc_1),
                2 => new(OpCodes.Stloc_2),
                3 => new(OpCodes.Stloc_3),
                >= 0 and <= byte.MaxValue => new(OpCodes.Stloc_S, (byte)index),
                _ => new(OpCodes.Stloc, index),
            };
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an argument-load instruction using the short opcode where possible.</para>
        ///     <para xml:lang="zh-CN">创建参数加载指令；可用时使用短操作码。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based argument slot index.</para>
        ///     <para xml:lang="zh-CN">从零开始的参数槽位索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A compact <c>ldarg</c>-family <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN">紧凑形式的 <c>ldarg</c> 系列 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Ldarg(int index)
        {
            return index switch
            {
                0 => new(OpCodes.Ldarg_0),
                1 => new(OpCodes.Ldarg_1),
                2 => new(OpCodes.Ldarg_2),
                3 => new(OpCodes.Ldarg_3),
                >= 0 and <= byte.MaxValue => new(OpCodes.Ldarg_S, (byte)index),
                _ => new(OpCodes.Ldarg, index),
            };
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an int32 constant-load instruction using the shortest opcode.</para>
        ///     <para xml:lang="zh-CN">创建 32 位整数常量加载指令；使用最短操作码。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">32-bit integer constant to push onto the stack.</para>
        ///     <para xml:lang="zh-CN">要压入求值栈的 32 位整数常量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A compact <c>ldc.i4</c>-family <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN">紧凑形式的 <c>ldc.i4</c> 系列 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction LdcI4(int value)
        {
            return value switch
            {
                -1 => new(OpCodes.Ldc_I4_M1),
                0 => new(OpCodes.Ldc_I4_0),
                1 => new(OpCodes.Ldc_I4_1),
                2 => new(OpCodes.Ldc_I4_2),
                3 => new(OpCodes.Ldc_I4_3),
                4 => new(OpCodes.Ldc_I4_4),
                5 => new(OpCodes.Ldc_I4_5),
                6 => new(OpCodes.Ldc_I4_6),
                7 => new(OpCodes.Ldc_I4_7),
                8 => new(OpCodes.Ldc_I4_8),
                >= sbyte.MinValue and <= sbyte.MaxValue => new(OpCodes.Ldc_I4_S, (sbyte)value),
                _ => new(OpCodes.Ldc_I4, value),
            };
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a string-load instruction.</para>
        ///     <para xml:lang="zh-CN">创建字符串加载指令。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">String literal to push onto the stack.</para>
        ///     <para xml:lang="zh-CN">要压入求值栈的字符串字面量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <c>ldstr</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>ldstr</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Ldstr(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            return new(OpCodes.Ldstr, value);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a field-load instruction.</para>
        ///     <para xml:lang="zh-CN">创建字段加载指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Instance field to load.</para>
        ///     <para xml:lang="zh-CN">要加载的实例字段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <c>ldfld</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>ldfld</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Ldfld(FieldInfo field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new(OpCodes.Ldfld, field);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a field-address load instruction.</para>
        ///     <para xml:lang="zh-CN">创建字段地址加载指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Instance field whose managed address is loaded.</para>
        ///     <para xml:lang="zh-CN">要加载托管地址的实例字段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <c>ldflda</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>ldflda</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Ldflda(FieldInfo field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new(OpCodes.Ldflda, field);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a static-field-load instruction.</para>
        ///     <para xml:lang="zh-CN">创建静态字段加载指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Static field to load.</para>
        ///     <para xml:lang="zh-CN">要加载的静态字段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <c>ldsfld</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>ldsfld</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Ldsfld(FieldInfo field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new(OpCodes.Ldsfld, field);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a field-store instruction.</para>
        ///     <para xml:lang="zh-CN">创建字段存储指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Instance field to store into.</para>
        ///     <para xml:lang="zh-CN">要写入的实例字段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <c>stfld</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>stfld</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Stfld(FieldInfo field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new(OpCodes.Stfld, field);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a static-field-store instruction.</para>
        ///     <para xml:lang="zh-CN">创建静态字段存储指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Static field to store into.</para>
        ///     <para xml:lang="zh-CN">要写入的静态字段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <c>stsfld</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>stsfld</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Stsfld(FieldInfo field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new(OpCodes.Stsfld, field);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a <c>call</c> instruction.</para>
        ///     <para xml:lang="zh-CN">创建 <c>call</c> 指令。</para>
        /// </summary>
        /// <param name="method">
        ///     <para xml:lang="en">Target method to invoke non-virtually.</para>
        ///     <para xml:lang="zh-CN">要非虚调用的目标方法。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <c>call</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>call</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Call(MethodInfo method)
        {
            ArgumentNullException.ThrowIfNull(method);
            return new(OpCodes.Call, method);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a <c>callvirt</c> instruction.</para>
        ///     <para xml:lang="zh-CN">创建 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="method">
        ///     <para xml:lang="en">Target method to invoke virtually.</para>
        ///     <para xml:lang="zh-CN">要虚调用的目标方法。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <c>callvirt</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>callvirt</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Callvirt(MethodInfo method)
        {
            ArgumentNullException.ThrowIfNull(method);
            return new(OpCodes.Callvirt, method);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an object-construction instruction.</para>
        ///     <para xml:lang="zh-CN">创建对象构造指令。</para>
        /// </summary>
        /// <param name="constructor">
        ///     <para xml:lang="en">Constructor invoked to allocate and initialize the new instance.</para>
        ///     <para xml:lang="zh-CN">用于分配并初始化新实例的构造函数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <c>newobj</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>newobj</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Newobj(ConstructorInfo constructor)
        {
            ArgumentNullException.ThrowIfNull(constructor);
            return new(OpCodes.Newobj, constructor);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a <see langword="null" />-load instruction.</para>
        ///     <para xml:lang="zh-CN">创建 <see langword="null" /> 加载指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">An <c>ldnull</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>ldnull</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Ldnull()
        {
            return new(OpCodes.Ldnull);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a duplicate-stack-value instruction.</para>
        ///     <para xml:lang="zh-CN">创建复制栈顶值指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A <c>dup</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>dup</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Dup()
        {
            return new(OpCodes.Dup);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a <c>pop</c> instruction.</para>
        ///     <para xml:lang="zh-CN">创建 <c>pop</c> 指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A <c>pop</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>pop</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Pop()
        {
            return new(OpCodes.Pop);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a <c>ret</c> instruction.</para>
        ///     <para xml:lang="zh-CN">创建 <c>ret</c> 指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A <c>ret</c> <see cref="CodeInstruction" />.</para>
        ///     <para xml:lang="zh-CN"><c>ret</c> 形式的 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction Ret()
        {
            return new(OpCodes.Ret);
        }

        /// <summary>
        ///     <para xml:lang="en">Converts a local-store instruction to the corresponding local-load instruction.</para>
        ///     <para xml:lang="zh-CN">将本地变量存储指令转换为对应的本地变量读取指令。</para>
        /// </summary>
        /// <param name="store">
        ///     <para xml:lang="en">Existing <c>stloc</c>-family instruction to mirror.</para>
        ///     <para xml:lang="zh-CN">要转换为对应读取指令的 <c>stloc</c> 系列指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A matching <c>ldloc</c>-family <see cref="CodeInstruction" /> targeting the same local.</para>
        ///     <para xml:lang="zh-CN">指向同一本地变量的对应 <c>ldloc</c> 系列 <see cref="CodeInstruction" />。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="store" /> is not a local-store instruction.</para>
        ///     <para xml:lang="zh-CN"><paramref name="store" /> 不是本地变量存储指令。</para>
        /// </exception>
        public static CodeInstruction LoadLocalFromStore(CodeInstruction store)
        {
            ArgumentNullException.ThrowIfNull(store);

            if (store.opcode == OpCodes.Stloc_0) return new(OpCodes.Ldloc_0);
            if (store.opcode == OpCodes.Stloc_1) return new(OpCodes.Ldloc_1);
            if (store.opcode == OpCodes.Stloc_2) return new(OpCodes.Ldloc_2);
            if (store.opcode == OpCodes.Stloc_3) return new(OpCodes.Ldloc_3);
            if (store.opcode == OpCodes.Stloc_S) return new(OpCodes.Ldloc_S, store.operand);
            // ReSharper disable once ConvertIfStatementToReturnStatement
            if (store.opcode == OpCodes.Stloc) return new(OpCodes.Ldloc, store.operand);

            throw new ArgumentException($"Instruction '{store}' is not a stloc instruction.", nameof(store));
        }

        /// <summary>
        ///     <para xml:lang="en">Converts a local-load instruction to the corresponding local-store instruction.</para>
        ///     <para xml:lang="zh-CN">将本地变量读取指令转换为对应的本地变量存储指令。</para>
        /// </summary>
        /// <param name="load">
        ///     <para xml:lang="en">Existing <c>ldloc</c>-family instruction to mirror.</para>
        ///     <para xml:lang="zh-CN">要转换为对应存储指令的 <c>ldloc</c> 系列指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A matching <c>stloc</c>-family <see cref="CodeInstruction" /> targeting the same local.</para>
        ///     <para xml:lang="zh-CN">指向同一本地变量的对应 <c>stloc</c> 系列 <see cref="CodeInstruction" />。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="load" /> is not a local-load instruction.</para>
        ///     <para xml:lang="zh-CN"><paramref name="load" /> 不是本地变量读取指令。</para>
        /// </exception>
        public static CodeInstruction StoreLocalFromLoad(CodeInstruction load)
        {
            ArgumentNullException.ThrowIfNull(load);

            if (load.opcode == OpCodes.Ldloc_0) return new(OpCodes.Stloc_0);
            if (load.opcode == OpCodes.Ldloc_1) return new(OpCodes.Stloc_1);
            if (load.opcode == OpCodes.Ldloc_2) return new(OpCodes.Stloc_2);
            if (load.opcode == OpCodes.Ldloc_3) return new(OpCodes.Stloc_3);
            if (load.opcode == OpCodes.Ldloc_S) return new(OpCodes.Stloc_S, load.operand);
            // ReSharper disable once ConvertIfStatementToReturnStatement
            if (load.opcode == OpCodes.Ldloc) return new(OpCodes.Stloc, load.operand);

            throw new ArgumentException($"Instruction '{load}' is not a ldloc instruction.", nameof(load));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a local-load instruction from a decoded local reference.</para>
        ///     <para xml:lang="zh-CN">根据已解码的本地变量引用创建读取指令。</para>
        /// </summary>
        /// <param name="local">
        ///     <para xml:lang="en">Decoded local variable reference to load.</para>
        ///     <para xml:lang="zh-CN">要读取的已解码本地变量引用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <c>ldloc</c>-family <see cref="CodeInstruction" /> for <paramref name="local" />.</para>
        ///     <para xml:lang="zh-CN">对应 <paramref name="local" /> 的 <c>ldloc</c> 系列 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction LoadLocal(HarmonyIlLocalRef local)
        {
            return local.Builder != null
                ? new(local.Builder.LocalIndex <= byte.MaxValue ? OpCodes.Ldloc_S : OpCodes.Ldloc, local.Builder)
                : Ldloc(local.Index);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a local-store instruction from a decoded local reference.</para>
        ///     <para xml:lang="zh-CN">根据已解码的本地变量引用创建存储指令。</para>
        /// </summary>
        /// <param name="local">
        ///     <para xml:lang="en">Decoded local variable reference to store into.</para>
        ///     <para xml:lang="zh-CN">要写入的已解码本地变量引用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <c>stloc</c>-family <see cref="CodeInstruction" /> for <paramref name="local" />.</para>
        ///     <para xml:lang="zh-CN">对应 <paramref name="local" /> 的 <c>stloc</c> 系列 <see cref="CodeInstruction" />。</para>
        /// </returns>
        public static CodeInstruction StoreLocal(HarmonyIlLocalRef local)
        {
            return local.Builder != null
                ? new(local.Builder.LocalIndex <= byte.MaxValue ? OpCodes.Stloc_S : OpCodes.Stloc, local.Builder)
                : Stloc(local.Index);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether both instructions reference the same local variable.</para>
        ///     <para xml:lang="zh-CN">判断两条指令是否引用同一个本地变量。</para>
        /// </summary>
        /// <param name="left">
        ///     <para xml:lang="en">First local-load or local-store instruction.</para>
        ///     <para xml:lang="zh-CN">第一条本地变量读取或存储指令。</para>
        /// </param>
        /// <param name="right">
        ///     <para xml:lang="en">Second local-load or local-store instruction.</para>
        ///     <para xml:lang="zh-CN">第二条本地变量读取或存储指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when both instructions access the same local variable slot; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当两条指令访问同一本地变量槽位时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool SameLocal(CodeInstruction left, CodeInstruction right)
        {
            return TryGetLocal(left, out var leftLocal) &&
                   TryGetLocal(right, out var rightLocal) &&
                   leftLocal.IsSameLocal(rightLocal);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches any instruction.</para>
        ///     <para xml:lang="zh-CN">匹配任意指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate that always returns <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">始终返回 <see langword="true" /> 的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> Any()
        {
            return static _ => true;
        }

        /// <summary>
        ///     <para xml:lang="en">Negates another instruction predicate.</para>
        ///     <para xml:lang="zh-CN">对另一个指令谓词取反。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Instruction predicate to invert.</para>
        ///     <para xml:lang="zh-CN">要取反的指令谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A predicate that matches when <paramref name="predicate" /> returns <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="predicate" /> 返回 <see langword="false" /> 时匹配的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> Not(Func<CodeInstruction, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return instruction => !predicate(instruction);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches when any supplied instruction predicate matches.</para>
        ///     <para xml:lang="zh-CN">任一给定指令谓词匹配时即匹配。</para>
        /// </summary>
        /// <param name="predicates">
        ///     <para xml:lang="en">Candidate predicates combined with logical OR.</para>
        ///     <para xml:lang="zh-CN">以逻辑或组合的候选谓词列表。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A predicate that matches when at least one element of <paramref name="predicates" /> matches.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="predicates" /> 中至少有一项匹配时返回 <see langword="true" /> 的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> OneOf(params Func<CodeInstruction, bool>[] predicates)
        {
            ArgumentNullException.ThrowIfNull(predicates);
            return instruction => predicates.Any(predicate => predicate(instruction));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches an opcode and optional operand.</para>
        ///     <para xml:lang="zh-CN">匹配操作码和可选操作数。</para>
        /// </summary>
        /// <param name="opcode">
        ///     <para xml:lang="en">Expected IL opcode.</para>
        ///     <para xml:lang="zh-CN">期望匹配的 IL 操作码。</para>
        /// </param>
        /// <param name="operand">
        ///     <para xml:lang="en">Expected operand value, or <see langword="null" /> to match any operand.</para>
        ///     <para xml:lang="zh-CN">期望匹配的操作数值；为 <see langword="null" /> 时匹配任意操作数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching the opcode and optional operand.</para>
        ///     <para xml:lang="zh-CN">用于匹配指定操作码与可选操作数的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> Is(OpCode opcode, object? operand = null)
        {
            return instruction => instruction.opcode == opcode &&
                                  (operand == null || Equals(instruction.operand, operand));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches an opcode and exact operand, including a <see langword="null" /> operand.</para>
        ///     <para xml:lang="zh-CN">匹配操作码和精确操作数，包括 <see langword="null" /> 操作数。</para>
        /// </summary>
        /// <param name="opcode">
        ///     <para xml:lang="en">Expected IL opcode.</para>
        ///     <para xml:lang="zh-CN">期望匹配的 IL 操作码。</para>
        /// </param>
        /// <param name="operand">
        ///     <para xml:lang="en">Exact operand value required, including <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要求精确匹配的操作数值（包括 <see langword="null" />）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching the exact opcode and operand pair.</para>
        ///     <para xml:lang="zh-CN">用于精确匹配操作码与操作数对的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsExact(OpCode opcode, object? operand)
        {
            return instruction => instruction.opcode == opcode && Equals(instruction.operand, operand);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches an argument-load instruction.</para>
        ///     <para xml:lang="zh-CN">匹配参数读取指令。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Optional zero-based argument index; <see langword="null" /> matches any argument load.</para>
        ///     <para xml:lang="zh-CN">可选的从零开始的参数索引；为 <see langword="null" /> 时匹配任意参数读取指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>ldarg</c>-family instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>ldarg</c> 系列指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsLdarg(int? index = null)
        {
            return instruction => TryGetArgumentIndex(instruction, out var actual) &&
                                  (index == null || actual == index.Value);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a local-load instruction.</para>
        ///     <para xml:lang="zh-CN">匹配本地变量读取指令。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Optional zero-based local index; <see langword="null" /> matches any local load.</para>
        ///     <para xml:lang="zh-CN">可选的从零开始的本地变量索引；为 <see langword="null" /> 时匹配任意本地变量读取指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>ldloc</c>-family instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>ldloc</c> 系列指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsLdloc(int? index = null)
        {
            return instruction => TryGetLocalLoadIndex(instruction, out var actual) &&
                                  (index == null || actual == index.Value);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a local-store instruction.</para>
        ///     <para xml:lang="zh-CN">匹配本地变量存储指令。</para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Optional zero-based local index; <see langword="null" /> matches any local store.</para>
        ///     <para xml:lang="zh-CN">可选的从零开始的本地变量索引；为 <see langword="null" /> 时匹配任意本地变量存储指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>stloc</c>-family instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>stloc</c> 系列指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsStloc(int? index = null)
        {
            return instruction => TryGetLocalStoreIndex(instruction, out var actual) &&
                                  (index == null || actual == index.Value);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a local-load instruction for the supplied local reference.</para>
        ///     <para xml:lang="zh-CN">匹配指定本地变量引用的读取指令。</para>
        /// </summary>
        /// <param name="local">
        ///     <para xml:lang="en">Local variable reference whose slot index must match.</para>
        ///     <para xml:lang="zh-CN">需要匹配其槽位索引的本地变量引用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching loads of <paramref name="local" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <paramref name="local" /> 读取指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsLdloc(HarmonyIlLocalRef local)
        {
            return instruction => TryGetLocalLoad(instruction, out var actual) && actual.IsSameLocal(local);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a local-store instruction for the supplied local reference.</para>
        ///     <para xml:lang="zh-CN">匹配指定本地变量引用的存储指令。</para>
        /// </summary>
        /// <param name="local">
        ///     <para xml:lang="en">Local variable reference whose slot index must match.</para>
        ///     <para xml:lang="zh-CN">需要匹配其槽位索引的本地变量引用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching stores into <paramref name="local" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <paramref name="local" /> 存储指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsStloc(HarmonyIlLocalRef local)
        {
            return instruction => TryGetLocalStore(instruction, out var actual) && actual.IsSameLocal(local);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a local-load instruction whose operand exposes the supplied local type.</para>
        ///     <para xml:lang="zh-CN">匹配其操作数公开指定本地变量类型的读取指令。</para>
        /// </summary>
        /// <param name="localType">
        ///     <para xml:lang="en">Expected CLR type of the referenced local variable.</para>
        ///     <para xml:lang="zh-CN">期望匹配的本地变量 CLR 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching typed local-load instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配指定类型本地变量读取指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsLdlocOfType(Type localType)
        {
            ArgumentNullException.ThrowIfNull(localType);
            return instruction => TryGetLocalLoad(instruction, out var local) && local.LocalType == localType;
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a local-load instruction whose operand exposes the supplied local type.</para>
        ///     <para xml:lang="zh-CN">匹配其操作数公开指定本地变量类型的读取指令。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Expected CLR type of the referenced local variable.</para>
        ///     <para xml:lang="zh-CN">期望匹配的本地变量 CLR 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching local-load instructions of type <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <typeparamref name="T" /> 类型本地变量读取指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsLdlocOfType<T>()
        {
            return IsLdlocOfType(typeof(T));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a local-store instruction whose operand exposes the supplied local type.</para>
        ///     <para xml:lang="zh-CN">匹配其操作数公开指定本地变量类型的存储指令。</para>
        /// </summary>
        /// <param name="localType">
        ///     <para xml:lang="en">Expected CLR type of the referenced local variable.</para>
        ///     <para xml:lang="zh-CN">期望匹配的本地变量 CLR 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching typed local-store instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配指定类型本地变量存储指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsStlocOfType(Type localType)
        {
            ArgumentNullException.ThrowIfNull(localType);
            return instruction => TryGetLocalStore(instruction, out var local) && local.LocalType == localType;
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a local-store instruction whose operand exposes the supplied local type.</para>
        ///     <para xml:lang="zh-CN">匹配其操作数公开指定本地变量类型的存储指令。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Expected CLR type of the referenced local variable.</para>
        ///     <para xml:lang="zh-CN">期望匹配的本地变量 CLR 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching local-store instructions of type <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <typeparamref name="T" /> 类型本地变量存储指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsStlocOfType<T>()
        {
            return IsStlocOfType(typeof(T));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a string-load instruction.</para>
        ///     <para xml:lang="zh-CN">匹配字符串加载指令。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">Optional exact string literal to match; <see langword="null" /> matches any <c>ldstr</c>.</para>
        ///     <para xml:lang="zh-CN">可选的精确字符串字面量；为 <see langword="null" /> 时匹配任意 <c>ldstr</c> 指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>ldstr</c> instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>ldstr</c> 指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsLdstr(string? value = null)
        {
            return instruction => instruction.opcode == OpCodes.Ldstr &&
                                  (value == null || (instruction.operand is string s &&
                                                     string.Equals(s, value, StringComparison.Ordinal)));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches an int32 constant-load instruction.</para>
        ///     <para xml:lang="zh-CN">匹配 32 位整数常量加载指令。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">Optional integer constant to match; <see langword="null" /> matches any <c>ldc.i4</c> instruction.</para>
        ///     <para xml:lang="zh-CN">可选的整数常量；为 <see langword="null" /> 时匹配任意 <c>ldc.i4</c> 系列指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>ldc.i4</c>-family instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>ldc.i4</c> 系列指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsLdcI4(int? value = null)
        {
            return instruction => TryGetInt32(instruction, out var actual) &&
                                  (value == null || actual == value.Value);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a <c>call</c> or <c>callvirt</c> to the given method.</para>
        ///     <para xml:lang="zh-CN">匹配对指定方法的 <c>call</c> 或 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="method">
        ///     <para xml:lang="en">Target method to match; when <see langword="null" />, the predicate never matches.</para>
        ///     <para xml:lang="zh-CN">要匹配的目标方法；为 <see langword="null" /> 时该谓词永不匹配。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching calls to <paramref name="method" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配调用 <paramref name="method" /> 的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsCall(MethodInfo? method)
        {
            return instruction => IsCallTo(instruction, method);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a <c>call</c> or <c>callvirt</c> instruction using a method predicate.</para>
        ///     <para xml:lang="zh-CN">使用方法谓词匹配 <c>call</c> 或 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate evaluated against the called <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">对被调用的 <see cref="MethodInfo" /> 执行判定的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching call instructions whose operand satisfies <paramref name="predicate" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配其目标方法满足 <paramref name="predicate" /> 的调用指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsCall(Func<MethodInfo, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return instruction => IsAnyCallInstruction(instruction) &&
                                  instruction.operand is MethodInfo method &&
                                  predicate(method);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a <c>call</c> or <c>callvirt</c> to a method declared on the supplied type with the supplied name.</para>
        ///     <para xml:lang="zh-CN">匹配对指定类型上指定名称方法的 <c>call</c> 或 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="declaringType">
        ///     <para xml:lang="en">Declaring type of the called method.</para>
        ///     <para xml:lang="zh-CN">被调用方法的声明类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Exact ordinal method name to match.</para>
        ///     <para xml:lang="zh-CN">要按序号精确匹配的方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching calls to the named method on <paramref name="declaringType" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <paramref name="declaringType" /> 上同名方法调用的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsCallTo(Type declaringType, string methodName)
        {
            ArgumentNullException.ThrowIfNull(declaringType);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);
            return IsCall(method => method.DeclaringType == declaringType &&
                                    string.Equals(method.Name, methodName, StringComparison.Ordinal));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a <c>call</c> or <c>callvirt</c> to a method with the supplied name.</para>
        ///     <para xml:lang="zh-CN">匹配对指定名称方法的 <c>call</c> 或 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="methodName">
        ///     <para xml:lang="en">Exact ordinal method name to match.</para>
        ///     <para xml:lang="zh-CN">要按序号精确匹配的方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching calls to methods named <paramref name="methodName" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配名为 <paramref name="methodName" /> 的方法调用的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsCallTo(string methodName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);
            return IsCall(method => string.Equals(method.Name, methodName, StringComparison.Ordinal));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a <c>call</c> or <c>callvirt</c> whose return type is the supplied type.</para>
        ///     <para xml:lang="zh-CN">匹配返回类型为指定类型的 <c>call</c> 或 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="returnType">
        ///     <para xml:lang="en">Expected return type of the called method.</para>
        ///     <para xml:lang="zh-CN">被调用方法的期望返回类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching calls returning <paramref name="returnType" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配返回类型为 <paramref name="returnType" /> 的调用指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsCallReturning(Type returnType)
        {
            ArgumentNullException.ThrowIfNull(returnType);
            return IsCall(method => method.ReturnType == returnType);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a <c>call</c> or <c>callvirt</c> whose parameter types match the supplied sequence.</para>
        ///     <para xml:lang="zh-CN">匹配参数类型序列等于指定序列的 <c>call</c> 或 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Ordered parameter types required on the called method.</para>
        ///     <para xml:lang="zh-CN">要求被调用方法具有的按顺序排列的参数类型列表。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching calls with the exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">用于匹配具有精确参数签名的调用指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsCallWithParameters(params Type[] parameterTypes)
        {
            ArgumentNullException.ThrowIfNull(parameterTypes);
            return IsCall(method => method.GetParameters().Select(static parameter => parameter.ParameterType)
                .SequenceEqual(parameterTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches any <c>call</c> or <c>callvirt</c> instruction.</para>
        ///     <para xml:lang="zh-CN">匹配任意 <c>call</c> 或 <c>callvirt</c> 指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching any <c>call</c> or <c>callvirt</c> opcode.</para>
        ///     <para xml:lang="zh-CN">用于匹配任意 <c>call</c> 或 <c>callvirt</c> 操作码的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsAnyCall()
        {
            return static instruction => instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt;
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a <c>newobj</c> instruction for the supplied constructor.</para>
        ///     <para xml:lang="zh-CN">匹配指定构造函数的 <c>newobj</c> 指令。</para>
        /// </summary>
        /// <param name="constructor">
        ///     <para xml:lang="en">Optional constructor to match; <see langword="null" /> matches any <c>newobj</c>.</para>
        ///     <para xml:lang="zh-CN">可选的目标构造函数；为 <see langword="null" /> 时匹配任意 <c>newobj</c> 指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>newobj</c> instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>newobj</c> 指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsNewobj(ConstructorInfo? constructor = null)
        {
            return instruction => instruction.opcode == OpCodes.Newobj &&
                                  (constructor == null || Equals(instruction.operand, constructor));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a field instruction.</para>
        ///     <para xml:lang="zh-CN">匹配字段指令。</para>
        /// </summary>
        /// <param name="opcode">
        ///     <para xml:lang="en">Expected field-access opcode (such as <see cref="OpCodes.Ldfld" /> or <see cref="OpCodes.Stfld" />).</para>
        ///     <para xml:lang="zh-CN">期望匹配的字段访问操作码（例如 <see cref="OpCodes.Ldfld" /> 或 <see cref="OpCodes.Stfld" />）。</para>
        /// </param>
        /// <param name="field">
        ///     <para xml:lang="en">Optional field operand to match; <see langword="null" /> matches any field.</para>
        ///     <para xml:lang="zh-CN">可选的字段操作数；为 <see langword="null" /> 时匹配任意字段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching the field opcode and optional field operand.</para>
        ///     <para xml:lang="zh-CN">用于匹配指定字段操作码与可选字段操作数的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsField(OpCode opcode, FieldInfo? field = null)
        {
            return instruction => instruction.opcode == opcode &&
                                  (field == null || Equals(instruction.operand, field));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches an instance-field load instruction.</para>
        ///     <para xml:lang="zh-CN">匹配实例字段读取指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Optional instance field to match; <see langword="null" /> matches any <c>ldfld</c>.</para>
        ///     <para xml:lang="zh-CN">可选的实例字段；为 <see langword="null" /> 时匹配任意 <c>ldfld</c> 指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>ldfld</c> instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>ldfld</c> 指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsLdfld(FieldInfo? field = null)
        {
            return IsField(OpCodes.Ldfld, field);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches an instance-field store instruction.</para>
        ///     <para xml:lang="zh-CN">匹配实例字段存储指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Optional instance field to match; <see langword="null" /> matches any <c>stfld</c>.</para>
        ///     <para xml:lang="zh-CN">可选的实例字段；为 <see langword="null" /> 时匹配任意 <c>stfld</c> 指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>stfld</c> instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>stfld</c> 指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsStfld(FieldInfo? field = null)
        {
            return IsField(OpCodes.Stfld, field);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a static-field load instruction.</para>
        ///     <para xml:lang="zh-CN">匹配静态字段读取指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Optional static field to match; <see langword="null" /> matches any <c>ldsfld</c>.</para>
        ///     <para xml:lang="zh-CN">可选的静态字段；为 <see langword="null" /> 时匹配任意 <c>ldsfld</c> 指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>ldsfld</c> instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>ldsfld</c> 指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsLdsfld(FieldInfo? field = null)
        {
            return IsField(OpCodes.Ldsfld, field);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches any field access instruction for the supplied field.</para>
        ///     <para xml:lang="zh-CN">匹配对指定字段的任意字段访问指令。</para>
        /// </summary>
        /// <param name="field">
        ///     <para xml:lang="en">Optional field to match; <see langword="null" /> matches any field-access instruction.</para>
        ///     <para xml:lang="zh-CN">可选的目标字段；为 <see langword="null" /> 时匹配任意字段访问指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>ldfld</c>, <c>ldflda</c>, <c>ldsfld</c>, <c>stfld</c>, or <c>stsfld</c>.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>ldfld</c>、<c>ldflda</c>、<c>ldsfld</c>、<c>stfld</c> 或 <c>stsfld</c> 指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsFieldAccess(FieldInfo? field = null)
        {
            return instruction => IsFieldAccessInstruction(instruction) &&
                                  (field == null || Equals(instruction.operand, field));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches any field access instruction using a field predicate.</para>
        ///     <para xml:lang="zh-CN">使用字段谓词匹配任意字段访问指令。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate evaluated against the accessed <see cref="FieldInfo" />.</para>
        ///     <para xml:lang="zh-CN">对所访问的 <see cref="FieldInfo" /> 执行判定的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching field accesses whose field satisfies <paramref name="predicate" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配其字段满足 <paramref name="predicate" /> 的字段访问指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsFieldAccess(Func<FieldInfo, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return instruction => IsFieldAccessInstruction(instruction) &&
                                  instruction.operand is FieldInfo field &&
                                  predicate(field);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches any field access instruction whose field type is the supplied type.</para>
        ///     <para xml:lang="zh-CN">匹配字段类型为指定类型的任意字段访问指令。</para>
        /// </summary>
        /// <param name="fieldType">
        ///     <para xml:lang="en">Expected CLR type of the accessed field.</para>
        ///     <para xml:lang="zh-CN">所访问字段的期望 CLR 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching field accesses of type <paramref name="fieldType" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配字段类型为 <paramref name="fieldType" /> 的字段访问指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsFieldOfType(Type fieldType)
        {
            ArgumentNullException.ThrowIfNull(fieldType);
            return IsFieldAccess(field => field.FieldType == fieldType);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches any field access instruction for a named field on the supplied declaring type.</para>
        ///     <para xml:lang="zh-CN">匹配指定类型上指定名称字段的任意字段访问指令。</para>
        /// </summary>
        /// <param name="declaringType">
        ///     <para xml:lang="en">Declaring type of the accessed field.</para>
        ///     <para xml:lang="zh-CN">被访问字段的声明类型。</para>
        /// </param>
        /// <param name="fieldName">
        ///     <para xml:lang="en">Exact ordinal field name to match.</para>
        ///     <para xml:lang="zh-CN">要按序号精确匹配的字段名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching accesses to the named field on <paramref name="declaringType" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <paramref name="declaringType" /> 上同名字段访问的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsFieldNamed(Type declaringType, string fieldName)
        {
            ArgumentNullException.ThrowIfNull(declaringType);
            ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
            return IsFieldAccess(field => field.DeclaringType == declaringType &&
                                          string.Equals(field.Name, fieldName, StringComparison.Ordinal));
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a branch instruction.</para>
        ///     <para xml:lang="zh-CN">匹配分支指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching any IL branching instruction.</para>
        ///     <para xml:lang="zh-CN">用于匹配任意 IL 分支指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsBranch()
        {
            return static instruction => instruction.Branches(out _);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches a <c>ret</c> instruction.</para>
        ///     <para xml:lang="zh-CN">匹配 <c>ret</c> 指令。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching <c>ret</c> instructions.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <c>ret</c> 指令的谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> IsRet()
        {
            return static instruction => instruction.opcode == OpCodes.Ret;
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether <paramref name="instruction" /> calls <paramref name="method" /> via <c>call</c> or <c>callvirt</c>.</para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="instruction" /> 是否通过 <c>call</c> 或 <c>callvirt</c> 调用了 <paramref name="method" />。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="method">
        ///     <para xml:lang="en">Expected target method; returns <see langword="false" /> when <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">期望匹配的目标方法；为 <see langword="null" /> 时返回 <see langword="false" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="instruction" /> calls <paramref name="method" />; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若 <paramref name="instruction" /> 调用了 <paramref name="method" /> 则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool IsCallTo(CodeInstruction instruction, MethodInfo? method)
        {
            return method != null
                   && (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
                   && instruction.operand is MethodInfo called
                   && called == method;
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to read the target method from a <c>call</c> or <c>callvirt</c> instruction.</para>
        ///     <para xml:lang="zh-CN">尝试从 <c>call</c> 或 <c>callvirt</c> 指令读取目标方法。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="method">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the target <see cref="MethodInfo" />;
        ///         otherwise, <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时包含目标 <see cref="MethodInfo" />；否则为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a target method was extracted; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">成功提取目标方法时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetCalledMethod(CodeInstruction instruction, out MethodInfo method)
        {
            ArgumentNullException.ThrowIfNull(instruction);

            if (IsAnyCallInstruction(instruction) && instruction.operand is MethodInfo called)
            {
                method = called;
                return true;
            }

            method = null!;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether <paramref name="instruction" /> calls a closed instantiation of <paramref name="genericDefinition" />.</para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="instruction" /> 是否调用了 <paramref name="genericDefinition" /> 的泛型实例。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="genericDefinition">
        ///     <para xml:lang="en">Open generic method definition to compare against.</para>
        ///     <para xml:lang="zh-CN">用于比较的开放泛型方法定义。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="instruction" /> calls a constructed method whose
        ///         generic definition matches <paramref name="genericDefinition" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="instruction" /> 调用的泛型方法定义与 <paramref name="genericDefinition" /> 一致时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool IsCallToGenericDefinition(CodeInstruction instruction, MethodInfo? genericDefinition)
        {
            return genericDefinition != null
                   && genericDefinition.IsGenericMethodDefinition
                   && (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
                   && instruction.operand is MethodInfo { IsGenericMethod: true } called
                   && called.GetGenericMethodDefinition() == genericDefinition;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether <paramref name="instruction" /> calls a method declared on
        ///         <paramref name="declaringType" /> with <paramref name="methodName" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="instruction" /> 是否调用了 <paramref name="declaringType" /> 上名为 <paramref name="methodName" /> 的方法。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="declaringType">
        ///     <para xml:lang="en">Expected declaring type of the called method.</para>
        ///     <para xml:lang="zh-CN">被调用方法的期望声明类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Exact ordinal method name to match.</para>
        ///     <para xml:lang="zh-CN">要按序号精确匹配的方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the instruction matches; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">指令匹配时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool IsCallNamed(CodeInstruction instruction, Type declaringType, string methodName)
        {
            ArgumentNullException.ThrowIfNull(declaringType);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);

            return (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
                   && instruction.operand is MethodInfo called
                   && called.DeclaringType == declaringType
                   && string.Equals(called.Name, methodName, StringComparison.Ordinal);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether <paramref name="instruction" /> loads the supplied 32-bit integer constant.</para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="instruction" /> 是否加载了指定的 32 位整数常量。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Expected 32-bit integer constant.</para>
        ///     <para xml:lang="zh-CN">期望匹配的 32 位整数常量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="instruction" /> pushes <paramref name="value" />; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若 <paramref name="instruction" /> 压入 <paramref name="value" /> 则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool LoadsInt32(CodeInstruction instruction, int value)
        {
            return TryGetInt32(instruction, out var actual) && actual == value;
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to read a typed operand from <paramref name="instruction" />.</para>
        ///     <para xml:lang="zh-CN">尝试从 <paramref name="instruction" /> 读取指定类型的操作数。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Expected operand type.</para>
        ///     <para xml:lang="zh-CN">期望的操作数类型。</para>
        /// </typeparam>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="operand">
        ///     <para xml:lang="en">When this method returns <see langword="true" />, contains the typed operand; otherwise, <c>default(T)</c>.</para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时包含指定类型的操作数；否则为 <c>default(T)</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the instruction's operand is of type <typeparamref name="T" />; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">当指令操作数为 <typeparamref name="T" /> 类型时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetOperand<T>(CodeInstruction instruction, out T operand)
        {
            ArgumentNullException.ThrowIfNull(instruction);
            if (instruction.operand is T typed)
            {
                operand = typed;
                return true;
            }

            operand = default!;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether <paramref name="instruction" />'s operand equals <paramref name="operand" />.</para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="instruction" /> 的操作数是否等于 <paramref name="operand" />。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="operand">
        ///     <para xml:lang="en">Operand value to compare against, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要比较的操作数值（可为 <see langword="null" />）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the operands are equal; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">操作数相等时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool OperandEquals(CodeInstruction instruction, object? operand)
        {
            ArgumentNullException.ThrowIfNull(instruction);
            return Equals(instruction.operand, operand);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether <paramref name="instruction" /> has an operand of type <typeparamref name="T" /> that satisfies <paramref name="predicate" />.</para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="instruction" /> 是否具有满足 <paramref name="predicate" /> 的 <typeparamref name="T" /> 类型操作数。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Expected operand type.</para>
        ///     <para xml:lang="zh-CN">期望的操作数类型。</para>
        /// </typeparam>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="predicate">
        ///     <para xml:lang="en">Predicate evaluated against the typed operand.</para>
        ///     <para xml:lang="zh-CN">对强类型操作数执行判定的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> when the operand has type <typeparamref name="T" /> and satisfies <paramref name="predicate" />; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">当操作数为 <typeparamref name="T" /> 类型且满足 <paramref name="predicate" /> 时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool OperandMatches<T>(CodeInstruction instruction, Func<T, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return TryGetOperand<T>(instruction, out var operand) && predicate(operand);
        }

        /// <summary>
        ///     <para xml:lang="en">Matches instructions whose typed operand satisfies the supplied predicate.</para>
        ///     <para xml:lang="zh-CN">匹配指定类型的操作数满足谓词的指令。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Expected operand type.</para>
        ///     <para xml:lang="zh-CN">期望的操作数类型。</para>
        /// </typeparam>
        /// <param name="predicate">
        ///     <para xml:lang="en">Optional predicate evaluated against the typed operand; <see langword="null" /> matches any operand of type <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">对强类型操作数执行判定的可选谓词；为 <see langword="null" /> 时匹配任意 <typeparamref name="T" /> 类型操作数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An instruction predicate matching operands of type <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">用于匹配 <typeparamref name="T" /> 类型操作数的指令谓词。</para>
        /// </returns>
        public static Func<CodeInstruction, bool> HasOperand<T>(Func<T, bool>? predicate = null)
        {
            return instruction => TryGetOperand<T>(instruction, out var operand) &&
                                  (predicate == null || predicate(operand));
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to decode a local variable reference from a local-load instruction.</para>
        ///     <para xml:lang="zh-CN">尝试从本地变量读取指令解码本地变量引用。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="local">
        ///     <para xml:lang="en">When this method returns <see langword="true" />, contains the decoded local reference; otherwise, <c>default</c>.</para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时包含解码后的本地变量引用；否则为 <c>default</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="instruction" /> is a local-load instruction; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若 <paramref name="instruction" /> 为本地变量读取指令则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetLocalLoad(CodeInstruction instruction, out HarmonyIlLocalRef local)
        {
            if (!TryGetLocalLoadIndex(instruction, out var index))
            {
                local = default;
                return false;
            }

            local = CreateLocalRef(index, instruction.operand);
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to decode a local variable reference from a local-store instruction.</para>
        ///     <para xml:lang="zh-CN">尝试从本地变量存储指令解码本地变量引用。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="local">
        ///     <para xml:lang="en">When this method returns <see langword="true" />, contains the decoded local reference; otherwise, <c>default</c>.</para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时包含解码后的本地变量引用；否则为 <c>default</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="instruction" /> is a local-store instruction; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若 <paramref name="instruction" /> 为本地变量存储指令则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetLocalStore(CodeInstruction instruction, out HarmonyIlLocalRef local)
        {
            if (!TryGetLocalStoreIndex(instruction, out var index))
            {
                local = default;
                return false;
            }

            local = CreateLocalRef(index, instruction.operand);
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to decode a local variable reference from a local load or store instruction.</para>
        ///     <para xml:lang="zh-CN">尝试从本地变量读取或存储指令解码本地变量引用。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="local">
        ///     <para xml:lang="en">When this method returns <see langword="true" />, contains the decoded local reference; otherwise, <c>default</c>.</para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时包含解码后的本地变量引用；否则为 <c>default</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="instruction" /> loads or stores a local; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若 <paramref name="instruction" /> 读取或存储本地变量则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetLocal(CodeInstruction instruction, out HarmonyIlLocalRef local)
        {
            return TryGetLocalLoad(instruction, out local) || TryGetLocalStore(instruction, out local);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to read the argument index from an argument-load instruction.</para>
        ///     <para xml:lang="zh-CN">尝试从参数读取指令中读取参数索引。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="index">
        ///     <para xml:lang="en">When this method returns <see langword="true" />, contains the zero-based argument index; otherwise, <c>-1</c>.</para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时包含从零开始的参数索引；否则为 <c>-1</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="instruction" /> is an <c>ldarg</c>-family instruction; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若 <paramref name="instruction" /> 为 <c>ldarg</c> 系列指令则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetArgumentIndex(CodeInstruction instruction, out int index)
        {
            if (instruction.opcode == OpCodes.Ldarg_0)
            {
                index = 0;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldarg_1)
            {
                index = 1;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldarg_2)
            {
                index = 2;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldarg_3)
            {
                index = 3;
                return true;
            }

            // ReSharper disable once InvertIf
            if (instruction.opcode != OpCodes.Ldarg && instruction.opcode != OpCodes.Ldarg_S)
            {
                index = -1;
                return false;
            }

            return TryGetNumericIndex(instruction.operand, out index);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to read the local index from a local-load instruction.</para>
        ///     <para xml:lang="zh-CN">尝试从本地变量读取指令中读取本地变量索引。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="index">
        ///     <para xml:lang="en">When this method returns <see langword="true" />, contains the zero-based local index; otherwise, <c>-1</c>.</para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时包含从零开始的本地变量索引；否则为 <c>-1</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="instruction" /> is an <c>ldloc</c>-family instruction; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若 <paramref name="instruction" /> 为 <c>ldloc</c> 系列指令则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetLocalLoadIndex(CodeInstruction instruction, out int index)
        {
            if (instruction.opcode == OpCodes.Ldloc_0)
            {
                index = 0;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldloc_1)
            {
                index = 1;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldloc_2)
            {
                index = 2;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldloc_3)
            {
                index = 3;
                return true;
            }

            // ReSharper disable once InvertIf
            if (instruction.opcode != OpCodes.Ldloc && instruction.opcode != OpCodes.Ldloc_S)
            {
                index = -1;
                return false;
            }

            return TryGetNumericIndex(instruction.operand, out index);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to read the local index from a local-store instruction.</para>
        ///     <para xml:lang="zh-CN">尝试从本地变量存储指令中读取本地变量索引。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="index">
        ///     <para xml:lang="en">When this method returns <see langword="true" />, contains the zero-based local index; otherwise, <c>-1</c>.</para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时包含从零开始的本地变量索引；否则为 <c>-1</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="instruction" /> is an <c>stloc</c>-family instruction; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若 <paramref name="instruction" /> 为 <c>stloc</c> 系列指令则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetLocalStoreIndex(CodeInstruction instruction, out int index)
        {
            if (instruction.opcode == OpCodes.Stloc_0)
            {
                index = 0;
                return true;
            }

            if (instruction.opcode == OpCodes.Stloc_1)
            {
                index = 1;
                return true;
            }

            if (instruction.opcode == OpCodes.Stloc_2)
            {
                index = 2;
                return true;
            }

            if (instruction.opcode == OpCodes.Stloc_3)
            {
                index = 3;
                return true;
            }

            // ReSharper disable once InvertIf
            if (instruction.opcode != OpCodes.Stloc && instruction.opcode != OpCodes.Stloc_S)
            {
                index = -1;
                return false;
            }

            return TryGetNumericIndex(instruction.operand, out index);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to read the 32-bit integer constant from an integer-load instruction.</para>
        ///     <para xml:lang="zh-CN">尝试从整数加载指令中读取 32 位整数常量。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">When this method returns <see langword="true" />, contains the constant integer value; otherwise, <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时包含整数常量值；否则为 <c>0</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="instruction" /> is an <c>ldc.i4</c>-family instruction; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若 <paramref name="instruction" /> 为 <c>ldc.i4</c> 系列指令则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetInt32(CodeInstruction instruction, out int value)
        {
            if (instruction.opcode == OpCodes.Ldc_I4 && instruction.operand is int full)
            {
                value = full;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_S && instruction.operand is sbyte small)
            {
                value = small;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_M1)
            {
                value = -1;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_0)
            {
                value = 0;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_1)
            {
                value = 1;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_2)
            {
                value = 2;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_3)
            {
                value = 3;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_4)
            {
                value = 4;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_5)
            {
                value = 5;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_6)
            {
                value = 6;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_7)
            {
                value = 7;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldc_I4_8)
            {
                value = 8;
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether <paramref name="instruction" /> carries Harmony labels or exception blocks.</para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="instruction" /> 是否带有 Harmony 标签或异常块。</para>
        /// </summary>
        /// <param name="instruction">
        ///     <para xml:lang="en">IL instruction to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的 IL 指令。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the instruction has at least one label or exception block; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">当指令包含至少一个标签或异常块时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool HasMetadata(CodeInstruction instruction)
        {
            ArgumentNullException.ThrowIfNull(instruction);
            return instruction.labels.Count > 0 || instruction.blocks.Count > 0;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Moves labels and exception blocks from <paramref name="source" /> to the first replacement
        ///         instruction.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <paramref name="source" /> 的标签和异常块转移到第一条替换指令上。</para>
        /// </summary>
        /// <param name="source">
        ///     <para xml:lang="en">Original instruction whose labels and exception blocks are transferred and cleared.</para>
        ///     <para xml:lang="zh-CN">被转移并清空标签与异常块的原始指令。</para>
        /// </param>
        /// <param name="replacement">
        ///     <para xml:lang="en">Replacement instruction sequence; if non-empty, its first element receives the metadata.</para>
        ///     <para xml:lang="zh-CN">替换指令序列；非空时由其首条指令接收转移的元数据。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The supplied <paramref name="replacement" /> sequence for fluent usage.</para>
        ///     <para xml:lang="zh-CN">传入的 <paramref name="replacement" /> 序列，便于链式使用。</para>
        /// </returns>
        public static IReadOnlyList<CodeInstruction> MoveMetadataToFirst(
            CodeInstruction source,
            IReadOnlyList<CodeInstruction> replacement)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(replacement);

            if (replacement.Count == 0)
                return replacement;

            var first = replacement[0];
            first.labels.AddRange(source.labels);
            first.blocks.AddRange(source.blocks);
            source.labels.Clear();
            source.blocks.Clear();
            return replacement;
        }

        internal static void MoveEntryMetadataToFirst(
            CodeInstruction source,
            IReadOnlyList<CodeInstruction> insertion)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(insertion);

            if (insertion.Count == 0)
                return;

            var first = insertion[0];
            first.labels.AddRange(source.labels);
            source.labels.Clear();

            if (source.blocks.Count == 0)
                return;

            List<ExceptionBlock>? remainingOnSource = null;
            foreach (var block in source.blocks)
                if (block.blockType == ExceptionBlockType.EndExceptionBlock)
                {
                    remainingOnSource ??= [];
                    remainingOnSource.Add(block);
                }
                else
                {
                    first.blocks.Add(block);
                }

            source.blocks.Clear();
            if (remainingOnSource != null)
                source.blocks.AddRange(remainingOnSource);
        }

        /// <summary>
        ///     <para xml:lang="en">Clones every instruction in order.</para>
        ///     <para xml:lang="zh-CN">按顺序克隆每条指令。</para>
        /// </summary>
        /// <param name="instructions">
        ///     <para xml:lang="en">Sequence of instructions to clone.</para>
        ///     <para xml:lang="zh-CN">要克隆的指令序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new array containing cloned copies of every instruction in <paramref name="instructions" />.</para>
        ///     <para xml:lang="zh-CN">包含 <paramref name="instructions" /> 中每条指令克隆副本的新数组。</para>
        /// </returns>
        public static CodeInstruction[] CloneAll(IEnumerable<CodeInstruction> instructions)
        {
            ArgumentNullException.ThrowIfNull(instructions);
            return [.. instructions.Select(static instruction => instruction.Clone())];
        }

        private static bool TryGetNumericIndex(object? operand, out int index)
        {
            switch (operand)
            {
                case int i:
                    index = i;
                    return true;
                case byte b:
                    index = b;
                    return true;
                case sbyte sb:
                    index = sb;
                    return true;
                case short s:
                    index = s;
                    return true;
                case ushort us:
                    index = us;
                    return true;
                case LocalBuilder local:
                    index = local.LocalIndex;
                    return true;
                case LocalVariableInfo local:
                    index = local.LocalIndex;
                    return true;
                case ParameterInfo parameter:
                    index = parameter.Position;
                    return true;
                default:
                    index = -1;
                    return false;
            }
        }

        private static HarmonyIlLocalRef CreateLocalRef(int index, object? operand)
        {
            return operand switch
            {
                LocalBuilder builder => new(index, builder, builder.LocalType),
                LocalVariableInfo info => new(index, null, info.LocalType),
                _ => new(index),
            };
        }

        private static bool IsAnyCallInstruction(CodeInstruction instruction)
        {
            return instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt;
        }

        private static bool IsFieldAccessInstruction(CodeInstruction instruction)
        {
            return instruction.opcode == OpCodes.Ldfld ||
                   instruction.opcode == OpCodes.Ldflda ||
                   instruction.opcode == OpCodes.Ldsfld ||
                   instruction.opcode == OpCodes.Stfld ||
                   instruction.opcode == OpCodes.Stsfld;
        }
    }
}
