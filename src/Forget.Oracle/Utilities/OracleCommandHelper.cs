using Forget.Core.Utilities;
using Oracle.ManagedDataAccess.Client;
using System.Data;


namespace Forget.Oracle.Utilities
{
    internal static class OracleCommandHelper
    {
        private static readonly HashSet<OracleDbType> _alignableTypes =
        [
            OracleDbType.BinaryDouble,
            OracleDbType.BinaryFloat,
            OracleDbType.Byte,
            OracleDbType.Date,
            OracleDbType.Decimal,
            OracleDbType.Double,
            OracleDbType.Int16,
            OracleDbType.Int32,
            OracleDbType.Int64,
            OracleDbType.IntervalDS,
            OracleDbType.Raw,
            OracleDbType.Single,
            OracleDbType.TimeStamp,
            OracleDbType.TimeStampTZ
        ];

        public static void AlignParameters(IDbCommand command)
        {
            if (command is not OracleCommand oracleCommand)
                return;

            foreach (IGrouping<string, OracleParameter> column in ParameterHelper.GroupByColumn<OracleParameter>(oracleCommand.Parameters))
            {
                OracleParameter[] nulls = [.. column.Where(x => ParameterHelper.IsNull(x))];
                OracleParameter[] values = [.. column.Where(x => !ParameterHelper.IsNull(x))];

                if (nulls.Length == 0 || values.Length == 0)
                    continue;

                OracleDbType type = values[0].OracleDbType;

                if (!_alignableTypes.Contains(type) || values.Any(x => x.OracleDbType != type))
                    continue;

                foreach (OracleParameter parameter in nulls)
                    parameter.OracleDbType = type;
            }
        }

        public static void FetchLobsWithRows(IDbCommand command)
        {
            if (command is OracleCommand oracleCommand)
                oracleCommand.InitialLOBFetchSize = -1;
        }
    }
}
