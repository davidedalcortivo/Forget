using Forget.Core.Abstractions.Strategies;
using Microsoft.Data.Sqlite;


namespace Forget.Sqlite.Strategies
{
    internal sealed partial class SqlDialectStrategy : BaseSqlDialectStrategy
    {
        protected override string BuildConnectionId(string connectionString)
        {
            SqliteConnectionStringBuilder builder = new(connectionString);
            return $"sqlite://{builder.DataSource}";
        }
    }
}
