using Forget.SqlServer.Extensions;


namespace Forget.Tests.SqlServer
{
    /// <summary>
    /// A <c>byte[]</c> property that is <see langword="null"/> is written as <c>NULL</c> by every operation. SQL Server is
    /// the reason these tests exist: a <see langword="null"/> without a type is sent as <c>nvarchar</c>, which SQL Server
    /// refuses to convert to a binary column.
    /// </summary>
    [Collection(SqlServerCollection.Name)]
    public class NullByteArrayIntegrationTests
    {
        private static int _lastId;

        private readonly SqlServerFixture _fixture;

        public NullByteArrayIntegrationTests(SqlServerFixture fixture)
        {
            _fixture = fixture;
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static byte[] Large { get; } = [.. Enumerable.Range(0, 9000).Select(x => (byte)x)];

        [Fact]
        public async Task InsertAsync_WritesNull()
        {
            BinaryRow row = new() { Id = NextId() };

            Assert.Equal(1, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            await AssertSavedAsync(row);
        }

        [Fact]
        public async Task UpdateAsync_WritesNull()
        {
            BinaryRow row = new() { Id = NextId(), Hash = [1], Data = Large };
            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);

            row.Hash = null;
            Assert.Equal(1, await _fixture.Connection.UpdateAsync(row, cancellationToken: Ct));
            await AssertSavedAsync(row);

            row.Data = null;
            Assert.Equal(1, await _fixture.Connection.UpdateAsync<BinaryRow>(new { row.Data }, x => x.Id == row.Id, cancellationToken: Ct));
            await AssertSavedAsync(row);
        }

        [Fact]
        public async Task UpsertAsync_WritesNull_OnANewRowAndOnAnExistingOne()
        {
            BinaryRow row = new() { Id = NextId(), Data = Large };
            await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct);
            await AssertSavedAsync(row);

            (row.Hash, row.Data) = ([2], null);
            await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct);
            await AssertSavedAsync(row);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task TheRangeMethods_WriteNull_AlsoNextToRowsWithAValue(bool withValues)
        {
            BinaryRow[] rows = [.. Enumerable.Range(0, 4).Select(x => new BinaryRow { Id = NextId() })];

            if (withValues)
                (rows[1].Hash, rows[1].Data, rows[2].Data) = ([3], Large, []);

            Assert.Equal(rows.Length, await _fixture.Connection.InsertRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);

            if (withValues)
                (rows[0].Data, rows[1].Hash, rows[1].Data) = (Large, null, null);

            Assert.Equal(rows.Length, await _fixture.Connection.UpdateRangeAsync(rows, cancellationToken: Ct));
            await AssertSavedAsync(rows);

            if (withValues)
                (rows[0].Data, rows[3].Data) = (null, Large);

            BinaryRow[] upserted = [.. rows, new() { Id = NextId() }];
            await _fixture.Connection.UpsertRangeAsync(upserted, cancellationToken: Ct);
            await AssertSavedAsync(upserted);
        }

        [Fact]
        public async Task UpsertAsync_MatchesARowWhoseByteArrayKeyIsNull()
        {
            BinaryKeyRow row = new() { Name = "first" };
            await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct);

            BinaryKeyRow same = new() { Name = "second" };
            await _fixture.Connection.UpsertAsync(same, cancellationToken: Ct);
            await _fixture.Connection.UpsertRangeAsync([same, new BinaryKeyRow { Hash = [5], Name = "other" }], cancellationToken: Ct);

            Assert.Equal(row.Id, same.Id);
            Assert.Equal(["other", "second"], (await _fixture.Connection.GetAllAsync<BinaryKeyRow>(cancellationToken: Ct)).Select(x => x.Name).Order());
        }

        private static int NextId() => Interlocked.Increment(ref _lastId);

        private async Task AssertSavedAsync(params BinaryRow[] rows)
        {
            foreach (BinaryRow row in rows)
            {
                BinaryRow? saved = await _fixture.Connection.GetByIdAsync<BinaryRow>(row.Id, cancellationToken: Ct);

                Assert.NotNull(saved);
                Assert.Equal(row.Hash, saved.Hash);
                Assert.Equal(row.Data, saved.Data);
            }
        }
    }
}
