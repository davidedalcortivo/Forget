using Dapper;
using Forget.Oracle.Extensions;
using Forget.Oracle.Strategies;
using Oracle.ManagedDataAccess.Client;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// A parameter has the name of its property, and Oracle refuses as a name every word it reserves (<c>ORA-01745</c>), so
    /// an entity with a <c>Date</c> or a <c>Comment</c> could not be written. The name of those parameters is changed.
    /// </summary>
    [Collection(OracleCollection.Name)]
    public class ReservedNameIntegrationTests
    {
        private readonly OracleFixture _fixture;
        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        public ReservedNameIntegrationTests(OracleFixture fixture)
        {
            _fixture = fixture;
        }

        private static ReservedNameRow NewRow(int number, string? comment) => new() { Number = number, Date = new DateTime(2026, 12, 29).AddDays(number), Comment = comment, Size = number % 2 == 0 ? null : number, _Code = $"c{number}" };

        private async Task AssertSavedAsync(params ReservedNameRow[] rows)
        {
            IReadOnlyList<ReservedNameRow> saved = await _fixture.Connection.GetByIdRangeAsync<ReservedNameRow, int>(rows.Select(x => x.Number), cancellationToken: Ct);

            Assert.Equivalent(rows, saved.OrderBy(x => x.Number), true);
        }

        [Fact]
        public async Task NoWordOfOracle_IsRefusedAsAParameter()
        {
            string[] words = [.. await _fixture.Connection.QueryAsync<string>("SELECT DISTINCT KEYWORD FROM V$RESERVED_WORDS WHERE REGEXP_LIKE(KEYWORD, '^[A-Z][A-Z0-9_$#]*$')")];
            Assert.NotEmpty(words);

            foreach (string[] chunk in words.Concat(["_", "_x", "date", "Date"]).Chunk(200))
            {
                string[] names = [.. chunk.Select(SqlDialectStrategy.Instance.GetParameterName)];

                await using OracleCommand command = _fixture.Connection.CreateCommand();
                command.CommandText = $"SELECT {string.Join(" + ", names.Select(SqlDialectStrategy.Instance.RenderParameter))} FROM DUAL";
                command.Parameters.AddRange(names.Select(x => new OracleParameter(x, 1)).ToArray());

                Assert.Equal(chunk.Length, Convert.ToInt32(await command.ExecuteScalarAsync(Ct)));
            }
        }

        [Fact]
        public async Task TheSingleMethods_WriteAndRead()
        {
            ReservedNameRow row = NewRow(1, "inserted");
            Assert.Equal(1, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            await AssertSavedAsync(row);
            Assert.Equivalent(row, await _fixture.Connection.GetByIdAsync<ReservedNameRow, int>(1, cancellationToken: Ct), true);

            (row.Comment, row.Size) = ("updated", null);
            Assert.Equal(1, await _fixture.Connection.UpdateAsync(row, cancellationToken: Ct));
            await AssertSavedAsync(row);

            (row.Comment, row.Date) = (null, new DateTime(2027, 1, 1));
            Assert.Equal(1, await _fixture.Connection.UpdateAsync<ReservedNameRow>(new { row.Comment, row.Date }, x => x.Number == 1, cancellationToken: Ct));
            await AssertSavedAsync(row);

            (row.Comment, row._Code) = ("upserted", null);
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
            await AssertSavedAsync(row);

            Assert.Equal(1, await _fixture.Connection.DeleteAsync(row, cancellationToken: Ct));
            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);
            Assert.Equal(1, await _fixture.Connection.DeleteAsync<ReservedNameRow, int>(1, cancellationToken: Ct));
        }

        [Fact]
        public async Task TheRangeMethods_WriteEveryRow()
        {
            ReservedNameRow[] rows = [.. Enumerable.Range(100, 20).Select(x => NewRow(x, "inserted"))];
            Assert.Equal(20, await _fixture.Connection.InsertRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);

            rows = [.. Enumerable.Range(100, 20).Select(x => NewRow(x, x % 3 == 0 ? null : "updated"))];
            Assert.Equal(20, await _fixture.Connection.UpdateRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);

            rows = [.. Enumerable.Range(100, 30).Select(x => NewRow(x, x % 3 == 1 ? null : "upserted"))];
            Assert.Equal(30, await _fixture.Connection.UpsertRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);
            Assert.Equal(30, await _fixture.Connection.DeleteRangeAsync(rows, cancellationToken: Ct));
        }

        [Fact]
        public async Task WithAGeneratedKey_TheKeysAreSet()
        {
            ReservedGenerated single = new() { Level = "a", Date = new DateTime(2026, 1, 1) };
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(single, cancellationToken: Ct));

            ReservedGenerated[] rows = [new() { Level = "a", Date = new DateTime(2026, 1, 2) }, new() { Level = "b", Date = new DateTime(2026, 1, 3) }];
            Assert.Equal(2, await _fixture.Connection.UpsertRangeAsync(rows, populateIds: true, cancellationToken: Ct));
            ReservedGenerated[] others = [new() { Level = "c", Date = new DateTime(2026, 1, 4) }, new() { Level = "d", Date = new DateTime(2026, 1, 5) }];
            Assert.Equal(2, await _fixture.Connection.InsertRangeAsync(others, populateIds: true, cancellationToken: Ct));

            Assert.Equal(single.Id, rows[0].Id);
            Assert.Equivalent(rows.Concat(others), (await _fixture.Connection.GetAllAsync<ReservedGenerated>(cancellationToken: Ct)).OrderBy(x => x.Level), true);
        }
    }
}
