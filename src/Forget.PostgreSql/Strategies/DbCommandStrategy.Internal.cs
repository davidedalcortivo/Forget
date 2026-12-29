using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using Forget.PostgreSql.Utilities;
using System.Collections.Immutable;
using System.Data.Common;
using System.Reflection;
using System.Text;


namespace Forget.PostgreSql.Strategies
{
    internal sealed partial class DbCommandStrategy : BaseDbCommandStrategy<SqlBuilderStrategy>
    {
        private DbColumnInfo[] GetColumns<TEntity>(DbConnection connection, IReadOnlyList<PropertyInfo> properties) where TEntity : class
        {
            ImmutableDictionary<string, string> columnNamesByPropertyName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName;
            IDictionary<string, DbColumnInfo> columns = DbColumnInfoCache<TEntity>.GetDictValue(SqlDialectStrategy.GetConnectionId(connection));

            return [.. properties.Select(x => columns[columnNamesByPropertyName[x.Name]])];
        }

        private List<DbCommandInfo> BuildSourceRangeCommands<TEntity>(DbConnection connection, SqlTemplate sqlTemplate, TEntity[] entities, IReadOnlyList<PropertyInfo> properties, int batchSize) where TEntity : class
        {
            ImmutableDictionary<string, Func<TEntity, object?>> propertyGettersByPropertyName = EntityInfoCache<TEntity>.PropertyGettersByPropertyName;
            DbColumnInfo[] columns = GetColumns<TEntity>(connection, properties);

            if (columns.All(x => x.IsScalar ?? false))
            {
                StringBuilder arraySource = RenderArraySource(properties, columns);
                string sql = sqlTemplate.Render(arraySource, arraySource);

                return BuildArrayRangeCommands(sql, entities, properties, batchSize, (command, columnParameters) =>
                {
                    if (NpgsqlCommandHelper.TryBindArrays(command, columnParameters, properties))
                        return;

                    NpgsqlCommandHelper.BindRows(command, columnParameters);

                    StringBuilder rowSource = RenderRowSource(properties, columns, 0, columnParameters[0].Length);
                    command.CommandText = sqlTemplate.Render(rowSource, rowSource);
                }, null);
            }

            return BuildRangeCommands(entities.Length, batchSize, 0, (batchBuffer, batchStart, start, end, parameters) =>
            {
                for (int i = start; i < end; i++)
                {
                    foreach (PropertyInfo property in properties)
                    {
                        object? parameterValue = propertyGettersByPropertyName[property.Name](entities[i]);
                        parameters.Add($"{property.Name}_{i - batchStart}", parameterValue, SqlDialectStrategy.GetDbType(property.PropertyType, parameterValue));
                    }
                }

                StringBuilder rowSource = RenderRowSource(properties, columns, start - batchStart, end - batchStart);
                sqlTemplate.RenderTo(batchBuffer, rowSource, rowSource);
            }, string.Empty, string.Empty);
        }

        private StringBuilder RenderArraySource(IReadOnlyList<PropertyInfo> properties, DbColumnInfo[] columns)
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("unnest(");

            for (int i = 0; i < columns.Length; i++)
            {
                sqlBuffer.Append("    ");
                sqlBuffer.Append(SqlDialectStrategy.RenderParameter(properties[i].Name));
                sqlBuffer.Append("::");
                sqlBuffer.Append(columns[i].DataType);
                sqlBuffer.Append("[]");
                sqlBuffer.AppendSeparator(i, columns.Length, false);
            }

            sqlBuffer.AppendLine();
            sqlBuffer.Append(')');

            return sqlBuffer;
        }

        private StringBuilder RenderRowSource(IReadOnlyList<PropertyInfo> properties, DbColumnInfo[] columns, int startRow, int endRow)
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine("(");
            sqlBuffer.AppendLine("    VALUES");

            for (int i = startRow; i < endRow; i++)
            {
                sqlBuffer.Append("        (");

                for (int j = 0; j < columns.Length; j++)
                {
                    sqlBuffer.Append(SqlDialectStrategy.RenderParameter($"{properties[j].Name}_{i}"));
                    sqlBuffer.Append("::");
                    sqlBuffer.Append(columns[j].DataType);
                    sqlBuffer.AppendSeparator(j, columns.Length, true);
                }

                sqlBuffer.Append(')');
                sqlBuffer.AppendSeparator(i, endRow, false);
            }

            sqlBuffer.AppendLine();
            sqlBuffer.Append(')');

            return sqlBuffer;
        }

        protected override bool HaveSameParameterType(Type propertyType, object left, object right)
        {
            return true;
        }

        protected override DbCommandInfo BuildExistsCommand<TEntity>(string? clause, DynamicParameters? parameters) where TEntity : class
        {
            StringBuilder sqlBuffer = new();
            sqlBuffer.AppendWhereClause(clause, "        ");

            string sql = SqlBuilderCache<TEntity, SqlBuilderStrategy>.ExistsSql.Render(sqlBuffer);
            return new(sql, parameters);
        }
    }
}
