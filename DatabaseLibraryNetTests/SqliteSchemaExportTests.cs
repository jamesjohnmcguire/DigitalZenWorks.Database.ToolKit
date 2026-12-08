//////////////////////////////////////////////////////////////////////////////
// <copyright file="SqliteSchemaExportTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using NUnit.Framework;

/// <summary>
/// Verifies that exported SQLite schemas can be applied to another database.
/// </summary>
[TestFixture]
internal sealed class SqliteSchemaExportTests
{
	/// <summary>
	/// Text and composite primary keys are executable and remain primary keys.
	/// </summary>
	/// <param name="columns">The source schema definitions.</param>
	/// <param name="keyColumns">The expected primary key columns.</param>
	/// <param name="constraint">The expected table constraint.</param>
	[TestCase(
		"code VARCHAR(20) NOT NULL PRIMARY KEY",
		"code",
		"PRIMARY KEY (\"code\")",
		TestName = "ExportPreservesTextPrimaryKey")]
	[TestCase(
		"tenant INTEGER NOT NULL, code TEXT NOT NULL, " +
		"PRIMARY KEY (tenant, code)",
		"tenant,code",
		"PRIMARY KEY (\"tenant\", \"code\")",
		TestName = "ExportPreservesCompositePrimaryKey")]
	public void ExportPreservesPrimaryKey(
		string columns, string keyColumns, string constraint)
	{
		string databaseFile = Path.GetTempFileName();
		string schemaFile = databaseFile + ".sql";
		try
		{
			CreateSourceTable(databaseFile, columns);

			bool exported =
				DataDefinition.ExportSchema(databaseFile, schemaFile);

			Assert.That(exported, Is.True);

			string sql = File.ReadAllText(schemaFile);
			using SQLiteConnection destination = new("Data Source=:memory:");
			destination.Open();
#pragma warning disable CA2100 // Replay DDL from the test fixture.
			using SQLiteCommand command = new(sql, destination);
#pragma warning restore CA2100
			command.ExecuteNonQuery();

			command.CommandText =
				"SELECT name FROM pragma_table_info('Entries') " +
				"WHERE pk > 0 ORDER BY pk";
			using SQLiteDataReader reader = command.ExecuteReader();
			List<string> actualColumns = [];
			while (reader.Read())
			{
				string name = reader.GetString(0);
				actualColumns.Add(name);
			}

			string actual = string.Join(",", actualColumns);

			Assert.That(actual, Is.EqualTo(keyColumns));
			Assert.That(sql, Does.Contain(constraint));
		}
		finally
		{
			File.Delete(schemaFile);
			File.Delete(databaseFile);
		}
	}

	private static void CreateSourceTable(string databaseFile, string columns)
	{
		string connectionString =
			"Data Source=" + databaseFile + ";Pooling=False";
		using SQLiteConnection source = new(connectionString);
		source.Open();
#pragma warning disable CA2100 // Definitions are fixed test inputs.
		using SQLiteCommand command = new(
			"CREATE TABLE Entries (" + columns + ")", source);
#pragma warning restore CA2100
		command.ExecuteNonQuery();
	}
}
