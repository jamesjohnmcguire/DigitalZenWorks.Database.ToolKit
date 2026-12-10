//////////////////////////////////////////////////////////////////////////////
// <copyright file="MySqlLiveTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;

/// <summary>
/// Runs library output against a live MySQL or MariaDB server.
/// </summary>
/// <remarks>Set the DZW_TEST_MYSQL environment variable to a connection
/// string. Without it, these tests are ignored. For a local server:
/// <code>
/// docker run -d --name dzw-toolkit-mysql -p 3307:3306
///     -e MYSQL_ROOT_PASSWORD=toolkit -e MYSQL_DATABASE=toolkit_test
///     mysql:8.4
/// DZW_TEST_MYSQL="Server=127.0.0.1;Port=3307;Database=toolkit_test;Uid=root;Pwd=toolkit"
/// dotnet test DatabaseLibraryNetTests --filter TestCategory=MySql
/// </code>
/// </remarks>
[TestFixture]
[Category(LiveDatabaseSettings.MySqlCategory)]
internal sealed class MySqlLiveTests
{
	private const string LookAlikes =
		"¥´Šʹʺʻʼˈˊ" +
		"ˋ˙̀́‘’‚′‵" +
		"₩∖❛❜﹨＇＼";

	/// <summary>
	/// Executing a MySQL text literal on the server returns the original
	/// text.
	/// </summary>
	/// <param name="value">The raw text to round-trip.</param>
	[TestCaseSource(nameof(TextValues))]
	public void TextLiteralRoundTrips(string value)
	{
		string connectionString = LiveDatabaseSettings.GetConnectionString(
			LiveDatabaseSettings.MySqlVariable);
		using DataStorage database = new(DatabaseType.MySql, connectionString);
		SqlWriterMySql writer = new();

		string sql = "SELECT " + writer.GetTextLiteral(value) + " AS value";
		object result = database.GetDataField(sql);

		Assert.That(result, Is.EqualTo(value));
	}

	private static IEnumerable<TestCaseData> TextValues()
	{
		yield return Named("O'Brien", "Apostrophe");
		yield return Named(@"a\b", "Backslash");
		yield return Named("\"quoted\"", "DoubleQuotes");
		yield return Named("back`tick", "Backtick");
		yield return Named("x'); DROP TABLE Records; --", "Injection");
		yield return Named("a\0b", "Nul");
		yield return Named("a\u001Ab", "Substitute");
		yield return Named("a\r\nb\tc", "LineBreaksAndTab");
		yield return Named("%_", "LikeWildcards");
		yield return Named("  日本語  ", "Unicode");
		yield return Named(LookAlikes, "AllLookAlikes");

		foreach (char character in LookAlikes)
		{
			int code = character;
			string name = "LookAlike_U" +
				code.ToString("X4", CultureInfo.InvariantCulture);
			StringBuilder value = new();
			value.Append('a').Append(character).Append('b');

			yield return Named(value.ToString(), name);
		}
	}

	private static TestCaseData Named(string value, string name)
	{
		TestCaseData data = new(value);
		data.SetName("TextLiteralRoundTrips_" + name);

		return data;
	}
}
