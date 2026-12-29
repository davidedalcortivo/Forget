# Forget

[![Build & Test](https://github.com/davidedalcortivo/Forget/actions/workflows/build-test.yml/badge.svg)](https://github.com/davidedalcortivo/Forget/actions/workflows/build-test.yml)
![Core line coverage](https://raw.githubusercontent.com/davidedalcortivo/Forget/main/assets/badges/coverage.svg)
[![Buy Me A Coffee](https://img.shields.io/badge/-Buy_Me_A_Coffee-ffdd00?style=flat&logo=buy-me-a-coffee&logoColor=black)](https://buymeacoffee.com/davidedalcortivo)

A thin, provider-aware extension layer on top of [Dapper](https://github.com/DapperLib/Dapper): type-safe CRUD
(single-row or multi-row), filtering, sorting, and paging against one mapped table at a time, with SQL
generated correctly for the engine you're actually running against, not a lowest-common-denominator translation.
Supports **MySQL**, **Oracle**, **PostgreSQL**, and **SQL Server**.

It sits between raw Dapper and a full ORM: you still map plain classes to tables with a handful of attributes, but
you can forget hand-writing (and hand-maintaining, across 4 dialects) the same
`SELECT`/`UPDATE`/`INSERT`/`DELETE`/`MERGE` boilerplate for every entity.

## Why

|                                                    | Dapper           | Forget                              | EF Core                                   |
|----------------------------------------------------|-------------------|--------------------------------------------|--------------------------------------------|
| Single-row CRUD                                      | You write the SQL | Generated, one line per call                | Generated                                   |
| Multi-row update/insert/delete/upsert                | You write the SQL | ✅ Generated, one round trip per batch of a size you choose, all in one transaction | Generated, but inconsistently: one statement per row or one multi-row statement, depending on provider and operation |
| Filter built from a compile-time LINQ expression     | You write the SQL | ✅ `Expression<Func<T, bool>>`              | ✅                                           |
| Filter built dynamically at runtime (e.g. from a query string, with no `Expression` in sight) | You write the SQL | ✅ `FilterDescriptor`/`FilterGroup`, by property name | Needs `Expression.Lambda` plumbing or a package like `System.Linq.Dynamic.Core` |
| Upsert on a natural (non-identity) key               | You write the SQL | ✅ `[UpsertKey]`, one call across all 4 providers | Needs manual logic or a third-party package |
| Multi-table joins / result-set mapping to several types | ✅ `splitOn`      | ❌ (see [What this isn't](#what-this-isnt)) | ✅                                           |
| Change tracking, migrations, lazy loading            | ❌                | ❌                                           | ✅                                           |

If you need joins across unrelated entities, keep using Dapper directly for that one query. Forget doesn't
replace it; it removes the repetitive single-table code around it.

## Install

Pick the package for your database; each one pulls in `Forget.Core` and the underlying ADO.NET driver
automatically.

| Database   | Package                                                        | Connection type      |
|------------|------------------------------------------------------------------|-----------------------|
| MySQL      | [`Forget.MySql`](https://www.nuget.org/packages/Forget.MySql)         | `MySqlConnection`     |
| Oracle     | [`Forget.Oracle`](https://www.nuget.org/packages/Forget.Oracle)       | `OracleConnection`    |
| PostgreSQL | [`Forget.PostgreSql`](https://www.nuget.org/packages/Forget.PostgreSql) | `NpgsqlConnection`    |
| SQL Server | [`Forget.SqlServer`](https://www.nuget.org/packages/Forget.SqlServer) | `SqlConnection`       |

```bash
dotnet add package Forget.SqlServer
```

## Quickstart

Map an entity with plain data-annotation attributes:

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

// UpsertKeyAttribute, and later FilterDescriptor/FilterGroup/ComparisonOperator/SortDescriptor
using Forget.Core.Models;

[Table("Products")]
public class Product
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [UpsertKey]
    public string Sku { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool IsActive { get; set; }
}
```

Then use the connection extension methods. Every method below exists identically (same name, same overloads) on
all 4 providers, and each has both a synchronous and an asynchronous overload (`GetAll`/`GetAllAsync`,
`Insert`/`InsertAsync`, and so on); only the `using` and the connection type change.
`[UpsertKey]` (on `Sku` above) makes `Upsert`/`UpsertAsync` match rows by that column instead of the identity
column. See [Upsert on a natural key](#upsert-on-a-natural-key-one-call-a-different-correct-statement-per-engine)
below for what actually runs:

```csharp
using Forget.SqlServer.Extensions;
using Microsoft.Data.SqlClient;

await using SqlConnection connection = new(connectionString);

IReadOnlyList<Product> all = await connection.GetAllAsync<Product>();
// Every method also has a synchronous overload with the same name minus "Async". The rest of this example
// sticks to async, but this one works identically: IReadOnlyList<Product> all = connection.GetAll<Product>();

Product? product = await connection.GetByIdAsync<Product>(id: 42);

await connection.InsertAsync(new Product { Sku = "SKU-1", Name = "Widget", Category = "Tools", Price = 9.99m, IsActive = true });

await connection.UpdateAsync(product!);

await connection.UpsertAsync(new Product { Sku = "SKU-1", Name = "Widget", Category = "Tools", Price = 12.50m, IsActive = true });

await connection.DeleteAsync<Product>(id: 42);
```

## Filtering, two ways

A predicate you can write at compile time works exactly like you'd expect:

```csharp
IReadOnlyList<Product> cheapTools = await connection.GetAllAsync<Product>(
    p => p.Category == "Tools" && p.Price < 20 && p.IsActive);
```

But a search endpoint rarely knows its filters at compile time: they come from a query string, a search form,
an API request body.
Raw Dapper gives you nothing here beyond string concatenation, and EF Core needs you to build `Expression` trees
by hand (or add `System.Linq.Dynamic.Core`).
Forget's `FilterDescriptor`/`FilterGroup` build the exact same kind of filter from plain data (a property
**name**, not a property **selector**), so it composes cleanly from untyped input:

```csharp
// PropertyName and Value could come straight from Request.Query, validated against Product's real properties.
FilterGroup<Product> filter = new(
[
    new FilterDescriptor<Product>("Category", "Tools"),
    new FilterDescriptor<Product>("Price", 20m, ComparisonOperator.LessThan),
    new FilterDescriptor<Product>("Name", "wid", ComparisonOperator.Contains, ignoreCase: true)
]);

IReadOnlyList<Product> results = await connection.GetAllAsync(filter);
```

`GetAll`, `GetFirst`, `GetFirstOrDefault`, `GetSingle`, `GetSingleOrDefault`, `GetPage`, `Update`, `Delete`,
`Exists`, `Count`, `Avg`, `Sum`, `Min`, and `Max` (and their respective asynchronous overloads) all accept either
shape. Pick whichever fits the call site: they translate to the same SQL.

### What a predicate can contain

A predicate is translated to SQL, not run, so it can only contain what has a SQL equivalent. Anything else throws a
`NotSupportedException` that names the expression, before any query is sent.

| | Supported |
|---|---|
| Comparisons | `==`, `!=`, `<`, `<=`, `>`, `>=` between a column and a value (on either side, `5 < p.Id`) or between two columns, combined with `&&`, `\|\|` and `!` |
| The value | a literal, a variable, a field, a property or a member of one of them (`request.Filter.Category`), a constant, a static property such as `DateTime.UtcNow`; of any type the driver can bind (`Guid`, `DateTime`, `enum`, ...) |
| `null` | `p.Note == null`, `p.Note != null`, and a variable that is `null` |
| Nullable columns | `p.Deleted.HasValue`, `!p.Deleted.HasValue`, `p.Deleted.HasValue == false`, `p.Deleted.Value > since` |
| Booleans | `p.IsActive`, `!p.IsActive`, `p.IsActive == flag` |
| Text | `==`, `Equals` (also with `StringComparison.OrdinalIgnoreCase`), `string.Compare(a, b) < 0`, `Contains`, `StartsWith` and `EndsWith` (also with a `StringComparison`), `ToLower()`, `ToUpper()`, `ToString()`; the argument of `Contains`, `StartsWith` and `EndsWith` must be a value, not a column |
| Collections | `ids.Contains(p.Id)` and `!ids.Contains(p.Id)` on an array, a `List<T>`, a `HashSet<T>` or any `IEnumerable<T>` (translated to `IN` and `NOT IN`, or to `= ANY` on PostgreSQL) |

What is not translated: arithmetic (`p.Price * 2`, `x + 1`, `-x`), other members of a string (`Length`, `Trim()`,
`Substring()`, `string.IsNullOrEmpty`, concatenation with `+`), `Math`, parts of a date (`p.Created.Year`), enum flags
(`HasFlag`, `&`), `GetValueOrDefault()`, `Equals` on anything but a string, LINQ (`Any`), and `new`, `?:`, `??`, `is`,
`as`, a method call or an indexer used as a value. Compute the value in a variable first
(`DateTime since = DateTime.UtcNow.AddDays(-1);`) and compare with that. The negation of a variable in a comparison,
`p.IsActive == !flag`, is sent as `IsActive = NOT @p_0`, which only PostgreSQL accepts: write `bool wanted = !flag;` first.

A cast is not applied: `p.Id == (int)value` sends `value` with its own type, because Forget never converts one type
into another.

### Sorting and paging

```csharp
IReadOnlyList<Product> page = await connection.GetPageAsync<Product>(
    predicate: p => p.IsActive,
    sortDescriptors: [new SortDescriptor<Product>(p => p.Price, SortDirection.Descending)],
    skip: 20,
    take: 10);
```

## Common parameters

Besides what each operation needs, the methods share a few optional parameters:

| Parameter | Taken by | What it does |
|-----------|----------|--------------|
| `transaction` | Every method that runs SQL, except `LoadDbCache`/`LoadDbCacheAsync` | The transaction the call runs in, as the provider's own type: `MySqlTransaction`, `OracleTransaction`, `NpgsqlTransaction` or `SqlTransaction`. See [Transactions](#transactions). |
| `commandTimeout` | Every method that runs SQL | The seconds each command may run before it times out. A multi-row method that needs several round trips gives each of them this timeout. `null` keeps the driver's default. |
| `cancellationToken` | The asynchronous overloads | Cancels the call. |
| `batchSize` | `GetByIdRange`, `UpdateRange`, `InsertRange`, `DeleteRange` and `UpsertRange`, and their `*RangeCommands` | The most rows (or ids) sent in one round trip, `500` by default. Zero or less sends them all in one round trip, as far as the engine allows: Forget never goes past SQL Server's limit of about 2,100 parameters per command (and 1,000 rows per `INSERT ... VALUES`), or Oracle's 1,000 ids per `IN` clause in `DeleteRange`, whatever you pass. |
| `populateIds` | `InsertRange` and `UpsertRange`, and their `*RangeCommands` | `true` to set on each entity the key the database generated for its row, `false` by default. See [Keys generated by the database](#keys-generated-by-the-database). |

### Transactions

Every call you pass a transaction to runs in it, and committing or rolling it back stays up to you. The synchronous
`BeginTransaction()` returns the provider's own type on every driver. `BeginTransactionAsync()` does too on
MySqlConnector and Npgsql, but returns `DbTransaction` on ODP.NET and SqlClient, so on those two it needs a cast:

```csharp
await connection.OpenAsync();
await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync();

await connection.InsertAsync(new Product { Sku = "SKU-2", Name = "Gadget", Category = "Tools", Price = 4.50m },
    transaction: transaction);
await connection.UpdateAsync<Product>(new { IsActive = false }, p => p.Category == "Discontinued",
    transaction: transaction);

await transaction.CommitAsync();
```

A multi-row write (`UpdateRange`, `InsertRange`, `DeleteRange`, `UpsertRange`) can take several round trips, so if
you don't pass a transaction, Forget opens one of its own to keep the call atomic. It commits the transaction after
the last round trip and rolls it back if any of them fails, so a call that fails leaves none of its rows behind.
`Upsert` on SQL Server does the same, because it runs two statements (see
[Upsert on a natural key](#upsert-on-a-natural-key-one-call-a-different-correct-statement-per-engine)).

The other calls never open one of their own. A call that runs a single statement doesn't need it, since the database
applies a statement entirely or not at all. `GetByIdRange` can take several round trips, but it only reads, so there
is nothing to commit or roll back.

A transaction that belongs to another connection is rejected with an `ArgumentException` before any SQL runs.

## Correctness details worth knowing about

Every provider is designed individually at the query-generation level: the same C# call can, and usually does,
produce a genuinely different statement depending on which engine it runs against.
What follows is a handful of concrete examples of that, not an exhaustive list of every place the 4 providers
diverge.

A few smaller, mostly mechanical ones:

- **MySQL** escapes `LIKE` patterns (for `Contains`/`StartsWith`/`EndsWith`) accounting for MySQL's own C-style
  backslash escaping inside string literals, which differs from the other three engines and is easy to get wrong
  with one shared `ESCAPE` clause.
- **PostgreSQL** translates `Enumerable.Contains`/`ComparisonOperator.In` to `= ANY(@p_0_)` when the collection is
  homogeneously typed (Npgsql needs a genuinely typed array for that). A list of mixed types is written out as
  `IN (@p_0_0, @p_0_1, ...)`, one parameter per element, as Dapper expands a list on the other three providers; on
  Npgsql Dapper does not, because it binds a list as one array.

And a few bigger ones:

### Upsert on a natural key: one call, a different correct statement per engine

```csharp
await connection.UpsertAsync(new Product { Sku = "SKU-1", Name = "Widget", Category = "Tools", Price = 12.50m, IsActive = true });
```

What actually runs is deliberately *not* the same statement re-parameterized four times:

- **MySQL**: `INSERT INTO ... VALUES (...) AS new ON DUPLICATE KEY UPDATE col = new.col, ...`
- **Oracle**: a block with an `UPDATE ... WHERE ...` and, if it updates no row, an `INSERT ...`, both returning the
  generated key, which a `MERGE` can't do before 23ai. When there is no generated key to return, it is
  `MERGE INTO ... USING (SELECT ... FROM DUAL) SOURCE ON (...) WHEN MATCHED THEN UPDATE ... WHEN NOT MATCHED THEN INSERT ...`.
  (Neither is atomic against a concurrent insert of the same key: if two sessions upsert a key that doesn't
  exist yet at the same moment, one of them can fail with `ORA-00001`. Forget doesn't retry, so handle that error
  and call again; the row exists by then, and it is updated. The key needs a `UNIQUE` constraint: without one, Oracle
  accepts both rows.)
- **PostgreSQL**: `INSERT INTO ... VALUES (...) ON CONFLICT (...) DO UPDATE SET col = EXCLUDED.col, ...`
- **SQL Server**: *not* `MERGE`, which is a documented, well-known source of concurrency correctness bugs.
  Instead: `UPDATE ... WITH (UPDLOCK, HOLDLOCK) SET ... WHERE ...` followed by a conditional `INSERT` guarded by
  `IF @@ROWCOUNT = 0`, wrapped in a transaction Forget manages for you if you don't supply one.

Each engine gets the statement that is right for it, rather than one statement that parses everywhere but is slow or
unsafe under concurrency on at least one of them.

Without `[UpsertKey]`, rows are matched by `Id`. If the database generates it, the `Id` can't be part of an `INSERT`, so
MySQL and PostgreSQL would never see a conflict. There, when the `Id` has a value, Forget runs an
`UPDATE ... WHERE Id = ...` and then an `INSERT ... WHERE NOT EXISTS (...)`: an `Id` that exists is updated, any other one
is inserted with a new `Id`. An entity whose `Id` has no value (`0`, `null`, an empty `Guid` or `string`) is a new row, and
gets the statement above. `UpsertRange` runs the pair once for all the rows of a batch that have an `Id`, or once for each of
them with `populateIds`. If you know that they all exist, `UpdateRange` does the same with one statement.

Upserts from many connections at once are covered by tests on all 4 providers: a key with a `UNIQUE` constraint, or one
generated by the database, never ends up with two rows.
Some calls can fail, though, mostly because the database chose them as the victim of a deadlock. Forget doesn't retry, so
handle the error and call again:

- **MySQL**: a deadlock (error 1213), when many connections upsert by `Id` a row that was just deleted.
- **Oracle**: `ORA-00001`, as described above, and a deadlock (`ORA-00060`) in a multi-row upsert of overlapping keys.
- **SQL Server**: a deadlock (error 1205), in a multi-row upsert of overlapping keys, or when many connections add the
  first rows to an empty table whose `Id` is generated.
- **On every provider**: a deadlock, when two multi-row upserts write the same rows in a different order.

### Avg, on every provider: read as text, converted to `decimal` in C#

Database numeric types can carry more precision than .NET's `decimal` can hold: MySQL's `DECIMAL` goes up to 65
digits, Oracle's `NUMBER` up to 38 significant digits, PostgreSQL's `NUMERIC` is effectively unbounded, and SQL
Server's `AVG` on a `decimal(p,s)` column returns `decimal(38,s)`, while `System.Decimal` only holds about
28-29.
Averaging routinely produces exactly this kind of long, non-terminating result, and reading it as a native
decimal scalar risks the ADO.NET driver itself failing before Forget ever gets a say.

So on all 4 providers, the database returns the average as text instead of a raw decimal, and `Avg`/`AvgAsync`
then converts that text into a `decimal` in C# with its own parser: precision beyond what `decimal` can represent
is rounded off, and only a magnitude that genuinely doesn't fit throws `OverflowException`.
`Sum`/`SumAsync` doesn't go through any of this: summing a column doesn't introduce precision beyond what it
already had, so it reads the native decimal scalar directly.
The exact SQL each provider uses to produce that text is visible via `AvgCommand`, if you want to see it.

### Oracle: one statement and one array per column

Multi-row `VALUES (...), (...)` (the table value constructor) only arrived with Oracle 23ai, and many production
databases still run older releases. The form that works everywhere, one `SELECT ... FROM DUAL` per row joined by
`UNION ALL`, grows with the rows: Oracle has to compile a long statement, and a `NULL` in one row and a number in
another fail with `ORA-01790` ("expression must have same datatype as corresponding expression") unless every value is
cast.

So `UpdateRange`, `InsertRange` and `UpsertRange` use ODP.NET's array binding. The statement is the one for a single row,
each parameter holds the values of its column for all the rows, and they travel in one round trip:

```sql
INSERT INTO "Products" (
    "Sku",
    "Name",
    "Category",
    "Price",
    "IsActive"
)
VALUES (
    :Sku,
    :Name,
    :Category,
    :Price,
    :IsActive
)
```

`UpdateRange` sends an `UPDATE` this way and `UpsertRange` a `MERGE`. Dapper still prepares every value, so types and type
handlers work as in `Insert`, and a `null` can be in any row. A few things to know:

- **The rows are written one after the other.** An `InsertRange` with a row that refers to another one, such as a child and
  its parent, needs the parent first, and an `UpdateRange` can't swap a unique value between two rows. With the same key
  twice, the last row wins.
- **A row that fails is reported with `ORA-24381`**, and the actual error, such as `ORA-00001`, is in the `Errors` of the
  exception, with the position of the row in `ArrayBindIndex`. Forget sets a savepoint before each round trip, so the one
  that fails leaves none of its rows, in your own transaction too.
- **An array has one type.** A type handler that gives two unrelated ones to the values of a column, such as a number and
  a text, makes the call fail before it writes: use a `batchSize` of 1.

In `UpdateRange` and `UpsertRange`, a value is converted to the type of its column, such as
`CAST(:Price AS NUMBER(18,2))`, unless it is a text for a text column or the column is a `RAW`. A key is then compared as
the column stores it, and the `MERGE` can use the index of a `DATE` key. On the first call for a given entity and
connection, Forget reads the types of the columns with one query on Oracle's data dictionary (`ALL_TAB_COLUMNS`), and
then caches them.

The `Product` above has one more problem on Oracle before 23ai: those releases have no boolean type in SQL, and
ODP.NET binds a C# `bool` as one, so writing `IsActive` fails with `ORA-00932` ("NUMBER expected, got BOOLEAN").
Forget passes every value to Dapper as it is, so a Dapper type handler, registered once at startup, fixes it for every
statement Forget sends:

```csharp
using System.Data;
using Dapper;

public sealed class BooleanAsNumberHandler : SqlMapper.TypeHandler<bool>
{
    public override void SetValue(IDbDataParameter parameter, bool value)
    {
        parameter.DbType = DbType.Int16;
        parameter.Value = value ? 1 : 0;
    }

    public override bool Parse(object value) => Convert.ToInt32(value) != 0;
}

// Dapper maps bool itself, and only asks a handler about types it doesn't map
SqlMapper.RemoveTypeMap(typeof(bool));
SqlMapper.AddTypeHandler(new BooleanAsNumberHandler());
```

The column stays a `NUMBER(1)`. Updates, inserts, upserts and filters such as `p.IsActive == flag` now bind 1 or 0, and
reads turn the number back into a `bool`. The handler applies to every Dapper call in the process, so register it only
where the application talks to such an Oracle; on 23ai and later it isn't needed.

### PostgreSQL: the rows as arrays, read with `unnest`

On PostgreSQL too, `UpdateRange`, `InsertRange` and `UpsertRange` send one array per column, and the statement reads the
rows from them:

```sql
INSERT INTO "Products" (
    "Sku",
    "Name",
    "Category",
    "Price",
    "IsActive"
)
SELECT
    *
FROM unnest(
    @Sku::character varying[],
    @Name::character varying[],
    @Category::character varying[],
    @Price::numeric(18,2)[],
    @IsActive::boolean[]
) AS "source";
```

The SQL is the same for any number of rows, and a batch can hold more values than the 65,535 parameters a command can
have. The type of each array comes from the catalog, so a `null` can be in any row, and a `string` can go into a `jsonb`,
`uuid` or enum column. A text too long for its column is an error, not cut to fit.

In two cases the rows are a list of `VALUES`, with one parameter per value: when the entity has an array column, such as
`text[]`, which `unnest` would flatten, and when the values of a column have different types, such as an `object` property
with an `int` in one row and a `decimal` in another. With `populateIds`, there is one `INSERT` per row, still in one round
trip.

### SQL Server: safe aggregation, and one place we didn't intervene

Summing an `int`/`smallint`/`tinyint` column over enough rows can overflow that type's range, so `Sum`/`Avg` cast
it to `BIGINT` first: the same value, just in a container wide enough not to overflow.

That cast doesn't (and can't, without inventing an arbitrary precision) give `Avg` fractional precision, though:
T-SQL's own `AVG` returns the same exact numeric type as its input, so averaging an integer-typed column still
returns a truncated whole number: `AVG` of `1, 2, 4` is `2`, not `2.33`, identical to what a hand-written
`AVG(column)` query returns.
We considered "fixing" this and decided not to. A translation bug, like an extra escape character that silently breaks
a search, has one correct answer. Here there is none: any fractional precision would be an arbitrary choice, and it
isn't Forget's to make.
Because it fails silently, with a plausible number and no exception, this behavior is documented on every
`Avg`/`AvgAsync`/`AvgCommand` overload and covered by a regression test.

## Entity mapping attributes

| Attribute                              | Effect                                                                 |
|------------------------------------------|---------------------------------------------------------------------|
| `[Key]`                                   | Marks the identifier property. Only one property can have it. If omitted, a property named `Id` is used. |
| `[UpsertKey]`                             | Marks one or more properties as the natural key used to match rows on upsert. Multiple properties form a composite key. Without it, upsert matches on the `[Key]`/`Id` property. |
| `[Table("...", Schema = "...")]`          | Sets the table name and, optionally, its schema (without the attribute: the class name, no schema; see below). |
| `[Column("...")]`                         | Overrides the SQL column name for a property.                        |
| `[NotMapped]`                             | Excludes a property entirely.                                        |
| `[DatabaseGenerated(...)]`                | A property with `Identity` or `Computed` is never written by the library, only read back. If it is the key, `Insert` and `Upsert` set it on the entity, and `InsertRange` and `UpsertRange` do when you ask: see [below](#keys-generated-by-the-database). |

### Keys generated by the database

When the key is marked with `[DatabaseGenerated]`, `Insert` and `Upsert` read it back and set it on the entity. After an
`Upsert` it is the key of the row that was inserted or updated:

```csharp
Product product = new() { Sku = "PEN-1", Name = "Pen" };
await connection.InsertAsync(product);
// product.Id is the key of the new row
```

The property needs a setter, which can be private. In these cases the row is written, but the entity keeps the value it
had:

- **MySQL:** the key is not an `AUTO_INCREMENT` number, for example a `DEFAULT (UUID())`.
- **Oracle:** the property is not a number, a `string` or a `byte[]`.
- **SQL Server:** the key is a number, but it comes from a sequence and not from an `IDENTITY` column. An `Upsert` that
  updates a row reads it anyway.

`InsertRange` and `UpsertRange` set the keys only when you ask for them, because reading them back usually takes longer:

```csharp
List<Product> products = [new() { Sku = "PEN-2", Name = "Blue pen" }, new() { Sku = "PEN-3", Name = "Red pen" }];
await connection.InsertRangeAsync(products, populateIds: true);
// every product has its key
```

After an `UpsertRange`, it is the key of the row that was inserted or updated. For both methods:

- Each key goes to the entity of its row. Where the database doesn't guarantee the order of the keys returned by a
  multi-row statement, Forget sends one statement per row, still `batchSize` rows in a single round trip.
- Pass a list or an array, not a LINQ query that creates the entities, such as a `Select`. A query runs again every time
  you read it, so you would find new entities without their keys: call `ToList` first, and use that list afterwards.
- The keys are set at the end, when every row has been written. If the call fails, the entities keep the keys they had.
  If you pass a transaction and roll it back later, they keep the new ones.
- When the key can't be read back, as in the three cases above, the call fails and rolls back its own transaction, so
  nothing is written. If you passed one of yours, roll it back. A key that isn't marked with `[DatabaseGenerated]`, or has
  no setter, makes it fail before writing.
- On PostgreSQL, a trigger can discard a new row or an update without an error. That row returns no key, so its entity
  keeps the value it had, the others get theirs, and the number of rows returned is lower.

To give the key back, the database has to read it. On Oracle and PostgreSQL, and on SQL Server when the key is not a
number, `Insert` therefore needs the right to read the table, not only to insert into it. With `populateIds`,
`InsertRange` needs it on SQL Server with a numeric key too. Without it, `InsertRange` reads nothing back: a user who can
only insert can call `InsertRange([product])`.

### What the entity maps, and what Forget leaves alone

- **The entity maps the columns it declares.** The table can have more columns than the entity (audit or legacy
  columns, say): those are never selected and never written, so a database default applies on insert. A mapped
  property whose column does not exist in the table fails with a message naming the property and the column.
- **Names are used exactly as written.** Forget quotes every table, schema and column name (`` `...` `` on MySQL,
  `"..."` on Oracle and PostgreSQL, `[...]` on SQL Server) and doubles the closing quote character inside a name. So any
  name the database accepts works, spaces, accented letters, `#`, `$` and hyphens included, and on Oracle and PostgreSQL
  the case has to match the table's (a table created as `products` is not `"Products"`). Two kinds of name are refused
  the first time the entity is used, because they would be rewritten before the database reads the SQL: one with a
  curly brace, which Forget's SQL templates and Dapper use as markers, and one containing what Dapper takes for a
  parameter, such as `@p_1_` or `?Name?`. A table created without quotes, such as `CREATE TABLE products (name ...)`, is
  stored in uppercase on Oracle and in lowercase on PostgreSQL, so map it with the names as stored:
  ```csharp
  [Table("PRODUCTS")]
  public class Product
  {
      ...

      [Column("NAME")]
      public string Name { get; set; } = string.Empty;

      ...
  }
  ```
- **Without a schema, the database finds the table.** An entity with a schema, such as
  `[Table("Products", Schema = "sales")]`, is always qualified with that schema. Without one, the table is left
  unqualified, so each connection gets the table its own session resolves, as with hand-written SQL: the connection's
  database on MySQL, the current schema on Oracle (the user's, or the one set with `ALTER SESSION SET CURRENT_SCHEMA`),
  the `search_path` on PostgreSQL, the user's default schema (then `dbo`) on SQL Server. One entity works with a
  database or a schema per tenant.
- **Types are Dapper's.** Forget does not map or convert types. Any type Dapper can bind, or that you register a
  `SqlMapper.TypeHandler` for, works the same way through Forget (the Oracle section above registers one that binds
  `bool` as a number).
- **Values are checked, not converted.** An id or a filter value (a comparison), and a value you set with
  `Update`/`UpdateAsync` and an object such as `new { Price = 10 }` (a write), reach Dapper as you passed them. Forget
  rejects one with an `ArgumentException` when its type could lose precision or change meaning for the property, or
  when the drivers cannot bind it. The table below says what is accepted. The one exception to "not converted" is a list
  of bytes, or of enum values whose underlying type is byte (as ids, in an `In` filter or in `Contains`): it is bound as
  a list of `short`, because every driver binds a `byte[]` as one binary value. A `short` holds every byte, so the
  values compared are the same.
- **Column metadata is read once.** A few operations need the table's column types: `UpdateRange` and `UpsertRange` on
  Oracle, `UpdateRange`, `InsertRange` and `UpsertRange` on PostgreSQL, and `Sum` and `Avg` on SQL Server, with their
  `Async` versions. `InsertRange` and `UpsertRange` don't need them with `populateIds`.
  Forget reads them the first time it needs them, or when you call `LoadDbCache`/`LoadDbCacheAsync` yourself, and
  keeps them until the process ends, per entity and per database. A name without a schema can mean another table for
  another user on Oracle, another `search_path` on PostgreSQL or another user on SQL Server, so each of those gets its
  own copy too. Nothing refreshes them: after altering a column, restart the process.

| Value type | Comparison (id, filter) | Write (`Update`) |
|---|---|---|
| The property's own type | accepted | accepted |
| `byte`, `short`, `int`, `long` for an integer property | accepted, in any width (`GetById(1L)` on an `int` key) | only into a wider property (`int` for a `long`; a `long` for an `int` is rejected, cast it yourself) |
| `byte`, `short`, `int`, `long` for a `decimal` | accepted | accepted |
| `byte`, `short`, `int` for a `double`; `byte`, `short` for a `float` | accepted | accepted |
| An enum for its underlying type, and the other way round | accepted | accepted |
| `string` for a number, `int` or `long` for a `float`, `long` for a `double`, `decimal` or `double` for an integer, a `float` for a `double` (`1.1f` is not `1.1`) | rejected | rejected |
| `sbyte`, `ushort`, `uint`, `ulong` for a property of another type | rejected (Oracle, PostgreSQL and SQL Server cannot bind them) | rejected |
| A list of bytes, or of enum values whose underlying type is byte (as ids, in an `In` filter or in `Contains`) | accepted, bound as a list of `short` (every driver binds a `byte[]` as one binary value) | not applicable |
| A single `byte[]` as the value of an `In` filter on a `byte[]` property | rejected: it is one value, use `Equal` or a list of byte arrays | not applicable |

The *Write* column is for `Update`/`UpdateAsync` with a values object such as `new { Price = 10 }`; `Update` with an
entity is typed by the entity, so there is nothing to check.

A comparison never writes anything, so a value too large for the column simply finds no row. A write with a value
that does not fit is an error at best: MySQL without strict mode clips it, Oracle can store it and then fail to read
the row back into an `int`, and PostgreSQL and SQL Server reject it. Hence the stricter rule.

## What this isn't

Forget is deliberately single-table: there is no multi-mapping, no `splitOn`, no join-building across
unrelated entities.
Every generated statement targets exactly one table.
For a query that spans several tables, drop down to Dapper directly on the same connection. Forget doesn't
try to replace it; it exists so that most of your single-table data access code doesn't need to be Dapper's raw
SQL either.

It also doesn't do change tracking, migrations, or lazy loading. If you need those, you likely want EF Core.

## Performance notes

- Per-entity reflection (property/attribute scanning) happens once per `TEntity` on first use, not on every call,
  guarded by the CLR's own thread-safe static-constructor initialization.
- Property access uses compiled expression-tree getters, not `PropertyInfo.GetValue` reflection.
- Generated SQL is cached as a template per `(entity type, provider)` pair and rendered by substituting only the
  parts that vary per call (the filter, the sort, the parameter values), so it isn't rebuilt from scratch every time.

See [benchmarks/README.md](benchmarks/README.md) for the full numbers against hand-written Dapper and EF Core, and
[The Batch Size Bug](https://davidedalcortivo.github.io/Forget/the-batch-size-bug.html) for the story behind some of
them.

## Inspecting generated SQL without running it

Every execution method (`GetAll`/`GetAllAsync`, `InsertRange`/`InsertRangeAsync`, `Upsert`/`UpsertAsync`, ...) has
a matching `*Command`/`*Commands` method that builds and returns the SQL text and parameters without executing
them, which is useful for logging, testing, or executing manually:

```csharp
DbCommandInfo command = connection.UpsertCommand(product);
// command.Sql, command.Parameters
```

## Versioning

This project follows [Semantic Versioning](https://semver.org/): breaking changes bump the major version,
backwards-compatible additions bump the minor version, and fixes bump the patch version.
See [CHANGELOG.md](CHANGELOG.md) for release history.

## License

Apache-2.0 (see [LICENSE](LICENSE)).
