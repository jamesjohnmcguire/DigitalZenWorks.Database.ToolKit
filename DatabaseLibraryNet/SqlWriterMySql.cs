//////////////////////////////////////////////////////////////////////////////
// <copyright file="SqlWriterMySql.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

#nullable enable

namespace DigitalZenWorks.Database.ToolKit;

using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// SQL writer with MySQL schema, text literal, and identifier formatting.
/// </summary>
/// <remarks>
/// Text literals require backslash escaping to be enabled on the target
/// server: SQL mode must not include NO_BACKSLASH_ESCAPES.
/// </remarks>
public class SqlWriterMySql : SqlWriter
{
	// The quote, backslash and backtick characters, plus Unicode characters
	// that some character set conversions turn into a quote or backslash.
	// This matches the set escaped by MySql.Data, which 1.4 and earlier used.
	private static readonly HashSet<char> EscapedCharacters = new(
		"'\"\\`" +
		"¥´Šʹʺʻʼˈˊ" +
		"ˋ˙̀́‘’‚′‵" +
		"₩∖❛❜﹨＇＼");

	/// <inheritdoc />
	internal override bool UseInlineIntegerPrimaryKey => false;

	/// <summary>
	/// Ensures a single MySQL identifier is enclosed in backticks.
	/// </summary>
	/// <param name="identifier">A raw name or a backtick-quoted name.</param>
	/// <returns>The backtick-quoted identifier.</returns>
	/// <remarks>
	/// An already quoted name is returned unchanged. Raw names containing a
	/// leading or trailing backtick must be supplied in quoted form. Quote
	/// each component of a qualified name separately. A dot in this input
	/// is part of the name.
	/// </remarks>
	/// <exception cref="ArgumentNullException">The name is null.</exception>
	/// <exception cref="ArgumentException">
	/// The name is blank, contains a null character, or has invalid quoting.
	/// </exception>
	public static string EnsureQuotedIdentifier(string identifier)
	{
		ArgumentGuard.ThrowIfNull(identifier, nameof(identifier));

#if NETSTANDARD2_1_OR_GREATER || NET5_0_OR_GREATER
		bool containsNull = identifier.Contains('\0', StringComparison.Ordinal);
#else
		bool containsNull =
			identifier.IndexOf("\0", StringComparison.Ordinal) >= 0;
#endif

		if (string.IsNullOrWhiteSpace(identifier) || containsNull == true)
		{
			throw new ArgumentException(
				"An identifier cannot be blank or contain a null character.",
				nameof(identifier));
		}

		string quotedIdentifier = identifier;
		int lastIndex = identifier.Length - 1;
		bool startsWithBacktick = identifier[0] == '`';
		bool endsWithBacktick = identifier[lastIndex] == '`';

		if (startsWithBacktick == true || endsWithBacktick == true)
		{
			if (!startsWithBacktick || !endsWithBacktick || lastIndex < 2)
			{
				throw new ArgumentException(
					"Supply one nonempty backtick-quoted identifier.",
					nameof(identifier));
			}

			for (int index = 1; index < lastIndex; index++)
			{
				if (identifier[index] == '`')
				{
					index++;
					if (index == lastIndex || identifier[index] != '`')
					{
						throw new ArgumentException(
							"Double backticks inside a quoted identifier.",
							nameof(identifier));
					}
				}
			}
		}
		else
		{
#if NETSTANDARD2_1_OR_GREATER || NET5_0_OR_GREATER
			string escaped = identifier.Replace(
				"`", "``", StringComparison.Ordinal);
#else
			string escaped = identifier.Replace("`", "``");
#endif
			quotedIdentifier = "`" + escaped + "`";
		}

		return quotedIdentifier;
	}

	/// <inheritdoc />
	public override string GetTextLiteral(string? value)
	{
		string escapedValue = "NULL";

		if (value != null)
		{
			escapedValue = "'" + EscapeText(value) + "'";
		}

		return escapedValue;
	}

	/// <inheritdoc />
	internal override string GetTableIndexSql(SortedList<int, Column> columns)
	{
		Column? firstPrimaryColumn = null;
		Column? autoNumberColumn = null;

		foreach (Column column in columns.Values)
		{
			if (column.Primary == true)
			{
				firstPrimaryColumn ??= column;
			}

			if (column.ColumnType == ColumnType.AutoNumber)
			{
				autoNumberColumn = column;
			}
		}

		string sql = string.Empty;
		if (autoNumberColumn != null &&
			autoNumberColumn != firstPrimaryColumn &&
			autoNumberColumn.Unique == false)
		{
			// MySQL needs an index that starts with the AUTO_INCREMENT column.
			string identifier = QuoteSchemaIdentifier(autoNumberColumn.Name);
			sql = "\tINDEX (" + identifier + ")";
		}

		return sql;
	}

	/// <inheritdoc />
	internal override string QuoteSchemaIdentifier(string identifier)
	{
#if NETSTANDARD2_1_OR_GREATER || NET5_0_OR_GREATER
		string escaped = identifier.Replace(
			"`", "``", StringComparison.Ordinal);
#else
		string escaped = identifier.Replace("`", "``");
#endif
		return "`" + escaped + "`";
	}

	/// <inheritdoc />
	protected override string GetIdentityKeywordText(Column column)
	{
		return " AUTO_INCREMENT";
	}

	private static string EscapeText(string value)
	{
		StringBuilder builder = new(value.Length);

		foreach (char character in value)
		{
			if (EscapedCharacters.Contains(character))
			{
				builder.Append('\\');
			}

			builder.Append(character);
		}

		string escaped = builder.ToString();

		return escaped;
	}
}
