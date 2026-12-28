using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Data.Common;


namespace Forget.PostgreSql.Strategies
{
    internal sealed partial class DbExecutionStrategy : BaseDbExecutionStrategy<DbCommandStrategy>
    {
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

        protected override async Task GetColumnsImplAsync<TEntity>(DbConnection connection, bool sync, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            string connectionId = SqlDialectStrategy.GetConnectionId(connection);
            IReadOnlyList<DbColumnInfo>? columns = DbColumnInfoCache<TEntity>.GetListValueOrDefault(connectionId);

            if (columns is null)
            {
                SemaphoreSlim semaphore = DbColumnInfoCache<TEntity>.GetSemaphore(connectionId);

                if (sync)
                    semaphore.Wait(cancellationToken);
                else
                    await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

                try
                {
                    columns = DbColumnInfoCache<TEntity>.GetListValueOrDefault(connectionId);

                    if (columns is null)
                    {
                        DbCommandInfo command = dbCommandStrategy.GetColumnsCommand<TEntity>(connection);
                        columns = await QueryImplAsync<DbColumnInfo>(connection, sync, command, null, null, commandTimeout, cancellationToken).ConfigureAwait(false);

                        DbColumnInfoCache<TEntity>.Add(connectionId, columns);
                    }
                }
                finally
                {
                    semaphore.Release();
                }
            }
        }
    }
}
