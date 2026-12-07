//////////////////////////////////////////////////////////////////////////////
// <copyright file="SqlWriterOleDbTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using NUnit.Framework;

/// <summary>
/// Verifies Access table statements from the Access writer.
/// </summary>
[TestFixture]
internal sealed class SqlWriterOleDbTests
{
	/// <summary>
	/// A composite primary key is emitted as one constraint listing every
	/// key column in position order.
	/// </summary>
	[Test]
	public void CompositePrimaryKeyIsOneConstraint()
	{
		Table table = new("Entries");
		Column first = new("a", ColumnType.Number, 0, false, false, null, 1);
		first.Primary = true;
		table.AddColumn(first);
		Column second = new("b", ColumnType.Number, 0, false, false, null, 2);
		second.Primary = true;
		table.AddColumn(second);

		string sql = new SqlWriterOleDb().GetTableCreateStatement(table);

		using (Assert.EnterMultipleScope())
		{
			Assert.That(
				sql,
				Does.Contain("\tCONSTRAINT PrimaryKey PRIMARY KEY ([a], [b])"));
			Assert.That(
				sql.Split("PRIMARY KEY").Length - 1,
				Is.EqualTo(1),
				"Only one primary key constraint may be emitted.");
		}
	}

	/// <summary>
	/// A single-column primary key keeps its existing constraint text.
	/// </summary>
	[Test]
	public void SinglePrimaryKeyIsUnchanged()
	{
		Table table = new("Entries");
		Column key = new("id", ColumnType.AutoNumber, 0, false, false, null, 1);
		key.Primary = true;
		table.AddColumn(key);
		Column label = new(
			"label", ColumnType.VarChar, 20, false, true, null, 2);
		table.AddColumn(label);

		string sql = new SqlWriterOleDb().GetTableCreateStatement(table);

		Assert.That(
			sql, Does.Contain("\tCONSTRAINT PrimaryKey PRIMARY KEY ([id])"));
	}
}
