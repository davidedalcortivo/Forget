using Dapper;
using System.Data;


namespace Forget.Core.Models
{
    internal sealed class ArrayDynamicParameters : DynamicParameters, SqlMapper.IDynamicParameters
    {
        private readonly string[] _names;
        private readonly object?[][] _columns;
        private readonly Action<IDbCommand, IDbDataParameter[][]> _bindArrays;

        public int RowCount { get; }

        public ArrayDynamicParameters(string[] names, object?[][] columns, int rowCount, Action<IDbCommand, IDbDataParameter[][]> bindArrays)
        {
            _names = names;
            _columns = columns;
            _bindArrays = bindArrays;
            RowCount = rowCount;

            for (int i = 0; i < names.Length; i++)
                Add(names[i], new ArrayParameter(columns[i]));
        }

        void SqlMapper.IDynamicParameters.AddParameters(IDbCommand command, SqlMapper.Identity identity)
        {
            AddParameters(command, identity);
            _bindArrays(command, CreateColumnParameters(command, identity));
        }

        private IDbDataParameter[][] CreateColumnParameters(IDbCommand command, SqlMapper.Identity identity)
        {
            IDbDataParameter[][] columnParameters = new IDbDataParameter[_names.Length][];

            for (int i = 0; i < columnParameters.Length; i++)
                columnParameters[i] = new IDbDataParameter[RowCount];

            using IDbCommand rowCommand = command.Connection!.CreateCommand();

            for (int i = 0; i < RowCount; i++)
            {
                DynamicParameters rowParameters = new();

                for (int j = 0; j < _names.Length; j++)
                    rowParameters.Add(_names[j], _columns[j][i]);

                ((SqlMapper.IDynamicParameters)rowParameters).AddParameters(rowCommand, identity);

                if (rowCommand.Parameters.Count != _names.Length)
                    throw new NotSupportedException("A property that Dapper expands into several parameters, such as a list, can't be written.");

                for (int j = 0; j < _names.Length; j++)
                    columnParameters[j][i] = (IDbDataParameter)rowCommand.Parameters[j]!;

                rowCommand.Parameters.Clear();
            }

            return columnParameters;
        }
    }
}
