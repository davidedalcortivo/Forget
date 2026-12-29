using Dapper;
using Microsoft.Data.Sqlite;


namespace Forget.Tests.Sqlite
{
    /// <summary>
    /// Creates one real SQLite database, a file in the temporary folder, and the tables the integration tests run against.
    /// A file rather than memory, so that several connections can write to it at the same time.
    /// </summary>
    public sealed class SqliteFixture : IAsyncLifetime
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"forget-sqlite-{Guid.NewGuid():N}");

        public SqliteConnection Connection { get; private set; } = null!;

        public string ConnectionString { get; private set; } = null!;

        /// <summary>The connection string of another database file (<c>tenant_a</c>, <c>tenant_b</c>).</summary>
        public string ConnectionStringFor(string database) => new SqliteConnectionStringBuilder { DataSource = Path.Combine(_folder, $"{database}.db") }.ConnectionString;

        public async ValueTask InitializeAsync()
        {
            SqlMapper.AddTypeHandler(new SqliteTypeHandler<DateOnly>());
            SqlMapper.AddTypeHandler(new SqliteTypeHandler<DateTimeOffset>());
            SqlMapper.AddTypeHandler(new SqliteTypeHandler<decimal>());
            SqlMapper.AddTypeHandler(new SqliteTypeHandler<Guid>());
            SqlMapper.AddTypeHandler(new SqliteTypeHandler<TimeOnly>());
            SqlMapper.AddTypeHandler(new SqliteTypeHandler<TimeSpan>());

            Directory.CreateDirectory(_folder);

            ConnectionString = ConnectionStringFor("forget");
            Connection = new SqliteConnection(ConnectionString);
            await Connection.OpenAsync();

            await Connection.ExecuteAsync("""
                PRAGMA journal_mode = WAL;

                CREATE TABLE "Widget" (
                    "Id" INTEGER PRIMARY KEY,
                    "Name" TEXT NOT NULL,
                    "Nickname" TEXT NULL,
                    "Quantity" INTEGER NULL,
                    "IsActive" INTEGER NOT NULL,
                    "Price" REAL NOT NULL
                );

                CREATE TABLE "ComputedRow" (
                    "Id" INTEGER PRIMARY KEY AUTOINCREMENT,
                    "Code" TEXT NOT NULL UNIQUE,
                    "Quantity" INTEGER NOT NULL,
                    "Price" REAL NOT NULL,
                    "Total" REAL GENERATED ALWAYS AS ("Quantity" * "Price") STORED
                );

                CREATE TABLE "UpsertProduct" (
                    "Id" INTEGER PRIMARY KEY AUTOINCREMENT,
                    "Sku" TEXT NOT NULL UNIQUE,
                    "Name" TEXT NOT NULL,
                    "Stock" INTEGER NOT NULL
                );

                CREATE TABLE "TypeMatrix" (
                    "Id" INTEGER PRIMARY KEY,
                    "BigValue" INTEGER NOT NULL,
                    "SmallValue" INTEGER NOT NULL,
                    "DoubleValue" REAL NOT NULL,
                    "SingleValue" REAL NOT NULL,
                    "DecimalValue" REAL NOT NULL,
                    "Flag" INTEGER NOT NULL,
                    "Label" TEXT NOT NULL,
                    "Moment" TEXT NOT NULL,
                    "OffsetMoment" TEXT NOT NULL,
                    "CalendarDay" TEXT NOT NULL,
                    "TimeOfDay" TEXT NOT NULL,
                    "Duration" TEXT NOT NULL,
                    "Identifier" TEXT NOT NULL UNIQUE,
                    "Kind" INTEGER NOT NULL,
                    "Payload" BLOB NOT NULL,
                    "NullableBig" INTEGER NULL,
                    "NullableMoment" TEXT NULL,
                    "NullableGuid" TEXT NULL,
                    "NullableKind" INTEGER NULL,
                    "NullableLabel" TEXT NULL
                );

                -- 10 is kept as a whole number and 12.5 as a fractional one, in the same column.
                CREATE TABLE "PriceRow" ("Id" INTEGER PRIMARY KEY, "Price" DECIMAL(18,2) NOT NULL, "Discount" NUMERIC NULL);

                CREATE TABLE "EnumIdRow" ("Id" INTEGER PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE "GuidIdRow" ("Id" TEXT PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE "StringIdRow" ("Code" TEXT PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE "BinaryIdRow" ("Id" BLOB PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE "NumericRow" ("Id" INTEGER PRIMARY KEY, "DoubleValue" REAL NOT NULL, "SingleValue" REAL NOT NULL);
                CREATE TABLE "ParameterNameRow" ("Id" INTEGER PRIMARY KEY, "Address" TEXT NOT NULL, "Address2" TEXT NOT NULL);
                CREATE TABLE "ByteListRow" ("Id" INTEGER PRIMARY KEY, "Code" INTEGER NOT NULL, "Status" INTEGER NOT NULL);
                INSERT INTO "ByteListRow" VALUES (1, 1, 1), (2, 2, 2), (3, 3, 3);
                CREATE TABLE "AggregateRow" ("Id" INTEGER PRIMARY KEY, "Quantity" INTEGER NOT NULL, "Total" INTEGER NOT NULL, "Ratio" REAL NOT NULL);
                INSERT INTO "AggregateRow" VALUES (1, 10, 100, 0.5), (2, 20, 200, 1.5), (3, 30, 300, 2.5);

                -- A schema is an attached database.
                ATTACH DATABASE ':memory:' AS "Odd ""Schema";
                CREATE TABLE "Odd ""Schema"."Order ""Details" (
                    "Id" INTEGER PRIMARY KEY,
                    "Line Name" TEXT NOT NULL,
                    "Città" TEXT NOT NULL,
                    "Code#$" INTEGER NOT NULL,
                    "2nd-Value" INTEGER NOT NULL,
                    "_Flag" INTEGER NOT NULL,
                    "Back\slash" TEXT NOT NULL,
                    "Email@Work:Port?Cost$" TEXT NOT NULL,
                    "Dot.Name" TEXT NOT NULL,
                    "Quote""Name" TEXT NOT NULL
                );

                -- Keys the database generates: a number, a text, and triggers that skip the row.
                CREATE TABLE "GeneratedInt" ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "Name" TEXT NOT NULL UNIQUE);
                CREATE TABLE "GeneratedConcurrent" ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "Name" TEXT NOT NULL);
                CREATE TABLE "BinaryRow" ("Id" INTEGER PRIMARY KEY, "Hash" BLOB, "Data" BLOB);
                CREATE TABLE "GeneratedLong" ("Number" INTEGER PRIMARY KEY AUTOINCREMENT, "Name" TEXT NOT NULL);
                INSERT INTO sqlite_sequence VALUES ('GeneratedInt', 999), ('GeneratedLong', 4999999999);
                CREATE TABLE "GeneratedGuid" ("Id" TEXT DEFAULT (hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-' || hex(randomblob(2)) || '-' || hex(randomblob(2)) || '-' || hex(randomblob(6))) PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE "GeneratedPublicId" ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "PublicId" TEXT NOT NULL DEFAULT (hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-' || hex(randomblob(2)) || '-' || hex(randomblob(2)) || '-' || hex(randomblob(6))) UNIQUE, "Name" TEXT NOT NULL UNIQUE, "Stock" INTEGER NOT NULL);
                CREATE TABLE "GeneratedSkipped" ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "Name" TEXT NOT NULL);
                CREATE TRIGGER skip_row BEFORE INSERT ON "GeneratedSkipped" WHEN NEW."Name" NOT LIKE 'kept%' BEGIN SELECT RAISE(IGNORE); END;
                CREATE TABLE "GeneratedUnchanged" ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "Name" TEXT NOT NULL);
                CREATE TRIGGER skip_unchanged BEFORE UPDATE ON "GeneratedUnchanged" WHEN NEW."Name" = OLD."Name" BEGIN SELECT RAISE(IGNORE); END;
                CREATE TABLE "GeneratedTypes" ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "Number" INTEGER, "Price" REAL, "Moment" TEXT, "Flag" INTEGER, "Data" BLOB, "Note" TEXT);
                """);

            // A file per tenant. The columns are in a different order in each, so a statement built from one tenant's columns
            // would write the other's in the wrong place.
            await using SqliteConnection tenantA = new(ConnectionStringFor("tenant_a"));
            await tenantA.ExecuteAsync("""
                CREATE TABLE "TenantRow" ("Id" INTEGER PRIMARY KEY, "Name" TEXT NOT NULL, "Amount" INTEGER NOT NULL);
                INSERT INTO "TenantRow" VALUES (1, 'tenant_a', 10), (2, 'tenant_a', 10);
                """);

            await using SqliteConnection tenantB = new(ConnectionStringFor("tenant_b"));
            await tenantB.ExecuteAsync("""
                CREATE TABLE "TenantRow" ("Id" INTEGER PRIMARY KEY, "Amount" INTEGER NOT NULL, "Name" TEXT NOT NULL);
                INSERT INTO "TenantRow" VALUES (1, 20, 'tenant_b'), (2, 20, 'tenant_b');
                """);
        }

        public async ValueTask DisposeAsync()
        {
            foreach (Type type in new[] { typeof(DateOnly), typeof(DateTimeOffset), typeof(decimal), typeof(Guid), typeof(TimeOnly), typeof(TimeSpan) })
                SqlMapper.AddTypeHandler(type, null!);

            await Connection.DisposeAsync();
            SqliteConnection.ClearAllPools();
            Directory.Delete(_folder, true);
        }
    }

    /// <summary>
    /// Every SQLite integration test class shares one <see cref="SqliteFixture"/>. The classes of a collection run one after
    /// the other; tests stay apart by using their own tables or disjoint <c>Id</c> ranges. They run alone, without the other
    /// providers' at the same time, since Dapper's type handlers are the same for every database.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class SqliteCollection : ICollectionFixture<SqliteFixture>
    {
        public const string Name = "Sqlite";
    }
}
