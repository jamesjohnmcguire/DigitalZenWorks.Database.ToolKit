## 1.4.1 release

One focused commit per item, each with its regression test.

1. DatabaseUtilities: separate CSV fields with a plain comma instead of `", "`, so strict (RFC 4180) parsers do not read the space and quotes as part of the next field.
2. SqlWriter: document `GetColumnSql(Column, bool, bool)` as the override point and add a 1.4.1 changelog notice for subclasses overriding only `GetColumnSql(Column, bool)`.
3. Bump `Version` and `FileVersion` to 1.4.1.

Done:

- Abort the transaction when `ExecuteNonQuery`, `ExecuteReader` or `ExecuteScalar` fails, so earlier writes cannot be committed.
- Clear the transaction when `Rollback()` throws, so a new transaction can begin.
- Reject a nested `BeginTransaction` with `InvalidOperationException` instead of overwriting the outer transaction (SQLite silently lost all rows).
- `CloseTransaction` disposes and clears the transaction, so begin/close/begin still works.
- `GetConstraints` reads foreign keys through the shared schema helper, so they are not lost after an earlier schema read.
- `FormatColumnFromDataRow` passes flags and length to `GetColumnType` in signature order.
- `OleDbSchema` detects Memo columns by the `DBCOLUMNFLAGS_ISLONG` flag.
- `SqlWriterOleDb` emits one primary-key constraint listing every key column.
- `SqlWriterOleDb` leaves no trailing comma when a table has no primary key or foreign keys.
- CSV export closes the quote on every field and doubles embedded quotes.
- `SqlWriterOleDb` declares `IDENTITY` only on AutoNumber columns, not on every primary-key column.

## Bug findings (December 2026 review)

### Medium

- SqlWriter / SqlWriterMySql: about 17 `ColumnType` values map to an empty type (MediumText, TinyText, MediumInt, LongBlob, MediumBlob, Enum, Set, Year, Xml, UniqueIdentifier, DateTime2, DateTimeOffset, SmallDateTime, NText, Image, Hyperlink, LookupWizard), so MySQL DDL has bare column names.
- SqlWriter: the generic writer emits `INTEGER IDENTITY PRIMARY KEY AUTOINCREMENT` for an AutoNumber key, and adds `AUTOINCREMENT` to ordinary integer primary keys.
- SqlWriterSqlite: an AutoNumber column inside a composite key silently loses generation, and a non-primary `Identity` column is ignored. MySQL handles both.
- SqlWriter: table-level primary-key columns now use the 3-argument `GetColumnSql`. A subclass overriding only the 2-argument `protected virtual` overload loses its customisation for those columns. Decide before release.
- DataDefinition: `GetColumnType(string)` never returns `NVarChar` or `NChar`, because `VARCHAR` and `CHAR` match first.
- DataDefinition: `ExecuteNonQueries` and `ImportSchema` return `true` even when every statement fails.
- TableSet: `OrderTables` matches foreign-key targets case-sensitively, so a reference to `products` does not order `Products` first.
- DataDefinition: `GetSchema` and `ExportSchema` throw `NullReferenceException` on an Access file instead of returning `false`.
- OleDbHelper: `ExportToCsv` always fails, because `DataStorage.GetConnectionString` has no OleDb case and returns null.
- DataStorage: MySQL `Insert` / `GetLastInsertId` always returns -1 (no `LAST_INSERT_ID()` case).
- DataStorage: SQL Server `SELECT @@IDENTITY` returns DBNull for tables without an identity column; the conversion throws and `Insert` rolls back a successful write. A SQLite rowid above `int.MaxValue` overflows.
- DataStorage: with an Unknown database type, `GetDataSet` swallows a `NullReferenceException` and returns an empty DataSet that looks like no rows.

### Low

- SqlWriter / SqlWriterOleDb: identifiers containing `"` or `]` are not escaped.
- SqlWriterMySql: `QuoteSchemaIdentifier` throws `NullReferenceException` when a foreign key from the legacy 6-argument constructor has a null referenced table.
- SqlWriterSqlite: an Access default such as `=(1)+(2)` becomes `DEFAULT (1)+(2)`, which SQLite rejects.
- OleDbSchema: `GetColumnType` does not map SmallInt, Single, Double, Byte, GUID or Decimal.
- OleDbHelper: `BuildConnectionString` does not escape the password or path; use `OleDbConnectionStringBuilder`.
- DataStorage: `Insert` with its own transaction, and a failed `ExecuteNonQuery` outside a transaction, leave the connection open (SQLite file stays locked until `Dispose`).
- DataStorage: the `DataAdapter` getter creates a new adapter on every call without disposing the previous one.
- OleDbSchema: `GetSchema` has no try/finally around `Close`, and `Dispose` closes but never disposes the connection.
- DatabaseUtilities: CSV export uses the current culture, concatenates unquoted table names into `SELECT * FROM`, builds paths without `Path.Combine`, and returns `true` when tables fail.
- DatabaseFileInspector: a locked file throws `IOException` instead of falling back to the extension. A test asserts this; confirm it is intended.
- DataStoreStructure: `(bool)row["PRIMARY_KEY"]` is cast before the null check; `Table.Dump` reports only the last column of a composite primary key.
- DataStoreStructure: `GetConstraintsByProvider` and its string-concatenated provider queries are unused; remove them.
- SqlWriter: `GetOrdinalSortedColumns` throws an `ArgumentException` without context when two columns share a `Position`.
- CI runs only for `main` and PRs into `main`, so changes on `development` do not run the ACE integration tests.

## Next in 1.x

1. Reuse `DataStorage.GetConnectionString` in the SQLite file constructor of `DataObjectsBase`. Preserve the existing path resolution, connection string, and accepted providers.
2. Share creation of closed provider connections between `DataStorage` and `DatabaseConnection`. Preserve each caller's opening behavior, unsupported-provider behavior, and the virtual `GetConnectionObject` hook used by OLE DB. Review each of these first two changes as its own commit.
3. Add characterization tests for starting a transaction on a fresh instance, rolling back a write, disposing a wrapper around caller-supplied storage, and consuming a returned reader. Record defects demonstrated by the tests as separate fixes.

## High-priority 1.x follow-up

- Bind the name parameter in `GetByName`. Cover an apostrophe and preserve virtual dispatch from `GetIdByName`.
- Add missing parameterized reader, scalar, and query overloads on concrete classes, one operation at a time. Check existing call resolution and result behavior.
- Run portable tests independently of Windows/ACE integration tests. Verify the portable suite on Linux and the Access suite on Windows before the 2.0 package split.
- For 1.5, align the base `SqlWriter` with the [SQL generation conventions](../Documentation/SqlGenerationConventions.md), one commit per step:
  1. Switch `DataDefinition.ExportSchema` to `SqlWriterSqlite` for SQLite sources and reconcile differences against `Products.Sqlite.Test.sql`. In the same step, add `Products.Ansi.Test.sql` capturing the current base-writer output as a characterization baseline, with a `*.Ansi.Test.sql text eol=lf` entry in `.gitattributes`.
  2. Emit `GENERATED BY DEFAULT AS IDENTITY` for generated keys in the base writer, keeping keys table-level and ordinary keys ungenerated. Update `Products.Ansi.Test.sql` so the diff shows the change.
  3. Address the remaining known deviations, such as column-level `UNIQUE`, as separate commits.
- For 1.5, add `Products.MySql.Test.sql` comparing full `SqlWriterMySql` output, since MySQL is the main consumer path.
- For 1.5, add a read-only `IsTransactionActive` property to `DataStorage`, so callers can join an active transaction the way `Insert` does instead of starting a nested one, which now throws.

## Review findings

- Investigate Release packaging consuming Debug-only restore assets under SDK 11. Reproduce the cause of missing dependency groups and API comparison errors before changing build/workflow configuration. Workaround: restore with `-p:Configuration=Release --force`, then pack with `--no-restore`. Keep package validation enabled.
- Review raw-SQL APIs and internal callers across `DataStorage`, `DataObjectsBase`, and `DatabaseConnection`. Inventory value interpolation, caller-supplied WHERE/ORDER BY/LIMIT fragments, and dynamic identifiers.  Distinguish typed numeric values from arbitrary strings when assessing actual exposure; avoid generic SQL sanitizers or keyword filters.
- Design provider-aware identifier quoting and allowlisted selections for higher-level helpers. Parameters bind data values, not identifiers or SQL fragments. Consider explicit trusted-SQL naming/contracts in a future API revision while retaining compatible raw-SQL entry points.
- Review an ordered parameter API for Access/OLE DB: `?` placeholders bind by position, while arbitrary `IDictionary` implementations do not promise a portable iteration order. Plan migration rather than silently sorting.
- Revisit CA2100 after the internal-call review and trust contract are verified. Consider a local suppression only at the reviewed raw-command assignment, keeping security analysis enabled elsewhere. Review SQL logging for sensitive literals as part of the broader audit.
- Review `GetColumnType` responsibilities before consolidating further. `DataDefinition` parses declaration text using substring matching and returns `Other` for unknown types. `DataStoreStructure` interprets normalized provider metadata, groups some types, and returns `Unknown`. Compare null/unknown handling, integer/text mappings, precision, flags, and length; retain deliberate provider differences. Consider a focused SQL-definition parser rather than adding type parsing to `TableSet`.
- Review SQL statement parsing separately from file loading. `GetQueriesFromSqlFile` owns file I/O and its error policy; `GetSqlQueryStatements` splits SQL text. Check quoted semicolons and comments before replacing the current simple splitter.
- Review generic table-collection conversion separately from provider filtering. `GetTables` currently also removes `sqlite_sequence`; provider-specific system-table rules should stay with schema readers.
- Clarify the distinct responsibilities behind similarly named methods: `GetSchema` coordinates file-based loading in `DataDefinition` and reads provider metadata in `DataStoreStructure`; `GetTableName` parses SQL text in one class and reads a metadata row in the other. These are not duplicate implementations merely because their names match.
- Review dependency policy separately from extraction: cycles are tolerated, absent dependency names appear in name-ordering results but are omitted from ordered table objects, and duplicate table names fail. Any stricter validation or new sorting policy is a behavior change.

## Backlog

- Improve the README description and list the operations supported by each database engine.
- ForiegnKey	Change ParentTable to ParentTableName, etc
- ForiegnKey	Order Properties
- Revisit PackageClients submodule and consumer integration separately; inclusion is deferred.
- Add a Bash build script.
- For 2.0, consider savepoint methods (`Save` / `RollbackTo`) for partial rollback inside a transaction. `DbTransaction.Save` exists only on .NET 5 and later, so netstandard2.0 and net472 would need provider-specific SQL. Define the behavior on providers without savepoints, such as Access.
- For 2.0, use the 1.x lifetime tests to decide connection and transaction ownership, including disposal of caller-supplied storage. Assess changes to `IDataStorage` against existing implementers. Review remaining schema responsibilities in `DataDefinition` and `DataStoreStructure` separately.
- Follow the [Version 2 Migration Plan](../Documentation/Version2MigrationPlan.md) for release scope, acceptance criteria, migration sequencing, and 1.x maintenance branches. Keep historical role mappings and detailed composite-key notes in [RelationshipTerminology.md](../Documentation/RelationshipTerminology.md).
- Define ForeignKey mutation and validation policy, including unnamed constraints and null collection entries. Add tests for invalid identifiers, mutation, constructor migration, and errors before SQL generation.
- Extend writer/schema-reader coverage for self references, quoted identifiers, composite keys, and Access-to-SQLite relationships. Review composite primary-key handling alongside composite foreign keys.
- Review provider constraint testing, including the MsAccess constraint fixture and `GetConstraintsByProvider` behavior.
- Review exported-SQL assertions for meaningful schema equivalence rather than whitespace or constraint-order differences. Check Access export line endings and the Orders fixture in the generated Access SQL.
- Review `ColumnType.NText` mapping and whether `SqlWriter` needs a `DatabaseType` setting.
- For 2.0, move Windows-dependent Access operations and `Template.accdb` to the `.OleDb` project, then migrate MsAccessJetAceTool to the package and verify it on Windows with ACE.
- Review SQLite strict-table support and the naming of `OleDbSchema` separately.
- Review `ImportSchemaMdb` and whether to deprecate `DataDefinition.GetOrderedDependencies` in a future API revision.
- Define multi-row `GetBy` behavior and foreign-key handling when an input value is zero versus SQL NULL.
- Review database error propagation and a create-if-missing database API.
- Review whether ForeignKey property ordering needs an explicit contract.
- Enable nullable analysis consistently across projects and add streaming or batching support for large query results.
- Correct remaining XML-comment typos, including reader execution and dependency descriptions.
- MS Access to Sqlite	Should under go a 2 step process. 1. Normalize from Access 2. Switch to Sqlite
- Make ForeignKey Members read only
