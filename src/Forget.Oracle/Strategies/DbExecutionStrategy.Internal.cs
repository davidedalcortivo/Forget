using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Oracle.Utilities;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System.Data;
using System.Data.Common;
using System.Text.Json;


namespace Forget.Oracle.Strategies
{
    internal sealed partial class DbExecutionStrategy : BaseDbExecutionStrategy<DbCommandStrategy>
    {
        protected override object? GetParameters(DbCommandInfo command)
        {
            return new ConfiguredParameters(command.Parameters, OracleCommandHelper.FetchLobsWithRows);
        }

        protected override async Task<(int, List<object?>)> ExecuteGeneratedIdsImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, IReadOnlyList<TEntity> entities, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            string rowsParameterName = SqlTranslationContext.AffectedRowsParameterName;
            List<object?> ids = new(entities.Count);

            await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);

            for (int i = 0; i < entities.Count; i++)
                ids.Add(command.Parameters!.Get<object?>($"{SqlTranslationContext.GeneratedIdParameterName}_{i}") ?? DBNull.Value);

            int rows = command.Parameters!.ParameterNames.Contains(rowsParameterName) ? command.Parameters.Get<int>(rowsParameterName) : entities.Count;
            return (rows, ids);
        }

        protected override async Task GetColumnsImplAsync<TEntity>(DbConnection connection, bool sync, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            string connectionId = SqlDialectStrategy.GetConnectionId(connection);
            IDictionary<string, DbColumnInfo>? columns = DbColumnInfoCache<TEntity>.GetDictValueOrDefault(connectionId);

            if (columns is null)
            {
                SemaphoreSlim semaphore = DbColumnInfoCache<TEntity>.GetSemaphore(connectionId);

                if (sync)
                    semaphore.Wait(cancellationToken);
                else
                    await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

                try
                {
                    columns = DbColumnInfoCache<TEntity>.GetDictValueOrDefault(connectionId);

                    if (columns is null)
                    {
                        OracleConnection _connection = (OracleConnection)connection;
                        bool ownsConnection = _connection.State == ConnectionState.Closed;

                        try
                        {
                            if (ownsConnection)
                            {
                                if (sync)
                                    _connection.Open();
                                else
                                    await _connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                            }

                            DbCommandInfo command = dbCommandStrategy.GetColumnsCommand<TEntity>(_connection);
                            string schemaName = "SchemaName";
                            string tableName = "TableName";

                            using OracleCommand oracleCommand = _connection.CreateCommand();
                            using OracleParameter schemaParameter = new(schemaName, OracleDbType.Varchar2, ParameterDirection.Input);
                            using OracleParameter tableParameter = new(tableName, OracleDbType.Varchar2, ParameterDirection.Input);
                            using OracleParameter resultParameter = new("result", OracleDbType.Clob, ParameterDirection.Output);

                            oracleCommand.BindByName = true;
                            oracleCommand.CommandText = command.Sql;

                            if (commandTimeout.HasValue)
                                oracleCommand.CommandTimeout = commandTimeout.Value;

                            oracleCommand.Parameters.Add(schemaParameter).Value = (object?)command.Parameters!.Get<string?>(schemaName) ?? DBNull.Value;
                            oracleCommand.Parameters.Add(tableParameter).Value = command.Parameters!.Get<string>(tableName);
                            oracleCommand.Parameters.Add(resultParameter);

                            if (sync)
                                _ = oracleCommand.ExecuteNonQuery();
                            else
                                _ = await oracleCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

                            string json = ((OracleClob)resultParameter.Value).Value;
                            columns = (JsonSerializer.Deserialize<List<DbColumnInfo>>(json, _jsonOptions) ?? [])
                                .ToDictionary(x => x.Name, x => x, StringComparer.OrdinalIgnoreCase);

                            DbColumnInfoCache<TEntity>.Add(connectionId, columns);
                        }
                        finally
                        {
                            if (ownsConnection)
                            {
                                if (sync)
                                    _connection.Close();
                                else
                                    await _connection.CloseAsync().ConfigureAwait(false);
                            }
                        }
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
