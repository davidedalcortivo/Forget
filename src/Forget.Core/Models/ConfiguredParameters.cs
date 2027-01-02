using Dapper;
using System.Data;


namespace Forget.Core.Models
{
    internal sealed class ConfiguredParameters : SqlMapper.IDynamicParameters
    {
        private readonly SqlMapper.IDynamicParameters? _parameters;
        private readonly Action<IDbCommand> _configureCommand;

        public ConfiguredParameters(DynamicParameters? parameters, Action<IDbCommand> configureCommand)
        {
            _parameters = parameters;
            _configureCommand = configureCommand;
        }

        public void AddParameters(IDbCommand command, SqlMapper.Identity identity)
        {
            _parameters?.AddParameters(command, identity);
            _configureCommand(command);
        }
    }
}
