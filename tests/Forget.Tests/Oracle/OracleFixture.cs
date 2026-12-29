using Forget.Oracle.Extensions;
using Oracle.ManagedDataAccess.Client;
using Testcontainers.Oracle;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// Starts one real Oracle container (via the official <c>Testcontainers.Oracle</c> module) for the lifetime
    /// of a test class. Creates a <c>"dbo"</c> user/schema (quoted and lowercase, matching <see cref="Widget"/>'s
    /// <c>Schema = "dbo"</c> exactly, since Oracle folds unquoted identifiers to uppercase, which would not
    /// match) owning the <c>"Widget"</c> table, then calls the real <c>LoadDbCacheAsync</c> so the types of the
    /// columns (<see cref="SqlBuilderStrategyTests.GetColumns_ReadsTheTypeOfEachColumnFromTheDictionary"/>) come
    /// from an actual schema instead of hand-seeded metadata like in <see cref="InsertRangeCommandsTests"/>.
    /// </summary>
    public sealed class OracleFixture : IAsyncLifetime
    {
        private const string Password = "TestPwd_1";

        private OracleContainer _container = null!;

        public OracleConnection Connection { get; private set; } = null!;

        public string ConnectionString { get; private set; } = null!;

        /// <summary>The connection string of a user that can insert into <c>GeneratedInt</c> but not read it.</summary>
        public string InsertOnlyConnectionString { get; private set; } = null!;

        public async ValueTask InitializeAsync()
        {
            _container = new OracleBuilder("gvenzl/oracle-xe:21.3.0-slim-faststart")
                .WithPassword(Password)
                .Build();

            await _container.StartAsync();

            // The container's own connection string logs in as "oracle", an application user with no DBA
            // privileges, so it can't CREATE USER. Swap in "system" (whose password is the same ORACLE_PASSWORD),
            // and stay connected as it throughout rather than authenticating as "dbo" directly: Oracle's login
            // negotiation folds an unquoted User Id to uppercase, which would not match the case-sensitive
            // lowercase "dbo" user created below, and getting a quoted User Id right in a connection string is its
            // own can of worms. ALTER SESSION SET CURRENT_SCHEMA lets a DBA-privileged connection create objects
            // owned by another schema without ever logging in as that user.
            string connectionString = _container.GetConnectionString().Replace("User Id=oracle;", "User Id=system;");
            ConnectionString = connectionString;
            Connection = new OracleConnection(ConnectionString);
            await Connection.OpenAsync();

            await ExecuteAsync(Connection, $"CREATE USER \"dbo\" IDENTIFIED BY \"{Password}\"");
            await ExecuteAsync(Connection, "GRANT CONNECT, RESOURCE, UNLIMITED TABLESPACE TO \"dbo\"");
            await ExecuteAsync(Connection, "ALTER SESSION SET CURRENT_SCHEMA = \"dbo\"");

            // IsActive is NUMBER(1), populated from Widget.IsActive (int, not bool; see Widget for why): on the
            // Oracle XE 21.3 image this module defaults to, binding a C# bool against a NUMBER column throws
            // ORA-00932 ("NUMBER expected, got BOOLEAN"), a limitation absent on Oracle 23c.
            await ExecuteAsync(Connection, """
                CREATE TABLE "Widget" (
                    "Id" NUMBER(10) PRIMARY KEY,
                    "Name" VARCHAR2(255) NOT NULL,
                    "Nickname" VARCHAR2(255) NULL,
                    "Quantity" NUMBER(10) NULL,
                    "IsActive" NUMBER(1) NOT NULL,
                    "Price" NUMBER(18,2) NOT NULL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "HandlerRow" (
                    "Id" NUMBER(10) PRIMARY KEY,
                    "Token" RAW(16) NOT NULL,
                    "Note" VARCHAR2(50) NULL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "FlagRow" (
                    "Id" NUMBER(10) PRIMARY KEY,
                    "IsActive" NUMBER(1) NOT NULL,
                    "IsVisible" NUMBER(1) NULL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "ComputedRow" (
                    "Id" NUMBER(10) GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    "Code" VARCHAR2(50) NOT NULL UNIQUE,
                    "Quantity" NUMBER(10) NOT NULL,
                    "Price" NUMBER(18,2) NOT NULL,
                    "Total" NUMBER(18,2) GENERATED ALWAYS AS ("Quantity" * "Price") VIRTUAL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "UpsertProduct" (
                    "Id" NUMBER(10) GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    "Sku" VARCHAR2(50) NOT NULL UNIQUE,
                    "Name" VARCHAR2(100) NOT NULL,
                    "Stock" NUMBER(10) NOT NULL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "PartialRow" (
                    "Id" NUMBER(10) PRIMARY KEY,
                    "Legacy" VARCHAR2(50) DEFAULT 'legacy' NOT NULL,
                    "Qty" NUMBER(10) NOT NULL,
                    "Audit" DATE NULL,
                    "Back\slash" NUMBER(1) NULL,
                    "Odd$Name" NUMBER(1) NULL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "CastRow" (
                    "Id" NUMBER(10) PRIMARY KEY,
                    "Plain" NUMBER NULL,
                    "Scaled" NUMBER(*,2) NULL,
                    "Exact" NUMBER(18,4) NULL,
                    "Ratio" BINARY_DOUBLE NULL,
                    "Approx" FLOAT NULL,
                    "Body" CLOB NULL,
                    "Payload" BLOB NULL,
                    "Moment" TIMESTAMP(6) NULL,
                    "Day" DATE NULL,
                    "Code" CHAR(5) NULL,
                    "CharSemantic" CHAR(5 CHAR) NULL,
                    "National" NCHAR(5) NULL,
                    "Label" VARCHAR2(50) NULL,
                    "LabelChars" VARCHAR2(50 CHAR) NULL,
                    "Unicode" NVARCHAR2(20) NULL,
                    "Token" RAW(16) NULL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "StringIdRow" (
                    "Code" VARCHAR2(50) PRIMARY KEY,
                    "Name" VARCHAR2(100) NOT NULL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "BinaryIdRow" (
                    "Id" RAW(16) PRIMARY KEY,
                    "Name" VARCHAR2(100) NOT NULL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "NumericRow" (
                    "Id" NUMBER(10) PRIMARY KEY,
                    "DoubleValue" BINARY_DOUBLE NOT NULL,
                    "SingleValue" BINARY_FLOAT NOT NULL
                )
                """);

            await ExecuteAsync(Connection, """
                CREATE TABLE "ParameterNameRow" (
                    "Id" NUMBER(10) PRIMARY KEY,
                    "Address" VARCHAR2(50) NOT NULL,
                    "Address2" VARCHAR2(50) NOT NULL
                )
                """);

            await ExecuteAsync(Connection, """CREATE TABLE "ByteListRow" ("Id" NUMBER(10) PRIMARY KEY, "Code" NUMBER(3) NOT NULL, "Status" NUMBER(3) NOT NULL)""");
            await ExecuteAsync(Connection, """INSERT INTO "ByteListRow" SELECT 1, 1, 1 FROM DUAL UNION ALL SELECT 2, 2, 2 FROM DUAL UNION ALL SELECT 3, 3, 3 FROM DUAL""");

            await ExecuteAsync(Connection, """CREATE TABLE "AggregateRow" ("Id" NUMBER(10) PRIMARY KEY, "Quantity" NUMBER(10) NOT NULL, "Total" NUMBER(19) NOT NULL, "Ratio" BINARY_DOUBLE NOT NULL)""");
            await ExecuteAsync(Connection, """INSERT INTO "AggregateRow" SELECT 1, 10, 100, 0.5 FROM DUAL UNION ALL SELECT 2, 20, 200, 1.5 FROM DUAL UNION ALL SELECT 3, 30, 300, 2.5 FROM DUAL""");

            await ExecuteAsync(Connection, """CREATE TABLE "RegionalStock" ("Id" NUMBER(10) GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "Sku" VARCHAR2(50) NOT NULL, "Region" VARCHAR2(50) NOT NULL, "Stock" NUMBER(10) NOT NULL, UNIQUE ("Sku", "Region"))""");

            // In Oracle a schema is a user. The unmapped column's name holds a tab.
            await ExecuteAsync(Connection, $"CREATE USER \"Odd Schema#1\" IDENTIFIED BY \"{Password}\"");
            await ExecuteAsync(Connection, "GRANT UNLIMITED TABLESPACE TO \"Odd Schema#1\"");
            await ExecuteAsync(Connection, $"""
                CREATE TABLE "Odd Schema#1"."Order Details" (
                    "Id" NUMBER(10) PRIMARY KEY,
                    "Line Name" VARCHAR2(50) NOT NULL,
                    "Città" VARCHAR2(50) NOT NULL,
                    "Code#$" NUMBER(10) NOT NULL,
                    "2nd-Value" NUMBER(10) NOT NULL,
                    "_Flag" NUMBER(10) NOT NULL,
                    "Back\slash" VARCHAR2(50) NOT NULL,
                    "Email@Work:Port?Cost$" VARCHAR2(50) NOT NULL,
                    "Dot.Name" VARCHAR2(50) NOT NULL,
                    "Tab{"\t"}Note" VARCHAR2(50) NULL
                )
                """);

            // The same table in "dbo" (this connection's current schema) and in "tenant_b", with different rows: a session
            // whose current schema is "tenant_b" reads and writes tenant_b's table.
            await ExecuteAsync(Connection, $"CREATE USER \"tenant_b\" IDENTIFIED BY \"{Password}\"");
            await ExecuteAsync(Connection, "GRANT UNLIMITED TABLESPACE TO \"tenant_b\"");
            await ExecuteAsync(Connection, """CREATE TABLE "dbo"."TenantRow" ("Id" NUMBER(10) PRIMARY KEY, "Name" VARCHAR2(50) NOT NULL, "Amount" NUMBER(10) NOT NULL)""");
            await ExecuteAsync(Connection, """INSERT INTO "dbo"."TenantRow" VALUES (1, 'dbo', 10)""");
            await ExecuteAsync(Connection, """CREATE TABLE "tenant_b"."TenantRow" ("Id" NUMBER(10) PRIMARY KEY, "Name" VARCHAR2(50) NOT NULL, "Amount" NUMBER(10) NOT NULL)""");
            await ExecuteAsync(Connection, """INSERT INTO "tenant_b"."TenantRow" VALUES (1, 'tenant_b', 20)""");
            await ExecuteAsync(Connection, """CREATE TABLE "tenant_b"."TenantOnlyRow" ("Id" NUMBER(10) PRIMARY KEY, "Name" VARCHAR2(50) NOT NULL, "Amount" NUMBER(10) NOT NULL)""");

            // Keys the database generates: an identity, a text and a RAW default, and one set by a trigger.
            await ExecuteAsync(Connection, """CREATE TABLE "GeneratedInt" ("Id" NUMBER(10) GENERATED ALWAYS AS IDENTITY (START WITH 1000) PRIMARY KEY, "Name" VARCHAR2(50) NOT NULL UNIQUE)""");
            await ExecuteAsync(Connection, """CREATE TABLE "GeneratedConcurrent" ("Id" NUMBER(10) GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "Name" VARCHAR2(50) NOT NULL)""");
            await ExecuteAsync(Connection, """CREATE TABLE "BinaryRow" ("Id" NUMBER(10) PRIMARY KEY, "Hash" RAW(32), "Data" BLOB)""");
            await ExecuteAsync(Connection, """CREATE TABLE "GeneratedLong" ("Number" NUMBER(19) GENERATED ALWAYS AS IDENTITY (START WITH 5000000000) PRIMARY KEY, "Name" VARCHAR2(50) NOT NULL)""");
            await ExecuteAsync(Connection, """CREATE TABLE "GeneratedText" ("Id" VARCHAR2(40) DEFAULT RAWTOHEX(SYS_GUID()) PRIMARY KEY, "Name" VARCHAR2(50) NOT NULL)""");
            await ExecuteAsync(Connection, """CREATE TABLE "GeneratedRaw" ("Id" RAW(16) DEFAULT SYS_GUID() PRIMARY KEY, "Name" VARCHAR2(50) NOT NULL)""");
            await ExecuteAsync(Connection, """CREATE TABLE "GeneratedPublicId" ("Id" NUMBER(10) GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "PublicId" VARCHAR2(40) DEFAULT RAWTOHEX(SYS_GUID()) NOT NULL UNIQUE, "Name" VARCHAR2(50) NOT NULL UNIQUE, "Stock" NUMBER(10) NOT NULL)""");
            await ExecuteAsync(Connection, """CREATE TABLE "GeneratedByTrigger" ("Id" NUMBER(10) PRIMARY KEY, "Name" VARCHAR2(50) NOT NULL)""");
            await ExecuteAsync(Connection, """CREATE SEQUENCE "dbo"."GeneratedByTriggerSequence" START WITH 700""");
            await ExecuteAsync(Connection, """CREATE TRIGGER "dbo"."SetGeneratedId" BEFORE INSERT ON "dbo"."GeneratedByTrigger" FOR EACH ROW BEGIN SELECT "dbo"."GeneratedByTriggerSequence".NEXTVAL INTO :NEW."Id" FROM DUAL; END;""");
            await ExecuteAsync(Connection, """CREATE TABLE "GeneratedTypes" ("Id" NUMBER(10) GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "Number" NUMBER(10), "Price" NUMBER(10,2), "Moment" DATE, "Data" BLOB, "Note" CLOB)""");

            await ExecuteAsync(Connection, """CREATE TABLE "ReservedNameRow" ("Number" NUMBER(10) PRIMARY KEY, "Date" DATE NOT NULL, "Comment" VARCHAR2(50), "Size" NUMBER(10), "_Code" VARCHAR2(10))""");
            await ExecuteAsync(Connection, """CREATE TABLE "ReservedGenerated" ("Id" NUMBER(10) GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "Level" VARCHAR2(10) NOT NULL UNIQUE, "Date" DATE NOT NULL)""");
            await ExecuteAsync(Connection, """CREATE TABLE "ArrayRow" ("Id" NUMBER(10) PRIMARY KEY, "Code" VARCHAR2(5) UNIQUE, "Fixed" CHAR(5), "Body" CLOB, "Data" BLOB, "Any" NUMBER(10,2), "Text" CLOB)""");
            await ExecuteAsync(Connection, """CREATE TABLE "TextKeyRow" ("Code" VARCHAR2(5) PRIMARY KEY, "Value" NUMBER(10) NOT NULL)""");
            await ExecuteAsync(Connection, """CREATE TABLE "FixedKeyRow" ("Code" CHAR(5) PRIMARY KEY, "Value" NUMBER(10) NOT NULL)""");

            await ExecuteAsync(Connection, $"CREATE USER \"insert_only\" IDENTIFIED BY \"{Password}\"");
            await ExecuteAsync(Connection, "GRANT CREATE SESSION TO \"insert_only\"");
            await ExecuteAsync(Connection, """GRANT INSERT ON "dbo"."GeneratedInt" TO "insert_only" """);
            InsertOnlyConnectionString = new OracleConnectionStringBuilder(ConnectionString) { UserID = "\"insert_only\"", Password = Password }.ConnectionString;

            await Connection.LoadDbCacheAsync<Widget>();
            await Connection.LoadDbCacheAsync<HandlerRow>();
            await Connection.LoadDbCacheAsync<CastRow>();
        }

        private static async Task ExecuteAsync(OracleConnection connection, string sql)
        {
            await using OracleCommand command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await Connection.DisposeAsync();
            await _container.DisposeAsync();
        }
    }

    /// <summary>
    /// Every Oracle integration test class shares one <see cref="OracleFixture"/>, so one container serves them all
    /// instead of one per class (an Oracle container is the heaviest of the four). The classes of a collection run
    /// one after the other, which is what keeps the number of containers alive at the same time at one per provider;
    /// tests stay apart by using their own tables or disjoint <c>Id</c> ranges.
    /// </summary>
    [CollectionDefinition(Name)]
    public sealed class OracleCollection : ICollectionFixture<OracleFixture>
    {
        public const string Name = "Oracle";
    }
}
