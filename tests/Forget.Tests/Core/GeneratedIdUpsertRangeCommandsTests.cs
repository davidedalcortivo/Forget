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
    /// The commands <c>UpsertRangeCommands</c> builds with <c>populateIds</c>. They write the rows in the order of the entities:
    /// each with the statement of <c>Upsert</c>, or, on SQL Server with a numeric key, all together.
    /// </summary>
    public class GeneratedIdUpsertRangeCommandsTests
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

            [UpsertKey]
            [Column("Code")]
            public string Sku { get; set; } = string.Empty;

            [Column("UnitPrice")]
            public decimal? Price { get; set; }
        }

        private sealed class Order
        {
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Id { get; set; }

            [UpsertKey]
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Number { get; set; }

            public string? Note { get; set; }
        }

        /// <summary>A key that is not a number, and a column with the name Forget gives to the position of a row.</summary>
        [Table("Documents")]
        private sealed class Document
        {
            [Key]
            [Column("DocumentId")]
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public Guid Id { get; set; }

            [UpsertKey]
            public int RowIndex { get; set; }

            public string? Note { get; set; }
        }

        private sealed class NotGenerated
        {
            public int Id { get; set; }

            [UpsertKey]
            public string Sku { get; set; } = string.Empty;

            public string? Note { get; set; }
        }

        private static Product[] NewProducts(int count) => [.. Enumerable.Range(0, count).Select(x => new Product { Sku = $"sku {x}", Price = x % 2 == 0 ? null : x })];

        private static string Lines(string sql) => sql.ReplaceLineEndings("\n").TrimEnd('\n');

        private static string Repeat(string sql) => $"{sql}\n\n{sql.Replace("_0", "_1")}";

        [Fact]
        public void MySql_UpsertsEachRowAndSelectsItsKey()
        {
            DbCommandInfo command = Assert.Single(_mySql.UpsertRangeCommands(NewProducts(2), populateIds: true));

            Assert.Equal(Repeat(Lines("""
                DO LAST_INSERT_ID(0);
                INSERT INTO `shop`.`Products` (
                    `Code`,
                    `UnitPrice`
                )
                VALUES (
                    @Sku_0,
                    @Price_0
                ) AS `new`
                ON DUPLICATE KEY UPDATE
                    `UnitPrice` = `new`.`UnitPrice`,
                    `Id` = IF(LAST_INSERT_ID(`shop`.`Products`.`Id`), `shop`.`Products`.`Id`, `shop`.`Products`.`Id`);

                SELECT
                    NULLIF(CAST(LAST_INSERT_ID() AS SIGNED), 0) AS `Id`;
                """)), Lines(command.Sql));
            Assert.Equal(["Sku_0", "Price_0", "Sku_1", "Price_1"], command.Parameters!.ParameterNames);
        }

        [Fact]
        public void MySql_WithAnUpsertKeyTheDatabaseGenerates_UpdatesTheRowAndInsertsItIfThereIsNone()
        {
            Order order = new() { Number = 5 };
            string sql = Lines("""
                DO LAST_INSERT_ID(0);
                UPDATE `Order`
                SET
                    `Note` = @Note,
                    `Id` = IF(LAST_INSERT_ID(`Order`.`Id`), `Order`.`Id`, `Order`.`Id`)
                WHERE
                    (
                        `Number` = @Number
                        OR (`Number` IS NULL AND @Number IS NULL)
                    );

                INSERT INTO `Order` (
                    `Note`
                )
                SELECT
                    @Note
                WHERE NOT EXISTS (
                    SELECT
                        1
                    FROM
                        `Order`
                    WHERE
                        (
                            `Number` = @Number
                            OR (`Number` IS NULL AND @Number IS NULL)
                        )
                )
                ON DUPLICATE KEY UPDATE
                    `Note` = @Note,
                    `Id` = IF(LAST_INSERT_ID(`Order`.`Id`), `Order`.`Id`, `Order`.`Id`);

                SELECT
                    NULLIF(CAST(LAST_INSERT_ID() AS SIGNED), 0) AS `Id`;
                """);

            Assert.Equal(sql, Lines(_mySql.UpsertCommand(order).Sql));
            Assert.Equal(sql.Replace("@Note", "@Note_0").Replace("@Number", "@Number_0"), Lines(Assert.Single(_mySql.UpsertRangeCommands([order], populateIds: true)).Sql));
        }

        [Fact]
        public void Oracle_UpsertsEachRowInABlockAndReturnsItsKeyInAParameter()
        {
            DbCommandInfo command = Assert.Single(_oracle.UpsertRangeCommands(NewProducts(2), populateIds: true));

            string rows = Repeat("""
                    UPDATE "shop"."Products"
                    SET
                        "UnitPrice" = :Price_0
                    WHERE
                        (
                            "Code" = :Sku_0
                            OR ("Code" IS NULL AND :Sku_0 IS NULL)
                        )
                    RETURNING MAX("Id") INTO :p_0_#;
                    :p_1 := :p_1 + SQL%ROWCOUNT;

                    IF SQL%ROWCOUNT = 0 THEN
                        INSERT INTO "shop"."Products" (
                            "Code",
                            "UnitPrice"
                        )
                        VALUES (
                            :Sku_0,
                            :Price_0
                        )
                        RETURNING "Id" INTO :p_0_#;
                        :p_1 := :p_1 + SQL%ROWCOUNT;
                    END IF;
                """.ReplaceLineEndings("\n").Replace("_#", "_0").Replace(":p_0_0", ":p_#_0")).Replace("p_#", "p_0");

            Assert.Equal($"BEGIN\n    :p_1 := 0;\n\n{rows}\nEND;", Lines(command.Sql));
            Assert.Equal(["p_1", "p_0_0", "Price_0", "Sku_0", "p_0_1", "Price_1", "Sku_1"], command.Parameters!.ParameterNames);
        }

        [Fact]
        public void PostgreSql_UpsertsEachRowAndReturnsItsKey()
        {
            DbCommandInfo command = Assert.Single(_postgreSql.UpsertRangeCommands(NewProducts(2), populateIds: true));

            Assert.Equal(Repeat(Lines("""
                INSERT INTO "shop"."Products" (
                    "Code",
                    "UnitPrice"
                )
                VALUES (
                    @Sku_0,
                    @Price_0
                )
                ON CONFLICT ("Code") DO UPDATE SET
                    "UnitPrice" = EXCLUDED."UnitPrice"
                RETURNING "Id";
                """)), Lines(command.Sql));
        }

        [Fact]
        public void Sqlite_UpsertsEachRowWithACommandOfItsOwn()
        {
            IReadOnlyList<DbCommandInfo> commands = _sqlite.UpsertRangeCommands(NewProducts(2), populateIds: true);

            Assert.All(commands, x => Assert.Equal(Lines("""
                INSERT INTO "shop"."Products" (
                    "Code",
                    "UnitPrice"
                )
                VALUES (
                    @Sku,
                    @Price
                )
                ON CONFLICT ("Code") DO UPDATE SET
                    "UnitPrice" = EXCLUDED."UnitPrice"
                RETURNING "Id" AS "Id";
                """), Lines(x.Sql)));
            Assert.Equal(["sku 0", "sku 1"], commands.Select(x => x.Parameters!.Get<string>("Sku")));
        }

        [Fact]
        public void Sqlite_WithAnUpsertKeyTheDatabaseGenerates_UpdatesTheRowAndInsertsItIfThereIsNone()
        {
            Order order = new() { Number = 5 };
            string sql = Lines("""
                UPDATE "Order"
                SET
                    "Note" = @Note
                WHERE
                    "Number" IS @Number
                RETURNING "Id" AS "Id";

                INSERT INTO "Order" (
                    "Note"
                )
                SELECT
                    @Note
                WHERE NOT EXISTS (
                    SELECT
                        1
                    FROM
                        "Order"
                    WHERE
                        "Number" IS @Number
                )
                RETURNING "Id" AS "Id";
                """);

            Assert.Equal(sql, Lines(_sqlite.UpsertCommand(order).Sql));
            Assert.Equal(sql, Lines(Assert.Single(_sqlite.UpsertRangeCommands([order], populateIds: true)).Sql));
            Assert.Equal(sql.Replace("\nRETURNING \"Id\" AS \"Id\"", string.Empty), Lines(Assert.Single(_sqlite.UpsertRangeCommands([order])).Sql));
        }

        [Fact]
        public void SqlServer_WithAnIdentityKey_UpsertsTheRowsTogetherAndReadsTheKeysInTheOrderOfTheEntities()
        {
            DbCommandInfo command = Assert.Single(_sqlServer.UpsertRangeCommands(NewProducts(2), populateIds: true));

            Assert.Equal(Lines("""
                DECLARE @p_0 TABLE ([Id] DECIMAL(38, 0));
                UPDATE [Target]
                SET
                    [UnitPrice] = [Source].[UnitPrice]
                FROM
                    [shop].[Products] AS [Target]
                    WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN (
                    VALUES
                        (0, @Sku_0, @Price_0),
                        (1, @Sku_1, @Price_1)
                ) AS [Source] ([RowIndex], [Code], [UnitPrice])
                ON
                    (
                        [Target].[Code] = [Source].[Code]
                        OR ([Target].[Code] IS NULL AND [Source].[Code] IS NULL)
                    );

                INSERT INTO [shop].[Products] (
                    [Code],
                    [UnitPrice]
                )
                OUTPUT INSERTED.[Id] INTO @p_0
                SELECT
                    [Code] AS [Sku],
                    [UnitPrice] AS [Price]
                FROM (
                    VALUES
                        (0, @Sku_0, @Price_0),
                        (1, @Sku_1, @Price_1)
                ) AS [Source] ([RowIndex], [Code], [UnitPrice])
                WHERE NOT EXISTS (
                    SELECT
                        1
                    FROM
                        [shop].[Products] AS [Target]
                        WITH (UPDLOCK, HOLDLOCK)
                    WHERE
                        (
                            [Target].[Code] = [Source].[Code]
                            OR ([Target].[Code] IS NULL AND [Source].[Code] IS NULL)
                        )
                )
                ORDER BY
                    [RowIndex];

                SELECT
                    COALESCE([Target].[Id], [Inserted].[Id]) AS [Id]
                FROM (
                    SELECT
                        [Source].[RowIndex],
                        MAX([Target].[Id]) AS [Id],
                        ROW_NUMBER() OVER (PARTITION BY IIF(MAX([Target].[Id]) IS NULL, 0, 1) ORDER BY [Source].[RowIndex]) AS [Position]
                    FROM (
                        VALUES
                            (0, @Sku_0),
                            (1, @Sku_1)
                    ) AS [Source] ([RowIndex], [Code])
                    LEFT JOIN [shop].[Products] AS [Target]
                    ON
                        (
                            [Target].[Code] = [Source].[Code]
                            OR ([Target].[Code] IS NULL AND [Source].[Code] IS NULL)
                        )
                        AND
                        NOT EXISTS (
                            SELECT
                                1
                            FROM
                                @p_0 AS [Inserted]
                            WHERE
                                [Inserted].[Id] = [Target].[Id]
                        )
                    GROUP BY
                        [Source].[RowIndex]
                ) AS [Target]
                LEFT JOIN (
                    SELECT
                        IIF(SCOPE_IDENTITY() IN (MIN([Id]) OVER (), MAX([Id]) OVER ()), [Id], NULL) AS [Id],
                        IIF(SCOPE_IDENTITY() = MAX([Id]) OVER (), ROW_NUMBER() OVER (ORDER BY [Id]), ROW_NUMBER() OVER (ORDER BY [Id] DESC)) AS [Position]
                    FROM
                        @p_0
                ) AS [Inserted]
                ON
                    [Target].[Id] IS NULL
                    AND
                    [Inserted].[Position] = [Target].[Position]
                ORDER BY
                    [Target].[RowIndex];
                """), Lines(command.Sql));
            Assert.Equal(["Sku_0", "Price_0", "Sku_1", "Price_1"], command.Parameters!.ParameterNames);
        }

        [Fact]
        public void SqlServer_WithAnotherKey_UpsertsEachRowAndCollectsItsKey()
        {
            DbCommandInfo command = Assert.Single(_sqlServer.UpsertRangeCommands([new Document(), new Document()], populateIds: true));

            string rows = Repeat(Lines("""
                UPDATE [Documents]
                WITH (UPDLOCK, HOLDLOCK)
                SET
                    [Note] = @Note_0
                OUTPUT 0, INSERTED.[DocumentId] INTO @p#0
                WHERE
                    (
                        [RowIndex] = @RowIndex_0
                        OR ([RowIndex] IS NULL AND @RowIndex_0 IS NULL)
                    );

                IF @@ROWCOUNT = 0
                BEGIN
                    INSERT INTO [Documents] (
                        [RowIndex],
                        [Note]
                    )
                    OUTPUT 0, INSERTED.[DocumentId] INTO @p#0
                    VALUES (
                        @RowIndex_0,
                        @Note_0
                    );
                END
                """));
            int second = rows.LastIndexOf("UPDATE", StringComparison.Ordinal);
            rows = (rows[..second] + rows[second..].Replace("OUTPUT 0", "OUTPUT 1")).Replace("@p#0", "@p_0");

            Assert.Equal("DECLARE @p_0 TABLE ([RowIndex_] INT, [DocumentId] SQL_VARIANT);\n" + rows + "\n\n" + Lines("""
                SELECT
                    MAX([DocumentId]) AS [DocumentId]
                FROM
                    @p_0
                GROUP BY
                    [RowIndex_]
                ORDER BY
                    [RowIndex_];
                """), Lines(command.Sql));
        }

        [Fact]
        public void EveryCommand_HasTheRowsOfItsBatchAndTheSameSql()
        {
            Product[] products = NewProducts(30);

            Assert.All([_mySql.UpsertRangeCommands(products, true, 10), _oracle.UpsertRangeCommands(products, true, 10), _postgreSql.UpsertRangeCommands(products, true, 10), _sqlServer.UpsertRangeCommands(products, true, 10)], x =>
            {
                Assert.Equal(3, x.Count);
                Assert.All(x, y => Assert.Same(x[0].Sql, y.Sql));
                Assert.Equal(["sku 0", "sku 10", "sku 20"], x.Select(y => y.Parameters!.Get<string>("Sku_0")));
            });
        }

        [Fact]
        public void ACommandWithOtherStatements_HasItsOwnSql()
        {
            Order[] orders = [.. new[] { 5, 0, 6, 0, 0, 7, 8, 0 }.Select(x => new Order { Number = x })];

            Assert.All<Func<Order[], IReadOnlyList<DbCommandInfo>>>([x => _mySql.UpsertRangeCommands(x, true, 2), x => _postgreSql.UpsertRangeCommands(x, true, 2)], x =>
            {
                IReadOnlyList<DbCommandInfo> commands = x(orders);

                Assert.Equal(orders.Chunk(2).Select(y => Assert.Single(x(y)).Sql), commands.Select(y => y.Sql));
                Assert.Same(commands[0].Sql, commands[1].Sql);
                Assert.NotEqual(commands[1].Sql, commands[2].Sql);
                Assert.Equal(commands[0].Sql, commands[3].Sql);
            });
        }

        [Fact]
        public void WithoutPopulateIds_TheCommandsAreTheUsualOnes()
        {
            using NpgsqlConnection postgreSql = new("Host=db1;Database=Upserts;Username=u;Password=p");
            Product[] products = NewProducts(2);

            DbColumnInfoCache<Product>.Add(Forget.PostgreSql.Strategies.SqlDialectStrategy.Instance.GetConnectionId(postgreSql), EntityInfoCache<Product>.ColumnNamesByPropertyName.Values.ToDictionary(x => x, x => new DbColumnInfo { Name = x, DataType = "text", IsScalar = true }));

            Assert.DoesNotContain("LAST_INSERT_ID", Assert.Single(_mySql.UpsertRangeCommands(products)).Sql);
            Assert.DoesNotContain("LAST_INSERT_ID", Assert.Single(_mySql.UpsertRangeCommands([new Order { Number = 5 }])).Sql);
            Assert.DoesNotContain("RETURNING", Assert.Single(postgreSql.UpsertRangeCommands(products)).Sql);
            Assert.All(_sqlite.UpsertRangeCommands(products), x => Assert.DoesNotContain("RETURNING", x.Sql));
            Assert.DoesNotContain("OUTPUT", Assert.Single(_sqlServer.UpsertRangeCommands(products)).Sql);
        }

        [Fact]
        public void AKeyThatCannotBeSet_Fails_AlsoWithoutEntities()
        {
            Assert.All<Func<object>>([
                () => _mySql.UpsertRangeCommands([new NotGenerated()], populateIds: true),
                () => _oracle.UpsertRangeCommands([new NotGenerated()], populateIds: true),
                () => _postgreSql.UpsertRangeCommands([new NotGenerated()], populateIds: true),
                () => _sqlite.UpsertRangeCommands([new NotGenerated()], populateIds: true),
                () => _sqlServer.UpsertRangeCommands([new NotGenerated()], populateIds: true),
                () => _sqlServer.UpsertRangeCommands(Array.Empty<NotGenerated>(), populateIds: true)
            ], x => Assert.Contains("must be marked with [DatabaseGenerated] and have a setter", Assert.Throws<InvalidOperationException>(x).Message));
        }

        [Fact]
        public void AKeyTheDatabaseCannotReturn_Fails()
        {
            Assert.Contains("this database can't return", Assert.Throws<InvalidOperationException>(() => _mySql.UpsertRangeCommands([new Document()], populateIds: true)).Message);
            Assert.Contains("this database can't return", Assert.Throws<InvalidOperationException>(() => _oracle.UpsertRangeCommands([new Document()], populateIds: true)).Message);
            Assert.Single(_postgreSql.UpsertRangeCommands([new Document()], populateIds: true));
            Assert.Single(_sqlite.UpsertRangeCommands([new Document()], populateIds: true));
            Assert.Single(_sqlServer.UpsertRangeCommands([new Document()], populateIds: true));
        }
    }
}
