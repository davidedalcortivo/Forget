using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using System.Data.Common;
using System.Text;


namespace Forget.PostgreSql.Strategies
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

        public override IEnumerable<DbCommandInfo> UpdateRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, int batchSize, int chunkSize) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];

            if (entityArray.Length == 0)
                return [];

            return BuildSourceRangeCommands(connection, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpdateRangeSql, entityArray, EntityInfoCache<TEntity>.UpdateRangeProperties, batchSize);
        }

        public override IEnumerable<DbCommandInfo> InsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            if (populateIds)
                return base.InsertRangeCommands(connection, entities, populateIds, batchSize, chunkSize);

            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];

            if (entityArray.Length == 0)
                return [];

            return BuildSourceRangeCommands(connection, SqlBuilderCache<TEntity, SqlBuilderStrategy>.InsertRangeSql, entityArray, EntityInfoCache<TEntity>.InsertProperties, batchSize);
        }

        public override IEnumerable<DbCommandInfo> UpsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            if (populateIds)
                return BuildGeneratedIdUpsertRangeCommands(entities, batchSize);

            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];

            if (entityArray.Length == 0)
                return [];

            (TEntity[] keyedEntities, TEntity[] otherEntities) = SplitByGeneratedUpsertKey(entityArray);
            IEnumerable<DbCommandInfo> keyedCommands = BuildSourceRangeCommands(connection, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpdateInsertRangeSql, keyedEntities, EntityInfoCache<TEntity>.UpdateInsertProperties, batchSize);

            return keyedCommands.Concat(BuildSourceRangeCommands(connection, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertRangeSql, otherEntities, EntityInfoCache<TEntity>.InsertProperties, batchSize));
        }
    }
}
