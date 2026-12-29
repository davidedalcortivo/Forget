using Dapper;
using Forget.Core.Models;
using Forget.Oracle.Extensions;
using Forget.Oracle.Utilities;
using Oracle.ManagedDataAccess.Client;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// When a command binds by name, ODP.NET looks for every parameter in the whole list, so the 1,000 ids of one command lost
    /// several milliseconds there. Forget binds by position when the SQL names every parameter once and in the order
    /// they were added. In any other case the position would give a value to the wrong placeholder, so the names stay.
    /// </summary>
    [Collection(OracleCollection.Name)]
    public class ParameterNamesTests
    {
        private const int Rows = 1_200;

        private readonly OracleFixture _fixture;
        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        public ParameterNamesTests(OracleFixture fixture)
        {
            _fixture = fixture;
        }

        private static Widget NewWidget(int id) => new() { Id = id, Name = $"name {id}", Quantity = id % 7 == 0 ? null : id };

        private bool BindsByPosition(DbCommandInfo command)
        {
            using OracleCommand oracleCommand = _fixture.Connection.CreateCommand();
            oracleCommand.BindByName = true;
            oracleCommand.CommandText = command.Sql;
            command.Parameters!.AddParameters(oracleCommand);

            return !oracleCommand.BindByName;
        }

        [Fact]
        public void TheCommandsWithAListOfIds_BindByPosition()
        {
            int[] ids = [.. Enumerable.Range(1, 101)];

            Assert.True(BindsByPosition(_fixture.Connection.GetByIdRangeCommands<Widget, int>(ids).Single()));
            Assert.True(BindsByPosition(_fixture.Connection.DeleteRangeCommands<Widget, int>(ids).Single()));
        }

        [Fact]
        public void ACommandThatRepeatsItsParameters_KeepsTheNames()
        {
            Assert.False(BindsByPosition(_fixture.Connection.UpsertRangeCommands([new GeneratedIntRow { Name = "a" }, new() { Name = "b" }], true).Single()));
        }

        [Theory]
        [InlineData("SELECT :A_1, :A_10 FROM DUAL", true)]
        [InlineData("SELECT :A_1,:A_10FROM DUAL", false)]
        [InlineData("SELECT :A_10, :A_1 FROM DUAL", false)]
        [InlineData("SELECT :A_1, :A_1, :A_10 FROM DUAL", false)]
        [InlineData("SELECT :A_1, :A_10, :A_1 FROM DUAL", false)]
        [InlineData("SELECT :A_10, :A_10 FROM DUAL", false)]
        [InlineData("SELECT :A_1 FROM DUAL", false)]
        [InlineData("SELECT ':', :A_1, :A_10 FROM DUAL", false)]
        [InlineData("SELECT :A_1 AS \"a:b\", :A_10 FROM DUAL", false)]
        [InlineData("SELECT :A_1, :A_10 AS \"a:b\" FROM DUAL", false)]
        [InlineData("SELECT 1 FROM DUAL", false)]
        [InlineData("SELECT :A_1, :A_10", true)]
        public void TheNamesAreDropped_OnlyWhenTheOrderIsTheSame(string sql, bool byPosition)
        {
            using OracleCommand command = _fixture.Connection.CreateCommand();
            command.BindByName = true;
            command.CommandText = sql;
            command.Parameters.Add(new OracleParameter("A_1", 1));
            command.Parameters.Add(new OracleParameter("A_10", 10));

            OracleCommandHelper.BindByPosition(command);

            Assert.Equal(byPosition, !command.BindByName);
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
        public async Task AFilterWithSeveralConditions_FindsUpdatesAndDeletesTheRightRows()
        {
            Widget[] widgets = [.. Enumerable.Range(950_000, Rows).Select(NewWidget)];
            await _fixture.Connection.InsertRangeAsync(widgets, cancellationToken: Ct);
            int[] ids = [.. widgets.Where(x => x.Id % 2 == 0).Select(x => x.Id)];
            int limit = 950_600;
            int[] expected = [.. ids.Where(x => x < limit)];

            Assert.Equal(expected, (await _fixture.Connection.GetAllAsync<Widget>(x => ids.Contains(x.Id) && x.Id < limit, cancellationToken: Ct)).Select(x => x.Id).Order());
            Assert.Equal(expected.Length, await _fixture.Connection.CountAsync<Widget>(x => x.Id < limit && ids.Contains(x.Id), cancellationToken: Ct));
            Assert.Equal(expected.Length, await _fixture.Connection.UpdateAsync<Widget>(new { Name = "listed", Quantity = 3 }, x => ids.Contains(x.Id) && x.Id < limit, cancellationToken: Ct));
            Assert.Equal(expected.Length, await _fixture.Connection.CountAsync<Widget>(x => x.Name == "listed" && x.Quantity == 3, cancellationToken: Ct));
            Assert.Equal(Rows, await _fixture.Connection.DeleteRangeAsync<Widget, int>(widgets.Select(x => x.Id), cancellationToken: Ct));
        }

        private async Task AssertSavedAsync(Widget[] widgets, int[] ids)
        {
            IReadOnlyList<Widget> saved = await _fixture.Connection.GetByIdRangeAsync<Widget, int>(ids, cancellationToken: Ct);

            Assert.Equal(widgets.Select(x => (x.Id, x.Name, x.Quantity)), saved.OrderBy(x => x.Id).Select(x => (x.Id, x.Name, x.Quantity)));
        }
    }
}
