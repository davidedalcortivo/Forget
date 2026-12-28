using Dapper;
using Forget.Core.Models;
using Forget.SqlServer.Extensions;
using Microsoft.Data.SqlClient;
using System.Data;


namespace Forget.Tests.SqlServer
{
    /// <summary>
    /// SQL Server looks up each parameter it receives by name in the list the command declares, so a command with 2,000
    /// parameters took more than 40 ms even to run <c>SELECT 1</c>. The multi-row commands send them without the names, by
    /// position, once they are more than 100. SqlClient allows it only when none of them is an output parameter.
    /// </summary>
    [Collection(SqlServerCollection.Name)]
    public class ParameterNamesTests
    {
        private const int Rows = 1_200;

        private readonly SqlServerFixture _fixture;
        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        public ParameterNamesTests(SqlServerFixture fixture)
        {
            _fixture = fixture;
        }

        private static Widget NewWidget(int id) => new() { Id = id, Name = $"name {id}", Quantity = id % 7 == 0 ? null : id };

        private bool OmitsNames(DbCommandInfo command)
        {
            using SqlCommand sqlCommand = _fixture.Connection.CreateCommand();
            sqlCommand.CommandText = command.Sql;
            command.Parameters!.AddParameters(sqlCommand);

            return sqlCommand.EnableOptimizedParameterBinding;
        }

        [Fact]
        public void TheMultiRowCommands_OmitTheNames()
        {
            Widget[] widgets = [.. Enumerable.Range(1, 101).Select(NewWidget)];
            int[] ids = [.. widgets.Select(x => x.Id)];

            Assert.True(OmitsNames(_fixture.Connection.GetByIdRangeCommands<Widget, int>(ids).Single()));
            Assert.True(OmitsNames(_fixture.Connection.UpdateRangeCommands(widgets).Single()));
            Assert.True(OmitsNames(_fixture.Connection.InsertRangeCommands(widgets).Single()));
            Assert.True(OmitsNames(_fixture.Connection.DeleteRangeCommands<Widget, int>(ids).Single()));
            Assert.True(OmitsNames(_fixture.Connection.UpsertRangeCommands(widgets).Single()));
        }

        [Fact]
        public void ACommandWithFewParameters_KeepsTheNames()
        {
            Assert.False(OmitsNames(_fixture.Connection.InsertRangeCommands([NewWidget(1)]).Single()));
        }

        [Fact]
        public void ACommandWithAnOutputParameter_KeepsTheNames()
        {
            DbCommandInfo command = _fixture.Connection.InsertRangeCommands(Enumerable.Range(1, 101).Select(NewWidget)).Single();
            command.Parameters!.Add("Total", null, DbType.Int32, ParameterDirection.Output);

            Assert.False(OmitsNames(command));
        }

        [Fact]
        public async Task EveryValue_ReachesItsColumn()
        {
            Widget[] widgets = [.. Enumerable.Range(940_000, Rows).Select(NewWidget)];
            int[] ids = [.. widgets.Select(x => x.Id)];

            Assert.Equal(Rows, await _fixture.Connection.InsertRangeAsync(widgets, cancellationToken: Ct));
            await AssertSavedAsync(widgets, ids);

            foreach (Widget widget in widgets)
            {
                widget.Name = $"updated {widget.Id}";
                widget.Quantity = widget.Id % 5 == 0 ? null : -widget.Id;
            }

            Assert.Equal(Rows, await _fixture.Connection.UpdateRangeAsync(widgets, cancellationToken: Ct));
            await AssertSavedAsync(widgets, ids);

            foreach (Widget widget in widgets)
            {
                widget.Name = $"upserted {widget.Id}";
            }

            Assert.Equal(Rows, await _fixture.Connection.UpsertRangeAsync(widgets, cancellationToken: Ct));
            await AssertSavedAsync(widgets, ids);

            Assert.Equal(Rows, await _fixture.Connection.DeleteRangeAsync<Widget, int>(ids, cancellationToken: Ct));
            Assert.Empty(await _fixture.Connection.GetByIdRangeAsync<Widget, int>(ids, cancellationToken: Ct));
        }

        [Fact]
        public async Task AFilterWithALongList_FindsUpdatesAndDeletesTheRightRows()
        {
            Widget[] widgets = [.. Enumerable.Range(950_000, Rows).Select(NewWidget)];
            await _fixture.Connection.InsertRangeAsync(widgets, cancellationToken: Ct);
            int[] ids = [.. widgets.Where(x => x.Id % 2 == 0).Select(x => x.Id)];

            Assert.Equal(ids, (await _fixture.Connection.GetAllAsync<Widget>(x => ids.Contains(x.Id), cancellationToken: Ct)).Select(x => x.Id).Order());
            Assert.Equal(ids.Length, await _fixture.Connection.CountAsync<Widget>(x => ids.Contains(x.Id), cancellationToken: Ct));
            Assert.Equal(ids.Length, await _fixture.Connection.UpdateAsync<Widget>(new { Name = "listed" }, x => ids.Contains(x.Id), cancellationToken: Ct));
            Assert.Equal(ids.Length, await _fixture.Connection.DeleteAsync<Widget>(x => ids.Contains(x.Id), cancellationToken: Ct));
            Assert.Equal(Rows - ids.Length, await _fixture.Connection.DeleteRangeAsync<Widget, int>(widgets.Select(x => x.Id), cancellationToken: Ct));
        }

        private async Task AssertSavedAsync(Widget[] widgets, int[] ids)
        {
            IReadOnlyList<Widget> saved = await _fixture.Connection.GetByIdRangeAsync<Widget, int>(ids, cancellationToken: Ct);

            Assert.Equal(widgets.Select(x => (x.Id, x.Name, x.Quantity)), saved.OrderBy(x => x.Id).Select(x => (x.Id, x.Name, x.Quantity)));
        }
    }
}
