using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Models;
using Forget.Sqlite.Utilities;
using System.Data.Common;


namespace Forget.Sqlite.Strategies
{
    internal sealed partial class DbExecutionStrategy : BaseDbExecutionStrategy<DbCommandStrategy>
    {
        protected override object? GetParameters(DbCommandInfo command)
        {
            return new ConfiguredParameters(command.Parameters, CommandHelper.PrefixParameterNames);
        }

        protected override Task GetColumnsImplAsync<TEntity>(DbConnection connection, bool sync, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            return Task.CompletedTask;
        }

        protected override async Task<(int, List<object?>)> ExecuteGeneratedIdsImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, IReadOnlyList<TEntity> entities, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            (int rows, List<List<object?>> resultIds) = await QueryGeneratedIdsImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
            return (rows, [resultIds.SelectMany(x => x).LastOrDefault()]);
        }

        protected override IEnumerable<DbCommandInfo> GetRangeCommands<TEntity>(TEntity[] entities, int batchSize, Func<TEntity[], IReadOnlyList<DbCommandInfo>> createCommands) where TEntity : class
        {
            if (batchSize <= 0 || entities.Length <= batchSize)
                return createCommands(entities);

            return entities.Chunk(batchSize).SelectMany(createCommands);
        }

        protected override async Task<int> ExecuteRangeImplAsync(DbConnection connection, bool sync, IEnumerable<DbCommandInfo> commands, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken)
        {
            EnsureTransaction(connection, transaction);

            if (commands.TryGetNonEnumeratedCount(out int count) && count == 0)
                return 0;

            return await ExecuteInTransactionImplAsync(connection, sync, async x =>
            {
                using IEnumerator<DbCommandInfo> enumerator = commands.GetEnumerator();
                int result = 0;
                bool hasCommand = enumerator.MoveNext();

                IEnumerable<object?> GetSameSqlParameters(string sql)
                {
                    while (hasCommand && enumerator.Current.Sql == sql)
                    {
                        yield return GetParameters(enumerator.Current);
                        hasCommand = enumerator.MoveNext();
                    }
                }

                while (hasCommand)
                {
                    string sql = enumerator.Current.Sql;

                    if (sync)
                        result += connection.Execute(sql, GetSameSqlParameters(sql), x, commandTimeout);
                    else
                        result += await connection.ExecuteAsync(new CommandDefinition(sql, GetSameSqlParameters(sql), x, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
                }

                return result;
            }, transaction, cancellationToken).ConfigureAwait(false);
        }

        protected override async Task<TResult> ExecuteInTransactionImplAsync<TResult>(DbConnection connection, bool sync, Func<DbTransaction, Task<TResult>> execute, DbTransaction? transaction, CancellationToken cancellationToken)
        {
            if (transaction is null)
                return await base.ExecuteInTransactionImplAsync(connection, sync, execute, transaction, cancellationToken).ConfigureAwait(false);

            return await ExecuteInSavepointImplAsync(sync, () => execute(transaction), transaction, cancellationToken).ConfigureAwait(false);
        }
    }
}
