using Dapper;
using Forget.Core.Models;
using Forget.Oracle.Extensions;
using Oracle.ManagedDataAccess.Client;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// <c>UpdateRange</c>, <c>InsertRange</c> and <c>UpsertRange</c> send one statement and one array per column (ODP.NET's
    /// array binding). Dapper still prepares every value, one row at a time, so its types and type handlers count as in the
    /// single methods. What the array adds is one type per column, which has to come from the rows that have a value, and
    /// an error that leaves the previous rows of the array written, which a savepoint takes back.
    /// </summary>
    [Collection(OracleCollection.Name)]
    public class ArrayBindingIntegrationTests
    {
        private readonly OracleFixture _fixture;
        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        static ArrayBindingIntegrationTests()
        {
            SqlMapper.AddTypeHandler(new OracleTextHandler());
            SqlMapper.AddTypeHandler(new OracleNumberOrTextHandler());
        }

        public ArrayBindingIntegrationTests(OracleFixture fixture)
        {
            _fixture = fixture;
        }

        private static ArrayRow NewRow(int id) => new()
        {
            Id = id,
            Fixed = "ab   ",
            Body = $"body {id}",
            Data = [1, (byte)id],
            Any = 1.5m,
            Text = new($"text {id}")
        };

        private async Task AssertSavedAsync(params ArrayRow[] rows)
        {
            IReadOnlyList<ArrayRow> saved = await _fixture.Connection.GetByIdRangeAsync<ArrayRow, int>(rows.Select(x => x.Id), cancellationToken: Ct);

            Assert.Equal(rows.Length, saved.Count);

            foreach ((ArrayRow expected, ArrayRow actual) in rows.OrderBy(x => x.Id).Zip(saved.OrderBy(x => x.Id)))
            {
                Assert.Equal((expected.Id, expected.Code, expected.Fixed, expected.Body, expected.Text), (actual.Id, actual.Code, actual.Fixed, actual.Body, actual.Text));
                Assert.Equal(expected.Data, actual.Data);
                Assert.Equal(expected.Any is null ? (decimal?)null : Convert.ToDecimal(expected.Any), actual.Any is null ? null : Convert.ToDecimal(actual.Any));
            }
        }

        private async Task<int> WriteAsync(string method, ArrayRow[] rows, OracleTransaction? transaction = null)
        {
            if (method == nameof(DbConnectionExtensions.InsertRangeAsync))
                return await _fixture.Connection.InsertRangeAsync(rows, transaction: transaction, cancellationToken: Ct);

            if (method == nameof(DbConnectionExtensions.UpsertRangeAsync))
                return await _fixture.Connection.UpsertRangeAsync(rows, transaction: transaction, cancellationToken: Ct);

            await _fixture.Connection.ExecuteAsync("INSERT INTO \"dbo\".\"ArrayRow\" (\"Id\") VALUES (:Id)", rows.Select(x => new { x.Id }), transaction);
            return await _fixture.Connection.UpdateRangeAsync(rows, transaction: transaction, cancellationToken: Ct);
        }

        public static TheoryData<string> Methods => [nameof(DbConnectionExtensions.UpdateRangeAsync), nameof(DbConnectionExtensions.InsertRangeAsync), nameof(DbConnectionExtensions.UpsertRangeAsync)];

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task ANull_IsWrittenAsANullWhereverItIsInTheColumn(string method)
        {
            foreach (int[] nulls in new int[][] { [0], [2], [4], [0, 1, 2, 3], [1, 3], [0, 1, 2, 3, 4] })
            {
                ArrayRow[] rows = [.. Enumerable.Range(0, 5).Select(x => nulls.Contains(x) ? new ArrayRow { Id = x } : NewRow(x))];

                Assert.Equal(5, await WriteAsync(method, rows));
                await AssertSavedAsync(rows);
                Assert.Equal(5, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
            }
        }

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task TextsAndBinariesOfAnyLength_AreWrittenNextToNulls(string method)
        {
            foreach (int length in new[] { 1, 1_000, 2_000, 4_000, 4_001, 32_767, 32_768, 100_000 })
            {
                ArrayRow[] rows =
                [
                    new() { Id = 10 },
                    new() { Id = 11, Body = new string('x', length), Data = [.. Enumerable.Range(0, length).Select(x => (byte)x)], Text = new(new string('t', length)) },
                    new() { Id = 12, Body = "a", Data = [1], Text = new("b") },
                    new() { Id = 13, Body = new string('è', length) },
                    new() { Id = 14 }
                ];

                Assert.Equal(5, await WriteAsync(method, rows));
                await AssertSavedAsync(rows);
                Assert.Equal(5, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
            }
        }

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task ATextTooLongForItsColumn_FailsInsteadOfBeingCut(string method)
        {
            foreach (Action<ArrayRow> change in new Action<ArrayRow>[] { x => x.Code = "too long", x => x.Fixed = "too long" })
            {
                ArrayRow[] rows = [NewRow(20), NewRow(21), NewRow(22)];
                change(rows[1]);

                await using OracleTransaction transaction = _fixture.Connection.BeginTransaction();
                OracleException exception = await Assert.ThrowsAsync<OracleException>(() => WriteAsync(method, rows, transaction));

                Assert.Equal(24381, exception.Number);
                Assert.Contains(exception.Errors.Cast<OracleError>(), x => x.Number == 12899 && x.ArrayBindIndex == 1);
            }
        }

        [Fact]
        public async Task ATextKeyTooLongForItsColumn_MatchesNoRow()
        {
            await _fixture.Connection.InsertRangeAsync([new TextKeyRow { Code = "abcde", Value = 1 }], cancellationToken: Ct);

            Assert.Equal(0, await _fixture.Connection.UpdateRangeAsync([new TextKeyRow { Code = "abcdefg", Value = 2 }], cancellationToken: Ct));
            Assert.Equal(1, await _fixture.Connection.UpdateRangeAsync([new TextKeyRow { Code = "abcde", Value = 3 }], cancellationToken: Ct));
            Assert.Equal(3, (await _fixture.Connection.GetByIdAsync<TextKeyRow, string>("abcde", cancellationToken: Ct))!.Value);
        }

        [Fact]
        public async Task AKeyOfFixedLength_MatchesWithoutItsPadding()
        {
            FixedKeyRow[] rows = [new() { Code = "a", Value = 1 }, new() { Code = "abc", Value = 2 }, new() { Code = "abcde", Value = 3 }];

            Assert.Equal(3, await _fixture.Connection.InsertRangeAsync(rows, cancellationToken: Ct));
            Assert.Equal(3, await _fixture.Connection.UpdateRangeAsync(rows.Select(x => new FixedKeyRow { Code = x.Code, Value = x.Value + 10 }), cancellationToken: Ct));
            Assert.Equal(4, await _fixture.Connection.UpsertRangeAsync(rows.Select(x => new FixedKeyRow { Code = x.Code, Value = x.Value + 20 }).Append(new() { Code = "z", Value = 24 }), cancellationToken: Ct));

            Assert.Equal([("a    ", 21), ("abc  ", 22), ("abcde", 23), ("z    ", 24)], (await _fixture.Connection.GetAllAsync<FixedKeyRow>(cancellationToken: Ct)).OrderBy(x => x.Code).Select(x => (x.Code, x.Value)));
        }

        [Fact]
        public async Task TwoRowsWithTheSameKey_AreWrittenInOrderSoTheLastOneWins()
        {
            await _fixture.Connection.InsertRangeAsync([NewRow(30)], cancellationToken: Ct);
            ArrayRow[] rows = [NewRow(30), NewRow(31), NewRow(30), NewRow(31)];

            for (int i = 0; i < rows.Length; i++)
                rows[i].Body = $"version {i}";

            Assert.Equal(2, await _fixture.Connection.UpdateRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows[2]);

            Assert.Equal(4, await _fixture.Connection.UpsertRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows[2], rows[3]);
            await _fixture.Connection.DeleteRangeAsync<ArrayRow, int>([30, 31], cancellationToken: Ct);
        }

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task ACommandThatFailsInTheTransactionOfTheCaller_LeavesNoneOfItsRowsAndTheRestOfTheTransaction(string method)
        {
            ArrayRow[] rows = [NewRow(41), NewRow(42), NewRow(43)];
            rows[0].Code = rows[2].Code = "same";

            foreach (bool sync in new[] { false, true })
            {
                await using OracleTransaction transaction = _fixture.Connection.BeginTransaction();
                await _fixture.Connection.InsertAsync(NewRow(40), transaction, cancellationToken: Ct);
                await _fixture.Connection.InsertRangeAsync(method == nameof(DbConnectionExtensions.InsertRangeAsync) ? [] : rows.Select(x => new ArrayRow { Id = x.Id }), transaction: transaction, cancellationToken: Ct);

                OracleException exception = Assert.Throws<OracleException>(() => (method, sync) switch
                {
                    (nameof(DbConnectionExtensions.UpdateRangeAsync), true) => _fixture.Connection.UpdateRange(rows, transaction: transaction),
                    (nameof(DbConnectionExtensions.InsertRangeAsync), true) => _fixture.Connection.InsertRange(rows, transaction: transaction),
                    (_, true) => _fixture.Connection.UpsertRange(rows, transaction: transaction),
                    (nameof(DbConnectionExtensions.UpdateRangeAsync), _) => _fixture.Connection.UpdateRangeAsync(rows, transaction: transaction, cancellationToken: Ct).GetAwaiter().GetResult(),
                    (nameof(DbConnectionExtensions.InsertRangeAsync), _) => _fixture.Connection.InsertRangeAsync(rows, transaction: transaction, cancellationToken: Ct).GetAwaiter().GetResult(),
                    _ => _fixture.Connection.UpsertRangeAsync(rows, transaction: transaction, cancellationToken: Ct).GetAwaiter().GetResult()
                });

                Assert.Contains(exception.Errors.Cast<OracleError>(), x => x.Number == 1 && x.ArrayBindIndex == 2);
                await transaction.CommitAsync(Ct);

                Assert.Equal(1, await _fixture.Connection.CountAsync<ArrayRow>(x => x.Id >= 40 && x.Id <= 43 && x.Body != null, cancellationToken: Ct));
                Assert.Equal(method == nameof(DbConnectionExtensions.InsertRangeAsync) ? 1 : 4, await _fixture.Connection.DeleteAsync<ArrayRow>(x => x.Id >= 40 && x.Id <= 43, cancellationToken: Ct));
            }
        }

        [Fact]
        public async Task ACommandThatFailsWithoutATransaction_LeavesNoRow()
        {
            ArrayRow[] rows = [NewRow(50), NewRow(51), NewRow(50)];

            await Assert.ThrowsAsync<OracleException>(() => _fixture.Connection.InsertRangeAsync(rows, batchSize: 2, cancellationToken: Ct));
            await Assert.ThrowsAsync<OracleException>(() => _fixture.Connection.InsertRangeAsync(rows, cancellationToken: Ct));

            Assert.False(await _fixture.Connection.ExistsAsync<ArrayRow>(x => x.Id >= 50 && x.Id <= 51, cancellationToken: Ct));
        }

        [Theory]
        [MemberData(nameof(Methods))]
        public async Task AnObjectWithValuesOfSeveralTypes_IsWrittenWithoutRounding(string method)
        {
            object?[] values = [1, 2.5m, null, 3, 4.25d, "5", null, 6.75m];
            ArrayRow[] rows = [.. values.Select((x, i) => new ArrayRow { Id = 60 + i, Any = x })];

            Assert.Equal(8, await WriteAsync(method, rows));
            Assert.Equal([1m, 2.5m, null, 3m, 4.25m, 5m, null, 6.75m], await _fixture.Connection.QueryAsync<decimal?>("SELECT \"Any\" FROM \"dbo\".\"ArrayRow\" WHERE \"Id\" BETWEEN 60 AND 67 ORDER BY \"Id\""));
            Assert.Equal(8, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
        }

        [Fact]
        public void AnObjectWithValuesOfSeveralTypes_StartsACommandAtEachChange()
        {
            object?[] values = [null, 1, 2, null, 2.5m, 3];
            ArrayRow[] rows = [.. values.Select((x, i) => new ArrayRow { Id = i, Any = x })];

            IReadOnlyList<DbCommandInfo> commands = _fixture.Connection.InsertRangeCommands(rows);

            Assert.Equal([4, 1, 1], commands.Select(x => x.Parameters!.Get<IReadOnlyList<object?>>("p$Any").Count));
            Assert.Equal(values, commands.SelectMany(x => x.Parameters!.Get<IReadOnlyList<object?>>("p$Any")));
        }

        [Fact]
        public async Task ATypeHandlerThatUsesTwoTypesInOneColumn_FailsBeforeWriting()
        {
            MixedArrayRow[] rows = [new() { Id = 70, Code = new("1") }, new() { Id = 71, Code = new("a") }];

            InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.Connection.InsertRangeAsync(rows, cancellationToken: Ct));

            Assert.Contains("'Code'", exception.Message);
            Assert.False(await _fixture.Connection.ExistsAsync<ArrayRow>(x => x.Id >= 70 && x.Id <= 71, cancellationToken: Ct));
            Assert.Equal(2, await _fixture.Connection.InsertRangeAsync(rows, batchSize: 1, cancellationToken: Ct));
            Assert.Equal(2, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
        }

        [Fact]
        public async Task TheCommands_ExecutedByHandWithDapper_WriteTheRows()
        {
            await _fixture.Connection.LoadDbCacheAsync<ArrayRow>(cancellationToken: Ct);
            ArrayRow[] rows = [NewRow(80), new() { Id = 81 }, NewRow(82)];

            foreach (DbCommandInfo command in _fixture.Connection.InsertRangeCommands(rows, batchSize: 2))
                await _fixture.Connection.ExecuteAsync(command.Sql, command.Parameters);

            await AssertSavedAsync(rows);

            foreach (ArrayRow row in rows)
                row.Body = "changed";

            Assert.Equal(3, await _fixture.Connection.ExecuteAsync(_fixture.Connection.UpdateRangeCommands(rows).Single().Sql, _fixture.Connection.UpdateRangeCommands(rows).Single().Parameters));
            await AssertSavedAsync(rows);
            Assert.Equal(3, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
        }
    }
}
