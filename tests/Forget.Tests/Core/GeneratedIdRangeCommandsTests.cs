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
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace Forget.Tests.Core
{
    /// <summary>
    /// The commands <c>InsertRangeCommands</c> builds with <c>populateIds</c>. Each database inserts the rows in the form for
    /// which it guarantees which key belongs to which row: one <c>INSERT</c> per row in the same command, or an ordered one.
    /// </summary>
    public class GeneratedIdRangeCommandsTests
    {
        private static readonly MySqlConnection _mySql = new("Server=db1;Database=Sales;User ID=u;Password=p");
        private static readonly OracleConnection _oracle = new("User Id=SALES;Password=p;Data Source=db1:1521/XEPDB1");
        private static readonly NpgsqlConnection _postgreSql = new("Host=db1;Database=Sales;Username=u;Password=p");
        private static readonly SqliteConnection _sqlite = new("Data Source=sales.db");
        private static readonly SqlConnection _sqlServer = new("Server=db1;Database=Sales;User Id=u;Password=p");

        [Table("Products", Schema = "shop")]
        private sealed class Product
        {
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Id { get; set; }

            public string Name { get; set; } = string.Empty;

            [Column("UnitPrice")]
            public decimal? Price { get; set; }
        }

        /// <summary>A key that is not a number, and a column with the name Forget gives to the position of a row.</summary>
        [Table("Documents")]
        private sealed class Document
        {
            [Key]
            [Column("DocumentId")]
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public Guid Id { get; set; }

            public int RowIndex { get; set; }
        }

        private sealed class NotGenerated
        {
            public int Id { get; set; }

            public string Name { get; set; } = string.Empty;
        }

        private sealed class WithoutSetter
        {
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Id { get; }

            public string Name { get; set; } = string.Empty;
        }

        private static Product[] NewProducts(int count) => [.. Enumerable.Range(0, count).Select(x => new Product { Name = $"name {x}", Price = x % 2 == 0 ? null : x })];

        private static string Lines(string sql) => sql.ReplaceLineEndings("\n").TrimEnd('\n');

        [Fact]
        public void MySql_InsertsEachRowAndSelectsItsKey()
        {
            DbCommandInfo command = Assert.Single(_mySql.InsertRangeCommands(NewProducts(2), populateIds: true));

            Assert.Equal(Lines("""
                DO LAST_INSERT_ID(0);
                INSERT INTO `shop`.`Products` (
                    `Name`,
                    `UnitPrice`
                )
                VALUES (
                    @Name_0,
                    @Price_0
                );

                SELECT
                    NULLIF(CAST(LAST_INSERT_ID() AS SIGNED), 0) AS `Id`;

                DO LAST_INSERT_ID(0);
                INSERT INTO `shop`.`Products` (
                    `Name`,
                    `UnitPrice`
                )
                VALUES (
                    @Name_1,
                    @Price_1
                );

                SELECT
                    NULLIF(CAST(LAST_INSERT_ID() AS SIGNED), 0) AS `Id`;
                """), Lines(command.Sql));
            Assert.Equal(["Name_0", "Price_0", "Name_1", "Price_1"], command.Parameters!.ParameterNames);
        }

        [Fact]
        public void Oracle_InsertsTheRowsAsArraysAndReturnsTheKeysInAParameter()
        {
            Product[] products = NewProducts(2);
            DbCommandInfo command = Assert.Single(_oracle.InsertRangeCommands(products, populateIds: true));

            Assert.Equal(Lines("""
                INSERT INTO "shop"."Products" (
                    "Name",
                    "UnitPrice"
                )
                VALUES (
                    :Name,
                    :Price
                )
                RETURNING "Id" INTO :p_0
                """), Lines(command.Sql));
            Assert.Equal(["Name", "Price", "p_0"], command.Parameters!.ParameterNames);
            Assert.Equal(products.Select(x => x.Name), command.Parameters.Get<IReadOnlyList<object?>>("Name"));
        }

        [Fact]
        public void PostgreSql_InsertsEachRowAndReturnsItsKey()
        {
            DbCommandInfo command = Assert.Single(_postgreSql.InsertRangeCommands(NewProducts(2), populateIds: true));

            Assert.Equal(Lines("""
                INSERT INTO "shop"."Products" (
                    "Name",
                    "UnitPrice"
                )
                VALUES (
                    @Name_0,
                    @Price_0
                )
                RETURNING "Id";

                INSERT INTO "shop"."Products" (
                    "Name",
                    "UnitPrice"
                )
                VALUES (
                    @Name_1,
                    @Price_1
                )
                RETURNING "Id";
                """), Lines(command.Sql));
        }

        [Fact]
        public void Sqlite_InsertsEachRowWithACommandOfItsOwn()
        {
            Product[] products = NewProducts(2);
            IReadOnlyList<DbCommandInfo> commands = _sqlite.InsertRangeCommands(products, populateIds: true);

            Assert.Equal(2, commands.Count);
            Assert.All(commands, x => Assert.Equal(Lines("""
                INSERT INTO "shop"."Products" (
                    "Name",
                    "UnitPrice"
                )
                VALUES (
                    @Name,
                    @Price
                )
                RETURNING "Id" AS "Id";
                """), Lines(x.Sql)));
            Assert.Equal(products.Select(x => (x.Name, x.Price)), commands.Select(x => (x.Parameters!.Get<string>("Name"), x.Parameters!.Get<decimal?>("Price"))));
        }

        [Fact]
        public void SqlServer_WithAnIdentityKey_InsertsTheRowsInOrderAndReadsTheKeysInTheOrderTheyWereGenerated()
        {
            DbCommandInfo command = Assert.Single(_sqlServer.InsertRangeCommands(NewProducts(2), populateIds: true));

            Assert.Equal(Lines("""
                DECLARE @p_0 TABLE ([Id] DECIMAL(38, 0));
                INSERT INTO [shop].[Products] (
                    [Name],
                    [UnitPrice]
                )
                OUTPUT INSERTED.[Id] INTO @p_0
                SELECT
                    [Name],
                    [UnitPrice]
                FROM (
                    VALUES
                        (0, @Name_0, @Price_0),
                        (1, @Name_1, @Price_1)
                ) AS [Source] ([RowIndex], [Name], [UnitPrice])
                ORDER BY
                    [RowIndex];

                SELECT
                    IIF(SCOPE_IDENTITY() IN (MIN([Id]) OVER (), MAX([Id]) OVER ()), [Id], NULL) AS [Id]
                FROM
                    @p_0
                ORDER BY
                    IIF(SCOPE_IDENTITY() = MAX([Id]) OVER (), [Id], -[Id]);
                """), Lines(command.Sql));
        }

        [Fact]
        public void SqlServer_WithAnotherKey_InsertsEachRowAndCollectsItsKey()
        {
            DbCommandInfo command = Assert.Single(_sqlServer.InsertRangeCommands([new Document(), new Document()], populateIds: true));

            Assert.Equal(Lines("""
                DECLARE @p_0 TABLE ([RowIndex_] INT IDENTITY, [DocumentId] SQL_VARIANT);
                INSERT INTO [Documents] (
                    [RowIndex]
                )
                OUTPUT INSERTED.[DocumentId] INTO @p_0 ([DocumentId])
                VALUES (
                    @RowIndex_0
                );

                INSERT INTO [Documents] (
                    [RowIndex]
                )
                OUTPUT INSERTED.[DocumentId] INTO @p_0 ([DocumentId])
                VALUES (
                    @RowIndex_1
                );

                SELECT
                    [DocumentId]
                FROM
                    @p_0
                ORDER BY
                    [RowIndex_];
                """), Lines(command.Sql));
        }

        [Fact]
        public void EveryCommand_HasTheRowsOfItsBatchAndTheSameSql()
        {
            Product[] products = NewProducts(30);

            Assert.All([_mySql.InsertRangeCommands(products, true, 10), _oracle.InsertRangeCommands(products, true, 10), _postgreSql.InsertRangeCommands(products, true, 10), _sqlServer.InsertRangeCommands(products, true, 10)], x =>
            {
                Assert.Equal(3, x.Count);
                Assert.All(x, y => Assert.Same(x[0].Sql, y.Sql));
                Assert.Equal(["name 0", "name 10", "name 20"], x.Select(y => y.Parameters!.ParameterNames.Contains("Name") ? y.Parameters.Get<IReadOnlyList<object?>>("Name")[0] : y.Parameters.Get<string>("Name_0")));
            });
        }

        [Fact]
        public void WithoutPopulateIds_TheCommandsAreTheUsualOnes()
        {
            using NpgsqlConnection postgreSql = new("Host=db1;Database=Inserts;Username=u;Password=p");
            Product[] products = NewProducts(2);

            DbColumnInfoCache<Product>.Add(Forget.PostgreSql.Strategies.SqlDialectStrategy.Instance.GetConnectionId(postgreSql), EntityInfoCache<Product>.ColumnNamesByPropertyName.Values.ToDictionary(x => x, x => new DbColumnInfo { Name = x, DataType = "text", IsScalar = true }));

            Assert.DoesNotContain("LAST_INSERT_ID", Assert.Single(_mySql.InsertRangeCommands(products)).Sql);
            Assert.DoesNotContain("RETURNING", Assert.Single(postgreSql.InsertRangeCommands(products)).Sql);
            Assert.All(_sqlite.InsertRangeCommands(products), x => Assert.DoesNotContain("RETURNING", x.Sql));
            Assert.DoesNotContain("OUTPUT", Assert.Single(_sqlServer.InsertRangeCommands(products)).Sql);
        }

        private static void AssertFails<TEntity>(string message, params TEntity[] entities) where TEntity : class
        {
            Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => _mySql.InsertRangeCommands(entities, populateIds: true)).Message);
            Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => _oracle.InsertRangeCommands(entities, populateIds: true)).Message);
            Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => _postgreSql.InsertRangeCommands(entities, populateIds: true)).Message);
            Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => _sqlite.InsertRangeCommands(entities, populateIds: true)).Message);
            Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => _sqlServer.InsertRangeCommands(entities, populateIds: true)).Message);
        }

        [Fact]
        public void AKeyThatCannotBeSet_Fails_AlsoWithoutEntities()
        {
            AssertFails("must be marked with [DatabaseGenerated] and have a setter", new NotGenerated());
            AssertFails("must be marked with [DatabaseGenerated] and have a setter", new WithoutSetter());
            AssertFails<NotGenerated>("must be marked with [DatabaseGenerated] and have a setter");
        }

        [Fact]
        public void AKeyTheDatabaseCannotReturn_Fails()
        {
            Assert.Contains("this database can't return", Assert.Throws<InvalidOperationException>(() => _mySql.InsertRangeCommands([new Document()], populateIds: true)).Message);
            Assert.Contains("this database can't return", Assert.Throws<InvalidOperationException>(() => _oracle.InsertRangeCommands([new Document()], populateIds: true)).Message);
            Assert.Single(_postgreSql.InsertRangeCommands([new Document()], populateIds: true));
            Assert.Single(_sqlite.InsertRangeCommands([new Document()], populateIds: true));
            Assert.Single(_sqlServer.InsertRangeCommands([new Document()], populateIds: true));
        }
    }
}
