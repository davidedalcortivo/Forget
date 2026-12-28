using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Text;


namespace Forget.Oracle.Strategies
{
    internal sealed partial class DbCommandStrategy : BaseDbCommandStrategy<SqlBuilderStrategy>
    {
        public static DbCommandStrategy Instance { get; } = new(SqlBuilderStrategy.Instance);

        private DbCommandStrategy(SqlBuilderStrategy strategy) : base(strategy) { }

        public override DbCommandInfo UpsertCommand<TEntity>(DbConnection connection, TEntity entity) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entity);

            DynamicParameters parameters = new();

            if (SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.OutputParameter)
            {
                AddGeneratedIdParameter(parameters, SqlTranslationContext.GeneratedIdParameterName, EntityInfoCache<TEntity>.IdProperty.PropertyType);
                parameters.Add(SqlTranslationContext.AffectedRowsParameterName, null, DbType.Int32, ParameterDirection.Output);

                string updateInsertSql = RenderUpdateInsertSql(SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertSql, parameters, entity, string.Empty, "        ", "            ");
                return new(updateInsertSql, parameters);
            }

            ImmutableArray<PropertyInfo> properties = EntityInfoCache<TEntity>.Properties;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;
            ImmutableDictionary<string, Func<TEntity, object?>> propertyGettersByPropertyName = EntityInfoCache<TEntity>.PropertyGettersByPropertyName;

            StringBuilder sqlBuffer = new();

            for (int i = 0; i < properties.Length; i++)
            {
                string parameterName = properties[i].Name;
                object? parameterValue = propertyGettersByPropertyName[parameterName](entity);

                sqlBuffer.Append("        ");
                sqlBuffer.AppendAndBindParameter(SqlDialectStrategy, parameters, parameterName, parameterValue, properties[i].PropertyType);
                sqlBuffer.Append(" AS ");
                sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[parameterName]));
                sqlBuffer.AppendSeparator(i, properties.Length, false);
            }

            string sql = SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertSql.Render(sqlBuffer);
            return new(sql, parameters);
        }

        public override IReadOnlyList<DbCommandInfo> UpdateRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, int batchSize, int chunkSize) where TEntity : class
        {
            return BuildUpsertRangeCommands(connection, entities, EntityInfoCache<TEntity>.Properties, batchSize, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpdateRangeSql, "    ");
        }

        public override IReadOnlyList<DbCommandInfo> InsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            if (populateIds)
                return BuildGeneratedIdInsertRangeCommands(entities, batchSize, "        ");

            return BuildUpsertRangeCommands(connection, entities, EntityInfoCache<TEntity>.InsertProperties, batchSize, SqlBuilderCache<TEntity, SqlBuilderStrategy>.InsertRangeSql, string.Empty);
        }

        public override IReadOnlyList<DbCommandInfo> UpsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            if (populateIds)
                return BuildGeneratedIdUpsertRangeCommands(entities, batchSize);

            return BuildUpsertRangeCommands(connection, entities, EntityInfoCache<TEntity>.Properties, batchSize, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertRangeSql, "    ");
        }
    }
}
