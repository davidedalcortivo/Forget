using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;


namespace Forget.PostgreSql.Strategies
{
    internal sealed partial class SqlBuilderStrategy : BaseSqlBuilderStrategy<SqlDialectStrategy>
    {
        private string BuildReturningSql<TEntity>() where TEntity : class
        {
            return SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.None ? string.Empty : $"{Environment.NewLine}RETURNING {RenderIdColumn<TEntity>()}";
        }

        private string BuildSelectSourceSql()
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.AppendLine("    *");
            sqlBuffer.Append("FROM ");
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(" AS ");
            sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier("source"));

            return sqlBuffer.ToString();
        }

        private string BuildFromSourceSql<TEntity>(IReadOnlyList<PropertyInfo> sourceProperties) where TEntity : class
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("FROM ");
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(" AS ");
            sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier("source"));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, sourceProperties, null, string.Empty, false, true);
            sqlBuffer.Append(')');

            return sqlBuffer.ToString();
        }

        private string BuildUpdateFromSourceSql<TEntity>(IReadOnlyList<PropertyInfo> sourceProperties, IReadOnlyList<PropertyInfo> setProperties) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("UPDATE ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" AS ");
            sqlBuffer.AppendLine(SqlDialectStrategy.RenderIdentifier("target"));
            sqlBuffer.Append("SET");
            sqlBuffer.AppendSetColumns<TEntity>(SqlDialectStrategy, setProperties, SqlDialectStrategy.RenderIdentifier("source"), null, "    ");
            sqlBuffer.AppendLine();
            sqlBuffer.Append(BuildFromSourceSql<TEntity>(sourceProperties));

            return sqlBuffer.ToString();
        }

        private SqlTemplate BuildUpsertSql<TEntity>(bool isRange) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;
            ImmutableArray<PropertyInfo> upsertProperties = EntityInfoCache<TEntity>.UpsertProperties;
            ImmutableArray<PropertyInfo> upsertKeyProperties = EntityInfoCache<TEntity>.UpsertKeyProperties;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("INSERT INTO ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");

            if (isRange)
            {
                sqlBuffer.AppendLine(BuildSelectSourceSql());
            }
            else
            {
                sqlBuffer.AppendLine("VALUES (");
                sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
                sqlBuffer.AppendLine(")");
            }

            sqlBuffer.Append("ON CONFLICT (");

            for (int i = 0; i < upsertKeyProperties.Length; i++)
            {
                sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[upsertKeyProperties[i].Name]));

                if (i < upsertKeyProperties.Length - 1)
                    sqlBuffer.Append(", ");
            }

            sqlBuffer.Append(") DO UPDATE SET");
            sqlBuffer.AppendSetColumns<TEntity>(SqlDialectStrategy, upsertProperties, "EXCLUDED", null, "    ");

            if (!isRange)
                sqlBuffer.Append(BuildReturningSql<TEntity>());

            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }
    }
}
