using Npgsql;
using Testcontainers.PostgreSql;


namespace Forget.Tests.PostgreSql
{
    /// <summary>
    /// Starts one real PostgreSql container (via Testcontainers) for the lifetime of a test class, and creates the
    /// <c>dbo."Widget"</c> table the integration tests run against. Shared across every test in the class rather
    /// than started per test, since spinning up a container is the expensive part.
    /// </summary>
    public sealed class PostgreSqlFixture : IAsyncLifetime
    {
        private PostgreSqlContainer _container = null!;

        public NpgsqlConnection Connection { get; private set; } = null!;

        public string ConnectionString { get; private set; } = null!;

        /// <summary>The fixture's connection string with a search_path (<c>tenant_a</c>, <c>tenant_b</c>).</summary>
        public string ConnectionStringFor(string searchPath) => new NpgsqlConnectionStringBuilder(ConnectionString) { SearchPath = searchPath }.ConnectionString;

        public async ValueTask InitializeAsync()
        {
            _container = new PostgreSqlBuilder("postgres:16-alpine")
                .Build();

            await _container.StartAsync();

            ConnectionString = _container.GetConnectionString();
            Connection = new NpgsqlConnection(ConnectionString);
            await Connection.OpenAsync();

            await using NpgsqlCommand command = Connection.CreateCommand();
            command.CommandText = """
                CREATE SCHEMA IF NOT EXISTS dbo;
                CREATE TABLE dbo."Widget" (
                    "Id" INTEGER PRIMARY KEY,
                    "Name" TEXT NOT NULL,
                    "Nickname" TEXT NULL,
                    "Quantity" INTEGER NULL,
                    "IsActive" BOOLEAN NOT NULL,
                    "Price" NUMERIC(18,2) NOT NULL
                );

                CREATE TABLE dbo."PartialRow" (
                    "Id" INTEGER PRIMARY KEY,
                    "Legacy" TEXT NOT NULL DEFAULT 'legacy',
                    "Qty" INTEGER NOT NULL,
                    "Audit" TIMESTAMP NULL
                );

                CREATE TABLE dbo."ComputedRow" (
                    "Id" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    "Code" TEXT NOT NULL UNIQUE,
                    "Quantity" INTEGER NOT NULL,
                    "Price" NUMERIC(18,2) NOT NULL,
                    "Total" NUMERIC(18,2) GENERATED ALWAYS AS ("Quantity" * "Price") STORED
                );

                CREATE TABLE dbo."UpsertProduct" (
                    "Id" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    "Sku" TEXT NOT NULL UNIQUE,
                    "Name" TEXT NOT NULL,
                    "Stock" INTEGER NOT NULL
                );

                CREATE TABLE dbo."TypeMatrix" (
                    "Id" INTEGER PRIMARY KEY,
                    "BigValue" BIGINT NOT NULL,
                    "SmallValue" SMALLINT NOT NULL,
                    "DoubleValue" DOUBLE PRECISION NOT NULL,
                    "SingleValue" REAL NOT NULL,
                    "DecimalValue" NUMERIC(28,10) NOT NULL,
                    "Flag" BOOLEAN NOT NULL,
                    "Label" TEXT NOT NULL,
                    "Moment" TIMESTAMP(6) NOT NULL,
                    "OffsetMoment" TIMESTAMPTZ(6) NOT NULL,
                    "CalendarDay" DATE NOT NULL,
                    "TimeOfDay" TIME(6) NOT NULL,
                    "Identifier" UUID NOT NULL UNIQUE,
                    "Kind" INTEGER NOT NULL,
                    "Payload" BYTEA NOT NULL,
                    "NullableBig" BIGINT NULL,
                    "NullableMoment" TIMESTAMP(6) NULL,
                    "NullableGuid" UUID NULL,
                    "NullableKind" INTEGER NULL,
                    "NullableLabel" TEXT NULL
                );

                CREATE TABLE dbo."EnumIdRow" ("Id" INTEGER PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE dbo."GuidIdRow" ("Id" UUID PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE dbo."StringIdRow" ("Code" TEXT PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE dbo."BinaryIdRow" ("Id" BYTEA PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE dbo."NumericRow" ("Id" INTEGER PRIMARY KEY, "DoubleValue" DOUBLE PRECISION NOT NULL, "SingleValue" REAL NOT NULL);
                CREATE TABLE dbo."ParameterNameRow" ("Id" INTEGER PRIMARY KEY, "Address" TEXT NOT NULL, "Address2" TEXT NOT NULL);
                CREATE TABLE dbo."ByteListRow" ("Id" INTEGER PRIMARY KEY, "Code" SMALLINT NOT NULL, "Status" SMALLINT NOT NULL);
                INSERT INTO dbo."ByteListRow" VALUES (1, 1, 1), (2, 2, 2), (3, 3, 3);
                CREATE TABLE dbo."AggregateRow" ("Id" INTEGER PRIMARY KEY, "Quantity" INTEGER NOT NULL, "Total" BIGINT NOT NULL, "Ratio" DOUBLE PRECISION NOT NULL);
                INSERT INTO dbo."AggregateRow" VALUES (1, 10, 100, 0.5), (2, 20, 200, 1.5), (3, 30, 300, 2.5);
                CREATE SCHEMA "Odd ""Schema";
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

                -- A schema per tenant, chosen with the search_path. The columns are in a different order in each, so a
                -- statement built from one tenant's columns would write the other's in the wrong place.
                CREATE SCHEMA tenant_a;
                CREATE SCHEMA tenant_b;
                CREATE TABLE tenant_a."TenantRow" ("Id" INTEGER PRIMARY KEY, "Name" TEXT NOT NULL, "Amount" INTEGER NOT NULL);
                INSERT INTO tenant_a."TenantRow" VALUES (1, 'tenant_a', 10), (2, 'tenant_a', 10);
                CREATE TABLE tenant_b."TenantRow" ("Id" INTEGER PRIMARY KEY, "Amount" INTEGER NOT NULL, "Name" TEXT NOT NULL);
                INSERT INTO tenant_b."TenantRow" VALUES (1, 20, 'tenant_b'), (2, 20, 'tenant_b');

                -- Keys the database generates: an identity, a uuid, one set by a trigger, and a trigger that skips the row.
                CREATE TABLE dbo."GeneratedInt" ("Id" INTEGER GENERATED ALWAYS AS IDENTITY (START WITH 1000) PRIMARY KEY, "Name" TEXT NOT NULL UNIQUE);
                CREATE TABLE dbo."GeneratedConcurrent" ("Id" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE dbo."BinaryRow" ("Id" INTEGER PRIMARY KEY, "Hash" BYTEA, "Data" BYTEA);
                CREATE TABLE dbo."GeneratedLong" ("Number" BIGINT GENERATED ALWAYS AS IDENTITY (START WITH 5000000000) PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE dbo."GeneratedUuid" ("Id" UUID DEFAULT gen_random_uuid() PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TABLE dbo."GeneratedPublicId" ("Id" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "PublicId" UUID NOT NULL DEFAULT gen_random_uuid() UNIQUE, "Name" TEXT NOT NULL UNIQUE, "Stock" INTEGER NOT NULL);
                CREATE TABLE dbo."GeneratedByTrigger" ("Id" INTEGER PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE SEQUENCE dbo.generated_by_trigger START WITH 700;
                CREATE FUNCTION dbo.set_generated_id() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN NEW."Id" := nextval('dbo.generated_by_trigger'); RETURN NEW; END $$;
                CREATE TRIGGER set_generated_id BEFORE INSERT ON dbo."GeneratedByTrigger" FOR EACH ROW EXECUTE FUNCTION dbo.set_generated_id();
                CREATE TABLE dbo."GeneratedSkipped" ("Id" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE FUNCTION dbo.skip_row() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW."Name" LIKE 'kept%' THEN RETURN NEW; END IF; RETURN NULL; END $$;
                CREATE TRIGGER skip_row BEFORE INSERT ON dbo."GeneratedSkipped" FOR EACH ROW EXECUTE FUNCTION dbo.skip_row();
                CREATE TABLE dbo."GeneratedUnchanged" ("Id" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "Name" TEXT NOT NULL);
                CREATE TRIGGER skip_unchanged BEFORE UPDATE ON dbo."GeneratedUnchanged" FOR EACH ROW EXECUTE FUNCTION suppress_redundant_updates_trigger();
                CREATE TABLE dbo."GeneratedTypes" ("Id" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "Number" INTEGER, "Price" NUMERIC(10,2), "Moment" TIMESTAMP, "Flag" BOOLEAN, "Data" BYTEA, "Note" TEXT);

                -- The multi-row writes: types whose texts have a length, types a text is converted to, and array columns.
                CREATE DOMAIN dbo.short_text AS VARCHAR(5);
                CREATE DOMAIN dbo.short_name AS dbo.short_text;
                CREATE TYPE dbo.level AS ENUM ('low', 'high');
                CREATE TABLE dbo."ArrayRow" ("Id" INTEGER PRIMARY KEY, "Code" VARCHAR(5) UNIQUE, "Fixed" CHAR(5), "Domain" dbo.short_name, "Body" TEXT, "Data" BYTEA, "Any" NUMERIC(10,2), "Moment" TIMESTAMPTZ, "Handled" TEXT, "Short" TEXT, "Document" JSONB, "Level" dbo.level, "Token" UUID);
                CREATE TABLE dbo."ListRow" ("Id" INTEGER PRIMARY KEY, "Tags" TEXT[], "Numbers" INTEGER[], "Codes" VARCHAR(5)[]);
                CREATE TABLE dbo."DecimalKeyRow" ("Code" NUMERIC(10,2) PRIMARY KEY, "Value" INTEGER NOT NULL);
                CREATE TABLE dbo."GeneratedRegion" ("Id" INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY, "Region" TEXT, "Name" TEXT, "Price" NUMERIC(10,2), UNIQUE ("Id", "Region"));

                CREATE ROLE insert_only;
                GRANT USAGE ON SCHEMA dbo TO insert_only;
                GRANT INSERT ON dbo."GeneratedInt" TO insert_only;
                """;
            await command.ExecuteNonQueryAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await Connection.DisposeAsync();
            await _container.DisposeAsync();
        }
    }

    /// <summary>
    /// Every PostgreSql integration test class shares one <see cref="PostgreSqlFixture"/>, so one container serves them
    /// all instead of one per class. The classes of a collection run one after the other, which is what keeps the
    /// number of containers alive at the same time at one per provider; tests stay apart by using their own tables
    /// or disjoint <c>Id</c> ranges.
    /// </summary>
    [CollectionDefinition(Name)]
    public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlFixture>
    {
        public const string Name = "PostgreSql";
    }
}
