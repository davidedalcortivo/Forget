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
        public static SqlBuilderStrategy Instance { get; } = new(Strategies.SqlDialectStrategy.Instance);

        private SqlBuilderStrategy(SqlDialectStrategy strategy) : base(strategy) { }

        public override SqlTemplate GetColumnsSqlBuilder<TEntity>() where TEntity : class
        {
            string allTabColumnsTable = SqlDialectStrategy.RenderIdentifier("ALL_TAB_COLUMNS");
            string columnNameColumn = SqlDialectStrategy.RenderIdentifier("COLUMN_NAME");
            string dataTypeColumn = SqlDialectStrategy.RenderIdentifier("DATA_TYPE");
            string dataPrecisionColumn = SqlDialectStrategy.RenderIdentifier("DATA_PRECISION");
            string dataScaleColumn = SqlDialectStrategy.RenderIdentifier("DATA_SCALE");
            string charLengthColumn = SqlDialectStrategy.RenderIdentifier("CHAR_LENGTH");
            string charUsedColumn = SqlDialectStrategy.RenderIdentifier("CHAR_USED");
            string tableNameColumn = SqlDialectStrategy.RenderIdentifier("TABLE_NAME");
            string ownerColumn = SqlDialectStrategy.RenderIdentifier("OWNER");

            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(columnNameColumn);
            sqlBuffer.Append(" AS ");
            sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(nameof(DbColumnInfo.Name)));
            sqlBuffer.AppendLine(",");
            sqlBuffer.AppendLine("    CASE");
            sqlBuffer.Append("        WHEN ");
            sqlBuffer.Append(dataTypeColumn);
            sqlBuffer.Append(" = 'CHAR' THEN 'CHAR(' || ");
            sqlBuffer.Append(charLengthColumn);
            sqlBuffer.Append(" || DECODE(");
            sqlBuffer.Append(charUsedColumn);
            sqlBuffer.AppendLine(", 'C', ' CHAR', ' BYTE') || ')'");
            sqlBuffer.Append("        WHEN ");
            sqlBuffer.Append(dataTypeColumn);
            sqlBuffer.Append(" = 'FLOAT' THEN 'FLOAT(' || ");
            sqlBuffer.Append(dataPrecisionColumn);
            sqlBuffer.AppendLine(" || ')'");
            sqlBuffer.Append("        WHEN ");
            sqlBuffer.Append(dataTypeColumn);
            sqlBuffer.Append(" = 'NCHAR' THEN 'NCHAR(' || ");
            sqlBuffer.Append(charLengthColumn);
            sqlBuffer.AppendLine(" || ')'");
            sqlBuffer.Append("        WHEN ");
            sqlBuffer.Append(dataTypeColumn);
            sqlBuffer.Append(" = 'NUMBER' AND ");
            sqlBuffer.Append(dataScaleColumn);
            sqlBuffer.Append(" IS NOT NULL THEN 'NUMBER(' || NVL(");
            sqlBuffer.Append(dataPrecisionColumn);
            sqlBuffer.Append(", 38) || ',' || ");
            sqlBuffer.Append(dataScaleColumn);
            sqlBuffer.AppendLine(" || ')'");
            sqlBuffer.Append("        ELSE ");
            sqlBuffer.AppendLine(dataTypeColumn);
            sqlBuffer.Append("    END AS ");
            sqlBuffer.AppendLine(SqlDialectStrategy.RenderIdentifier(nameof(DbColumnInfo.DataType)));
            sqlBuffer.AppendLine("FROM");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(allTabColumnsTable);
            sqlBuffer.AppendWhereClause($"{ownerColumn} = NVL({SqlDialectStrategy.Placeholder}, SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA'))" + Environment.NewLine + $"    AND {tableNameColumn} = {SqlDialectStrategy.Placeholder}", string.Empty);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate InsertSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildInsertSql<TEntity>(string.Empty, string.Empty, BuildReturningSql<TEntity>());
        }

        public override SqlTemplate UpsertSqlBuilder<TEntity>() where TEntity : class
        {
            if (SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.None)
                return BuildUpsertSql<TEntity>();

            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("BEGIN");
            AppendGeneratedIdUpsert<TEntity>(sqlBuffer, SqlDialectStrategy.RenderParameter(SqlTranslationContext.GeneratedIdParameterName), "SQL%ROWCOUNT");
            sqlBuffer.Append("END;");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate UpdateRangeSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildUpdateSql<TEntity>();
        }

        public override SqlTemplate InsertRangeSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildInsertSql<TEntity>(string.Empty, string.Empty, string.Empty);
        }

        public override SqlTemplate UpsertRangeSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildUpsertSql<TEntity>();
        }

        public override SqlTemplate GeneratedIdInsertSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildInsertSql<TEntity>(string.Empty, string.Empty, BuildReturningSql<TEntity>());
        }

        public override SqlTemplate GeneratedIdUpsertSqlBuilder<TEntity>() where TEntity : class
        {
            string rowsParameter = SqlDialectStrategy.RenderParameter(SqlTranslationContext.AffectedRowsParameterName);

            StringBuilder sqlBuffer = new();
            AppendGeneratedIdUpsert<TEntity>(sqlBuffer, SqlDialectStrategy.Placeholder, $"{rowsParameter} + SQL%ROWCOUNT");

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate GeneratedIdUpsertRangeSqlBuilder<TEntity>() where TEntity : class
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("BEGIN");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(SqlDialectStrategy.RenderParameter(SqlTranslationContext.AffectedRowsParameterName));
            sqlBuffer.AppendLine(" := 0;");
            sqlBuffer.AppendLine();
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append("END;");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate ExistsSqlBuilder<TEntity>() where TEntity : class
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.AppendLine("    CASE");
            sqlBuffer.AppendLine("        WHEN EXISTS (");
            sqlBuffer.AppendLine("            SELECT");
            sqlBuffer.Append("                1");
            sqlBuffer.AppendFromTable<TEntity>(SqlDialectStrategy, "            ", null);
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine("        )");
            sqlBuffer.AppendLine("        THEN");
            sqlBuffer.AppendLine("            1");
            sqlBuffer.AppendLine("        ELSE");
            sqlBuffer.AppendLine("            0");
            sqlBuffer.AppendLine("    END");
            sqlBuffer.AppendLine("FROM");
            sqlBuffer.Append("    DUAL");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate AvgSqlBuilder<TEntity>() where TEntity : class
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.AppendLine("    TO_CHAR(");
            sqlBuffer.Append("        AVG(");
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine("),");
            sqlBuffer.AppendLine("        'TM',");
            sqlBuffer.AppendLine("        'NLS_NUMERIC_CHARACTERS=''.,'''");
            sqlBuffer.Append("    )");
            sqlBuffer.AppendFromTable<TEntity>(SqlDialectStrategy, string.Empty, null);
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }
    }
}
