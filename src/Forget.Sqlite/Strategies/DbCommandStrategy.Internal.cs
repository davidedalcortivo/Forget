using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Text;


namespace Forget.Sqlite.Strategies
{
    internal sealed partial class DbCommandStrategy : BaseDbCommandStrategy<SqlBuilderStrategy>
    {
        private IEnumerable<DbCommandInfo> BuildRowCommands<TEntity>(IEnumerable<TEntity> entities, Action<StringBuilder, DynamicParameters, TEntity> renderRow) where TEntity : class
        {
            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];

            if (entityArray.Length == 0)
                return [];

            return BuildRangeCommands(entityArray.Length, 1, 0, (batchBuffer, batchStart, start, end, parameters) => renderRow(batchBuffer, parameters, entityArray[start]), string.Empty, string.Empty);
        }

        private void RenderUpsertRowSql<TEntity>(StringBuilder sqlBuffer, DynamicParameters parameters, TEntity entity) where TEntity : class
        {
            if (PropertyHelper.HasGeneratedUpsertKey(entity))
                RenderUpdateInsertSql(sqlBuffer, SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpdateInsertRangeSql, parameters, entity, string.Empty, "    ", "    ");
            else
                SqlBuilderCache<TEntity, SqlBuilderStrategy>.UpsertRangeSql.RenderTo(sqlBuffer, RenderInsertParameters(parameters, entity, string.Empty, "    "));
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
