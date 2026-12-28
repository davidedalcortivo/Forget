using Forget.Core.Abstractions.Strategies;
using Forget.Core.Models;
using System.Data.Common;
using System.Text.Json;


namespace Forget.Oracle.Strategies
{
    internal sealed partial class DbExecutionStrategy : BaseDbExecutionStrategy<DbCommandStrategy>
    {
        public static DbExecutionStrategy Instance { get; } = new(DbCommandStrategy.Instance);

        private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

        private DbExecutionStrategy(DbCommandStrategy strategy) : base(strategy) { }

        public override async Task<int> UpsertImplAsync<TEntity>(DbConnection connection, bool sync, TEntity entity, DbTransaction? transaction, int? commandTimeout, CancellationToken cancellationToken) where TEntity : class
        {
            DbCommandInfo command = dbCommandStrategy.UpsertCommand(connection, entity);
            (int rows, object? id) = await ExecuteGeneratedIdImplAsync<TEntity>(connection, sync, command, transaction, commandTimeout, cancellationToken).ConfigureAwait(false);
            SetGeneratedId(entity, id);

            return SqlDialectStrategy.GetGeneratedIdSource<TEntity>() == GeneratedIdSource.OutputParameter ? command.Parameters!.Get<int>(SqlTranslationContext.AffectedRowsParameterName) : rows;
        }
    }
}
