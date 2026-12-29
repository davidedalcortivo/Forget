using Dapper;
using Forget.Core.Models;
using Forget.PostgreSql.Extensions;
using Npgsql;


namespace Forget.Tests.PostgreSql
{
    /// <summary>
    /// <c>UpdateRange</c>, <c>InsertRange</c> and <c>UpsertRange</c> send one array per column and read the rows from an
    /// <c>unnest</c>. Dapper still prepares every value, one row at a time, so its types and type handlers count as in the
    /// single methods. An array has one type, so when a column has values of different types the command goes back to one
    /// parameter per value, and so does a table with an array column, which <c>unnest</c> would flatten.
    /// </summary>
    [Collection(PostgreSqlCollection.Name)]
    public class ArraySourceIntegrationTests
    {
        private readonly PostgreSqlFixture _fixture;

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        static ArraySourceIntegrationTests()
        {
            SqlMapper.AddTypeHandler(new PostgreSqlNumberOrTextHandler());
            SqlMapper.AddTypeHandler(new PostgreSqlShortTextHandler());
        }

        public ArraySourceIntegrationTests(PostgreSqlFixture fixture)
        {
            _fixture = fixture;
        }

        private static ArrayRow NewRow(int id) => new()
        {
            Id = id,
            Code = $"c{id}",
            Fixed = "ab   ",
            Domain = "abcde",
            Body = $"body {id}",
            Data = [1, (byte)id],
            Any = 1.5m,
            Moment = new DateTimeOffset(2026, 12, 29, 10, 20, 30, TimeSpan.Zero).AddMinutes(id),
            Handled = new($"text {id}"),
            Short = new("abc"),
            Document = $"{{\"id\": {id}}}",
            Level = id % 2 == 0 ? "low" : "high",
            Token = $"00000000-0000-0000-0000-{id:D12}"
        };

        private async Task<IReadOnlyList<ArrayRow>> GetRowsAsync(IEnumerable<ArrayRow> rows)
        {
            return [.. await _fixture.Connection.QueryAsync<ArrayRow>("""
                SELECT "Id", "Code", "Fixed", "Domain", "Body", "Data", "Any", "Moment", "Handled", "Short", "Document"::text, "Level"::text, "Token"::text
                FROM dbo."ArrayRow" WHERE "Id" = ANY(@Ids) ORDER BY "Id"
                """, new { Ids = rows.Select(x => x.Id).ToArray() })];
        }

        private async Task AssertSavedAsync(params ArrayRow[] rows)
        {
            Assert.Equivalent(rows.OrderBy(x => x.Id), await GetRowsAsync(rows), true);
        }

        private async Task<int> WriteAsync<TEntity>(string method, TEntity[] rows, int batchSize = 500) where TEntity : class
        {
            if (method == nameof(DbConnectionExtensions.InsertRangeAsync))
                return await _fixture.Connection.InsertRangeAsync(rows, batchSize: batchSize, cancellationToken: Ct);

            if (method == nameof(DbConnectionExtensions.UpsertRangeAsync))
                return await _fixture.Connection.UpsertRangeAsync(rows, batchSize: batchSize, cancellationToken: Ct);

            await _fixture.Connection.ExecuteAsync($"INSERT INTO dbo.\"{typeof(TEntity).Name}\" (\"Id\") SELECT unnest(@Ids)", new { Ids = rows.Select(x => (int)typeof(TEntity).GetProperty("Id")!.GetValue(x)!).ToArray() });
            return await _fixture.Connection.UpdateRangeAsync(rows, batchSize: batchSize, cancellationToken: Ct);
        }

        public static TheoryData<string> Methods => [nameof(DbConnectionExtensions.UpdateRangeAsync), nameof(DbConnectionExtensions.InsertRangeAsync), nameof(DbConnectionExtensions.UpsertRangeAsync)];

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task ANull_IsWrittenAsANullWhereverItIsInTheColumn(string method)
        {
            foreach (int[] nulls in new int[][] { [], [0], [2], [4], [0, 1, 2, 3], [1, 3], [0, 1, 2, 3, 4] })
            {
                ArrayRow[] rows = [.. Enumerable.Range(0, 5).Select(x => nulls.Contains(x) ? new ArrayRow { Id = x } : NewRow(x))];

                Assert.Equal(5, await WriteAsync(method, rows));
                await AssertSavedAsync(rows);
                Assert.Equal(5, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
            }
        }

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task ATextTooLongForItsColumn_FailsInsteadOfBeingCut(string method)
        {
            foreach (Action<ArrayRow> change in new Action<ArrayRow>[] { x => x.Code = "too long", x => x.Fixed = "too long", x => x.Domain = "too long" })
            {
                foreach (bool severalTypes in new[] { false, true })
                {
                    ArrayRow[] rows = [NewRow(20), NewRow(21), NewRow(22)];
                    change(rows[1]);

                    if (severalTypes)
                        rows[0].Handled = new("1");

                    PostgresException exception = await Assert.ThrowsAsync<PostgresException>(() => WriteAsync(method, rows));

                    Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, exception.SqlState);
                    Assert.DoesNotContain(await GetRowsAsync(rows), x => x.Body is not null);
                    await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct);
                }
            }
        }

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task ValuesOfSeveralTypes_AreWrittenWithoutRounding(string method)
        {
            object?[] values = [1, 2.5m, null, 3, 4.25d, 5L, null, 6.75m];
            ArrayRow[] rows = [.. values.Select((x, i) => new ArrayRow { Id = 60 + i, Any = x, Handled = i % 3 == 0 ? null : new(i % 2 == 0 ? $"{i}" : $"text {i}") })];

            Assert.Equal(8, await WriteAsync(method, rows));
            Assert.Equal([1m, 2.5m, null, 3m, 4.25m, 5m, null, 6.75m], await _fixture.Connection.QueryAsync<decimal?>("SELECT \"Any\" FROM dbo.\"ArrayRow\" WHERE \"Id\" BETWEEN 60 AND 67 ORDER BY \"Id\""));
            Assert.Equal(rows.Select(x => x.Handled), (await GetRowsAsync(rows)).Select(x => x.Handled));
            Assert.Equal(8, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
        }

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task TheSizeSetByATypeHandler_CountsAsInTheSingleInsert(string method)
        {
            ArrayRow[] rows = [new() { Id = 70, Short = new("abcdef") }, new() { Id = 71 }, new() { Id = 72, Short = new("ab") }];
            ArrayRow single = new() { Id = 73, Short = new("abcdef") };

            Assert.Equal(3, await WriteAsync(method, rows));
            await _fixture.Connection.InsertAsync(new SingleShortRow { Id = 73, Short = single.Short }, cancellationToken: Ct);

            Assert.Equal(["abc", null, "ab", "abc"], (await GetRowsAsync([.. rows, single])).Select(x => x.Short?.Value));
            Assert.Equal(4, await _fixture.Connection.DeleteRangeAsync([.. rows, single], cancellationToken: Ct));
        }

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task ArrayColumns_KeepTheirElements(string method)
        {
            ListRow[] rows =
            [
                new() { Id = 1, Tags = ["a", "b"], Numbers = [1, 2, 3], Codes = ["abc"] },
                new() { Id = 2 },
                new() { Id = 3, Tags = [], Numbers = [], Codes = [] },
                new() { Id = 4, Tags = ["c"], Numbers = [4], Codes = ["abcde", "f"] }
            ];

            Assert.Equal(4, await WriteAsync(method, rows, 3));
            Assert.Equivalent(rows, (await _fixture.Connection.GetAllAsync<ListRow>(cancellationToken: Ct)).OrderBy(x => x.Id), true);

            rows[3].Codes = ["too long"];
            Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, (await Assert.ThrowsAsync<PostgresException>(() => _fixture.Connection.UpdateRangeAsync(rows, cancellationToken: Ct))).SqlState);
            Assert.Equal(4, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
        }

        [Fact]
        public async Task ADecimalKey_IsRoundedLikeItsColumn()
        {
            Assert.Equal(2, await _fixture.Connection.InsertRangeAsync([new DecimalKeyRow { Code = 1.234m, Value = 1 }, new DecimalKeyRow { Code = 2m, Value = 2 }], cancellationToken: Ct));
            Assert.Equal(2, await _fixture.Connection.UpdateRangeAsync([new DecimalKeyRow { Code = 1.234m, Value = 3 }, new DecimalKeyRow { Code = 2.001m, Value = 4 }], cancellationToken: Ct));
            Assert.Equal([(1.23m, 3), (2m, 4)], (await _fixture.Connection.GetAllAsync<DecimalKeyRow>(cancellationToken: Ct)).OrderBy(x => x.Code).Select(x => (x.Code, x.Value)));
        }

        [Fact]
        public async Task TwoRowsWithTheSameKey_AreOneRowForUpdateRangeAndAnErrorForUpsertRange()
        {
            await _fixture.Connection.InsertRangeAsync([NewRow(30)], cancellationToken: Ct);
            ArrayRow[] rows = [NewRow(30), NewRow(30)];
            rows[1].Body = "other";

            Assert.Equal(1, await _fixture.Connection.UpdateRangeAsync(rows, cancellationToken: Ct));
            Assert.Equal(PostgresErrorCodes.CardinalityViolation, (await Assert.ThrowsAsync<PostgresException>(() => _fixture.Connection.UpsertRangeAsync(rows, cancellationToken: Ct))).SqlState);
            Assert.Equal(1, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertRangeAsync_OnAGeneratedKey_UpdatesTheRowsThatExistAndInsertsTheOthers()
        {
            GeneratedRegionRow[] existing = [new() { Region = "a", Name = "1", Price = 1.25m }, new() { Name = "2" }, new() { Region = "b", Price = 3m }];
            await _fixture.Connection.InsertRangeAsync(existing, populateIds: true, cancellationToken: Ct);

            (existing[0].Name, existing[0].Price) = (null, 9.5m);
            (existing[1].Name, existing[1].Price) = ("changed", null);
            existing[2].Region = null;
            GeneratedRegionRow[] rows = [.. existing, new() { Id = 5_000, Region = "c", Name = "new" }, new() { Region = "d" }];

            Assert.Equal(5, await _fixture.Connection.UpsertRangeAsync(rows, cancellationToken: Ct));

            IReadOnlyList<GeneratedRegionRow> saved = await _fixture.Connection.GetAllAsync<GeneratedRegionRow>(cancellationToken: Ct);

            Assert.Equal([(existing[0].Id, "a", null, 9.5m), (existing[1].Id, null, "changed", null), (existing[2].Id, "b", null, 3m)], saved.Where(x => x.Id <= existing[2].Id).OrderBy(x => x.Id).Select(x => (x.Id, x.Region, x.Name, x.Price)));
            Assert.Equal([(null, null, 3m), ("c", "new", null), ("d", null, null)], saved.Where(x => x.Id > existing[2].Id).OrderBy(x => x.Region).Select(x => (x.Region, x.Name, x.Price)));
            Assert.DoesNotContain(saved, x => x.Id == 5_000);
        }

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task ABatchWithMoreValuesThanTheParametersOfACommand_IsWritten(string method)
        {
            LargeRow[] rows = [.. Enumerable.Range(50_000_000, 20_000).Select(x => new LargeRow { Id = x, Name = $"name {x}", Quantity = x % 7 == 0 ? null : x, IsActive = x % 2 == 0, Price = x / 4m })];

            if (method == nameof(DbConnectionExtensions.UpdateRangeAsync))
                await _fixture.Connection.InsertRangeAsync(rows.Select(x => new LargeRow { Id = x.Id }), batchSize: 0, cancellationToken: Ct);

            Assert.Equal(20_000, method switch
            {
                nameof(DbConnectionExtensions.UpdateRangeAsync) => await _fixture.Connection.UpdateRangeAsync(rows, batchSize: 0, cancellationToken: Ct),
                nameof(DbConnectionExtensions.InsertRangeAsync) => await _fixture.Connection.InsertRangeAsync(rows, batchSize: 0, cancellationToken: Ct),
                _ => await _fixture.Connection.UpsertRangeAsync(rows, batchSize: 0, cancellationToken: Ct)
            });
            Assert.Equal(rows.Sum(x => x.Price), await _fixture.Connection.SumAsync<LargeRow>(x => x.Price, x => x.Id >= 50_000_000 && x.Id < 50_020_000, cancellationToken: Ct));
            Assert.Equal(20_000, await _fixture.Connection.DeleteAsync<LargeRow>(x => x.Id >= 50_000_000 && x.Id < 50_020_000, cancellationToken: Ct));
        }

        [Fact]
        public async Task TheCommands_ExecutedByHandWithDapper_WriteTheRows()
        {
            await _fixture.Connection.LoadDbCacheAsync<ArrayRow>(cancellationToken: Ct);
            ArrayRow[] rows = [NewRow(80), new() { Id = 81 }, NewRow(82)];

            foreach (DbCommandInfo command in _fixture.Connection.InsertRangeCommands(rows, batchSize: 2))
                await _fixture.Connection.ExecuteAsync(command.Sql, command.Parameters);

            await AssertSavedAsync(rows);
            rows[2].Handled = new("5");

            DbCommandInfo update = Assert.Single(_fixture.Connection.UpdateRangeCommands(rows));
            Assert.Equal(rows.Select(x => x.Body), update.Parameters!.Get<IReadOnlyList<object?>>("Body"));

            for (int i = 0; i < 2; i++)
                Assert.Equal(3, await _fixture.Connection.ExecuteAsync(update.Sql, update.Parameters));

            await AssertSavedAsync(rows);
            Assert.Equal(3, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
        }

        [Fact]
        public void TheCommands_BeforeTheColumnsAreLoaded_SayWhatToCall()
        {
            NeverLoadedRow[] rows = [new()];

            Assert.All<Func<object>>([
                () => _fixture.Connection.UpdateRangeCommands(rows),
                () => _fixture.Connection.InsertRangeCommands(rows),
                () => _fixture.Connection.UpsertRangeCommands(rows)
            ], x => Assert.Contains(nameof(DbConnectionExtensions.LoadDbCache), Assert.Throws<InvalidOperationException>(x).Message));
        }
    }
}
