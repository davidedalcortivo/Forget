using Forget.Core.Utilities;
using Npgsql;
using NpgsqlTypes;
using System.Data;
using System.Reflection;


namespace Forget.PostgreSql.Utilities
{
    internal static class NpgsqlCommandHelper
    {
        public static bool TryBindArrays(IDbCommand command, IDbDataParameter[][] columns, IReadOnlyList<PropertyInfo> properties)
        {
            if (command is not NpgsqlCommand npgsqlCommand)
                throw new InvalidOperationException($"The rows are sent as arrays, which need an '{nameof(NpgsqlCommand)}', not a '{command.GetType()}'.");

            for (int i = 0; i < columns.Length; i++)
            {
                NpgsqlParameter[] column = [.. columns[i].Cast<NpgsqlParameter>()];
                NpgsqlParameter? first = Array.Find(column, x => !ParameterHelper.IsNull(x));
                NpgsqlParameter parameter = npgsqlCommand.Parameters[i];

                if (first is null)
                {
                    parameter.Value = new string?[column.Length];
                    continue;
                }

                NpgsqlDbType type = first.NpgsqlDbType;
                string? typeName = first.DataTypeName;
                Type elementType = GetElementType(properties[i].PropertyType, first.Value!);

                foreach (NpgsqlParameter value in column)
                {
                    if (ParameterHelper.IsNull(value))
                        continue;

                    if (value.NpgsqlDbType != type || value.DataTypeName != typeName || !elementType.IsInstanceOfType(value.Value) || IsUtc(value) != IsUtc(first))
                        return false;
                }

                if (type != NpgsqlDbType.Unknown)
                    parameter.NpgsqlDbType = NpgsqlDbType.Array | type;
                else if (typeName is not null)
                    parameter.DataTypeName = $"{typeName}[]";

                parameter.Value = CreateArray(column, elementType);
            }

            return true;
        }

        public static void BindRows(IDbCommand command, IDbDataParameter[][] columns)
        {
            command.Parameters.Clear();

            for (int i = 0; i < columns[0].Length; i++)
            {
                foreach (IDbDataParameter[] column in columns)
                {
                    column[i].ParameterName = $"{column[i].ParameterName}_{i}";
                    command.Parameters.Add(column[i]);
                }
            }
        }

        private static Type GetElementType(Type propertyType, object value)
        {
            Type type = !propertyType.IsAbstract && propertyType != typeof(object) && propertyType.IsInstanceOfType(value) ? propertyType : value.GetType();
            return type.IsValueType && Nullable.GetUnderlyingType(type) is null ? typeof(Nullable<>).MakeGenericType(type) : type;
        }

        private static Array CreateArray(NpgsqlParameter[] column, Type elementType)
        {
            Array array = Array.CreateInstance(elementType, column.Length);

            for (int i = 0; i < column.Length; i++)
            {
                if (!ParameterHelper.IsNull(column[i]))
                    array.SetValue(Truncate(column[i]), i);
            }

            return array;
        }

        private static object? Truncate(NpgsqlParameter parameter)
        {
            int size = parameter.Size;

            return parameter.Value switch
            {
                byte[] bytes when size > 0 && size < bytes.Length => bytes[..size],
                string text when size > 0 && size < text.Length => text[..size],
                _ => parameter.Value
            };
        }

        private static bool IsUtc(NpgsqlParameter parameter)
        {
            return parameter.Value is DateTime { Kind: DateTimeKind.Utc };
        }
    }
}
