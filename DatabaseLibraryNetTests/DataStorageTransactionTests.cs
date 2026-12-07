//////////////////////////////////////////////////////////////////////////////
// <copyright file="DataStorageTransactionTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System;
using System.Data.SQLite;
using System.IO;
using NUnit.Framework;

/// <summary>
/// Verifies that transaction failures prevent partial writes.
/// </summary>
[TestFixture]
internal sealed class DataStorageTransactionTests
{
	/// <summary>
	/// A failed SELECT invalidates the transaction and prevents later writes
	/// from committing on their own.
	/// </summary>
	/// <param name="useInsert">
	/// Whether to use Insert for the later write.
	/// </param>
	[TestCase(false, TestName = "FailedSelectRejectsExecuteNonQuery")]
	[TestCase(true, TestName = "FailedSelectRejectsInsert")]
	public void FailedSelectPreventsPartialCommit(bool useInsert)
	{
		string databasePath = Path.GetTempFileName();
		try
		{
			string connectionString =
				"Data Source=" + databasePath + ";Pooling=False";
			using DataStorage database = new(
				DatabaseType.SQLite, connectionString);
			bool tableCreated = database.ExecuteNonQuery(
				"CREATE TABLE Entries (id INTEGER NOT NULL)");

			Assert.That(tableCreated, Is.True);

			database.BeginTransaction();
			bool firstWrite = database.ExecuteNonQuery(
				"INSERT INTO Entries VALUES (1)");

			Assert.That(firstWrite, Is.True);

			const string laterWrite = "INSERT INTO Entries VALUES (2)";
			Action write;

			if (useInsert)
			{
				write = () => database.Insert(laterWrite);
			}
			else
			{
				write = () => database.ExecuteNonQuery(laterWrite);
			}

			Exception selectError = CaptureTransactionError(
				() => database.GetDataSet("SELECT * FROM MissingTable"));
			Exception writeError = CaptureTransactionError(write);

			long committedRows = CountCommittedRows(connectionString);

			Exception commitError = CaptureTransactionError(
				database.CommitTransaction);

			using (Assert.EnterMultipleScope())
			{
				Assert.That(selectError, Is.TypeOf<SQLiteException>());
				Assert.That(
					writeError, Is.InstanceOf<InvalidOperationException>());
				Assert.That(
					committedRows,
					Is.Zero,
					"No writes should be visible to a separate connection.");
				Assert.That(
					commitError, Is.InstanceOf<InvalidOperationException>());
			}
		}
		finally
		{
			File.Delete(databasePath);
		}
	}

	/// <summary>
	/// A failed write or reader invalidates the transaction, so earlier
	/// writes cannot be committed.
	/// </summary>
	/// <param name="operation">
	/// The operation that fails inside the transaction.
	/// </param>
	[TestCase("ExecuteNonQuery", TestName = "FailedNonQueryPreventsCommit")]
	[TestCase("Update", TestName = "FailedUpdatePreventsCommit")]
	[TestCase("Insert", TestName = "FailedInsertPreventsCommit")]
	[TestCase("ExecuteReader", TestName = "FailedReaderPreventsCommit")]
	public void FailedOperationPreventsPartialCommit(string operation)
	{
		string databasePath = Path.GetTempFileName();
		try
		{
			string connectionString =
				"Data Source=" + databasePath + ";Pooling=False";
			using DataStorage database = new(
				DatabaseType.SQLite, connectionString);
			database.ExecuteNonQuery(
				"CREATE TABLE Entries (id INTEGER NOT NULL)");

			database.BeginTransaction();
			bool firstWrite = database.ExecuteNonQuery(
				"INSERT INTO Entries VALUES (1)");

			Assert.That(firstWrite, Is.True);

			const string failingWrite = "INSERT INTO Entries VALUES (NULL)";
			Action failing = operation switch
			{
				"ExecuteNonQuery" => () =>
					database.ExecuteNonQuery(failingWrite),
				"Update" => () =>
					database.Update("UPDATE Entries SET id = NULL"),
				"Insert" => () => database.Insert(failingWrite),
				_ => () => database.ExecuteReader(
					"SELECT * FROM MissingTable"),
			};

			Exception operationError = CaptureTransactionError(failing);
			Exception commitError = CaptureTransactionError(
				database.CommitTransaction);

			long committedRows = CountCommittedRows(connectionString);

			using (Assert.EnterMultipleScope())
			{
				Assert.That(operationError, Is.TypeOf<SQLiteException>());
				Assert.That(
					commitError, Is.InstanceOf<InvalidOperationException>());
				Assert.That(
					committedRows,
					Is.Zero,
					"The write before the failure must not be committed.");
			}
		}
		finally
		{
			File.Delete(databasePath);
		}
	}

	/// <summary>
	/// Explicitly resetting a failed transaction allows a new commit.
	/// </summary>
	/// <param name="resetWithRollback">
	/// Whether to reset with RollbackTransaction before the next write.
	/// </param>
	[TestCase(true, TestName = "RollbackResetsFailedTransaction")]
	[TestCase(false, TestName = "BeginResetsFailedTransaction")]
	public void ExplicitResetAllowsAnotherCommit(bool resetWithRollback)
	{
		string databasePath = Path.GetTempFileName();
		try
		{
			string connectionString =
				"Data Source=" + databasePath + ";Pooling=False";
			using DataStorage database = new(
				DatabaseType.SQLite, connectionString);
			database.ExecuteNonQuery(
				"CREATE TABLE Entries (id INTEGER NOT NULL)");
			database.BeginTransaction();
			database.ExecuteNonQuery("INSERT INTO Entries VALUES (1)");
			Assert.That(
				() => database.GetDataSet("SELECT * FROM MissingTable"),
				Throws.TypeOf<SQLiteException>());

			if (resetWithRollback)
			{
				database.RollbackTransaction();
				database.Insert("INSERT INTO Entries VALUES (2)");
			}
			else
			{
				database.BeginTransaction();
				database.ExecuteNonQuery("INSERT INTO Entries VALUES (2)");
				database.CommitTransaction();
			}

			long committedRows = CountCommittedRows(connectionString);

			Assert.That(committedRows, Is.EqualTo(1));
		}
		finally
		{
			File.Delete(databasePath);
		}
	}

	/// <summary>
	/// A rollback that throws still clears the transaction, so the instance
	/// can start and commit a new one.
	/// </summary>
	/// <param name="failDuringOperation">
	/// Whether the rollback fails while aborting a failed operation, rather
	/// than during an explicit RollbackTransaction call.
	/// </param>
	[TestCase(true, TestName = "FailedAbortRollbackAllowsNewTransaction")]
	[TestCase(false, TestName = "FailedExplicitRollbackAllowsNewTransaction")]
	public void FailedRollbackAllowsNewTransaction(bool failDuringOperation)
	{
		string databasePath = Path.GetTempFileName();
		try
		{
			string connectionString =
				"Data Source=" + databasePath + ";Pooling=False";
			using DataStorage database = new(
				DatabaseType.SQLite, connectionString);
			database.ExecuteNonQuery(
				"CREATE TABLE Entries (id INTEGER NOT NULL)");

			database.BeginTransaction();
			database.ExecuteNonQuery("INSERT INTO Entries VALUES (1)");

			// Losing the connection invalidates the transaction, so its
			// Rollback throws.
			database.Connection.Close();

			if (failDuringOperation)
			{
				Assert.That(
					() => database.GetDataSet("SELECT * FROM MissingTable"),
					Throws.TypeOf<SQLiteException>());

				database.RollbackTransaction();
			}
			else
			{
				Assert.That(
					database.RollbackTransaction, Throws.Exception);
			}

			database.BeginTransaction();
			database.ExecuteNonQuery("INSERT INTO Entries VALUES (2)");
			database.CommitTransaction();

			database.Insert("INSERT INTO Entries VALUES (3)");

			long committedRows = CountCommittedRows(connectionString);

			Assert.That(committedRows, Is.EqualTo(2));
		}
		finally
		{
			File.Delete(databasePath);
		}
	}

	/// <summary>
	/// Beginning a transaction while one is active throws and leaves the
	/// active transaction intact.
	/// </summary>
	[Test]
	public void NestedBeginTransactionThrows()
	{
		string databasePath = Path.GetTempFileName();
		try
		{
			string connectionString =
				"Data Source=" + databasePath + ";Pooling=False";
			using DataStorage database = new(
				DatabaseType.SQLite, connectionString);
			database.ExecuteNonQuery(
				"CREATE TABLE Entries (id INTEGER NOT NULL)");

			database.BeginTransaction();
			database.ExecuteNonQuery("INSERT INTO Entries VALUES (1)");

			Assert.That(
				database.BeginTransaction,
				Throws.InstanceOf<InvalidOperationException>());

			database.ExecuteNonQuery("INSERT INTO Entries VALUES (2)");
			database.CommitTransaction();

			long committedRows = CountCommittedRows(connectionString);

			Assert.That(committedRows, Is.EqualTo(2));
		}
		finally
		{
			File.Delete(databasePath);
		}
	}

	/// <summary>
	/// CloseTransaction discards uncommitted work and allows a new
	/// transaction to begin.
	/// </summary>
	[Test]
	public void CloseTransactionAllowsNewTransaction()
	{
		string databasePath = Path.GetTempFileName();
		try
		{
			string connectionString =
				"Data Source=" + databasePath + ";Pooling=False";
			using DataStorage database = new(
				DatabaseType.SQLite, connectionString);
			database.ExecuteNonQuery(
				"CREATE TABLE Entries (id INTEGER NOT NULL)");

			database.BeginTransaction();
			database.ExecuteNonQuery("INSERT INTO Entries VALUES (1)");
			database.CloseTransaction();

			database.BeginTransaction();
			database.ExecuteNonQuery("INSERT INTO Entries VALUES (2)");
			database.CommitTransaction();

			long committedRows = CountCommittedRows(connectionString);

			Assert.That(committedRows, Is.EqualTo(1));
		}
		finally
		{
			File.Delete(databasePath);
		}
	}

	private static Exception CaptureTransactionError(Action operation)
	{
		Exception error = null;
		try
		{
			operation();
		}
		catch (Exception exception) when
		(
			exception is SQLiteException or
			InvalidOperationException or ArgumentException
		)
		{
			error = exception;
		}

		return error;
	}

	private static long CountCommittedRows(string connectionString)
	{
		using SQLiteConnection connection = new(connectionString);
		connection.Open();
		using SQLiteCommand command = connection.CreateCommand();
		command.CommandText = "SELECT COUNT(*) FROM Entries";

		long count = (long)command.ExecuteScalar();

		return count;
	}
}
