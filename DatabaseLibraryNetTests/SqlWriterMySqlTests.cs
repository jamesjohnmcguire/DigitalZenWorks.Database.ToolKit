//////////////////////////////////////////////////////////////////////////////
// <copyright file="SqlWriterMySqlTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System.Text.RegularExpressions;
using NUnit.Framework;

/// <summary>
/// Verifies MySQL table creation statements.
/// </summary>
[TestFixture]
internal sealed class SqlWriterMySqlTests
{
	/// <summary>
	/// A separate indexed AutoNumber column retains its generation behavior.
	/// </summary>
	[Test]
	public void PreservesIndexedAutoNumberOutsidePrimaryKey()
	{
		Table table = new("Entries");
		Column code = new("code", ColumnType.VarChar, 20, false, false, null, 1);
		code.Primary = true;
		table.AddColumn(code);

		Column sequence =
			new("sequenceId", ColumnType.AutoNumber, 0, false, false, null, 2);
		sequence.Indexed = true;
		table.AddColumn(sequence);
		SqlWriterMySql writer = new();

		string sql = writer.GetTableCreateStatement(table);

		using (Assert.EnterMultipleScope())
		{
			Assert.That(
				Regex.Matches(sql, @"\bPRIMARY\s+KEY\b"), Has.Count.EqualTo(1));
			Assert.That(sql, Does.Match(
				@"\bPRIMARY\s+KEY\s*\(\s*(?:code|""code""|\x60code\x60)\s*\)"));
			Assert.That(
				sql,
				Does.Match(
					@"(?m)^\s*(?:sequenceId|""sequenceId""|\x60sequenceId\x60) " +
					@"[^,\r\n]*\bAUTO_INCREMENT\b"),
				"The sequence column should generate values.");
			Assert.That(
				sql,
				Does.Match(
					@"(?m)^\s*(?:KEY|INDEX)\b[^\r\n(]*" +
					@"\(\s*(?:sequenceId|""sequenceId""|\x60sequenceId\x60)\s*[,)]"),
				"A secondary index should start with sequenceId.");
		}
	}
}
