//////////////////////////////////////////////////////////////////////////////
// <copyright file="DatabaseUtilitiesTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System.Data;
using System.Globalization;
using System.IO;
using NUnit.Framework;

/// <summary>
/// Verifies CSV export from DatabaseUtilities.
/// </summary>
[TestFixture]
internal sealed class DatabaseUtilitiesTests
{
	private static readonly string[] ExpectedQuotedLines =
	[
		"\"id\",\"label\"",
		"\"1\",\"He said \"\"hi\"\"\"",
		"\"2\",\"\"",
	];

	/// <summary>
	/// Every field, including the last, is enclosed in quotes, quotes
	/// inside a value are doubled, and fields are separated by a plain
	/// comma (RFC 4180).
	/// </summary>
	[Test]
	public void ExportDataTableToCsvQuotesEveryField()
	{
		using DataTable table = new();
		table.Locale = CultureInfo.InvariantCulture;
		table.Columns.Add("id");
		table.Columns.Add("label");
		table.Rows.Add("1", "He said \"hi\"");
		table.Rows.Add("2", null);

		string csvFile = Path.GetTempFileName();
		try
		{
			bool exported =
				DatabaseUtilities.ExportDataTableToCsv(table, csvFile);

			string[] lines = File.ReadAllLines(csvFile);

			using (Assert.EnterMultipleScope())
			{
				Assert.That(exported, Is.True);
				Assert.That(lines, Is.EqualTo(ExpectedQuotedLines));
			}
		}
		finally
		{
			File.Delete(csvFile);
		}
	}
}
