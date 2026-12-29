using Forget.Core.Caching;
using Forget.Core.Models;
using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;


namespace Forget.Core.Utilities
{
    internal static class PropertyHelper
    {
        private static readonly HashSet<Type> _integralTypes = [typeof(sbyte), typeof(byte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong)];
        private static readonly HashSet<Type> _bindableIntegralTypes = [typeof(byte), typeof(short), typeof(int), typeof(long)];
        private static readonly Dictionary<Type, Type[]> _widenings = new()
        {
            [typeof(sbyte)] = [typeof(short), typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal)],
            [typeof(byte)] = [typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal)],
            [typeof(short)] = [typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal)],
            [typeof(ushort)] = [typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal)],
            [typeof(int)] = [typeof(long), typeof(double), typeof(decimal)],
            [typeof(uint)] = [typeof(long), typeof(ulong), typeof(double), typeof(decimal)],
            [typeof(long)] = [typeof(decimal)],
            [typeof(ulong)] = [typeof(decimal)]
        };

        public static PropertyInfo GetProperty<TEntity, TSelector>(Expression<Func<TEntity, TSelector>> selector) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(selector);
            Expression body = selector.Body;
            Type? underlyingType = Nullable.GetUnderlyingType(typeof(TSelector));

            while (body is UnaryExpression unaryExpression && body.NodeType == ExpressionType.Convert && (body.Type == typeof(TSelector) || body.Type == underlyingType))
                body = unaryExpression.Operand;

            Expression? source = (body as MemberExpression)?.Expression;

            while (source is UnaryExpression conversion)
                source = conversion.Operand;

            if (body is not MemberExpression memberExpression || source is not ParameterExpression)
                throw new ArgumentException("The provided selector is not valid. Expected a simple member access expression.");

            return GetProperty<TEntity>(memberExpression.Member.Name);
        }

        public static PropertyInfo GetProperty<TEntity>(string propertyName) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(propertyName);
            ImmutableDictionary<string, PropertyInfo> propertiesByPropertyName = EntityInfoCache<TEntity>.PropertiesByPropertyName;

            if (!propertiesByPropertyName.TryGetValue(propertyName, out PropertyInfo? property))
                throw new ArgumentException($"The property '{propertyName}' does not exist on entity '{typeof(TEntity).Name}'.");

            return property;
        }

        public static void EnsureValue<TEntity>(PropertyInfo property, object? value, ComparisonOperator comparisonOperator) where TEntity : class
        {
            if (value is not null)
            {
                Type valueType = value.GetType();

                if (value is IEnumerable enumerable && value is not string && !IsCompatible(property.PropertyType, valueType))
                {
                    foreach (object? _value in enumerable)
                    {
                        if (_value is byte && comparisonOperator is not ComparisonOperator.In)
                            throw new ArgumentException($"A list of bytes cannot be used as the value of the property '{property.Name}' for the entity '{typeof(TEntity).Name}': the drivers bind a byte array as one binary value.");

                        if (_value is not null)
                            EnsureValueType<TEntity>(property, _value.GetType());
                    }
                }
                else
                {
                    if (comparisonOperator is ComparisonOperator.In && value is IEnumerable && value is not string &&
                        property.PropertyType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(property.PropertyType))
                        throw new ArgumentException($"The value of an In filter on the property '{property.Name}' for the entity '{typeof(TEntity).Name}' must be a list of values, and a '{valueType}' is one value of the property's type: use Equal, or pass a list of them.");

                    EnsureValueType<TEntity>(property, valueType);
                }
            }
        }

        public static void EnsureValueType<TEntity>(PropertyInfo property, Type valueType) where TEntity : class
        {
            if (!IsCompatible(property.PropertyType, valueType))
                throw new ArgumentException($"The type of the provided value '{valueType}' does not match the type of the property '{property.Name}' ('{property.PropertyType}') for the entity '{typeof(TEntity).Name}'.");
        }

        public static void EnsureStorableType<TEntity>(PropertyInfo property, Type valueType) where TEntity : class
        {
            if (!CanStore(property.PropertyType, valueType))
                throw new ArgumentException($"The type of the provided value '{valueType}' does not fit the type of the property '{property.Name}' ('{property.PropertyType}') for the entity '{typeof(TEntity).Name}'.");
        }

        public static void EnsureResultType<TEntity>(PropertyInfo property, Type resultType) where TEntity : class
        {
            if (!CanHold(resultType, property.PropertyType))
                throw new ArgumentException($"The type '{resultType}' cannot hold the values of the property '{property.Name}' ('{property.PropertyType}') for the entity '{typeof(TEntity).Name}'.");
        }

        public static bool IsBoundAsIs<TKey>()
        {
            Type type = typeof(TKey);

            if (type.IsValueType)
                return !type.IsEnum && Nullable.GetUnderlyingType(type) is null;

            return type == typeof(string) || type == typeof(byte[]);
        }

        public static bool IsNumeric(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;

            return _integralTypes.Contains(type) || type == typeof(float) || type == typeof(double) || type == typeof(decimal);
        }

        public static bool IsAssigned(object? value)
        {
            return value switch
            {
                null => false,
                string text => text.Length > 0,
                byte[] bytes => bytes.Length > 0,
                ValueType => !value.Equals(RuntimeHelpers.GetUninitializedObject(value.GetType())),
                _ => true
            };
        }

        public static bool HasGeneratedUpsertKey<TEntity>(TEntity entity) where TEntity : class
        {
            ImmutableArray<PropertyInfo> generatedUpsertKeyProperties = EntityInfoCache<TEntity>.GeneratedUpsertKeyProperties;
            ImmutableDictionary<string, Func<TEntity, object?>> propertyGettersByPropertyName = EntityInfoCache<TEntity>.PropertyGettersByPropertyName;

            return generatedUpsertKeyProperties.Length > 0 && generatedUpsertKeyProperties.All(x => IsAssigned(propertyGettersByPropertyName.GetValueOrDefault(x.Name)?.Invoke(entity)));
        }

        public static object ConvertTo(Type type, object value)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;

            return type.IsInstanceOfType(value) ? value : Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }

        public static bool IsCompatible(Type propertyType, Type valueType)
        {
            propertyType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
            valueType = Nullable.GetUnderlyingType(valueType) ?? valueType;

            if (propertyType.IsAssignableFrom(valueType))
                return true;

            if (propertyType.IsEnum && valueType.IsEnum)
                return false;

            if (propertyType.IsEnum)
                propertyType = Enum.GetUnderlyingType(propertyType);

            if (valueType.IsEnum)
                valueType = Enum.GetUnderlyingType(valueType);

            if (propertyType == valueType)
                return true;

            return IsBindable(valueType) &&
                ((_integralTypes.Contains(propertyType) && _integralTypes.Contains(valueType)) || IsWidening(valueType, propertyType));
        }

        public static bool CanStore(Type propertyType, Type valueType)
        {
            propertyType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
            valueType = Nullable.GetUnderlyingType(valueType) ?? valueType;

            return CanHold(propertyType, valueType) && (propertyType == valueType || IsBindable(valueType));
        }

        public static bool CanHold(Type holder, Type held)
        {
            holder = Nullable.GetUnderlyingType(holder) ?? holder;
            held = Nullable.GetUnderlyingType(held) ?? held;

            if (holder.IsAssignableFrom(held))
                return true;

            if (holder.IsEnum && held.IsEnum)
                return false;

            if (holder.IsEnum)
                holder = Enum.GetUnderlyingType(holder);

            if (held.IsEnum)
                held = Enum.GetUnderlyingType(held);

            return holder == held || IsWidening(held, holder);
        }

        private static bool IsBindable(Type type)
        {
            if (type.IsEnum)
                type = Enum.GetUnderlyingType(type);

            return !_integralTypes.Contains(type) || _bindableIntegralTypes.Contains(type);
        }

        private static bool IsWidening(Type from, Type to)
        {
            return _widenings.TryGetValue(from, out Type[]? targets) && Array.IndexOf(targets, to) >= 0;
        }

        public static Func<T, object?> BuildGetterExpression<T>(PropertyInfo property) where T : class
        {
            Type type = typeof(T);
            ParameterExpression instanceParam = Expression.Parameter(type, "instance");
            Expression instanceCast = instanceParam;

            if (property.DeclaringType is not null && property.DeclaringType != type)
                instanceCast = Expression.Convert(instanceParam, property.DeclaringType);

            Expression propertyAccess = Expression.Property(instanceCast, property);
            UnaryExpression convertResult = Expression.Convert(propertyAccess, typeof(object));

            return Expression.Lambda<Func<T, object?>>(convertResult, instanceParam).Compile();
        }

        public static Func<TEntity, TKey> BuildTypedGetterExpression<TEntity, TKey>(PropertyInfo property) where TEntity : class
        {
            Type type = typeof(TEntity);
            ParameterExpression instanceParam = Expression.Parameter(type, "instance");
            Expression instanceCast = instanceParam;

            if (property.DeclaringType is not null && property.DeclaringType != type)
                instanceCast = Expression.Convert(instanceParam, property.DeclaringType);

            Expression propertyAccess = Expression.Property(instanceCast, property);
            UnaryExpression convertResult = Expression.Convert(propertyAccess, typeof(TKey));

            return Expression.Lambda<Func<TEntity, TKey>>(convertResult, instanceParam).Compile();
        }

        public static Action<TEntity, object> BuildSetterExpression<TEntity>(PropertyInfo property) where TEntity : class
        {
            Type type = typeof(TEntity);
            ParameterExpression instanceParam = Expression.Parameter(type, "instance");
            ParameterExpression valueParam = Expression.Parameter(typeof(object), "value");
            Expression instanceCast = instanceParam;

            if (property.DeclaringType is not null && property.DeclaringType != type)
                instanceCast = Expression.Convert(instanceParam, property.DeclaringType);

            MethodCallExpression setterCall = Expression.Call(instanceCast, property.SetMethod!, Expression.Convert(valueParam, property.PropertyType));

            return Expression.Lambda<Action<TEntity, object>>(setterCall, instanceParam, valueParam).Compile();
        }
    }
}
