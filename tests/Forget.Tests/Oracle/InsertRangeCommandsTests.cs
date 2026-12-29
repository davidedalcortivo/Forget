using Dapper;
using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.Oracle.Extensions;
using Forget.Oracle.Strategies;
using Oracle.ManagedDataAccess.Client;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// Exercises the mechanism behind Oracle's multi-row writes: the SQL is the one of a single row, with one parameter
    /// per column, and each parameter holds the values of all the rows of the batch (ODP.NET's array binding). In
    /// <c>UpdateRange</c> and <c>UpsertRange</c> each parameter is converted to the type of its column, read by the query
    /// of <see cref="SqlBuilderStrategyTests.GetColumns_ReadsTheTypeOfEachColumnFromTheDictionary"/>.
    /// <para>
    /// No database is needed: a connection id comes from the connection string alone
    /// (<see cref="Forget.Core.Abstractions.Strategies.ISqlDialectStrategy.GetConnectionId"/>), so the metadata of the
    /// columns that would normally come from that query is put directly into
    /// <see cref="DbColumnInfoCache{TEntity}"/> here instead.
    /// </para>
    /// </summary>
    public class InsertRangeCommandsTests
    {
        private static readonly Widget[] _widgets =
        [
            new() { Id = 1, Name = "A", Nickname = null, Quantity = 5, IsActive = 1, Price = 9.99m },
            new() { Id = 2, Name = "B", Nickname = "b-nick", Quantity = null, IsActive = 0, Price = 19.99m },
            new() { Id = 3, Name = "C", Nickname = "c-nick", Quantity = 7, IsActive = 1, Price = 29.99m },
        ];

        private static Dictionary<string, DbColumnInfo> BuildColumns()
        {
            return new()
            {
                ["Id"] = new DbColumnInfo { Name = "Id", DataType = "NUMBER(10,0)" },
                ["Name"] = new DbColumnInfo { Name = "Name", DataType = "VARCHAR2" },
                ["Nickname"] = new DbColumnInfo { Name = "Nickname", DataType = "LONG" },
                ["Quantity"] = new DbColumnInfo { Name = "Quantity", DataType = "NUMBER(10,0)" },
                ["IsActive"] = new DbColumnInfo { Name = "IsActive", DataType = "NUMBER(1,0)" },
                ["Price"] = new DbColumnInfo { Name = "Price", DataType = "NUMBER(18,2)" },
            };
        }

        private static OracleConnection NewConnection(string name, bool loaded)
        {
            // A connection that was never opened is enough: its connection string alone gives the key of the cache.
            OracleConnection connection = new($"Data Source={name};User Id=test;Password=test;");

            if (loaded)
                DbColumnInfoCache<Widget>.Add(SqlDialectStrategy.Instance.GetConnectionId(connection), BuildColumns());

            return connection;
        }

        private static string Golden(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        private static void AssertBatches(IReadOnlyList<DbCommandInfo> commands, string[] parameterNames)
        {
            Assert.Equal(2, commands.Count);
            Assert.Same(commands[0].Sql, commands[1].Sql);
            Assert.All(commands, x => Assert.IsType<ArrayDynamicParameters>(x.Parameters));
            Assert.All(commands, x => Assert.Equal(parameterNames, x.Parameters!.ParameterNames));

            foreach ((DbCommandInfo command, Widget[] widgets) in new[] { (commands[0], _widgets[..2]), (commands[1], _widgets[2..]) })
            {
                Assert.Equal(widgets.Select(x => (object?)x.Id), Values(command, "Id"));
                Assert.Equal(widgets.Select(x => (object?)x.Name), Values(command, "Name"));
                Assert.Equal(widgets.Select(x => (object?)x.Nickname), Values(command, "Nickname"));
                Assert.Equal(widgets.Select(x => (object?)x.Quantity), Values(command, "Quantity"));
                Assert.Equal(widgets.Select(x => (object?)x.IsActive), Values(command, "IsActive"));
                Assert.Equal(widgets.Select(x => (object?)x.Price), Values(command, "Price"));
            }
        }

        private static IReadOnlyList<object?> Values(DbCommandInfo command, string name) => command.Parameters!.Get<IReadOnlyList<object?>>(name);

        [Fact]
        public void UpdateRangeCommands_UpdateOneRowWithTheValuesOfAllTheRowsInEachParameter()
        {
            IReadOnlyList<DbCommandInfo> commands = NewConnection("update-range-test", true).UpdateRangeCommands(_widgets, batchSize: 2);

            AssertBatches(commands, ["Name", "Nickname", "Quantity", "IsActive", "Price", "Id"]);
            Assert.Equal(Golden(
                "UPDATE \"dbo\".\"Widget\"",
                "SET",
                "    \"Name\" = :Name,",
                "    \"Nickname\" = :Nickname,",
                "    \"Quantity\" = CAST(:Quantity AS NUMBER(10,0)),",
                "    \"IsActive\" = CAST(:IsActive AS NUMBER(1,0)),",
                "    \"Price\" = CAST(:Price AS NUMBER(18,2))",
                "WHERE",
                "    \"Id\" = CAST(:Id AS NUMBER(10,0))"), commands[0].Sql);
        }

        [Fact]
        public void InsertRangeCommands_InsertOneRowWithTheValuesOfAllTheRowsInEachParameter_WithoutTheMetadata()
        {
            IReadOnlyList<DbCommandInfo> commands = NewConnection("insert-range-test", false).InsertRangeCommands(_widgets, batchSize: 2);

            AssertBatches(commands, ["Id", "Name", "Nickname", "Quantity", "IsActive", "Price"]);
            Assert.Equal(Golden(
                "INSERT INTO \"dbo\".\"Widget\" (",
                "    \"Id\",",
                "    \"Name\",",
                "    \"Nickname\",",
                "    \"Quantity\",",
                "    \"IsActive\",",
                "    \"Price\"",
                ")",
                "VALUES (",
                "    :Id,",
                "    :Name,",
                "    :Nickname,",
                "    :Quantity,",
                "    :IsActive,",
                "    :Price",
                ")"), commands[0].Sql);
        }

        [Fact]
        public void UpsertRangeCommands_MergeOneRowWithTheValuesOfAllTheRowsInEachParameter()
        {
            IReadOnlyList<DbCommandInfo> commands = NewConnection("upsert-range-test", true).UpsertRangeCommands(_widgets, batchSize: 2);

            AssertBatches(commands, ["Id", "Name", "Nickname", "Quantity", "IsActive", "Price"]);
            Assert.StartsWith(string.Join(Environment.NewLine,
                "MERGE INTO \"dbo\".\"Widget\" \"TARGET\"",
                "USING (",
                "    SELECT",
                "        CAST(:Id AS NUMBER(10,0)) AS \"Id\",",
                "        :Name AS \"Name\",",
                "        :Nickname AS \"Nickname\",",
                "        CAST(:Quantity AS NUMBER(10,0)) AS \"Quantity\",",
                "        CAST(:IsActive AS NUMBER(1,0)) AS \"IsActive\",",
                "        CAST(:Price AS NUMBER(18,2)) AS \"Price\"",
                "    FROM",
                "        DUAL",
                ") \"SOURCE\"",
                "ON (",
                "    (",
                "        \"TARGET\".\"Id\" = \"SOURCE\".\"Id\"",
                "        OR (\"TARGET\".\"Id\" IS NULL AND \"SOURCE\".\"Id\" IS NULL)",
                "    )",
                ")"), commands[0].Sql);
        }

        [Fact]
        public void WithoutTheMetadata_OnlyTheCommandsThatConvertTheValuesFail()
        {
            OracleConnection connection = NewConnection("no-metadata-test", false);

            Assert.Throws<InvalidOperationException>(() => connection.UpdateRangeCommands(_widgets));
            Assert.Throws<InvalidOperationException>(() => connection.UpsertRangeCommands(_widgets));
            Assert.Single(connection.InsertRangeCommands(_widgets));
        }

        [Fact]
        public void OfNoEntities_ThereAreNoCommands()
        {
            OracleConnection connection = NewConnection("no-entities-test", false);

            Assert.Empty(connection.UpdateRangeCommands<Widget>([]));
            Assert.Empty(connection.InsertRangeCommands<Widget>([]));
            Assert.Empty(connection.UpsertRangeCommands<Widget>([]));
        }

        [Fact]
        public void ACommandThatIsNotOfOracle_FailsWithAClearMessage()
        {
            using System.Data.Common.DbCommand command = new Microsoft.Data.SqlClient.SqlCommand { Connection = new() };
            DbCommandInfo info = NewConnection("other-command-test", false).InsertRangeCommands(_widgets).Single();

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => info.Parameters!.AddParameters(command));
            Assert.Contains("OracleCommand", exception.Message);
        }
    }
}
