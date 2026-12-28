using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;


namespace Forget.SqlServer.Strategies
{
    internal sealed partial class SqlBuilderStrategy : BaseSqlBuilderStrategy<SqlDialectStrategy>
    {
        private (string, string, string) BuildGeneratedIdSql<TEntity>() where TEntity : class
        {
            if (SqlDialectStrategy.GetGeneratedIdSource<TEntity>() != GeneratedIdSource.ResultSet)
                return (string.Empty, string.Empty, string.Empty);

            string idColumn = RenderIdColumn<TEntity>();
            string idParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName);

            return (
                $"DECLARE {idParameter} TABLE ({idColumn} SQL_VARIANT){SqlDialectStrategy.Terminator}",
                $"OUTPUT INSERTED.{idColumn} INTO {idParameter}{Environment.NewLine}",
                $"{Environment.NewLine}SELECT{Environment.NewLine}    {idColumn}{Environment.NewLine}FROM{Environment.NewLine}    {idParameter}");
        }

        private string RenderRowIndexColumn<TEntity>() where TEntity : class
        {
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;
            string columnName = "RowIndex";

            while (columnNamesByPropertyName.Values.Contains(columnName, StringComparer.OrdinalIgnoreCase))
                columnName += "_";

            return SqlDialectStrategy.RenderIdentifier(columnName);
        }

        private SqlTemplate BuildIdentityInsertRangeSql<TEntity>() where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;

            string idColumn = RenderIdColumn<TEntity>();
            string idParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName);
            string rowIndexColumn = RenderRowIndexColumn<TEntity>();
            string sourceTable = SqlDialectStrategy.RenderIdentifier("Source");
            string minId = $"MIN({idColumn}) OVER ()";
            string maxId = $"MAX({idColumn}) OVER ()";

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("DECLARE ");
            sqlBuffer.Append(idParameter);
            sqlBuffer.Append(" TABLE (");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(" DECIMAL(38, 0))");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
            sqlBuffer.Append("INSERT INTO ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");
            sqlBuffer.Append("OUTPUT INSERTED.");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(" INTO ");
            sqlBuffer.AppendLine(idParameter);
            sqlBuffer.Append("SELECT");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("FROM (");
            sqlBuffer.AppendLine("    VALUES");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(") AS ");
            sqlBuffer.Append(sourceTable);
            sqlBuffer.Append(" (");
            sqlBuffer.Append(rowIndexColumn);
            sqlBuffer.Append(", ");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, string.Empty, false, true);
            sqlBuffer.AppendLine(")");
            sqlBuffer.AppendLine("ORDER BY");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(rowIndexColumn);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.Append("    IIF(SCOPE_IDENTITY() IN (");
            sqlBuffer.Append(minId);
            sqlBuffer.Append(", ");
            sqlBuffer.Append(maxId);
            sqlBuffer.Append("), ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(", NULL) AS ");
            sqlBuffer.AppendLine(idColumn);
            sqlBuffer.AppendLine("FROM");
            sqlBuffer.Append("    ");
            sqlBuffer.AppendLine(idParameter);
            sqlBuffer.AppendLine("ORDER BY");
            sqlBuffer.Append("    IIF(SCOPE_IDENTITY() = ");
            sqlBuffer.Append(maxId);
            sqlBuffer.Append(", ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(", -");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(')');
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        private SqlTemplate BuildGeneratedIdInsertRangeSql<TEntity>() where TEntity : class
        {
            string idColumn = RenderIdColumn<TEntity>();
            string idParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName);
            string rowIndexColumn = RenderRowIndexColumn<TEntity>();

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("DECLARE ");
            sqlBuffer.Append(idParameter);
            sqlBuffer.Append(" TABLE (");
            sqlBuffer.Append(rowIndexColumn);
            sqlBuffer.Append(" INT IDENTITY, ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(" SQL_VARIANT)");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.Append("    ");
            sqlBuffer.AppendLine(idColumn);
            sqlBuffer.AppendLine("FROM");
            sqlBuffer.Append("    ");
            sqlBuffer.AppendLine(idParameter);
            sqlBuffer.AppendLine("ORDER BY");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(rowIndexColumn);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        private void AppendUpdateRange<TEntity>(StringBuilder sqlBuffer, IReadOnlyList<PropertyInfo> updateProperties, string sourceTable, string targetTable, string? clause) where TEntity : class
        {
            ImmutableArray<PropertyInfo> properties = EntityInfoCache<TEntity>.Properties;

            sqlBuffer.Append("UPDATE ");
            sqlBuffer.AppendLine(targetTable);
            sqlBuffer.Append("SET");
            sqlBuffer.AppendSetColumns<TEntity>(SqlDialectStrategy, updateProperties, sourceTable, null, "    ");
            sqlBuffer.AppendFromTable<TEntity>(SqlDialectStrategy, string.Empty, targetTable);
            sqlBuffer.AppendLine();

            if (clause is null)
                sqlBuffer.AppendLine("    WITH (UPDLOCK, HOLDLOCK)");

            sqlBuffer.AppendLine("INNER JOIN (");
            sqlBuffer.AppendLine("    VALUES");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(") AS ");
            sqlBuffer.Append(sourceTable);
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, properties, null, string.Empty, false, true);
            sqlBuffer.Append(')');
            sqlBuffer.AppendOnClause(clause, string.Empty);
        }
    }
}
