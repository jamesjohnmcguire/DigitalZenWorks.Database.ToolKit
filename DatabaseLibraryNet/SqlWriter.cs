//////////////////////////////////////////////////////////////////////////////
// <copyright file="SqlWriter.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

#nullable enable

namespace DigitalZenWorks.Database.ToolKit;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// SQL writer helper class.
/// </summary>
public class SqlWriter
{
	private const string DateFormat = "yyyy-MM-dd";
	private const string IntegerColumnType = " INTEGER";

	private readonly string[] rowColumnValues;

	/// <summary>
	/// Initializes a new instance of the <see cref="SqlWriter"/> class.
	/// </summary>
	public SqlWriter()
	{
		rowColumnValues = [];
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="SqlWriter"/> class
	/// using the specified array of row and column values.
	/// </summary>
	/// <param name="rowColumnValues">An array of strings containing the
	/// values to be written for each row and column. Cannot be null.
	/// </param>
	public SqlWriter(string[] rowColumnValues)
	{
		this.rowColumnValues = rowColumnValues;
	}

	/// <summary>
	/// Gets the default line ending string used in SQL statements.
	/// </summary>
	public virtual string DefaultLineEnding => "\n";

	/// <summary>
	/// Gets a value indicating whether to format a sole INTEGER key inline.
	/// </summary>
	internal virtual bool UseInlineIntegerPrimaryKey => true;

	/// <summary>
	/// Create Insert Statement.
	/// </summary>
	/// <param name="tableName">The table name.</param>
	/// <param name="keyPairs">The set of key pairs.</param>
	/// <returns>A SQL insert statement.</returns>
	public static string? CreateInsertStatement(
		string tableName, IList<KeyValuePair<string, string>> keyPairs)
	{
		string columns = string.Empty;
		string values = string.Empty;

		if (keyPairs != null)
		{
			int count = keyPairs.Count;

			for (int index = 0; index < count; index++)
			{
				KeyValuePair<string, string> keyPair = keyPairs[index];

				columns += keyPair.Key;
				values += keyPair.Value;

				if (index < count - 1)
				{
					columns += ", ";
					values += ", ";
				}
			}
		}

		string insertStatement =
			FormatInsertStatement(tableName, columns, values);

		return insertStatement;
	}

	/// <summary>
	/// Create Insert Statement.
	/// </summary>
	/// <param name="tableName">The table name.</param>
	/// <param name="primaryKeyPairs">The set of primary
	/// key pairs.</param>
	/// <param name="keyPairs">The set of key pairs.</param>
	/// <returns>A SQL insert statement.</returns>
	public static string? CreateUpdateStatement(
		string tableName,
		IList<KeyValuePair<string, string>> primaryKeyPairs,
		IList<KeyValuePair<string, string>> keyPairs)
	{
		string? statement = null;

		if (primaryKeyPairs != null && keyPairs != null)
		{
			string pairs = string.Empty;
			string where = string.Empty;

			int count = keyPairs.Count;

			for (int index = 0; index < count; index++)
			{
				KeyValuePair<string, string> keyPair = keyPairs[index];

				string pair = keyPair.Key + " = " + keyPair.Value;

				if (index < count - 1)
				{
					pair += ", ";
				}

				pairs += pair;
			}

			count = primaryKeyPairs.Count;

			for (int index = 0; index < count; index++)
			{
				KeyValuePair<string, string> keyPair =
					primaryKeyPairs[index];

				string pair = string.Empty;

				if (index > 0)
				{
					pair += " AND ";
				}

				pair += keyPair.Key + " = " + keyPair.Value;

				where += pair;
			}

			statement = FormatUpdateStatement(tableName, pairs, where);
		}

		return statement;
	}

	/// <summary>
	/// Get OA date.
	/// </summary>
	/// <param name="rawValue">The raw value to check.</param>
	/// <returns>A text representation of the date.</returns>
	public static string GetOADate(double rawValue)
	{
		DateTime dateTime = DateTime.FromOADate(rawValue);
		string? date = dateTime.ToString(
			DateFormat, CultureInfo.InvariantCulture);

		return date;
	}

	/// <summary>
	/// Trims text and surrounds it with apostrophes.
	/// </summary>
	/// <param name="dataItem">The value to escape.</param>
	/// <returns>The escaped value.</returns>
	[Obsolete("Pass raw text to SqlWriter.GetTextLiteral instead.")]
	public static string? EscapeString(string dataItem)
	{
		return LegacyEscapeString(dataItem);
	}

	/// <summary>
	/// Applies legacy apostrophe handling to an input value.
	/// </summary>
	/// <param name="dataItem">The value to escape.</param>
	/// <returns>The escaped value.</returns>
	[Obsolete("Pass raw text to SqlWriter.GetTextLiteral instead.")]
	public static string? GetEscapedValue(string dataItem)
	{
		return LegacyGetEscapedValue(dataItem);
	}

	/// <summary>
	/// Applies legacy apostrophe handling to an input value.
	/// </summary>
	/// <param name="columnValues">The column values.</param>
	/// <param name="column">the column index.</param>
	/// <returns>The escaped value.</returns>
	[Obsolete("Pass the raw field to SqlWriter.GetTextLiteral instead.")]
	public static string? GetEscapedValue(
		string[] columnValues, int column)
	{
		string? dataItem = null;

		if (columnValues != null)
		{
			dataItem = columnValues[column];
			dataItem = LegacyGetEscapedValue(dataItem);
		}

		return dataItem;
	}

	/// <summary>
	/// Get SQL file name.
	/// </summary>
	/// <param name="sqlFile">The raw file name.</param>
	/// <param name="defaultName">The default file name.</param>
	/// <returns>The SQL file name.</returns>
	public static string GetSqlFileName(string sqlFile, string defaultName)
	{
		string? outputFile;

		if (!string.IsNullOrWhiteSpace(sqlFile))
		{
			outputFile = sqlFile;
		}
		else
		{
			outputFile = Path.ChangeExtension(defaultName, ".sql");
		}

		outputFile = Path.GetFullPath(outputFile);

		return outputFile;
	}

	/// <summary>
	/// Converts null or whitespace to SQL NULL using legacy rules.
	/// </summary>
	/// <param name="dataItem">The data item to check.</param>
	/// <returns>The SQL value with NULL as replacement for a null or
	/// empty value.</returns>
	[Obsolete("Apply missing-value rules before formatting a SQL literal.")]
	public static string GetSqlNullValue(string? dataItem)
	{
		return LegacyGetSqlNullValue(dataItem);
	}

	/// <summary>
	/// Get SQL value.
	/// </summary>
	/// <param name="columnValues">The column values.</param>
	/// <param name="column">the column index.</param>
	/// <param name="escapeNonNull">A value indicating whether to escape
	/// non-null values.</param>
	/// <param name="defaultNull">A value indicating whether null is the
	/// default value.</param>
	/// <param name="defaultValue">The default value.</param>
	/// <returns>The SQL value.</returns>
	[Obsolete("Parse the field first, then format it by type for SQL.")]
	public static string? GetSqlValue(
		string[] columnValues,
		int column,
		bool escapeNonNull = true,
		bool defaultNull = true,
		string? defaultValue = null)
	{
		string? dataItem = LegacyGetSqlValue(
			columnValues, column, escapeNonNull, defaultNull, defaultValue);

		return dataItem;
	}

	/// <summary>
	/// Is null or SQL NULL check.
	/// </summary>
	/// <param name="checkText">The text to check.</param>
	/// <returns>A value indicating whether the text is null or
	/// a SQL NULL value.</returns>
	[Obsolete("Check for missing values when reading the input field.")]
	public static bool IsNullOrSqlNull(string checkText)
	{
		bool isNullOrWhiteSpaceOrSqlNull = false;

		if (checkText == null ||
			checkText.Equals("NULL", StringComparison.Ordinal))
		{
			isNullOrWhiteSpaceOrSqlNull = true;
		}

		return isNullOrWhiteSpaceOrSqlNull;
	}

	/// <summary>
	/// Write statements.
	/// </summary>
	/// <param name="sqlFile">The SQL file to write to.</param>
	/// <param name="buffers">The list of buffers to write out.</param>
	public static void WriteStatements(
		string sqlFile, IList<IList<string>> buffers)
	{
		if (buffers != null)
		{
			StringBuilder builder = new();

			foreach (IList<string> buffer in buffers)
			{
				foreach (string statement in buffer)
				{
					builder.AppendLine(statement);
				}

				builder.AppendLine();
			}

			string statements = builder.ToString();

			File.WriteAllText(sqlFile, statements);
		}
	}

	/// <summary>
	/// Formats raw text as a complete SQL text literal.
	/// </summary>
	/// <param name="value">The raw text, or null for SQL NULL.</param>
	/// <returns>A quoted text literal, or the unquoted SQL NULL keyword.
	/// </returns>
	/// <remarks>
	/// Uses standard SQL apostrophe doubling and treats backslashes literally.
	/// Preserves whitespace and Unicode without normalization. Input must be
	/// raw text, not a previously quoted or escaped SQL literal.
	/// </remarks>
	public virtual string GetTextLiteral(string? value)
	{
		string escapedValue = "NULL";

		if (value != null)
		{
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_0_OR_GREATER
			escapedValue = value.Replace("'", "''", StringComparison.Ordinal);
#else
			escapedValue = value.Replace("'", "''");
#endif

			escapedValue = "'" + escapedValue + "'";
		}

		return escapedValue;
	}

	/// <summary>
	/// Creates an insert statement from ordered column and SQL value pairs.
	/// </summary>
	/// <param name="tableName">
	/// The table identifier in the form required by the target SQL dialect.
	/// </param>
	/// <param name="columnPairs">The ordered column and value pairs.</param>
	/// <returns>The complete insert statement.</returns>
	/// <remarks>
	/// The table, column identifiers, and SQL values are used as supplied.
	/// </remarks>
	/// <exception cref="ArgumentNullException">
	/// The table name or collection is null.
	/// </exception>
	/// <exception cref="ArgumentException">
	/// The table name is blank, or the collection is empty or has a null entry.
	/// </exception>
	public virtual string CreateInsertStatement(
		string tableName, IReadOnlyList<ColumnPair> columnPairs)
	{
		ArgumentGuard.ThrowIfNull(tableName, nameof(tableName));
		ArgumentGuard.ThrowIfNull(columnPairs, nameof(columnPairs));

		if (string.IsNullOrWhiteSpace(tableName))
		{
			throw new ArgumentException(
				"A table name cannot be empty or whitespace.",
				nameof(tableName));
		}

		if (columnPairs.Count == 0)
		{
			throw new ArgumentException(
				"An insert requires at least one column.", nameof(columnPairs));
		}

		StringBuilder columns = new();
		StringBuilder values = new();

		for (int index = 0; index < columnPairs.Count; index++)
		{
			ColumnPair pair = columnPairs[index];
			if (pair == null)
			{
				throw new ArgumentException(
					"A column pair cannot be null.", nameof(columnPairs));
			}

			if (index > 0)
			{
				columns.Append(", ");
				values.Append(", ");
			}

			columns.Append(pair.ColumnName);
			values.Append(pair.SqlValue);
		}

		string statement = FormatInsertStatement(
			tableName, columns.ToString(), values.ToString());

		return statement;
	}

	/// <summary>
	/// Creates an update with ordered assignments and primary key conditions.
	/// </summary>
	/// <param name="tableName">The prepared table identifier.</param>
	/// <param name="primaryKeyPairs">The key columns and SQL values.</param>
	/// <param name="columnPairs">The assignments in column order.</param>
	/// <returns>The complete update statement.</returns>
	/// <remarks>
	/// Uses the supplied identifiers and SQL values verbatim. Key conditions
	/// use equality and are joined by AND. Supply non-null key values.
	/// </remarks>
	/// <exception cref="ArgumentNullException">
	/// The table name or either collection is null.
	/// </exception>
	/// <exception cref="ArgumentException">
	/// The table name is blank, or a collection is empty or has a null entry.
	/// </exception>
	public virtual string CreateUpdateStatement(
		string tableName,
		IReadOnlyList<ColumnPair> primaryKeyPairs,
		IReadOnlyList<ColumnPair> columnPairs)
	{
		ArgumentGuard.ThrowIfNull(tableName, nameof(tableName));
		ArgumentGuard.ThrowIfNull(primaryKeyPairs, nameof(primaryKeyPairs));
		ArgumentGuard.ThrowIfNull(columnPairs, nameof(columnPairs));

		if (string.IsNullOrWhiteSpace(tableName))
		{
			throw new ArgumentException(
				"A table name cannot be empty or whitespace.",
				nameof(tableName));
		}

		string assignments = FormatColumnAssignments(
			columnPairs, ", ", nameof(columnPairs));
		string conditions = FormatColumnAssignments(
			primaryKeyPairs, " AND ", nameof(primaryKeyPairs));
		string statement =
			FormatUpdateStatement(tableName, assignments, conditions);

		return statement;
	}

	/// <summary>
	/// Formats a calendar date as a quoted ISO date or SQL NULL.
	/// </summary>
	/// <param name="value">The date, or null for SQL NULL.</param>
	/// <returns>The SQL date value with the time of day omitted.</returns>
	public string GetDateLiteral(DateTime? value)
	{
		string? dateText =
			value?.ToString(DateFormat, CultureInfo.InvariantCulture);
		string literal = GetTextLiteral(dateText);

		return literal;
	}

	/// <summary>
	/// Parses an OLE Automation date from the selected field and formats it
	/// for SQL.
	/// </summary>
	/// <param name="column">The column index to read.</param>
	/// <returns>A quoted date, or SQL NULL for a missing or non-numeric
	/// field.</returns>
	public string? GetDate(int column)
	{
		string? rawValue = rowColumnValues?[column];
		DateTime? date = null;

		if (rawValue != null)
		{
			string field = Regex.Replace(rawValue.Trim(), @"\s+", " ");

			if (double.TryParse(field, out double serial))
			{
				date = DateTime.FromOADate(serial);
			}
		}

		string literal = GetDateLiteral(date);

		return literal;
	}

	/// <summary>
	/// Get SQL value.
	/// </summary>
	/// <param name="column">the column index.</param>
	/// <param name="escapeNonNull">A value indicating whether to escape
	/// non-null values.</param>
	/// <param name="defaultNull">A value indicating whether null is the
	/// default value.</param>
	/// <param name="defaultValue">The default value.</param>
	/// <returns>The SQL value.</returns>
	[Obsolete("Parse the field first, then format it by type for SQL.")]
	public string? GetSqlValue(
		int column,
		bool escapeNonNull = true,
		bool defaultNull = true,
		string? defaultValue = null)
	{
		string? dataItem = LegacyGetSqlValue(
			rowColumnValues,
			column,
			escapeNonNull,
			defaultNull,
			defaultValue);

		return dataItem;
	}

	/// <summary>
	/// Generates a SQL CREATE TABLE statement for the specified table
	/// definition.
	/// </summary>
	/// <remarks>The generated SQL statement includes all columns in ordinal
	/// position order, as well as primary key and foreign key constraints
	/// if specified in the table definition. The output uses double quotes
	/// for table and column names to ensure compatibility with the ANSI
	/// standard syntax.</remarks>
	/// <param name="table">The table structure containing column
	/// definitions, primary key, and foreign keys to be used in the
	/// generated SQL statement. Cannot be null.</param>
	/// <param name="isLast">A value indicating whether this is the last
	/// table.</param>
	/// <returns>A string containing the SQL CREATE TABLE statement that
	/// defines the table, its columns, primary key, and foreign key
	/// constraints.</returns>
	public virtual string GetTableCreateStatement(
		Table table, bool isLast = false)
	{
		ArgumentGuard.ThrowIfNull(table, nameof(table));

		Collection<ForeignKey> foreignKeys = table.ForeignKeys;

		string sql = "CREATE TABLE " + QuoteSchemaIdentifier(table.Name);
		sql += DefaultLineEnding + "(" + DefaultLineEnding;

		SortedList<int, Column> columns = GetOrdinalSortedColumns(table);
		List<string> primaryKeyColumns = GetTablePrimaryKeyColumns(columns);

		string indexSql = GetTableIndexSql(columns);
		bool hasTablePrimaryKey = primaryKeyColumns.Count > 0;
		bool hasIndex = indexSql.Length > 0;
		bool hasFollowingDefinitions = hasIndex || foreignKeys.Count > 0;

		sql += GetColumnsSql(
			columns, hasTablePrimaryKey, hasFollowingDefinitions);

		if (hasTablePrimaryKey == true)
		{
			sql += GetTablePrimaryKeysSql(
				primaryKeyColumns, hasFollowingDefinitions);
		}

		if (hasIndex == true)
		{
			sql += indexSql;
			if (foreignKeys.Count > 0)
			{
				sql += ",";
			}

			sql += DefaultLineEnding;
		}

		sql += GetForiegnKeysSql(foreignKeys);

		if (foreignKeys.Count > 0)
		{
			sql += DefaultLineEnding;
		}

		sql += ");";

		if (isLast == false)
		{
			sql += DefaultLineEnding;
		}

		return sql;
	}

	/// <summary>
	/// Generates SQL CREATE TABLE statements for the specified collection
	/// of tables.
	/// </summary>
	/// <param name="tables">A collection of <see cref="Table"/> objects for
	/// which to generate CREATE TABLE statements. If
	/// <paramref name="tables"/> is <see langword="null"/>, an empty string
	/// is returned.</param>
	/// <returns>A string containing the SQL CREATE TABLE statements for
	/// each table in the collection, separated by line breaks.
	/// Returns an empty string if <paramref name="tables"/> is
	/// <see langword="null"/> or the collection is empty.</returns>
	public virtual string GetTablesCreateStatements(Collection<Table> tables)
	{
		string sqlStatements = string.Empty;

		if (tables != null)
		{
			StringBuilder schemaBuilder = new();

			for (int index = 0; index < tables.Count; index++)
			{
				Table table = tables[index];

				bool isLast = false;

				if (index == tables.Count - 1)
				{
					isLast = true;
				}

				string statement = GetTableCreateStatement(table, isLast);
				statement += DefaultLineEnding;
				schemaBuilder.Append(statement);
			}

			sqlStatements = schemaBuilder.ToString();
		}

		return sqlStatements;
	}

	/// <summary>
	/// Gets a dialect-specific index definition for the table, if needed.
	/// </summary>
	/// <param name="columns">The columns in table order.</param>
	/// <returns>An index definition without a trailing comma or newline,
	/// or an empty string when no index is needed.</returns>
	internal virtual string GetTableIndexSql(SortedList<int, Column> columns)
	{
		return string.Empty;
	}

	/// <summary>
	/// Quotes an identifier for a schema statement.
	/// </summary>
	/// <param name="identifier">The raw identifier.</param>
	/// <returns>The quoted identifier.</returns>
	internal virtual string QuoteSchemaIdentifier(string identifier)
	{
		return "\"" + identifier + "\"";
	}

	/// <summary>
	/// Formats a supported foreign key action with leading SQL whitespace.
	/// </summary>
	/// <param name="actionItem">The DELETE or UPDATE operation.</param>
	/// <param name="action">The action to apply.</param>
	/// <returns>The action clause, or an empty string for the default.</returns>
	protected static string GetContstraintActionText(
		string actionItem, ConstraintAction action)
	{
		string actionText = " ON " + actionItem;

		actionText = action switch
		{
			ConstraintAction.Cascade => actionText + " CASCADE",
			ConstraintAction.SetNull => actionText + " SET NULL",
			_ => string.Empty,
		};

		return actionText;
	}

	/// <summary>
	/// Returns a sorted list of columns from the specified table, ordered
	/// by their ordinal position.
	/// </summary>
	/// <remarks>The returned list is sorted in ascending order by column
	/// position. If the table contains no columns, the returned list will
	/// be empty.</remarks>
	/// <param name="table">The table containing the columns to be sorted.
	/// Cannot be null.</param>
	/// <returns>A SortedList where each key is the ordinal position of a
	/// column and each value is the corresponding Column object from the
	/// table.</returns>
	protected static SortedList<int, Column> GetOrdinalSortedColumns(
		Table table)
	{
		ArgumentGuard.ThrowIfNull(table, nameof(table));

		// Sort Columns into ordinal positions
		SortedList<int, Column> columns = [];

		foreach (KeyValuePair<string, Column> entry in table.Columns)
		{
			Column column = entry.Value;
			columns.Add(column.Position, column);
		}

		return columns;
	}

	/// <summary>
	/// Generates the SQL definition string for the specified column,
	/// including its name, type, constraints, and default value.
	/// </summary>
	/// <remarks>The generated SQL includes the column name, type, and
	/// applicable constraints such as UNIQUE, NOT NULL, IDENTITY, and
	/// DEFAULT. The output is intended for use in table creation scripts
	/// and ends with a comma and newline.
	/// <para>Columns in a table-level primary key are formatted by
	/// <see cref="GetColumnSql(Column, bool, bool)"/> instead of this
	/// overload. Override that overload to customize every column.</para>
	/// </remarks>
	/// <param name="column">The column for which to generate the SQL
	/// definition. Cannot be null.</param>
	/// <param name="isLast">Indicates whether this column is the last
	/// in the list. If <see langword="false"/>, a comma is appended to the
	/// SQL statement.</param>
	/// <returns>A string containing the SQL definition for the column,
	/// formatted for inclusion in a CREATE TABLE statement.</returns>
	protected virtual string GetColumnSql(Column column, bool isLast)
	{
		ArgumentGuard.ThrowIfNull(column, nameof(column));

		string sql = GetColumnSql(column, isLast, true);

		return sql;
	}

	/// <summary>
	/// Formats a column with the primary key placement chosen for its table.
	/// </summary>
	/// <remarks>Every column in a table statement is formatted by this
	/// overload, either directly or through
	/// <see cref="GetColumnSql(Column, bool)"/>, so it is the overload to
	/// override when customizing column definitions.</remarks>
	/// <param name="column">The column to format.</param>
	/// <param name="isLast">Whether this is the final table definition.</param>
	/// <param name="useInlinePrimaryKey">Whether a primary key clause may
	/// be included in the column definition.</param>
	/// <returns>The formatted column definition.</returns>
	protected virtual string GetColumnSql(
		Column column, bool isLast, bool useInlinePrimaryKey)
	{
		ArgumentGuard.ThrowIfNull(column, nameof(column));

		string sql = "\t" + QuoteSchemaIdentifier(column.Name);

		string columnType = GetColumnTypeText(column);
		sql += columnType;

		if (column.Unique)
		{
			sql += " UNIQUE";
		}

		if (column.ColumnType == ColumnType.AutoNumber)
		{
			sql += GetIdentityKeywordText(column);
		}

		bool autoIncrement =
			useInlinePrimaryKey == true &&
			column.Primary == true &&
			columnType.Equals(IntegerColumnType, StringComparison.Ordinal);

		if (column.Nullable == false && autoIncrement == false)
		{
			sql += " NOT NULL";
		}

		if (useInlinePrimaryKey == true && column.Primary == true)
		{
			sql += " PRIMARY KEY";

			if (autoIncrement == true)
			{
				sql += " AUTOINCREMENT";
			}
		}

		if (!string.IsNullOrWhiteSpace(column.DefaultValue))
		{
			sql += " DEFAULT " + column.DefaultValue;
		}

		if (isLast == false)
		{
			sql += ",";
		}

		sql += DefaultLineEnding;

		return sql;
	}

	/// <summary>
	/// Returns the SQL type declaration string corresponding to the
	/// specified column's type and length.
	/// </summary>
	/// <remarks>The returned string includes the appropriate SQL type and,
	/// for string columns, the length constraint. This method does not
	/// validate the column's properties; callers should ensure that the
	/// column is properly configured before calling.</remarks>
	/// <param name="column">The column for which to generate the SQL type
	/// declaration. The column's type and length determine the returned
	/// string.</param>
	/// <returns>A string representing the SQL type declaration for the
	/// column. Returns an empty string if the column type is not
	/// recognized.</returns>
	protected virtual string GetColumnTypeText(Column column)
	{
		ArgumentGuard.ThrowIfNull(column, nameof(column));

		string columnType = column.ColumnType switch
		{
			ColumnType.AutoNumber or ColumnType.Identity or
				ColumnType.Number or ColumnType.Int or
				ColumnType.Integer or ColumnType.Long => IntegerColumnType,
			ColumnType.BigInt => " BIGINT",
			ColumnType.SmallInt => " SMALLINT",
			ColumnType.Byte or ColumnType.TinyInt => " SMALLINT",
			ColumnType.Decimal => " DECIMAL",
			ColumnType.Numeric => " NUMERIC",
			ColumnType.Float => " FLOAT",
			ColumnType.Real or ColumnType.Single => " REAL",
			ColumnType.Double => " DOUBLE PRECISION",
			ColumnType.Boolean or ColumnType.YesNo => " BOOLEAN",
			ColumnType.Bit => " BIT",
			ColumnType.Date => " DATE",
			ColumnType.DateTime or ColumnType.Timestamp => " TIMESTAMP",
			ColumnType.Time => " TIME",
			ColumnType.Char => string.Format(
				CultureInfo.InvariantCulture, " CHAR({0})", column.Length),
			ColumnType.NChar => string.Format(
				CultureInfo.InvariantCulture, " NCHAR({0})", column.Length),
			ColumnType.String or ColumnType.VarChar => string.Format(
				CultureInfo.InvariantCulture, " VARCHAR({0})", column.Length),
			ColumnType.NVarChar => string.Format(
				CultureInfo.InvariantCulture, " NVARCHAR({0})", column.Length),
			ColumnType.Text or ColumnType.Memo or
				ColumnType.LongText or ColumnType.LongVarChar => " TEXT",
			ColumnType.Binary => string.Format(
				CultureInfo.InvariantCulture, " BINARY({0})", column.Length),
			ColumnType.VarBinary => string.Format(
				CultureInfo.InvariantCulture, " VARBINARY({0})", column.Length),
			ColumnType.Blob or ColumnType.LongVarBinary or
				ColumnType.Ole or ColumnType.OleObject => " BLOB",
			ColumnType.Currency or ColumnType.Money => " DECIMAL(19,4)",
			ColumnType.SmallMoney => " DECIMAL(10,4)",
			_ => string.Empty,
		};

		return columnType;
	}

	/// <summary>
	/// Generates the SQL definition string for the specified column,
	/// including its name, type, constraints, and default value.
	/// </summary>
	/// <remarks>The generated SQL includes the column name, type, and
	/// applicable constraints such as UNIQUE, NOT NULL, IDENTITY, and
	/// DEFAULT. The output is intended for use in table creation scripts
	/// and ends with a comma and newline.</remarks>
	/// <param name="column">The column for which to generate the SQL
	/// definition. Cannot be null.</param>
	/// <returns>A string containing the SQL definition for the column,
	/// formatted for inclusion in a CREATE TABLE statement.</returns>
	[Obsolete("Use GetColumnSql instead.")]
	protected virtual string GetCreateColumnSql(Column column)
	{
		ArgumentGuard.ThrowIfNull(column, nameof(column));

		string sql = "\t\"" + column.Name + "\"";

		string columnType = GetColumnTypeText(column);
		sql += columnType;

		if (column.Unique)
		{
			sql += " UNIQUE";
		}

		if (!column.Nullable)
		{
			sql += " NOT NULL";
		}

		if (column.ColumnType == ColumnType.AutoNumber)
		{
			sql += GetIdentityKeywordText(column);
		}

		if (!string.IsNullOrWhiteSpace(column.DefaultValue))
		{
			sql += " DEFAULT " + column.DefaultValue;
		}

		sql += "," + DefaultLineEnding;

		return sql;
	}

	/// <summary>
	/// Generates the SQL statement for a foreign key constraint based on
	/// the specified foreign key definition.
	/// </summary>
	/// <remarks>The generated SQL includes ON DELETE CASCADE and ON UPDATE
	/// CASCADE clauses if the corresponding options are set in the foreign
	/// key definition. The output is formatted for inclusion in a CREATE
	/// TABLE statement.</remarks>
	/// <param name="foreignKey">The foreign key definition containing the
	/// constraint name, referencing column, referenced table and column, and
	/// cascade options. Cannot be null.</param>
	/// <param name="isLast">Indicates whether this constraint is the last
	/// in the list. If <see langword="false"/>, a comma is appended to the
	/// SQL statement.</param>
	/// <returns>A string containing the SQL statement for the foreign key
	/// constraint, including cascade options if specified.</returns>
	protected virtual string GetForeignKeySql(
		ForeignKey foreignKey, bool isLast)
	{
		ArgumentGuard.ThrowIfNull(foreignKey, nameof(foreignKey));

		const string constraint = "CONSTRAINT";
		const string key = "FOREIGN KEY";
		const string references = "REFERENCES";

		const string statement =
			"\t{0} {1} {2}({3}) {4} {5}({6})";

		string sql = string.Format(
			CultureInfo.InvariantCulture,
			statement,
			constraint,
			QuoteSchemaIdentifier(foreignKey.Name),
			key,
			QuoteSchemaIdentifier(foreignKey.ReferencingColumn),
			references,
			QuoteSchemaIdentifier(foreignKey.ReferencedTable),
			QuoteSchemaIdentifier(foreignKey.ReferencedColumn));

		if (foreignKey.OnDeleteAction == ConstraintAction.Cascade)
		{
			sql += " ON DELETE CASCADE";
		}
		else if (foreignKey.OnDeleteAction == ConstraintAction.SetNull)
		{
			sql += " ON DELETE SET NULL";
		}

		if (foreignKey.OnUpdateAction == ConstraintAction.Cascade)
		{
			sql += " ON UPDATE CASCADE";
		}
		else if (foreignKey.OnUpdateAction == ConstraintAction.SetNull)
		{
			sql += " ON UPDATE SET NULL";
		}

		if (isLast == false)
		{
			sql += ",";
			sql += DefaultLineEnding;
		}

		return sql;
	}

	/// <summary>
	/// Returns the SQL keyword for an identity column based on the specified.
	/// </summary>
	/// <param name="column">The column for which to generate the identity
	/// keyword. Cannot be null.</param>
	/// <returns>A string representing the SQL identity keyword for the column.
	/// </returns>
	protected virtual string GetIdentityKeywordText(Column column)
	{
		string identity = string.Empty;

		if (column != null && column.ColumnType == ColumnType.AutoNumber)
		{
			identity = " IDENTITY";
		}

		return identity;
	}

	private static string FormatInsertStatement(
		string tableName, string columns, string values)
	{
		string statement = string.Format(
			CultureInfo.InvariantCulture,
			"INSERT INTO {0} ({1}) VALUES ({2});",
			tableName,
			columns,
			values);

		return statement;
	}

	private static string FormatColumnAssignments(
		IReadOnlyList<ColumnPair> columnPairs,
		string separator,
		string parameterName)
	{
		if (columnPairs.Count == 0)
		{
			throw new ArgumentException(
				"At least one column pair is required.", parameterName);
		}

		StringBuilder builder = new();

		for (int index = 0; index < columnPairs.Count; index++)
		{
			ColumnPair pair = columnPairs[index];
			if (pair == null)
			{
				throw new ArgumentException(
					"A column pair cannot be null.", parameterName);
			}

			if (index > 0)
			{
				builder.Append(separator);
			}

			builder.Append(pair.ColumnName);
			builder.Append(" = ");
			builder.Append(pair.SqlValue);
		}

		string assignments = builder.ToString();

		return assignments;
	}

	private static string FormatUpdateStatement(
		string tableName, string assignments, string conditions)
	{
		string statement = string.Format(
			CultureInfo.InvariantCulture,
			"UPDATE {0} SET {1} WHERE {2};",
			tableName,
			assignments,
			conditions);

		return statement;
	}

	private static string? LegacyEscapeString(string dataItem)
	{
		if (dataItem != null)
		{
			dataItem = dataItem.Trim();
			dataItem = "'" + dataItem + "'";
		}

		return dataItem;
	}

	private static string? LegacyGetEscapedValue(string dataItem)
	{
		if (dataItem != null)
		{
			bool enclosed = false;
#if NET11_0_OR_GREATER
			bool beginEscape =
				dataItem.StartsWith('\'', StringComparison.Ordinal);
			bool endsEscape =
				dataItem.EndsWith('\'', StringComparison.Ordinal);
#elif NET5_0_OR_GREATER
			bool beginEscape = dataItem.StartsWith('\'');
			bool endsEscape = dataItem.EndsWith('\'');
#else
			bool beginEscape = dataItem.StartsWith("\'");
			bool endsEscape = dataItem.EndsWith("\'");
#endif

			if (beginEscape == true && endsEscape == true)
			{
				enclosed = true;

				dataItem = dataItem.Trim('\'');
			}

			Regex unescapedApostropheRegex = new("(?<!')'(?!')");

			bool isUnescaped = unescapedApostropheRegex.IsMatch(dataItem);

			if (isUnescaped == true)
			{
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_0_OR_GREATER
				dataItem = dataItem.Replace(
					"'", "''", StringComparison.Ordinal);
#else
				dataItem = dataItem.Replace(
					"'", "''");
#endif
			}

			if (enclosed == true)
			{
				dataItem = '\'' + dataItem + '\'';
			}
		}

		return dataItem;
	}

	private static string LegacyGetSqlNullValue(string? dataItem)
	{
		// Older frameworks lack nullable annotations on IsNullOrWhiteSpace.
		// The explicit null check proves the final return is non-null.
		if (dataItem == null || string.IsNullOrWhiteSpace(dataItem))
		{
			return "NULL";
		}

		return dataItem;
	}

	private static string? LegacyGetSqlValue(
		string[] columnValues,
		int column,
		bool escapeNonNull,
		bool defaultNull,
		string? defaultValue)
	{
		string? dataItem = null;

		if (columnValues != null)
		{
			dataItem = columnValues[column];

			if (dataItem != null)
			{
				dataItem = dataItem.Trim();

				// Replace extra spaces.
				dataItem = Regex.Replace(dataItem, @"\s+", " ");

				dataItem = LegacyGetEscapedValue(dataItem);
			}

			if (defaultNull == true)
			{
				dataItem = LegacyGetSqlNullValue(dataItem);
			}
			else if (string.IsNullOrWhiteSpace(dataItem) &&
				defaultValue != null)
			{
				dataItem = defaultValue;
			}

			if (escapeNonNull == true &&
				dataItem != null &&
				dataItem.Equals("NULL", StringComparison.Ordinal))
			{
				dataItem = LegacyEscapeString(dataItem);
			}
		}

		return dataItem;
	}

	private string GetColumnsSql(
		SortedList<int, Column> columns,
		bool hasTablePrimaryKey,
		bool hasFollowingDefinitions)
	{
		string columnsSql = string.Empty;

		for (int index = 0; index < columns.Count; index++)
		{
			Column column = columns.Values[index];

			bool isLastColumn =
				index == columns.Count - 1 &&
				hasTablePrimaryKey == false &&
				hasFollowingDefinitions == false;

			if (hasTablePrimaryKey == true && column.Primary == true)
			{
				columnsSql += GetColumnSql(column, isLastColumn, false);
			}
			else
			{
				columnsSql += GetColumnSql(column, isLastColumn);
			}
		}

		return columnsSql;
	}

	private string GetForiegnKeysSql(Collection<ForeignKey> foreignKeys)
	{
		string foreignKeysSql = string.Empty;

		// Preserve the historical export order: last foreign key first.
		for (int index = foreignKeys.Count - 1; index >= 0; index--)
		{
			ForeignKey foreignKey = foreignKeys[index];

			bool isLastKey = false;

			if (index == 0)
			{
				isLastKey = true;
			}

			foreignKeysSql += GetForeignKeySql(foreignKey, isLastKey);
		}

		return foreignKeysSql;
	}

	private List<string> GetTablePrimaryKeyColumns(
		SortedList<int, Column> columns)
	{
		List<Column> primaryColumns = [];

		foreach (Column column in columns.Values)
		{
			if (column.Primary == true)
			{
				primaryColumns.Add(column);
			}
		}

		// A single INTEGER key uses the inline AUTOINCREMENT declaration.
		if (UseInlineIntegerPrimaryKey == true && primaryColumns.Count == 1)
		{
			string columnType = GetColumnTypeText(primaryColumns[0]);
			if (columnType.Equals(IntegerColumnType, StringComparison.Ordinal))
			{
				return [];
			}
		}

		return primaryColumns.ConvertAll(
			column => QuoteSchemaIdentifier(column.Name));
	}

	private string GetTablePrimaryKeysSql(
		List<string> primaryKeyColumns, bool hasFollowingDefinitions)
	{
		string primaryKeysSql = string.Empty;

		string keyColumns = string.Join(", ", primaryKeyColumns);
		primaryKeysSql += "\tPRIMARY KEY (" + keyColumns + ")";

		if (hasFollowingDefinitions == true)
		{
			primaryKeysSql += ",";
		}

		primaryKeysSql += DefaultLineEnding;

		return primaryKeysSql;
	}
}
