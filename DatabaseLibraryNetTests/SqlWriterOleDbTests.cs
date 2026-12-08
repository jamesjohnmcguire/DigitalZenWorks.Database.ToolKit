//////////////////////////////////////////////////////////////////////////////
// <copyright file="SqlWriterOleDbTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System;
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
	/// Only AutoNumber columns are declared IDENTITY; other primary-key
	/// columns are ordinary values.
	/// </summary>
	/// <param name="type">The primary-key column type.</param>
	/// <param name="declaration">The expected column declaration.</param>
	[TestCase(ColumnType.AutoNumber, "[id] INTEGER NOT NULL IDENTITY,")]
	[TestCase(ColumnType.Number, "[id] INTEGER NOT NULL,")]
	[TestCase(ColumnType.VarChar, "[id] VARCHAR(10) NOT NULL,")]
	public void OnlyAutoNumberKeyIsIdentity(
		ColumnType type, string declaration)
	{
		Table table = new("Entries");
		Column key = new("id", type, 10, false, false, null, 1);
		key.Primary = true;
		table.AddColumn(key);

		string sql = new SqlWriterOleDb().GetTableCreateStatement(table);

		Assert.That(sql, Does.Contain("\t" + declaration + Environment.NewLine));
	}

	/// <summary>
	/// A table without keys ends its last column without a comma.
	/// </summary>
	[Test]
	public void TableWithoutKeysHasNoTrailingComma()
	{
		Table table = new("Entries");
		Column column = new(
			"label", ColumnType.VarChar, 20, false, true, null, 1);
		table.AddColumn(column);

		string sql = new SqlWriterOleDb().GetTableCreateStatement(
			table, isLast: true);

		string newLine = Environment.NewLine;
		string expected = "CREATE TABLE [Entries] (" + newLine +
			"\t[label] VARCHAR(20)" + newLine +
			");";

		Assert.That(sql, Is.EqualTo(expected));
	}

	/// <summary>
	/// A table with only foreign keys still separates its last column from
	/// the constraint.
	/// </summary>
	[Test]
	public void TableWithOnlyForeignKeySeparatesConstraint()
	{
		Table table = new("Orders");
		Column column = new(
			"productId", ColumnType.Number, 0, false, true, null, 1);
		table.AddColumn(column);
		table.ForeignKeys.Add(ForeignKey.Create(
			"FK_Orders_Products",
			"Products",
			"id",
			"Orders",
			"productId",
			ConstraintAction.NoAction,
			ConstraintAction.NoAction));

		string sql = new SqlWriterOleDb().GetTableCreateStatement(table);

		Assert.That(
			sql,
			Does.Contain(
				"\t[productId] INTEGER," + Environment.NewLine +
				"\tCONSTRAINT"));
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
