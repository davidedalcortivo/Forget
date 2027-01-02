using Dapper;
using Forget.Core.Models;
using Forget.SqlServer.Extensions;
using Microsoft.Data.SqlClient;


namespace Forget.Tests.SqlServer
{
    /// <summary>
    /// <c>Insert</c> reads back the key the database generated and sets it on the entity, when the entity declares it with
    /// <c>[DatabaseGenerated]</c>. Every test looks the row up by its unique name, so an id that belongs to another row fails.
    /// </summary>
    [Collection(SqlServerCollection.Name)]
    public class GeneratedIdIntegrationTests
    {
        private readonly SqlServerFixture _fixture;

        static GeneratedIdIntegrationTests()
        {
            SqlMapper.AddTypeHandler(new GeneratedTokenHandler());
        }

        public GeneratedIdIntegrationTests(SqlServerFixture fixture)
        {
            _fixture = fixture;
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static string NewName() => Guid.NewGuid().ToString("N");

        [Fact]
        public void Insert_SetsTheGeneratedId()
        {
            GeneratedIntRow row = new() { Name = NewName() };

            Assert.Equal(1, _fixture.Connection.Insert(row));
            Assert.NotEqual(0, row.Id);
            Assert.Equal(row.Id, _fixture.Connection.GetSingle<GeneratedIntRow>(x => x.Name == row.Name).Id);
        }

        [Fact]
        public async Task InsertAsync_SetsTheGeneratedId()
        {
            GeneratedIntRow row = new() { Name = NewName() };

            Assert.Equal(1, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            Assert.NotEqual(0, row.Id);
            Assert.Equal(row.Id, (await _fixture.Connection.GetByIdAsync<GeneratedIntRow>(row.Id, cancellationToken: Ct))!.Id);
            Assert.Equal(row.Name, (await _fixture.Connection.GetByIdAsync<GeneratedIntRow>(row.Id, cancellationToken: Ct))!.Name);
        }

        [Fact]
        public async Task InsertAsync_OnAClosedConnection_SetsTheIdAndClosesTheConnection()
        {
            await using SqlConnection connection = new(_fixture.ConnectionString);
            GeneratedIntRow row = new() { Name = NewName() };

            Assert.Equal(1, await connection.InsertAsync(row, cancellationToken: Ct));
            Assert.Equal(System.Data.ConnectionState.Closed, connection.State);
            Assert.Equal(row.Id, (await _fixture.Connection.GetSingleAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct)).Id);
        }

        [Fact]
        public async Task InsertAsync_InATransaction_SetsTheId()
        {
            await using System.Data.Common.DbTransaction transaction = await _fixture.Connection.BeginTransactionAsync(Ct);
            GeneratedIntRow row = new() { Name = NewName() };

            await _fixture.Connection.InsertAsync(row, (SqlTransaction)transaction, cancellationToken: Ct);
            Assert.Equal(row.Id, (await _fixture.Connection.GetSingleAsync<GeneratedIntRow>(x => x.Name == row.Name, (SqlTransaction)transaction, cancellationToken: Ct)).Id);

            await transaction.RollbackAsync(Ct);
        }

        [Fact]
        public async Task InsertingTheSameEntityAgain_WritesAnotherRowAndSetsItsId()
        {
            GeneratedLongRow row = new() { Name = "same" };

            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);
            long first = row.Uid;
            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);

            Assert.True(row.Uid > first);
        }

        [Fact]
        public async Task InsertAsync_SetsAnIdLargerThanAnInt_ReadFromAColumnWithAnotherName()
        {
            GeneratedLongRow row = new() { Name = NewName() };

            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);

            Assert.True(row.Uid >= 5_000_000_000);
            Assert.Equal(row.Uid, (await _fixture.Connection.GetSingleAsync<GeneratedLongRow>(x => x.Name == row.Name, cancellationToken: Ct)).Uid);
        }

        [Fact]
        public async Task InsertAsync_ConvertsTheIdToTheTypeOfTheProperty()
        {
            GeneratedNullableRow nullable = new() { Name = NewName() };
            GeneratedDecimalRow number = new() { Name = NewName() };

            await _fixture.Connection.InsertAsync(nullable, cancellationToken: Ct);
            await _fixture.Connection.InsertAsync(number, cancellationToken: Ct);

            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedIntRow>(x => x.Name == nullable.Name, cancellationToken: Ct)).Id, nullable.Id);
            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedIntRow>(x => x.Name == number.Name, cancellationToken: Ct)).Id, number.Id);
        }

        [Fact]
        public async Task InsertAsync_SetsAnInheritedIdWithAPrivateSetter()
        {
            GeneratedInheritedRow row = new() { Name = NewName() };

            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);

            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct)).Id, row.Id);
        }

        [Fact]
        public async Task InsertAsync_LeavesAnIdWithoutASetterAsItIs()
        {
            GeneratedReadOnlyRow row = new() { Name = NewName() };

            Assert.Equal(1, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            Assert.Equal(0, row.Id);
        }

        [Fact]
        public async Task InsertAsync_ThatFails_LeavesTheIdAsItIs()
        {
            GeneratedIntRow row = new() { Name = NewName() };
            GeneratedIntRow duplicate = new() { Id = -5, Name = row.Name };

            await _fixture.Connection.InsertAsync(row, cancellationToken: Ct);

            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => _fixture.Connection.InsertAsync(duplicate, cancellationToken: Ct));
            Assert.Equal(-5, duplicate.Id);
        }

        [Fact]
        public async Task InsertCommand_ExecutedByHand_InsertsOneRow()
        {
            GeneratedIntRow row = new() { Name = NewName() };
            DbCommandInfo command = _fixture.Connection.InsertCommand(row);

            Assert.Equal(1, await _fixture.Connection.ExecuteAsync(new CommandDefinition(command.Sql, command.Parameters, cancellationToken: Ct)));
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertAsync_SetsAnIdHandledByATypeHandler()
        {
            GeneratedTokenRow row = new() { Name = NewName() };

            Assert.Equal(1, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedIntRow>(x => x.Name == row.Name, cancellationToken: Ct)).Id, row.Id.Value);
        }

        [Fact]
        public async Task InsertAsync_WithAGuidKey_SetsTheId()
        {
            GeneratedGuidRow row = new() { Name = NewName() };

            Assert.Equal(1, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            Assert.NotEqual(Guid.Empty, row.Id);
            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedGuidRow>(x => x.Name == row.Name, cancellationToken: Ct)).Id, row.Id);
        }

        [Fact]
        public async Task InsertAsync_WithATextKey_SetsTheId()
        {
            GeneratedTextRow row = new() { Name = NewName() };

            Assert.Equal(1, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            Assert.NotEmpty(row.Id);
            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedTextRow>(x => x.Name == row.Name, cancellationToken: Ct)).Id, row.Id);
        }

        [Fact]
        public async Task InsertAsync_WithAKeyFromASequence_LeavesTheIdAsItIs()
        {
            await _fixture.Connection.InsertAsync(new GeneratedIntRow { Name = NewName() }, cancellationToken: Ct);
            GeneratedSequenceRow row = new() { Name = NewName() };

            Assert.Equal(1, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            Assert.Equal(0, row.Id);
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedSequenceRow>(x => x.Name == row.Name, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertAsync_WithAnInsteadOfTrigger_LeavesTheIdAsItIs()
        {
            await _fixture.Connection.InsertAsync(new GeneratedIntRow { Name = NewName() }, cancellationToken: Ct);
            GeneratedInsteadRow row = new() { Name = NewName() };
            int plainInsert = await _fixture.Connection.ExecuteAsync("INSERT INTO dbo.GeneratedInstead (Name) VALUES ('plain')");

            Assert.Equal(plainInsert, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            Assert.Equal(0, row.Id);
            Assert.Equal(1, await _fixture.Connection.CountAsync<GeneratedInsteadRow>(x => x.Name == row.Name, cancellationToken: Ct));
        }

        [Fact]
        public async Task InsertAsync_WithATriggerThatWritesAndSelects_SetsTheIdOfTheRow()
        {
            GeneratedAuditedRow row = new() { Name = NewName() };
            int plainInsert = await _fixture.Connection.ExecuteAsync("INSERT INTO dbo.GeneratedAudited (Name) VALUES ('plain')");

            Assert.Equal(plainInsert, await _fixture.Connection.InsertAsync(row, cancellationToken: Ct));
            Assert.Equal((await _fixture.Connection.GetSingleAsync<GeneratedAuditedRow>(x => x.Name == row.Name, cancellationToken: Ct)).Id, row.Id);
        }

        [Fact]
        public async Task InsertAsync_WithoutTheRightToRead_WorksWithAnIdentityKey_AndFailsWithAGuidKey()
        {
            await using SqlConnection connection = new(_fixture.ConnectionString);
            await connection.OpenAsync(Ct);
            await connection.ExecuteAsync("EXECUTE AS USER = 'insert_only'");
            GeneratedIntRow number = new() { Name = NewName() };
            GeneratedGuidRow guid = new() { Name = NewName() };

            Assert.Equal(1, await connection.InsertAsync(number, cancellationToken: Ct));
            Assert.NotEqual(0, number.Id);
            await Assert.ThrowsAsync<SqlException>(() => connection.InsertAsync(guid, cancellationToken: Ct));
            Assert.Equal(1, await connection.InsertRangeAsync([guid], cancellationToken: Ct));

            await connection.ExecuteAsync("REVERT");
        }
    }
}
