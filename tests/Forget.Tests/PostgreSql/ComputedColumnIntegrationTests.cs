using Forget.PostgreSql.Extensions;


namespace Forget.Tests.PostgreSql
{
    /// <summary>
    /// Every write works on a table with a column the database computes, whatever value the entity has in it, and an upsert
    /// that matches the rows by another key doesn't look at the identifier of the entity.
    /// </summary>
    [Collection(PostgreSqlCollection.Name)]
    public class ComputedColumnIntegrationTests
    {
        private readonly PostgreSqlFixture _fixture;

        public ComputedColumnIntegrationTests(PostgreSqlFixture fixture)
        {
            _fixture = fixture;
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static ComputedRow NewRow(string code, int quantity, decimal price) => new() { Id = 999, Code = code, Quantity = quantity, Price = price, Total = -1 };

        private async Task<List<(string, int, decimal)>> RowsAsync(string prefix)
        {
            IReadOnlyList<ComputedRow> rows = await _fixture.Connection.GetAllAsync<ComputedRow>(x => x.Code.StartsWith(prefix), cancellationToken: Ct);

            return [.. rows.OrderBy(x => x.Code, StringComparer.Ordinal).Select(x => (x.Code, x.Quantity, x.Total))];
        }

        [Fact]
        public async Task WritesOfOneRow_LeaveTheComputedColumnToTheDatabase()
        {
            ComputedRow row = NewRow("one-a", 2, 1.5m);

            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);
            Assert.Equal([("one-a", 2, 3m)], await RowsAsync("one-"));

            row.Quantity = 4;
            await _fixture.Connection.UpdateAsync(row, cancellationToken: Ct);
            Assert.Equal([("one-a", 4, 6m)], await RowsAsync("one-"));

            await _fixture.Connection.UpsertAsync(NewRow("one-a", 6, 1.5m), cancellationToken: Ct);
            await _fixture.Connection.UpsertAsync(NewRow("one-b", 1, 1.5m), cancellationToken: Ct);
            Assert.Equal([("one-a", 6, 9m), ("one-b", 1, 1.5m)], await RowsAsync("one-"));
        }

        [Fact]
        public async Task RangeWrites_LeaveTheComputedColumnToTheDatabase()
        {
            await _fixture.Connection.InsertRangeAsync([NewRow("many-a", 2, 1.5m), NewRow("many-b", 3, 2m)], cancellationToken: Ct);
            Assert.Equal([("many-a", 2, 3m), ("many-b", 3, 6m)], await RowsAsync("many-"));

            List<ComputedRow> rows = [.. await _fixture.Connection.GetAllAsync<ComputedRow>(x => x.Code.StartsWith("many-"), cancellationToken: Ct)];
            rows.ForEach(x => x.Quantity += 10);
            await _fixture.Connection.UpdateRangeAsync(rows, cancellationToken: Ct);
            Assert.Equal([("many-a", 12, 18m), ("many-b", 13, 26m)], await RowsAsync("many-"));

            await _fixture.Connection.UpsertRangeAsync([NewRow("many-b", 5, 2m), NewRow("many-c", 7, 2m)], cancellationToken: Ct);
            Assert.Equal([("many-a", 12, 18m), ("many-b", 5, 10m), ("many-c", 7, 14m)], await RowsAsync("many-"));
        }

        [Fact]
        public async Task UpsertRange_WithPopulateIds_GivesTheKeysOfTheRowsMatchedByCode()
        {
            ComputedRow existing = NewRow("ids-a", 1, 1m);
            await _fixture.Connection.InsertAsync(existing, cancellationToken: Ct);

            ComputedRow[] rows = [NewRow("ids-b", 2, 2m), NewRow("ids-a", 3, 3m)];
            await _fixture.Connection.UpsertRangeAsync(rows, populateIds: true, cancellationToken: Ct);

            Assert.Equal([("ids-a", 3, 9m), ("ids-b", 2, 4m)], await RowsAsync("ids-"));
            Assert.Equal(existing.Id, rows[1].Id);
            Assert.Equal("ids-b", (await _fixture.Connection.GetByIdAsync<ComputedRow>(rows[0].Id, cancellationToken: Ct))!.Code);
        }
    }
}
