using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;


namespace Forget.Oracle.Strategies
{
    internal sealed partial class SqlBuilderStrategy : BaseSqlBuilderStrategy<SqlDialectStrategy>
    {
        private void AppendGeneratedIdUpsert<TEntity>(StringBuilder sqlBuffer, string idParameter, string rows) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;

            string table = SqlDialectStrategy.RenderTable(schemaName, tableName);
            string idColumn = RenderIdColumn<TEntity>();
            string rowsParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.AffectedRowsParameterName);

            sqlBuffer.Append("    UPDATE ");
            sqlBuffer.AppendLine(table);
            sqlBuffer.AppendLine("    SET");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine("    WHERE");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append("    RETURNING MAX(");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(") INTO ");
            sqlBuffer.Append(idParameter);
            sqlBuffer.AppendLine(";");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(rowsParameter);
            sqlBuffer.Append(" := ");
            sqlBuffer.Append(rows);
            sqlBuffer.AppendLine(";");
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("    IF SQL%ROWCOUNT = 0 THEN");
            sqlBuffer.Append("        INSERT INTO ");
            sqlBuffer.Append(table);
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "            ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("        )");
            sqlBuffer.AppendLine("        VALUES (");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine("        )");
            sqlBuffer.Append("        RETURNING ");
            sqlBuffer.Append(idColumn);
            sqlBuffer.Append(" INTO ");
            sqlBuffer.Append(idParameter);
            sqlBuffer.AppendLine(";");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(rowsParameter);
            sqlBuffer.Append(" := ");
            sqlBuffer.Append(rows);
            sqlBuffer.AppendLine(";");
            sqlBuffer.AppendLine("    END IF;");
        }

        private SqlTemplate BuildUpsertSql<TEntity>(bool isRange, bool updateOnly) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> properties = updateOnly ? EntityInfoCache<TEntity>.UpdateProperties : EntityInfoCache<TEntity>.UpsertProperties;
            ImmutableArray<PropertyInfo> upsertKeyProperties = EntityInfoCache<TEntity>.UpsertKeyProperties;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;

            string sourceTable = SqlDialectStrategy.RenderIdentifier("SOURCE");
            string targetTable = SqlDialectStrategy.RenderIdentifier("TARGET");

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("MERGE INTO ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(' ');
            sqlBuffer.AppendLine(targetTable);
            sqlBuffer.AppendLine("USING (");

            if (isRange)
            {
                sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            }
            else
            {
                sqlBuffer.AppendLine("    SELECT");
                sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
                sqlBuffer.AppendLine("    FROM");
                sqlBuffer.AppendLine("        DUAL");
            }

            sqlBuffer.Append(") ");
            sqlBuffer.AppendLine(sourceTable);
            sqlBuffer.AppendLine("ON (");

            if (updateOnly)
            {
                PropertyInfo idProperty = EntityInfoCache<TEntity>.IdProperty;
                string idColumn = SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[idProperty.Name]);

                sqlBuffer.Append("    ");
                sqlBuffer.Append(targetTable);
                sqlBuffer.Append('.');
                sqlBuffer.Append(idColumn);
                sqlBuffer.Append(" = ");
                sqlBuffer.Append(sourceTable);
                sqlBuffer.Append('.');
                sqlBuffer.Append(idColumn);
            }
            else
            {
                for (int i = 0; i < upsertKeyProperties.Length; i++)
                {
                    string propertyColumn = SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[upsertKeyProperties[i].Name]);

                    sqlBuffer.AppendNullSafeEquals($"{targetTable}.{propertyColumn}", $"{sourceTable}.{propertyColumn}", i, "    ");
                }
            }

            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");
            sqlBuffer.AppendLine("WHEN MATCHED THEN");
            sqlBuffer.Append("    UPDATE SET");
            sqlBuffer.AppendSetColumns<TEntity>(SqlDialectStrategy, properties, sourceTable, targetTable, "        ");

            if (!updateOnly)
            {
                ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;

                sqlBuffer.AppendLine();
                sqlBuffer.AppendLine("WHEN NOT MATCHED THEN");
                sqlBuffer.Append("    INSERT (");
                sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "        ", false, false);
                sqlBuffer.AppendLine();
                sqlBuffer.AppendLine("    )");
                sqlBuffer.Append("    VALUES (");
                sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, sourceTable, "        ", false, false);
                sqlBuffer.AppendLine();
                sqlBuffer.Append("    )");
            }

            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }
    }
}
