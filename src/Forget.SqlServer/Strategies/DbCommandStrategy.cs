using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using System.Data.Common;
using System.Text;


namespace Forget.SqlServer.Strategies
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

            RenderUpdateInsertSql(sqlBuffer, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertSql, parameters, entity, string.Empty, "    ", "        ");

            if (SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.OutputParameter)
                AddGeneratedIdParameter(parameters, SqlTranslationContext.GeneratedIdParameterName, EntityInfoCache<TEntity>.IdProperty.PropertyType);

            return new(sqlBuffer.ToString(), parameters);
        }

        public override IReadOnlyList<DbCommandInfo> UpdateRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, int batchSize, int chunkSize) where TEntity : class
        {
            return BuildUpsertRangeCommands(entities, batchSize, chunkSize, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpdateRangeSql, true);
        }

        public override IReadOnlyList<DbCommandInfo> UpsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            if (populateIds)
                return BuildGeneratedIdUpsertRangeCommands(entities, batchSize);

            return BuildUpsertRangeCommands(entities, batchSize, chunkSize, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertRangeSql, false);
        }
    }
}
