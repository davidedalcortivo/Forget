using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;


namespace Forget.Sqlite.Strategies
{
    internal sealed partial class SqlBuilderStrategy : BaseSqlBuilderStrategy<SqlDialectStrategy>
    {
        public static SqlBuilderStrategy Instance { get; } = new(Strategies.SqlDialectStrategy.Instance);

        private SqlBuilderStrategy(SqlDialectStrategy strategy) : base(strategy) { }

        public override SqlTemplate GetColumnsSqlBuilder<TEntity>() where TEntity : class
        {
            return new SqlTemplate();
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
            return BuildUpsertSql<TEntity>(BuildReturningSql<TEntity>());
        }

        public override SqlTemplate UpdateInsertSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildUpdateInsertSql<TEntity>(string.Empty, string.Empty, BuildReturningSql<TEntity>(), string.Empty);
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
            return BuildUpsertSql<TEntity>(string.Empty);
        }

        public override SqlTemplate UpdateInsertRangeSqlBuilder<TEntity>() where TEntity : class
        {
            return BuildUpdateInsertSql<TEntity>(string.Empty, string.Empty, string.Empty, string.Empty);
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
