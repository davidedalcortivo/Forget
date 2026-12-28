using Dapper;
using Forget.Core.Models;
using Forget.SqlServer.Extensions;
using Microsoft.Data.SqlClient;


namespace Forget.Tests.SqlServer
{
    /// <summary>
    /// <c>Upsert</c> with a key the database generates. With a natural key (<c>[UpsertKey]</c>) the entity gets the id of the row
    /// that was inserted or updated. Without one, the row is matched by its id: a row that exists must be updated, never
    /// inserted a second time.
    /// </summary>
    [Collection(SqlServerCollection.Name)]
    public class GeneratedIdUpsertIntegrationTests
    {
        private readonly SqlServerFixture _fixture;

        static GeneratedIdUpsertIntegrationTests()
        {
            SqlMapper.AddTypeHandler(new GeneratedTokenHandler());
        }

        public GeneratedIdUpsertIntegrationTests(SqlServerFixture fixture)
        {
            _fixture = fixture;
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static string NewName() => Guid.NewGuid().ToString("N");

        private Task<UpsertProduct> ReadAsync(string sku) => _fixture.Connection.GetSingleAsync<UpsertProduct>(x => x.Sku == sku, cancellationToken: Ct);

        [Fact]
        public async Task UpsertAsync_OnANaturalKey_SetsTheIdOfTheInsertedAndOfTheUpdatedRow()
        {
            UpsertProduct inserted = new() { Sku = NewName(), Name = "first", Stock = 1 };
            UpsertProduct updated = new() { Sku = inserted.Sku, Name = "second", Stock = 2 };

            Assert.Equal(1, await _fixture.Connection.UpsertAsync(inserted, cancellationToken: Ct));
            await _fixture.Connection.InsertAsync(new GeneratedIntRow { Name = NewName() }, cancellationToken: Ct);
            await _fixture.Connection.UpsertAsync(new UpsertProduct { Sku = NewName(), Name = "other" }, cancellationToken: Ct);
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(updated, cancellationToken: Ct));

            UpsertProduct row = await ReadAsync(inserted.Sku);
            Assert.NotEqual(0, row.Id);
            Assert.Equal(row.Id, inserted.Id);
            Assert.Equal(row.Id, updated.Id);
            Assert.Equal("second", row.Name);
            Assert.Equal(2, row.Stock);
        }

        [Fact]
        public void Upsert_SetsTheId_AlsoWhenNothingChanges()
        {
            UpsertProduct first = new() { Sku = NewName(), Name = "same", Stock = 1 };
            UpsertProduct second = new() { Sku = first.Sku, Name = "same", Stock = 1 };

            Assert.Equal(1, _fixture.Connection.Upsert(first));
            Assert.Equal(1, _fixture.Connection.Upsert(second));

            Assert.NotEqual(0, first.Id);
            Assert.Equal(first.Id, second.Id);
            Assert.Equal(first.Id, _fixture.Connection.GetSingle<UpsertProduct>(x => x.Sku == first.Sku).Id);
        }

        [Fact]
        public async Task UpsertAsync_OnAClosedConnection_SetsTheIdAndClosesTheConnection()
        {
            await using SqlConnection connection = new(_fixture.ConnectionString);
            UpsertProduct product = new() { Sku = NewName(), Name = "closed" };

            Assert.Equal(1, await connection.UpsertAsync(product, cancellationToken: Ct));
            Assert.Equal(System.Data.ConnectionState.Closed, connection.State);
            Assert.Equal((await ReadAsync(product.Sku)).Id, product.Id);
        }

        [Fact]
        public async Task UpsertAsync_InATransaction_SetsTheId()
        {
            await using SqlTransaction transaction = (SqlTransaction)await _fixture.Connection.BeginTransactionAsync(Ct);
            UpsertProduct product = new() { Sku = NewName(), Name = "transaction" };

            await _fixture.Connection.UpsertAsync(product, transaction, cancellationToken: Ct);
            Assert.Equal((await _fixture.Connection.GetSingleAsync<UpsertProduct>(x => x.Sku == product.Sku, transaction, cancellationToken: Ct)).Id, product.Id);

            await transaction.RollbackAsync(Ct);
            Assert.Equal(0, await _fixture.Connection.CountAsync<UpsertProduct>(x => x.Sku == product.Sku, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertAsync_WithoutAnUpsertKey_UpdatesTheRowWithThatId()
        {
            GeneratedIntRow row = new() { Name = NewName() };
            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);
            int id = row.Id;
            string oldName = row.Name;
            row.Name = NewName();

            Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
            Assert.Equal(id, row.Id);
            Assert.Equal(row.Name, (await _fixture.Connection.GetByIdAsync<GeneratedIntRow>(id, cancellationToken: Ct))!.Name);
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedIntRow>(x => x.Name == row.Name || x.Name == oldName, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertAsync_WithoutAnUpsertKey_OnARowThatDoesNotChange_DoesNotInsertIt()
        {
            GeneratedLongRow row = new() { Name = NewName() };
            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);
            long id = row.Uid;

            Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
            Assert.Equal(id, row.Uid);
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedLongRow>(x => x.Name == row.Name, cancellationToken: Ct));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-7)]
        public async Task UpsertAsync_WithoutAnUpsertKey_InsertsARowWhoseIdDoesNotExist_AndSetsTheGeneratedOne(int id)
        {
            GeneratedIntRow row = new() { Id = id, Name = NewName() };

            Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
            Assert.NotEqual(id, row.Id);
            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct)).Id, row.Id);
        }

        [Fact]
        public async Task UpsertAsync_ThatFails_LeavesTheIdAsItIs()
        {
            GeneratedIntRow row = new() { Name = NewName() };
            GeneratedIntRow duplicate = new() { Id = -5, Name = row.Name };
            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);

            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => _fixture.Connection.UpsertAsync(duplicate, cancellationToken: Ct));
            Assert.Equal(-5, duplicate.Id);
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertAsync_LeavesAnIdWithoutASetterAsItIs()
        {
            GeneratedReadOnlyRow row = new() { Name = NewName() };

            Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
            Assert.Equal(0, row.Id);
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertRangeAsync_WithoutAnUpsertKey_UpdatesTheRowsThatExistAndInsertsTheOthers()
        {
            string prefix = NewName()[..20];
            GeneratedLongRow[] existing = [new() { Name = $"{prefix}-a" }, new() { Name = $"{prefix}-b" }];

            foreach (GeneratedLongRow row in existing)
                await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);

            existing[0].Name = $"{prefix}-c";
            GeneratedLongRow[] rows = [existing[0], new() { Name = $"{prefix}-d" }, existing[1], new() { Name = $"{prefix}-e" }, new() { Uid = -1, Name = $"{prefix}-f" }];

            Assert.Equal(5, await _fixture.Connection.UpsertRangeAsync(rows, batchSize: 2, cancellationToken: Ct));

            IReadOnlyList<GeneratedLongRow> saved = await _fixture.Connection.GetAllAsync<GeneratedLongRow>(x => x.Name.StartsWith(prefix), sortDescriptors: [new(x => x.Name)], cancellationToken: Ct);
            Assert.Equal(["b", "c", "d", "e", "f"], saved.Select(x => x.Name[^1..]));
            Assert.Equal(existing[1].Uid, saved[0].Uid);
            Assert.Equal(existing[0].Uid, saved[1].Uid);
        }

        [Fact]
        public async Task UpsertAsync_WithoutAnUpsertKey_KeepsEveryTypeAndEveryNull()
        {
            GeneratedTypesRow empty = new() { Data = [9] };
            GeneratedTypesRow full = new() { Number = 5, Price = 12.34m, Moment = new DateTime(2026, 12, 28, 10, 20, 30, DateTimeKind.Unspecified), Flag = true, Data = [1, 2, 3], Note = "note" };

            foreach (GeneratedTypesRow row in new[] { empty, full })
            {
                Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
                Assert.Equivalent(row, await _fixture.Connection.GetByIdAsync<GeneratedTypesRow>(row.Id, cancellationToken: Ct));
            }

            (empty.Id, full.Id) = (full.Id, empty.Id);

            foreach (GeneratedTypesRow row in new[] { empty, full })
            {
                Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
                Assert.Equivalent(row, await _fixture.Connection.GetByIdAsync<GeneratedTypesRow>(row.Id, cancellationToken: Ct));
            }
        }

        [Fact]
        public async Task UpsertCommand_ExecutedByHand_WritesOneRow()
        {
            UpsertProduct product = new() { Sku = NewName(), Name = "by hand" };
            DbCommandInfo command = _fixture.Connection.UpsertCommand(product);

            Assert.Equal(1, await _fixture.Connection.ExecuteAsync(new CommandDefinition(command.Sql, command.Parameters, cancellationToken: Ct)));
            Assert.Equal(1, await _fixture.Connection.CountAsync<UpsertProduct>(x => x.Sku == product.Sku, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertAsync_WithAGuidKey_SetsTheId_AndUpdatesTheRowThatExists()
        {
            GeneratedGuidRow row = new() { Name = NewName() };
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
            GeneratedGuidRow saved = await _fixture.Connection.GetSingleAsync<GeneratedGuidRow>(x => x.Name == row.Name, cancellationToken: Ct);
            Assert.Equal(saved.Id, row.Id);

            saved.Name = NewName();
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(saved, cancellationToken: Ct));
            Assert.Equal(0, await _fixture.Connection.CountAsync<GeneratedGuidRow>(x => x.Name == row.Name, cancellationToken: Ct));
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedGuidRow>(x => x.Name == saved.Name, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertAsync_WithATextKey_SetsTheId_AndUpdatesTheRowThatExists()
        {
            GeneratedTextRow row = new() { Name = NewName() };
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
            GeneratedTextRow saved = await _fixture.Connection.GetSingleAsync<GeneratedTextRow>(x => x.Name == row.Name, cancellationToken: Ct);
            Assert.Equal(saved.Id, row.Id);

            saved.Name = NewName();
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(saved, cancellationToken: Ct));
            Assert.Equal(0, await _fixture.Connection.CountAsync<GeneratedTextRow>(x => x.Name == row.Name, cancellationToken: Ct));
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedTextRow>(x => x.Name == saved.Name, cancellationToken: Ct));
        }

        [Fact]
        public async Task UpsertAsync_SetsAnIdHandledByATypeHandler()
        {
            GeneratedTokenRow row = new() { Name = NewName() };

            Assert.Equal(1, await _fixture.Connection.UpsertAsync(row, cancellationToken: Ct));
            Assert.Equal(new GeneratedToken((await _fixture.Connection.GetSingleAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct)).Id), row.Id);
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertAndUpsertAsync_WithATriggerThatWritesAndSelects_SetTheIdOfTheRow()
        {
            GeneratedAuditedRow number = new() { Name = NewName() };
            GeneratedGuidAuditedRow guid = new() { Name = NewName() };
            GeneratedGuidAuditedRow inserted = new() { Name = NewName() };

            Assert.Equal(2, await _fixture.Connection.UpsertAsync(number, cancellationToken: Ct));
            Assert.Equal(2, await _fixture.Connection.UpsertAsync(guid, cancellationToken: Ct));
            Assert.Equal(2, await _fixture.Connection.InsertAsync(inserted, cancellationToken: Ct));

            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedAuditedRow>(x => x.Name == number.Name, cancellationToken: Ct)).Id, number.Id);
            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedGuidAuditedRow>(x => x.Name == guid.Name, cancellationToken: Ct)).Id, guid.Id);
            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedGuidAuditedRow>(x => x.Name == inserted.Name, cancellationToken: Ct)).Id, inserted.Id);
        }

        [Fact]
        public async Task UpsertAsync_WithAKeyFromASequence_SetsTheIdOnlyOfTheUpdatedRow()
        {
            GeneratedSequenceByNameRow inserted = new() { Name = NewName() };
            GeneratedSequenceByNameRow updated = new() { Name = inserted.Name, Stock = 3 };

            Assert.Equal(1, await _fixture.Connection.UpsertAsync(inserted, cancellationToken: Ct));
            Assert.Equal(1, await _fixture.Connection.UpsertAsync(updated, cancellationToken: Ct));

            Assert.Equal(0, inserted.Id);
            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedSequenceByNameRow>(x => x.Name == updated.Name, cancellationToken: Ct)).Id, updated.Id);
        }
    }
}
