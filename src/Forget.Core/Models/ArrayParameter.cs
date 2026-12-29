using Dapper;
using System.Collections.ObjectModel;
using System.Data;


namespace Forget.Core.Models
{
    internal sealed class ArrayParameter : ReadOnlyCollection<object?>, SqlMapper.ICustomQueryParameter
    {
        public ArrayParameter(object?[] values) : base(values) { }

        public void AddParameter(IDbCommand command, string name)
        {
            IDbDataParameter parameter = command.CreateParameter();
            parameter.ParameterName = name;
            command.Parameters.Add(parameter);
        }
    }
}
