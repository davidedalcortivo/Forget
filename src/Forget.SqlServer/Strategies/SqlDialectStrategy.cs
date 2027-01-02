using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;


namespace Forget.SqlServer.Strategies
{
    internal sealed partial class SqlDialectStrategy : BaseSqlDialectStrategy
    {
        public static SqlDialectStrategy Instance { get; } = new();

        public int MaxParameterCount { get; }
        public int MaxInsertRowCount { get; }
        public HashSet<string> IntDataTypes { get; }

        private SqlDialectStrategy()
        {
            MaxParameterCount = 2098;
            MaxInsertRowCount = 1000;
            IntDataTypes = new(StringComparer.OrdinalIgnoreCase) { "int", "smallint", "tinyint" };
        }

        public override string Concat(params string[] parts)
        {
            return string.Join(" + ", parts);
        }

        public override string CastAsString(string sql)
        {
            return $"CAST({sql} AS NVARCHAR(MAX))";
        }

        public override DbType? GetDbType(Type? type, object? value)
        {
            return value is null && type == typeof(byte[]) ? DbType.Binary : null;
        }

        public override GeneratedIdSource GetGeneratedIdSource<TEntity>() where TEntity : class
        {
            if (EntityInfoCache<TEntity>.GeneratedIdSetter is null)
                return GeneratedIdSource.None;

            bool isIdentity = EntityInfoCache<TEntity>.IdGeneratedOption == DatabaseGeneratedOption.Identity && PropertyHelper.IsNumeric(EntityInfoCache<TEntity>.IdProperty.PropertyType);

            return isIdentity ? GeneratedIdSource.OutputParameter : GeneratedIdSource.ResultSet;
        }
    }
}
