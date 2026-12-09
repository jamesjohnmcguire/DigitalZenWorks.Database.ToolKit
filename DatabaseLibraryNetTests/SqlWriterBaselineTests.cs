//////////////////////////////////////////////////////////////////////////////
// <copyright file="SqlWriterBaselineTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System.Collections.ObjectModel;
using System.IO;
using NUnit.Framework;

/// <summary>
/// Compares each SQL writer's full schema output for the Products fixture
/// with a stored baseline file.
/// </summary>
/// <remarks>The baselines record current output, including known deviations
/// from the SQL generation conventions. A change to a writer's output shows
/// up as a diff of its baseline file.</remarks>
[TestFixture]
internal sealed class SqlWriterBaselineTests : BaseTestsSupport
{
	/// <summary>
	/// The base writer's output matches the ANSI baseline.
	/// </summary>
	[Test]
	public void BaseWriterMatchesAnsiBaseline()
	{
		SqlWriter writer = new();

		string actual = GetCreateStatements(writer);
		string expected = ReadBaseline("Products.Ansi.Test.sql");

		Assert.That(actual, Is.EqualTo(expected));
	}

	/// <summary>
	/// The MySQL writer's output matches the MySQL baseline.
	/// </summary>
	[Test]
	public void MySqlWriterMatchesMySqlBaseline()
	{
		SqlWriter writer = new SqlWriterMySql();

		string actual = GetCreateStatements(writer);
		string expected = ReadBaseline("Products.MySql.Test.sql");

		Assert.That(actual, Is.EqualTo(expected));
	}

	private static string ReadBaseline(string fileName)
	{
		string resource =
			"DigitalZenWorks.Database.ToolKit.Tests." + fileName;
		string filePath = GetEmbeddedResourceFile(resource, "sql");

		try
		{
			string text = File.ReadAllText(filePath);

			return text;
		}
		finally
		{
			File.Delete(filePath);
		}
	}

	private string GetCreateStatements(SqlWriter writer)
	{
		using DataStoreStructure schema =
			new(DatabaseType.SQLite, DataSource);
		Collection<Table> tables = schema.GetSchema();
		tables = DataDefinition.OrderTables(tables);

		string statements = writer.GetTablesCreateStatements(tables);

		return statements;
	}
}
