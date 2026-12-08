//////////////////////////////////////////////////////////////////////////////
// <copyright file="DatabaseConnectionTransactionTests.cs"
//     company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System.Data;
using System.Data.SQLite;
using System.IO;
using NUnit.Framework;

/// <summary>
/// Verifies transaction startup and completion through DatabaseConnection.
/// </summary>
[TestFixture]
internal sealed class DatabaseConnectionTransactionTests
{
	/// <summary>
	/// A new connection can start a transaction whose writes become visible
	/// to another connection only after commit.
	/// </summary>
	/// <param name="commit">Whether to commit or roll back the write.</param>
	/// <param name="expectedRows">Committed rows after the transaction.</param>
	[TestCase(true, 1L, TestName = "BeginTransactionAndCommitPersistsWrite")]
	[TestCase(false, 0L, TestName = "BeginTransactionAndRollbackDiscardsWrite")]
	public void BeginTransactionControlsWrite(bool commit, long expectedRows)
	{
		string databasePath = Path.GetTempFileName();
		try
		{
			string connectionString =
				"Data Source=" + databasePath + ";Pooling=False";
			using SQLiteConnection observer = new(connectionString);
			observer.Open();
			using SQLiteCommand command = observer.CreateCommand();
			command.CommandText = "CREATE TABLE Entries (id INTEGER NOT NULL)";
			command.ExecuteNonQuery();

			using DatabaseConnection database = new(connectionString);
			command.CommandText = "SELECT COUNT(*) FROM Entries";

			using IDbTransaction transaction = database.BeginTransaction();
			int affectedRows = database.Execute(
				"INSERT INTO Entries VALUES (1)", null, transaction);

			long rowsBeforeCompletion = (long)command.ExecuteScalar();

			if (commit == true)
			{
				transaction.Commit();
			}
			else
			{
				transaction.Rollback();
			}

			long rowsAfterCompletion = (long)command.ExecuteScalar();

			using (Assert.EnterMultipleScope())
			{
				Assert.That(affectedRows, Is.EqualTo(1));
				Assert.That(rowsBeforeCompletion, Is.Zero);
				Assert.That(rowsAfterCompletion, Is.EqualTo(expectedRows));
			}
		}
		finally
		{
			File.Delete(databasePath);
		}
	}
}
