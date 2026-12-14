using System.Reflection;
using System.Text.Json.Nodes;
using STS2RitsuLib.Utils.Persistence.Migration;

namespace STS2RitsuLib.Utils.Persistence.Interop
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Adapts an object that defines <c>FromVersion</c>, <c>ToVersion</c>, and
    ///         <c>Migrate(JsonObject)</c> to <see cref="IMigration" /> without requiring its type to reference RitsuLib.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将定义了 <c>FromVersion</c>、<c>ToVersion</c> 和 <c>Migrate(JsonObject)</c> 的对象适配为
    ///         <see cref="IMigration" />，而无需其类型引用 RitsuLib。
    ///     </para>
    /// </summary>
    public sealed class InteropMigrationAdapter : IMigration
    {
        private readonly Func<JsonObject, bool> _migrate;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an adapter for an existing migration instance that defines the required version members
        ///         and migration method.
        ///     </para>
        ///     <para xml:lang="zh-CN">为定义了所需版本成员和迁移方法的现有迁移实例创建适配器。</para>
        /// </summary>
        /// <param name="instance">
        ///     <para xml:lang="en">
        ///         Migration object exposing integer <c>FromVersion</c> and <c>ToVersion</c> properties or fields and
        ///         an instance <c>bool Migrate(JsonObject)</c> method.
        ///     </para>
        ///     <para xml:lang="zh-CN">公开整型 <c>FromVersion</c> 与 <c>ToVersion</c> 属性或字段以及 <c>bool Migrate(JsonObject)</c> 实例方法的迁移对象。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="instance" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="instance" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="instance" /> does not declare the required <c>FromVersion</c>,
        ///         <c>ToVersion</c>, or <c>bool Migrate(JsonObject)</c> members.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="instance" /> 未声明所需的 <c>FromVersion</c>、<c>ToVersion</c> 或 <c>bool Migrate(JsonObject)</c> 成员时引发。</para>
        /// </exception>
        public InteropMigrationAdapter(object instance)
        {
            ArgumentNullException.ThrowIfNull(instance);
            var type = instance.GetType();

            FromVersion = ReadIntMember(type, instance, "FromVersion");
            ToVersion = ReadIntMember(type, instance, "ToVersion");

            var migrate = type.GetMethod(
                "Migrate",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                [typeof(JsonObject)]);

            if (migrate == null || migrate.ReturnType != typeof(bool))
                throw new InvalidOperationException(
                    $"Migration type '{type.FullName}' must declare 'bool Migrate(JsonObject data)'.");

            _migrate = (Func<JsonObject, bool>)Delegate.CreateDelegate(typeof(Func<JsonObject, bool>), instance,
                migrate);
        }

        /// <inheritdoc />
        public int FromVersion { get; }

        /// <inheritdoc />
        public int ToVersion { get; }

        /// <inheritdoc />
        public bool Migrate(JsonObject data)
        {
            return _migrate(data);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to invoke a parameterless constructor for the migration type and wrap the resulting
        ///         instance.
        ///     </para>
        ///     <para xml:lang="zh-CN">尝试调用迁移类型的无参构造函数，并包装所创建的实例。</para>
        /// </summary>
        /// <param name="migrationType">
        ///     <para xml:lang="en">Non-abstract class type declaring a public parameterless constructor to instantiate and adapt.</para>
        ///     <para xml:lang="zh-CN">声明了公共无参构造函数、用于实例化并适配的非抽象类类型。</para>
        /// </param>
        /// <param name="adapter">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the created
        ///         <see cref="InteropMigrationAdapter" />; otherwise, <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收创建的 <see cref="InteropMigrationAdapter" />；否则为
        ///         <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="migrationType" /> was instantiated and adapted
        ///         successfully; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">成功实例化并适配 <paramref name="migrationType" /> 时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool TryCreateFromType(Type migrationType, out InteropMigrationAdapter? adapter)
        {
            adapter = null;
            try
            {
                if (migrationType is not { IsClass: true } || migrationType.IsAbstract)
                    return false;

                var ctor = migrationType.GetConstructor(Type.EmptyTypes);
                if (ctor == null)
                    return false;

                var instance = Activator.CreateInstance(migrationType);
                if (instance == null)
                    return false;

                adapter = new(instance);
                return true;
            }
            catch
            {
                adapter = null;
                return false;
            }
        }

        private static int ReadIntMember(Type type, object instance, string name)
        {
            var prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (prop != null && prop.PropertyType == typeof(int))
                return (int)(prop.GetValue(instance) ?? 0);

            var field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(int))
                return (int)(field.GetValue(instance) ?? 0);

            throw new InvalidOperationException(
                $"Migration type '{type.FullName}' must expose int '{name}' as property or field.");
        }
    }
}
