# SQL Generation Conventions

The SQL writers (`SqlWriter` and its MySQL, SQLite and Access subclasses)
produce schema and data scripts for several database engines. These
conventions decide what they generate when there is a choice.

## Principles

1. **Prefer ANSI SQL.** The base `SqlWriter` emits standard SQL. A dialect
   writer overrides only what its engine requires or handles differently, and
   documents why.
2. **Prefer table-level keys and constraints.** Primary keys, foreign keys and
   other multi-column or named constraints are written as table constraints
   after the column definitions, not as column attributes:

   ```sql
   CREATE TABLE "Orders"
   (
   	"id" INTEGER NOT NULL,
   	"productId" INTEGER,
   	PRIMARY KEY ("id"),
   	CONSTRAINT "FK_Orders_Products" FOREIGN KEY ("productId")
   		REFERENCES "Products" ("id")
   );
   ```

   One form handles single and composite keys, constraints can be named,
   and the output reads the same across engines.
3. **Quote identifiers in the engine's own style.** ANSI double quotes are the
   default. MySQL uses backticks and Access uses square brackets. Escape the
   quote character when it appears inside a name.
4. **Fall back to SQLite.** When ANSI SQL has no form for something, or no
   engine the library supports can run the ANSI form, the base `SqlWriter`
   uses the SQLite form. Generated keys are the main case: the base writer
   emits SQLite's `INTEGER PRIMARY KEY AUTOINCREMENT`.

## Required exceptions

These column-level forms are kept because the engine requires them:

| Engine | Column-level form | Reason |
|---|---|---|
| SQLite | `"id" INTEGER PRIMARY KEY AUTOINCREMENT` | `AUTOINCREMENT` is only valid on an inline `INTEGER PRIMARY KEY`. Used only for a sole AutoNumber or Identity key; other keys stay table-level. |
| MySQL | `AUTO_INCREMENT` | A column attribute. The primary key stays table-level, plus an index when the column does not lead the key. |
| Access | `IDENTITY` / `COUNTER` | Generation is a column attribute. The primary key stays table-level as `CONSTRAINT PrimaryKey PRIMARY KEY (...)`. |
| All | `NOT NULL`, `DEFAULT` | Column properties, not constraints. |

## Known deviations

Current output that does not yet follow these conventions:

- **Generic `SqlWriter`:** emits `INTEGER IDENTITY PRIMARY KEY AUTOINCREMENT`
  for an AutoNumber key, which mixes the SQL Server and SQLite forms, and adds
  `AUTOINCREMENT` to ordinary integer primary keys. Under the SQLite fallback,
  only a sole AutoNumber or Identity key should be
  `INTEGER PRIMARY KEY AUTOINCREMENT`. Other keys should be table-level, as in
  `SqlWriterSqlite`.
- **All writers:** single-column `UNIQUE` is emitted as a column attribute.
  The table-level form is `UNIQUE ("column")` or
  `CONSTRAINT "name" UNIQUE ("column")`.
- **Access writer:** adds `IDENTITY` to every primary-key column, not only
  AutoNumber columns.

Changing generated output is a behavior change for anyone comparing or
replaying scripts. Plan these fixes for a minor or major release, with tests
that pin the new output.
