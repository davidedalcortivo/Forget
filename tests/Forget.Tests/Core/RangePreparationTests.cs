using Forget.Core.Abstractions.Strategies;
using Forget.Core.Caching;
using Forget.Core.Models;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Oracle.ManagedDataAccess.Client;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data.Common;


namespace Forget.Tests.Core
{
    /// <summary>
    /// A write of many rows creates each command when it is time to send it, so that only the values of one command are in
    /// memory. All of them used to be created before the first was sent.
    /// </summary>
    public class RangePreparationTests
    {
        /// <summary>A row that takes note of being read.</summary>
        private sealed class Row(HashSet<int> preparedNumbers)
        {
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Id { get; set; }

            [UpsertKey]
            public int Number { get; set; }

            public string Name
            {
                get
                {
                    preparedNumbers.Add(Number);
                    return $"name {Number}";
                }
            }
        }

        private static void AssertPreparedOneCommandAtATime(Func<Row[], IEnumerable<DbCommandInfo>> createCommands)
        {
            HashSet<int> preparedNumbers = [];
            Row[] rows = [.. Enumerable.Range(1, 5).Select(x => new Row(preparedNumbers) { Id = x, Number = x })];
            List<int> preparedCounts = [];

            foreach (DbCommandInfo command in createCommands(rows))
                preparedCounts.Add(preparedNumbers.Count);

            Assert.Equal([2, 4, 5], preparedCounts);
        }

        [Fact]
        public void TheRowsOfAWrite_ArePreparedOneCommandAtATime()
        {
            using MySqlConnection mySql = new("Server=db1;Database=Rows;User ID=u;Password=p");
            using OracleConnection oracle = new("User Id=ROWS;Password=p;Data Source=db1:1521/XEPDB1");
            using NpgsqlConnection postgreSql = new("Host=db1;Database=Rows;Username=u;Password=p");
            using SqlConnection sqlServer = new("Server=db1;Database=Rows;User Id=u;Password=p");
            Dictionary<string, DbColumnInfo> columns = typeof(Row).GetProperties().ToDictionary(x => x.Name, x => new DbColumnInfo { Name = x.Name, DataType = "text", IsScalar = true });

            SqlBuilderCache<Row, Forget.MySql.Strategies.SqlBuilderStrategy>.Initialize(Forget.MySql.Strategies.SqlBuilderStrategy.Instance);
            SqlBuilderCache<Row, Forget.Oracle.Strategies.SqlBuilderStrategy>.Initialize(Forget.Oracle.Strategies.SqlBuilderStrategy.Instance);
            SqlBuilderCache<Row, Forget.PostgreSql.Strategies.SqlBuilderStrategy>.Initialize(Forget.PostgreSql.Strategies.SqlBuilderStrategy.Instance);
            SqlBuilderCache<Row, Forget.SqlServer.Strategies.SqlBuilderStrategy>.Initialize(Forget.SqlServer.Strategies.SqlBuilderStrategy.Instance);
            DbColumnInfoCache<Row>.Add(Forget.Oracle.Strategies.SqlDialectStrategy.Instance.GetConnectionId(oracle), columns);
            DbColumnInfoCache<Row>.Add(Forget.PostgreSql.Strategies.SqlDialectStrategy.Instance.GetConnectionId(postgreSql), columns);

            (IDbCommandStrategy, DbConnection)[] providers =
            [
                (Forget.MySql.Strategies.DbCommandStrategy.Instance, mySql),
                (Forget.Oracle.Strategies.DbCommandStrategy.Instance, oracle),
                (Forget.PostgreSql.Strategies.DbCommandStrategy.Instance, postgreSql),
                (Forget.SqlServer.Strategies.DbCommandStrategy.Instance, sqlServer)
            ];

            foreach ((IDbCommandStrategy strategy, DbConnection connection) in providers)
            {
                AssertPreparedOneCommandAtATime(x => strategy.UpdateRangeCommands(connection, x, 2, 0));
                AssertPreparedOneCommandAtATime(x => strategy.InsertRangeCommands(connection, x, false, 2, 0));
                AssertPreparedOneCommandAtATime(x => strategy.InsertRangeCommands(connection, x, true, 2, 0));
                AssertPreparedOneCommandAtATime(x => strategy.UpsertRangeCommands(connection, x, false, 2, 0));
                AssertPreparedOneCommandAtATime(x => strategy.UpsertRangeCommands(connection, x, true, 2, 0));
            }
        }
    }
}
