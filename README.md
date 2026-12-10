# DigitalZenWorks.Database.ToolKit

[![NuGet version][version-badge]][nuget]
[![NuGet downloads][downloads-badge]][nuget]
[![Build and tests][build-badge]][workflow]
[![License: MIT][license-badge]][license]
[![GitHub issues][issues-badge]][issues]

A .NET library with a set of database utility classes.

## Generated SQL

The SQL writers prefer ANSI SQL and table-level keys and constraints, and use
engine-specific forms only where an engine requires them. See
[SQL generation conventions](https://github.com/jamesjohnmcguire/DigitalZenWorks.Database.ToolKit/blob/main/Documentation/SqlGenerationConventions.md)
for the rules, required exceptions, and known deviations.

## SQL text literals

Use `GetTextLiteral` for raw text when generating SQL scripts:

```csharp
SqlWriter writer = new SqlWriterMySql();
string literal = writer.GetTextLiteral("O'Brien");
```

The base writer doubles apostrophes using standard SQL quoting.
`SqlWriterMySql` puts a backslash before quotes, backslashes, backticks,
and Unicode characters that some character set conversions turn into a
quote or backslash. Its text literals require MySQL backslash escaping to
be enabled (`NO_BACKSLASH_ESCAPES` must be absent from the target session's
SQL mode).
Other inherited operations retain the base writer's behavior.

Both writers return unquoted `NULL` for a null reference, `''` for empty
text, and `'NULL'` for the text `NULL`. They preserve whitespace, line
breaks, and Unicode without normalization. Pass raw text exactly once;
previously escaped text is treated as data. Apply trimming or vocabulary
normalization separately before formatting.

`EscapeString` and both `GetEscapedValue` overloads are obsolete and planned
for removal in v2. For script generation, pass the original field value to
`writer.GetTextLiteral(value)` and use its result directly. Remove any
surrounding quotes or escaping that your code previously added. If you used
the array overload, pass the selected field rather than the array. Apply any
trimming or missing-value policy before formatting.

For dates, parse the field using the source data's format and culture, then
pass a nullable `DateTime` to `writer.GetDateLiteral(date)`. It writes a quoted
`yyyy-MM-dd` date without the time of day, or SQL `NULL` for a missing date.
For an integer field, parse to a nullable integer first. Format its value with
`CultureInfo.InvariantCulture` and use SQL `NULL` when the value is missing.

Both `GetSqlValue` overloads, `GetSqlNullValue`, and `IsNullOrSqlNull` are obsolete and planned for removal in v2. Decide what counts as missing and apply any defaults before formatting. Pass nullable text to `GetTextLiteral` and nullable dates to `GetDateLiteral`. For numbers, parse the field to the intended numeric type and format the value using `CultureInfo.InvariantCulture`. Emit unquoted `NULL` only for a missing numeric value. If an input format uses the word `NULL` to mean missing, recognize that token when reading the input so ordinary text can still contain the word.

Use parameter binding when executing SQL against a database.

## Database file identification

Use the public inspection method to identify an existing database file:

```csharp
DatabaseType type = DatabaseFileInspector.GetDatabaseFileType("data.accdb");
```

Recognized file headers take precedence over file extensions. If the header
is unrecognized, detection falls back to known SQLite, Access, and SQL Server
extensions. Missing or unidentified files return `DatabaseType.Unknown`.
Access files return `DatabaseType.OleDb`. Inspection reads the file header;
it does not open a database connection or validate the complete database.

`GetDatabaseFileType` is the inspector's only public operation. Header reading,
header interpretation, and extension detection are internal helpers. The four
existing file-inspection methods on `DataDefinition` remain public, obsolete
forwarders with their historical behavior. For general file type detection,
migrate to `DatabaseFileInspector.GetDatabaseFileType` with a file path;
this operation does not replace specialized byte-array or extension-only use.

## Foreign key terminology

Use `ReferencedTable` / `ReferencedColumn` for the parent target and
`ReferencingTable` / `ReferencingColumn` for the child that holds the key.
Use `ForeignKey` for new code. The `Relationship` class is obsolete; its
existing members remain available for compatibility.

For new application definitions, use the validated, parent-first factory:

```csharp
ForeignKey key = ForeignKey.Create(
    name: "FK_Orders_Products",
    referencedTable: "Products",
    referencedColumn: "id",
    referencingTable: "Orders",
    referencingColumn: "productId",
    onDeleteAction: ConstraintAction.SetNull,
    onUpdateAction: ConstraintAction.Cascade);
```

Both existing constructors retain their parameter names, order, and behavior.
The shorter constructor now produces an obsolete warning and is scheduled
for removal in v2. The complete constructor remains supported. Legacy
properties remain writable aliases with their historical meanings; they
have not been silently reversed. Validation is confined to the new factory.

## Reading foreign keys

On an existing `DataStoreStructure` or `OleDbSchema` instance, query the
referencing table that owns the constraints:

```csharp
Collection<ForeignKey> keys = schema.GetForeignKeysOwnedByTable("Orders");
```

For `Orders.productId -> Products.id`, this returns the key owned by
`Orders`. Querying `Products` does not return that incoming key. Self
references are included for their owning table. Each call returns a new
collection, empty when the table owns no keys; null or blank names throw
argument exceptions. SQLite and Access use the same ownership direction.

`GetSchema()` populates each `Table.ForeignKeys` directly. The legacy
`GetRelationships` method and Relationship conversion/attachment helpers
are obsolete and retained for compatibility. Their provider-specific query
behavior is unchanged: Access's legacy query returns incoming keys.

See [migration and v2 preparation](https://github.com/jamesjohnmcguire/DigitalZenWorks.Database.ToolKit/blob/main/Documentation/RelationshipTerminology.md)
for legacy API mappings, subclass migration, alias meanings, and the
composite-key design notes.

## SQL text and parameter values

SQL text passed to `DataStorage`, `IDataStorage`, or `DatabaseConnection`
must come from trusted application code. These APIs execute the supplied
SQL; they do not validate or sanitize its contents. Pass external data as
parameters instead of concatenating or interpolating it into SQL. Supplying
parameters does not protect values already embedded in the command text.

For SQLite, SQL Server, or MySQL, use a parameterized `DataStorage` overload
with names matching the provider's placeholders:

```csharp
Dictionary<string, object> values = new()
{
    { "@name", suppliedName },
};
DataRow row = database.GetDataRow(
    "SELECT id FROM Customers WHERE name = @name", values);
```

Values retain their CLR types for provider inference; null becomes SQL NULL
through `DBNull.Value`. Parameterized overloads are available on
`ExecuteNonQuery`, `GetDataRow`, `GetDataTable`, `GetDataSet`, `Insert`, and
`Update`. Methods such as `ExecuteReader(string)` and `GetDataField(string)`
have no parameter overload; use a suitable parameterized operation when
external values are involved. Dapper-backed methods taking a parameter
object bind values separately; `DatabaseConnection.Query<T>(string)` does
not expose such a parameter argument.

Access/OLE DB uses `?` placeholders and binds values by position. Supply a
dictionary with a guaranteed iteration order matching the placeholders;
parameter names do not determine binding order. Do not sort parameters by
name or rely on the iteration order of an arbitrary `IDictionary`.

Table/column identifiers and WHERE/ORDER BY/LIMIT fragments are SQL syntax,
not parameter values. Keep fragments under application control; map any
external identifier choice to an allowlist and quote it for the provider.
`DataObjectsBase.GetBy` accepts raw fragments. Its legacy `GetByName` and
`GetIdByName` helpers embed names directly into SQL and do not bind them;
use a parameterized query for external names or names containing quotes.

CA2100 remains enabled at the raw command assignment pending further
review. The binding tests verify literal-value handling; they cannot
establish the safety of SQL constructed by every library consumer.

## Release API compatibility

Release builds validate the package against published version `1.4.0` on
all shipped target frameworks, including public parameter names. From this
library repository root, run:

```powershell
dotnet build DatabaseLibraryNet/DigitalZenWorks.Database.ToolKit.csproj -c Release
```

Published `1.4.0` is the baseline for subsequent releases. The checks allow
additive APIs and do not replace behavioral tests. Validation-only package
downloads provide metadata for transitive references; they do not add
published package dependencies.

`Table.PrimaryKey` and `DataObjectOleDb(DatabaseType, string)` remain available
with obsolete warnings and are scheduled for removal in v2. The property
retains independent storage; use `Column.Primary` to define actual keys.
The old constructor preserves its base initialization and database-type
restrictions; new OLE DB callers should use `DataObjectOleDb(string)`.
The exact two-argument `ExportSchema` overload remains supported and forwards
to the default Access export. Consumers treating obsolete warnings as errors
will need to migrate or suppress the intentional warnings.

## Change Log

### 1.5.0 (in development)

- MySQL support now uses the MySqlConnector provider instead of MySql.Data.
  Applications that use MySQL through this library get MySqlConnector as a
  dependency. Review MySqlConnector's connection string options and its
  stricter checks, for example a command must be attached to the active
  transaction. `SqlWriterMySql` text literals are unchanged.
- Add `DatabaseConnection.Query<T>` and `QuerySingleOrDefault<T>` overloads
  that take a parameter object and a transaction, so every
  `DatabaseConnection` operation can run inside a transaction.

### 1.4.1

- Prevent partial commits: a failed write, reader, or scalar query inside a
  transaction now marks it failed, so `CommitTransaction` refuses to commit
  earlier writes.
- Clear the transaction when a rollback fails, so a new transaction can
  begin instead of every later call throwing until `Dispose`.
- `BeginTransaction` throws `InvalidOperationException` while a transaction
  is active; on SQLite, nesting previously lost all rows silently.
  `CloseTransaction` now discards the transaction as well as closing its
  connection.
- `GetConstraints` no longer drops foreign keys after an earlier schema
  read.
- Read Access Memo (Long Text) columns as `Memo` instead of zero-length
  `String`.
- Access SQL writer: emit one `PRIMARY KEY` constraint for composite keys,
  leave no trailing comma in tables without keys, and declare `IDENTITY`
  only on AutoNumber columns.
- CSV export: close the quote on every field, double embedded quotes, and
  separate fields with a plain comma (RFC 4180) instead of `", "`.
- Emit primary keys as table-level constraints, including composite keys.
  Columns in a table-level primary key are now formatted by the new
  `protected virtual GetColumnSql(Column, bool, bool)` overload. A
  `SqlWriter` subclass that overrides only `GetColumnSql(Column, bool)`
  no longer customizes those columns; override the three-argument overload
  to customize every column.

### 1.4.0

- Add `DatabaseFileInspector.GetDatabaseFileType` as the public file-type
  inspection entry point; retain obsolete `DataDefinition` forwarders.
- Add explicit referenced/referencing roles and the validated
  `ForeignKey.Create` factory, preserving legacy property meanings.
- Deprecate `Relationship`, its query/conversion/attachment APIs, and the
  shorter `ForeignKey` constructor. Retain legacy signatures and behavior;
  projects treating obsolete warnings as errors must migrate or suppress
  intentional compatibility warnings.
- Add `GetForeignKeysOwnedByTable` with consistent SQLite/Access ownership
  semantics and fresh `Collection<ForeignKey>` results.
- Populate `Table.ForeignKeys` directly during schema loading. Legacy
  `GetRelationship` and `GetTableWithRelationships` overrides no longer
  customize that workflow; use the ForeignKey reader hooks instead.
- Restore the two-argument `ExportSchema` overload and retain obsolete
  `Table.PrimaryKey` and `DataObjectOleDb(DatabaseType, string)` APIs for
  compatibility with existing consumers.
- Fix parameter binding for SQLite, SQL Server, and MySQL, preserving names
  and CLR values and mapping null to `DBNull.Value`. Document the raw-SQL
  trust boundary and Access positional parameter requirements.
- Use framework-default messages for redundant null-argument errors while
  preserving exception types and parameter names.

### 1.3.62

Includes updated packages that resolve vulnerabilities in transient packages
Added limited dapper support
Increased SqLite support
Enhanced nullable support
Better cross-platform support
Consolidated and moved OleDb functionality
Improvements based on code analysis warnings
Other various bug fixes
Removed 'All Rights Reserved.'

[version-badge]:
  https://img.shields.io/nuget/v/DigitalZenWorks.Database.ToolKit.svg
[downloads-badge]:
  https://img.shields.io/nuget/dt/DigitalZenWorks.Database.ToolKit.svg
[license-badge]:
  https://img.shields.io/badge/license-MIT-blue.svg
[build-badge]:
  https://img.shields.io/github/actions/workflow/status/jamesjohnmcguire/DigitalZenWorks.Database.ToolKit/dotnet.yml?branch=main
[workflow]:
  https://github.com/jamesjohnmcguire/DigitalZenWorks.Database.ToolKit/actions/workflows/dotnet.yml
[issues-badge]:
  https://img.shields.io/github/issues/jamesjohnmcguire/DigitalZenWorks.Database.ToolKit
[nuget]:
  https://www.nuget.org/packages/DigitalZenWorks.Database.ToolKit
[license]:
  https://github.com/jamesjohnmcguire/DigitalZenWorks.Database.ToolKit/blob/main/LICENSE
[issues]:
  https://github.com/jamesjohnmcguire/DigitalZenWorks.Database.ToolKit/issues
