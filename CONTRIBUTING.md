# Contributing to Forget

Thanks for taking the time. Forget is a small library with one maintainer, so a short issue that reproduces a problem
is worth more than a large pull request that arrives without a conversation first.

## Before you start

- **A bug or a question:** open an issue with the provider, the database version, and the smallest entity and call that
  show the problem. Say what you expected and what happened (the exception, or the SQL and the result).
- **New behavior:** open an issue first, so the shape can be agreed before you write it. Forget stays thin on purpose:
  it does not map or convert types (that is Dapper's job), and it does not do joins, change tracking or migrations
  (see [What this isn't](README.md#what-this-isnt)).
- **A security problem:** do not open a public issue. See [SECURITY.md](SECURITY.md).

## Building and testing

You need the .NET 10 SDK, the .NET 8 runtime (the tests run on both .NET 8 and .NET 10) and Docker. The integration
tests start real databases with Testcontainers (MySQL 8.4, Oracle XE 21, PostgreSQL 16 and SQL Server 2022), so the
first run pulls the images, and Oracle is the slow one. The SQLite ones use a temporary file and don't need Docker.

```bash
dotnet build
dotnet test --project tests/Forget.Tests
```

The test runner is Microsoft Testing Platform (see `global.json`). To run one provider, or one class:

```bash
dotnet test --project tests/Forget.Tests -- --filter-namespace "Forget.Tests.SqlServer"
dotnet test --project tests/Forget.Tests -- --filter-class "*IdTypeRangeIntegrationTests"
```

## How the code is laid out

- `src/Forget.Core`: the part that does not depend on a database: translating expressions and filters, the entity and
  column caches, and the base strategies.
- `src/Forget.MySql`, `src/Forget.Oracle`, `src/Forget.PostgreSql`, `src/Forget.Sqlite`, `src/Forget.SqlServer`: each
  provider's dialect, its SQL builders, and the connection extension methods (`DbConnectionExtensions*.cs`: synchronous,
  asynchronous, and the `Commands` overloads that return the SQL without running it).
- `samples/Forget.Sample`: a console application that shows the main methods on a SQLite database in memory.
- `tests/Forget.Tests`: `Core` (no database) and one folder per provider. Each provider has its own copy of the test
  entities, because they diverge where an engine's types require it.

## Conventions

- The same operations, with the same names, exist on all five providers, each with a synchronous and an asynchronous
  overload. A change to one provider's extension methods usually applies to all five.
- In the strategies (dialect, SQL builder, command, execution), a public method never calls another public method of
  the same class: shared logic goes in a protected `Build*` (or `*ImplAsync`) method, and those may call each other.
  Every inheritable method is `virtual`, except `GetConnectionId`. Public members go in the main file, protected and
  private methods in the class's `.Internal.cs` partial file.
- The public API has XML documentation. Keep it short, and say what Forget decides, not what Dapper or the driver does.
- In `src`, the only comments are the XML documentation of the public API: no `//` comments, and no XML documentation
  on internal types. Tests may say in a comment what they check and why. Nullable reference types are on, and the
  build has no warnings (`dotnet build --no-incremental` shows the analyzer ones too).
- Anything a provider does differently is verified against a real engine, not by reading its documentation.

## Making a change

1. Write the test first and see it fail, on the providers the change concerns. A provider's test classes share one
   container, so a test uses its own table or its own range of ids.
2. Make the change.
3. Add an entry under `[Unreleased]` in [CHANGELOG.md](CHANGELOG.md), and update the README when users can see the
   difference.
4. Run the whole suite.

The project follows [Semantic Versioning](https://semver.org/): accepting more input is a minor version, and changing
what an existing call returns or throws for input that worked is a major one. Contributors do not change `<Version>`:
the maintainer tags a release, and the release workflow runs the full suite before it publishes anything, then creates the
GitHub release from the section of [CHANGELOG.md](CHANGELOG.md) for that version, which therefore has to be there when the tag
is created.

## License

By contributing you agree that your contribution is licensed under the Apache License 2.0 (see [LICENSE](LICENSE)).
