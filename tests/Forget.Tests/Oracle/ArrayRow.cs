using Dapper;
using Oracle.ManagedDataAccess.Client;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;


namespace Forget.Tests.Oracle
{
    /// <summary>A text of its own type, whose handler asks for a <c>CLOB</c> only when the text is long.</summary>
    internal sealed record OracleText(string Value);

    internal sealed class OracleTextHandler : SqlMapper.TypeHandler<OracleText>
    {
        public override void SetValue(IDbDataParameter parameter, OracleText? value)
        {
            if (parameter is OracleParameter oracleParameter)
                oracleParameter.OracleDbType = value?.Value.Length > 100 ? OracleDbType.Clob : OracleDbType.Varchar2;

            parameter.Value = (object?)value?.Value ?? DBNull.Value;
        }

        public override OracleText Parse(object value) => new((string)value);
    }

    /// <summary>A number whose handler sends whole values and the others with two types that have nothing in common.</summary>
    internal sealed record OracleNumberOrText(string Value);

    internal sealed class OracleNumberOrTextHandler : SqlMapper.TypeHandler<OracleNumberOrText>
    {
        public override void SetValue(IDbDataParameter parameter, OracleNumberOrText? value)
        {
            bool isNumber = int.TryParse(value?.Value, out int number);
            parameter.DbType = isNumber ? DbType.Int32 : DbType.String;
            parameter.Value = isNumber ? number : value?.Value;
        }

        public override OracleNumberOrText Parse(object value) => new((string)value);
    }

    [Table("ArrayRow", Schema = "dbo")]
    internal sealed class ArrayRow
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }

        /// <summary><c>VARCHAR2(5) UNIQUE</c>.</summary>
        public string? Code { get; set; }

        /// <summary><c>CHAR(5)</c>.</summary>
        public string? Fixed { get; set; }

        /// <summary><c>CLOB</c>.</summary>
        public string? Body { get; set; }

        /// <summary><c>BLOB</c>.</summary>
        public byte[]? Data { get; set; }

        /// <summary><c>NUMBER(10,2)</c>.</summary>
        public object? Any { get; set; }

        /// <summary><c>CLOB</c>.</summary>
        public OracleText? Text { get; set; }
    }

    [Table("ArrayRow", Schema = "dbo")]
    internal sealed class MixedArrayRow
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }

        public OracleNumberOrText? Code { get; set; }
    }

    [Table("TextKeyRow", Schema = "dbo")]
    internal sealed class TextKeyRow
    {
        [Key]
        public string Code { get; set; } = string.Empty;

        public int Value { get; set; }
    }

    [Table("FixedKeyRow", Schema = "dbo")]
    internal sealed class FixedKeyRow
    {
        [Key]
        public string Code { get; set; } = string.Empty;

        public int Value { get; set; }
    }
}
