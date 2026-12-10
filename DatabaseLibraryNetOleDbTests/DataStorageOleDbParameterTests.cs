//////////////////////////////////////////////////////////////////////////////
// <copyright file="DataStorageOleDbParameterTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.OleDb.Tests;

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.IO;
using System.Runtime.Versioning;
using NUnit.Framework;

/// <summary>
/// Verifies Access parameter binding through DataStorageOleDb.
/// </summary>
[TestFixture]
internal sealed class DataStorageOleDbParameterTests
{
	/// <summary>
	/// Access binds question-mark placeholders in supplied iteration order,
	/// not parameter-name order; names are deliberately unrelated to columns.
	/// </summary>
	[SupportedOSPlatform("windows")]
	[Test]
	public void AccessBindsMultipleParametersByPosition()
	{
		string directory = Path.Combine(
			Path.GetTempPath(), "ParameterTests-" + Guid.NewGuid());
		Directory.CreateDirectory(directory);
		try
		{
			string file = Path.Combine(directory, "parameters.accdb");
			Assert.That(OleDbHelper.CreateAccessDatabaseFile(file), Is.True);
			using DataStorageOleDb database = new(
				OleDbHelper.BuildConnectionString(file));
			Assert.That(
				database.ExecuteNonQuery(
					"CREATE TABLE ParameterChecks " +
					"(firstValue TEXT(100), secondValue TEXT(100))"),
				Is.True);
			OrderedDictionary<string, object> values = new()
			{
				{ "zFirst", "O'Brien'; DROP TABLE ParameterChecks; --" },
				{ "aSecond", "' OR 1=1 --" },
			};
			Assert.That(
				database.ExecuteNonQuery(
					"INSERT INTO ParameterChecks VALUES (?, ?)",
					values),
				Is.True);

			DataRow row = database.GetDataRow(
				"SELECT firstValue, secondValue FROM ParameterChecks " +
				"WHERE firstValue = ? AND secondValue = ?",
				values);
			Assert.That(row, Is.Not.Null);
			Assert.That(row["firstValue"], Is.EqualTo(values["zFirst"]));
			Assert.That(row["secondValue"], Is.EqualTo(values["aSecond"]));

			using OleDbCommand command = new();
			OrderedDictionary<string, object> nullValues = new()
			{
				{ "missing", null },
				{ "number", 7 },
			};
			DataStorageOleDb.AddParameters(command, nullValues);
			Assert.That(command.Parameters[0].Value, Is.EqualTo(DBNull.Value));
			Assert.That(command.Parameters[1].Value, Is.EqualTo(7));
		}
		finally
		{
			Directory.Delete(directory, true);
		}
	}
}
