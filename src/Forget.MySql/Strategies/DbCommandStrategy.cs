using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections.Immutable;
using System.Data.Common;
using System.Reflection;
using System.Text;


namespace Forget.MySql.Strategies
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

            return BuildSourceRangeCommands(SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpdateRangeSql, entityArray, EntityInfoCache<TEntity>.UpdateRangeProperties, batchSize);
        }

        public override IEnumerable<DbCommandInfo> UpsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            if (populateIds)
                return BuildGeneratedIdUpsertRangeCommands(entities, batchSize);

            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];

            if (entityArray.Length == 0)
                return [];

            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;
            SqlTemplate upsertRangeSql = SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertRangeSql;

            (TEntity[] keyedEntities, TEntity[] otherEntities) = SplitByGeneratedUpsertKey(entityArray);
            IEnumerable<DbCommandInfo> keyedCommands = BuildSourceRangeCommands(SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpdateInsertRangeSql, keyedEntities, EntityInfoCache<TEntity>.UpdateInsertProperties, batchSize);

            return keyedCommands.Concat(BuildRangeCommands(otherEntities.Length, batchSize, 0, (batchBuffer, batchStart, start, end, parameters) =>
            {
                StringBuilder sqlBuffer = new();

                for (int j = start; j < end; j++)
                {
                    sqlBuffer.Append("    (");
                    sqlBuffer.AppendRowParameters(SqlDialectStrategy, parameters, insertProperties, otherEntities[j], j - batchStart);
                    sqlBuffer.Append(')');
                    sqlBuffer.AppendSeparator(j, end, false);
                }

                upsertRangeSql.RenderTo(batchBuffer, sqlBuffer);
            }, string.Empty, string.Empty));
        }
    }
}
