using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;


namespace Forget.MySql.Strategies
{
    internal sealed partial class SqlDialectStrategy : BaseSqlDialectStrategy
    {
        public static SqlDialectStrategy Instance { get; } = new();

        public override string Concat(params string[] parts)
        {
            return $"CONCAT({string.Join(", ", parts)})";
        }

        public override string Like(string column, string pattern)
        {
            return $"{column} LIKE {pattern} ESCAPE '\\\\'";
        }

        public override string Pagination(string skipParameter, string takeParameter)
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("LIMIT");
            sqlBuffer.Append("    ");
            sqlBuffer.AppendLine(takeParameter);
            sqlBuffer.AppendLine("OFFSET");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(skipParameter);

            return sqlBuffer.ToString();
        }

        public override string CastAsString(string sql)
        {
            return $"CAST({sql} AS CHAR)";
        }

        public override GeneratedIdSource GetGeneratedIdSource<TEntity>() where TEntity : class
        {
            if (EntityInfoCache<TEntity>.GeneratedIdSetter is null)
                return GeneratedIdSource.None;

            bool isAutoIncrement = EntityInfoCache<TEntity>.IdGeneratedOption == DatabaseGeneratedOption.Identity && PropertyHelper.IsNumeric(EntityInfoCache<TEntity>.IdProperty.PropertyType);

            return isAutoIncrement ? GeneratedIdSource.ResultSet : GeneratedIdSource.None;
        }
    }
}
