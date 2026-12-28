using System.Data;
using System.Diagnostics.CodeAnalysis;


namespace Forget.Core.Models
{
    internal sealed class IndexedDbCommand : IDbCommand
    {
        private readonly IDbCommand _command;

        public IDataParameterCollection Parameters { get; }

        [AllowNull]
        public string CommandText
        {
            get => _command.CommandText;
            set => _command.CommandText = value;
        }

        public int CommandTimeout
        {
            get => _command.CommandTimeout;
            set => _command.CommandTimeout = value;
        }

        public CommandType CommandType
        {
            get => _command.CommandType;
            set => _command.CommandType = value;
        }

        public IDbConnection? Connection
        {
            get => _command.Connection;
            set => _command.Connection = value;
        }

        public IDbTransaction? Transaction
        {
            get => _command.Transaction;
            set => _command.Transaction = value;
        }

        public UpdateRowSource UpdatedRowSource
        {
            get => _command.UpdatedRowSource;
            set => _command.UpdatedRowSource = value;
        }

        public IndexedDbCommand(IDbCommand command)
        {
            _command = command;
            Parameters = new IndexedParameterCollection(command.Parameters);
        }

        public void Cancel()
        {
            _command.Cancel();
        }

        public IDbDataParameter CreateParameter()
        {
            return _command.CreateParameter();
        }

        public void Dispose()
        {
            _command.Dispose();
        }

        public int ExecuteNonQuery()
        {
            return _command.ExecuteNonQuery();
        }

        public IDataReader ExecuteReader()
        {
            return _command.ExecuteReader();
        }

        public IDataReader ExecuteReader(CommandBehavior behavior)
        {
            return _command.ExecuteReader(behavior);
        }

        public object? ExecuteScalar()
        {
            return _command.ExecuteScalar();
        }

        public void Prepare()
        {
            _command.Prepare();
        }
    }
}
