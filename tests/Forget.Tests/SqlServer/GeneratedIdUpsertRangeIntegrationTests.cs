using Dapper;
using Forget.Core.Models;
using Forget.SqlServer.Extensions;
using Microsoft.Data.SqlClient;
using System.Data;


namespace Forget.Tests.SqlServer
{
    /// <summary>
    /// <c>UpsertRange</c> with <c>populateIds</c> sets on every entity the key of its row, whether the row was inserted or
    /// updated. Every test compares the entities with the rows read by their unique names, so an id that belongs to another row
    /// fails.
    /// </summary>
    [Collection(SqlServerCollection.Name)]
    public class GeneratedIdUpsertRangeIntegrationTests
    {
        private readonly SqlServerFixture _fixture;

        public GeneratedIdUpsertRangeIntegrationTests(SqlServerFixture fixture)
        {
            _fixture = fixture;
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static string NewName() => Guid.NewGuid().ToString("N");

        /// <summary>Products with no id. The second one, the fourth one and so on have a row already, inserted in another order.</summary>
        private async Task<UpsertProduct[]> NewProductsAsync(int count)
        {
            UpsertProduct[] products = [.. Enumerable.Range(0, count).Select(x => new UpsertProduct { Sku = NewName(), Name = $"new {x}", Stock = x + 1 })];
            await _fixture.Connection.InsertRangeAsync(products.Where((_, i) => i % 2 == 1).Select(x => new UpsertProduct { Sku = x.Sku, Name = "old" }).OrderBy(x => x.Sku), cancellationToken: Ct);

            return products;
        }

        private async Task AssertSavedAsync(IEnumerable<UpsertProduct> products)
        {
            Dictionary<string, UpsertProduct> savedBySku = (await _fixture.Connection.GetAllAsync<UpsertProduct>(cancellationToken: Ct)).ToDictionary(x => x.Sku);

            Assert.All(products, x =>
            {
                UpsertProduct saved = savedBySku[x.Sku];
                Assert.Equal((saved.Id, saved.Name, saved.Stock), (x.Id, x.Name, x.Stock));
            });
        }

        [Fact]
        public async Task UpsertRange_SetsTheIdOfTheInsertedAndOfTheUpdatedRows()
        {
            UpsertProduct[] products = await NewProductsAsync(26);

            Assert.Equal(26, _fixture.Connection.UpsertRange(products, true, 10));
            await AssertSavedAsync(products);
        }

        [Theory]
        [InlineData(1, 500)]
        [InlineData(2, 500)]
        [InlineData(26, 10)]
        [InlineData(26, 1)]
        [InlineData(1_200, 500)]
        [InlineData(1_200, 0)]
        public async Task UpsertRangeAsync_SetsTheIdOfTheInsertedAndOfTheUpdatedRows(int count, int batchSize)
        {
            UpsertProduct[] products = await NewProductsAsync(count);

            Assert.Equal(count, await _fixture.Connection.UpsertRangeAsync(products, true, batchSize, cancellationToken: Ct));
            await AssertSavedAsync(products);
        }

        [Fact]
        public async Task UpsertRangeAsync_WhenEveryRowIsNew_OrExists_OrDoesNotChange_SetsTheIds()
        {
            UpsertProduct[] products = [.. Enumerable.Range(0, 30).Select(x => new UpsertProduct { Sku = NewName(), Name = "first", Stock = x })];
            UpsertProduct[] same = [.. products.OrderByDescending(x => x.Stock).Select(x => new UpsertProduct { Sku = x.Sku, Name = "first", Stock = x.Stock })];
            UpsertProduct[] changed = [.. products.OrderBy(x => x.Sku).Select(x => new UpsertProduct { Id = -5, Sku = x.Sku, Name = "second", Stock = x.Stock })];

            Assert.Equal(30, await _fixture.Connection.UpsertRangeAsync(products, true, 20, cancellationToken: Ct));
            await AssertSavedAsync(products);

            Assert.Equal(30, await _fixture.Connection.UpsertRangeAsync(same, true, 20, cancellationToken: Ct));
            await AssertSavedAsync(same);

            Assert.Equal(30, await _fixture.Connection.UpsertRangeAsync(changed, true, 20, cancellationToken: Ct));
            await AssertSavedAsync(changed);
            Assert.Equal(products.OrderBy(x => x.Sku).Select(x => x.Id), changed.Select(x => x.Id));
        }

        [Fact]
        public async Task UpsertRangeAsync_AffectsTheSameRowsAsWithoutPopulateIds()
        {
            UpsertProduct[] products = await NewProductsAsync(20);
            UpsertProduct[] others = await NewProductsAsync(20);

            int rows = await _fixture.Connection.UpsertRangeAsync(others, false, 8, cancellationToken: Ct);

            Assert.Equal(rows, await _fixture.Connection.UpsertRangeAsync(products, true, 8, cancellationToken: Ct));
            Assert.All(others, x => Assert.Equal(0, x.Id));
        }

        [Fact]
        public async Task UpsertRangeAsync_FromManyConnectionsAtOnce_SetsTheIds()
        {
            UpsertProduct[][] products = [await NewProductsAsync(200), await NewProductsAsync(200), await NewProductsAsync(200), await NewProductsAsync(200)];

            await Parallel.ForEachAsync(products, Ct, async (x, token) =>
            {
                await using SqlConnection connection = new(_fixture.ConnectionString);

                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        await connection.UpsertRangeAsync(x, true, 50, cancellationToken: token);
                        break;
                    }
                    catch (SqlException) when (attempt < 10)
                    {
                        Assert.All(x, y => Assert.Equal(0, y.Id));
                    }
                }
            });

            await AssertSavedAsync(products.SelectMany(x => x));
        }

        [Fact]
        public async Task UpsertRangeAsync_OfAQuery_ReadsItOnceAndSetsTheIdsOfThoseEntities()
        {
            List<UpsertProduct> created = [];
            UpsertProduct[] products = await NewProductsAsync(5);

            IEnumerable<UpsertProduct> query = products.Select(x =>
            {
                UpsertProduct product = new() { Sku = x.Sku, Name = x.Name, Stock = x.Stock };
                created.Add(product);

                return product;
            });

            await _fixture.Connection.UpsertRangeAsync(query, true, 2, cancellationToken: Ct);

            Assert.Equal(5, created.Count);
            await AssertSavedAsync(created);
        }

        [Fact]
        public async Task UpsertRangeAsync_OfNoEntities_WritesNothing()
        {
            Assert.Equal(0, await _fixture.Connection.UpsertRangeAsync(Array.Empty<UpsertProduct>(), populateIds: true, cancellationToken: Ct));
            await Assert.ThrowsAsync<ArgumentNullException>(() => _fixture.Connection.UpsertRangeAsync<UpsertProduct>(null!, populateIds: true, cancellationToken: Ct));
            await Assert.ThrowsAsync<ArgumentNullException>(() => _fixture.Connection.UpsertRangeAsync<UpsertProduct>(null!, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertRangeAsync_OnAClosedConnection_SetsTheIdsAndClosesTheConnection()
        {
            await using SqlConnection connection = new(_fixture.ConnectionString);
            UpsertProduct[] products = await NewProductsAsync(5);

            await connection.UpsertRangeAsync(products, true, 2, cancellationToken: Ct);

            Assert.Equal(ConnectionState.Closed, connection.State);
            await AssertSavedAsync(products);
        }

        [Fact]
        public async Task UpsertRangeAsync_InATransaction_SetsTheIds_AndARollbackLeavesThem()
        {
            UpsertProduct[] products = await NewProductsAsync(6);
            await using SqlTransaction transaction = (SqlTransaction)await _fixture.Connection.BeginTransactionAsync(Ct);

            await _fixture.Connection.UpsertRangeAsync(products, true, 4, transaction, cancellationToken: Ct);

            foreach (UpsertProduct product in products)
                Assert.Equal(product.Id, (await _fixture.Connection.GetSingleAsync<UpsertProduct>(x => x.Sku == product.Sku, transaction, cancellationToken: Ct)).Id);

            await transaction.RollbackAsync(Ct);

            Assert.All(products, x => Assert.NotEqual(0, x.Id));
            Assert.Null(await _fixture.Connection.GetByIdAsync<UpsertProduct>(products[0].Id, cancellationToken: Ct));
            Assert.Equal("old", (await _fixture.Connection.GetByIdAsync<UpsertProduct>(products[1].Id, cancellationToken: Ct))!.Name);
        }

        [Fact]
        public async Task UpsertRangeAsync_ThatFailsInALaterCommand_WritesNothingAndLeavesTheIdsAsTheyAre()
        {
            UpsertProduct[] products = await NewProductsAsync(6);
            products[5].Name = null!;
            string inserted = products[0].Sku;
            string updated = products[1].Sku;

            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => _fixture.Connection.UpsertRangeAsync(products, true, 2, cancellationToken: Ct));

            Assert.All(products, x => Assert.Equal(0, x.Id));
            Assert.Equal(0, await _fixture.Connection.CountAsync<UpsertProduct>(x => x.Sku == inserted, cancellationToken: Ct));
            Assert.Equal("old", (await _fixture.Connection.GetSingleAsync<UpsertProduct>(x => x.Sku == updated, cancellationToken: Ct)).Name);
        }

        [Fact]
        public async Task UpsertRangeAsync_WithTheSameKeyTwice_SetsTheSameIdOnBoth_OrFailsIfTheRowIsNew()
        {
            UpsertProduct[] products = await NewProductsAsync(2);
            UpsertProduct[] updated = [products[1], new() { Sku = products[1].Sku, Name = "last", Stock = 9 }];
            UpsertProduct[] inserted = [products[0], new() { Sku = products[0].Sku, Name = "last", Stock = 9 }];

            await _fixture.Connection.UpsertRangeAsync(updated, populateIds: true, cancellationToken: Ct);
            await Assert.ThrowsAsync<SqlException>(() => _fixture.Connection.UpsertRangeAsync(inserted, populateIds: true, cancellationToken: Ct));

            int id = (await _fixture.Connection.GetSingleAsync<UpsertProduct>(x => x.Sku == updated[0].Sku, cancellationToken: Ct)).Id;
            Assert.All(updated, x => Assert.Equal(id, x.Id));
            Assert.All(inserted, x => Assert.Equal(0, x.Id));
        }

        [Fact]
        public async Task UpsertRangeAsync_WithoutAnUpsertKey_UpdatesTheRowsWithThatId_AndSetsTheIdOfTheOthers()
        {
            GeneratedLongRow[] existing = [new() { Name = NewName() }, new() { Name = NewName() }];
            await _fixture.Connection.InsertRangeAsync(existing, populateIds: true, cancellationToken: Ct);
            long[] ids = [.. existing.Select(x => x.Uid)];
            existing[0].Name = NewName();
            GeneratedLongRow[] rows = [new() { Name = NewName() }, existing[1], new() { Uid = -1, Name = NewName() }, new() { Name = NewName() }, existing[0], new() { Uid = -2, Name = NewName() }, new() { Name = NewName() }];

            Assert.Equal(7, await _fixture.Connection.UpsertRangeAsync(rows, true, 5, cancellationToken: Ct));

            Assert.Equal(ids, existing.Select(x => x.Uid));
            Assert.All(rows, x => Assert.True(x.Uid >= 5_000_000_000));
            Assert.All(rows, x => Assert.Equal(_fixture.Connection.GetSingle<GeneratedLongRow>(y => y.Name == x.Name).Uid, x.Uid));
        }

        [Fact]
        public async Task UpsertRangeAsync_ConvertsTheIdsToTheTypeOfTheProperty()
        {
            GeneratedNullableRow[] nullable = [new() { Name = NewName() }, new() { Name = NewName() }];
            GeneratedDecimalRow[] number = [new() { Name = NewName() }, new() { Name = NewName() }];
            GeneratedInheritedRow[] inherited = [new() { Name = NewName() }, new() { Name = NewName() }];

            for (int i = 0; i < 2; i++)
            {
                Assert.Equal(2, await _fixture.Connection.UpsertRangeAsync(nullable, populateIds: true, cancellationToken: Ct));
                Assert.Equal(2, await _fixture.Connection.UpsertRangeAsync(number, populateIds: true, cancellationToken: Ct));
                Assert.Equal(2, await _fixture.Connection.UpsertRangeAsync(inherited, populateIds: true, cancellationToken: Ct));

                Assert.All(nullable, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedIntRow>(x.Id!.Value)!.Name));
                Assert.All(number, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedIntRow>((int)x.Id)!.Name));
                Assert.All(inherited, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedIntRow>(x.Id)!.Name));
            }
        }

        [Fact]
        public async Task UpsertRangeAsync_WithNullsAndValuesOfEveryType_WritesEachRowAsItIs()
        {
            static GeneratedTypesRow NewRow(int number) => new()
            {
                Number = number % 2 == 0 ? null : number,
                Price = number % 3 == 0 ? null : number + 0.25m,
                Moment = number % 4 == 0 ? null : new DateTime(2026, 12, 28, 10, 20, number, DateTimeKind.Unspecified),
                Flag = number % 5 == 0 ? null : number % 2 == 0,
                Data = number % 2 == 0 ? null : [(byte)number, 2, 3],
                Note = number % 3 == 0 ? null : $"note {number}"
            };

            GeneratedTypesRow[] rows = [.. Enumerable.Range(0, 12).Select(NewRow)];
            await _fixture.Connection.UpsertRangeAsync(rows, true, 5, cancellationToken: Ct);

            foreach (GeneratedTypesRow row in rows)
                Assert.Equivalent(row, await _fixture.Connection.GetByIdAsync<GeneratedTypesRow>(row.Id, cancellationToken: Ct));

            GeneratedTypesRow[] changed = [.. rows.SelectMany((x, i) => new[] { NewRow(i + 1), NewRow(i + 20) })];

            for (int i = 0; i < rows.Length; i++)
                changed[i * 2].Id = rows[i].Id;

            await _fixture.Connection.UpsertRangeAsync(changed, true, 5, cancellationToken: Ct);

            Assert.Equal(rows.Select(x => x.Id), changed.Where((_, i) => i % 2 == 0).Select(x => x.Id));
            Assert.Equal(24, changed.Select(x => x.Id).Distinct().Count());

            foreach (GeneratedTypesRow row in changed)
                Assert.Equivalent(row, await _fixture.Connection.GetByIdAsync<GeneratedTypesRow>(row.Id, cancellationToken: Ct));
        }

        [Fact]
        public async Task Upsert_WithAnUpsertKeyTheDatabaseGenerates_SetsTheIds()
        {
            GeneratedPublicIdRow[] rows = [.. Enumerable.Range(0, 6).Select(x => new GeneratedPublicIdRow { Name = NewName(), Stock = x })];
            Assert.Equal(6, await _fixture.Connection.UpsertRangeAsync(rows, true, 4, cancellationToken: Ct));

            GeneratedPublicIdRow[] saved = [.. rows.Select(x => _fixture.Connection.GetSingle<GeneratedPublicIdRow>(y => y.Name == x.Name))];
            Assert.Equal(saved.Select(x => x.Id), rows.Select(x => x.Id));

            GeneratedPublicIdRow single = new() { PublicId = saved[2].PublicId, Name = saved[2].Name, Stock = 50 };
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(single, cancellationToken: Ct));
            Assert.Equal(saved[2].Id, single.Id);
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(single, cancellationToken: Ct));
            Assert.Equal(saved[2].Id, single.Id);

            GeneratedPublicIdRow[] mixed =
            [
                new() { Name = NewName() },
                new() { PublicId = saved[4].PublicId, Name = saved[4].Name, Stock = 60 },
                new() { PublicId = Guid.NewGuid(), Name = NewName() },
                new() { PublicId = saved[1].PublicId, Name = saved[1].Name, Stock = saved[1].Stock },
                new() { Name = NewName() }
            ];

            Assert.Equal(5, await _fixture.Connection.UpsertRangeAsync(mixed, populateIds: true, cancellationToken: Ct));
            Assert.Equal([saved[4].Id, saved[1].Id], [mixed[1].Id, mixed[3].Id]);
            Assert.All(mixed, x =>
            {
                GeneratedPublicIdRow row = _fixture.Connection.GetSingle<GeneratedPublicIdRow>(y => y.Name == x.Name);
                Assert.Equal((row.Id, row.Stock), (x.Id, x.Stock));
            });
        }

        [Fact]
        public async Task UpsertRangeAsync_WithAKeyThatCannotBeSet_FailsBeforeWriting()
        {
            GeneratedReadOnlyRow[] readOnly = [new() { Name = NewName() }];
            Widget[] notGenerated = [new() { Id = 987_655, Name = NewName() }];
            string name = readOnly[0].Name;

            await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.Connection.UpsertRangeAsync(readOnly, populateIds: true, cancellationToken: Ct));
            await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.Connection.UpsertRangeAsync(notGenerated, populateIds: true, cancellationToken: Ct));

            Assert.Equal(0, await _fixture.Connection.CountAsync<GeneratedIntRow>(x => x.Name == name, cancellationToken: Ct));
            Assert.Null(await _fixture.Connection.GetByIdAsync<Widget>(987_655, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertRangeCommands_ExecutedByHand_WriteTheRows()
        {
            UpsertProduct[] products = await NewProductsAsync(5);

            foreach (DbCommandInfo command in _fixture.Connection.UpsertRangeCommands(products, true, 2))
                await _fixture.Connection.ExecuteAsync(new CommandDefinition(command.Sql, command.Parameters, cancellationToken: Ct));

            foreach (UpsertProduct product in products)
                Assert.Equal(product.Name, (await _fixture.Connection.GetSingleAsync<UpsertProduct>(x => x.Sku == product.Sku, cancellationToken: Ct)).Name);
        }

        [Fact]
        public async Task UpsertRangeAsync_WithAKeyThatIsNotANumber_SetsTheIds()
        {
            GeneratedPublicKeyRow[] existing = [new() { Name = NewName() }, new() { Name = NewName() }];
            await _fixture.Connection.InsertRangeAsync(existing, populateIds: true, cancellationToken: Ct);
            GeneratedPublicKeyRow[] rows = [new() { Name = NewName(), Stock = 1 }, new() { Name = existing[1].Name, Stock = 2 }, new() { Name = existing[0].Name, Stock = 3 }, new() { Name = NewName(), Stock = 4 }];

            Assert.Equal(4, await _fixture.Connection.UpsertRangeAsync(rows, true, 3, cancellationToken: Ct));

            Assert.Equal([existing[1].PublicId, existing[0].PublicId], [rows[1].PublicId, rows[2].PublicId]);
            Assert.All(rows, x =>
            {
                GeneratedPublicKeyRow saved = _fixture.Connection.GetSingle<GeneratedPublicKeyRow>(y => y.Name == x.Name);
                Assert.Equal((saved.PublicId, saved.Stock), (x.PublicId, x.Stock));
            });
        }

        [Fact]
        public async Task UpsertRangeAsync_WithAGuidOrTextKeyAndNoUpsertKey_SetsTheIds()
        {
            GeneratedGuidRow[] guid = [new() { Name = NewName() }, new() { Name = NewName() }, new() { Name = NewName() }];
            GeneratedTextRow[] text = [new() { Name = NewName() }, new() { Name = NewName() }, new() { Name = NewName() }];

            for (int i = 0; i < 2; i++)
            {
                Assert.Equal(3, await _fixture.Connection.UpsertRangeAsync(guid, true, 2, cancellationToken: Ct));
                Assert.Equal(3, await _fixture.Connection.UpsertRangeAsync(text, true, 2, cancellationToken: Ct));

                Assert.All(guid, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedGuidRow>(x.Id)!.Name));
                Assert.All(text, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedTextRow>(x.Id)!.Name));

                guid[1].Name = NewName();
                text[2].Name = NewName();
            }
        }

        [Fact]
        public async Task UpsertRangeAsync_WithAnIdentityThatDecreasesAndRowsStoredInAnotherOrder_SetsTheIds()
        {
            GeneratedDescendingRow[] rows = [.. Enumerable.Range(0, 300).Select(x => new GeneratedDescendingRow { Name = NewName() })];
            await _fixture.Connection.InsertRangeAsync(rows.Take(100), populateIds: true, cancellationToken: Ct);

            foreach (GeneratedDescendingRow row in rows.Take(50))
                row.Name = NewName();

            GeneratedDescendingRow[] mixed = [.. rows.OrderBy(x => x.Name)];
            Assert.Equal(300, await _fixture.Connection.UpsertRangeAsync(mixed, true, 120, cancellationToken: Ct));

            Dictionary<string, int> idsByName = (await _fixture.Connection.GetAllAsync<GeneratedDescendingRow>(cancellationToken: Ct)).ToDictionary(x => x.Name, x => x.Id);
            Assert.All(rows, x => Assert.Equal(idsByName[x.Name], x.Id));
        }

        [Fact]
        public async Task UpsertRangeAsync_WithAKeyFromASequence_FailsForANewRow_AndSetsTheIdsOfTheOthers()
        {
            GeneratedSequenceByNameRow[] rows = [new() { Name = NewName(), Stock = 1 }, new() { Name = NewName(), Stock = 1 }];
            string name = rows[0].Name;

            await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.Connection.UpsertRangeAsync(rows, populateIds: true, cancellationToken: Ct));
            Assert.All(rows, x => Assert.Equal(0, x.Id));
            Assert.Equal(0, await _fixture.Connection.CountAsync<GeneratedSequenceByNameRow>(x => x.Name == name, cancellationToken: Ct));

            await _fixture.Connection.UpsertRangeAsync(rows, cancellationToken: Ct);
            Assert.Equal(2, await _fixture.Connection.UpsertRangeAsync(rows, populateIds: true, cancellationToken: Ct));
            Assert.All(rows, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedSequenceByNameRow>(x.Id)!.Name));
        }

        [Fact]
        public async Task UpsertRangeAsync_WithTriggersThatWriteAndSelect_SetsTheIds()
        {
            GeneratedAuditedRow[] number = [new() { Name = NewName() }, new() { Name = NewName() }, new() { Name = NewName() }];
            GeneratedGuidAuditedRow[] guid = [new() { Name = NewName() }, new() { Name = NewName() }, new() { Name = NewName() }];

            await _fixture.Connection.UpsertRangeAsync(number, populateIds: true, cancellationToken: Ct);
            await _fixture.Connection.UpsertRangeAsync(guid, populateIds: true, cancellationToken: Ct);

            Assert.All(number, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedAuditedRow>(x.Id)!.Name));
            Assert.All(guid, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedGuidAuditedRow>(x.Id)!.Name));
        }

        [Fact]
        public async Task UpsertRangeAsync_WithAnInsteadOfTrigger_FailsAndWritesNothing()
        {
            GeneratedInsteadRow[] rows = [new() { Name = NewName() }, new() { Name = NewName() }];
            string name = rows[0].Name;

            await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.Connection.UpsertRangeAsync(rows, populateIds: true, cancellationToken: Ct));

            Assert.All(rows, x => Assert.Equal(0, x.Id));
            Assert.Equal(0, await _fixture.Connection.CountAsync<GeneratedInsteadRow>(x => x.Name == name, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertRangeAsync_OnAKeyThatIsNotUnique_SetsOnEveryNewRowItsOwnId()
        {
            string note = NewName();
            GeneratedByNoteRow[] rows = [new() { Note = note, Number = 1 }, new() { Note = NewName(), Number = 2 }, new() { Note = note, Number = 3 }];

            Assert.Equal(3, await _fixture.Connection.UpsertRangeAsync(rows, populateIds: true, cancellationToken: Ct));
            Assert.All(rows, x => Assert.Equal(x.Number, _fixture.Connection.GetById<GeneratedTypesRow>(x.Id)!.Number));
        }

        [Fact]
        public async Task UpsertRangeAsync_OnAKeyThatTheColumnRounds_SetsTheIdsOfTheNewRows()
        {
            GeneratedByPriceRow[] rows = [.. Enumerable.Range(0, 5).Select(x => new GeneratedByPriceRow { Price = Random.Shared.Next(1_000_000) + 0.126m, Note = NewName() })];

            Assert.Equal(5, await _fixture.Connection.UpsertRangeAsync(rows, populateIds: true, cancellationToken: Ct));
            Assert.All(rows, x => Assert.Equal(x.Note, _fixture.Connection.GetById<GeneratedTypesRow>(x.Id)!.Note));
        }

        [Fact]
        public async Task UpsertRangeAsync_WithoutTheRightToReadTheTable_Fails()
        {
            await using SqlConnection connection = new(_fixture.ConnectionString);
            await connection.OpenAsync(Ct);
            await connection.ExecuteAsync("EXECUTE AS USER = 'insert_only'");

            await Assert.ThrowsAsync<SqlException>(() => connection.UpsertRangeAsync([new GeneratedIntRow { Name = NewName() }], populateIds: true, cancellationToken: Ct));
            await Assert.ThrowsAsync<SqlException>(() => connection.UpsertRangeAsync([new GeneratedIntRow { Name = NewName() }], cancellationToken: Ct));

            await connection.ExecuteAsync("REVERT");
        }

        [Fact]
        public async Task UpsertRangeAsync_WithMoreParametersThanACommandCanHave_SplitsTheRows()
        {
            UpsertProduct[] products = await NewProductsAsync(1_200);

            Assert.Equal([524 * 4, 524 * 4, 152 * 4], _fixture.Connection.UpsertRangeCommands(products, true, 0).Select(x => x.Parameters!.ParameterNames.Count()));
            Assert.Equal(1_200, await _fixture.Connection.UpsertRangeAsync(products, true, 0, cancellationToken: Ct));
            await AssertSavedAsync(products);
        }
    }
}
