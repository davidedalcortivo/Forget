using System.Data;


namespace Forget.Sqlite.Utilities
{
    internal static class CommandHelper
    {
        public static void PrefixParameterNames(IDbCommand command)
        {
            foreach (IDataParameter parameter in command.Parameters)
                parameter.ParameterName = $"@{parameter.ParameterName}";
        }
    }
}
