//////////////////////////////////////////////////////////////////////////////
// <copyright file="DatabaseConnection.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

#nullable enable

namespace DigitalZenWorks.Database.ToolKit;

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using Dapper;
using Microsoft.Data.SqlClient;
using MySqlConnector;

/// <summary>
/// The database connection class.
/// </summary>
/// <remarks>SQL command text must be trusted application code. Pass external
/// data separately through parameterized overloads; these APIs do not validate
/// or sanitize SQL. Parameters bind values, not identifiers or SQL fragments.
/// </remarks>
public class DatabaseConnection : IDisposable
{
	private readonly string connectionString;
	private IDbConnection? connection;

	/// <summary>
	/// Initializes a new instance of the <see cref="DatabaseConnection"/>
	/// class.
	/// </summary>
	/// <param name="connectionString">The connection string
	/// to use.</param>
	public DatabaseConnection(string connectionString)
		: this(DatabaseType.SQLite, connectionString)
	{
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="DatabaseConnection"/>
	/// class.
	/// </summary>
	/// <param name="databaseType">The database type.</param>
	/// <param name="connectionString">The connection string
	/// to use.</param>
	public DatabaseConnection(
		DatabaseType databaseType, string connectionString)
	{
		this.connectionString = connectionString;
		connection = GetConnection(databaseType, connectionString);
	}

	/// <summary>
	/// Opens the connection if needed and begins a transaction.
	/// </summary>
	/// <returns>The transaction object, owned by the caller.</returns>
	/// <remarks>While the transaction is active, pass it to every command
	/// on this connection. MySQL (MySqlConnector) and SQL Server throw
	/// <see cref="InvalidOperationException"/> for a command that is not
	/// attached to the active transaction, so use the overloads that take a
	/// transaction argument. SQLite does not enforce this.</remarks>
	public IDbTransaction BeginTransaction()
	{
		IDbConnection databaseConnection = connection!;
		if (databaseConnection.State == ConnectionState.Closed)
		{
			databaseConnection.Open();
		}

		IDbTransaction transaction = databaseConnection.BeginTransaction();

		return transaction;
	}

	/// <summary>
	/// The dispose method.
	/// </summary>
	public void Dispose()
	{
		Dispose(true);
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// Execute a SQL statement.
	/// </summary>
	/// <param name="statement">Trusted SQL command text.</param>
	/// <param name="item">The parameter object holding data values.</param>
	/// <returns>A result indicator.</returns>
	/// <remarks>This overload runs outside any transaction. While a
	/// transaction from <see cref="BeginTransaction"/> is active, MySQL and
	/// SQL Server reject it with <see cref="InvalidOperationException"/>;
	/// use an overload that takes the transaction.</remarks>
	public int Execute(string statement, object? item)
	{
		int result = connection!.Execute(statement, item);

		return result;
	}

	/// <summary>
	/// Execute a SQL statement.
	/// </summary>
	/// <param name="statement">Trusted SQL command text.</param>
	/// <param name="parameter">The parameter object holding data values.
	/// </param>
	/// <param name="transaction">The database transaction.</param>
	/// <returns>A result indicator.</returns>
	public int Execute(
		string statement,
		object? parameter,
		IDbTransaction transaction)
	{
		int result = connection!.Execute(statement, parameter, transaction);

		return result;
	}

	/// <summary>
	/// Query SQL statment.
	/// </summary>
	/// <remarks>This overload has no parameter argument. Do not embed
	/// external values in the statement. It also runs outside any
	/// transaction. While a transaction from <see cref="BeginTransaction"/>
	/// is active, MySQL and SQL Server reject it with
	/// <see cref="InvalidOperationException"/>; use the overload that takes
	/// the transaction.</remarks>
	/// <typeparam name="T">The type of object to enumerate.</typeparam>
	/// <param name="statement">Trusted SQL command text.</param>
	/// <returns>A list of items.</returns>
	public IEnumerable<T> Query<T>(
		string statement)
	{
		IEnumerable<T> list = connection!.Query<T>(statement);

		return list;
	}

	/// <summary>
	/// Query SQL statement inside a transaction.
	/// </summary>
	/// <typeparam name="T">The type of object to enumerate.</typeparam>
	/// <param name="statement">Trusted SQL command text.</param>
	/// <param name="parameter">The parameter object holding data values.
	/// </param>
	/// <param name="transaction">The database transaction.</param>
	/// <returns>A list of items.</returns>
	public IEnumerable<T> Query<T>(
		string statement,
		object? parameter,
		IDbTransaction transaction)
	{
		IEnumerable<T> list =
			connection!.Query<T>(statement, parameter, transaction);

		return list;
	}

	/// <summary>
	/// Query for single or default from SQL statment.
	/// </summary>
	/// <typeparam name="T">The type of object to enumerate.</typeparam>
	/// <param name="statement">Trusted SQL command text.</param>
	/// <param name="parameter">The parameter object holding data values.
	/// </param>
	/// <returns>A list of items.</returns>
	/// <remarks>This overload runs outside any transaction. While a
	/// transaction from <see cref="BeginTransaction"/> is active, MySQL and
	/// SQL Server reject it with <see cref="InvalidOperationException"/>;
	/// use an overload that takes the transaction.</remarks>
	public T? QuerySingleOrDefault<T>(
		string statement,
		object? parameter)
	{
		T? item =
			connection!.QuerySingleOrDefault<T>(statement, parameter);

		return item;
	}

	/// <summary>
	/// Query for single or default from SQL statement inside a transaction.
	/// </summary>
	/// <typeparam name="T">The type of object to return.</typeparam>
	/// <param name="statement">Trusted SQL command text.</param>
	/// <param name="parameter">The parameter object holding data values.
	/// </param>
	/// <param name="transaction">The database transaction.</param>
	/// <returns>The item, or the default value when no row matches.
	/// </returns>
	public T? QuerySingleOrDefault<T>(
		string statement,
		object? parameter,
		IDbTransaction transaction)
	{
		T? item = connection!.QuerySingleOrDefault<T>(
			statement, parameter, transaction);

		return item;
	}

	/// <summary>
	/// Query for single from SQL statment.
	/// </summary>
	/// <typeparam name="T">The type of object to enumerate.</typeparam>
	/// <param name="statement">Trusted SQL command text.</param>
	/// <param name="parameter">The parameter object holding data values.
	/// </param>
	/// <param name="transaction">The database transaction.</param>
	/// <returns>An item.</returns>
	public T QuerySingle<T>(
		string statement,
		object? parameter,
		IDbTransaction transaction)
	{
		T item =
			connection!.QuerySingle<T>(statement, parameter, transaction);

		return item;
	}

	/// <summary>
	/// The dispose method.
	/// </summary>
	/// <param name="disposing">Indicates whether it is
	/// currently disposing.</param>
	protected virtual void Dispose(bool disposing)
	{
		if (disposing)
		{
			connection?.Dispose();
			connection = null;
		}
	}

	/// <summary>
	/// Creates and stores the provider-specific database connection.
	/// </summary>
	/// <param name="databaseType">The database provider type to create.</param>
	/// <param name="connectionString">The provider connection string.</param>
	/// <returns>The created connection, or null when the provider is not
	/// supported.</returns>
	private IDbConnection? GetConnection(
		DatabaseType databaseType, string connectionString)
	{
		switch (databaseType)
		{
			case DatabaseType.MySql:
				MySqlConnection mySqlConnection = new(connectionString);
				connection = mySqlConnection;
				break;
			case DatabaseType.SQLite:
				SQLiteConnection sqliteConnection = new(connectionString);
				connection = sqliteConnection;
				break;
			case DatabaseType.SqlServer:
				connection = new SqlConnection(connectionString);
				break;
			case DatabaseType.Oracle:
			case DatabaseType.Unknown:
			default:
				break;
		}

		return connection;
	}
}
