using Dapper;
using Forget.Core.Abstractions.Strategies;
using Forget.Core.Models;
using Forget.Oracle.Utilities;
using Oracle.ManagedDataAccess.Client;
using System.Data.Common;


namespace Forget.Oracle.Strategies
{
    internal sealed partial class DbExecutionStrategy : BaseDbExecutionStrategy<DbCommandStrategy>
    {
        protected override object? GetParameters(DbCommandInfo command)
        {
            return new ConfiguredParameters(command.Parameters, x =>
            {
                OracleCommandHelper.BindByPosition(x);
                OracleCommandHelper.BindLongValuesAsLobs(x);
                OracleCommandHelper.FetchLobsWithRows(x);
            });
        }

        protected override async Task<(int, List<object?>)> ExecuteGeneratedIdsImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, IReadOnlyList<TEntity> entities, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            string idParameterName = SqlTranslationContext.GeneratedIdParameterName;

            int rows = await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
            DynamicParameters parameters = command.Parameters!;

            if (parameters is ArrayDynamicParameters)
                return (rows, [.. parameters.Get<Array>(idParameterName)]);

            List<object?> ids = [.. Enumerable.Range(0, entities.Count).Select(x => parameters.Get<object?>($"{idParameterName}_{x}") ?? DBNull.Value)];
            return (parameters.Get<int>(SqlTranslationContext.AffectedRowsParameterName), ids);
        }

        protected override async Task<TResult> ExecuteRangeCommandImplAsync<TResult>(bool sync, DbCommandInfo command, Func<Task<TResult>> execute, DbTransaction? transaction, CancellationToken cancellationToken)
        {
            if (transaction is not OracleTransaction oracleTransaction || command.Parameters is not ArrayDynamicParameters)
                return await execute().ConfigureAwait(false);

            string savepoint = "FORGET_RANGE";

            if (sync)
                oracleTransaction.Save(savepoint);
            else
                await oracleTransaction.SaveAsync(savepoint, cancellationToken).ConfigureAwait(false);

            try
            {
                return await execute().ConfigureAwait(false);
            }
            catch
            {
                try
                {
                    if (sync)
                        oracleTransaction.Rollback(savepoint);
                    else
                        await oracleTransaction.RollbackAsync(savepoint, CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {

                }

                throw;
            }
        }
    }
}
