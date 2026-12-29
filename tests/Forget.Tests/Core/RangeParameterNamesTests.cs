using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.MySql.Extensions;
using Forget.Oracle.Extensions;
using Forget.PostgreSql.Extensions;
using Forget.Sqlite.Extensions;
using Forget.SqlServer.Extensions;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;
using Oracle.ManagedDataAccess.Client;


namespace Forget.Tests.Core
{
    /// <summary>
    /// The parameters of a multi-row command are numbered from 0 in every command. They used to be numbered across the whole
    /// call, so each command of a large write had a text of its own and the database compiled all of them.
    /// </summary>
    public class RangeParameterNamesTests
    {
        private static readonly MySqlConnection _mySql = new("Server=db1;Database=Sales;User ID=u;Password=p");
        private static readonly OracleConnection _oracle = new("User Id=SALES;Password=p;Data Source=db1:1521/XEPDB1");
        private static readonly NpgsqlConnection _postgreSql = new("Host=db1;Database=Sales;Username=u;Password=p");
        private static readonly SqliteConnection _sqlite = new("Data Source=sales.db");
        private static readonly SqlConnection _sqlServer = new("Server=db1;Database=Sales;User Id=u;Password=p");

        private static Widget NewWidget(int id) => new() { Id = id, Name = $"name {id}" };

        private static void AssertSameSql(IReadOnlyList<DbCommandInfo> commands, int count)
        {
            Assert.Equal(count, commands.Count);
            Assert.All(commands, x => Assert.Same(commands[0].Sql, x.Sql));
            Assert.All(commands, x => Assert.Equal(commands[0].Parameters!.ParameterNames, x.Parameters!.ParameterNames));
        }

        [Fact]
        public void EveryCommandOfAWrite_HasTheSameSql()
        {
            Widget[] widgets = [.. Enumerable.Range(1, 30).Select(NewWidget)];

            AssertSameSql(_mySql.UpdateRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(_mySql.InsertRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(_mySql.UpsertRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(_sqlite.UpdateRangeCommands(widgets, batchSize: 10), 30);
            AssertSameSql(_sqlite.InsertRangeCommands(widgets, batchSize: 10), 30);
            AssertSameSql(_sqlite.UpsertRangeCommands(widgets, batchSize: 10), 30);
            AssertSameSql(_sqlServer.UpdateRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(_sqlServer.InsertRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(_sqlServer.UpsertRangeCommands(widgets, batchSize: 10), 3);
        }

        [Fact]
        public void EveryCommandOfAWriteThatNeedsTheColumnTypes_HasTheSameSql()
        {
            using OracleConnection oracle = new("User Id=NAMES;Password=p;Data Source=db1:1521/XEPDB1");
            using NpgsqlConnection postgreSql = new("Host=db1;Database=Names;Username=u;Password=p");
            Widget[] widgets = [.. Enumerable.Range(1, 30).Select(NewWidget)];
            Dictionary<string, DbColumnInfo> columns = typeof(Widget).GetProperties().ToDictionary(x => x.Name, x => new DbColumnInfo { Name = x.Name, DataType = "text", IsScalar = true });

            DbColumnInfoCache<Widget>.Add(Forget.Oracle.Strategies.SqlDialectStrategy.Instance.GetConnectionId(oracle), columns);
            DbColumnInfoCache<Widget>.Add(Forget.PostgreSql.Strategies.SqlDialectStrategy.Instance.GetConnectionId(postgreSql), columns);

            AssertSameSql(oracle.UpdateRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(oracle.InsertRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(oracle.UpsertRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(postgreSql.UpdateRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(postgreSql.InsertRangeCommands(widgets, batchSize: 10), 3);
            AssertSameSql(postgreSql.UpsertRangeCommands(widgets, batchSize: 10), 3);
        }

        [Fact]
        public void EveryCommandOfAnIdRange_HasTheSameSql()
        {
            int[] ids = [.. Enumerable.Range(1, 30)];

            AssertSameSql(_mySql.GetByIdRangeCommands<Widget, int>(ids, batchSize: 10), 3);
            AssertSameSql(_mySql.DeleteRangeCommands<Widget, int>(ids, batchSize: 10), 3);
            AssertSameSql(_oracle.GetByIdRangeCommands<Widget, int>(ids, batchSize: 10), 3);
            AssertSameSql(_oracle.DeleteRangeCommands<Widget, int>(ids, batchSize: 10), 3);
            AssertSameSql(_postgreSql.GetByIdRangeCommands<Widget, int>(ids, batchSize: 10), 3);
            AssertSameSql(_postgreSql.DeleteRangeCommands<Widget, int>(ids, batchSize: 10), 3);
            AssertSameSql(_sqlite.GetByIdRangeCommands<Widget, int>(ids, batchSize: 10), 3);
            AssertSameSql(_sqlite.DeleteRangeCommands<Widget, int>(ids, batchSize: 10), 3);
            AssertSameSql(_sqlServer.GetByIdRangeCommands<Widget, int>(ids, batchSize: 10), 3);
            AssertSameSql(_sqlServer.DeleteRangeCommands<Widget, int>(ids, batchSize: 10), 3);
        }

        [Fact]
        public void ACommandWithFewerRows_HasItsOwnSql()
        {
            Widget[] widgets = [.. Enumerable.Range(1, 25).Select(NewWidget)];

            Assert.All<Func<Widget[], IReadOnlyList<DbCommandInfo>>>([
                x => _mySql.InsertRangeCommands(x, batchSize: 10),
                x => _oracle.DeleteRangeCommands(x, batchSize: 10),
                x => _postgreSql.DeleteRangeCommands(x, batchSize: 10),
                x => _sqlite.DeleteRangeCommands(x, batchSize: 10),
                x => _sqlServer.InsertRangeCommands(x, batchSize: 10)
            ], x => Assert.Equal(widgets.Chunk(10).Select(y => Assert.Single(x(y)).Sql), x(widgets).Select(y => y.Sql)));
        }

        [Fact]
        public void ListsThatShareACommand_HaveDifferentNames()
        {
            IReadOnlyList<DbCommandInfo> commands = _oracle.GetByIdRangeCommands<Widget, int>(Enumerable.Range(1, 5_000), batchSize: 2_500);

            AssertSameSql(commands, 2);
            Assert.Equal(["IdArray_0_", "IdArray_1_", "IdArray_2_"], commands[0].Parameters!.ParameterNames);
            Assert.Equal(5_000, commands.Sum(x => x.Parameters!.ParameterNames.Sum(y => x.Parameters!.Get<int[]>(y).Length)));
        }
    }
}
