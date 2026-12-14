using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2RitsuLib.Cards.DynamicVars
{
    /// <summary>
    ///     <para xml:lang="en">Provides factories for common mod card <see cref="DynamicVar" /> types.</para>
    ///     <para xml:lang="zh-CN">提供常见模组卡牌 <see cref="DynamicVar" /> 类型的工厂方法。</para>
    /// </summary>
    public static class ModCardVars
    {
        /// <summary>
        ///     <para xml:lang="en">Creates an integer dynamic variable with the specified name and value.</para>
        ///     <para xml:lang="zh-CN">创建具有指定名称和值的整数动态变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial numeric base value.</para>
        ///     <para xml:lang="zh-CN">初始数值基础值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="IntVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的 <see cref="IntVar" /> 实例。</para>
        /// </returns>
        public static IntVar Int(string name, decimal amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a string dynamic variable.</para>
        ///     <para xml:lang="zh-CN">创建字符串动态变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Initial string value.</para>
        ///     <para xml:lang="zh-CN">初始字符串值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="StringVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的 <see cref="StringVar" /> 实例。</para>
        /// </returns>
        public static StringVar String(string name, string value = "")
        {
            return new(name, value);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a Boolean dynamic variable.</para>
        ///     <para xml:lang="zh-CN">创建布尔动态变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Initial Boolean value.</para>
        ///     <para xml:lang="zh-CN">初始布尔值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="BoolVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的 <see cref="BoolVar" /> 实例。</para>
        /// </returns>
        public static BoolVar Bool(string name, bool value = false)
        {
            return new(name, value);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default card-count variable.</para>
        ///     <para xml:lang="zh-CN">创建默认卡牌数量变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial card count.</para>
        ///     <para xml:lang="zh-CN">初始卡牌数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="CardsVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="CardsVar" /> 实例。</para>
        /// </returns>
        public static CardsVar Cards(int amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named card-count variable.</para>
        ///     <para xml:lang="zh-CN">创建具名卡牌数量变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial card count.</para>
        ///     <para xml:lang="zh-CN">初始卡牌数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="CardsVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="CardsVar" /> 实例。</para>
        /// </returns>
        public static CardsVar Cards(string name, int amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default damage variable.</para>
        ///     <para xml:lang="zh-CN">创建默认伤害变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Base damage amount.</para>
        ///     <para xml:lang="zh-CN">基础伤害数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers.</para>
        ///     <para xml:lang="zh-CN">控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="DamageVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="DamageVar" /> 实例。</para>
        /// </returns>
        public static DamageVar Damage(decimal amount, ValueProp props = ValueProp.Move)
        {
            return new(amount, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named damage variable.</para>
        ///     <para xml:lang="zh-CN">创建具名伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Base damage amount.</para>
        ///     <para xml:lang="zh-CN">基础伤害数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers.</para>
        ///     <para xml:lang="zh-CN">控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="DamageVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="DamageVar" /> 实例。</para>
        /// </returns>
        public static DamageVar Damage(string name, decimal amount, ValueProp props = ValueProp.Move)
        {
            return new(name, amount, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default Osty damage variable.</para>
        ///     <para xml:lang="zh-CN">创建默认奥斯蒂伤害变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Base Osty damage amount.</para>
        ///     <para xml:lang="zh-CN">基础奥斯蒂伤害数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers.</para>
        ///     <para xml:lang="zh-CN">控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="OstyDamageVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="OstyDamageVar" /> 实例。</para>
        /// </returns>
        public static OstyDamageVar OstyDamage(decimal amount, ValueProp props = ValueProp.Move)
        {
            return new(amount, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named Osty damage variable.</para>
        ///     <para xml:lang="zh-CN">创建具名奥斯蒂伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Base Osty damage amount.</para>
        ///     <para xml:lang="zh-CN">基础奥斯蒂伤害数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers.</para>
        ///     <para xml:lang="zh-CN">控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="OstyDamageVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="OstyDamageVar" /> 实例。</para>
        /// </returns>
        public static OstyDamageVar OstyDamage(string name, decimal amount, ValueProp props = ValueProp.Move)
        {
            return new(name, amount, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default Block variable.</para>
        ///     <para xml:lang="zh-CN">创建默认格挡变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Base Block amount.</para>
        ///     <para xml:lang="zh-CN">基础格挡数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling Block modifiers.</para>
        ///     <para xml:lang="zh-CN">控制格挡修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="BlockVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="BlockVar" /> 实例。</para>
        /// </returns>
        public static BlockVar Block(decimal amount, ValueProp props = ValueProp.Move)
        {
            return new(amount, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named Block variable.</para>
        ///     <para xml:lang="zh-CN">创建具名格挡变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Base Block amount.</para>
        ///     <para xml:lang="zh-CN">基础格挡数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling Block modifiers.</para>
        ///     <para xml:lang="zh-CN">控制格挡修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="BlockVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="BlockVar" /> 实例。</para>
        /// </returns>
        public static BlockVar Block(string name, decimal amount, ValueProp props = ValueProp.Move)
        {
            return new(name, amount, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default Gold variable.</para>
        ///     <para xml:lang="zh-CN">创建默认金币变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial Gold amount.</para>
        ///     <para xml:lang="zh-CN">初始金币数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="GoldVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="GoldVar" /> 实例。</para>
        /// </returns>
        public static GoldVar Gold(int amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named Gold variable.</para>
        ///     <para xml:lang="zh-CN">创建具名金币变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial Gold amount.</para>
        ///     <para xml:lang="zh-CN">初始金币数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="GoldVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="GoldVar" /> 实例。</para>
        /// </returns>
        public static GoldVar Gold(string name, int amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default healing variable.</para>
        ///     <para xml:lang="zh-CN">创建默认治疗变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial healing amount.</para>
        ///     <para xml:lang="zh-CN">初始治疗数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="HealVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="HealVar" /> 实例。</para>
        /// </returns>
        public static HealVar Heal(decimal amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named healing variable.</para>
        ///     <para xml:lang="zh-CN">创建具名治疗变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial healing amount.</para>
        ///     <para xml:lang="zh-CN">初始治疗数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="HealVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="HealVar" /> 实例。</para>
        /// </returns>
        public static HealVar Heal(string name, decimal amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default HP-loss variable.</para>
        ///     <para xml:lang="zh-CN">创建默认生命损失变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial HP-loss amount.</para>
        ///     <para xml:lang="zh-CN">初始生命损失数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="HpLossVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="HpLossVar" /> 实例。</para>
        /// </returns>
        public static HpLossVar HpLoss(decimal amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named HP-loss variable.</para>
        ///     <para xml:lang="zh-CN">创建具名生命损失变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial HP-loss amount.</para>
        ///     <para xml:lang="zh-CN">初始生命损失数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="HpLossVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="HpLossVar" /> 实例。</para>
        /// </returns>
        public static HpLossVar HpLoss(string name, decimal amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default maximum-HP variable.</para>
        ///     <para xml:lang="zh-CN">创建默认最大生命值变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial maximum-HP amount.</para>
        ///     <para xml:lang="zh-CN">初始最大生命值数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="MaxHpVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="MaxHpVar" /> 实例。</para>
        /// </returns>
        public static MaxHpVar MaxHp(decimal amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named maximum-HP variable.</para>
        ///     <para xml:lang="zh-CN">创建具名最大生命值变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial maximum-HP amount.</para>
        ///     <para xml:lang="zh-CN">初始最大生命值数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="MaxHpVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="MaxHpVar" /> 实例。</para>
        /// </returns>
        public static MaxHpVar MaxHp(string name, decimal amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default repeat-count variable.</para>
        ///     <para xml:lang="zh-CN">创建默认重复次数变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial repeat count.</para>
        ///     <para xml:lang="zh-CN">初始重复次数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="RepeatVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="RepeatVar" /> 实例。</para>
        /// </returns>
        public static RepeatVar Repeat(int amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named repeat-count variable.</para>
        ///     <para xml:lang="zh-CN">创建具名重复次数变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial repeat count.</para>
        ///     <para xml:lang="zh-CN">初始重复次数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="RepeatVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="RepeatVar" /> 实例。</para>
        /// </returns>
        public static RepeatVar Repeat(string name, int amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default forge-count variable.</para>
        ///     <para xml:lang="zh-CN">创建默认锻造次数变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial forge amount.</para>
        ///     <para xml:lang="zh-CN">初始锻造次数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ForgeVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="ForgeVar" /> 实例。</para>
        /// </returns>
        public static ForgeVar Forge(int amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named forge-count variable.</para>
        ///     <para xml:lang="zh-CN">创建具名锻造次数变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial forge amount.</para>
        ///     <para xml:lang="zh-CN">初始锻造次数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ForgeVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="ForgeVar" /> 实例。</para>
        /// </returns>
        public static ForgeVar Forge(string name, int amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default summon-amount variable.</para>
        ///     <para xml:lang="zh-CN">创建默认召唤数量变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial summon amount.</para>
        ///     <para xml:lang="zh-CN">初始召唤数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SummonVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="SummonVar" /> 实例。</para>
        /// </returns>
        public static SummonVar Summon(decimal amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named summon-amount variable.</para>
        ///     <para xml:lang="zh-CN">创建具名召唤数量变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial summon amount.</para>
        ///     <para xml:lang="zh-CN">初始召唤数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SummonVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="SummonVar" /> 实例。</para>
        /// </returns>
        public static SummonVar Summon(string name, decimal amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default energy-icon variable.</para>
        ///     <para xml:lang="zh-CN">创建默认能量图标变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial energy count.</para>
        ///     <para xml:lang="zh-CN">初始能量数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="EnergyVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="EnergyVar" /> 实例。</para>
        /// </returns>
        public static EnergyVar Energy(int amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named energy-icon variable.</para>
        ///     <para xml:lang="zh-CN">创建具名能量图标变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial energy count.</para>
        ///     <para xml:lang="zh-CN">初始能量数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="EnergyVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="EnergyVar" /> 实例。</para>
        /// </returns>
        public static EnergyVar Energy(string name, int amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the default star-icon variable.</para>
        ///     <para xml:lang="zh-CN">创建默认辉星图标变量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial star count.</para>
        ///     <para xml:lang="zh-CN">初始辉星数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="StarsVar" /> using the default key.</para>
        ///     <para xml:lang="zh-CN">使用默认键的新 <see cref="StarsVar" /> 实例。</para>
        /// </returns>
        public static StarsVar Stars(int amount)
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named star-icon variable.</para>
        ///     <para xml:lang="zh-CN">创建具名辉星图标变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial star count.</para>
        ///     <para xml:lang="zh-CN">初始辉星数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="StarsVar" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="StarsVar" /> 实例。</para>
        /// </returns>
        public static StarsVar Stars(string name, int amount)
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a power-amount variable named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">创建以 <typeparamref name="T" /> 命名的能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type whose default key and tooltip behavior are used.</para>
        ///     <para xml:lang="zh-CN">用于决定默认键名与提示行为的能力模型类型。</para>
        /// </typeparam>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial power stack amount.</para>
        ///     <para xml:lang="zh-CN">初始能力层数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="PowerVar{T}" /> named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">以 <typeparamref name="T" /> 命名的新 <see cref="PowerVar{T}" /> 实例。</para>
        /// </returns>
        public static PowerVar<T> Power<T>(decimal amount) where T : PowerModel
        {
            return new(amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named power-amount variable.</para>
        ///     <para xml:lang="zh-CN">创建具名能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type associated with the variable.</para>
        ///     <para xml:lang="zh-CN">与该变量关联的能力模型类型。</para>
        /// </typeparam>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">Initial power stack amount.</para>
        ///     <para xml:lang="zh-CN">初始能力层数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="PowerVar{T}" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="PowerVar{T}" /> 实例。</para>
        /// </returns>
        public static PowerVar<T> Power<T>(string name, decimal amount) where T : PowerModel
        {
            return new(name, amount);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a <see cref="ComputedDynamicVar" /> with optional preview-specific evaluation.</para>
        ///     <para xml:lang="zh-CN">创建可指定预览求值逻辑的 <see cref="ComputedDynamicVar" />。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current value from the owning card, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌计算当前值；卡牌可能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="previewValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar Computed(
            string name,
            decimal baseValue,
            Func<CardModel?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewValueFactory = null)
        {
            return new(name, baseValue, currentValueFactory, previewValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target-aware <see cref="ComputedDynamicVar" />.</para>
        ///     <para xml:lang="zh-CN">创建支持目标感知求值的 <see cref="ComputedDynamicVar" />。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current value from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算当前值。</para>
        /// </param>
        /// <param name="previewValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new target-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持目标感知的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar Computed(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewValueFactory = null)
        {
            return new(name, baseValue, currentValueFactory, previewValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed variable from a context-aware evaluator.</para>
        ///     <para xml:lang="zh-CN">使用上下文感知求值器创建计算型变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator invoked for both current-value and preview calculations.</para>
        ///     <para xml:lang="zh-CN">在计算当前值与预览值时调用的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的上下文感知 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar Computed(
            string name,
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m)
        {
            return new(name, baseValue, factory);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a computed energy-icon variable compatible with the game's <c>energyIcons</c>
        ///         formatter.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建兼容游戏 <c>energyIcons</c> 格式化器的计算型能量图标变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current energy count from the owning card, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌计算当前能量数量；卡牌可能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="previewValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ComputedEnergyVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的 <see cref="ComputedEnergyVar" /> 实例。</para>
        /// </returns>
        public static ComputedEnergyVar ComputedEnergy(
            string name,
            decimal baseValue,
            Func<CardModel?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewValueFactory = null)
        {
            return new(name, baseValue, currentValueFactory, previewValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target-aware computed energy-icon variable.</para>
        ///     <para xml:lang="zh-CN">创建支持目标感知求值的计算型能量图标变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current energy count from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算当前能量数量。</para>
        /// </param>
        /// <param name="previewValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new target-aware <see cref="ComputedEnergyVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持目标感知的 <see cref="ComputedEnergyVar" /> 实例。</para>
        /// </returns>
        public static ComputedEnergyVar ComputedEnergy(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewValueFactory = null)
        {
            return new(name, baseValue, currentValueFactory, previewValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a context-aware computed energy-icon variable.</para>
        ///     <para xml:lang="zh-CN">创建上下文感知的计算型能量图标变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator invoked for both current-value and preview calculations.</para>
        ///     <para xml:lang="zh-CN">在计算当前值与预览值时调用的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context-aware <see cref="ComputedEnergyVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的上下文感知 <see cref="ComputedEnergyVar" /> 实例。</para>
        /// </returns>
        public static ComputedEnergyVar ComputedEnergy(
            string name,
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m)
        {
            return new(name, baseValue, factory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed star-icon variable compatible with the game's <c>starIcons</c> formatter.</para>
        ///     <para xml:lang="zh-CN">创建兼容游戏 <c>starIcons</c> 格式化器的计算型辉星图标变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current star count from the owning card, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌计算当前辉星数量；卡牌可能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="previewValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ComputedStarsVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的 <see cref="ComputedStarsVar" /> 实例。</para>
        /// </returns>
        public static ComputedStarsVar ComputedStars(
            string name,
            decimal baseValue,
            Func<CardModel?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewValueFactory = null)
        {
            return new(name, baseValue, currentValueFactory, previewValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target-aware computed star-icon variable.</para>
        ///     <para xml:lang="zh-CN">创建支持目标感知求值的计算型辉星图标变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current star count from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算当前辉星数量。</para>
        /// </param>
        /// <param name="previewValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new target-aware <see cref="ComputedStarsVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持目标感知的 <see cref="ComputedStarsVar" /> 实例。</para>
        /// </returns>
        public static ComputedStarsVar ComputedStars(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewValueFactory = null)
        {
            return new(name, baseValue, currentValueFactory, previewValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a context-aware computed star-icon variable.</para>
        ///     <para xml:lang="zh-CN">创建上下文感知的计算型辉星图标变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator invoked for both current-value and preview calculations.</para>
        ///     <para xml:lang="zh-CN">在计算当前值与预览值时调用的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context-aware <see cref="ComputedStarsVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的上下文感知 <see cref="ComputedStarsVar" /> 实例。</para>
        /// </returns>
        public static ComputedStarsVar ComputedStars(
            string name,
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m)
        {
            return new(name, baseValue, factory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed power-amount variable named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">创建以 <typeparamref name="T" /> 命名的计算型能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type whose name is used as the variable key.</para>
        ///     <para xml:lang="zh-CN">将其类型名用作变量键的能力模型类型。</para>
        /// </typeparam>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current power amount from the owning card, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌计算当前能力层数；卡牌可能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ComputedPowerVar{T}" /> named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">以 <typeparamref name="T" /> 命名的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPower<T>(
            decimal baseValue,
            Func<CardModel?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory = null)
            where T : PowerModel
        {
            return new(baseValue, currentValueFactory, previewBaseValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named computed power-amount variable.</para>
        ///     <para xml:lang="zh-CN">创建具名计算型能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type associated with the variable.</para>
        ///     <para xml:lang="zh-CN">与该变量关联的能力模型类型。</para>
        /// </typeparam>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current power amount from the owning card, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌计算当前能力层数；卡牌可能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ComputedPowerVar{T}" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPower<T>(
            string name,
            decimal baseValue,
            Func<CardModel?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory = null)
            where T : PowerModel
        {
            return new(name, baseValue, currentValueFactory, previewBaseValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target-aware computed power-amount variable named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">创建以 <typeparamref name="T" /> 命名且支持目标感知求值的计算型能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type whose name is used as the variable key.</para>
        ///     <para xml:lang="zh-CN">将其类型名用作变量键的能力模型类型。</para>
        /// </typeparam>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current power amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算当前能力层数。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new target-aware <see cref="ComputedPowerVar{T}" /> named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">以 <typeparamref name="T" /> 命名且支持目标感知的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPower<T>(
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory = null)
            where T : PowerModel
        {
            return new(baseValue, currentValueFactory, previewBaseValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named, target-aware computed power-amount variable.</para>
        ///     <para xml:lang="zh-CN">创建具名且支持目标感知求值的计算型能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type associated with the variable.</para>
        ///     <para xml:lang="zh-CN">与该变量关联的能力模型类型。</para>
        /// </typeparam>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current power amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算当前能力层数。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new target-aware <see cref="ComputedPowerVar{T}" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 且支持目标感知的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPower<T>(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory = null)
            where T : PowerModel
        {
            return new(name, baseValue, currentValueFactory, previewBaseValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a context-aware computed power-amount variable named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">创建以 <typeparamref name="T" /> 命名的上下文感知计算型能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type whose name is used as the variable key.</para>
        ///     <para xml:lang="zh-CN">将其类型名用作变量键的能力模型类型。</para>
        /// </typeparam>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator invoked for both current-value and preview calculations.</para>
        ///     <para xml:lang="zh-CN">在计算当前值与预览值时调用的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context-aware <see cref="ComputedPowerVar{T}" /> named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">以 <typeparamref name="T" /> 命名的上下文感知 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPower<T>(
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m)
            where T : PowerModel
        {
            return new(typeof(T).Name, baseValue, factory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named, context-aware computed power-amount variable.</para>
        ///     <para xml:lang="zh-CN">创建具名的上下文感知计算型能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type associated with the variable.</para>
        ///     <para xml:lang="zh-CN">与该变量关联的能力模型类型。</para>
        /// </typeparam>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator invoked for both current-value and preview calculations.</para>
        ///     <para xml:lang="zh-CN">在计算当前值与预览值时调用的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context-aware <see cref="ComputedPowerVar{T}" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 的上下文感知 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPower<T>(
            string name,
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m)
            where T : PowerModel
        {
            return new(name, baseValue, factory);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a computed power-amount variable whose previews pass through
        ///         <see cref="Hook.ModifyPowerAmountGiven" /> when global hooks are enabled and combat context is
        ///         available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建计算型能力层数变量；启用全局钩子且存在战斗上下文时，预览值会经过
        ///         <see cref="Hook.ModifyPowerAmountGiven" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type whose name is used as the variable key and hook power parameter.</para>
        ///     <para xml:lang="zh-CN">同时用作变量键和钩子能力参数的能力模型类型。</para>
        /// </typeparam>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the unmodified power amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算修正前的能力层数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new hook-aware <see cref="ComputedPowerVar{T}" /> named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">以 <typeparamref name="T" /> 命名且支持钩子修正的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPowerAmountGiven<T>(
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory)
            where T : PowerModel
        {
            return ComputedPowerAmountGivenCore<T>(typeof(T).Name, baseValue, currentValueFactory, null);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a named computed power-amount variable whose previews pass through
        ///         <see cref="Hook.ModifyPowerAmountGiven" /> when global hooks are enabled and combat context is
        ///         available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建具名计算型能力层数变量；启用全局钩子且存在战斗上下文时，预览值会经过
        ///         <see cref="Hook.ModifyPowerAmountGiven" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type passed to <see cref="Hook.ModifyPowerAmountGiven" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <see cref="Hook.ModifyPowerAmountGiven" /> 的能力模型类型。</para>
        /// </typeparam>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the unmodified power amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算修正前的能力层数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new hook-aware <see cref="ComputedPowerVar{T}" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 且支持钩子修正的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPowerAmountGiven<T>(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory)
            where T : PowerModel
        {
            return ComputedPowerAmountGivenCore<T>(name, baseValue, currentValueFactory, null);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed power-amount variable with preview-specific base-value evaluation.</para>
        ///     <para xml:lang="zh-CN">创建支持预览专用基础值求值的计算型能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type whose name is used as the variable key and hook power parameter.</para>
        ///     <para xml:lang="zh-CN">同时用作变量键和钩子能力参数的能力模型类型。</para>
        /// </typeparam>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current unmodified power amount from the owning card and target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和目标计算修正前的当前能力层数。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Computes the pre-hook base amount during card previews.</para>
        ///     <para xml:lang="zh-CN">在卡牌预览期间计算钩子修正前的基础能力层数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new hook-aware <see cref="ComputedPowerVar{T}" /> named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">以 <typeparamref name="T" /> 命名且支持钩子修正的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPowerAmountGiven<T>(
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory)
            where T : PowerModel
        {
            return ComputedPowerAmountGivenCore<T>(
                typeof(T).Name,
                baseValue,
                currentValueFactory,
                previewBaseValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named computed power-amount variable with preview-specific base-value evaluation.</para>
        ///     <para xml:lang="zh-CN">创建支持预览专用基础值求值的具名计算型能力层数变量。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type passed to <see cref="Hook.ModifyPowerAmountGiven" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <see cref="Hook.ModifyPowerAmountGiven" /> 的能力模型类型。</para>
        /// </typeparam>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current unmodified power amount from the owning card and target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和目标计算修正前的当前能力层数。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Computes the pre-hook base amount during card previews.</para>
        ///     <para xml:lang="zh-CN">在卡牌预览期间计算钩子修正前的基础能力层数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new hook-aware <see cref="ComputedPowerVar{T}" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 且支持钩子修正的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPowerAmountGiven<T>(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory)
            where T : PowerModel
        {
            return ComputedPowerAmountGivenCore<T>(name, baseValue, currentValueFactory, previewBaseValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a context-aware computed power amount whose previews pass through
        ///         <see cref="Hook.ModifyPowerAmountGiven" /> when requested and combat context is available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建上下文感知的计算型能力层数；请求全局钩子且存在战斗上下文时，预览值会经过
        ///         <see cref="Hook.ModifyPowerAmountGiven" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type whose name is used as the variable key and hook power parameter.</para>
        ///     <para xml:lang="zh-CN">同时用作变量键和钩子能力参数的能力模型类型。</para>
        /// </typeparam>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator producing the unmodified power amount.</para>
        ///     <para xml:lang="zh-CN">生成修正前能力层数的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context- and hook-aware <see cref="ComputedPowerVar{T}" /> named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">以 <typeparamref name="T" /> 命名且支持上下文与钩子修正的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPowerAmountGiven<T>(
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m)
            where T : PowerModel
        {
            return ComputedPowerAmountGiven<T>(typeof(T).Name, factory, baseValue);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a named, context-aware computed power amount whose previews pass through
        ///         <see cref="Hook.ModifyPowerAmountGiven" /> when requested and combat context is available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建具名的上下文感知计算型能力层数；请求全局钩子且存在战斗上下文时，预览值会经过
        ///         <see cref="Hook.ModifyPowerAmountGiven" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type passed to <see cref="Hook.ModifyPowerAmountGiven" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <see cref="Hook.ModifyPowerAmountGiven" /> 的能力模型类型。</para>
        /// </typeparam>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator producing the unmodified power amount.</para>
        ///     <para xml:lang="zh-CN">生成修正前能力层数的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context- and hook-aware <see cref="ComputedPowerVar{T}" /> bound to <paramref name="name" />.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="name" /> 且支持上下文与钩子修正的新 <see cref="ComputedPowerVar{T}" /> 实例。</para>
        /// </returns>
        public static ComputedPowerVar<T> ComputedPowerAmountGiven<T>(
            string name,
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m)
            where T : PowerModel
        {
            ArgumentNullException.ThrowIfNull(factory);

            return new(
                name,
                baseValue,
                context => CalculatePowerAmountGivenPreview<T>(context, factory(context)));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a computed damage variable whose previews pass through <see cref="Hook.ModifyDamage" /> when
        ///         global hooks are enabled and run and combat context are available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建计算型伤害变量；启用全局钩子且存在单局与战斗上下文时，预览值会经过
        ///         <see cref="Hook.ModifyDamage" />。
        ///     </para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the unmodified damage amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算修正前的伤害数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new damage-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持伤害修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedDamage(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedDamageCore(name, baseValue, currentValueFactory, null, card => card.Owner.Creature, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed damage variable with preview-specific base-value evaluation.</para>
        ///     <para xml:lang="zh-CN">创建支持预览专用基础值求值的计算型伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current unmodified damage amount from the owning card and target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和目标计算修正前的当前伤害数值。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Computes the pre-hook base damage during card previews.</para>
        ///     <para xml:lang="zh-CN">在卡牌预览期间计算钩子修正前的基础伤害数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new damage-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持伤害修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedDamage(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedDamageCore(
                name,
                baseValue,
                currentValueFactory,
                previewBaseValueFactory,
                card => card.Owner.Creature,
                props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed damage variable whose value does not depend on a target.</para>
        ///     <para xml:lang="zh-CN">创建数值不依赖目标的计算型伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the unmodified damage amount from the owning card, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌计算修正前的伤害数值；卡牌可能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new damage-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持伤害修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedDamage(
            string name,
            decimal baseValue,
            Func<CardModel?, decimal> currentValueFactory,
            ValueProp props = ValueProp.Move)
        {
            ArgumentNullException.ThrowIfNull(currentValueFactory);

            return ComputedDamage(name, baseValue, (card, _) => currentValueFactory(card), props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed damage variable with a custom damage dealer, such as Osty.</para>
        ///     <para xml:lang="zh-CN">创建可自定义伤害来源（例如奥斯蒂）的计算型伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the unmodified damage amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算修正前的伤害数值。</para>
        /// </param>
        /// <param name="dealerFactory">
        ///     <para xml:lang="en">Resolves the creature dealing damage for preview hook evaluation.</para>
        ///     <para xml:lang="zh-CN">为预览钩子求值解析造成伤害的生物。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new damage-aware <see cref="ComputedDynamicVar" /> using <paramref name="dealerFactory" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="dealerFactory" /> 且支持伤害修正的新 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedDamage(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel, Creature?> dealerFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedDamageCore(name, baseValue, currentValueFactory, null, dealerFactory, props);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a computed damage variable with a custom dealer and preview-specific base-value
        ///         evaluation.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建可自定义伤害来源且支持预览专用基础值求值的计算型伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current unmodified damage amount from the owning card and target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和目标计算修正前的当前伤害数值。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Computes the pre-hook base damage during card previews.</para>
        ///     <para xml:lang="zh-CN">在卡牌预览期间计算钩子修正前的基础伤害数值。</para>
        /// </param>
        /// <param name="dealerFactory">
        ///     <para xml:lang="en">Resolves the creature dealing damage for preview hook evaluation.</para>
        ///     <para xml:lang="zh-CN">为预览钩子求值解析造成伤害的生物。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new damage-aware <see cref="ComputedDynamicVar" /> using <paramref name="dealerFactory" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="dealerFactory" /> 且支持伤害修正的新 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedDamage(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory,
            Func<CardModel, Creature?> dealerFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedDamageCore(
                name,
                baseValue,
                currentValueFactory,
                previewBaseValueFactory,
                dealerFactory,
                props);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a context-aware computed damage variable whose previews apply enchantment modifiers and,
        ///         when requested context is available, normal damage hooks.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建上下文感知的计算型伤害变量；预览值会应用附魔修正，并在请求钩子且所需上下文可用时应用普通伤害钩子。
        ///     </para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator producing the unmodified damage amount.</para>
        ///     <para xml:lang="zh-CN">生成修正前伤害数值的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context- and damage-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持上下文与伤害修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedDamage(
            string name,
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m,
            ValueProp props = ValueProp.Move)
        {
            return ComputedDamageFromContextCore(
                name,
                baseValue,
                factory,
                static context => context.SourceCreature,
                props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a context-aware computed damage variable with a custom damage dealer.</para>
        ///     <para xml:lang="zh-CN">创建可自定义伤害来源的上下文感知计算型伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator producing the unmodified damage amount.</para>
        ///     <para xml:lang="zh-CN">生成修正前伤害数值的上下文感知求值器。</para>
        /// </param>
        /// <param name="dealerFactory">
        ///     <para xml:lang="en">Resolves the creature dealing damage from the evaluation context.</para>
        ///     <para xml:lang="zh-CN">从求值上下文中解析造成伤害的生物。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context- and damage-aware <see cref="ComputedDynamicVar" /> using <paramref name="dealerFactory" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="dealerFactory" /> 且支持上下文与伤害修正的新 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedDamage(
            string name,
            ComputedDynamicVarFactory factory,
            Func<ComputedDynamicVarContext, Creature?> dealerFactory,
            decimal baseValue = 0m,
            ValueProp props = ValueProp.Move)
        {
            return ComputedDamageFromContextCore(name, baseValue, factory, dealerFactory, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed damage variable whose damage dealer is the owner's Osty.</para>
        ///     <para xml:lang="zh-CN">创建伤害来源为拥有者奥斯蒂的计算型伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the unmodified Osty damage amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算修正前的奥斯蒂伤害数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new Osty damage-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持奥斯蒂伤害修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedOstyDamage(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedDamageCore(name, baseValue, currentValueFactory, null, card => card.Owner.Osty, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed Osty damage variable with preview-specific base-value evaluation.</para>
        ///     <para xml:lang="zh-CN">创建支持预览专用基础值求值的奥斯蒂计算型伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current unmodified Osty damage amount from the owning card and target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和目标计算修正前的当前奥斯蒂伤害数值。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Computes the pre-hook base Osty damage during card previews.</para>
        ///     <para xml:lang="zh-CN">在卡牌预览期间计算钩子修正前的基础奥斯蒂伤害数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new Osty damage-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持奥斯蒂伤害修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedOstyDamage(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedDamageCore(
                name,
                baseValue,
                currentValueFactory,
                previewBaseValueFactory,
                card => card.Owner.Osty,
                props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates context-aware computed damage whose dealer is the owner's Osty.</para>
        ///     <para xml:lang="zh-CN">创建伤害来源为拥有者奥斯蒂的上下文感知计算型伤害变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator producing the unmodified Osty damage amount.</para>
        ///     <para xml:lang="zh-CN">生成修正前奥斯蒂伤害数值的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling damage modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制伤害修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context- and Osty damage-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持上下文与奥斯蒂伤害修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedOstyDamage(
            string name,
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m,
            ValueProp props = ValueProp.Move)
        {
            return ComputedDamageFromContextCore(
                name,
                baseValue,
                factory,
                static context => context.Player?.Osty,
                props);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a computed Block variable whose previews pass through <see cref="Hook.ModifyBlock" /> when
        ///         global hooks are enabled and combat context is available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建计算型格挡变量；启用全局钩子且存在战斗上下文时，预览值会经过
        ///         <see cref="Hook.ModifyBlock" />。
        ///     </para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the unmodified Block amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算修正前的格挡数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling Block modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制格挡修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new Block-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持格挡修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedBlock(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedBlockCore(name, baseValue, currentValueFactory, null, card => card.Owner.Creature, props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed Block variable with preview-specific base-value evaluation.</para>
        ///     <para xml:lang="zh-CN">创建支持预览专用基础值求值的计算型格挡变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current unmodified Block amount from the owning card and target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和目标计算修正前的当前格挡数值。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Computes the pre-hook base Block during card previews.</para>
        ///     <para xml:lang="zh-CN">在卡牌预览期间计算钩子修正前的基础格挡数值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling Block modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制格挡修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new Block-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持格挡修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedBlock(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedBlockCore(
                name,
                baseValue,
                currentValueFactory,
                previewBaseValueFactory,
                card => card.Owner.Creature,
                props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed Block variable whose value does not depend on a target.</para>
        ///     <para xml:lang="zh-CN">创建数值不依赖目标的计算型格挡变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the unmodified Block amount from the owning card, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌计算修正前的格挡数值；卡牌可能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling Block modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制格挡修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new Block-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持格挡修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedBlock(
            string name,
            decimal baseValue,
            Func<CardModel?, decimal> currentValueFactory,
            ValueProp props = ValueProp.Move)
        {
            ArgumentNullException.ThrowIfNull(currentValueFactory);

            return ComputedBlock(name, baseValue, (card, _) => currentValueFactory(card), props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a computed Block variable with a custom receiver.</para>
        ///     <para xml:lang="zh-CN">创建可自定义格挡接收者的计算型格挡变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the unmodified Block amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算修正前的格挡数值。</para>
        /// </param>
        /// <param name="blockTargetFactory">
        ///     <para xml:lang="en">Resolves the creature receiving Block for preview hook evaluation.</para>
        ///     <para xml:lang="zh-CN">为预览钩子求值解析获得格挡的生物。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling Block modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制格挡修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new Block-aware <see cref="ComputedDynamicVar" /> using <paramref name="blockTargetFactory" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="blockTargetFactory" /> 且支持格挡修正的新 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedBlock(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel, Creature> blockTargetFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedBlockCore(name, baseValue, currentValueFactory, null, blockTargetFactory, props);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a computed Block variable with a custom receiver and preview-specific base-value
        ///         evaluation.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建可自定义格挡接收者且支持预览专用基础值求值的计算型格挡变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current unmodified Block amount from the owning card and target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和目标计算修正前的当前格挡数值。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Computes the pre-hook base Block during card previews.</para>
        ///     <para xml:lang="zh-CN">在卡牌预览期间计算钩子修正前的基础格挡数值。</para>
        /// </param>
        /// <param name="blockTargetFactory">
        ///     <para xml:lang="en">Resolves the creature receiving Block for preview hook evaluation.</para>
        ///     <para xml:lang="zh-CN">为预览钩子求值解析获得格挡的生物。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling Block modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制格挡修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new Block-aware <see cref="ComputedDynamicVar" /> using <paramref name="blockTargetFactory" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="blockTargetFactory" /> 且支持格挡修正的新 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedBlock(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory,
            Func<CardModel, Creature> blockTargetFactory,
            ValueProp props = ValueProp.Move)
        {
            return ComputedBlockCore(
                name,
                baseValue,
                currentValueFactory,
                previewBaseValueFactory,
                blockTargetFactory,
                props);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a context-aware computed Block variable whose previews apply enchantment modifiers and,
        ///         when requested context is available, normal Block hooks.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建上下文感知的计算型格挡变量；预览值会应用附魔修正，并在请求钩子且所需上下文可用时应用普通格挡钩子。
        ///     </para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator producing the unmodified Block amount.</para>
        ///     <para xml:lang="zh-CN">生成修正前格挡数值的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling Block modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制格挡修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context- and Block-aware <see cref="ComputedDynamicVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">新创建的支持上下文与格挡修正的 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedBlock(
            string name,
            ComputedDynamicVarFactory factory,
            decimal baseValue = 0m,
            ValueProp props = ValueProp.Move)
        {
            return ComputedBlockFromContextCore(
                name,
                baseValue,
                factory,
                static context => context.SourceCreature,
                props);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a context-aware computed Block variable with a custom receiver.</para>
        ///     <para xml:lang="zh-CN">创建可自定义接收者的上下文感知计算型格挡变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Context-aware evaluator producing the unmodified Block amount.</para>
        ///     <para xml:lang="zh-CN">生成修正前格挡数值的上下文感知求值器。</para>
        /// </param>
        /// <param name="blockTargetFactory">
        ///     <para xml:lang="en">Resolves the creature receiving Block from the evaluation context.</para>
        ///     <para xml:lang="zh-CN">从求值上下文中解析获得格挡的生物。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">Value property flags controlling Block modifiers during preview calculation.</para>
        ///     <para xml:lang="zh-CN">在预览计算期间控制格挡修正规则的数值属性标志。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new context- and Block-aware <see cref="ComputedDynamicVar" /> using <paramref name="blockTargetFactory" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="blockTargetFactory" /> 且支持上下文与格挡修正的新 <see cref="ComputedDynamicVar" /> 实例。</para>
        /// </returns>
        public static ComputedDynamicVar ComputedBlock(
            string name,
            ComputedDynamicVarFactory factory,
            Func<ComputedDynamicVarContext, Creature?> blockTargetFactory,
            decimal baseValue = 0m,
            ValueProp props = ValueProp.Move)
        {
            return ComputedBlockFromContextCore(name, baseValue, factory, blockTargetFactory, props);
        }

        private static ComputedDynamicVar ComputedDamageFromContextCore(
            string name,
            decimal baseValue,
            ComputedDynamicVarFactory factory,
            Func<ComputedDynamicVarContext, Creature?> dealerFactory,
            ValueProp props)
        {
            ArgumentNullException.ThrowIfNull(factory);
            ArgumentNullException.ThrowIfNull(dealerFactory);

            return Computed(
                name,
                context => CalculateDamagePreview(
                    context,
                    factory(context),
                    dealerFactory,
                    props),
                baseValue);
        }

        private static ComputedDynamicVar ComputedBlockFromContextCore(
            string name,
            decimal baseValue,
            ComputedDynamicVarFactory factory,
            Func<ComputedDynamicVarContext, Creature?> blockTargetFactory,
            ValueProp props)
        {
            ArgumentNullException.ThrowIfNull(factory);
            ArgumentNullException.ThrowIfNull(blockTargetFactory);

            return Computed(
                name,
                context => CalculateBlockPreview(
                    context,
                    factory(context),
                    blockTargetFactory,
                    props),
                baseValue);
        }

        private static ComputedDynamicVar ComputedDamageCore(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory,
            Func<CardModel, Creature?> dealerFactory,
            ValueProp props)
        {
            ArgumentNullException.ThrowIfNull(currentValueFactory);
            ArgumentNullException.ThrowIfNull(dealerFactory);

            return Computed(
                name,
                baseValue,
                currentValueFactory,
                (card, previewMode, target, runGlobalHooks) => CalculateDamagePreview(
                    card,
                    previewMode,
                    target,
                    runGlobalHooks,
                    previewBaseValueFactory ?? ((previewCard, _, previewTarget, _) =>
                        currentValueFactory(previewCard, previewTarget)),
                    dealerFactory,
                    props));
        }

        private static ComputedPowerVar<T> ComputedPowerAmountGivenCore<T>(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory)
            where T : PowerModel
        {
            ArgumentNullException.ThrowIfNull(currentValueFactory);

            return new(
                name,
                baseValue,
                currentValueFactory,
                (card, previewMode, target, runGlobalHooks) => CalculatePowerAmountGivenPreview<T>(
                    card,
                    previewMode,
                    target,
                    runGlobalHooks,
                    previewBaseValueFactory ?? ((previewCard, _, previewTarget, _) =>
                        currentValueFactory(previewCard, previewTarget))));
        }

        private static ComputedDynamicVar ComputedBlockCore(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory,
            Func<CardModel, Creature> blockTargetFactory,
            ValueProp props)
        {
            ArgumentNullException.ThrowIfNull(currentValueFactory);
            ArgumentNullException.ThrowIfNull(blockTargetFactory);

            return Computed(
                name,
                baseValue,
                currentValueFactory,
                (card, previewMode, target, runGlobalHooks) => CalculateBlockPreview(
                    card,
                    previewMode,
                    target,
                    runGlobalHooks,
                    previewBaseValueFactory ?? ((previewCard, _, previewTarget, _) =>
                        currentValueFactory(previewCard, previewTarget)),
                    blockTargetFactory,
                    props));
        }

        private static decimal CalculateDamagePreview(
            CardModel? card,
            CardPreviewMode previewMode,
            Creature? target,
            bool runGlobalHooks,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory,
            Func<CardModel, Creature?> dealerFactory,
            ValueProp props)
        {
            var value = previewBaseValueFactory(card, previewMode, target, runGlobalHooks);
            if (card is null) return Math.Max(value, 0m);

            if (runGlobalHooks && card.RunState is { } runState)
            {
                var combatState = card.CombatState ?? card.Owner.Creature.CombatState;
                return Math.Max(
                    Hook.ModifyDamage(
                        runState,
                        combatState,
                        target,
                        dealerFactory(card),
                        value,
                        props,
                        card,
#if STS2_AT_LEAST_0_108_0
                        null,
#endif
                        ModifyDamageHookType.All,
                        previewMode,
                        out _),
                    0m);
            }

            if (card.Enchantment is not { } enchantment) return Math.Max(value, 0m);
            value += enchantment.EnchantDamageAdditive(value, props);
            value *= enchantment.EnchantDamageMultiplicative(value, props);

            return Math.Max(value, 0m);
        }

        private static decimal CalculateDamagePreview(
            ComputedDynamicVarContext context,
            decimal value,
            Func<ComputedDynamicVarContext, Creature?> dealerFactory,
            ValueProp props)
        {
            if (context.PreviewMode is not { } previewMode || context.Card is not { } card)
                return Math.Max(value, 0m);

            var enchantedValue = value;
            if (card.Enchantment is { } enchantment)
            {
                enchantedValue += enchantment.EnchantDamageAdditive(enchantedValue, props);
                enchantedValue *= enchantment.EnchantDamageMultiplicative(enchantedValue, props);
                if (!context.IsEnchantmentPreview)
                    context.Variable.EnchantedValue = enchantedValue;
            }

            if (!context.RunGlobalHooks || context.RunState is not { } runState ||
                context.CombatState is not { } combatState)
                return Math.Max(enchantedValue, 0m);

            return Math.Max(
                Hook.ModifyDamage(
                    runState,
                    combatState,
                    context.Target,
                    dealerFactory(context),
                    value,
                    props,
                    card,
#if STS2_AT_LEAST_0_108_0
                    null,
#endif
                    ModifyDamageHookType.All,
                    previewMode,
                    out _),
                0m);
        }

        private static decimal CalculatePowerAmountGivenPreview<T>(
            CardModel? card,
            CardPreviewMode previewMode,
            Creature? target,
            bool runGlobalHooks,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory)
            where T : PowerModel
        {
            var value = previewBaseValueFactory(card, previewMode, target, runGlobalHooks);
            if (card is null) return value;

            return runGlobalHooks && card.CombatState is { } combatState
                ? Hook.ModifyPowerAmountGiven(
                    combatState,
                    ModelDb.Power<T>(),
                    card.Owner.Creature,
                    value,
                    target,
                    card,
                    out _)
                : value;
        }

        private static decimal CalculatePowerAmountGivenPreview<T>(
            ComputedDynamicVarContext context,
            decimal value)
            where T : PowerModel
        {
            if (!context.IsPreview || !context.RunGlobalHooks || context.Card is not { } card ||
                context.CombatState is not { } combatState || context.SourceCreature is not { } source)
                return value;

            return Hook.ModifyPowerAmountGiven(
                combatState,
                ModelDb.Power<T>(),
                source,
                value,
                context.Target,
                card,
                out _);
        }

        private static decimal CalculateBlockPreview(
            CardModel? card,
            CardPreviewMode previewMode,
            Creature? target,
            bool runGlobalHooks,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal> previewBaseValueFactory,
            Func<CardModel, Creature> blockTargetFactory,
            ValueProp props)
        {
            var value = previewBaseValueFactory(card, previewMode, target, runGlobalHooks);
            if (card is null) return value;

            if (runGlobalHooks && card.CombatState is { } combatState)
                return Hook.ModifyBlock(
                    combatState,
                    blockTargetFactory(card),
                    value,
                    props,
                    card,
                    null,
                    out _);

            if (card.Enchantment is not { } enchantment) return value;
            value += enchantment.EnchantBlockAdditive(value);
            value *= enchantment.EnchantBlockMultiplicative(value);

            return value;
        }

        private static decimal CalculateBlockPreview(
            ComputedDynamicVarContext context,
            decimal value,
            Func<ComputedDynamicVarContext, Creature?> blockTargetFactory,
            ValueProp props)
        {
            if (!context.IsPreview || context.Card is not { } card)
                return value;

            var enchantedValue = value;
            if (card.Enchantment is { } enchantment)
            {
                enchantedValue += enchantment.EnchantBlockAdditive(enchantedValue);
                enchantedValue *= enchantment.EnchantBlockMultiplicative(enchantedValue);
                if (!context.IsEnchantmentPreview)
                    context.Variable.EnchantedValue = enchantedValue;
            }

            if (!context.RunGlobalHooks || context.CombatState is not { } combatState ||
                blockTargetFactory(context) is not { } receiver)
                return enchantedValue;

            return Hook.ModifyBlock(
                combatState,
                receiver,
                value,
                props,
                card,
                null,
                out _);
        }
    }
}
