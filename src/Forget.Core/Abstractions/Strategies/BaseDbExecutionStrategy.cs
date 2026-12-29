using Forget.Core.Abstractions.Models;
using Forget.Core.Models;
using Forget.Core.Utilities;
using System.Collections;
using System.Data.Common;
using System.Linq.Expressions;


namespace Forget.Core.Abstractions.Strategies
{
    internal abstract partial class BaseDbExecutionStrategy<TStrategy> : IDbExecutionStrategy where TStrategy : IDbCommandStrategy
    {
        public ISqlDialectStrategy SqlDialectStrategy { get; }

        protected readonly TStrategy dbCommandStrategy;

        protected BaseDbExecutionStrategy(TStrategy dbCommandStrategy)
        {
            this.dbCommandStrategy = dbCommandStrategy;
            SqlDialectStrategy = this.dbCommandStrategy.SqlDialectStrategy;
        }

        public virtual async Task LoadDbCacheImplAsync<TEntity>(DbConnection connection, bool sync, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            await GetColumnsImplAsync<TEntity>(connection, sync, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<IReadOnlyList<TEntity>> GetAllImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, bool>>? predicate, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetAllCommand(connection, predicate, sortDescriptors);
            return await QueryImplAsync<TEntity>(connection, sync, command, null, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<IReadOnlyList<TEntity>> GetAllImplAsync<TEntity>(DbConnection connection, bool sync, IFilterNode<TEntity>? filterNode, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetAllCommand(connection, filterNode, sortDescriptors);
            return await QueryImplAsync<TEntity>(connection, sync, command, null, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity> GetFirstImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, bool>>? predicate, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetFirstCommand(connection, predicate, sortDescriptors);
            return await QueryFirstImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity> GetFirstImplAsync<TEntity>(DbConnection connection, bool sync, IFilterNode<TEntity>? filterNode, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetFirstCommand(connection, filterNode, sortDescriptors);
            return await QueryFirstImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity?> GetFirstOrDefaultImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, bool>>? predicate, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetFirstOrDefaultCommand(connection, predicate, sortDescriptors);
            return await QueryFirstOrDefaultImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity?> GetFirstOrDefaultImplAsync<TEntity>(DbConnection connection, bool sync, IFilterNode<TEntity>? filterNode, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetFirstOrDefaultCommand(connection, filterNode, sortDescriptors);
            return await QueryFirstOrDefaultImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity> GetSingleImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetSingleCommand(connection, predicate);
            return await QuerySingleImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity> GetSingleImplAsync<TEntity>(DbConnection connection, bool sync, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetSingleCommand(connection, filterNode);
            return await QuerySingleImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity?> GetSingleOrDefaultImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetSingleOrDefaultCommand(connection, predicate);
            return await QuerySingleOrDefaultImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity?> GetSingleOrDefaultImplAsync<TEntity>(DbConnection connection, bool sync, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetSingleOrDefaultCommand(connection, filterNode);
            return await QuerySingleOrDefaultImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity?> GetByIdImplAsync<TEntity>(DbConnection connection, bool sync, object id, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetByIdCommand<TEntity>(connection, id);
            return await QueryFirstOrDefaultImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TEntity?> GetByIdImplAsync<TEntity, TKey>(DbConnection connection, bool sync, TKey id, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class where TKey : notnull
        {
            DbCommandInfo command = dbCommandStrategy.GetByIdCommand<TEntity, TKey>(connection, id);
            return await QueryFirstOrDefaultImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<IReadOnlyList<TEntity>> GetPageImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, bool>>? predicate, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, int? skip, int? take, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetPageCommand(connection, predicate, sortDescriptors, skip, take);
            return await QueryImplAsync<TEntity>(connection, sync, command, take, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<IReadOnlyList<TEntity>> GetPageImplAsync<TEntity>(DbConnection connection, bool sync, IFilterNode<TEntity>? filterNode, IEnumerable<SortDescriptor<TEntity>>? sortDescriptors, int? skip, int? take, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.GetPageCommand(connection, filterNode, sortDescriptors, skip, take);
            return await QueryImplAsync<TEntity>(connection, sync, command, take, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> UpdateImplAsync<TEntity>(DbConnection connection, bool sync, TEntity entity, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.UpdateCommand(connection, entity);
            return await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> UpdateImplAsync<TEntity>(DbConnection connection, bool sync, object values, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.UpdateCommand(connection, values, predicate);
            return await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> UpdateImplAsync<TEntity>(DbConnection connection, bool sync, object values, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.UpdateCommand(connection, values, filterNode);
            return await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> InsertImplAsync<TEntity>(DbConnection connection, bool sync, TEntity entity, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.InsertCommand(connection, entity);
            (int rows, object? id) = await ExecuteGeneratedIdImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
            SetGeneratedId(entity, id);

            return rows;
        }

        public virtual async Task<int> DeleteImplAsync<TEntity>(DbConnection connection, bool sync, TEntity entity, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.DeleteCommand(connection, entity);
            return await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> DeleteImplAsync<TEntity>(DbConnection connection, bool sync, object id, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.DeleteCommand<TEntity>(connection, id);
            return await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> DeleteImplAsync<TEntity, TKey>(DbConnection connection, bool sync, TKey id, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class where TKey : notnull
        {
            DbCommandInfo command = dbCommandStrategy.DeleteCommand<TEntity, TKey>(connection, id);
            return await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> DeleteImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.DeleteCommand(connection, predicate);
            return await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> DeleteImplAsync<TEntity>(DbConnection connection, bool sync, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.DeleteCommand(connection, filterNode);
            return await ExecuteImplAsync(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> UpsertImplAsync<TEntity>(DbConnection connection, bool sync, TEntity entity, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.UpsertCommand(connection, entity);
            (int rows, object? id) = await ExecuteGeneratedIdImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
            SetGeneratedId(entity, id);

            return rows;
        }

        public virtual async Task<IReadOnlyList<TEntity>> GetByIdRangeImplAsync<TEntity>(DbConnection connection, bool sync, IEnumerable ids, int batchSize, int chunkSize, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(ids);

            IReadOnlyList<DbCommandInfo> commands = dbCommandStrategy.GetByIdRangeCommands<TEntity>(connection, ids, batchSize, chunkSize);
            return await QueryByIdRangeImplAsync<TEntity>(connection, sync, commands, ids is ICollection collection ? collection.Count : 0, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<IReadOnlyList<TEntity>> GetByIdRangeImplAsync<TEntity, TKey>(DbConnection connection, bool sync, IEnumerable<TKey> ids, int batchSize, int chunkSize, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class where TKey : notnull
        {
            ArgumentNullException.ThrowIfNull(ids);

            IReadOnlyList<DbCommandInfo> commands = dbCommandStrategy.GetByIdRangeCommands<TEntity, TKey>(connection, ids, batchSize, chunkSize);
            int idCount = ids is ICollection<TKey> collection ? collection.Count : 0;

            if (PropertyHelper.IsBoundAsIs<TKey>())
                return await QueryByIdRangeImplAsync<TEntity, TKey>(connection, sync, commands, idCount, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);

            return await QueryByIdRangeImplAsync<TEntity>(connection, sync, commands, idCount, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> UpdateRangeImplAsync<TEntity>(DbConnection connection, bool sync, IEnumerable<TEntity> entities, int batchSize, int chunkSize, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];
            IEnumerable<DbCommandInfo> commands = GetRangeCommands(entityArray, batchSize, x => dbCommandStrategy.UpdateRangeCommands(connection, x, batchSize, chunkSize));

            return await ExecuteRangeImplAsync(connection, sync, commands, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> InsertRangeImplAsync<TEntity>(DbConnection connection, bool sync, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];
            IEnumerable<DbCommandInfo> commands = GetRangeCommands(entityArray, batchSize, x => dbCommandStrategy.InsertRangeCommands(connection, x, populateIds, batchSize, chunkSize));

            if (populateIds)
                return await ExecuteGeneratedIdRangeImplAsync(connection, sync, commands, entityArray, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);

            return await ExecuteRangeImplAsync(connection, sync, commands, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> DeleteRangeImplAsync<TEntity>(DbConnection connection, bool sync, IEnumerable<TEntity> entities, int batchSize, int chunkSize, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            IReadOnlyList<DbCommandInfo> commands = dbCommandStrategy.DeleteRangeCommands(connection, entities, batchSize, chunkSize);
            return await ExecuteRangeImplAsync(connection, sync, commands, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> DeleteRangeImplAsync<TEntity>(DbConnection connection, bool sync, IEnumerable ids, int batchSize, int chunkSize, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            IReadOnlyList<DbCommandInfo> commands = dbCommandStrategy.DeleteRangeCommands<TEntity>(connection, ids, batchSize, chunkSize);
            return await ExecuteRangeImplAsync(connection, sync, commands, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> DeleteRangeImplAsync<TEntity, TKey>(DbConnection connection, bool sync, IEnumerable<TKey> ids, int batchSize, int chunkSize, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class where TKey : notnull
        {
            IReadOnlyList<DbCommandInfo> commands = dbCommandStrategy.DeleteRangeCommands<TEntity, TKey>(connection, ids, batchSize, chunkSize);
            return await ExecuteRangeImplAsync(connection, sync, commands, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<int> UpsertRangeImplAsync<TEntity>(DbConnection connection, bool sync, IEnumerable<TEntity> entities, bool populateIds, int batchSize, int chunkSize, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(entities);

            TEntity[] entityArray = entities as TEntity[] ?? [.. entities];
            IEnumerable<DbCommandInfo> commands = GetRangeCommands(entityArray, batchSize, x => dbCommandStrategy.UpsertRangeCommands(connection, x, populateIds, batchSize, chunkSize));

            if (populateIds)
                return await ExecuteGeneratedIdRangeImplAsync(connection, sync, commands, entityArray, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);

            return await ExecuteRangeImplAsync(connection, sync, commands, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<bool> ExistsImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.ExistsCommand(connection, predicate);
            return await ExecuteScalarImplAsync<bool>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<bool> ExistsImplAsync<TEntity>(DbConnection connection, bool sync, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.ExistsCommand(connection, filterNode);
            return await ExecuteScalarImplAsync<bool>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<long> CountImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.CountCommand(connection, predicate);
            return await ExecuteScalarImplAsync<long>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<long> CountImplAsync<TEntity>(DbConnection connection, bool sync, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.CountCommand(connection, filterNode);
            return await ExecuteScalarImplAsync<long>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<long> CountImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, object?>> selector, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.CountCommand(connection, selector, predicate);
            return await ExecuteScalarImplAsync<long>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<long> CountImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, object?>> selector, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.CountCommand(connection, selector, filterNode);
            return await ExecuteScalarImplAsync<long>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<long> CountImplAsync<TEntity>(DbConnection connection, bool sync, string propertyName, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.CountCommand(connection, propertyName, predicate);
            return await ExecuteScalarImplAsync<long>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<long> CountImplAsync<TEntity>(DbConnection connection, bool sync, string propertyName, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.CountCommand(connection, propertyName, filterNode);
            return await ExecuteScalarImplAsync<long>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<decimal?> AvgImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, decimal?>> selector, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.AvgCommand(connection, selector, predicate);
            return (await ExecuteScalarImplAsync<string?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false)).ParseDecimal();
        }

        public virtual async Task<decimal?> AvgImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, decimal?>> selector, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.AvgCommand(connection, selector, filterNode);
            return (await ExecuteScalarImplAsync<string?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false)).ParseDecimal();
        }

        public virtual async Task<decimal?> AvgImplAsync<TEntity>(DbConnection connection, bool sync, string propertyName, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.AvgCommand(connection, propertyName, predicate);
            return (await ExecuteScalarImplAsync<string?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false)).ParseDecimal();
        }

        public virtual async Task<decimal?> AvgImplAsync<TEntity>(DbConnection connection, bool sync, string propertyName, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.AvgCommand(connection, propertyName, filterNode);
            return (await ExecuteScalarImplAsync<string?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false)).ParseDecimal();
        }

        public virtual async Task<decimal?> SumImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, decimal?>> selector, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.SumCommand(connection, selector, predicate);
            return await ExecuteScalarImplAsync<decimal?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<decimal?> SumImplAsync<TEntity>(DbConnection connection, bool sync, Expression<Func<TEntity, decimal?>> selector, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.SumCommand(connection, selector, filterNode);
            return await ExecuteScalarImplAsync<decimal?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<decimal?> SumImplAsync<TEntity>(DbConnection connection, bool sync, string propertyName, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.SumCommand(connection, propertyName, predicate);
            return await ExecuteScalarImplAsync<decimal?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<decimal?> SumImplAsync<TEntity>(DbConnection connection, bool sync, string propertyName, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.SumCommand(connection, propertyName, filterNode);
            return await ExecuteScalarImplAsync<decimal?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TProperty?> MinImplAsync<TEntity, TProperty>(DbConnection connection, bool sync, Expression<Func<TEntity, TProperty?>> selector, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.MinCommand(connection, selector, predicate);
            return await ExecuteScalarImplAsync<TProperty?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TProperty?> MinImplAsync<TEntity, TProperty>(DbConnection connection, bool sync, Expression<Func<TEntity, TProperty?>> selector, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.MinCommand(connection, selector, filterNode);
            return await ExecuteScalarImplAsync<TProperty?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TProperty?> MinImplAsync<TEntity, TProperty>(DbConnection connection, bool sync, string propertyName, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.MinCommand<TEntity, TProperty>(connection, propertyName, predicate);
            return await ExecuteScalarImplAsync<TProperty?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TProperty?> MinImplAsync<TEntity, TProperty>(DbConnection connection, bool sync, string propertyName, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.MinCommand<TEntity, TProperty>(connection, propertyName, filterNode);
            return await ExecuteScalarImplAsync<TProperty?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TProperty?> MaxImplAsync<TEntity, TProperty>(DbConnection connection, bool sync, Expression<Func<TEntity, TProperty?>> selector, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.MaxCommand(connection, selector, predicate);
            return await ExecuteScalarImplAsync<TProperty?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TProperty?> MaxImplAsync<TEntity, TProperty>(DbConnection connection, bool sync, Expression<Func<TEntity, TProperty?>> selector, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.MaxCommand(connection, selector, filterNode);
            return await ExecuteScalarImplAsync<TProperty?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TProperty?> MaxImplAsync<TEntity, TProperty>(DbConnection connection, bool sync, string propertyName, Expression<Func<TEntity, bool>>? predicate, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.MaxCommand<TEntity, TProperty>(connection, propertyName, predicate);
            return await ExecuteScalarImplAsync<TProperty?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }

        public virtual async Task<TProperty?> MaxImplAsync<TEntity, TProperty>(DbConnection connection, bool sync, string propertyName, IFilterNode<TEntity>? filterNode, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.MaxCommand<TEntity, TProperty>(connection, propertyName, filterNode);
            return await ExecuteScalarImplAsync<TProperty?>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
        }
    }
}
