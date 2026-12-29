using Forget.Core.Caching;
using Forget.Core.Models;
using Forget.MySql.Extensions;
using Forget.Oracle.Extensions;
using Forget.PostgreSql.Extensions;
using Forget.SqlServer.Extensions;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Oracle.ManagedDataAccess.Client;
using System.ComponentModel.DataAnnotations.Schema;


namespace Forget.Tests.Core
{
    /// <summary>
    /// A multi-row command sends the values of the columns it writes or looks for, and nothing else: a column the database
    /// computes, or the generated identifier when the rows are matched by another key, would only take room.
    /// </summary>
    public class RangeColumnsTests
    {
        [Table("Stock", Schema = "dbo")]
        private sealed class Stock
        {
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Id { get; set; }

            [UpsertKey]
            public string Code { get; set; } = string.Empty;

            public int Quantity { get; set; }

            [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
            public int Total { get; set; }
        }

        private static readonly Stock[] _stocks = [new() { Id = 1, Code = "a", Quantity = 2, Total = 3 }];

        private static void AssertColumns(string expected, IReadOnlyList<DbCommandInfo> commands)
        {
            DbCommandInfo command = Assert.Single(commands);

            Assert.Equal(expected.Split(' ').Order(), command.Parameters!.ParameterNames.Select(x => x.Split('_')[0]).Order());
            Assert.DoesNotContain("Total", command.Sql);
        }

        [Fact]
        public void ARangeWrite_SendsOnlyTheColumnsItUses()
        {
            using MySqlConnection mySql = new("Server=db1;Database=Columns;User ID=u;Password=p");
            using OracleConnection oracle = new("User Id=COLUMNS;Password=p;Data Source=db1:1521/XEPDB1");
            using NpgsqlConnection postgreSql = new("Host=db1;Database=Columns;Username=u;Password=p");
            using SqlConnection sqlServer = new("Server=db1;Database=Columns;User Id=u;Password=p");
            Dictionary<string, DbColumnInfo> columns = typeof(Stock).GetProperties().ToDictionary(x => x.Name, x => new DbColumnInfo { Name = x.Name, DataType = "text", IsScalar = true });

            DbColumnInfoCache<Stock>.Add(Forget.Oracle.Strategies.SqlDialectStrategy.Instance.GetConnectionId(oracle), columns);
            DbColumnInfoCache<Stock>.Add(Forget.PostgreSql.Strategies.SqlDialectStrategy.Instance.GetConnectionId(postgreSql), columns);

            Assert.All([mySql.UpdateRangeCommands(_stocks), oracle.UpdateRangeCommands(_stocks), postgreSql.UpdateRangeCommands(_stocks), sqlServer.UpdateRangeCommands(_stocks)], x => AssertColumns("Id Code Quantity", x));
            Assert.All([mySql.InsertRangeCommands(_stocks), oracle.InsertRangeCommands(_stocks), postgreSql.InsertRangeCommands(_stocks), sqlServer.InsertRangeCommands(_stocks)], x => AssertColumns("Code Quantity", x));
            Assert.All([mySql.UpsertRangeCommands(_stocks), oracle.UpsertRangeCommands(_stocks), postgreSql.UpsertRangeCommands(_stocks), sqlServer.UpsertRangeCommands(_stocks)], x => AssertColumns("Code Quantity", x));
            AssertColumns("Code Quantity", sqlServer.UpsertRangeCommands(_stocks, populateIds: true));
        }

        [Fact]
        public void DeleteRange_SkipsTheEntitiesWithoutAKey()
        {
            using MySqlConnection mySql = new("Server=db1;Database=Columns;User ID=u;Password=p");

            DbCommandInfo command = Assert.Single(mySql.DeleteRangeCommands<OptionalKey>([new() { Id = null }, new() { Id = 5 }, new() { Id = null }]));

            Assert.Equal([5], command.Parameters!.Get<int[]>("IdArray_0_"));
            Assert.Empty(mySql.DeleteRangeCommands<OptionalKey>([new() { Id = null }]));
        }

        private sealed class OptionalKey
        {
            public int? Id { get; set; }
        }
    }
}
