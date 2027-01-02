# Benchmarks

Forget against hand-written Dapper and EF Core, on PostgreSQL, with [BenchmarkDotNet](https://benchmarkdotnet.org/).
You need the .NET 10 SDK and Docker: every benchmark starts its own PostgreSQL 16 container (Testcontainers) with a table
of 50,000 rows.

```bash
dotnet run -c Release --project benchmarks/Forget.Benchmarks -- --filter "*"
```

The whole run takes about 40 minutes, almost half of it `RangeBenchmarks` (10,000 rows written one at a time are slow by
design; see below). Use `--filter "*SingleRow*"` (or `*Filter*`, `*Range*`, `*GeneratedId*`, `*Generation*`) to run one
group, and `--job short` for a quick look that is not precise enough to quote.

## What is measured

| Group | Operations | Variants |
|---|---|---|
| `SingleRowBenchmarks` | `GetById`, `Update`, `Insert` | Dapper, Forget, EF Core |
| `FilterBenchmarks` | `GetAll` with a filter, `GetAll` with `Contains` on 10 ids, `GetAll` with `StartsWith`, `GetPage` with a filter, a sort and a page | Dapper, Forget, EF Core |
| `RangeBenchmarks` | `GetByIdRange`, `UpdateRange`, `InsertRange`, with 100, 1000 and 10,000 rows, out of a table of 50,000 | Dapper, Forget, EF Core |
| `GeneratedIdBenchmarks` | `InsertRange` that sets the generated keys on the entities (`populateIds: true`), with 100, 1000 and 10,000 rows | Dapper, Forget, EF Core |
| `GenerationBenchmarks` | Building the command of `GetById` (and its typed overload), `GetAll` and `GetPage`, without a database | Forget |
| `RangeGenerationBenchmarks` | Building the commands of `GetByIdRange` and `DeleteRange` (and their typed overloads) for 100, 1000 and 10,000 ids, without a database | Forget |

For the writes, Dapper sends one statement per row, which is what `Execute` does with a list. It is the simplest code,
not the fastest: with Dapper you can also write by hand the statement with one array per column that Forget sends. A bulk
load with `COPY` is a different operation and is not compared here, and neither is `UpsertRange`, because EF Core has no
upsert. `GetByIdRange` has two Forget variants: the `_Typed` one makes the same call with `GetByIdRange<Product, int>`,
which takes the ids as a sequence of `int`, as Dapper and EF Core do.

## How it is kept fair

- Every library uses the same open connection. EF Core creates a new `DbContext` for each operation, as an application
  does, and reads without change tracking.
- The filters use a value captured from a variable, as a filter built from a request does, not a literal.
- Forget and EF Core use the same batch size, so they send the same number of commands. The writes use 500 rows, which is
  the default of Forget (`MaxBatchSize(500)` for EF Core, whose own default on PostgreSQL is 1000). `GetByIdRange` sends
  all the ids in one query, as Dapper and EF Core do.
- Writes commit: Dapper and Forget inside an explicit transaction, EF Core through `SaveChanges`, which has its own.
- Before measuring, the setup runs every variant once and stops if it does not return, or store, the same rows as the
  Dapper baseline. A benchmark that compares different work does not run.

## Docker inside WSL 2

If Docker runs inside a WSL 2 distribution and the benchmarks run on Windows, the connection to `localhost` goes through a
relay that adds latency and, when a response is larger than about 64 KB, stalls it for about 40 ms. That is a cost of the
relay, not of the library, and it hits whichever library reads the response too slowly. Set `FORGET_BENCHMARK_HOST` to the
address of the WSL machine (`wsl hostname -I`) so that the benchmarks connect to it directly:

```bash
FORGET_BENCHMARK_HOST=$(wsl hostname -I | awk '{print $1}') dotnet run -c Release --project benchmarks/Forget.Benchmarks -- --filter "*"
```

## Reading the results

The numbers below come from the development version of 3.0, measured in December 2026 on Windows 11 with an AMD Ryzen 7
8845HS, .NET 10.0.16, EF Core 10 and PostgreSQL 16 in Docker Desktop. The times depend on the machine, on Docker and on
the disk under it, so compare the ratios and the allocated memory, not the absolute values. In every table, the ratio in
brackets is the time compared with Dapper, and the size is the memory allocated by one call.

### Single rows and filters: close to Dapper

| | Dapper | Forget | EF Core |
|---|---|---|---|
| `GetById` | 549 µs, 1.0 KB | 564 µs (1.03x), 2.8 KB | 650 µs (1.19x), 40 KB |
| `Update` | 574 µs, 1.8 KB | 582 µs (1.01x), 6.0 KB | 652 µs (1.14x), 44 KB |
| `Insert` | 538 µs, 1.9 KB | 540 µs (1.00x), 5.3 KB | 615 µs (1.14x), 44 KB |
| `GetAll` with a filter | 866 µs, 62 KB | 885 µs (1.02x), 65 KB | 975 µs (1.13x), 122 KB |
| `GetAll` with `Contains` | 576 µs, 3.7 KB | 593 µs (1.03x), 8.2 KB | 676 µs (1.17x), 45 KB |
| `GetAll` with `StartsWith` | 3.45 ms, 285 KB | 3.44 ms (1.00x), 289 KB | 3.61 ms (1.04x), 420 KB |
| `GetPage` | 786 µs, 6.2 KB | 797 µs (1.01x), 12 KB | 918 µs (1.17x), 54 KB |

These calls spend most of their time waiting for the database, which is why the differences are small.
`GenerationBenchmarks` shows what Forget itself costs, without a database: 126 ns to build the command of `GetById`,
80 ns for `GetAll`, 915 ns for `GetAll` with a filter and 1.6 µs for `GetPage` with a filter and a sort.

### UpdateRange and InsertRange: one array per column

| | Dapper | Forget | EF Core |
|---|---|---|---|
| `UpdateRange`, 100 rows | 52 ms, 172 KB | 1.7 ms (0.03x), 307 KB | 6.5 ms (0.12x), 890 KB |
| `UpdateRange`, 1000 rows | 522 ms, 1.7 MB | 7.4 ms (0.01x), 2.9 MB | 56 ms (0.11x), 8.4 MB |
| `UpdateRange`, 10,000 rows | 5,227 ms, 17 MB | 83 ms (0.02x), 29 MB | 633 ms (0.12x), 83 MB |
| `InsertRange`, 100 rows | 53 ms, 172 KB | 1.8 ms (0.03x), 306 KB | 3.6 ms (0.07x), 880 KB |
| `InsertRange`, 1000 rows | 518 ms, 1.7 MB | 8.1 ms (0.02x), 2.9 MB | 28 ms (0.05x), 8.3 MB |
| `InsertRange`, 10,000 rows | 4,837 ms, 17 MB | 71 ms (0.01x), 29 MB | 262 ms (0.05x), 82 MB |

Forget is 29x to 71x faster than Dapper with one statement per row. Compared with EF Core, it is 3.7x to 7.7x faster in
`UpdateRange` and 1.9x to 3.7x in `InsertRange`, and it allocates about a third of the memory.

Dapper is slow here because each row is a round trip. Forget and EF Core send the same number of commands, 2 for 1000 rows
and 20 for 10,000, but a command of EF Core contains one statement for each row, while a command of Forget is a single
statement, which receives one array per column and reads the rows with `unnest`.

The time of `UpdateRange` with 10,000 rows is the least steady one: the single calls of Forget took from 70 to 100 ms.

### InsertRange with generated keys: about as fast as EF Core

| | Dapper | Forget | EF Core |
|---|---|---|---|
| 100 rows | 56 ms, 165 KB | 5.9 ms (0.11x), 597 KB | 6.3 ms (0.11x), 915 KB |
| 1000 rows | 548 ms, 1.6 MB | 50 ms (0.09x), 5.1 MB | 52 ms (0.09x), 8.8 MB |
| 10,000 rows | 5,471 ms, 16 MB | 480 ms (0.09x), 45 MB | 537 ms (0.10x), 88 MB |

With `populateIds: true`, Forget sends one `INSERT ... RETURNING` for each row, 500 in each command, because PostgreSQL
does not document in which order a multi-row `INSERT` returns its keys. EF Core works in a similar way, so the times are
close, but Forget allocates 35% to 49% less. `populateIds` is `false` by default because an insert that does not need
the keys is much faster.

### GetByIdRange: close to Dapper, and what the default batch size costs

| | Dapper | Forget | Forget, typed ids | EF Core |
|---|---|---|---|---|
| 100 ids | 732 µs, 27 KB | 756 µs (1.03x), 41 KB | 745 µs (1.02x), 35 KB | 851 µs (1.16x), 76 KB |
| 1000 ids | 2.01 ms, 257 KB | 2.12 ms (1.06x), 357 KB | 2.10 ms (1.05x), 298 KB | 2.18 ms (1.09x), 383 KB |
| 10,000 ids | 16.2 ms, 2.6 MB | 17.3 ms (1.07x), 3.6 MB | 15.8 ms (0.98x), 3.1 MB | 17.2 ms (1.06x), 3.5 MB |

Here all the ids are in one query. By default Forget sends a query for every 500 ids, to stay under the limits of other
engines, such as the 2100 parameters per command of SQL Server. More ids then mean more round trips, 2 for 1000 ids and 20
for 10,000, and in a separate run the same call took about 1.3x and 2x the time of Dapper. On PostgreSQL, pass
`batchSize: 0` to send all the ids in one query.

### GetByIdRange and DeleteRange with typed ids: less work on the client

`GetByIdRange<TEntity, TKey>` and `DeleteRange<TEntity, TKey>` take the ids as a sequence of `TKey`. Forget checks `TKey`
once against the type of the key and copies the ids into the array it gives to the driver. The non-generic overloads
receive each id as an `object`, so they check the type of each one before they build that array.
`RangeGenerationBenchmarks` measures only the building of the commands, without a database:

| | 100 ids | 1000 ids | 10,000 ids |
|---|---|---|---|
| `GetByIdRange` | 2,732 ns, 6.1 KB | 24,019 ns, 38 KB | 242,009 ns, 354 KB |
| `GetByIdRange`, typed ids | 228 ns, 2.9 KB | 349 ns, 6.4 KB | 1,466 ns, 42 KB |
| `DeleteRange` | 3,381 ns, 5.3 KB | 24,033 ns, 37 KB | 242,720 ns, 353 KB |
| `DeleteRange`, typed ids | 209 ns, 2.1 KB | 342 ns, 5.6 KB | 1,473 ns, 41 KB |

The typed overloads are 12x to 165x faster and allocate 53% to 88% less. With a database this is a small part of the whole
call, as the previous section shows. `DeleteRange` was not measured with a database.

### GetById and Delete with typed ids: no gain, and that is expected

`GetById<TEntity, TKey>` and `Delete<TEntity, TKey>` take one id, so there is no work to save on each id: building the
command takes 132 ns with `GetById<TEntity, TKey>` and 126 ns with `GetById`, with the same 1.46 KB, for a call of about
550 µs. The typed overloads exist for consistency with `GetByIdRange` and `DeleteRange`, and for a caller who already has
the id as a `TKey`.
