using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using Forget.Oracle.Utilities;
using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Text;


namespace Forget.Oracle.Strategies
{
    internal sealed partial class DbCommandStrategy : BaseDbCommandStrategy<SqlBuilderStrategy>
    {
        protected override DynamicParameters CreateRangeParameters()
        {
            return new IndexedDynamicParameters(OracleCommandHelper.AlignParameters);
        }

        protected override string RenderGeneratedIdUpsertSql<TEntity>(DynamicParameters parameters, TEntity entity, int row) where TEntity : class
        {
            string idParameterName = $"{SqlTranslationContext.GeneratedIdParameterName}_{row}";
            string idParameter = SqlDialectStrategy.RenderParameter(idParameterName);

            if (row == 0)
                parameters.Add(SqlTranslationContext.AffectedRowsParameterName, null, DbType.Int32, ParameterDirection.Output);

            AddGeneratedIdParameter(parameters, idParameterName, EntityInfoCache<TEntity>.IdProperty.PropertyType);
            (StringBuilder updateBuffer, StringBuilder updateKeyBuffer, StringBuilder insertBuffer, _) = RenderUpdateInsertParameters(parameters, entity, $"_{row}", "        ", "            ");

            return SqlBuilderCache<TEntity, SqlBuilderStrategy>.GeneratedIdUpsertSql.Render(updateBuffer, updateKeyBuffer, idParameter, insertBuffer, idParameter);
        }

        private List<DbCommandInfo> BuildUpsertRangeCommands<TEntity>(DbConnection connection, IEnumerable<TEntity> entities, IReadOnlyList<PropertyInfo> properties, int batchSize, SqlTemplate sqlTemplate, string indentation) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];

            if (entityArray.Length == 0)
                return [];

            ImmutableDictionary<string, Func<TEntity, object?>> propertyGettersByPropertyName = EntityInfoCache<TEntity>.PropertyGettersByPropertyName;
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;

            string connectionId = SqlDialectStrategy.GetConnectionId(connection);
            IDictionary<string, DbColumnInfo> columns = DbColumnInfoCache<TEntity>.GetDictValue(connectionId);

            return BuildRangeCommands(entityArray.Length, batchSize, 0, (batchStart, start, end, parameters) =>
            {
                StringBuilder sqlBuffer = new();

                for (int j = start; j < end; j++)
                {
                    sqlBuffer.Append(indentation);
                    sqlBuffer.Append("SELECT ");

                    for (int k = 0; k < properties.Count; k++)
                    {
                        PropertyInfo property = properties[k];
                        string propertyName = property.Name;
                        string parameterName = $"{propertyName}_{j - batchStart}";
                        object? parameterValue = propertyGettersByPropertyName[propertyName](entityArray[j]);
                        DbColumnInfo column = columns[columnNamesByPropertyName[propertyName]];

                        if (column.IsCastable ?? false)
                            sqlBuffer.Append(column.CastExpression!.Replace(SqlDialectStrategy.Placeholder, SqlDialectStrategy.RenderParameter(parameterName)));
                        else
                            sqlBuffer.Append(SqlDialectStrategy.RenderParameter(parameterName));

                        parameters.Add(parameterName, parameterValue);

                        sqlBuffer.Append(" AS ");
                        sqlBuffer.Append(SqlDialectStrategy.RenderIdentifier(column.Name));
                        sqlBuffer.AppendSeparator(k, properties.Count, true);
                    }

                    sqlBuffer.Append(" FROM DUAL");

                    if (j < end - 1)
                    {
                        sqlBuffer.AppendLine();
                        sqlBuffer.Append(indentation);
                        sqlBuffer.AppendLine("UNION ALL");
                    }
                }

                return sqlTemplate.Render(sqlBuffer);
            }, string.Empty, string.Empty);
        }
    }
}
