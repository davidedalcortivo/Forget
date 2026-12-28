using Dapper;
using Forget.Core.Models;
using Forget.Oracle.Extensions;
using Forget.Oracle.Utilities;
using Oracle.ManagedDataAccess.Client;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// Oracle keeps a cursor for each distinct combination of bind types, and ODP.NET binds a null as text. A multi-row write
    /// with some nulls was therefore parsed again on almost every call, which took half a second for 500 rows. The nulls of a
    /// column must have the type of its values. Separately, ODP.NET reads each <c>CLOB</c> and <c>BLOB</c> with a round trip
    /// of its own, unless the command asks for them together with the row.
    /// </summary>
    [Collection(OracleCollection.Name)]
    public class ParameterTypesTests
    {
        private readonly OracleFixture _fixture;
        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        public ParameterTypesTests(OracleFixture fixture)
        {
            _fixture = fixture;
        }

        private static CastRow NewRow(int id, int seed)
        {
            int kind = (id + seed) % 5;

            return new()
            {
                Id = id,
                Plain = kind == 0 ? null : id * 1.2345m,
                Scaled = kind == 1 ? null : id + 0.25m,
                Exact = kind == 2 ? null : id + 0.0625m,
                Ratio = kind == 3 ? null : id / 4d,
                Approx = kind == 4 ? null : id / 8d,
                Body = kind == 0 ? null : $"body {id}",
                Payload = kind == 1 ? null : [(byte)id, 1, 2],
                Moment = kind == 2 ? null : new DateTime(2026, 12, 28).AddMinutes(id),
                Day = kind == 3 ? null : new DateTime(2026, 1, 1).AddDays(id),
                Label = kind == 4 ? null : $"label {id}",
                Token = kind == 0 ? null : [.. Enumerable.Repeat((byte)id, 16)]
            };
        }

        private string[] Types(DbCommandInfo command)
        {
            using OracleCommand oracleCommand = _fixture.Connection.CreateCommand();
            oracleCommand.CommandText = command.Sql;
            command.Parameters!.AddParameters(oracleCommand);

            return [.. oracleCommand.Parameters.Cast<OracleParameter>().Select(x => $"{x.ParameterName} {x.OracleDbType}")];
        }

        private async Task AssertSavedAsync(CastRow[] rows)
        {
            Dictionary<int, CastRow> saved = (await _fixture.Connection.GetByIdRangeAsync<CastRow, int>(rows.Select(x => x.Id), cancellationToken: Ct)).ToDictionary(x => x.Id);

            Assert.Equal(rows.Length, saved.Count);
            Assert.All(rows, x => Assert.Equivalent(x, saved[x.Id], true));
        }

        [Fact]
        public async Task ANull_HasTheTypeOfTheOtherValuesOfItsColumn()
        {
            await _fixture.Connection.LoadDbCacheAsync<CastRow>(cancellationToken: Ct);
            CastRow[] first = [.. Enumerable.Range(1, 20).Select(x => NewRow(x, 0))];
            CastRow[] second = [.. Enumerable.Range(1, 20).Select(x => NewRow(x, 3))];

            Assert.Equal(Types(_fixture.Connection.UpdateRangeCommands(first).Single()), Types(_fixture.Connection.UpdateRangeCommands(second).Single()));
            Assert.Equal(Types(_fixture.Connection.InsertRangeCommands(first).Single()), Types(_fixture.Connection.InsertRangeCommands(second).Single()));
            Assert.Equal(Types(_fixture.Connection.UpsertRangeCommands(first).Single()), Types(_fixture.Connection.UpsertRangeCommands(second).Single()));
        }

        [Theory]
        [InlineData(OracleDbType.BinaryDouble, "BINARY_DOUBLE")]
        [InlineData(OracleDbType.BinaryFloat, "BINARY_FLOAT")]
        [InlineData(OracleDbType.Byte, "NUMBER(3)")]
        [InlineData(OracleDbType.Date, "DATE")]
        [InlineData(OracleDbType.Decimal, "NUMBER(18,4)")]
        [InlineData(OracleDbType.Double, "BINARY_DOUBLE")]
        [InlineData(OracleDbType.Int16, "NUMBER(5)")]
        [InlineData(OracleDbType.Int32, "NUMBER(10)")]
        [InlineData(OracleDbType.Int64, "NUMBER(19)")]
        [InlineData(OracleDbType.IntervalDS, "INTERVAL DAY(2) TO SECOND(6)")]
        [InlineData(OracleDbType.Raw, "RAW(20)")]
        [InlineData(OracleDbType.Single, "BINARY_FLOAT")]
        [InlineData(OracleDbType.TimeStamp, "TIMESTAMP(6)")]
        [InlineData(OracleDbType.TimeStampTZ, "TIMESTAMP(6) WITH TIME ZONE")]
        public async Task ANullNextToAValue_TakesItsTypeAndIsSavedAsNull(OracleDbType type, string column)
        {
            object value = type switch
            {
                OracleDbType.BinaryDouble or OracleDbType.Double => 2.5d,
                OracleDbType.BinaryFloat or OracleDbType.Single => 1.5f,
                OracleDbType.Byte => (byte)4,
                OracleDbType.Decimal => 1.25m,
                OracleDbType.Int16 => (short)3,
                OracleDbType.Int32 => 7,
                OracleDbType.Int64 => 5L,
                OracleDbType.IntervalDS => new TimeSpan(1, 10, 20, 30),
                OracleDbType.Raw => new byte[] { 1, 2, 3 },
                OracleDbType.TimeStampTZ => new DateTimeOffset(2026, 12, 28, 10, 20, 30, TimeSpan.FromHours(2)),
                _ => new DateTime(2026, 12, 28, 10, 20, 30)
            };

            await using OracleCommand create = _fixture.Connection.CreateCommand();
            create.CommandText = $"CREATE TABLE \"dbo\".\"AlignedRow\" (\"Id\" NUMBER(10), \"Value\" {column} NULL)";
            await create.ExecuteNonQueryAsync(Ct);

            try
            {
                foreach (string expression in new[] { ":Value_{0}", $"CAST(:Value_{{0}} AS {column})" })
                {
                    await using OracleCommand insert = _fixture.Connection.CreateCommand();
                    insert.BindByName = true;
                    insert.CommandText = "INSERT INTO \"dbo\".\"AlignedRow\" " + string.Join(" UNION ALL ", Enumerable.Range(0, 3).Select(x => $"SELECT {x}, {string.Format(expression, x)} FROM DUAL"));
                    insert.Parameters.Add(new OracleParameter { ParameterName = "Value_0", Value = DBNull.Value });
                    insert.Parameters.Add(new OracleParameter { ParameterName = "Value_1", OracleDbType = type, Value = value });
                    insert.Parameters.Add(new OracleParameter { ParameterName = "Value_2", Value = DBNull.Value });

                    OracleCommandHelper.AlignParameters(insert);

                    Assert.All(insert.Parameters.Cast<OracleParameter>(), x => Assert.Equal(type, x.OracleDbType));
                    Assert.Equal(3, await insert.ExecuteNonQueryAsync(Ct));

                    await using OracleCommand count = _fixture.Connection.CreateCommand();
                    count.BindByName = true;
                    count.CommandText = "SELECT COUNT(CASE WHEN \"Id\" <> 1 AND \"Value\" IS NULL THEN 1 END) || ' ' || COUNT(CASE WHEN \"Id\" = 1 AND \"Value\" = :Value THEN 1 END) FROM \"dbo\".\"AlignedRow\"";
                    count.Parameters.Add(new OracleParameter { ParameterName = "Value", OracleDbType = type, Value = value });
                    Assert.Equal("2 1", await count.ExecuteScalarAsync(Ct));

                    await _fixture.Connection.ExecuteAsync("DELETE FROM \"dbo\".\"AlignedRow\"");
                }
            }
            finally
            {
                await _fixture.Connection.ExecuteAsync("DROP TABLE \"dbo\".\"AlignedRow\" PURGE");
            }
        }

        [Theory]
        [InlineData(OracleDbType.Boolean, true, OracleDbType.Boolean, false)]
        [InlineData(OracleDbType.Clob, "text", OracleDbType.Clob, "other")]
        [InlineData(OracleDbType.Int32, 1, OracleDbType.Double, 2.5d)]
        public void ATypeThatIsNotListed_OrDifferentTypes_LeaveTheNullAsItIs(OracleDbType firstType, object first, OracleDbType secondType, object second)
        {
            using OracleCommand command = new();
            command.Parameters.Add(new OracleParameter { ParameterName = "Value_0", OracleDbType = firstType, Value = first });
            command.Parameters.Add(new OracleParameter { ParameterName = "Value_1", OracleDbType = secondType, Value = second });
            command.Parameters.Add(new OracleParameter { ParameterName = "Value_2", Value = DBNull.Value });

            OracleCommandHelper.AlignParameters(command);

            Assert.Equal([firstType, secondType, OracleDbType.Varchar2], command.Parameters.Cast<OracleParameter>().Select(x => x.OracleDbType));
        }

        [Fact]
        public async Task EveryValue_IsWrittenAsItIs()
        {
            CastRow[] rows = [.. Enumerable.Range(7_000, 60).Select(x => NewRow(x, 0))];

            Assert.Equal(60, await _fixture.Connection.InsertRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);

            rows = [.. Enumerable.Range(7_000, 60).Select(x => NewRow(x, 1))];
            Assert.Equal(60, await _fixture.Connection.UpdateRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);

            rows = [.. Enumerable.Range(7_000, 80).Select(x => NewRow(x, 2))];
            Assert.Equal(80, await _fixture.Connection.UpsertRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);

            Assert.Equal(80, await _fixture.Connection.DeleteRangeAsync<CastRow, int>(rows.Select(x => x.Id), cancellationToken: Ct));
        }

        [Fact]
        public async Task LobsReadWithTheRow_AreTheOnesDapperReads()
        {
            (int Id, string? Body, byte[]? Payload)[] rows =
            [
                (7_500, null, null),
                (7_501, "a", [1]),
                (7_502, string.Concat(Enumerable.Repeat("perché 😀 ", 1_000)), new byte[5_000]),
                (7_503, new string('x', 100_000), [.. Enumerable.Range(0, 200_000).Select(x => (byte)x)])
            ];

            foreach ((int id, string? body, byte[]? payload) in rows)
            {
                using OracleCommand command = _fixture.Connection.CreateCommand();
                command.BindByName = true;
                command.CommandText = "INSERT INTO \"dbo\".\"CastRow\" (\"Id\", \"Body\", \"Payload\") VALUES (:Id, :Body, :Payload)";
                command.Parameters.Add("Id", OracleDbType.Int32).Value = id;
                command.Parameters.Add("Body", OracleDbType.Clob).Value = body;
                command.Parameters.Add("Payload", OracleDbType.Blob).Value = payload;
                await command.ExecuteNonQueryAsync(Ct);
            }

            await _fixture.Connection.ExecuteAsync("INSERT INTO \"dbo\".\"CastRow\" (\"Id\", \"Body\", \"Payload\") VALUES (7504, EMPTY_CLOB(), EMPTY_BLOB())");

            List<CastRow> expected = [.. await _fixture.Connection.QueryAsync<CastRow>("SELECT * FROM \"dbo\".\"CastRow\" WHERE \"Id\" BETWEEN 7500 AND 7504 ORDER BY \"Id\"")];
            IReadOnlyList<CastRow> actual = await _fixture.Connection.GetAllAsync<CastRow>(x => x.Id >= 7_500 && x.Id <= 7_504, [new("Id")], cancellationToken: Ct);
            IReadOnlyList<CastRow> synchronous = _fixture.Connection.GetByIdRange<CastRow, int>([7_500, 7_501, 7_502, 7_503, 7_504]);
            CastRow? single = await _fixture.Connection.GetByIdAsync<CastRow>(7_503, cancellationToken: Ct);

            Assert.Equal(rows.Select(x => x.Body), actual.Take(4).Select(x => x.Body));
            Assert.Equal(rows.Select(x => x.Payload), actual.Take(4).Select(x => x.Payload));
            Assert.Equivalent(expected, actual, true);
            Assert.Equivalent(expected, synchronous.OrderBy(x => x.Id), true);
            Assert.Equivalent(expected[3], single, true);

            Assert.Equal(5, await _fixture.Connection.DeleteAsync<CastRow>(x => x.Id >= 7_500 && x.Id <= 7_504, cancellationToken: Ct));
        }

        [Fact]
        public void TheCommand_AsksForTheLobsTogetherWithTheRow()
        {
            using OracleCommand command = new();
            OracleCommandHelper.FetchLobsWithRows(command);

            Assert.Equal(-1, command.InitialLOBFetchSize);
        }
    }
}
