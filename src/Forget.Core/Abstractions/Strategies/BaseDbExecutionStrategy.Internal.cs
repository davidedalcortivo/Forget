using Dapper;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Data;
using System.Data.Common;
using System.Reflection;


namespace Forget.Core.Abstractions.Strategies
{
    internal abstract partial class BaseDbExecutionStrategy<TStrategy> : IDbExecutionStrategy where TStrategy : IDbCommandStrategy
    {
        protected virtual StringComparer ColumnNameComparer { get; } = StringComparer.OrdinalIgnoreCase;

        protected virtual void EnsureTransaction(DbConnection connection, DbTransaction? transaction)
        {
            if (transaction is not null && transaction.Connection != connection)
                throw new ArgumentException("The provided transaction does not belong to the current connection.");
        }

        protected virtual object? GetParameters(DbCommandInfo command)
        {
            return command.Parameters;
        }

        protected virtual async Task GetColumnsImplAsync<TEntity>(DbConnection connection, bool sync, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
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
                        DbCommandInfo command = dbCommandStrategy.GetColumnsCommand<TEntity>(connection);
                        columns = (await QueryImplAsync<DbColumnInfo>(connection, sync, command, null, null, commandTimeout, cancellationToken).ConfigureAwait(false))
                            .ToDictionary(x => x.Name, x => x, ColumnNameComparer);

                        DbColumnInfoCache<TEntity>.Add(connectionId, columns);
                    }
                }
                finally
                {
                    semaphore.Release();
                }
            }
        }

        protected virtual async Task<IReadOnlyList<TEntity>> QueryImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, int? take, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (take == 0)
                return [];

            if (sync)
                return connection.Query<TEntity>(command.Sql, GetParameters(command), transaction, true, commandTimeout).AsList();

            return (await connection.QueryAsync<TEntity>(new CommandDefinition(command.Sql, GetParameters(command), transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false)).AsList();
        }

        protected virtual async Task<TEntity> QueryFirstImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.QueryFirst<TEntity>(command.Sql, GetParameters(command), transaction, commandTimeout);

            return await connection.QueryFirstAsync<TEntity>(new CommandDefinition(command.Sql, GetParameters(command), transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<TEntity?> QueryFirstOrDefaultImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.QueryFirstOrDefault<TEntity?>(command.Sql, GetParameters(command), transaction, commandTimeout);

            return await connection.QueryFirstOrDefaultAsync<TEntity?>(new CommandDefinition(command.Sql, GetParameters(command), transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<TEntity> QuerySingleImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.QuerySingle<TEntity>(command.Sql, GetParameters(command), transaction, commandTimeout);

            return await connection.QuerySingleAsync<TEntity>(new CommandDefinition(command.Sql, GetParameters(command), transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<TEntity?> QuerySingleOrDefaultImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.QuerySingleOrDefault<TEntity?>(command.Sql, GetParameters(command), transaction, commandTimeout);

            return await connection.QuerySingleOrDefaultAsync<TEntity?>(new CommandDefinition(command.Sql, GetParameters(command), transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<IReadOnlyList<TEntity>> QueryByIdRangeImplAsync<TEntity>(DbConnection connection, bool sync, IReadOnlyList<DbCommandInfo> commands, int idCount, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            PropertyInfo idProperty = EntityInfoCache<TEntity>.IdProperty;
            Func<TEntity, object?> idGetter = EntityInfoCache<TEntity>.PropertyGettersByPropertyName[idProperty.Name];

            return await QueryByIdRangeImplAsync(connection, sync, commands, idCount, idGetter, IdEqualityComparer.Instance, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        protected virtual async Task<IReadOnlyList<TEntity>> QueryByIdRangeImplAsync<TEntity, TKey>(DbConnection connection, bool sync, IReadOnlyList<DbCommandInfo> commands, int idCount, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class where TKey : notnull
        {
            return await QueryByIdRangeImplAsync(connection, sync, commands, idCount, TypedIdGetterCache<TEntity, TKey>.Getter, TypedIdEqualityComparer<TKey>.Instance, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        protected virtual async Task<IReadOnlyList<TEntity>> QueryByIdRangeImplAsync<TEntity, TKey>(DbConnection connection, bool sync, IReadOnlyList<DbCommandInfo> commands, int idCount, Func<TEntity, TKey> idGetter, IEqualityComparer<TKey> idComparer, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            List<TEntity> entityList = [];

            if (commands.Count == 0)
                return entityList;

            EnsureTransaction(connection, transaction);

            HashSet<TKey> ids = new(idCount, idComparer);

            return await ExecuteInConnectionImplAsync(connection, sync, async () =>
            {
                foreach (DbCommandInfo command in commands)
                {
                    IReadOnlyList<TEntity> entities = await QueryImplAsync<TEntity>(connection, sync, command, null, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);

                    foreach (TEntity entity in entities)
                    {
                        if (ids.Add(idGetter(entity)))
                            entityList.Add(entity);
                    }
                }

                return entityList;
            }, cancellationToken).ConfigureAwait(false);
        }

        protected virtual async Task<int> ExecuteImplAsync(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken)
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.Execute(command.Sql, GetParameters(command), transaction, commandTimeout);

            return await connection.ExecuteAsync(new CommandDefinition(command.Sql, GetParameters(command), transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<(int, object?)> ExecuteGeneratedIdImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            GeneratedIdSource generatedIdSource = SqlDialectStrategy.GetGeneratedIdSource<TEntity>();

            if (generatedIdSource == GeneratedIdSource.ResultSet)
                return await QueryGeneratedIdImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);

            int rows = await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
            object? id = generatedIdSource == GeneratedIdSource.OutputParameter ? command.Parameters!.Get<object?>(SqlTranslationContext.GeneratedIdParameterName) : null;

            return (rows, id);
        }

        protected virtual async Task<(int, object?)> QueryGeneratedIdImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            (int rows, List<List<object?>> resultIds) = await QueryGeneratedIdsImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
            return (rows, resultIds.SelectMany(x => x).LastOrDefault(x => x is not DBNull));
        }

        protected virtual async Task<(int, List<List<object?>>)> QueryGeneratedIdsImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            PropertyInfo idProperty = EntityInfoCache<TEntity>.IdProperty;
            string idColumnName = EntityInfoCache<TEntity>.ColumnNamesByPropertyName[idProperty.Name];
            CommandDefinition commandDefinition = new(command.Sql, GetParameters(command), transaction, commandTimeout, cancellationToken: cancellationToken);
            DbDataReader reader;
            List<List<object?>> resultIds = [];

            if (sync)
                reader = (DbDataReader)connection.ExecuteReader(commandDefinition);
            else
                reader = await connection.ExecuteReaderAsync(commandDefinition).ConfigureAwait(false);

            try
            {
                do
                {
                    bool isId = reader.FieldCount == 1 && reader.GetName(0) == idColumnName;
                    Func<DbDataReader, object>? parser = isId ? reader.GetRowParser(idProperty.PropertyType) : null;
                    List<object?> ids = [];

                    while (sync ? reader.Read() : await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    {
                        if (parser is not null)
                            ids.Add(reader.IsDBNull(0) ? DBNull.Value : parser(reader));
                    }

                    if (isId)
                        resultIds.Add(ids);
                }
                while (sync ? reader.NextResult() : await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));

                if (sync)
                    reader.Close();
                else
                    await reader.CloseAsync().ConfigureAwait(false);

                return (reader.RecordsAffected, resultIds);
            }
            finally
            {
                if (sync)
                    reader.Dispose();
                else
                    await reader.DisposeAsync().ConfigureAwait(false);
            }
        }

        protected virtual async Task<(int, List<object?>)> ExecuteGeneratedIdsImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, IReadOnlyList<TEntity> entities, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            (int rows, List<List<object?>> resultIds) = await QueryGeneratedIdsImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
            return (rows, [.. resultIds.SelectMany(x => x)]);
        }

        protected virtual void SetGeneratedId<TEntity>(TEntity entity, object? id) where TEntity : class
        {
            if (id is null)
                return;

            Type idType = EntityInfoCache<TEntity>.IdProperty.PropertyType;
            EntityInfoCache<TEntity>.GeneratedIdSetter!(entity, PropertyHelper.ConvertTo(idType, id));
        }

        protected virtual IEnumerable<DbCommandInfo> GetRangeCommands<TEntity>(TEntity[] entities, int batchSize, Func<TEntity[], IReadOnlyList<DbCommandInfo>> createCommands) where TEntity : class
        {
            return createCommands(entities);
        }

        protected virtual async Task<TResult> ExecuteRangeCommandImplAsync<TResult>(bool sync, DbCommandInfo command, Func<Task<TResult>> execute, DbTransaction? transaction, CancellationToken cancellationToken)
        {
            return await execute().ConfigureAwait(false);
        }

        protected virtual async Task<int> ExecuteRangeImplAsync(DbConnection connection, bool sync, IEnumerable<DbCommandInfo> commands, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken)
        {
            EnsureTransaction(connection, transaction);

            if (commands.TryGetNonEnumeratedCount(out int count) && count == 0)
                return 0;

            return await ExecuteInTransactionImplAsync(connection, sync, async x =>
            {
                int result = 0;

                foreach (DbCommandInfo command in commands)
                    result += await ExecuteRangeCommandImplAsync(sync, command, () => ExecuteImplAsync(connection, sync, command, x, commandTimeout, cancellationToken), transaction, cancellationToken).ConfigureAwait(false);

                return result;
            }, transaction, cancellationToken).ConfigureAwait(false);
        }

        protected virtual async Task<int> ExecuteGeneratedIdRangeImplAsync<TEntity>(DbConnection connection, bool sync, IEnumerable<DbCommandInfo> commands, TEntity[] entities, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (entities.Length == 0)
                return 0;

            Type idType = EntityInfoCache<TEntity>.IdProperty.PropertyType;
            List<object?> ids = new(entities.Length);

            int result = await ExecuteInTransactionImplAsync(connection, sync, async x =>
            {
                int result = 0;

                foreach (DbCommandInfo command in commands)
                {
                    ArraySegment<TEntity> commandEntities = new(entities, ids.Count, command.RowCount);
                    (int rows, List<object?> commandIds) = await ExecuteRangeCommandImplAsync(sync, command, () => ExecuteGeneratedIdsImplAsync(connection, sync, command, commandEntities, x, commandTimeout, cancellationToken), transaction, cancellationToken).ConfigureAwait(false);

                    if (commandIds.Count != command.RowCount || commandIds.Contains(DBNull.Value))
                        throw new InvalidOperationException($"The database didn't return the key of every row written for the entity '{typeof(TEntity).Name}'. The keys can only be populated when the database generates them, such as with an identity or auto-increment column.");

                    ids.AddRange(commandIds.Select(x => x is null ? null : PropertyHelper.ConvertTo(idType, x)));
                    result += rows;
                }

                return result;
            }, transaction, cancellationToken).ConfigureAwait(false);

            for (int i = 0; i < entities.Length; i++)
                SetGeneratedId(entities[i], ids[i]);

            return result;
        }

        protected virtual async Task<TResult> ExecuteInConnectionImplAsync<TResult>(DbConnection connection, bool sync, Func<Task<TResult>> execute, CancellationToken cancellationToken)
        {
            bool ownsConnection = connection.State == ConnectionState.Closed;

            try
            {
                if (ownsConnection)
                {
                    if (sync)
                        connection.Open();
                    else
                        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                }

                return await execute().ConfigureAwait(false);
            }
            finally
            {
                if (ownsConnection)
                {
                    if (sync)
                        connection.Close();
                    else
                        await connection.CloseAsync().ConfigureAwait(false);
                }
            }
        }

        protected virtual async Task<TResult> ExecuteInTransactionImplAsync<TResult>(DbConnection connection, bool sync, Func<DbTransaction, Task<TResult>> execute, DbTransaction? transaction, CancellationToken cancellationToken)
        {
            EnsureTransaction(connection, transaction);

            return await ExecuteInConnectionImplAsync(connection, sync, async () =>
            {
                bool ownsTransaction = transaction is null;
                DbTransaction? _transaction = transaction;
                DbTransaction? tempTransaction = null;

                try
                {
                    if (ownsTransaction)
                    {
                        if (sync)
                            tempTransaction = connection.BeginTransaction();
                        else
                            tempTransaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
                    }

                    _transaction ??= tempTransaction!;

                    TResult result = await execute(_transaction).ConfigureAwait(false);

                    if (ownsTransaction)
                    {
                        if (sync)
                            _transaction.Commit();
                        else
                            await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                    }

                    return result;
                }
                catch
                {
                    try
                    {
                        if (ownsTransaction && _transaction is not null)
                        {
                            if (sync)
                                _transaction.Rollback();
                            else
                                await _transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                        }
                    }
                    catch
                    {

                    }

                    throw;
                }
                finally
                {
                    if (tempTransaction is not null)
                    {
                        if (sync)
                            tempTransaction.Dispose();
                        else
                            await tempTransaction.DisposeAsync().ConfigureAwait(false);
                    }
                }
            }, cancellationToken).ConfigureAwait(false);
        }

        protected virtual async Task<TResult> ExecuteInSavepointImplAsync<TResult>(bool sync, Func<Task<TResult>> execute, DbTransaction transaction, CancellationToken cancellationToken)
        {
            string savepoint = "FORGET_RANGE";

            if (sync)
                transaction.Save(savepoint);
            else
                await transaction.SaveAsync(savepoint, cancellationToken).ConfigureAwait(false);

            try
            {
                TResult result = await execute().ConfigureAwait(false);

                if (sync)
                    transaction.Release(savepoint);
                else
                    await transaction.ReleaseAsync(savepoint, cancellationToken).ConfigureAwait(false);

                return result;
            }
            catch
            {
                try
                {
                    if (sync)
                    {
                        transaction.Rollback(savepoint);
                        transaction.Release(savepoint);
                    }
                    else
                    {
                        await transaction.RollbackAsync(savepoint, CancellationToken.None).ConfigureAwait(false);
                        await transaction.ReleaseAsync(savepoint, CancellationToken.None).ConfigureAwait(false);
                    }
                }
                catch
                {

                }

                throw;
            }
        }

        protected virtual async Task<TProperty?> ExecuteScalarImplAsync<TProperty>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken)
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.ExecuteScalar<TProperty?>(command.Sql, GetParameters(command), transaction, commandTimeout);

            return await connection.ExecuteScalarAsync<TProperty?>(new CommandDefinition(command.Sql, GetParameters(command), transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }
    }
}
