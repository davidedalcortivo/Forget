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
        protected virtual void EnsureTransaction(DbConnection connection, DbTransaction? transaction)
        {
            if (transaction is not null && transaction.Connection != connection)
                throw new ArgumentException("The provided transaction does not belong to the current connection.");
        }

        protected abstract Task GetColumnsImplAsync<TEntity>(DbConnection connection, bool sync, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class;

        protected virtual async Task<IReadOnlyList<TEntity>> QueryImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, int? take, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (take == 0)
                return [];

            if (sync)
                return connection.Query<TEntity>(command.Sql, command.Parameters, transaction, true, commandTimeout).AsList();

            return (await connection.QueryAsync<TEntity>(new CommandDefinition(command.Sql, command.Parameters, transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false)).AsList();
        }

        protected virtual async Task<TEntity> QueryFirstImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.QueryFirst<TEntity>(command.Sql, command.Parameters, transaction, commandTimeout);

            return await connection.QueryFirstAsync<TEntity>(new CommandDefinition(command.Sql, command.Parameters, transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<TEntity?> QueryFirstOrDefaultImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.QueryFirstOrDefault<TEntity?>(command.Sql, command.Parameters, transaction, commandTimeout);

            return await connection.QueryFirstOrDefaultAsync<TEntity?>(new CommandDefinition(command.Sql, command.Parameters, transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<TEntity> QuerySingleImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.QuerySingle<TEntity>(command.Sql, command.Parameters, transaction, commandTimeout);

            return await connection.QuerySingleAsync<TEntity>(new CommandDefinition(command.Sql, command.Parameters, transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<TEntity?> QuerySingleOrDefaultImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.QuerySingleOrDefault<TEntity?>(command.Sql, command.Parameters, transaction, commandTimeout);

            return await connection.QuerySingleOrDefaultAsync<TEntity?>(new CommandDefinition(command.Sql, command.Parameters, transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<IReadOnlyList<TEntity>> QueryByIdRangeImplAsync<TEntity>(DbConnection connection, bool sync, IReadOnlyList<DbCommandInfo> commands, int idCount, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            List<TEntity> entityList = [];

            if (commands.Count == 0)
                return entityList;

            PropertyInfo idProperty = EntityInfoCache<TEntity>.IdProperty;
            Func<TEntity, object?> idGetter = EntityInfoCache<TEntity>.PropertyGettersByPropertyName[idProperty.Name];
            HashSet<object> ids = new(idCount, IdEqualityComparer.Instance);

            foreach (DbCommandInfo command in commands)
            {
                IReadOnlyList<TEntity> entities = await QueryImplAsync<TEntity>(connection, sync, command, null, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);

                foreach (TEntity entity in entities)
                {
                    if (ids.Add(idGetter(entity)!))
                        entityList.Add(entity);
                }
            }

            return entityList;
        }

        protected virtual async Task<IReadOnlyList<TEntity>> QueryByIdRangeImplAsync<TEntity, TKey>(DbConnection connection, bool sync, IReadOnlyList<DbCommandInfo> commands, int idCount, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class where TKey : notnull
        {
            List<TEntity> entityList = [];

            if (commands.Count == 0)
                return entityList;

            Func<TEntity, TKey> idGetter = TypedIdGetterCache<TEntity, TKey>.Getter;
            HashSet<TKey> ids = new(idCount, TypedIdEqualityComparer<TKey>.Instance);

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
        }

        protected virtual async Task<int> ExecuteImplAsync(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken)
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.Execute(command.Sql, command.Parameters, transaction, commandTimeout);

            return await connection.ExecuteAsync(new CommandDefinition(command.Sql, command.Parameters, transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        protected virtual async Task<int> ExecuteInsertImplAsync<TEntity>(DbConnection connection, bool sync, DbCommandInfo command, TEntity entity, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            GeneratedIdSource generatedIdSource = SqlDialectStrategy.GetGeneratedIdSource<TEntity>();

            if (generatedIdSource == GeneratedIdSource.ResultSet)
            {
                EnsureTransaction(connection, transaction);

                Type idType = PropertyHelper.ToNullable(EntityInfoCache<TEntity>.IdProperty.PropertyType);
                List<object?> ids;

                if (sync)
                    ids = connection.Query(idType, command.Sql, command.Parameters, transaction, true, commandTimeout).AsList()!;
                else
                    ids = (await connection.QueryAsync(idType, new CommandDefinition(command.Sql, command.Parameters, transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false)).AsList()!;

                if (ids.Count > 0)
                    SetGeneratedId(entity, ids[0]);

                return ids.Count;
            }

            int result = await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);

            if (generatedIdSource == GeneratedIdSource.OutputParameter)
                SetGeneratedId(entity, command.Parameters!.Get<object?>(SqlTranslationContext.GeneratedIdParameterName));

            return result;
        }

        protected virtual void SetGeneratedId<TEntity>(TEntity entity, object? id) where TEntity : class
        {
            if (id is null)
                return;

            Type idType = EntityInfoCache<TEntity>.IdProperty.PropertyType;
            EntityInfoCache<TEntity>.GeneratedIdSetter!(entity, PropertyHelper.ConvertTo(idType, id));
        }

        protected virtual async Task<int> ExecuteRangeImplAsync(DbConnection connection, bool sync, IReadOnlyList<DbCommandInfo> commands, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken)
        {
            EnsureTransaction(connection, transaction);

            int result = 0;

            if (commands.Count == 0)
                return result;

            bool ownsConnection = connection.State == ConnectionState.Closed;
            bool ownsTransaction = transaction is null;
            DbTransaction? _transaction = transaction;
            DbTransaction? tempTransaction = null;

            try
            {
                if (ownsConnection)
                {
                    if (sync)
                        connection.Open();
                    else
                        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                }

                if (ownsTransaction)
                {
                    if (sync)
                        tempTransaction = connection.BeginTransaction();
                    else
                        tempTransaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
                }

                _transaction ??= tempTransaction!;

                foreach (DbCommandInfo command in commands)
                    result += await ExecuteImplAsync(connection, sync, command, _transaction, commandTimeout, cancellationToken).ConfigureAwait(false);

                if (ownsTransaction)
                {
                    if (sync)
                        _transaction.Commit();
                    else
                        await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                }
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

                if (ownsConnection)
                {
                    if (sync)
                        connection.Close();
                    else
                        await connection.CloseAsync().ConfigureAwait(false);
                }
            }

            return result;
        }

        protected virtual async Task<TProperty?> ExecuteScalarImplAsync<TProperty>(DbConnection connection, bool sync, DbCommandInfo command, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken)
        {
            EnsureTransaction(connection, transaction);

            if (sync)
                return connection.ExecuteScalar<TProperty?>(command.Sql, command.Parameters, transaction, commandTimeout);

            return await connection.ExecuteScalarAsync<TProperty?>(new CommandDefinition(command.Sql, command.Parameters, transaction, commandTimeout, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }
    }
}
