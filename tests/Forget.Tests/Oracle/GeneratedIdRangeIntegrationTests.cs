using Dapper;
using Forget.Core.Models;
using Forget.Oracle.Extensions;
using Oracle.ManagedDataAccess.Client;
using System.Data;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// <c>InsertRange</c> with <c>populateIds</c> reads back the key the database generated for every row and sets it on the
    /// entity of that row. Every test looks the rows up by their unique names, so an id that belongs to another row fails.
    /// </summary>
    [Collection(OracleCollection.Name)]
    public class GeneratedIdRangeIntegrationTests
    {
        private readonly OracleFixture _fixture;

        public GeneratedIdRangeIntegrationTests(OracleFixture fixture)
        {
            _fixture = fixture;
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static string NewName() => Guid.NewGuid().ToString("N");

        private static GeneratedIntRow[] NewRows(int count) => [.. Enumerable.Range(0, count).Select(x => new GeneratedIntRow { Name = NewName() })];

        private async Task AssertIdsAsync(IEnumerable<GeneratedIntRow> rows)
        {
            Dictionary<string, int> idsByName = (await _fixture.Connection.GetAllAsync<GeneratedIntRow>(cancellationToken: Ct)).ToDictionary(x => x.Name, x => x.Id);

            Assert.All(rows, x => Assert.Equal(idsByName[x.Name], x.Id));
        }

        [Fact]
        public async Task InsertRange_SetsTheIdOfEveryEntity()
        {
            GeneratedIntRow[] rows = NewRows(25);

            Assert.Equal(25, _fixture.Connection.InsertRange(rows, true, 10));
            await AssertIdsAsync(rows);
        }

        [Theory]
        [InlineData(1, 500)]
        [InlineData(25, 10)]
        [InlineData(1_200, 500)]
        [InlineData(1_200, 0)]
        public async Task InsertRangeAsync_SetsTheIdOfEveryEntity(int count, int batchSize)
        {
            GeneratedIntRow[] rows = NewRows(count);

            Assert.Equal(count, await _fixture.Connection.InsertRangeAsync(rows, true, batchSize, cancellationToken: Ct));
            await AssertIdsAsync(rows);
        }

        [Fact]
        public async Task InsertRangeAsync_FromManyConnectionsAtOnce_SetsTheIdOfEveryEntity()
        {
            GeneratedIntRow[][] rows = [.. Enumerable.Range(0, 4).Select(x => NewRows(300))];

            await Parallel.ForEachAsync(rows, Ct, async (x, token) =>
            {
                await using OracleConnection connection = new(_fixture.ConnectionString);
                Assert.Equal(300, await connection.InsertRangeAsync(x, true, 100, cancellationToken: token));
            });

            await AssertIdsAsync(rows.SelectMany(x => x));
        }

        [Fact]
        public async Task InsertRangeAsync_WithoutPopulateIds_LeavesTheIdsAsTheyAre()
        {
            GeneratedIntRow[] rows = NewRows(3);

            Assert.Equal(3, await _fixture.Connection.InsertRangeAsync(rows, cancellationToken: Ct));
            Assert.All(rows, x => Assert.Equal(0, x.Id));
        }

        [Fact]
        public async Task InsertRangeAsync_OfAnyCollection_SetsTheIds()
        {
            GeneratedIntRow[] list = NewRows(5);
            GeneratedIntRow[] set = NewRows(5);
            GeneratedIntRow[] queue = NewRows(5);

            await _fixture.Connection.InsertRangeAsync(new List<GeneratedIntRow>(list), populateIds: true, cancellationToken: Ct);
            await _fixture.Connection.InsertRangeAsync(new HashSet<GeneratedIntRow>(set), populateIds: true, cancellationToken: Ct);
            await _fixture.Connection.InsertRangeAsync(new Queue<GeneratedIntRow>(queue), populateIds: true, cancellationToken: Ct);

            await AssertIdsAsync([.. list, .. set, .. queue]);
        }

        [Fact]
        public async Task InsertRangeAsync_OfAQuery_ReadsItOnceAndSetsTheIdsOfThoseEntities()
        {
            List<GeneratedIntRow> created = [];
            GeneratedIntRow[] list = NewRows(6);

            IEnumerable<GeneratedIntRow> query = Enumerable.Range(0, 5).Select(x =>
            {
                GeneratedIntRow row = new() { Name = NewName() };
                created.Add(row);

                return row;
            });

            Assert.Equal(5, await _fixture.Connection.InsertRangeAsync(query, true, 2, cancellationToken: Ct));
            Assert.Equal(3, await _fixture.Connection.InsertRangeAsync(list.Where((_, i) => i % 2 == 0), populateIds: true, cancellationToken: Ct));

            Assert.Equal(5, created.Count);
            await AssertIdsAsync([.. created, list[0], list[2], list[4]]);
            Assert.All([list[1], list[3], list[5]], x => Assert.Equal(0, x.Id));
        }

        [Fact]
        public async Task InsertRangeAsync_OfNoEntities_WritesNothing()
        {
            Assert.Equal(0, await _fixture.Connection.InsertRangeAsync(Array.Empty<GeneratedIntRow>(), populateIds: true, cancellationToken: Ct));
            await Assert.ThrowsAsync<ArgumentNullException>(() => _fixture.Connection.InsertRangeAsync<GeneratedIntRow>(null!, populateIds: true, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertRangeAsync_OnAClosedConnection_SetsTheIdsAndClosesTheConnection()
        {
            await using OracleConnection connection = new(_fixture.ConnectionString);
            GeneratedIntRow[] rows = NewRows(5);

            Assert.Equal(5, await connection.InsertRangeAsync(rows, true, 2, cancellationToken: Ct));
            Assert.Equal(ConnectionState.Closed, connection.State);
            await AssertIdsAsync(rows);
        }

        [Fact]
        public async Task InsertRangeAsync_InATransaction_SetsTheIds_AndARollbackLeavesThem()
        {
            await using OracleTransaction transaction = (OracleTransaction)await _fixture.Connection.BeginTransactionAsync(Ct);
            GeneratedIntRow[] rows = NewRows(5);

            Assert.Equal(5, await _fixture.Connection.InsertRangeAsync(rows, true, 2, transaction, cancellationToken: Ct));

            foreach (GeneratedIntRow row in rows)
                Assert.Equal(row.Id, (await _fixture.Connection.GetSingleAsync<GeneratedIntRow>(x => x.Name == row.Name, transaction, cancellationToken: Ct)).Id);

            await transaction.RollbackAsync(Ct);

            Assert.All(rows, x => Assert.NotEqual(0, x.Id));
            Assert.Null(await _fixture.Connection.GetByIdAsync<GeneratedIntRow>(rows[0].Id, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertRangeAsync_ThatFailsInALaterCommand_WritesNothingAndLeavesTheIdsAsTheyAre()
        {
            GeneratedIntRow[] rows = NewRows(6);
            rows[5].Name = rows[0].Name;

            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => _fixture.Connection.InsertRangeAsync(rows, true, 2, cancellationToken: Ct));

            string name = rows[0].Name;
            Assert.All(rows, x => Assert.Equal(0, x.Id));
            Assert.Equal(0, await _fixture.Connection.CountAsync<GeneratedIntRow>(x => x.Name == name, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertRangeAsync_ConvertsTheIdsToTheTypeOfTheProperty()
        {
            GeneratedNullableRow[] nullable = [new() { Name = NewName() }, new() { Name = NewName() }];
            GeneratedDecimalRow[] number = [new() { Name = NewName() }, new() { Name = NewName() }];
            GeneratedInheritedRow[] inherited = [new() { Name = NewName() }, new() { Name = NewName() }];

            await _fixture.Connection.InsertRangeAsync(nullable, populateIds: true, cancellationToken: Ct);
            await _fixture.Connection.InsertRangeAsync(number, populateIds: true, cancellationToken: Ct);
            await _fixture.Connection.InsertRangeAsync(inherited, populateIds: true, cancellationToken: Ct);

            Assert.All(nullable, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedIntRow>(x.Id!.Value)!.Name));
            Assert.All(number, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedIntRow>((int)x.Id)!.Name));
            Assert.All(inherited, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedIntRow>(x.Id)!.Name));
        }

        [Fact]
        public async Task InsertRangeAsync_SetsIdsLargerThanAnInt_ReadFromAColumnWithAnotherName()
        {
            GeneratedLongRow[] rows = [.. Enumerable.Range(0, 5).Select(x => new GeneratedLongRow { Name = NewName() })];

            Assert.Equal(5, await _fixture.Connection.InsertRangeAsync(rows, true, 3, cancellationToken: Ct));

            Assert.All(rows, x => Assert.True(x.Uid >= 5_000_000_000));
            Assert.All(rows, x => Assert.Equal(_fixture.Connection.GetSingle<GeneratedLongRow>(y => y.Name == x.Name).Uid, x.Uid));
        }

        [Fact]
        public async Task InsertRangeAsync_WithNullsAndValuesOfEveryType_WritesEachRowAsItIs()
        {
            GeneratedTypesRow[] rows =
            [
                .. Enumerable.Range(0, 12).Select(x => new GeneratedTypesRow
                {
                    Number = x % 2 == 0 ? null : x,
                    Price = x % 3 == 0 ? null : x + 0.25m,
                    Moment = x % 4 == 0 ? null : new DateTime(2026, 12, 28, 10, 20, x, DateTimeKind.Unspecified),
                    Data = x % 2 == 0 ? null : [(byte)x, 2, 3],
                    Note = x % 3 == 0 ? null : $"note {x}"
                })
            ];

            Assert.Equal(12, await _fixture.Connection.InsertRangeAsync(rows, true, 5, cancellationToken: Ct));

            foreach (GeneratedTypesRow row in rows)
                Assert.Equivalent(row, await _fixture.Connection.GetByIdAsync<GeneratedTypesRow>(row.Id, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertRangeAsync_WithAKeyThatCannotBeSet_FailsBeforeWriting()
        {
            GeneratedReadOnlyRow[] readOnly = [new() { Name = NewName() }];
            Widget[] notGenerated = [new() { Id = 987_654, Name = NewName() }];
            string name = readOnly[0].Name;

            await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.Connection.InsertRangeAsync(readOnly, populateIds: true, cancellationToken: Ct));
            await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.Connection.InsertRangeAsync(notGenerated, populateIds: true, cancellationToken: Ct));

            Assert.Equal(0, await _fixture.Connection.CountAsync<GeneratedIntRow>(x => x.Name == name, cancellationToken: Ct));
            Assert.Null(await _fixture.Connection.GetByIdAsync<Widget>(987_654, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertRangeCommands_ExecutedByHand_InsertTheRows()
        {
            GeneratedIntRow[] rows = NewRows(5);

            foreach (DbCommandInfo command in _fixture.Connection.InsertRangeCommands(rows, true, 2))
                await _fixture.Connection.ExecuteAsync(new CommandDefinition(command.Sql, command.Parameters, cancellationToken: Ct));

            foreach (GeneratedIntRow row in rows)
                Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertRangeAsync_WithATextOrRawKey_SetsTheIds()
        {
            GeneratedTextRow[] text = [new() { Name = NewName() }, new() { Name = NewName() }];
            GeneratedRawRow[] raw = [new() { Name = NewName() }, new() { Name = NewName() }];

            Assert.Equal(2, await _fixture.Connection.InsertRangeAsync(text, populateIds: true, cancellationToken: Ct));
            Assert.Equal(2, await _fixture.Connection.InsertRangeAsync(raw, populateIds: true, cancellationToken: Ct));

            Assert.All(text, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedTextRow>(x.Id)!.Name));
            Assert.All(raw, x => Assert.Equal(_fixture.Connection.GetSingle<GeneratedRawRow>(y => y.Name == x.Name).Id, x.Id));
        }

        [Fact]
        public async Task InsertRangeAsync_WithAKeySetByATrigger_SetsTheIds()
        {
            GeneratedByTriggerRow[] rows = [new() { Name = NewName() }, new() { Name = NewName() }];

            Assert.Equal(2, await _fixture.Connection.InsertRangeAsync(rows, populateIds: true, cancellationToken: Ct));
            Assert.All(rows, x => Assert.Equal(x.Name, _fixture.Connection.GetById<GeneratedByTriggerRow>(x.Id)!.Name));
        }

        [Fact]
        public async Task InsertRangeAsync_WithAGuidKey_FailsBeforeWriting()
        {
            GeneratedRawAsGuidRow[] rows = [new() { Name = NewName() }];
            string name = rows[0].Name;

            await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.Connection.InsertRangeAsync(rows, populateIds: true, cancellationToken: Ct));
            Assert.Equal(0, await _fixture.Connection.CountAsync<GeneratedRawRow>(x => x.Name == name, cancellationToken: Ct));
        }

        [Fact]
        public void InsertRangeCommands_WithPopulateIds_HaveTheRowsOfTheBatchSize()
        {
            GeneratedIntRow[] rows = NewRows(1_200);

            Assert.Equal([500, 500, 200], _fixture.Connection.InsertRangeCommands(rows, populateIds: true).Select(CountRows));
            Assert.Equal([1_200], _fixture.Connection.InsertRangeCommands(rows, true, 0).Select(CountRows));
            Assert.Equal([800, 400], _fixture.Connection.InsertRangeCommands(rows, true, 800).Select(CountRows));

            static int CountRows(DbCommandInfo command) => command.Parameters!.Get<IReadOnlyList<object?>>("Name").Count;
        }

        [Theory]
        [InlineData(3_000)]
        [InlineData(4_001)]
        [InlineData(32_767)]
        public async Task InsertRangeAsync_WithLongTextAndBinary_WritesThemWhole(int length)
        {
            GeneratedTypesRow[] rows =
            [
                new() { Number = 1, Note = new string('a', length), Data = [.. Enumerable.Range(0, length).Select(x => (byte)x)] },
                new() { Number = 2 },
                new() { Number = 3, Note = new string('è', length / 2), Data = [1] }
            ];

            Assert.Equal(3, await _fixture.Connection.InsertRangeAsync(rows, populateIds: true, cancellationToken: Ct));

            foreach (GeneratedTypesRow row in rows)
            {
                GeneratedTypesRow stored = (await _fixture.Connection.GetByIdAsync<GeneratedTypesRow>(row.Id, cancellationToken: Ct))!;

                Assert.Equal(row.Number, stored.Number);
                Assert.Equal(row.Note, stored.Note);
                Assert.Equal(row.Data, stored.Data);
            }
        }
    }
}
