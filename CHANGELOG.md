# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- `Insert` and `Upsert`, with their `Async` versions, read back the key the database generated and set it on the entity,
  when the key is marked with `[DatabaseGenerated]` and has a setter. After an `Upsert` it is the key of the row that was
  inserted or updated. An entity whose key is not marked is written exactly as before. The key can't be read back, and
  the entity keeps the value it had, on MySQL when it is not an `AUTO_INCREMENT` number, on Oracle when the property is not
  a number, a `string` or a `byte[]`, and on SQL Server when it is a number that comes from a sequence.
- `InsertRange` and `UpsertRange`, with their `Async` versions, have a new optional parameter, `populateIds`. With `true`,
  they set on each entity the key the database generated for its row, once every row has been written. After an
  `UpsertRange` it is the key of the row that was inserted or updated. The key must be marked with `[DatabaseGenerated]`
  and have a setter. When the database can't give the keys back, the call fails and rolls back its own transaction. It is
  `false` by default because it usually takes longer. With a local database, inserting 1,000 rows of 8 columns takes
  about 125 ms instead of 30 on MySQL, 25 instead of 18 on Oracle, 45 instead of 14 on PostgreSQL and 46 instead of 33
  on SQL Server. Upserting 1,000 rows, half of them already in the table, takes about 190 ms instead of 38 on MySQL, 115
  instead of 23 on Oracle, 65 instead of 19 on PostgreSQL and 79 instead of 32 on SQL Server. `InsertRangeCommands` and
  `UpsertRangeCommands` have the same parameter.
- Forget.Sqlite, a provider for SQLite on top of Microsoft.Data.Sqlite, with the same methods as the others. `UpdateRange`,
  `InsertRange` and `UpsertRange` run one statement per row in one transaction and have no `batchSize`, because SQLite has
  no round trips to save. The README has a type handler for the types that Dapper can't read from SQLite, such as `Guid`.
- A sample that runs without installing a database: `dotnet run --project samples/Forget.Sample`.
- Every package now contains a build for .NET 10 next to the one for .NET 8, and NuGet picks the right one. A project
  that targets .NET 8 or .NET 9 uses the .NET 8 build, with the same drivers as before.

### Changed

- In a project that targets .NET 10 or later, Forget.PostgreSql now depends on Npgsql 11.0.0 (it was 10.0.4) and
  Forget.SqlServer on Microsoft.Data.SqlClient 8.0.0 (it was 7.1.2). They are new major versions: the release notes of
  [Npgsql](https://www.npgsql.org/doc/release-notes/11.0.html) and
  [Microsoft.Data.SqlClient](https://github.com/dotnet/SqlClient/releases/tag/v8.0.0) list the changes that can affect
  your own code or connection string. If such a project also references one of these packages directly, it needs a
  change:
  - Microsoft.Data.SqlClient 7.x: update it to 8.0.0 or remove it, otherwise the restore fails with NU1605. Its
    companion packages, such as Microsoft.Data.SqlClient.Extensions.Azure, must be updated to 8.0.0 too (NU1107).
  - Npgsql 10.x: update it to 11.0.0 or remove it, otherwise the restore fails with NU1605.
  - Npgsql.DependencyInjection: remove it, because Npgsql 11 already contains it and the calls to
    `AddNpgsqlDataSource` become ambiguous (CS0121).
- In the same projects, Forget.SqlServer also depends on Microsoft.Bcl.Cryptography 10.0.16, because
  Microsoft.Data.SqlClient 8.0.0 asks for a version affected by CVE-2026-128145.
- `Insert` of an entity with a generated key needs the right to read the table, not only to insert into it, on Oracle and
  PostgreSQL, and on SQL Server when the key is not a number. A database user who can only insert gets an error from
  `Insert` and can call `InsertRange([entity])`, which doesn't read the key back.
- `InsertCommand` and `UpsertCommand` return the statement that `Insert` and `Upsert` run, so for an entity with a
  generated key it also contains the part that reads the key back. On Oracle, `UpsertCommand` then returns a PL/SQL
  block instead of a `MERGE`: executing it returns -1, and the number of rows is in the output parameter `p_1`.
- In `InsertRange` and `UpsertRange`, and in their `Async` and `Commands` versions, `populateIds` comes right after the
  entities. Code that passes `batchSize` or the transaction by position, such as `InsertRange(products, 100)`, no longer
  compiles: pass them by name, `InsertRange(products, batchSize: 100)`.
- On Oracle, `UpdateRange`, `InsertRange` and `UpsertRange` run the statement for one row with one array per column (the
  array binding of ODP.NET), instead of a statement with one parameter for each value. With a local database, 1,000 rows
  of 8 columns with some nulls and decimals went from about 1,660 to 16 ms with `UpdateRange`, from 840 to 18 with
  `InsertRange` and from 1,620 to 23 with `UpsertRange`. The first insert of 10,000 rows went from 10.7 to 0.3 s. Dapper
  still prepares each value, so the types, the type handlers and the nulls work as before. What changes, because Oracle
  now checks the rows one at a time and not all together:
  - When a row can't be written, the call fails with `ORA-24381`, and the errors of the rows, such as `ORA-00001`, are
    in `OracleException.Errors`. Code that looks at `OracleException.Number` needs a change. As before, no row of the
    command is written, also in a transaction of yours.
  - `UpdateRange` can't swap two values of a `UNIQUE` column between two rows, and `InsertRange` needs a parent row
    before its children when both are in the same table.
  - When two entities have the same key, `UpdateRange` and `UpsertRange` write both and the last one wins. Before, they
    failed with `ORA-30926` or `ORA-00001`.
  - `InsertRangeCommands` no longer needs `LoadDbCache`.
  - A type handler that gives two unrelated types to the values of a column, such as a number and a text, needs a
    `batchSize` of 1.
  - `UpsertRange` with `populateIds` is still a PL/SQL block with one parameter for each value.
- On PostgreSQL, `UpdateRange`, `InsertRange` and `UpsertRange` send one array per column too, and the statement reads
  the rows with `unnest`. In the same test, `UpdateRange` went from about 38 to 26 ms, `InsertRange` from 26 to 14 and
  `UpsertRange` from 28 to 19. A `string` can now be written to a `jsonb`, `json`, `xml`, `uuid`, `inet` or enum column
  by `InsertRange` and `UpsertRange` too, as `UpdateRange` already did. The type of each array comes from the columns of
  the table, so `InsertRangeCommands` and `UpsertRangeCommands` now need `LoadDbCache` first, as `UpdateRangeCommands`
  did. The other methods load what they need by themselves. An entity with an array column, such as `text[]`, still
  sends one parameter for each value, and so does `populateIds`.
- On SQL Server, the same test went from about 720 to 34 ms with `UpdateRange`, from 615 to 33 with `InsertRange` and
  from 890 to 32 with `UpsertRange`. Inserting 10,000 rows for the first time went from 7.2 to 0.4 s. The rows of a
  column now declare the same type and the same length, and the commands of a large write share the same SQL, so it is
  compiled once. A null was sent as text, and SqlClient declares a decimal with the digits of its value and a `byte[]`
  with its length, so almost every call had to be compiled again. The values written are the same.
- On every provider, the text of a multi-row write is built once in memory and not three times, and the commands with
  the same text share it, so large writes allocate less and trigger fewer full garbage collections.
- On every provider, the multi-row methods create each command when it is time to send it, and no longer all of them
  first, so the values of every row are not in memory together. With a local database, inserting 200,000 rows took at
  most about 60 MB instead of 360 on MySQL, 9 instead of 36 on Oracle, 9 instead of 38 on PostgreSQL and 51 instead of
  465 on SQL Server. The commands are the same. When a property throws an exception while Forget reads it, the rows of
  the commands already sent are in the transaction: Forget rolls back its own, and in one of yours that is up to you.
- The parameters of the commands returned by the `*RangeCommands` methods have other names. On Oracle and PostgreSQL
  there is one for each column, with the name of the property, and it contains the values of all the rows:
  `Parameters.Get<IReadOnlyList<object?>>("Name")`. Where there is still one for each value, as on MySQL and SQL Server,
  they are numbered from 0 in each command, so the second command starts from `Name_0` too, not from `Name_500`. The SQL
  and its parameters still go together, so running the commands is the same as before.
- On SQL Server, parameters are sent by position instead of by name (`SqlCommand.EnableOptimizedParameterBinding`),
  because the server looks up each name. A filter with a list of 2,000 ids went from about 48 to 8 ms, and
  `GetByIdRange` and `DeleteRange` gain the same way. With few parameters nothing changes, and a command with an output
  parameter, such as `Insert` with an `IDENTITY` key, still sends the names.
- On Oracle, parameters are sent by position too (`OracleCommand.BindByName`), when the SQL contains each of them once
  and in order, as in a filter with a list. ODP.NET looks up each name in the whole list.
- On Oracle, `CLOB` and `BLOB` columns are read together with their row. ODP.NET read each one with a round trip of its
  own, so 200 rows with a short `CLOB` and `BLOB` took about 210 ms and now take 6.
- On Oracle, the types of the columns that `UpdateRange` and `UpsertRange` need are read with one query on
  `ALL_TAB_COLUMNS`, instead of a PL/SQL block that tried conversions on the server until one worked. With a table of 40
  columns it went from about 15 to 8 ms, once per entity and database. A value too long for a `RAW` column now gives
  `ORA-12899`, as in `Insert`, and not `ORA-25137`.
- On every provider, `UpdateRange` and `UpsertRange` send only the columns they use. They also sent the ones that the
  database computes and, in an upsert with a `[UpsertKey]`, the generated identifier. On SQL Server, which has a limit on
  the parameters of a command, an `UpsertRange` of 2,000 rows with both went from about 88 to 74 ms.
- `GetByIdRange` on a closed connection opens it once, and not once for every command.
- README: a new "Methods" section lists every method with what it takes and an example, the filters by property name list
  every operator, and "Working with AI agents" has a few lines to copy into the `AGENTS.md` or `CLAUDE.md` of a project,
  so that a coding agent uses Forget there.

### Removed

- `LoadDbCache` and `LoadDbCacheAsync` on MySQL. They did the same as `LoadRuntimeCache`, because Forget doesn't need the
  types of the columns there: call that one instead, or nothing at all, since every method calls it by itself.

### Fixed

- `Upsert` and `UpsertRange` on MySQL and PostgreSQL inserted a second row instead of updating the one that existed,
  when the entity had no `[UpsertKey]` and its key was marked with
  `[DatabaseGenerated(DatabaseGeneratedOption.Identity)]`. Now a row whose key exists is updated, and any other one is
  inserted, as on Oracle and SQL Server. On MySQL, if the row with that key exists and the entity has a value that
  another row already has in a `UNIQUE` index, the call now fails with error 1062, as on the other providers. Before, it
  changed the other row. Also on MySQL, a row updated by its key counts as 1 row, because it is a plain `UPDATE`, and
  not as the 2 that MySQL returns for `ON DUPLICATE KEY UPDATE`.
- On SQL Server, writing an entity with a `byte[]` property that is `null` failed with "Implicit conversion from data
  type nvarchar to varbinary is not allowed", in every insert, update and upsert, single or multi-row. The `null` is now
  sent as binary. The other providers were not affected.
- A filter that takes a value from another object, such as `x => x.CustomerId == customer.Id`, failed with
  `NotSupportedException` when a base class declares that property and the application had already used it, in another
  filter, with a different class that inherits it.
- A selector that goes through another object, such as `x => x.Category.Name` in a `FilterDescriptor`, a
  `SortDescriptor` or an aggregate, used the `Name` column of the entity itself, without an error. It is now refused with
  an `ArgumentException`.
- `DeleteRange` with an entity whose key is `null` failed with a `NullReferenceException` when it was the first one.
  Otherwise, when the key was a number, it deleted the row with key 0, if there was one. Such an entity is now skipped,
  as in `Delete`.
- `GetFirst`, `GetFirstOrDefault` and `GetPage` sort by the key when there are no sort descriptors, but when the caller
  passed an empty list they added the key to that list too.
- On SQL Server, `UpdateRange`, `InsertRange` and `UpsertRange` on columns encrypted with Always Encrypted failed with
  "Operand type clash" when some values were null, or were decimals with a different number of digits.
- A text longer than its column was cut without an error by `UpdateRange` on PostgreSQL, and by `UpdateRange`,
  `InsertRange` and `UpsertRange` on Oracle. Now the call fails, as when you write a single entity: with error `22001`
  on PostgreSQL, and with `ORA-12899` in `OracleException.Errors` on Oracle.
- On Oracle, a text or a `byte[]` longer than 32,767 bytes failed with `ORA-01461` in `UpdateRange`, `InsertRange`,
  `Upsert` and `UpsertRange`. `Update` and `Insert` could already write it.
- On Oracle, `Update`, `Insert` and `Upsert` failed, usually with `ORA-01745`, when a property had the name of a
  reserved word, such as `Date`, `Comment`, `Size` or `Level`, or a name that starts with an underscore. The parameter
  of such a property now has a prefix, as in `p$Date`.

## [2.5.0] - 2026-12-28

No API changes: a fix to the async methods and dependency updates.

### Fixed

- An async method called with a blocking wait (`.Result`, `.Wait()` or `.GetAwaiter().GetResult()`) on a thread that has
  a synchronization context, such as the UI thread of a WPF or Windows Forms application, could block forever. Every
  `await` inside the library now uses `ConfigureAwait(false)`, and the build fails if one is missing.
- Forget.MySql brought in a version of MySqlConnector affected by three vulnerabilities in how it authenticates and
  checks the server's certificate, two of high severity (GHSA-7mx5-fvfm-f6jj and GHSA-w59r-f6h9-v29h) and one of
  medium severity (GHSA-jx6c-6rxp-3j2m). They are fixed only in MySqlConnector 3.1.0, which it now depends on.
- In a project that targets .NET 8 or .NET 9, Forget.Oracle and Forget.SqlServer 2.4.5 brought in packages affected by
  two high severity denial of service vulnerabilities published in December 2026. Both brought in
  Microsoft.Bcl.Cryptography 10.0.14 (CVE-2026-128145), and Forget.Oracle also System.Text.Json 10.0.9
  (CVE-2026-128145 and CVE-2026-136570). The versions they bring in now are not affected.

### Changed

- Forget.Core: Dapper 2.1.100 (it was 2.1.89).
- Forget.MySql: MySqlConnector 3.1.0 (it was 2.6.2). This is a new major version of the driver: its
  [release notes](https://github.com/mysql-net/MySqlConnector/releases) list the changes that can affect your own code
  or connection string. If your project references MySqlConnector 2.x directly, update that reference to 3.1.0 or
  remove it, otherwise the restore fails with NU1605.
- Forget.Oracle: Oracle.ManagedDataAccess.Core 23.26.401 (it was 23.26.400) and System.Security.Cryptography.Pkcs
  10.0.16 (it was 10.0.14). It also depends on System.Text.Json 10.0.16, because Oracle.ManagedDataAccess.Core still
  asks for an affected version.
- Forget.PostgreSql: Npgsql 10.0.4 (it was 10.0.3).
- Forget.SqlServer: Microsoft.Data.SqlClient 7.1.2 (it was 7.1.1). It no longer depends on
  System.Security.Cryptography.Pkcs directly, because Microsoft.Data.SqlClient now asks for a version that is not
  affected by CVE-2026-84008 and CVE-2026-70162.
- When a multi-row write fails, the rollback no longer receives the caller's cancellation token. The outcome is the
  same as before: the transaction was already rolled back when it was disposed.

## [2.4.5] - 2026-10-31

No code changes: a dependency fix.

### Fixed

- Forget.SqlServer 2.4.2, 2.4.3 and 2.4.4 could not be installed in a project that targets .NET 9 or .NET 10: the
  restore failed with NU1605, a downgrade of System.Security.Cryptography.Pkcs from 9.0.18 to 8.0.2. On those
  frameworks Microsoft.Data.SqlClient asks for 9.0.18 or later, and the 8.0.2 that Forget.SqlServer depended on took
  precedence. Forget.SqlServer now depends on System.Security.Cryptography.Pkcs 10.0.14, which installs on .NET 8, 9
  and 10 and is not affected by CVE-2026-84008 and CVE-2026-70162. If you stay on 2.4.2, 2.4.3 or 2.4.4 with .NET 9
  or 10, add `<PackageReference Include="System.Security.Cryptography.Pkcs" Version="10.0.14" />` to your project.

### Changed

- Forget.Oracle depends on System.Security.Cryptography.Pkcs 10.0.14 too (it was 8.0.2), so both providers use the
  same version. It already installed on .NET 8, 9 and 10.
- The tests run on .NET 8 and .NET 10, so a dependency that cannot be restored on .NET 10 now fails the build.
  CONTRIBUTING says that building and testing need the .NET 10 SDK and the .NET 8 runtime (it said the .NET 8 SDK).
- The description of the Forget.Core package no longer uses a hyphen as a dash.

## [2.4.4] - 2026-10-26

No code changes: the documentation.

### Changed

- README: a new "Common parameters" section has a table of the parameters most methods share (`transaction`,
  `commandTimeout`, `cancellationToken`, `batchSize`), with which methods take each one and what it does. Its
  "Transactions" subsection explains the transaction type of each provider, the cast `BeginTransactionAsync` needs on
  ODP.NET and SqlClient, the transaction Forget opens on its own around a multi-row write and an `Upsert` on SQL
  Server, and the `ArgumentException` for a transaction that belongs to another connection.
- README: the methods that accept both an expression and a `FilterDescriptor`/`FilterGroup` include
  `GetFirstOrDefault` and `GetSingleOrDefault`, and the introduction lists `DELETE` among the statements Forget writes
  for you.
- README, benchmarks README and XML documentation: the sentences that used a dash to set off an aside are rewritten
  with commas, colons, parentheses or separate sentences. The meaning is unchanged.
- README and benchmarks README: lists of operations follow one order (read, update, insert, delete, upsert).

## [2.4.3] - 2026-10-24

No code changes: the documentation.

### Changed

- README: the table of mapping attributes says that only one property can have `[Key]`, and that without `[UpsertKey]`
  an upsert matches on the `[Key]`/`Id` property.
- README: the comments in the code examples are on their own line, above the code they describe, so that the lines no
  longer run past the width of the page.

## [2.4.2] - 2026-10-23

No code changes: dependency updates.

### Changed

- Forget.Oracle depends on Oracle.ManagedDataAccess.Core 23.26.400 (it was 23.26.301), and Forget.SqlServer on
  Microsoft.Data.SqlClient 7.1.1 (it was 7.1.0).
- The packages are built with the Source Link of the .NET SDK instead of the `Microsoft.SourceLink.GitHub` package; the
  symbol packages still link every file to its source on GitHub.

### Security

- Forget.Oracle and Forget.SqlServer depend on System.Security.Cryptography.Pkcs 8.0.2, so the 8.0.1 their drivers
  bring in, affected by two denial-of-service vulnerabilities (CVE-2026-84008, CVE-2026-70162), is no longer used.

## [2.4.1] - 2026-10-23

No code changes: the documentation.

### Changed

- README: the table of mapping attributes showed `[Table(Name = ..., Schema = ...)]` and `[Column(Name = ...)]`, which
  do not compile: both take the name in their constructor. It now shows `[Table("...", Schema = "...")]` and
  `[Column("...")]`, and the passage on tables without a schema gives `[Table("Products", Schema = "sales")]` as the
  example.
- README: the comparison table said that a multi-row write is one atomic multi-row statement. It is one statement per
  batch, and all the batches run in one transaction.
- README: the PostgreSQL examples use the parameter name Forget generates (`= ANY(@p_0_)`), and a placeholder for the
  conflict target of the upsert, like the other engines.
- CONTRIBUTING: the conventions say how the strategies are organized (a public method never calls another public one,
  shared logic goes in protected methods, in the `.Internal.cs` file) and that in `src` the only comments are the XML
  documentation of the public API.

## [2.4.0] - 2026-10-23

### Changed

- The names of the parameters Forget generates follow one rule: every number in a name follows an underscore, and a
  parameter that holds a list ends with an underscore. Filter values are `p_0`, `p_1`, … (they were `p0`, `p1`, …), a
  list is `p_2_`, which Dapper expands into `p_2_1`, `p_2_2`, …, multi-row writes use `Name_0`, `Name_1`, … (they were
  `Name0`, `Name1`, …) and the ids of `GetByIdRange`/`DeleteRange` are `IdArray_0_`, … (they were `IdArray0`, …). This
  is visible in the `*Command` and `*Commands` methods, for code that reads a parameter by name. Names without a number
  (a property's own name, `Skip`, `Take`) are unchanged.
- The property names reserved for those parameters are now every name of their shape (`p_0`, `p_1_`, `p_1_1`,
  `p_1_1_1`, and so on, in any case), so a property named `p0` or `P1`, which was refused, is accepted.
- A list of bytes is accepted as ids (`GetByIdRange`, `DeleteRange`, also the typed overloads with a `TKey` of `byte`)
  and as the values of an `In` filter or a `Contains`, and bound as a list of `short`: every driver binds a `byte[]` as
  one binary value, and a `short` holds every byte, so the values compared are the same. It was refused with an
  `ArgumentException` since 2.1.0 (and failed in the database in a `Contains`). With any other operator a list of bytes
  is still refused.
- An `In` filter whose value is a single value of the type of the property, such as a `byte[]` on a `byte[]` property,
  is refused with an `ArgumentException` that says so (use `Equal`, or a list of byte arrays). It used to reach the
  database and fail there.
- Table, schema and column names are no longer limited to letters, digits and underscores. Forget quotes every name and
  doubles the closing quote character inside it (` `` ` on MySQL, `""` on Oracle and PostgreSQL, `]]` on SQL Server), so
  any name the database accepts can be mapped: spaces, accented letters, `#`, `$`, hyphens, a leading digit or
  underscore. Two kinds of name are still refused, because they would be rewritten before the database reads the SQL:
  one with a curly brace, and one containing what Dapper takes for a parameter, such as `@p_1_` or `?Name?`. On Oracle,
  the cast discovery reads every column of the table and escapes the names in its result; it used to skip the columns
  whose names were not made of letters, digits and underscores.
- An entity without `[Table(Schema = ...)]` is no longer qualified with a schema of Forget's choosing: its table is left
  unqualified, so each connection gets the table its own session resolves, as with hand-written SQL (the connection's
  database on MySQL; the current schema on Oracle; the `search_path` on PostgreSQL; the user's default schema, then
  `dbo`, on SQL Server). With the defaults nothing changes: on PostgreSQL a `search_path` of `"$user", public`, as long
  as no schema named after the user holds a table of the same name, and on SQL Server `dbo`. A connection with another
  `search_path`, or a user with another default schema, now gets the table its hand-written SQL gets, where Forget wrote
  `"public"` or `[dbo]`. To keep using `"public"` or `[dbo]`, name the schema on the entity:
  `[Table("Products", Schema = "dbo")]`. No schema is read from the connection string any more: a MySQL connection
  without `Database=` gets MySQL's own error for such an entity, and a MySQL database such as `my-app` or an Oracle user
  such as `C##APP` needs nothing. The catalog queries that `LoadDbCache` and some operations run look the table up the
  same way, and the columns they cache are kept apart per `search_path` on PostgreSQL and per user on SQL Server.
- README: the two Oracle multi-row examples use the same table, columns and layout, so that the casts are the only
  difference between them. They show the statement exactly as Forget generates it for the example entity (one column
  per line, the casts Oracle 21c reports for that table), with the columns the entity writes (`Sku`, `Name`, `Category`,
  `Price`, `IsActive`) instead of an `Id` that the entity marks as database-generated (Forget never writes it). A new
  passage shows a Dapper type handler that binds `bool` as a number, which the example entity needs on Oracle before
  23ai (it fails with `ORA-00932` there otherwise).

### Fixed

- A list of enum values whose underlying type is byte (`enum Status : byte`) failed on every provider, in a `Contains`,
  in an `In` filter and as the ids of `GetByIdRange`/`DeleteRange`: the values were bound as their underlying type, so
  as a `byte[]`, which the drivers bind as one binary value. They are now bound as a list of `short`.
- Multi-row writes (`InsertRange`, `UpdateRange`, `UpsertRange` and their `*Commands`, on all four providers) wrote some
  rows with another row's value, without an error, when two properties had names that differ only by trailing digits,
  such as `Address` and `Address2`, and a command held more than 20 rows: each parameter was named after the property
  and the row, so `Address` in row 20 and `Address2` in row 0 were both `Address20`, and the later value replaced the
  earlier one. Every parameter now has its own name.
- On MySQL, Oracle and SQL Server, a filter with a list (`Contains`, `ComparisonOperator.In`) and twelve or more values
  in all could compare a column with the wrong value, without an error: Dapper expands a list by appending a number to
  its name, so the list in `p1` became `p11`, `p12`, … and its first element took the place of the twelfth filter value,
  `p11`. With `Delete` or `Update` with a predicate, that changed which rows were affected. On Oracle, `GetByIdRange`
  with more than 11,000 ids in one command (an explicit `batchSize` above 11,000, so twelve or more blocks of 1000)
  failed with `ORA-00907` for the same reason. PostgreSQL binds a list as an array and was not affected.
- An entity without `[Table(Schema = ...)]` used a table its connection's own SQL would not have used. On MySQL and
  Oracle it was qualified with the database or the user of the first connection that reached it, for the whole process:
  with a database per tenant on MySQL, every tenant read and wrote the first tenant's table, without an error; on Oracle,
  a connection with another user failed with `ORA-00942`, or used the first user's table if it could, and the user name
  was used as written, so `User Id=app` produced `"app"."Products"`, which does not exist. On PostgreSQL and SQL Server
  it was qualified with `"public"` and `[dbo]`, whatever the connection's `search_path` or the user's default schema. The
  table is now left unqualified and resolved by each connection's session (see *Changed*).
- `Sum` and `Avg` (and `SumAsync`, `AvgAsync`, `SumCommand`, `AvgCommand`) refused with an `ArgumentException` ("The
  provided selector is not valid") a selector on a non-nullable `int`, `long` or `short` property, such as
  `x => x.Stock`, and on a `double` or `float` property with the cast it needs, such as `x => (decimal?)x.Ratio`. The
  selector is typed `decimal?`, so the compiler converts such a value twice, to `decimal` and then to `decimal?`, and
  only one conversion was unwrapped. A nullable or `decimal` property, and the overloads that take the property's name,
  were not affected. A conversion to any other type, such as `x => (decimal?)(byte)x.Total`, is still refused.
- PostgreSQL: a `Contains` or an `In` filter whose list mixes types (an `int` and a `long` for an `int` property,
  accepted since 2.1.0) failed with an `InvalidCastException` ("Writing values of 'System.Object[]' is not supported"):
  Forget wrote `IN @p`, expecting Dapper to expand the list, but on Npgsql Dapper binds a list as one array. Such a list
  is now written out, one parameter per element.

## [2.3.5] - 2026-10-21

No code changes: the documentation.

### Changed

- README: the Oracle section no longer says that Oracle has no multi-row `VALUES (...), (...)`. Oracle added it (the
  table value constructor) in 23ai; Forget keeps the backward-compatible `SELECT ... FROM DUAL UNION ALL` form, because
  many production databases still run older releases such as 19c.

## [2.3.4] - 2026-10-21

No code changes: the documentation.

### Changed

- README: two passages say the same thing in plainer words: why each engine gets its own upsert statement, and why
  `Avg` on an integer column of SQL Server is left truncated.

## [2.3.3] - 2026-10-19

No code changes: the package metadata and the documentation.

### Changed

- The package tags add `batch`, `linq` and `upsert`, so that a NuGet search for them finds the packages; the other tags
  are the same as in 2.3.2, and all of them stay in alphabetical order.
- README: the comparison table says that EF Core is inconsistent on multi-row writes (one statement per row or one
  multi-row statement, depending on the provider and the operation), instead of one statement per row: on SQL Server,
  it combines the inserts of a batch into one `MERGE`.
- README: the Oracle multi-row insert example casts the text column too (`CAST(:Name0 AS VARCHAR2(100))`), as the
  statement Forget generates does once it has read the column types from the data dictionary.

## [2.3.2] - 2026-10-10

### Changed

- New package icon.

## [2.3.1] - 2026-10-07

### Changed

- The typed `GetByIdRange<TEntity, TKey>` deduplicates the rows it returns with a `HashSet<TKey>` instead of the shared
  `HashSet<object>`, so the id of each row is no longer boxed; a `TKey` of `byte[]` is still compared by content, the
  same as the non-generic overload. With one round trip, this takes the typed call from measurably behind a
  hand-written Dapper query and EF Core's own query to about even with both, and it now allocates less than EF Core
  instead of more (3,129 KB against 3,573 KB at 10,000 ids, down from 3,403 KB before this release).
- `GetByIdRange` and `DeleteRange` (the non-generic overloads, and the typed ones for an id whose `TKey` is an enum or a
  nullable type) size the list of boxed ids they build before filling it, instead of growing it one at a time, since the
  count is known and exact: building the commands for 10,000 ids now takes about 210 µs and 355 KB instead of 353 µs and
  533 KB for `GetByIdRange`, and about 209 µs and 354 KB instead of 387 µs and 532 KB for `DeleteRange`.
- `InsertRangeCommands`, `UpdateRangeCommands` and `UpsertRangeCommands` on the four providers size the list of commands
  they build to the number of batches, computed up front instead of grown one batch at a time; and the list of values a
  `Contains`/`In` filter builds is sized to the source collection when it is one. Both are correct upper bounds, with no
  measurable effect at the sizes benchmarked (a few dozen batches; 10 ids in the `Contains` benchmark), included here
  for the same reason as the two changes above.

## [2.3.0] - 2026-09-27

### Added

- `GetByIdRange<TEntity, TKey>`, `GetByIdRangeAsync<TEntity, TKey>` and `GetByIdRangeCommands<TEntity, TKey>` on the four
  providers, for identifiers that are already held as a typed sequence, such as an `int[]` or a `List<Guid>`. They return
  what the overloads that take a non-generic sequence return, and refuse the same identifiers, but the type of the
  identifiers is checked once instead of once per identifier and they are not boxed or rebuilt with reflection: building
  the commands for 10,000 identifiers takes 2 µs and 43 KB instead of 284 µs and 533 KB, and with one round trip the call
  is about as fast as a hand-written Dapper query (1.04x at 10,000 identifiers against 1.07x) and allocates less than
  EF Core. `TKey` is constrained to `notnull`, and an enum, a nullable type or a type that only names a base of the
  identifiers, such as `object`, is handled as the other overloads handle it.
- `DeleteRange<TEntity, TKey>`, `DeleteRangeAsync<TEntity, TKey>` and `DeleteRangeCommands<TEntity, TKey>` on the four
  providers, for the same reason and with the same behaviour as the `GetByIdRange<TEntity, TKey>` overloads above:
  building the commands for 10,000 identifiers takes 2.8 µs and 41 KB instead of 387 µs and 532 KB.
- `GetById<TEntity, TKey>`, `GetByIdAsync<TEntity, TKey>`, `GetByIdCommand<TEntity, TKey>`, `Delete<TEntity, TKey>`,
  `DeleteAsync<TEntity, TKey>` and `DeleteCommand<TEntity, TKey>` on the four providers, for consistency with the range
  overloads and for a caller who already holds the identifier as a `TKey`. Unlike the range overloads, these take a
  single identifier, so there is no per-identifier work to skip and no measurable difference in time or memory from the
  overloads that take the identifier as `object`.

### Changed

- `GetByIdRange` and `GetByIdRangeAsync` no longer copy the identifiers into a set before building the commands, and
  enumerate them once instead of twice (about 15% less memory allocated at 10,000 identifiers). An identifier listed
  more than once is now sent as many times as it is listed; the row is still returned once. `DeleteRange` and
  `DeleteRangeAsync` never copied the identifiers into a set (there is no row to deduplicate for a delete), so they are
  unaffected by this change.

### Fixed

- SQL Server's `DeleteRangeCommands`, `InsertRangeCommands`, `UpdateRangeCommands` and `UpsertRangeCommands` (for
  entities, for identifiers where they take them, and the new typed `DeleteRangeCommands` overload) did not cap
  `batchSize` to the ~2,100-parameter limit as their own documentation already said they did — each capped only the size
  of the chunk built at a time, not how many chunks a single command could combine, so a command built with an explicit
  `batchSize` above the limit (with enough rows to reach it) failed at the database with "The incoming request has too
  many parameters." `DeleteRange`/`DeleteRangeAsync`, `InsertRange`/`InsertRangeAsync`, `UpdateRange`/`UpdateRangeAsync`
  and `UpsertRange`/`UpsertRangeAsync`, which execute rather than only build the commands, already capped `batchSize`
  correctly and were not affected.

## [2.2.0] - 2026-09-22

### Added

- `HasValue` and `Value` on a nullable column in a filter: `p.Deleted.HasValue`, `!p.Deleted.HasValue`,
  `p.Deleted.HasValue == false` and `p.Deleted.Value > since` are translated to `IS NOT NULL`, `NOT (... IS NOT NULL)`,
  `IS NULL` and the column itself. They threw a `NotSupportedException` that called `Deleted` a column that is not mapped.
- A section of the README, "What a predicate can contain", that lists what a filter can contain and what it cannot, and
  says that a cast in a filter is not applied.
- Benchmarks that compare Forget with hand-written Dapper and EF Core on PostgreSQL (in the repository only, not in the
  packages).
- A `Release notes` workflow that creates the GitHub release of a tag, with the section of this file for that version as
  its notes (the wrapped lines of each paragraph joined into one, so that the release page does not show them broken), and
  the release workflow now calls it after the packages are on NuGet. It can also be run by hand for a tag that has no
  release, and run again to refresh one.

### Changed

- The package tags are listed in alphabetical order, the same order as the repository topics; the tags themselves are the
  same as in 2.1.1.
- The id that Forget uses to keep the column metadata of a connection is built once for each connection string, instead of
  parsing the string on every call that needs the metadata (about 20 µs each, so `Avg` on SQL Server took 25 to 30 µs to
  build against 3 to 6 on the other providers).

### Fixed

- A filter with `new`, `?:`, `is`, `as`, `-x`, `~x` or the `Length` of an array was turned into wrong SQL instead of being
  refused: `p.Created > new DateTime(2026, 1, 1)` became `"Created" > @p0@p1@p2`, `p.Id == (flag ? 1 : 2)` became
  `"Id" = @p0@p1@p2`, `new Guid(text)` was replaced by `text`, and `p.Id == -x` compared the column with `x`, without the
  sign, so a `Delete` or an `Update` with it could touch other rows than the ones meant. They now throw a
  `NotSupportedException` that names the expression, like any other expression that cannot be translated; compute the value
  in a variable first.
- A filter that compares a column with a value taken from a variable, a field or a property (`p => p.Category == category`)
  cost about 75 µs of CPU on every call, and twice that for `==` and `!=`, against a few microseconds for the same value
  written in the predicate: the value was computed by compiling a lambda each time it was read. It is now read directly.
  The same applies to `Contains` on a collection and to `Contains`, `StartsWith` and `EndsWith` with such a value, to a
  value that is converted, such as a cast or an `int` compared with a nullable or a `decimal` column (60 to over 600 µs),
  and to `ToLower()`, `ToUpper()` and `ToString()` (`p.Name.ToLower() == name.ToLower()` cost about 300 µs). The SQL and
  the parameters are the same as before.
- Translating a comparison of a column no longer throws and catches an exception internally (`p.Id == 7` did, once per
  comparison), which was invisible except for the time it took and for a debugger set to break on exceptions.
- `ids.Contains(p.Id)` on an **array** failed with `Unsupported method 'Contains'` in a project compiled with C# 14, the
  default of the .NET 10 SDK: the compiler then binds it to `MemoryExtensions.Contains` on a span, converted from the array,
  instead of `Enumerable.Contains`. Both forms are now translated the same way, and an array of strings, or of any other
  reference type, that the compiler also wraps in a conversion is read directly too. `List<T>` and other collections were
  not affected, and neither were projects compiled with an earlier language version.

## [2.1.1] - 2026-09-21

No code changes: the package metadata and the documentation.

### Added

- `CONTRIBUTING.md`, `SECURITY.md`, issue forms and a pull request template (in the repository only, not in the packages).

### Changed

- The README and the summaries of the connection extension classes say "filtering" instead of "dynamic filtering", because
  "dynamic" suggested only the filters built at runtime and left out the expression predicates.
- The package descriptions no longer mention upsert and follow the repository's wording (plain "filtering", which covers
  both expression predicates and `FilterDescriptor`), and the package tags now match the repository topics: `dapper`, `orm`,
  `micro-orm`, `dotnet`, `sql`, `data-access`, plus the provider's own (`sqlserver`, `mysql`, `postgresql` or `oracle`). The
  alternative spellings (`mssql`, `postgres`, `npgsql`, `odp.net`) are gone.

## [2.1.0] - 2026-09-21

### Changed

- An id, a filter value and a value you set with `Update`/`UpdateAsync` no longer have to be of exactly the property's type. Forget still
  never converts it: the value reaches Dapper as it was passed, and is rejected with an `ArgumentException` only when its
  type could lose precision or change meaning for the property, or when the drivers cannot bind it. For a comparison
  (`GetById`, `Delete(id)`, `GetByIdRange`, `DeleteRange(ids)` and `FilterDescriptor`, including the elements of an `In` list)
  the accepted types are: the same type, `byte`, `short`, `int` or `long` for any integer property, those for a `decimal`,
  `byte`, `short` or `int` for a `double`, `byte` or `short` for a `float`, and an enum for its
  underlying type (and the other way round). So `GetById(1L)` and `DeleteRange(new long[] { ... })` now work on an `int` key,
  and `new FilterDescriptor<Product>("Price", 10)` works on a `decimal` property; before, each of them threw. Still rejected:
  a `string` for a number, an `int` or a `long` for a `float`, a `long` for a `double`, a `decimal` or a `double` for an
  integer, and a `float` for a `double` (`1.1f` is converted exactly, but it is not `1.1`, so it would silently compare or
  write another number).
- `sbyte`, `ushort`, `uint` and `ulong` are accepted only for a property of the same type. Tried against the four engines,
  SQL Server, PostgreSQL and Oracle fail to bind them with an opaque driver error (only MySQL binds them), so Forget refuses
  them up front with its own message.
- A list of bytes (a `byte[]` used as a list of ids or as the values of an `In` filter) is rejected with an `ArgumentException`:
  every driver binds a `byte[]` as one binary value, so the query used to fail inside the database (`op ANY/ALL (array)
  requires array on right side` on PostgreSQL, `ORA-00932` on Oracle, a syntax error on SQL Server and MySQL). It already failed
  for a key of type `byte`.
- A write with `Update`/`UpdateAsync` is stricter than a comparison, because a value that does not fit is an error at best (SQL Server and
  PostgreSQL reject it, MySQL clips it without strict mode, and Oracle stores it in a `NUMBER(10)` column and then fails to
  read the row back into an `int`): the type of each value must fit the property's, that is the same type or a narrower
  numeric one. An `int` for a `long` or a `decimal` property is accepted, a `long` for an `int` property is not (cast it
  yourself), and neither is an `int` for a `float`.
- The ids of `GetByIdRange` and `DeleteRange` must all have the same type (a list mixing, say, `int` and `long` throws an
  `ArgumentException`). Before, they all had to be of the key's exact type.
- `Min` and `Max` with a property name and a `TProperty` (`MinAsync<Order, long>("Quantity")`) now accept any `TProperty`
  that can hold every value of the property: a wider numeric type works (`long` for an `int` property, `decimal` for an
  `int` one), a narrower one is still rejected, and so is one that could round the result (`int` for a `decimal` property).

### Fixed

- A `byte[]` as the value of a `FilterDescriptor` on a `byte[]` property threw
  `The type of the provided value 'System.Byte' does not match the type of the property 'Payload' ('System.Byte[]')`,
  because the array was checked element by element against the array type. The same happened with an array column
  (`int[]` on PostgreSQL). A value whose own type fits the property is now accepted as a whole, and only a collection that
  does not fit is checked element by element.

## [2.0.0] - 2026-09-20

### Removed

- **Breaking:** the `preserveDuplicates` and `preserveNulls` parameters of `GetByIdRange`/`GetByIdRangeAsync`, on all four
  providers. Both existed to keep the result aligned with `ids`, which meant pairing every row read back with the id that
  was asked for, and that pairing is what failed (see Fixed).

### Changed

- **Breaking:** `GetByIdRange`/`GetByIdRangeAsync` return `IReadOnlyList<TEntity>` instead of `IReadOnlyList<TEntity?>`. The
  result holds the rows that exist, each once: it is not in the order of `ids`, and an id with no row does not appear in it.
  The identifier is assumed to be unique in the table. Code that relied on the order or on the `null` entries can rebuild
  them from the rows:

  ```csharp
  IReadOnlyList<Product> rows = await connection.GetByIdRangeAsync<Product>(ids);
  Dictionary<int, Product> byId = rows.ToDictionary(p => p.Id);
  List<Product?> inOrder = [.. ids.Select(id => byId.GetValueOrDefault(id))];
  ```

### Fixed

- `GetByIdRange`/`GetByIdRangeAsync` threw `KeyNotFoundException` whenever the database matched an id that .NET did not
  consider equal to the row's key, because each row read back was paired with the requested ids by exact .NET equality. It
  happened with a `string` key under a case-insensitive collation (the default on SQL Server and MySQL: asking for `"abc"`
  when the table holds `"ABC"`) and with a `byte[]` key (two arrays with the same content are different objects). It no
  longer happens: the rows are not paired with the ids any more. Rows the database returns more than once, because two
  ids the database considers equal (`"abc"` and `"ABC"`) fell in different batches, or because the same `byte[]` was
  requested twice, are returned once, compared by their own key (`byte[]` by content).

## [1.0.3] - 2026-09-20

### Changed

- Upsert under concurrency is now documented, on the methods it affects and in the README, and covered by tests on all four
  providers (16 connections upserting the same new keys at the same moment). Single-row upserts succeeded for every caller on
  SQL Server, MySQL and PostgreSQL, and so did multi-row upserts on MySQL and PostgreSQL. Two cases can fail; in both, no key
  ends up with two rows, and Forget does not retry (handling the error is up to the caller):
  - Oracle: a `MERGE` is not atomic against a concurrent insert of the same key, so a session can fail with `ORA-00001`, and a
    multi-row upsert can also be chosen as the victim of a deadlock (`ORA-00060`).
  - SQL Server: a multi-row upsert of overlapping keys can be chosen as the victim of a deadlock (error 1205).
- README: a new section under the mapping attributes says what the entity maps (the columns it declares; the table may
  have more), that types are Dapper's rather than Forget's, and that the column metadata some operations need is read
  once per entity and database and never invalidated.
- README: the example entity marks its `Id` as `[DatabaseGenerated(DatabaseGeneratedOption.Identity)]`. Without it, `Insert`
  on a table with an identity column would try to write the `Id`.

### Fixed

- A predicate that used a property the entity does not map to a column (one marked `[NotMapped]`, for example) threw a bare
  `KeyNotFoundException: The given key 'Computed' was not present in the dictionary`, although the documentation promises
  `NotSupportedException` for an expression the translator cannot handle. It now throws that, naming the property and the entity.
- A predicate that could not be translated or evaluated (`t => t.Name.Length > 3`, or a captured value that throws when read)
  lost the reason it failed: only `Unable to evaluate expression '...'` came out. The original exception is now attached as
  the `InnerException`, and the message says what the expression would have needed to be (a mapped column of the entity, or a
  value that can be computed without it).
- SQL Server: `UpsertRange` deadlocked far too easily when several connections upserted the same new keys at the same moment
  (one of them was killed as the deadlock victim). Its `UPDATE` step took no lock at all and only the `INSERT` step held
  `UPDLOCK, HOLDLOCK`, so two callers both got past the update and then blocked each other on the insert. The `UPDATE`
  now takes the same range locks, as the single-row `Upsert` already did, which makes the deadlock much rarer. It does not
  remove it: on a small table the server reads the target with a scan, and concurrent scans holding range locks can still
  deadlock (see above). `UpdateRange` is unchanged.
- An entity may now map only some of the columns of its table, as with Dapper (audit or legacy columns are common).
  Every operation that reads the column list from the database used to throw `InvalidOperationException: Database table
  schema mismatch` unless the entity mapped every column: `InsertRange`, `UpdateRange` and `UpsertRange` on Oracle
  (even after `LoadDbCache`), `UpdateRange` on PostgreSQL, and `Sum`/`Avg` on SQL Server. PostgreSQL's `UpdateRange` now
  fills the columns the entity does not map with `NULL` in its row values, which the `UPDATE` never reads; Oracle's
  discovery block only reads the columns whose names Forget could map, so a column named with a backslash (which broke
  the block's JSON output) no longer matters. A mapped property whose column does not exist in the table still fails,
  with a message that names the property and the column.
- Oracle: `InsertRange`, `UpdateRange` and `UpsertRange` silently rounded the values written to a `NUMBER` column
  declared without a precision (`12.75` was stored as `13`), and mangled a `NUMBER(*,s)` column (scale used as
  precision). The cast that the multi-row statement discovers per column took the dictionary's `DATA_LENGTH` (22, the
  storage size of any `NUMBER`) for a precision. A length is now used only for `VARCHAR2`, `NVARCHAR2`, `CHAR`,
  `NCHAR` and `RAW`; a `NUMBER` with no precision is cast as plain `NUMBER`, and `NUMBER(*,s)` as `NUMBER(38,s)`.
  The same statement failed with `ORA-12899` on every non-null value written to a `CHAR(n CHAR)` or `NCHAR(n)`
  column, because the cast was padded to `DATA_LENGTH`, which counts bytes; `CHAR` and `NCHAR` are now cast to the
  column's own length in its own unit (`CHAR(n CHAR)`, `CHAR(n BYTE)`, `NCHAR(n)`).
  Single-row operations were not affected.
- PostgreSQL: every collection of enum values bound for `= ANY(@p)` failed, because it was bound as an `enum[]`
  array that Npgsql cannot write. This affected `Contains` over a list of enums (for example
  `kinds.Contains(x.Kind)`), `FilterDescriptor` with `ComparisonOperator.In` over enums, and
  `GetByIdRange`/`DeleteRange` on an entity whose key is an enum. The array is now built from the enum's underlying
  integral type, the same way Dapper binds a single enum value.

### Known issues

- `GetByIdRange`/`GetByIdRangeAsync` with a `string` key throws `KeyNotFoundException` when the database compares strings
  differently from .NET: with a case-insensitive collation (the default on SQL Server and MySQL), asking for `"abc"` when
  the table holds `"ABC"` matches in the database, but the rows read back are then paired with the requested ids by exact
  comparison and the pair is not found. Until this is addressed, ask for the keys exactly as they are stored, or use
  `GetAll`/`GetAllAsync` with a predicate such as `x => ids.Contains(x.Code)`, which leaves the comparison to the database.

## [1.0.2] - 2026-09-18

### Added

- A "Buy Me A Coffee" badge in the README, linking to the project's support page.

## [1.0.1] - 2026-09-18

### Fixed

- The coverage badge in the README used a relative path (`assets/badges/coverage.svg`), which NuGet.org's readme
  renderer does not resolve — it only renders images from a fixed set of trusted absolute domains. Switched to an
  absolute `raw.githubusercontent.com` URL, which both GitHub and NuGet.org render correctly.

## [1.0.0] - 2026-09-18

Initial release.

### Added

- Core engine: expression-based (`Expression<Func<T, bool>>`) and descriptor-based (`FilterDescriptor`/`FilterGroup`)
  filtering, translated per-dialect into parameterized SQL.
- Type-safe CRUD, sorting, paging, and single/range upsert.
- Provider packages for SQL Server, MySQL, PostgreSQL and Oracle, each following that engine's real type and
  syntax constraints (e.g. Oracle's `UNION ALL`/`DUAL`-based multi-row insert with automatic per-column cast
  discovery, since Oracle has no native `VALUES (...), (...)` syntax).

[2.5.0]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.5.0
[2.4.5]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.4.5
[2.4.4]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.4.4
[2.4.3]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.4.3
[2.4.2]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.4.2
[2.4.1]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.4.1
[2.4.0]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.4.0
[2.3.5]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.3.5
[2.3.4]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.3.4
[2.3.3]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.3.3
[2.3.2]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.3.2
[2.3.1]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.3.1
[2.3.0]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.3.0
[2.2.0]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.2.0
[2.1.1]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.1.1
[2.1.0]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.1.0
[2.0.0]: https://github.com/davidedalcortivo/Forget/releases/tag/v2.0.0
[1.0.3]: https://github.com/davidedalcortivo/Forget/releases/tag/v1.0.3
[1.0.2]: https://github.com/davidedalcortivo/Forget/releases/tag/v1.0.2
[1.0.1]: https://github.com/davidedalcortivo/Forget/releases/tag/v1.0.1
[1.0.0]: https://github.com/davidedalcortivo/Forget/releases/tag/v1.0.0
