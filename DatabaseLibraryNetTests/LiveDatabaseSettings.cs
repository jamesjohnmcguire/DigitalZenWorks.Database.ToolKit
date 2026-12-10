//////////////////////////////////////////////////////////////////////////////
// <copyright file="LiveDatabaseSettings.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System;
using NUnit.Framework;

/// <summary>
/// Reads the connection strings for live database server tests.
/// </summary>
/// <remarks>Each server engine has its own environment variable. When the
/// variable is unset or empty, the tests for that engine are ignored, so the
/// suite runs without any server.</remarks>
internal static class LiveDatabaseSettings
{
	/// <summary>
	/// The test category for live MySQL and MariaDB tests.
	/// </summary>
	public const string MySqlCategory = "MySql";

	/// <summary>
	/// The environment variable holding the MySQL connection string.
	/// </summary>
	public const string MySqlVariable = "DZW_TEST_MYSQL";

	/// <summary>
	/// Gets the connection string from an environment variable, or ignores
	/// the current test when it is not set.
	/// </summary>
	/// <param name="variableName">The environment variable name.</param>
	/// <returns>The connection string.</returns>
	public static string GetConnectionString(string variableName)
	{
		string connectionString =
			Environment.GetEnvironmentVariable(variableName);

		if (string.IsNullOrWhiteSpace(connectionString))
		{
			Assert.Ignore(
				"Set " + variableName + " to a connection string to run " +
				"live tests against that server.");
		}

		return connectionString;
	}
}
