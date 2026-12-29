using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;


namespace Forget.MySql.Strategies
{
    internal sealed partial class SqlBuilderStrategy : BaseSqlBuilderStrategy<SqlDialectStrategy>
    {
        private (string, string) BuildGeneratedIdSql<TEntity>() where TEntity : class
        {
            if (SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.None)
                return (string.Empty, string.Empty);

            Type idType = EntityInfoCache<TEntity>.IdProperty.PropertyType;
            string terminator = SqlDialectStrategy.Terminator;
            string id = (Nullable.GetUnderlyingType(idType) ?? idType) == typeof(ulong) ? "LAST_INSERT_ID()" : "CAST(LAST_INSERT_ID() AS SIGNED)";

            return ($"DO LAST_INSERT_ID(0){terminator}", $"{terminator}{Environment.NewLine}SELECT{Environment.NewLine}    NULLIF({id}, 0) AS {RenderIdColumn<TEntity>()}");
        }

        private SqlTemplate BuildInsertSql<TEntity>() where TEntity : class
        {
            (string preamble, string epilogue) = BuildGeneratedIdSql<TEntity>();
            return BuildInsertSql<TEntity>(preamble, string.Empty, epilogue);
        }

        private string BuildGeneratedIdAssignment<TEntity>() where TEntity : class
        {
            if (SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.None)
                return string.Empty;

            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            string idColumn = RenderIdColumn<TEntity>();
            string targetColumn = $"{SqlDialectStrategy.RenderTable(schemaName, tableName)}.{idColumn}";

            return $",{Environment.NewLine}    {idColumn} = IF(LAST_INSERT_ID({targetColumn}), {targetColumn}, {targetColumn})";
        }

        private string BuildSourceSql<TEntity>(IReadOnlyList<PropertyInfo> sourceProperties) where TEntity : class
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("(");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(") AS ");
            sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier("source"));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, sourceProperties, null, string.Empty, false, true);
            sqlBuffer.Append(')');

            return sqlBuffer.ToString();
        }

        private string BuildUpdateFromSourceSql<TEntity>(IReadOnlyList<PropertyInfo> sourceProperties, IReadOnlyList<PropertyInfo> setProperties, string clause) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;

            string sourceTable = SqlDialectStrategy.RenderIdentifier("source");
            string targetTable = SqlDialectStrategy.RenderIdentifier("target");

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("UPDATE ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" AS ");
            sqlBuffer.AppendLine(targetTable);
            sqlBuffer.Append("INNER JOIN ");
            sqlBuffer.AppendLine(BuildSourceSql<TEntity>(sourceProperties));
            sqlBuffer.AppendLine("ON");
            sqlBuffer.AppendLine(clause);
            sqlBuffer.Append("SET");
            sqlBuffer.AppendSetColumns<TEntity>(SqlDialectStrategy, setProperties, sourceTable, targetTable, "    ");

            return sqlBuffer.ToString();
        }

        private SqlTemplate BuildUpsertSql<TEntity>(bool isRange) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;
            ImmutableArray<PropertyInfo> upsertProperties = EntityInfoCache<TEntity>.UpsertProperties;

            (string preamble, string epilogue) = isRange ? (string.Empty, string.Empty) : BuildGeneratedIdSql<TEntity>();

            StringBuilder sqlBuffer = new();
            string newTable = SqlDialectStrategy.RenderIdentifier("new");

            sqlBuffer.Append(preamble);
            sqlBuffer.Append("INSERT INTO ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");
            sqlBuffer.Append("VALUES");

            if (isRange)
            {
                sqlBuffer.AppendLine();
                sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            }
            else
            {
                sqlBuffer.AppendLine(" (");
                sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
                sqlBuffer.Append(") ");
            }

            sqlBuffer.Append("AS ");
            sqlBuffer.AppendLine(newTable);
            sqlBuffer.Append("ON DUPLICATE KEY UPDATE");
            sqlBuffer.AppendSetColumns<TEntity>(SqlDialectStrategy, upsertProperties, newTable, null, "    ");

            if (!isRange)
                sqlBuffer.Append(BuildGeneratedIdAssignment<TEntity>());

            sqlBuffer.Append(epilogue);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }
    }
}
