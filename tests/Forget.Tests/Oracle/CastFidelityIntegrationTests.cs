using Dapper;
using Forget.Core.Models;
using Oracle.ManagedDataAccess.Client;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// Checks the conversion of every Oracle column type at once, without an entity per type: creates a table with one
    /// column of each type, reads the types with the same query Forget runs, builds a table out of the conversion to
    /// each of them (<c>CREATE TABLE AS SELECT</c>) and compares the column Oracle derives from it with the original
    /// one. A conversion that changes the type, the precision, the scale or the length of what it wraps would round,
    /// pad or truncate the value on its way into the column.
    /// </summary>
    [Collection(OracleCollection.Name)]
    public class CastFidelityIntegrationTests
    {
        private enum Fit
        {
            Exact,
            MayBeWider,
            NotConverted
        }

        private readonly record struct Shape(string Type, int Length, int? Precision, int? Scale, int CharLength);

        private static readonly (string Definition, Fit Fit)[] ColumnTypes =
        [
            ("NUMBER", Fit.Exact),
            ("NUMBER(10)", Fit.Exact),
            ("NUMBER(10,2)", Fit.Exact),
            ("NUMBER(*,2)", Fit.Exact),
            ("NUMBER(38)", Fit.Exact),
            ("NUMBER(5,-2)", Fit.Exact),
            ("INTEGER", Fit.Exact),
            ("FLOAT", Fit.Exact),
            ("FLOAT(53)", Fit.Exact),
            ("BINARY_FLOAT", Fit.Exact),
            ("BINARY_DOUBLE", Fit.Exact),
            ("CHAR(5)", Fit.Exact),
            ("CHAR(5 CHAR)", Fit.Exact),
            ("NCHAR(5)", Fit.Exact),
            ("VARCHAR2(50)", Fit.Exact),
            ("VARCHAR2(50 CHAR)", Fit.MayBeWider),
            ("NVARCHAR2(20)", Fit.MayBeWider),
            ("RAW(16)", Fit.NotConverted),
            ("CLOB", Fit.Exact),
            ("NCLOB", Fit.Exact),
            ("BLOB", Fit.Exact),
            ("DATE", Fit.Exact),
            ("TIMESTAMP(3)", Fit.Exact),
            ("TIMESTAMP(6)", Fit.Exact),
            ("TIMESTAMP(6) WITH TIME ZONE", Fit.Exact),
            ("TIMESTAMP(6) WITH LOCAL TIME ZONE", Fit.Exact),
            ("INTERVAL YEAR(2) TO MONTH", Fit.Exact),
            ("INTERVAL DAY(2) TO SECOND(6)", Fit.Exact),
            ("ROWID", Fit.NotConverted),
            ("UROWID(100)", Fit.NotConverted)
        ];

        private readonly OracleFixture _fixture;

        public CastFidelityIntegrationTests(OracleFixture fixture)
        {
            _fixture = fixture;
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private async Task ExecuteAsync(string sql)
        {
            await using OracleCommand command = _fixture.Connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(Ct);
        }

        private async Task<Shape> GetShapeAsync(string table, string column)
        {
            await using OracleCommand command = _fixture.Connection.CreateCommand();
            command.BindByName = true;
            command.CommandText = """
                SELECT DATA_TYPE, DATA_LENGTH, DATA_PRECISION, DATA_SCALE, CHAR_LENGTH
                FROM ALL_TAB_COLUMNS
                WHERE OWNER = 'dbo' AND TABLE_NAME = :TableName AND COLUMN_NAME = :ColumnName
                """;
            command.Parameters.Add("TableName", table);
            command.Parameters.Add("ColumnName", column);

            await using OracleDataReader reader = (OracleDataReader)await command.ExecuteReaderAsync(Ct);
            Assert.True(await reader.ReadAsync(Ct), $"Column {table}.{column} not found.");

            string type = reader.GetString(0);
            int? precision = reader.IsDBNull(2) ? null : reader.GetInt32(2);
            int? scale = reader.IsDBNull(3) ? null : reader.GetInt32(3);

            // NUMBER(*,s) is stored as a NUMBER with no precision and a scale, and is the same type as NUMBER(38,s).
            if (type == "NUMBER" && precision is null && scale is not null)
                precision = 38;

            return new Shape(type, reader.GetInt32(1), precision, scale, reader.GetInt32(4));
        }

        private async Task<List<DbColumnInfo>> ReadColumnsAsync(string table)
        {
            // The same call GetColumnsImplAsync makes, with the owner and table bound by name.
            string sql = Forget.Oracle.Strategies.SqlBuilderStrategy.Instance.GetColumnsSqlBuilder<Widget>().Render(":SchemaName", ":TableName");
            return [.. await _fixture.Connection.QueryAsync<DbColumnInfo>(new CommandDefinition(sql, new { SchemaName = "dbo", TableName = table }, cancellationToken: Ct))];
        }

        [Fact]
        public async Task EveryConversion_GivesAColumnShapedLikeTheOneItsTypeWasReadFrom()
        {
            string columns = string.Join(", ", ColumnTypes.Select((t, i) => $"\"c{i:D2}\" {t.Definition}"));
            await ExecuteAsync($"CREATE TABLE \"CastFidelity\" ({columns})");

            List<DbColumnInfo> read = await ReadColumnsAsync("CastFidelity");
            List<string> problems = [];

            for (int i = 0; i < ColumnTypes.Length; i++)
            {
                (string definition, Fit fit) = ColumnTypes[i];
                string name = $"c{i:D2}";
                string column = $"\"{name}\"";
                string dataType = read.Single(c => c.Name == name).DataType!;

                if (Forget.Oracle.Strategies.SqlDialectStrategy.RenderCast(column, dataType) == column != (fit == Fit.NotConverted))
                {
                    problems.Add($"{definition}: read as {dataType}, {(fit == Fit.NotConverted ? "must not" : "has to")} be converted.");
                    continue;
                }

                try
                {
                    await ExecuteAsync("DROP TABLE \"CastFidelityCast\" PURGE");
                }
                catch (OracleException)
                {
                    // Nothing to drop the first time around.
                }

                // TO_CHAR has the length of what it converts, so a text column has to be converted itself, not a null.
                string value = definition.Contains("VARCHAR2") || fit == Fit.NotConverted ? column : "NULL";
                string expression = Forget.Oracle.Strategies.SqlDialectStrategy.RenderCast(value, dataType);
                await ExecuteAsync($"CREATE TABLE \"CastFidelityCast\" AS SELECT {expression} AS \"X\" FROM \"CastFidelity\"");

                Shape original = await GetShapeAsync("CastFidelity", name);
                Shape cast = await GetShapeAsync("CastFidelityCast", "X");

                bool fits = fit == Fit.MayBeWider
                    ? original.Type == cast.Type && cast.Length >= original.Length
                    : original == cast;

                if (!fits)
                    problems.Add($"{definition}: {expression} gives {cast}, expected {(fit == Fit.MayBeWider ? "at least " : "")}{original}.");
            }

            Assert.True(problems.Count == 0, Environment.NewLine + string.Join(Environment.NewLine, problems));
        }
    }
}
