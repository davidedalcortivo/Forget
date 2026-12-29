using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using System.Data.Common;
using System.Text;


namespace Forget.Sqlite.Strategies
{
    internal sealed partial class DbCommandStrategy : BaseDbCommandStrategy<SqlBuilderStrategy>
    {
        public static DbCommandStrategy Instance { get; } = new(SqlBuilderStrategy.Instance);

        private DbCommandStrategy(SqlBuilderStrategy strategy) : base(strategy) { }

        public override DbCommandInfo UpsertCommand<TEntity>(DbConnection connection, TEntity entity) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entity);

            StringBuilder sqlBuffer = new();
            DynamicParameters parameters = new();

            RenderUpsertSql(sqlBuffer, parameters, entity, string.Empty);
            return new(sqlBuffer.ToString(), parameters);
        }

        public override IReadOnlyList<DbCommandInfo> UpdateRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, int batchSize, int chunkSize) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            return BuildRowCommands(entities, (sqlBuffer, parameters, entity) => sqlBuffer.Append(BuildUpdateCommand(entity, parameters).Sql));
        }

        public override IReadOnlyList<DbCommandInfo> InsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            if (populateIds)
                EnsureGeneratedId<TEntity>();

            SqlTemplate insertSql = populateIds ? SqlBuilderCache<TEntity, SqlBuilderStrategy>.GeneratedIdInsertSql : SqlBuilderCache<TEntity, SqlBuilderStrategy>.InsertRangeSql;

            return BuildRowCommands(entities, (sqlBuffer, parameters, entity) => insertSql.RenderTo(sqlBuffer, RenderInsertParameters(parameters, entity, string.Empty, "    ")));
        }

        public override IReadOnlyList<DbCommandInfo> UpsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            if (!populateIds)
                return BuildRowCommands(entities, RenderUpsertRowSql);

            EnsureGeneratedId<TEntity>();

            return BuildRowCommands(entities, (sqlBuffer, parameters, entity) => RenderUpsertSql(sqlBuffer, parameters, entity, string.Empty));
        }
    }
}
