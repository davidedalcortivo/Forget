using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;


namespace Forget.Core.Abstractions.Strategies
{
    internal abstract partial class BaseSqlBuilderStrategy<TStrategy> : ISqlBuilderStrategy where TStrategy : ISqlDialectStrategy
    {
        protected virtual string RenderIdColumn<TEntity>() where TEntity : class
        {
            return SqlDialectStrategy.RenderIdentifier(EntityInfoCache<TEntity>.ColumnNamesByPropertyName[EntityInfoCache<TEntity>.IdProperty.Name]);
        }

        protected virtual SqlTemplate BuildUpdateSql<TEntity>() where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("UPDATE ");
            sqlBuffer.AppendLine(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.AppendLine("SET");
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        protected virtual SqlTemplate BuildInsertSql<TEntity>(string preamble, string output, string epilogue) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append(preamble);
            sqlBuffer.Append("INSERT INTO ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");
            sqlBuffer.Append(output);
            sqlBuffer.AppendLine("VALUES (");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(')');
            sqlBuffer.Append(epilogue);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        protected virtual string BuildUpsertKeyClause<TEntity>(string indentation) where TEntity : class
        {
            ImmutableArray<PropertyInfo> upsertKeyProperties = EntityInfoCache<TEntity>.UpsertKeyProperties;
            ImmutableArray<PropertyInfo> generatedUpsertKeyProperties = EntityInfoCache<TEntity>.GeneratedUpsertKeyProperties;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;

            string sourceTable = SqlDialectStrategy.RenderIdentifier("source");
            string targetTable = SqlDialectStrategy.RenderIdentifier("target");

            StringBuilder sqlBuffer = new();

            for (int i = 0; i < upsertKeyProperties.Length; i++)
            {
                string column = SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[upsertKeyProperties[i].Name]);

                if (!generatedUpsertKeyProperties.Contains(upsertKeyProperties[i]))
                {
                    sqlBuffer.AppendNullSafeEquals(SqlDialectStrategy, $"{targetTable}.{column}", $"{sourceTable}.{column}", i, indentation);
                    continue;
                }

                if (i > 0)
                {
                    sqlBuffer.AppendLine();
                    sqlBuffer.Append(indentation);
                    sqlBuffer.AppendLine("AND");
                }

                sqlBuffer.Append(indentation);
                sqlBuffer.Append(targetTable);
                sqlBuffer.Append('.');
                sqlBuffer.Append(column);
                sqlBuffer.Append(" = ");
                sqlBuffer.Append(sourceTable);
                sqlBuffer.Append('.');
                sqlBuffer.Append(column);
            }

            return sqlBuffer.ToString();
        }

        protected virtual SqlTemplate BuildUpdateInsertSql<TEntity>(string preamble, string assignment, string output, string epilogue) where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;

            StringBuilder sqlBuffer = new();
            string table = SqlDialectStrategy.RenderTable(schemaName, tableName);

            sqlBuffer.Append(preamble);
            sqlBuffer.Append("UPDATE ");
            sqlBuffer.AppendLine(table);
            sqlBuffer.AppendLine("SET");
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine(assignment);
            sqlBuffer.AppendLine("WHERE");
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(output);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
            sqlBuffer.AppendLine();
            sqlBuffer.Append("INSERT INTO ");
            sqlBuffer.Append(table);
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");
            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine("WHERE NOT EXISTS (");
            sqlBuffer.AppendLine("    SELECT");
            sqlBuffer.Append("        1");
            sqlBuffer.AppendFromTable<TEntity>(SqlDialectStrategy, "    ", null);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("    WHERE");
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(')');
            sqlBuffer.Append(output);
            sqlBuffer.Append(epilogue);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        protected virtual SqlTemplate BuildAggregateSql<TEntity>(string aggregate) where TEntity : class
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(aggregate);
            sqlBuffer.AppendFromTable<TEntity>(SqlDialectStrategy, string.Empty, null);
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }
    }
}
