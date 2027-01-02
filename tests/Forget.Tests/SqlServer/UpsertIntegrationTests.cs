using Dapper;
using Forget.SqlServer.Extensions;
using Microsoft.Data.SqlClient;
using System.Collections.Concurrent;


namespace Forget.Tests.SqlServer
{
    /// <summary>
    /// Upsert on a natural key against a table whose primary key the database generates, and the same upsert
    /// issued by many connections at once. The concurrent tests are the ones that matter: a statement that is
    /// correct for one caller can still lose a race between two (a duplicate-key error, or two rows), which no
    /// amount of single-connection testing shows.
    /// <para>
    /// The two tests differ in what they demand. A single-row upsert must succeed for every caller. A multi-row upsert
    /// of overlapping keys can be chosen by SQL Server as a deadlock victim (error 1205), and Forget does not retry that:
    /// what has to hold is that no key ends up with two rows and that nothing other than that error comes out.
    /// </para>
    /// </summary>
    [Collection(SqlServerCollection.Name)]
    public class UpsertIntegrationTests
    {
        private const int Callers = 16;
        private const int Rounds = 10;

        private readonly SqlServerFixture _fixture;

        public UpsertIntegrationTests(SqlServerFixture fixture)
        {
            _fixture = fixture;
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        [Fact]
        public async Task UpsertAsync_OnANaturalKey_InsertsThenUpdatesTheSameRow()
        {
            await _fixture.Connection.UpsertAsync(new UpsertProduct { Sku = "SINGLE-1", Name = "first", Stock = 1 }, cancellationToken: Ct);
            UpsertProduct inserted = await _fixture.Connection.GetFirstAsync<UpsertProduct>(p => p.Sku == "SINGLE-1", cancellationToken: Ct);

            await _fixture.Connection.UpsertAsync(new UpsertProduct { Sku = "SINGLE-1", Name = "second", Stock = 5 }, cancellationToken: Ct);
            IReadOnlyList<UpsertProduct> rows = await _fixture.Connection.GetAllAsync<UpsertProduct>(p => p.Sku == "SINGLE-1", cancellationToken: Ct);

            UpsertProduct row = Assert.Single(rows);
            Assert.True(inserted.Id > 0);
            Assert.Equal(inserted.Id, row.Id);
            Assert.Equal("second", row.Name);
            Assert.Equal(5, row.Stock);
        }

        [Fact]
        public async Task UpsertRangeAsync_OnANaturalKey_InsertsNewRowsAndUpdatesExistingOnes()
        {
            await _fixture.Connection.UpsertAsync(new UpsertProduct { Sku = "RANGE-1", Name = "old", Stock = 1 }, cancellationToken: Ct);
            UpsertProduct existing = await _fixture.Connection.GetFirstAsync<UpsertProduct>(p => p.Sku == "RANGE-1", cancellationToken: Ct);

            await _fixture.Connection.UpsertRangeAsync(
            [
                new UpsertProduct { Sku = "RANGE-1", Name = "updated", Stock = 10 },
                new UpsertProduct { Sku = "RANGE-2", Name = "new", Stock = 20 },
                new UpsertProduct { Sku = "RANGE-3", Name = "new", Stock = 30 }
            ], cancellationToken: Ct);

            IReadOnlyList<UpsertProduct> rows = await _fixture.Connection.GetAllAsync<UpsertProduct>(p => p.Sku.StartsWith("RANGE-"), sortDescriptors: [new(p => p.Sku)], cancellationToken: Ct);

            Assert.Equal(["RANGE-1", "RANGE-2", "RANGE-3"], rows.Select(p => p.Sku));
            Assert.Equal([10, 20, 30], rows.Select(p => p.Stock));
            Assert.Equal(existing.Id, rows[0].Id);
            Assert.Equal("updated", rows[0].Name);
        }

        [Fact]
        public async Task UpsertAsync_OnATwoColumnKey_UpdatesOnlyTheRowThatMatchesBothColumns()
        {
            await _fixture.Connection.UpsertAsync(new RegionalStock { Sku = "PAIR-A", Region = "North", Stock = 1 }, cancellationToken: Ct);
            await _fixture.Connection.UpsertAsync(new RegionalStock { Sku = "PAIR-A", Region = "South", Stock = 2 }, cancellationToken: Ct);
            await _fixture.Connection.UpsertAsync(new RegionalStock { Sku = "PAIR-B", Region = "North", Stock = 3 }, cancellationToken: Ct);
            await _fixture.Connection.UpsertAsync(new RegionalStock { Sku = "PAIR-A", Region = "North", Stock = 10 }, cancellationToken: Ct);

            IReadOnlyList<RegionalStock> rows = await _fixture.Connection.GetAllAsync<RegionalStock>(x => x.Sku.StartsWith("PAIR-"), sortDescriptors: [new(x => x.Sku), new(x => x.Region)], cancellationToken: Ct);

            Assert.Equal(["PAIR-A North 10", "PAIR-A South 2", "PAIR-B North 3"], rows.Select(x => $"{x.Sku} {x.Region} {x.Stock}"));
        }

        [Fact]
        public async Task UpsertRangeAsync_OnATwoColumnKey_UpdatesOnlyTheRowsThatMatchBothColumns()
        {
            await _fixture.Connection.UpsertRangeAsync(
            [
                new RegionalStock { Sku = "PAIRS-A", Region = "North", Stock = 1 },
                new RegionalStock { Sku = "PAIRS-A", Region = "South", Stock = 2 },
                new RegionalStock { Sku = "PAIRS-B", Region = "North", Stock = 3 }
            ], cancellationToken: Ct);

            await _fixture.Connection.UpsertRangeAsync(
            [
                new RegionalStock { Sku = "PAIRS-A", Region = "North", Stock = 10 },
                new RegionalStock { Sku = "PAIRS-B", Region = "South", Stock = 4 }
            ], cancellationToken: Ct);

            IReadOnlyList<RegionalStock> rows = await _fixture.Connection.GetAllAsync<RegionalStock>(x => x.Sku.StartsWith("PAIRS-"), sortDescriptors: [new(x => x.Sku), new(x => x.Region)], cancellationToken: Ct);

            Assert.Equal(["PAIRS-A North 10", "PAIRS-A South 2", "PAIRS-B North 3", "PAIRS-B South 4"], rows.Select(x => $"{x.Sku} {x.Region} {x.Stock}"));
        }

        [Fact]
        public async Task UpsertAsync_FromManyConnectionsAtOnceOnTheSameNewKey_LeavesExactlyOneRowAndFailsNowhere()
        {
            ConcurrentBag<Exception> failures = [];

            for (int round = 0; round < Rounds; round++)
            {
                string sku = $"CONCURRENT-{round}";

                await RunAtOnceAsync(failures, async (connection, caller) =>
                    await connection.UpsertAsync(new UpsertProduct { Sku = sku, Name = $"caller {caller}", Stock = caller }, cancellationToken: Ct));

                Assert.Equal(1, await _fixture.Connection.CountAsync<UpsertProduct>(p => p.Sku == sku, cancellationToken: Ct));
            }

            AssertNoFailures(failures);
        }

        [Fact]
        public async Task UpsertRangeAsync_FromManyConnectionsAtOnceOnTheSameNewKeys_LeavesExactlyOneRowPerKeyAndTheOnlyFailureIsADeadlockVictim()
        {
            ConcurrentBag<Exception> failures = [];

            for (int round = 0; round < Rounds; round++)
            {
                string prefix = $"CONCURRENT-RANGE-{round}-";

                await RunAtOnceAsync(failures, async (connection, caller) =>
                    await connection.UpsertRangeAsync(
                    [
                        new UpsertProduct { Sku = prefix + "A", Name = $"caller {caller}", Stock = caller },
                        new UpsertProduct { Sku = prefix + "B", Name = $"caller {caller}", Stock = caller },
                        new UpsertProduct { Sku = prefix + "C", Name = $"caller {caller}", Stock = caller }
                    ], cancellationToken: Ct));

                Assert.Equal(3, await _fixture.Connection.CountAsync<UpsertProduct>(p => p.Sku.StartsWith(prefix), cancellationToken: Ct));
            }

            AssertOnlyDeadlockVictims(failures);
        }

        [Fact]
        public async Task UpsertAsync_FromManyConnectionsAtOnceOnTheSameGeneratedId_UpdatesTheRowAndFailsNowhere()
        {
            ConcurrentBag<Exception> failures = [];
            GeneratedConcurrentRow row = new() { Name = "first" };

            await EmptyGeneratedConcurrentAsync();
            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);

            for (int round = 0; round < Rounds; round++)
            {
                await RunAtOnceAsync(failures, async (connection, caller) =>
                    await connection.UpsertAsync(new GeneratedConcurrentRow { Id = row.Id, Name = $"caller {caller}" }, cancellationToken: Ct));

                await RunAtOnceAsync(failures, async (connection, caller) =>
                    await connection.UpsertRangeAsync([new GeneratedConcurrentRow { Id = row.Id, Name = $"range {caller}" }], cancellationToken: Ct));
            }

            AssertNoFailures(failures);
            Assert.StartsWith("range", Assert.Single(await _fixture.Connection.GetAllAsync<GeneratedConcurrentRow>(cancellationToken: Ct)).Name);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(20)]
        public async Task UpsertAsync_FromManyConnectionsAtOnceWithNewRowsOnAnEmptyTable_TheOnlyFailureIsADeadlockVictim(int count)
        {
            for (int round = 0; round < Rounds; round++)
            {
                ConcurrentBag<Exception> failures = [];
                await EmptyGeneratedConcurrentAsync();

                await RunAtOnceAsync(failures, async (connection, caller) =>
                {
                    GeneratedConcurrentRow[] rows = [.. Enumerable.Range(0, count).Select(i => new GeneratedConcurrentRow { Name = $"{caller}-{i}" })];

                    if (count == 1)
                        await connection.UpsertAsync(rows[0], cancellationToken: Ct);
                    else
                        await connection.UpsertRangeAsync(rows, cancellationToken: Ct);
                });

                AssertOnlyDeadlockVictims(failures);
                Assert.Equal((Callers - failures.Count) * count, await _fixture.Connection.CountAsync<GeneratedConcurrentRow>(cancellationToken: Ct));
            }
        }

        private Task<int> EmptyGeneratedConcurrentAsync() => _fixture.Connection.ExecuteAsync(new CommandDefinition("TRUNCATE TABLE dbo.GeneratedConcurrent", cancellationToken: Ct));

        /// <summary>
        /// Opens <see cref="Callers"/> connections, holds every caller at a gate until all of them are ready, then
        /// releases them together so the statements really do overlap.
        /// </summary>
        private async Task RunAtOnceAsync(ConcurrentBag<Exception> failures, Func<SqlConnection, int, Task> action)
        {
            TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            using CountdownEvent ready = new(Callers);

            Task[] callers = [.. Enumerable.Range(0, Callers).Select(caller => Task.Run(async () =>
            {
                bool signaled = false;

                try
                {
                    await using SqlConnection connection = new(_fixture.ConnectionString);
                    await connection.OpenAsync(Ct);

                    signaled = true;
                    ready.Signal();
                    await gate.Task;

                    await action(connection, caller);
                }
                catch (Exception ex)
                {
                    failures.Add(ex);

                    if (!signaled)
                        ready.Signal();
                }
            }, Ct))];

            await Task.Run(() => ready.Wait(Ct), Ct);
            gate.SetResult();
            await Task.WhenAll(callers);
        }

        private static void AssertNoFailures(ConcurrentBag<Exception> failures)
        {
            Assert.True(failures.IsEmpty, Environment.NewLine + string.Join(Environment.NewLine, failures.Select(f => $"{f.GetType().Name}: {f.Message}").Distinct()));
        }

        private static void AssertOnlyDeadlockVictims(ConcurrentBag<Exception> failures)
        {
            Exception[] unexpected = [.. failures.Where(f => f is not SqlException { Number: 1205 })];

            Assert.True(unexpected.Length == 0, Environment.NewLine + string.Join(Environment.NewLine, unexpected.Select(f => $"{f.GetType().Name}: {f.Message}").Distinct()));
        }
    }
}
