using Forget.Core.Abstractions.Strategies;
using System.Text;


namespace Forget.Sqlite.Strategies
{
    internal sealed partial class SqlDialectStrategy : BaseSqlDialectStrategy
    {
        public static SqlDialectStrategy Instance { get; } = new();

        public override string? NullSafeOperator { get; } = "IS";

        public int MaxParameterCount { get; }

        private SqlDialectStrategy()
        {
            MaxParameterCount = 32766;
        }

        public override string Pagination(string skipParameter, string takeParameter)
        {
            StringBuilder sqlBuffer = new();

            sqlBuffer.AppendLine();
            sqlBuffer.AppendLine("LIMIT");
            sqlBuffer.Append("    ");
            sqlBuffer.AppendLine(takeParameter);
            sqlBuffer.AppendLine("OFFSET");
            sqlBuffer.Append("    ");
            sqlBuffer.Append(skipParameter);

            return sqlBuffer.ToString();
        }

        public override string CastAsString(string sql)
        {
            return $"CAST({sql} AS TEXT)";
        }
    }
}
