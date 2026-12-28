using Dapper;
using System.Data;


namespace Forget.Core.Models
{
    internal sealed class IndexedDynamicParameters : DynamicParameters, SqlMapper.IDynamicParameters
    {
        private readonly Action<IDbCommand> _configureCommand;

        public IndexedDynamicParameters(Action<IDbCommand> configureCommand)
        {
            _configureCommand = configureCommand;
        }

        void SqlMapper.IDynamicParameters.AddParameters(IDbCommand command, SqlMapper.Identity identity)
        {
            if (command.Parameters.Count > 0 || HasCustomParameters())
                AddParameters(command, identity);
            else
                AddParameters(new IndexedDbCommand(command), identity);

            _configureCommand(command);
        }

        private bool HasCustomParameters()
        {
            SqlMapper.IParameterLookup parameters = this;
            return ParameterNames.Any(x => parameters[x] is SqlMapper.ICustomQueryParameter);
        }
    }
}
