using Forget.Core.Abstractions.Strategies;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Data.Common;


namespace Forget.PostgreSql.Strategies
{
    internal sealed partial class DbExecutionStrategy : BaseDbExecutionStrategy<DbCommandStrategy>
    {
        protected override StringComparer ColumnNameComparer { get; } = StringComparer.Ordinal;

        protected override async Task<(int, List<object?>)> ExecuteGeneratedIdsImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, IReadOnlyList<TEntity> entities, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            (int rows, List<List<object?>> resultIds) = await QueryGeneratedIdsImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
            bool isUpdateInsert = resultIds.Count > entities.Count;
            List<object?> ids = new(entities.Count);
            int i = 0;

            foreach (TEntity entity in entities)
            {
                object? id = resultIds[i++].LastOrDefault();

                if (isUpdateInsert && PropertyHelper.HasGeneratedUpsertKey(entity))
                    id = resultIds[i++].LastOrDefault() ?? id;

                ids.Add(id);
            }

            return (rows, ids);
        }
    }
}
