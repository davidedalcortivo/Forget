using Forget.Core.Abstractions.Strategies;
using Forget.Core.Models;
using Forget.SqlServer.Utilities;


namespace Forget.SqlServer.Strategies
{
    internal sealed partial class DbExecutionStrategy : BaseDbExecutionStrategy<DbCommandStrategy>
    {
        protected override object? GetParameters(DbCommandInfo command)
        {
            return new ConfiguredParameters(command.Parameters, SqlCommandHelper.OmitParameterNames);
        }
    }
}
