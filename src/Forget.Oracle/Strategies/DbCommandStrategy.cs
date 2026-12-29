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

            StringBuilder sqlBuffer = new();
            DynamicParameters parameters = new();

            if (SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.OutputParameter)
            {
                AddGeneratedIdParameter<TEntity>(parameters);
                parameters.Add(SqlTranslationContext.AffectedRowsParameterName, null, DbType.Int32, ParameterDirection.Output);

                RenderUpdateInsertSql(sqlBuffer, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertSql, parameters, entity, string.Empty, "        ", "            ");
                return new(sqlBuffer.ToString(), parameters);
            }

            ImmutableArray<PropertyInfo> properties = EntityInfoCache<TEntity>.UpdateInsertProperties;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;
            ImmutableDictionary<string, Func<TEntity, object?>> propertyGettersByPropertyName = EntityInfoCache<TEntity>.PropertyGettersByPropertyName;

            for (int i = 0; i < properties.Length; i++)
            {
                string propertyName = properties[i].Name;
                string parameterName = SqlDialectStrategy.GetParameterName(propertyName);
                object? parameterValue = propertyGettersByPropertyName[propertyName](entity);

                sqlBuffer.Append("        ");
                sqlBuffer.AppendAndBindParameter(SqlDialectStrategy, parameters, parameterName, parameterValue, properties[i].PropertyType);
                sqlBuffer.Append(" AS ");
                sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(columnNamesByPropertyName[propertyName]));
                sqlBuffer.AppendSeparator(i, properties.Length, false);
            }

            string sql = SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertSql.Render(sqlBuffer);
            return new(sql, parameters);
        }

        public override IReadOnlyList<DbCommandInfo> UpdateRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, int batchSize, int chunkSize) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];

            if (entityArray.Length == 0)
                return [];

            PropertyInfo[] properties = [.. EntityInfoCache<TEntity>.UpdateProperties, EntityInfoCache<TEntity>.IdProperty];
            DbColumnInfo[] columns = GetColumns<TEntity>(connection, properties);

            StringBuilder sqlBuffer = new();

            for (int i = 0; i < columns.Length - 1; i++)
            {
                sqlBuffer.Append("    ");
                sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(columns[i].Name));
                sqlBuffer.Append(" = ");
                sqlBuffer.Append(RenderCastParameter(properties[i], columns[i]));
                sqlBuffer.AppendSeparator(i, columns.Length - 1, false);
            }

            sqlBuffer.AppendWhereClause($"{SqlDialectStrategy.RenderIdentifier(columns[^1].Name)} = {RenderCastParameter(properties[^1], columns[^1])}", string.Empty);

            string sql = SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpdateRangeSql.Render(sqlBuffer);
            return BuildArrayRangeCommands(sql, entityArray, properties, batchSize, CreateArrayBinder(properties, columns, true), null);
        }

        public override IReadOnlyList<DbCommandInfo> InsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            if (populateIds)
                EnsureGeneratedId<TEntity>();

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];

            if (entityArray.Length == 0)
                return [];

            ImmutableArray<PropertyInfo> insertProperties = EntityInfoCache<TEntity>.InsertProperties;
            SqlTemplate insertRangeSql = populateIds ? SqlBuilderCache<TEntity, SqlBuilderStrategy>.GeneratedIdInsertSql : SqlBuilderCache<TEntity, SqlBuilderStrategy>.InsertRangeSql;

            string sql = insertRangeSql.Render(RenderInsertParameters(new(), entityArray[0], string.Empty, "    "));
            return BuildArrayRangeCommands(sql, entityArray, insertProperties, batchSize, CreateArrayBinder(insertProperties, [], false), populateIds ? AddGeneratedIdParameter<TEntity> : null);
        }

        public override IReadOnlyList<DbCommandInfo> UpsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize) where TEntity : class
        {
            if (populateIds)
                return BuildGeneratedIdUpsertRangeCommands(entities, batchSize);

            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];

            if (entityArray.Length == 0)
                return [];

            ImmutableArray<PropertyInfo> properties = EntityInfoCache<TEntity>.UpdateInsertProperties;
            DbColumnInfo[] columns = GetColumns<TEntity>(connection, properties);

            StringBuilder sqlBuffer = new();

            for (int i = 0; i < columns.Length; i++)
            {
                sqlBuffer.Append("        ");
                sqlBuffer.Append(RenderCastParameter(properties[i], columns[i]));
                sqlBuffer.Append(" AS ");
                sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(columns[i].Name));
                sqlBuffer.AppendSeparator(i, columns.Length, false);
            }

            string sql = SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertRangeSql.Render(sqlBuffer);
            return BuildArrayRangeCommands(sql, entityArray, properties, batchSize, CreateArrayBinder(properties, columns, true), null);
        }
    }
}
