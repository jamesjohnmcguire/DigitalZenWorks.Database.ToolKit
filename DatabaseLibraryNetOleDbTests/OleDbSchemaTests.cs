//////////////////////////////////////////////////////////////////////////////
// <copyright file="OleDbSchemaTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.OleDb.Tests;

using System;
using System.Data.OleDb;
using System.Data.SQLite;
using System.IO;
using System.Runtime.Versioning;
using NUnit.Framework;

/// <summary>
/// Tests AutoNumber detection through the public Access schema reader.
/// </summary>
[SupportedOSPlatform("windows")]
[TestFixture]
internal sealed class OleDbSchemaTests
{
	private string testDirectory;
	private string databaseFile;

	/// <summary>
	/// Creates an isolated, empty Access database for each test.
	/// </summary>
	[SetUp]
	public void Setup()
	{
		testDirectory = Path.Combine(
			Path.GetTempPath(), "OleDbSchemaTests-" + Guid.NewGuid());
		Directory.CreateDirectory(testDirectory);
		databaseFile = Path.Combine(testDirectory, "schema.accdb");

		bool created = OleDbHelper.CreateAccessDatabaseFile(databaseFile);
		Assert.That(created, Is.True);
	}

	/// <summary>
	/// Removes the temporary database after connections have been closed.
	/// </summary>
	[TearDown]
	public void TearDown()
	{
		if (Directory.Exists(testDirectory))
		{
			Directory.Delete(testDirectory, true);
		}
	}

	/// <summary>
	/// Distinguishes generated values from ordinary integers independently
	/// of whether the column is a primary key, even in an empty table.
	/// </summary>
	/// <param name="declaration">The Access column declaration.</param>
	/// <param name="expectedType">The expected schema column type.</param>
	/// <param name="isPrimary">Whether the column is a primary key.</param>
	[TestCase("COUNTER PRIMARY KEY", ColumnType.AutoNumber, true)]
	[TestCase("INTEGER PRIMARY KEY", ColumnType.Number, true)]
	[TestCase("COUNTER", ColumnType.AutoNumber, false)]
	[TestCase("INTEGER", ColumnType.Number, false)]
	public void GetTableDistinguishesAutoNumberFromOrdinaryInteger(
		string declaration, ColumnType expectedType, bool isPrimary)
	{
		CreateTable(declaration);

		using OleDbSchema schema = new(databaseFile);
		Table table = schema.GetTable("Detection Table");

		Assert.That(table.Columns.Count, Is.EqualTo(2));
		Assert.That(table.Columns["id"].ColumnType, Is.EqualTo(expectedType));
		Assert.That(table.Columns["id"].Primary, Is.EqualTo(isPrimary));
		Assert.That(
			table.Columns["ordinaryNumber"].ColumnType,
			Is.EqualTo(ColumnType.Number));
		Assert.That(table.Columns["ordinaryNumber"].Primary, Is.False);
	}

	/// <summary>
	/// A missing table produces a metadata exception without preventing a
	/// subsequent read through the same schema instance.
	/// </summary>
	[Test]
	public void GetTableCanReadValidTableAfterMissingTableThrows()
	{
		CreateTable("COUNTER PRIMARY KEY");

		using OleDbSchema schema = new(databaseFile);
		Exception exception = Assert.Catch(
			() => schema.GetTable("MissingTable"));
		Assert.That(
			exception,
			Is.InstanceOf<OleDbException>()
				.Or.InstanceOf<InvalidOperationException>());

		if (exception is InvalidOperationException)
		{
			Assert.That(exception.Message, Does.Contain("MissingTable"));
			Assert.That(exception.Message, Does.Contain("metadata"));
		}

		Table table = schema.GetTable("Detection Table");
		Assert.That(table.Columns.Count, Is.EqualTo(2));
		Assert.That(
			table.Columns["id"].ColumnType, Is.EqualTo(ColumnType.AutoNumber));
		Assert.That(table.Columns["id"].Primary, Is.True);
	}

	/// <summary>
	/// SQLite generates keys only for Access columns declared as AutoNumber.
	/// </summary>
	/// <param name="declaration">The Access key declaration.</param>
	/// <param name="generatesKey">Whether SQLite generates the key.</param>
	[TestCase("COUNTER PRIMARY KEY", true)]
	[TestCase("INTEGER PRIMARY KEY", false)]
	public void SqliteExportPreservesKeyGeneration(
		string declaration, bool generatesKey)
	{
		CreateTable(declaration);
		string schemaFile = Path.Combine(testDirectory, "schema.sql");

		bool exported = DataDefinitionOleDb.ExportSchema(
			databaseFile, schemaFile, toSqlite: true);

		Assert.That(exported, Is.True);

		string sql = File.ReadAllText(schemaFile);
		using SQLiteConnection sqlite = new("Data Source=:memory:");
		sqlite.Open();
#pragma warning disable CA2100 // Replay DDL from the test fixture.
		using SQLiteCommand command = new(sql, sqlite);
#pragma warning restore CA2100
		command.ExecuteNonQuery();

		command.CommandText =
			"INSERT INTO [Detection Table] (ordinaryNumber) VALUES (1)";
		Exception omittedKeyError = null;

		try
		{
			command.ExecuteNonQuery();
		}
		catch (SQLiteException exception)
		{
			omittedKeyError = exception;
		}

		command.CommandText =
			"INSERT INTO [Detection Table] (id, ordinaryNumber) VALUES (42, 2)";
		int rowsWithExplicitKey = command.ExecuteNonQuery();

		using (Assert.EnterMultipleScope())
		{
			if (generatesKey == true)
			{
				Assert.That(omittedKeyError, Is.Null);
			}
			else
			{
				Assert.That(omittedKeyError, Is.TypeOf<SQLiteException>());
				Assert.That(
					omittedKeyError?.Message, Does.Contain("NOT NULL"));
			}

			Assert.That(rowsWithExplicitKey, Is.EqualTo(1));
		}
	}

	/// <summary>
	/// Memo columns are read as Memo, while short text stays String, even
	/// though Access reports a length of zero for Memo columns.
	/// </summary>
	[Test]
	public void GetTableDistinguishesMemoFromShortText()
	{
		ExecuteStatement(
			"CREATE TABLE [Text Table] ([id] COUNTER PRIMARY KEY, " +
			"[shortText] TEXT(50), [notes] MEMO)");

		using OleDbSchema schema = new(databaseFile);
		Table table = schema.GetTable("Text Table");

		using (Assert.EnterMultipleScope())
		{
			Assert.That(
				table.Columns["shortText"].ColumnType,
				Is.EqualTo(ColumnType.String));
			Assert.That(table.Columns["shortText"].Length, Is.EqualTo(50));
			Assert.That(
				table.Columns["notes"].ColumnType,
				Is.EqualTo(ColumnType.Memo));
		}
	}

	/// <summary>
	/// The Access writer's statement for a composite integer key runs on
	/// Access and reads back with both columns in the key.
	/// </summary>
	[Test]
	public void GeneratedCompositeKeyTableRunsOnAccess()
	{
		Table table = new("Composite Table");
		Column first = new("a", ColumnType.Number, 0, false, false, null, 1);
		first.Primary = true;
		table.AddColumn(first);
		Column second = new("b", ColumnType.Number, 0, false, false, null, 2);
		second.Primary = true;
		table.AddColumn(second);

		string sql = new SqlWriterOleDb().GetTableCreateStatement(
			table, isLast: true);

		ExecuteStatement(sql);

		using OleDbSchema schema = new(databaseFile);
		Table readTable = schema.GetTable("Composite Table");

		using (Assert.EnterMultipleScope())
		{
			Assert.That(readTable.Columns["a"].Primary, Is.True);
			Assert.That(readTable.Columns["b"].Primary, Is.True);
			Assert.That(
				readTable.Columns["a"].ColumnType,
				Is.EqualTo(ColumnType.Number));
			Assert.That(
				readTable.Columns["b"].ColumnType,
				Is.EqualTo(ColumnType.Number));
		}
	}

	private void CreateTable(string declaration)
	{
		ExecuteStatement("CREATE TABLE [Detection Table] ([id] " +
			declaration + ", [ordinaryNumber] INTEGER)");
	}

	private void ExecuteStatement(string statement)
	{
		string connectionString =
			OleDbHelper.BuildConnectionString(databaseFile);
		using OleDbConnection connection = new(connectionString);
		connection.Open();

		using OleDbCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // Statements come only from test cases.
		command.CommandText = statement;
#pragma warning restore CA2100
		command.ExecuteNonQuery();
	}
}
