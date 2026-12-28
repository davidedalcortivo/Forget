using Dapper;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// A <see cref="bool"/> stored as <c>NUMBER(1)</c>, wrapped so that the handler stays scoped to the tests that use it:
    /// registered for <see cref="bool"/> itself, it would change the other providers too, in the same test process.
    /// </summary>
    internal readonly record struct OracleFlag(bool Value);

    /// <summary>
    /// The handler that the README gives for a <see cref="bool"/> on Oracle before 23ai.
    /// </summary>
    internal sealed class OracleFlagHandler : SqlMapper.TypeHandler<OracleFlag>
    {
        public override void SetValue(IDbDataParameter parameter, OracleFlag value)
        {
            parameter.DbType = DbType.Int16;
            parameter.Value = value.Value ? 1 : 0;
        }

        public override OracleFlag Parse(object value)
        {
            return new OracleFlag(Convert.ToInt32(value) != 0);
        }
    }

    [Table("FlagRow", Schema = "dbo")]
    internal sealed class FlagRow
    {
        public int Id { get; set; }
        public OracleFlag IsActive { get; set; }
        public OracleFlag? IsVisible { get; set; }
    }
}
