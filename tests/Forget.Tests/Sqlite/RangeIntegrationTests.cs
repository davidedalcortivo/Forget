using Dapper;
using Forget.Core.Models;
using Forget.Sqlite.Extensions;
using Microsoft.Data.Sqlite;


namespace Forget.Tests.Sqlite
{
    /// <summary>
    /// The multi-row methods on SQLite: one statement per entity, all in one transaction, and a savepoint when the transaction
    /// is the caller's.
    /// </summary>
    [Collection(SqliteCollection.Name)]
    public class RangeIntegrationTests
    {
        private readonly SqliteFixture _fixture;

        public RangeIntegrationTests(SqliteFixture fixture)
        {
            _fixture = fixture;
        }

        /// <summary>Counts how many rows have been prepared, which is when their values are read.</summary>
        private sealed class CountedRow
        {
            private string _name = string.Empty;

            public static int Prepared;

            public int Id { get; set; }

            public string Name
            {
                get
                {
                    Prepared++;
                    return _name;
                }
                set => _name = value;
            }
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static UpsertProduct[] NewProducts(string prefix, int count) => [.. Enumerable.Range(0, count).Select(x => new UpsertProduct { Sku = $"{prefix}-{x}", Name = $"name {x}", Stock = x })];

        private Task<long> CountAsync(string prefix) => _fixture.Connection.CountAsync<UpsertProduct>(x => x.Sku.StartsWith(prefix), cancellationToken: Ct);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AWriteThatFails_InATransactionOfTheCaller_LeavesNothingOfItself_AndTheTransactionGoesOn(bool populateIds)
        {
            string prefix = $"SAVEPOINT-{populateIds}";
            UpsertProduct[] failing = NewProducts($"{prefix}-FAILING", 5);
            failing[4].Name = null!;

            using (SqliteTransaction transaction = _fixture.Connection.BeginTransaction())
            {
                Assert.Equal(3, await _fixture.Connection.InsertRangeAsync(NewProducts($"{prefix}-FIRST", 3), populateIds, transaction: transaction, cancellationToken: Ct));

                await Assert.ThrowsAsync<SqliteException>(() => _fixture.Connection.InsertRangeAsync(failing, populateIds, transaction: transaction, cancellationToken: Ct));
                Assert.Throws<SqliteException>(() => _fixture.Connection.UpsertRange(failing, populateIds, transaction: transaction));
                Assert.All(failing, x => Assert.Equal(0, x.Id));

                Assert.Equal(2, _fixture.Connection.InsertRange(NewProducts($"{prefix}-LAST", 2), populateIds, transaction: transaction));
                transaction.Commit();
            }

            Assert.Equal(5, await CountAsync(prefix));
            Assert.Equal(0, await CountAsync($"{prefix}-FAILING"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AWriteThatFailsInALaterRow_LeavesNothingOfItself(bool populateIds)
        {
            string prefix = $"LATER-{populateIds}";
            UpsertProduct[] failing = NewProducts(prefix, 7);
            failing[6].Name = null!;

            await Assert.ThrowsAsync<SqliteException>(() => _fixture.Connection.InsertRangeAsync(failing, populateIds, cancellationToken: Ct));
            Assert.Throws<SqliteException>(() => _fixture.Connection.UpsertRange(failing, populateIds));

            using (SqliteTransaction transaction = _fixture.Connection.BeginTransaction())
            {
                await Assert.ThrowsAsync<SqliteException>(() => _fixture.Connection.InsertRangeAsync(failing, populateIds, transaction: transaction, cancellationToken: Ct));
                transaction.Commit();
            }

            Assert.All(failing, x => Assert.Equal(0, x.Id));
            Assert.Equal(0, await CountAsync(prefix));
        }

        [Fact]
        public async Task EveryWrite_WritesARowForEachEntity()
        {
            const string prefix = "ROWS";
            UpsertProduct[] products = NewProducts(prefix, 7);

            Assert.Equal(7, await _fixture.Connection.InsertRangeAsync(products, populateIds: true, cancellationToken: Ct));
            Assert.All(products, x => Assert.Equal(x.Sku, _fixture.Connection.GetById<UpsertProduct>(x.Id)!.Sku));

            foreach (UpsertProduct product in products)
                product.Stock += 100;

            Assert.Equal(7, _fixture.Connection.UpdateRange(products));
            Assert.Equal(8, await _fixture.Connection.UpsertRangeAsync([.. products, .. NewProducts($"{prefix}-NEW", 1)], cancellationToken: Ct));
            Assert.Equal(8, await CountAsync(prefix));
            Assert.Equal(7, await _fixture.Connection.CountAsync<UpsertProduct>(x => x.Sku.StartsWith(prefix) && x.Stock >= 100, cancellationToken: Ct));
        }

        [Fact]
        public void EachRow_IsPreparedWhenItIsTimeToWriteIt()
        {
            using SqliteConnection connection = new("Data Source=:memory:");
            List<int> prepared = [];
            CountedRow.Prepared = 0;

            connection.Open();
            connection.CreateFunction("note_insert", () =>
            {
                prepared.Add(CountedRow.Prepared);
                return prepared.Count;
            });
            connection.Execute("""
                CREATE TABLE "CountedRow" ("Id" INTEGER PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TRIGGER "CountedRowInsert" AFTER INSERT ON "CountedRow" BEGIN SELECT note_insert(); END;
                """);

            Assert.Equal(5, connection.InsertRange(Enumerable.Range(1, 5).Select(x => new CountedRow { Id = x, Name = $"name {x}" })));
            Assert.Equal([1, 2, 3, 4, 5], prepared);
        }

        [Fact]
        public void TheCommandsOfAWrite_AreOnePerEntity()
        {
            UpsertProduct[] products = NewProducts("COMMANDS", 5);

            foreach (IReadOnlyList<DbCommandInfo> commands in new[]
            {
                _fixture.Connection.UpdateRangeCommands(products),
                _fixture.Connection.InsertRangeCommands(products),
                _fixture.Connection.InsertRangeCommands(products, populateIds: true),
                _fixture.Connection.UpsertRangeCommands(products),
                _fixture.Connection.UpsertRangeCommands(products, populateIds: true)
            })
            {
                Assert.Equal(5, commands.Count);
                Assert.All(commands, x => Assert.Same(commands[0].Sql, x.Sql));
                Assert.Equal(products.Select(x => x.Name), commands.Select(x => x.Parameters!.Get<string>("Name")));
            }
        }

        [Fact]
        public async Task MoreIdsThanTheParametersOfACommand_AreSplit_AlsoWithoutABatchSize()
        {
            Widget[] widgets = [.. Enumerable.Range(1_000_000, 3).Select(x => new Widget { Id = x, Name = "many" })];
            int[] ids = [.. Enumerable.Range(1_000_000 - 33_000, 33_003)];
            await _fixture.Connection.InsertRangeAsync(widgets, cancellationToken: Ct);

            Assert.Equal([32_766, 237], _fixture.Connection.GetByIdRangeCommands<Widget>(ids, 0).Select(x => x.Parameters!.Get<Array>("IdArray_0_").Length));
            Assert.Equal([32_766, 237], _fixture.Connection.DeleteRangeCommands<Widget, int>(ids, 50_000).Select(x => x.Parameters!.Get<Array>("IdArray_0_").Length));
            Assert.Equal(3, (await _fixture.Connection.GetByIdRangeAsync<Widget>(ids, 0, cancellationToken: Ct)).Count);
            Assert.Equal(3, await _fixture.Connection.DeleteRangeAsync<Widget>(ids, 0, cancellationToken: Ct));
        }

        [Fact]
        public async Task AnUpsertOnAGeneratedKey_FindsTheRowWithoutReadingTheTable()
        {
            DbCommandInfo command = _fixture.Connection.UpsertCommand(new GeneratedIntRow { Id = 5, Name = "plan" });

            foreach (string statement in command.Sql.Split(";", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                IEnumerable<dynamic> plan = await _fixture.Connection.QueryAsync(new CommandDefinition($"EXPLAIN QUERY PLAN {statement}", command.Parameters, cancellationToken: Ct));
                Assert.Contains(plan, x => ((string)x.detail).StartsWith("SEARCH GeneratedInt USING INTEGER PRIMARY KEY"));
                Assert.DoesNotContain(plan, x => ((string)x.detail).StartsWith("SCAN GeneratedInt"));
            }
        }

        [Fact]
        public async Task DecimalColumns_WithWholeAndFractionalValues_AreComparedAndReadAsNumbers()
        {
            PriceRow[] rows = [new() { Id = 1, Price = 10m, Discount = 2.5m }, new() { Id = 2, Price = 12.5m }, new() { Id = 3, Price = 9m, Discount = 1m }];
            decimal[] prices = [9m, 12.5m];

            await _fixture.Connection.InsertRangeAsync(rows, cancellationToken: Ct);

            Assert.Equivalent(rows, await _fixture.Connection.GetAllAsync<PriceRow>(sortDescriptors: [new(x => x.Id)], cancellationToken: Ct));
            Assert.Equal([3, 1, 2], (await _fixture.Connection.GetAllAsync<PriceRow>(sortDescriptors: [new(x => x.Price)], cancellationToken: Ct)).Select(x => x.Id));
            Assert.Equal(2, (await _fixture.Connection.GetSingleAsync<PriceRow>(x => x.Price > 10m, cancellationToken: Ct)).Id);
            Assert.Equal(1, (await _fixture.Connection.GetSingleAsync<PriceRow>(x => x.Price == 10m, cancellationToken: Ct)).Id);
            Assert.Equal(2, await _fixture.Connection.CountAsync<PriceRow>(x => prices.Contains(x.Price), cancellationToken: Ct));
            Assert.Equal(31.5m, await _fixture.Connection.SumAsync<PriceRow>(x => x.Price, cancellationToken: Ct));
            Assert.Equal(10.5m, await _fixture.Connection.AvgAsync<PriceRow>(x => x.Price, cancellationToken: Ct));
            Assert.Equal(12.5m, await _fixture.Connection.MaxAsync<PriceRow, decimal>(x => x.Price, cancellationToken: Ct));
        }
    }
}
