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
        public static SqlBuilderStrategy Instance { get; } = new(Strategies.SqlDialectStrategy.Instance);

        private SqlBuilderStrategy(SqlDialectStrategy strategy) : base(strategy) { }

        public override SqlTemplate GetColumnsSqlBuilder<TEntity>() where TEntity : class
        {
            string pgAttributeTable = SqlDialectStrategy.RenderIdentifier("pg_attribute");
            string pgTypeTable = SqlDialectStrategy.RenderIdentifier("pg_type");
            string columnsTable = SqlDialectStrategy.RenderIdentifier("columns");
            string aTable = SqlDialectStrategy.RenderIdentifier("a");
            string cTable = SqlDialectStrategy.RenderIdentifier("c");
            string tTable = SqlDialectStrategy.RenderIdentifier("t");
            string attnameColumn = SqlDialectStrategy.RenderIdentifier("attname");
            string attnumColumn = SqlDialectStrategy.RenderIdentifier("attnum");
            string attrelidColumn = SqlDialectStrategy.RenderIdentifier("attrelid");
            string attisdroppedColumn = SqlDialectStrategy.RenderIdentifier("attisdropped");
            string atttypidColumn = SqlDialectStrategy.RenderIdentifier("atttypid");
            string atttypmodColumn = SqlDialectStrategy.RenderIdentifier("atttypmod");
            string oidColumn = SqlDialectStrategy.RenderIdentifier("oid");
            string typbasetypeColumn = SqlDialectStrategy.RenderIdentifier("typbasetype");
            string typcategoryColumn = SqlDialectStrategy.RenderIdentifier("typcategory");
            string typtypeColumn = SqlDialectStrategy.RenderIdentifier("typtype");
            string typtypmodColumn = SqlDialectStrategy.RenderIdentifier("typtypmod");
            string newLine = Environment.NewLine;

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("WITH RECURSIVE ");
            sqlBuffer.Append(columnsTable);
            sqlBuffer.AppendLine(" AS (");
            sqlBuffer.AppendLine("    SELECT");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(aTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(attnameColumn);
            sqlBuffer.AppendLine(",");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(aTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(atttypidColumn);
            sqlBuffer.AppendLine(",");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(aTable);
            sqlBuffer.Append('.');
            sqlBuffer.AppendLine(atttypmodColumn);
            sqlBuffer.AppendLine("    FROM");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(pgAttributeTable);
            sqlBuffer.Append(" AS ");
            sqlBuffer.Append(aTable);
            sqlBuffer.AppendWhereClause($"{aTable}.{attrelidColumn} = to_regclass(COALESCE(quote_ident({SqlDialectStrategy.Placeholder}) || '.', '') || quote_ident({SqlDialectStrategy.Placeholder}))" + newLine + $"        AND {aTable}.{attnumColumn} > 0" + newLine + $"        AND NOT {aTable}.{attisdroppedColumn}", "    ");
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("    UNION ALL");
            sqlBuffer.AppendLine("    SELECT");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(cTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(attnameColumn);
            sqlBuffer.AppendLine(",");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(tTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(typbasetypeColumn);
            sqlBuffer.AppendLine(",");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(tTable);
            sqlBuffer.Append('.');
            sqlBuffer.AppendLine(typtypmodColumn);
            sqlBuffer.AppendLine("    FROM");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(columnsTable);
            sqlBuffer.Append(" AS ");
            sqlBuffer.AppendLine(cTable);
            sqlBuffer.AppendLine("    INNER JOIN");
            sqlBuffer.Append("        ");
            sqlBuffer.Append(pgTypeTable);
            sqlBuffer.Append(" AS ");
            sqlBuffer.Append(tTable);
            sqlBuffer.AppendOnClause($"{tTable}.{oidColumn} = {cTable}.{atttypidColumn}", "    ");
            sqlBuffer.AppendWhereClause($"{tTable}.{typtypeColumn} = 'd'", "    ");
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");
            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(cTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(attnameColumn);
            sqlBuffer.Append(" AS ");
            sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(nameof(DbColumnInfo.Name)));
            sqlBuffer.AppendLine(",");
            sqlBuffer.Append("    format_type(");
            sqlBuffer.Append(tTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(oidColumn);
            sqlBuffer.Append(", CASE WHEN ");
            sqlBuffer.Append(tTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(typcategoryColumn);
            sqlBuffer.Append(" IN ('A', 'S', 'V') THEN -1 ELSE ");
            sqlBuffer.Append(cTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(atttypmodColumn);
            sqlBuffer.Append(" END) AS ");
            sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(nameof(DbColumnInfo.DataType)));
            sqlBuffer.AppendLine(",");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(tTable);
            sqlBuffer.Append('.');
            sqlBuffer.Append(typcategoryColumn);
            sqlBuffer.Append(" NOT IN ('A', 'C') AS ");
            sqlBuffer.AppendLine(SqlDialectStrategy.RenderIdentifier(nameof(DbColumnInfo.IsScalar)));
            sqlBuffer.AppendLine("FROM");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(columnsTable);
            sqlBuffer.Append(" AS ");
            sqlBuffer.AppendLine(cTable);
            sqlBuffer.AppendLine("INNER JOIN");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(pgTypeTable);
            sqlBuffer.Append(" AS ");
            sqlBuffer.Append(tTable);
            sqlBuffer.AppendOnClause($"{tTable}.{oidColumn} = {cTable}.{atttypidColumn}", string.Empty);
            sqlBuffer.AppendWhereClause($"{tTable}.{typtypeColumn} <> 'd'", string.Empty);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate GetFirstSqlBuilder<TEntity>() where TEntity : class
        {
            ImmutableArray<PropertyInfo> properties = EntityInfoCache<TEntity>.Properties;

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("SELECT");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, properties, null, "    ", true, false);
            sqlBuffer.AppendFromTable<TEntity>(SqlDialectStrategy, string.Empty, null);
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.AppendLine("LIMIT");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate InsertSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildInsertSql<TEntity>(string.Empty, string.Empty, BuildReturningSql<TEntity>());
        }

        public override SqlTemplate UpsertSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildUpsertSql<TEntity>(false);
        }

        public override SqlTemplate UpdateInsertSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildUpdateInsertSql<TEntity>(string.Empty, string.Empty, BuildReturningSql<TEntity>(), string.Empty);
        }

        public override SqlTemplate UpdateRangeSqlBuilder<TEntity>() where TEntity : class
        {
            PropertyInfo idProperty = EntityInfoCache<TEntity>.IdProperty;
            ImmutableArray<PropertyInfo> updateProperties = EntityInfoCache<TEntity>.UpdateProperties;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;

            string idColumn = SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[idProperty.Name]);
            string sourceTable = SqlDialectStrategy.RenderIdentifier("source");
            string targetTable = SqlDialectStrategy.RenderIdentifier("target");

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append(BuildUpdateFromSourceSql<TEntity>([idProperty, .. updateProperties], updateProperties));
            sqlBuffer.AppendWhereClause($"{targetTable}.{idColumn} = {sourceTable}.{idColumn}", string.Empty);
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate InsertRangeSqlBuilder<TEntity>() where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;

            StringBuilder sqlBuffer = new();

            sqlBuffer.Append("INSERT INTO ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, EntityInfoCache<TEntity>.InsertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");
            sqlBuffer.Append(BuildSelectSourceSql());
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate UpsertRangeSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildUpsertSql<TEntity>(true);
        }

        public override SqlTemplate UpdateInsertRangeSqlBuilder<TEntity>() where TEntity : class
        {
            string tableName = EntityInfoCache<TEntity>.TableName;
            string? schemaName = EntityInfoCache<TEntity>.SchemaName;
            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;
            ImmutableArray<PropertyInfo> sourceProperties = EntityInfoCache<TEntity>.UpdateInsertProperties;

            string sourceTable = SqlDialectStrategy.RenderIdentifier("source");
            string targetTable = SqlDialectStrategy.RenderIdentifier("target");

            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine(BuildUpdateFromSourceSql<TEntity>(sourceProperties, EntityInfoCache<TEntity>.UpsertProperties));
            sqlBuffer.AppendLine("WHERE");
            sqlBuffer.Append(BuildUpsertKeyClause<TEntity>("    "));
            sqlBuffer.Append(SqlDialectStrategy.Terminator);
            sqlBuffer.AppendLine();
            sqlBuffer.Append("INSERT INTO ");
            sqlBuffer.Append(SqlDialectStrategy.RenderTable(schemaName, tableName));
            sqlBuffer.Append(" (");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, null, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(")");
            sqlBuffer.Append("SELECT");
            sqlBuffer.AppendColumns<TEntity>(SqlDialectStrategy, insertProperties, sourceTable, "    ", false, false);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine(BuildFromSourceSql<TEntity>(sourceProperties));
            sqlBuffer.AppendLine("WHERE NOT EXISTS (");
            sqlBuffer.AppendLine("    SELECT");
            sqlBuffer.Append("        1");
            sqlBuffer.AppendFromTable<TEntity>(SqlDialectStrategy, "    ", targetTable);
            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("    WHERE");
            sqlBuffer.AppendLine(BuildUpsertKeyClause<TEntity>("        "));
            sqlBuffer.Append(')');
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }

        public override SqlTemplate GeneratedIdInsertSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildInsertSql<TEntity>(string.Empty, string.Empty, BuildReturningSql<TEntity>());
        }

        public override SqlTemplate ExistsSqlBuilder<TEntity>() where TEntity : class
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("SELECT");
            sqlBuffer.AppendLine("    EXISTS (");
            sqlBuffer.AppendLine("        SELECT");
            sqlBuffer.Append("            1");
            sqlBuffer.AppendFromTable<TEntity>(SqlDialectStrategy, "        ", null);
            sqlBuffer.AppendLine(SqlDialectStrategy.Placeholder);
            sqlBuffer.Append("    )");
            sqlBuffer.Append(SqlDialectStrategy.Terminator);

            return new(sqlBuffer.ToString(), SqlDialectStrategy.Terminator, SqlDialectStrategy.Placeholder);
        }
    }
}
