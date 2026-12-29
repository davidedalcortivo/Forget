using Forget.Core.Utilities;
using Oracle.ManagedDataAccess.Client;
using System.Data;
using System.Text;


namespace Forget.Oracle.Utilities
{
    internal static class OracleCommandHelper
    {
        private const int _maxInlineBytes = 32767;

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
            OracleDbType.TimeStampTZ,
            OracleDbType.Varchar2
        ];

        private static readonly int[] _binarySizes = [32, 128, 2000];
        private static readonly int[] _textSizes = [32, 500, 1000];

        public static void AlignParameters(IDbCommand command)
        {
            if (command is not OracleCommand oracleCommand)
                return;

            foreach (IGrouping<string, OracleParameter> column in ParameterHelper.GroupByColumn<OracleParameter>(oracleCommand.Parameters))
            {
                OracleParameter[] nulls = [.. column.Where(x => ParameterHelper.IsNull(x))];
                OracleParameter[] values = [.. column.Where(x => !ParameterHelper.IsNull(x))];

                if (values.Length == 0)
                    continue;

                OracleDbType type = values[0].OracleDbType;

                if (!_alignableTypes.Contains(type) || values.Any(x => x.OracleDbType != type))
                    continue;

                foreach (OracleParameter parameter in nulls)
                    parameter.OracleDbType = type;

                if (type is OracleDbType.Raw or OracleDbType.Varchar2)
                    AlignSize([.. column], values, type == OracleDbType.Raw ? _binarySizes : _textSizes);
            }
        }

        public static void BindArrays(IDbCommand command, IDbDataParameter[][] columns, OracleDbType?[] fixedLengthTypes, bool useLobs)
        {
            if (command is not OracleCommand oracleCommand)
                throw new InvalidOperationException($"The rows are sent as arrays, which need an '{nameof(OracleCommand)}', not a '{command.GetType()}'.");

            int rowCount = columns[0].Length;
            oracleCommand.ArrayBindCount = rowCount;

            for (int i = 0; i < columns.Length; i++)
            {
                OracleParameter[] column = [.. columns[i].Cast<OracleParameter>()];
                OracleParameter[] values = [.. column.Where(x => !ParameterHelper.IsNull(x))];
                OracleParameter parameter = (OracleParameter)(values.Length > 0 ? values[0] : column[0]).Clone();

                OracleDbType type = GetArrayType(parameter, values, useLobs);

                if (i < fixedLengthTypes.Length && type is OracleDbType.NVarchar2 or OracleDbType.Varchar2)
                    type = fixedLengthTypes[i] ?? type;

                parameter.OracleDbType = type;
                parameter.Size = 0;
                parameter.Value = column.Select(x => x.Value ?? DBNull.Value).ToArray();

                if (values.Any(x => x.Size > 0 && x.Size < GetLength(x)))
                    parameter.ArrayBindSize = [.. column.Select(x => x.Size > 0 ? x.Size : GetLength(x))];

                oracleCommand.Parameters[i] = parameter;
            }

            for (int i = columns.Length; i < oracleCommand.Parameters.Count; i++)
            {
                OracleParameter parameter = oracleCommand.Parameters[i];

                if (parameter.Size > 0)
                {
                    parameter.ArrayBindSize = [.. Enumerable.Repeat(parameter.Size, rowCount)];
                    parameter.Size = 0;
                }
            }
        }

        public static void BindByPosition(IDbCommand command)
        {
            if (command is OracleCommand oracleCommand && HasOrderedPlaceholders(oracleCommand))
                oracleCommand.BindByName = false;
        }

        public static void BindLongValuesAsLobs(IDbCommand command)
        {
            if (command is not OracleCommand oracleCommand)
                return;

            foreach (OracleParameter parameter in oracleCommand.Parameters)
            {
                if (IsLong(parameter))
                    parameter.OracleDbType = GetLobType(parameter.OracleDbType);
            }
        }

        public static void FetchLobsWithRows(IDbCommand command)
        {
            if (command is OracleCommand oracleCommand)
                oracleCommand.InitialLOBFetchSize = -1;
        }

        private static void AlignSize(OracleParameter[] column, OracleParameter[] values, int[] sizes)
        {
            int maxLength = 0;

            foreach (OracleParameter parameter in values)
            {
                int length = parameter.Value switch
                {
                    byte[] bytes => bytes.Length,
                    string text => text.Length,
                    _ => int.MaxValue
                };

                if (parameter.Size > 0 && parameter.Size < length)
                    return;

                maxLength = Math.Max(maxLength, length);
            }

            int size = Array.Find(sizes, x => x >= maxLength);

            if (size == 0)
                return;

            foreach (OracleParameter parameter in column)
            {
                parameter.Direction = ParameterDirection.InputOutput;
                parameter.Size = size;
            }
        }

        private static OracleDbType GetArrayType(OracleParameter parameter, OracleParameter[] values, bool useLobs)
        {
            OracleDbType type = parameter.OracleDbType;
            OracleDbType lobType = GetLobType(type);

            foreach (OracleParameter value in values)
            {
                OracleDbType valueType = value.OracleDbType;

                if (GetLobType(valueType) != lobType)
                    throw new InvalidOperationException($"The values of the parameter '{parameter.ParameterName}' have different types ('{type}' and '{valueType}'), but the rows are sent as arrays, which need one type per column.");

                if (valueType == lobType || (useLobs && IsLong(value)))
                    type = lobType;
            }

            return type;
        }

        private static OracleDbType GetLobType(OracleDbType type)
        {
            return type switch
            {
                OracleDbType.NVarchar2 => OracleDbType.NClob,
                OracleDbType.Raw => OracleDbType.Blob,
                OracleDbType.Varchar2 => OracleDbType.Clob,
                _ => type
            };
        }

        private static bool IsLong(OracleParameter parameter)
        {
            return parameter.Value switch
            {
                byte[] bytes => bytes.Length > _maxInlineBytes,
                string text => text.Length > _maxInlineBytes / 3 && Encoding.UTF8.GetByteCount(text) > _maxInlineBytes,
                _ => false
            };
        }

        private static int GetLength(OracleParameter parameter)
        {
            return parameter.Value switch
            {
                byte[] bytes => bytes.Length,
                string text => text.Length,
                _ => 0
            };
        }

        private static bool HasOrderedPlaceholders(OracleCommand command)
        {
            string sql = command.CommandText;
            int position = sql.IndexOf(':');

            foreach (OracleParameter parameter in command.Parameters)
            {
                string name = parameter.ParameterName;
                int start = position + 1;
                int end = start + name.Length;

                if (position < 0 || string.CompareOrdinal(sql, start, name, 0, name.Length) != 0)
                    return false;

                if (end < sql.Length && (char.IsLetterOrDigit(sql[end]) || sql[end] is '_' or '$' or '#'))
                    return false;

                position = sql.IndexOf(':', end);
            }

            return position < 0;
        }
    }
}
