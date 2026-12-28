using Forget.Core.Utilities;
using Microsoft.Data.SqlClient;
using System.Data;


namespace Forget.SqlServer.Utilities
{
    internal static class SqlCommandHelper
    {
        private const int _maxNamedParameterCount = 100;
        private const int _maxDecimalDigits = 28;

        private static readonly HashSet<SqlDbType> _alignableTypes =
        [
            SqlDbType.BigInt,
            SqlDbType.Bit,
            SqlDbType.Date,
            SqlDbType.DateTime,
            SqlDbType.DateTime2,
            SqlDbType.DateTimeOffset,
            SqlDbType.Decimal,
            SqlDbType.Float,
            SqlDbType.Int,
            SqlDbType.NVarChar,
            SqlDbType.Real,
            SqlDbType.SmallInt,
            SqlDbType.Time,
            SqlDbType.TinyInt,
            SqlDbType.UniqueIdentifier,
            SqlDbType.VarBinary,
            SqlDbType.VarChar
        ];

        public static void AlignParameters(IDbCommand command)
        {
            if (command is not SqlCommand sqlCommand)
                return;

            bool exactTypes = HasColumnEncryption(sqlCommand.Connection);

            foreach (IGrouping<string, SqlParameter> column in ParameterHelper.GroupByColumn<SqlParameter>(sqlCommand.Parameters))
            {
                SqlParameter[] values = [.. column.Where(x => !ParameterHelper.IsNull(x))];

                if (values.Length == 0)
                    continue;

                SqlDbType type = values[0].SqlDbType;

                if (!_alignableTypes.Contains(type) || values.Any(x => x.SqlDbType != type))
                    continue;

                foreach (SqlParameter parameter in column)
                    parameter.SqlDbType = type;

                if (type == SqlDbType.Decimal)
                    AlignPrecision([.. column], values, exactTypes);
                else if (type is SqlDbType.NVarChar or SqlDbType.VarBinary or SqlDbType.VarChar)
                    AlignSize([.. column], values, type == SqlDbType.NVarChar ? 4000 : 8000, exactTypes);
            }
        }

        public static void OmitParameterNames(IDbCommand command)
        {
            if (command is SqlCommand sqlCommand && sqlCommand.Parameters.Count > _maxNamedParameterCount && sqlCommand.Parameters.Cast<SqlParameter>().All(x => x.Direction == ParameterDirection.Input))
                sqlCommand.EnableOptimizedParameterBinding = true;
        }

        private static bool HasColumnEncryption(SqlConnection? connection)
        {
            SqlConnectionStringBuilder builder = new(connection?.ConnectionString);
            return builder.ColumnEncryptionSetting == SqlConnectionColumnEncryptionSetting.Enabled;
        }

        private static void AlignPrecision(SqlParameter[] column, SqlParameter[] values, bool exactTypes)
        {
            byte precision = values[0].Precision;
            byte scale = values[0].Scale;

            if (values.Any(x => x.Precision != precision || x.Scale != scale))
            {
                scale = values.Max(x => x.Scale);
                int digits = values.Max(x => x.Precision - x.Scale) + scale;

                if (digits > _maxDecimalDigits)
                    return;

                if (exactTypes)
                    precision = (byte)digits;
                else
                    precision = _maxDecimalDigits;
            }

            foreach (SqlParameter parameter in column)
            {
                parameter.Precision = precision;
                parameter.Scale = scale;
            }
        }

        private static void AlignSize(SqlParameter[] column, SqlParameter[] values, int maxSize, bool exactTypes)
        {
            int size = values[0].Size;

            if (values.Any(x => x.Size != size))
            {
                if (values.Any(x => x.Size < 0 || x.Size > maxSize))
                    size = -1;
                else if (exactTypes)
                    size = values.Max(x => x.Size);
                else
                    size = maxSize;
            }

            foreach (SqlParameter parameter in column)
                parameter.Size = size;
        }
    }
}
