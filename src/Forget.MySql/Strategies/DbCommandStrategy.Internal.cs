using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;


namespace Forget.MySql.Strategies
{
    internal sealed partial class DbCommandStrategy : BaseDbCommandStrategy<SqlBuilderStrategy>
    {
        private IEnumerable<DbCommandInfo> BuildSourceRangeCommands<TEntity>(SqlTemplate sqlTemplate, TEntity[] entities, ImmutableArray<PropertyInfo> properties, int batchSize) where TEntity : class
        {
            return BuildRangeCommands(entities.Length, batchSize, 0, (batchBuffer, batchStart, start, end, parameters) =>
            {
                StringBuilder sqlBuffer = new();

                for (int i = start; i < end; i++)
                {
                    sqlBuffer.Append("    SELECT ");
                    sqlBuffer.AppendRowParameters(SqlDialectStrategy, parameters, properties, entities[i], i - batchStart);

                    if (i < end - 1)
                    {
                        sqlBuffer.AppendLine();
                        sqlBuffer.AppendLine("    UNION ALL");
                    }
                }

                sqlTemplate.RenderTo(batchBuffer, sqlBuffer, sqlBuffer);
            }, string.Empty, string.Empty);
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
