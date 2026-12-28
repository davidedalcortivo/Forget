using Dapper;
using Forget.Core.Models;
using Forget.SqlServer.Extensions;
using Forget.SqlServer.Utilities;
using Microsoft.Data.SqlClient;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;


namespace Forget.Tests.SqlServer
{
    [Table("ParameterTypeRow", Schema = "dbo")]
    internal sealed class ParameterTypeRow
    {
        public int Id { get; set; }
        public int? Quantity { get; set; }
        public decimal? Price { get; set; }
        public decimal? PriceText { get; set; }
        public double? Ratio { get; set; }
        public bool? Flag { get; set; }
        public DateTime? Moment { get; set; }
        public DateTimeOffset? OffsetMoment { get; set; }
        public DateOnly? Day { get; set; }
        public Guid? Identifier { get; set; }
        public byte[]? Token { get; set; }
        public byte[]? Payload { get; set; }
        public string? Label { get; set; }
        public string? Body { get; set; }
    }

    /// <summary>
    /// SQL Server keeps a plan for each distinct list of declared parameters, and SqlClient declares a decimal with the
    /// digits of its value, a <c>byte[]</c> with its length and a null as text. The rows of a multi-row write therefore
    /// declared different types on every call, and every call was compiled again. The rows of a column must declare the
    /// same type, and still write the same values.
    /// </summary>
    [Collection(SqlServerCollection.Name)]
    public class ParameterTypesTests
    {
        private readonly SqlServerFixture _fixture;
        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        public ParameterTypesTests(SqlServerFixture fixture)
        {
            _fixture = fixture;
        }

        private static ParameterTypeRow NewRow(int id, int seed)
        {
            int kind = (id + seed) % 5;

            return new()
            {
                Id = id,
                Quantity = kind == 0 ? null : id,
                Price = kind == 1 ? null : Math.Round(id * 1.23456m, kind),
                PriceText = kind == 2 ? null : Math.Round(id * 0.98765m, kind),
                Ratio = kind == 3 ? null : id / 3d,
                Flag = kind == 4 ? null : id % 2 == 0,
                Moment = kind == 0 ? null : new DateTime(2026, 12, 28).AddMinutes(id),
                OffsetMoment = kind == 1 ? null : new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.FromHours(2)).AddMinutes(id),
                Day = kind == 2 ? null : new DateOnly(2026, 1, 1).AddDays(id % 300),
                Identifier = kind == 3 ? null : Guid.NewGuid(),
                Token = kind == 4 ? null : [.. Enumerable.Range(0, id % 32 + 1).Select(x => (byte)x)],
                Payload = kind == 0 ? null : new byte[kind == 1 ? 9_000 : id % 50 + 1],
                Label = kind == 1 ? null : new string('l', id % 40 + 1),
                Body = kind == 2 ? null : new string('b', kind == 3 ? 5_000 : id % 100 + 1)
            };
        }

        private static string[] Declarations(DbCommandInfo command)
        {
            using SqlConnection connection = new("Server=db1;Database=Sales;User Id=u;Password=p");
            using SqlCommand sqlCommand = connection.CreateCommand();
            sqlCommand.CommandText = command.Sql;
            command.Parameters!.AddParameters(sqlCommand);

            return [.. sqlCommand.Parameters.Cast<SqlParameter>().Select(x => $"{x.ParameterName} {x.SqlDbType} {x.Size} {x.Precision} {x.Scale}")];
        }

        private void CreateTable()
        {
            _fixture.Connection.Execute("""
                DROP TABLE IF EXISTS dbo.ParameterTypeRow;
                CREATE TABLE dbo.ParameterTypeRow (
                    Id INT PRIMARY KEY,
                    Quantity INT NULL,
                    Price DECIMAL(18,4) NULL,
                    PriceText NVARCHAR(50) NULL,
                    Ratio FLOAT NULL,
                    Flag BIT NULL,
                    Moment DATETIME2 NULL,
                    OffsetMoment DATETIMEOFFSET NULL,
                    Day DATE NULL,
                    Identifier UNIQUEIDENTIFIER NULL,
                    Token VARBINARY(32) NULL,
                    Payload VARBINARY(MAX) NULL,
                    Label NVARCHAR(50) NULL,
                    Body NVARCHAR(MAX) NULL
                );
                """);
        }

        private async Task AssertSavedAsync(ParameterTypeRow[] rows)
        {
            Dictionary<int, ParameterTypeRow> saved = (await _fixture.Connection.GetAllAsync<ParameterTypeRow>(cancellationToken: Ct)).ToDictionary(x => x.Id);

            Assert.Equal(rows.Length, saved.Count);
            Assert.All(rows, x => Assert.Equivalent(x, saved[x.Id], true));
        }

        [Fact]
        public void DifferentValues_DeclareTheSameTypes()
        {
            using SqlConnection connection = new("Server=db1;Database=Sales;User Id=u;Password=p");
            ParameterTypeRow[] first = [.. Enumerable.Range(0, 60).Select(x => NewRow(x, 0))];
            ParameterTypeRow[] second = [.. Enumerable.Range(0, 60).Select(x => NewRow(x * 7, 3))];

            Assert.Equal(Declarations(connection.UpdateRangeCommands(first).Single()), Declarations(connection.UpdateRangeCommands(second).Single()));
            Assert.Equal(Declarations(connection.InsertRangeCommands(first).Single()), Declarations(connection.InsertRangeCommands(second).Single()));
            Assert.Equal(Declarations(connection.UpsertRangeCommands(first).Single()), Declarations(connection.UpsertRangeCommands(second).Single()));
        }

        [Theory]
        [InlineData(SqlDbType.BigInt, "BIGINT")]
        [InlineData(SqlDbType.Bit, "BIT")]
        [InlineData(SqlDbType.Date, "DATE")]
        [InlineData(SqlDbType.DateTime, "DATETIME")]
        [InlineData(SqlDbType.DateTime2, "DATETIME2")]
        [InlineData(SqlDbType.DateTimeOffset, "DATETIMEOFFSET")]
        [InlineData(SqlDbType.Decimal, "DECIMAL(18,4)")]
        [InlineData(SqlDbType.Float, "FLOAT")]
        [InlineData(SqlDbType.Int, "INT")]
        [InlineData(SqlDbType.NVarChar, "NVARCHAR(50)")]
        [InlineData(SqlDbType.Real, "REAL")]
        [InlineData(SqlDbType.SmallInt, "SMALLINT")]
        [InlineData(SqlDbType.Time, "TIME")]
        [InlineData(SqlDbType.TinyInt, "TINYINT")]
        [InlineData(SqlDbType.UniqueIdentifier, "UNIQUEIDENTIFIER")]
        [InlineData(SqlDbType.VarBinary, "VARBINARY(20)")]
        [InlineData(SqlDbType.VarChar, "VARCHAR(50)")]
        public async Task ANullNextToAValue_TakesItsTypeAndIsSavedAsNull(SqlDbType type, string column)
        {
            (object value, DbType? dbType) = type switch
            {
                SqlDbType.BigInt => (5L, null),
                SqlDbType.Bit => (true, null),
                SqlDbType.Date => (new DateOnly(2026, 12, 28), null),
                SqlDbType.DateTime => (new DateTime(2026, 12, 28, 10, 20, 30), null),
                SqlDbType.DateTime2 => (new DateTime(2026, 12, 28, 10, 20, 30), DbType.DateTime2),
                SqlDbType.DateTimeOffset => (new DateTimeOffset(2026, 12, 28, 10, 20, 30, TimeSpan.FromHours(2)), null),
                SqlDbType.Decimal => (1.25m, null),
                SqlDbType.Float => (2.5d, null),
                SqlDbType.Int => (7, null),
                SqlDbType.NVarChar => ("text", null),
                SqlDbType.Real => (1.5f, null),
                SqlDbType.SmallInt => ((short)3, null),
                SqlDbType.Time => (new TimeOnly(10, 20, 30), null),
                SqlDbType.TinyInt => ((byte)4, null),
                SqlDbType.UniqueIdentifier => (Guid.NewGuid(), null),
                SqlDbType.VarBinary => (new byte[] { 1, 2, 3 }, null),
                _ => ((object)"text", (DbType?)DbType.AnsiString)
            };

            IndexedDynamicParameters parameters = new(SqlCommandHelper.AlignParameters);
            parameters.Add("Value_0", null);
            parameters.Add("Value_1", value, dbType);
            parameters.Add("Value_2", null);

            await using SqlCommand command = _fixture.Connection.CreateCommand();
            command.CommandText = $"""
                DECLARE @Rows TABLE (Id INT, Value {column} NULL);
                INSERT INTO @Rows VALUES (0, @Value_0), (1, @Value_1), (2, @Value_2);
                SELECT STRING_AGG(CONCAT(Id, CASE WHEN Value IS NULL THEN ' null' WHEN Value = @Value_1 THEN ' equal' ELSE ' different' END), ', ') WITHIN GROUP (ORDER BY Id) FROM @Rows;
                """;
            parameters.AddParameters(command);

            Assert.All(command.Parameters.Cast<SqlParameter>(), x => Assert.Equal(type, x.SqlDbType));
            Assert.Equal("0 null, 1 equal, 2 null", await command.ExecuteScalarAsync(Ct));
        }

        [Theory]
        [InlineData(SqlDbType.Xml, "<a/>", SqlDbType.Xml, "<b/>")]
        [InlineData(SqlDbType.Char, "text", SqlDbType.Char, "other")]
        [InlineData(SqlDbType.Int, 1, SqlDbType.Float, 2.5d)]
        public void ATypeThatIsNotListed_OrDifferentTypes_LeaveTheNullAsItIs(SqlDbType firstType, object first, SqlDbType secondType, object second)
        {
            using SqlCommand command = new();
            command.Parameters.Add(new SqlParameter { ParameterName = "Value_0", SqlDbType = firstType, Value = first });
            command.Parameters.Add(new SqlParameter { ParameterName = "Value_1", SqlDbType = secondType, Value = second });
            command.Parameters.Add(new SqlParameter { ParameterName = "Value_2", Value = DBNull.Value });

            SqlCommandHelper.AlignParameters(command);

            Assert.Equal([firstType, secondType, SqlDbType.NVarChar], command.Parameters.Cast<SqlParameter>().Select(x => x.SqlDbType));
        }

        [Fact]
        public async Task EveryValue_IsWrittenAsItIs()
        {
            CreateTable();
            ParameterTypeRow[] rows = [.. Enumerable.Range(1, 400).Select(x => NewRow(x, 0))];

            Assert.Equal(400, await _fixture.Connection.InsertRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);

            rows = [.. Enumerable.Range(1, 400).Select(x => NewRow(x, 1))];
            Assert.Equal(400, await _fixture.Connection.UpdateRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);

            rows = [.. Enumerable.Range(1, 500).Select(x => NewRow(x, 2))];
            Assert.Equal(500, await _fixture.Connection.UpsertRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);
        }

        [Fact]
        public void ADecimalSavedAsText_HasTheDigitsSqlServerGivesItAnyway()
        {
            CreateTable();
            decimal[] prices = [12.5m, 10.555m, 7m];
            const string Sql = "SELECT PriceText FROM dbo.ParameterTypeRow ORDER BY Id";

            _fixture.Connection.Execute("INSERT INTO dbo.ParameterTypeRow (Id, PriceText) VALUES (1, @A), (2, @B), (3, @C)", new { A = prices[0], B = prices[1], C = prices[2] });
            string[] expected = [.. _fixture.Connection.Query<string>(Sql)];
            _fixture.Connection.Execute("DELETE FROM dbo.ParameterTypeRow");
            _fixture.Connection.InsertRange(prices.Select((x, i) => new ParameterTypeRow { Id = i, PriceText = x }));

            Assert.Equal(["12.500", "10.555", "7.000"], expected);
            Assert.Equal(expected, _fixture.Connection.Query<string>(Sql));
        }

        [Fact]
        public void DecimalsWithTooManyDigitsForOneType_AreLeftAsTheyAre()
        {
            using SqlCommand command = new();
            command.Parameters.Add(new SqlParameter { ParameterName = "Price_0", DbType = DbType.Decimal, Value = decimal.MaxValue });
            command.Parameters.Add(new SqlParameter { ParameterName = "Price_1", DbType = DbType.Decimal, Value = 0.0000000001m });

            SqlCommandHelper.AlignParameters(command);

            Assert.Equal([(29, 0), (10, 10)], command.Parameters.Cast<SqlParameter>().Select(x => ((int)x.Precision, (int)x.Scale)));
        }

        [Fact]
        public void WithColumnEncryption_TheTypesAreTheOnesSqlServerWouldGiveTheColumn()
        {
            using SqlConnection connection = new("Server=db1;Database=Sales;User Id=u;Password=p;Column Encryption Setting=Enabled");
            using SqlCommand command = connection.CreateCommand();
            command.Parameters.Add(new SqlParameter { ParameterName = "Price_0", Value = 12.5m });
            command.Parameters.Add(new SqlParameter { ParameterName = "Token_0", Value = new byte[7] });
            command.Parameters.Add(new SqlParameter { ParameterName = "Price_1", Value = 1.2345m });
            command.Parameters.Add(new SqlParameter { ParameterName = "Token_1", Value = new byte[32] });
            command.Parameters.Add(new SqlParameter { ParameterName = "Price_2", Value = DBNull.Value });
            command.Parameters.Add(new SqlParameter { ParameterName = "Token_2", Value = DBNull.Value });

            SqlCommandHelper.AlignParameters(command);

            Assert.All(["Price_0", "Price_1", "Price_2"], x => Assert.Equal((SqlDbType.Decimal, 6, 4), (command.Parameters[x].SqlDbType, command.Parameters[x].Precision, command.Parameters[x].Scale)));
            Assert.All(["Token_0", "Token_1", "Token_2"], x => Assert.Equal((SqlDbType.VarBinary, 32), (command.Parameters[x].SqlDbType, command.Parameters[x].Size)));
        }

        [Fact]
        public void ATypeChosenByAHandler_IsGivenToTheNullsAndNotChanged()
        {
            using SqlCommand command = new();
            command.Parameters.Add(new SqlParameter { ParameterName = "Price_0", SqlDbType = SqlDbType.Decimal, Precision = 18, Scale = 4, Value = 1.5m });
            command.Parameters.Add(new SqlParameter { ParameterName = "Code_0", SqlDbType = SqlDbType.VarChar, Size = 50, Value = "abc" });
            command.Parameters.Add(new SqlParameter { ParameterName = "Price_1", Value = DBNull.Value });
            command.Parameters.Add(new SqlParameter { ParameterName = "Code_1", Value = DBNull.Value });

            SqlCommandHelper.AlignParameters(command);

            Assert.All(["Price_0", "Price_1"], x => Assert.Equal((SqlDbType.Decimal, 18, 4), (command.Parameters[x].SqlDbType, command.Parameters[x].Precision, command.Parameters[x].Scale)));
            Assert.All(["Code_0", "Code_1"], x => Assert.Equal((SqlDbType.VarChar, 50), (command.Parameters[x].SqlDbType, command.Parameters[x].Size)));
        }
    }
}
