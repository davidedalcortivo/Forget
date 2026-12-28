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

        private string RenderExtraColumn<TEntity>(string columnName) where TEntity : class
        {
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;

            while (columnNamesByPropertyName.Values.Contains(columnName, StringComparer.OrdinalIgnoreCase))
                columnName += "_";

            return SqlDialectStrategy.RenderIdentifier(columnName);
        }

        private SqlTemplate BuildUpsertSql<TEntity>(string preamble, string output, string epilogue) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;

            string table = SqlDialectStrategy.RenderTable(schemaName, tableName);
            string idColumn = RenderIdColumn<TEntity>();
            string idParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName);
            GeneratedIdSource generatedIdSource = SqlDialectStrategy.GetGeneratedIdSource<TEntity>();

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append(preamble);
            sqlBuffer.Append("UPDATE ");
            sqlBuffer.AppendLine(table);
            sqlBuffer.AppendLine("WITH (UPDLOCK, HOLDLOCK)");
            sqlBuffer.AppendLine("SET");

            if (generatedIdSource == GeneratedIdSource.OutputParameter)
            {
                sqlBuffer.Append("    ");
                sqlBuffer.Append(idParameter);
                sqlBuffer.Append(" = ");
                sqlBuffer.Append(idColumn);
                sqlBuffer.AppendLine(",");
            }

            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(output);
            sqlBuffer.AppendLine("WHERE");
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("IF @@ROWCOUNT = 0");
            sqlBuffer.AppendLine("BEGIN");
            sqlBuffer.Append("    INSERT INTO ");
            sqlBuffer.Append(table);
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "        ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("    )");

            if (generatedIdSource == GeneratedIdSource.ResultSet)
            {
                sqlBuffer.Append("    ");
                sqlBuffer.Append(output);
            }

            sqlBuffer.AppendLine("    VALUES (");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append("    )");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            if (generatedIdSource == GeneratedIdSource.OutputParameter)
            {
                sqlBuffer.Append("    SET ");
                sqlBuffer.Append(idParameter);
                sqlBuffer.Append(" = SCOPE_IDENTITY()");
                sqlBuffer.Append(SqlDialectStrategy.Terminator);
            }

            sqlBuffer.AppendLine("END");

            if (epilogue.Length > 0)
            {
                sqlBuffer.Append(epilogue);
                sqlBuffer.Append(SqlDialectStrategy.Terminator);
            }

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        private SqlTemplate BuildUpsertRangeSql<TEntity>(bool populateIds) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> properties = EntityInfoCache<TEntity>.Properties;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;

            string idColumn = RenderIdColumn<TEntity>();
            string idParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName);
            string? rowIndexColumn = populateIds ? RenderExtraColumn<TEntity>("RowIndex") : null;
            string sourceTable = SqlDialectStrategy.RenderIdentifier("Source");
            string targetTable = SqlDialectStrategy.RenderIdentifier("Target");

            StringBuilder sqlBuffer = new();

            if (populateIds)
                AppendGeneratedIdTable<TEntity>(sqlBuffer);

            AppendUpdateRange<TEntity>(sqlBuffer, EntityInfoCache<TEntity>.UpsertProperties, sourceTable, targetTable, null, rowIndexColumn);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("ON");
            AppendUpsertKeyEquals<TEntity>(sqlBuffer, sourceTable, targetTable, "    ");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
            sqlBuffer.AppendLine();
            sqlBuffer.Append("INSERT INTO ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");

            if (populateIds)
            {
                sqlBuffer.Append("OUTPUT INSERTED.");
                sqlBuffer.Append(idColumn);
                sqlBuffer.Append(" INTO ");
                sqlBuffer.AppendLine(idParameter);
            }

            sqlBuffer.Append("SELECT");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "    ", true, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("FROM (");
            sqlBuffer.AppendLine("    VALUES");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(") AS ");
            sqlBuffer.Append(sourceTable);
            sqlBuffer.Append(" (");
            AppendRowIndexColumn(sqlBuffer, rowIndexColumn);
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, properties, null, string.Empty, false, true);
            sqlBuffer.AppendLine(")");
            sqlBuffer.AppendLine("WHERE NOT EXISTS (");
            sqlBuffer.AppendLine("    SELECT");
            sqlBuffer.Append("        1");
            sqlBuffer.AppendFromTable<TEntity>(SqlDialectStrategy, "    ", targetTable);
            sqlBuffer.AppendLine();
            sqlBuffer.Append("        WITH (UPDLOCK, HOLDLOCK)");
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("    WHERE");
            AppendUpsertKeyEquals<TEntity>(sqlBuffer, sourceTable, targetTable, "        ");
            sqlBuffer.AppendLine();
            sqlBuffer.Append(')');

            if (populateIds)
            {
                sqlBuffer.AppendLine();
                sqlBuffer.AppendLine("ORDER BY");
                sqlBuffer.Append("    ");
                sqlBuffer.Append(sourceTable);
                sqlBuffer.Append('.');
                sqlBuffer.Append(rowIndexColumn);
            }

            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            if (populateIds)
            {
                sqlBuffer.AppendLine();
                AppendUpsertedIds<TEntity>(sqlBuffer, sourceTable, targetTable, rowIndexColumn!);
            }

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        private SqlTemplate BuildIdentityInsertRangeSql<TEntity>() where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;

            string idColumn = RenderIdColumn<TEntity>();
            string idParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName);
            string rowIndexColumn = RenderExtraColumn<TEntity>("RowIndex");
            string sourceTable = SqlDialectStrategy.RenderIdentifier("Source");
            string minId = $"MIN({idColumn}) OVER ()";
            string maxId = $"MAX({idColumn}) OVER ()";

            StringBuilder sqlBuffer = new();

            AppendGeneratedIdTable<TEntity>(sqlBuffer);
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

        private SqlTemplate BuildGeneratedIdRangeSql<TEntity>(bool isUpsert) where TEntity : class
        {
            string idColumn = RenderIdColumn<TEntity>();
            string idParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName);
            string rowIndexColumn = RenderExtraColumn<TEntity>("RowIndex");

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("DECLARE ");
            sqlBuffer.Append(idParameter);
            sqlBuffer.Append(" TABLE (");
            sqlBuffer.Append(rowIndexColumn);
            sqlBuffer.Append(isUpsert ? " INT, " : " INT IDENTITY, ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(" SQL_VARIANT)");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.Append("    ");
            sqlBuffer.AppendLine(isUpsert ? $"MAX({idColumn}) AS {idColumn}" : idColumn);
            sqlBuffer.AppendLine("FROM");
            sqlBuffer.Append("    ");
            sqlBuffer.AppendLine(idParameter);

            if (isUpsert)
            {
                sqlBuffer.AppendLine("GROUP BY");
                sqlBuffer.Append("    ");
                sqlBuffer.AppendLine(rowIndexColumn);
            }

            sqlBuffer.AppendLine("ORDER BY");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(rowIndexColumn);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        private void AppendGeneratedIdTable<TEntity>(StringBuilder sqlBuffer) where TEntity : class
        {
            sqlBuffer.Append("DECLARE ");
            sqlBuffer.Append(SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName));
            sqlBuffer.Append(" TABLE (");
            sqlBuffer.Append(RenderIdColumn<TEntity>());
            sqlBuffer.Append(" DECIMAL(38, 0))");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
        }

        private void AppendUpsertedIds<TEntity>(StringBuilder sqlBuffer, string sourceTable, string targetTable, string rowIndexColumn) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> upsertKeyProperties = EntityInfoCache<TEntity>.UpsertKeyProperties;

            string idColumn = RenderIdColumn<TEntity>();
            string idParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName);
            string positionColumn = RenderExtraColumn<TEntity>("Position");
            string insertedTable = SqlDialectStrategy.RenderIdentifier("Inserted");
            string targetId = $"{targetTable}.{idColumn}";
            string insertedId = $"{insertedTable}.{idColumn}";
            string sourceRowIndex = $"{sourceTable}.{rowIndexColumn}";
            string minId = $"MIN({idColumn}) OVER ()";
            string maxId = $"MAX({idColumn}) OVER ()";

            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.Append("    COALESCE(");
            sqlBuffer.Append(targetId);
            sqlBuffer.Append(", ");
            sqlBuffer.Append(insertedId);
            sqlBuffer.Append(") AS ");
            sqlBuffer.AppendLine(idColumn);
            sqlBuffer.AppendLine("FROM (");
            sqlBuffer.AppendLine("    SELECT");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(sourceRowIndex);
            sqlBuffer.AppendLine(",");
            sqlBuffer.Append("        MAX(");
            sqlBuffer.Append(targetId);
            sqlBuffer.Append(") AS ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.AppendLine(",");
            sqlBuffer.Append("        ROW_NUMBER() OVER (PARTITION BY IIF(MAX(");
            sqlBuffer.Append(targetId);
            sqlBuffer.Append(") IS NULL, 0, 1) ORDER BY ");
            sqlBuffer.Append(sourceRowIndex);
            sqlBuffer.Append(") AS ");
            sqlBuffer.AppendLine(positionColumn);
            sqlBuffer.AppendLine("    FROM (");
            sqlBuffer.AppendLine("        VALUES");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append("    ) AS ");
            sqlBuffer.Append(sourceTable);
            sqlBuffer.Append(" (");
            sqlBuffer.Append(rowIndexColumn);
            sqlBuffer.Append(", ");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, upsertKeyProperties, null, string.Empty, false, true);
            sqlBuffer.AppendLine(")");
            sqlBuffer.Append("    LEFT JOIN ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" AS ");
            sqlBuffer.AppendLine(targetTable);
            sqlBuffer.AppendLine("    ON");
            AppendUpsertKeyEquals<TEntity>(sqlBuffer, sourceTable, targetTable, "        ");
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("        AND");
            sqlBuffer.AppendLine("        NOT EXISTS (");
            sqlBuffer.AppendLine("            SELECT");
            sqlBuffer.AppendLine("                1");
            sqlBuffer.AppendLine("            FROM");
            sqlBuffer.Append("                ");
            sqlBuffer.Append(idParameter);
            sqlBuffer.Append(" AS ");
            sqlBuffer.AppendLine(insertedTable);
            sqlBuffer.AppendLine("            WHERE");
            sqlBuffer.Append("                ");
            sqlBuffer.Append(insertedId);
            sqlBuffer.Append(" = ");
            sqlBuffer.AppendLine(targetId);
            sqlBuffer.AppendLine("        )");
            sqlBuffer.AppendLine("    GROUP BY");
            sqlBuffer.Append("        ");
            sqlBuffer.AppendLine(sourceRowIndex);
            sqlBuffer.Append(") AS ");
            sqlBuffer.AppendLine(targetTable);
            sqlBuffer.AppendLine("LEFT JOIN (");
            sqlBuffer.AppendLine("    SELECT");
            sqlBuffer.Append("        IIF(SCOPE_IDENTITY() IN (");
            sqlBuffer.Append(minId);
            sqlBuffer.Append(", ");
            sqlBuffer.Append(maxId);
            sqlBuffer.Append("), ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(", NULL) AS ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.AppendLine(",");
            sqlBuffer.Append("        IIF(SCOPE_IDENTITY() = ");
            sqlBuffer.Append(maxId);
            sqlBuffer.Append(", ROW_NUMBER() OVER (ORDER BY ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append("), ROW_NUMBER() OVER (ORDER BY ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(" DESC)) AS ");
            sqlBuffer.AppendLine(positionColumn);
            sqlBuffer.AppendLine("    FROM");
            sqlBuffer.Append("        ");
            sqlBuffer.AppendLine(idParameter);
            sqlBuffer.Append(") AS ");
            sqlBuffer.AppendLine(insertedTable);
            sqlBuffer.AppendLine("ON");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(targetId);
            sqlBuffer.AppendLine(" IS NULL");
            sqlBuffer.AppendLine("    AND");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(insertedTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(positionColumn);
            sqlBuffer.Append(" = ");
            sqlBuffer.Append(targetTable);
            sqlBuffer.Append('.');
            sqlBuffer.AppendLine(positionColumn);
            sqlBuffer.AppendLine("ORDER BY");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(targetTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(rowIndexColumn);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
        }

        private void AppendUpsertKeyEquals<TEntity>(StringBuilder sqlBuffer, string sourceTable, string targetTable, string indentation) where TEntity : class
        {
            ImmutableArray<PropertyInfo> upsertKeyProperties = EntityInfoCache<TEntity>.UpsertKeyProperties;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;

            for (int i = 0; i < upsertKeyProperties.Length; i++)
            {
                string propertyColumn = SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[upsertKeyProperties[i].Name]);

                sqlBuffer.AppendNullSafeEquals($"{targetTable}.{propertyColumn}", $"{sourceTable}.{propertyColumn}", i, indentation);
            }
        }

        private static void AppendRowIndexColumn(StringBuilder sqlBuffer, string? rowIndexColumn)
        {
            if (rowIndexColumn is null)
                return;

            sqlBuffer.Append(rowIndexColumn);
            sqlBuffer.Append(", ");
        }

        private void AppendUpdateRange<TEntity>(StringBuilder sqlBuffer, IReadOnlyList<PropertyInfo> updateProperties, string sourceTable, string targetTable, string? clause, string? rowIndexColumn) where TEntity : class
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
            AppendRowIndexColumn(sqlBuffer, rowIndexColumn);
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, properties, null, string.Empty, false, true);
            sqlBuffer.Append(')');
            sqlBuffer.AppendOnClause(clause, string.Empty);
        }
    }
}
