namespace Forget.Tests.Oracle
{
    /// <summary>
    /// Locks the conversion that <c>UpdateRange</c> and <c>UpsertRange</c> write around a parameter for each type of the
    /// data dictionary. <see cref="CastFidelityIntegrationTests"/> checks the same conversions on a server, for the types
    /// that its version has.
    /// </summary>
    public class SqlDialectStrategyTests
    {
        [Theory]
        [InlineData("BLOB", "TO_BLOB(:Value)")]
        [InlineData("BOOLEAN", "CAST(:Value AS BOOLEAN)")]
        [InlineData("CHAR(5 BYTE)", "CAST(:Value AS CHAR(5 BYTE))")]
        [InlineData("CLOB", "TO_CLOB(:Value)")]
        [InlineData("DATE", "CAST(:Value AS DATE)")]
        [InlineData("FLOAT(126)", "CAST(:Value AS FLOAT(126))")]
        [InlineData("INTERVAL DAY(2) TO SECOND(6)", "CAST(:Value AS INTERVAL DAY(2) TO SECOND(6))")]
        [InlineData("JSON", "CAST(:Value AS JSON)")]
        [InlineData("NCHAR(5)", "CAST(:Value AS NCHAR(5))")]
        [InlineData("NUMBER", "CAST(:Value AS NUMBER)")]
        [InlineData("NUMBER(18,4)", "CAST(:Value AS NUMBER(18,4))")]
        [InlineData("NVARCHAR2", "TO_NCHAR(:Value)")]
        [InlineData("TIMESTAMP(6) WITH TIME ZONE", "CAST(:Value AS TIMESTAMP(6) WITH TIME ZONE)")]
        [InlineData("VARCHAR2", "TO_CHAR(:Value)")]
        [InlineData("VECTOR", "TO_VECTOR(:Value)")]
        public void RenderCast_ConvertsToTheTypeOfTheColumn(string dataType, string expected)
        {
            Assert.Equal(expected, Forget.Oracle.Strategies.SqlDialectStrategy.RenderCast(":Value", dataType));
        }

        [Theory]
        [InlineData("LONG")]
        [InlineData("RAW")]
        [InlineData("ROWID")]
        [InlineData("SOME_TYPE")]
        [InlineData("XMLTYPE")]
        public void RenderCast_LeavesTheValueAsItIsForTheOtherTypes(string dataType)
        {
            Assert.Equal(":Value", Forget.Oracle.Strategies.SqlDialectStrategy.RenderCast(":Value", dataType));
        }
    }
}
