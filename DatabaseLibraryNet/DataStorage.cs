//////////////////////////////////////////////////////////////////////////////
// <copyright file="DataStorage.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Configuration;
using System.Data;
using System.Data.Common;
using System.Data.SQLite;
using System.Globalization;
using System.Reflection;
using DigitalZenWorks.Common.Utilities;
using global::Common.Logging;
using Microsoft.Data.SqlClient;
using MySql.Data.MySqlClient;

/// Class <c>DataStorage.</c>
/// <summary>
/// Class for Generic database access independent of the underlying
/// transport.
/// </summary>
/// <remarks>SQL command text must be trusted application code. Pass external
/// data separately through parameterized overloads; these APIs do not validate
/// or sanitize SQL. Parameters bind values, not identifiers or SQL fragments.
/// </remarks>
public class DataStorage : IDataStorage
{
	/// <summary>
	/// Diagnostics object.
	/// </summary>
	private static readonly ILog Log = LogManager.GetLogger(
		System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

	/// <summary>
	/// databaseType.
	/// </summary>
	private readonly DatabaseType databaseType = DatabaseType.Unknown;

	/// <summary>
	/// The actual connection string used to connect to the database.
	/// </summary>
	private string connectionText = string.Empty;

	private DbDataAdapter dataAdapter;

	private MySqlConnection mySqlConnection;

	private SQLiteConnection sqliteConnection;

	/// <summary>
	/// transaction object.
	/// </summary>
	private DbTransaction databaseTransaction;

	/// <summary>
	/// Whether a failed transaction still requires an explicit reset.
	/// </summary>
	private bool transactionFailed;

	/// <summary>
	/// Initializes a new instance of the <see cref="DataStorage"/> class.
	/// </summary>
	public DataStorage()
	{
		if (ConfigurationManager.ConnectionStrings?.Count > 0)
		{
			connectionText =
				ConfigurationManager.ConnectionStrings[0].ConnectionString;
		}
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="DataStorage"/> class.
	/// </summary>
	/// <param name="connectionString">The connection string.</param>
	public DataStorage(string connectionString)
	{
		connectionText = connectionString;
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="DataStorage"/> class.
	/// </summary>
	/// <param name="databaseType">The database type.</param>
	/// <param name="connectionString">The connection string.</param>
	public DataStorage(DatabaseType databaseType, string connectionString)
	{
		this.databaseType = databaseType;
		connectionText = connectionString;
	}

	/// <summary>
	/// Gets the database command object.
	/// </summary>
	/// <value>The database command object.</value>
	public virtual DbCommand Command
	{
		get
		{
			DbCommand command = null;

			switch (databaseType)
			{
				case DatabaseType.MySql:
					command = new MySqlCommand();
					break;
				case DatabaseType.SQLite:
					command = new SQLiteCommand();
					break;
				case DatabaseType.SqlServer:
					command = new SqlCommand();
					break;
				case DatabaseType.Oracle:
				case DatabaseType.Unknown:
				default:
					break;
			}

			return command;
		}
	}

	/// <summary>
	/// Gets the database connection object.
	/// </summary>
	/// <value>
	/// The database connection object.
	/// </value>
	public DbConnection Connection { get; private set; }

	/// <summary>
	/// Gets or sets the connection text.
	/// </summary>
	public virtual string ConnectionText
	{
		get { return connectionText; }
		set { connectionText = value; }
	}

	/// <summary>
	/// Gets or sets the data adapter object.
	/// </summary>
	public virtual DbDataAdapter DataAdapter
	{
		get
		{
			switch (databaseType)
			{
				case DatabaseType.MySql:
					dataAdapter = new MySqlDataAdapter();
					break;
				case DatabaseType.SQLite:
					dataAdapter = new SQLiteDataAdapter();
					break;
				case DatabaseType.SqlServer:
					dataAdapter = new SqlDataAdapter();
					break;
				case DatabaseType.Oracle:
				case DatabaseType.Unknown:
				default:
					break;
			}

			return dataAdapter;
		}

		set
		{
			dataAdapter = value;
		}
	}

	/// <summary>
	/// Gets get the table schema information for the associated database.
	/// </summary>
	/// <value>
	/// Get the table schema information for the associated database.
	/// </value>
	public virtual DataTable SchemaTable
	{
		get
		{
			DataTable tables = null;

			bool returnCode = Initialize();

			if (returnCode == true)
			{
				tables = GetTables();
			}

			return tables;
		}
	}

	/// <summary>
	/// Gets or sets or set the time out value.
	/// </summary>
	/// <value>
	/// The time out value.
	/// </value>
	public int TimeOut { get; set; } = 30;

	/// <summary>
	/// Generates a database connection string for the specified database
	/// type and data source.
	/// </summary>
	/// <remarks>The returned connection string uses default credentials
	/// and settings. If an unsupported database type is specified, the
	/// method returns null.</remarks>
	/// <param name="databaseType">The type of database for which to
	/// generate the connection string. Supported values include MySql,
	/// OleDb, and SQLite.</param>
	/// <param name="dataSource">The data source identifier, such as a
	/// server name, file path, or connection endpoint, used to construct
	/// the connection string. Cannot be null.</param>
	/// <returns>A connection string formatted for the specified database
	/// type and data source. Returns null if the database type is not
	/// supported.</returns>
	public static string GetConnectionString(
		DatabaseType databaseType, string dataSource)
	{
		string connectionString = null;

		switch (databaseType)
		{
			case DatabaseType.MySql:
				connectionString = $"Server={dataSource};" +
					"Database=your_database;Uid=your_username;" +
					"Pwd=your_password;";
				break;
			case DatabaseType.SQLite:
				const string connectionBase = "Data Source={0};Version=3;" +
					"DateTimeFormat=InvariantCulture";
				connectionString = string.Format(
					CultureInfo.InvariantCulture,
					connectionBase,
					dataSource);
				break;
			case DatabaseType.SqlServer:
			case DatabaseType.Oracle:
			case DatabaseType.Unknown:
			default:
				break;
		}

		return connectionString;
	}

	/// <summary>
	/// Converts a data table to a list.
	/// </summary>
	/// <typeparam name="TItem">The type of item.</typeparam>
	/// <param name="dataTable">The data table to convert.</param>
	/// <returns>Returns a list of items from the data table.</returns>
	public Collection<TItem> ConvertDataTable<TItem>(DataTable dataTable)
	{
		Collection<TItem> list = [];

		if (dataTable != null)
		{
			foreach (DataRow row in dataTable.Rows)
			{
				TItem item = GetItem<TItem>(row);
				list.Add(item);
			}
		}

		return list;
	}

	/// <summary>
	/// Closes the database connection and object.
	/// </summary>
	public void Close()
	{
		Dispose(true);
	}

	/// <summary>
	/// Dispose.
	/// </summary>
	public void Dispose()
	{
		Dispose(true);
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// Shut down the database.
	/// </summary>
	public void Shutdown()
	{
		Close();

		// not unless we find it's really needed
		// System.GC.Collect();
	}

	/// <summary>
	/// This opens a connection and begins the transaction.
	/// </summary>
	/// <exception cref="InvalidOperationException">
	/// A transaction is already active. Commit, roll back, or close it
	/// first; nested transactions are not supported.
	/// </exception>
	public void BeginTransaction()
	{
		if (databaseTransaction != null)
		{
			throw new InvalidOperationException(
				"A transaction is already active. Commit, roll back, or " +
				"close it before beginning another.");
		}

		try
		{
			bool returnCode = Initialize();

			if (returnCode == true)
			{
				if (transactionFailed == true)
				{
					RollbackActiveTransaction();
				}

				databaseTransaction = Connection.BeginTransaction();
				transactionFailed = false;
			}
		}
		catch (Exception exception)
		{
			string message = Strings.Exception + exception;
			Log.Error(message);

			throw;
		}
	}

	/// <summary>
	/// This closes the transaction and its connection. Uncommitted work is
	/// rolled back.
	/// </summary>
	public void CloseTransaction()
	{
		if (databaseTransaction != null)
		{
			DbConnection transactionConnection =
				databaseTransaction.Connection;

			databaseTransaction.Dispose();
			databaseTransaction = null;

			transactionConnection?.Close();
		}
	}

	/// <summary>
	/// This commits the transaction.
	/// </summary>
	/// <exception cref="InvalidOperationException">
	/// The transaction failed and must be rolled back or restarted.
	/// </exception>
	public void CommitTransaction()
	{
		ThrowIfTransactionFailed();

		if (databaseTransaction != null)
		{
			databaseTransaction.Commit();
			databaseTransaction.Dispose();

			databaseTransaction = null;
		}
	}

	/// <summary>
	/// Rolls back the active transaction and resets any failure state.
	/// </summary>
	public void RollbackTransaction()
	{
		RollbackActiveTransaction();
		transactionFailed = false;
	}

	/// Method <c>CanQuery.</c>
	/// <summary>
	/// Checks to see if the database can return a valid query. Helper
	/// function for unit tests.
	/// </summary>
	/// <returns>true if connection is open, false otherwise.</returns>
	public bool CanQuery()
	{
		bool canQuery = false;

		DataTable tables = SchemaTable;

		if (tables?.Rows.Count > 0)
		{
			canQuery = true;
		}

		return canQuery;
	}

	/// Method <c>Delete.</c>
	/// <summary>
	/// Performs an SQL DELETE command.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <returns>Success / Failure.</returns>
	public bool Delete(string sql)
	{
		bool returnCode = ExecuteNonQuery(sql);

		return returnCode;
	}

	/// <summary>
	/// Prepares and executes a Non-Query DB Command.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <returns>A value indicating success or not.</returns>
	public bool ExecuteNonQuery(string sql)
	{
		return ExecuteNonQuery(sql, null);
	}

	/// <summary>
	/// Prepares and executes a Non-Query DB Command.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <param name="values">Parameter names and data values, separate from SQL.
	/// </param>
	/// <returns>A value indicating success or not.</returns>
	public bool ExecuteNonQuery(
		string sql, IDictionary<string, object> values)
	{
		bool returnCode = false;

		using (DbCommand command = GetCommandObject(sql, values))
		{
			if (command != null)
			{
				try
				{
					int rowsEffected = command.ExecuteNonQuery();

					returnCode = true;
				}
				catch (Exception exception)
				{
					AbortTransaction();

					Log.Error(exception.ToString());

					throw;
				}
			}

			if (databaseTransaction == null)
			{
				Close();
			}
		}

		return returnCode;
	}

	/// <summary>
	/// Execture a data reader.
	/// </summary>
	/// <remarks>Caller is responsible for disposing returned
	/// object. This overload has no parameter argument; use a parameterized
	/// operation when external values are involved.</remarks>
	/// <param name="statement">Trusted SQL command text.</param>
	/// <returns>A data reader.</returns>
	public DbDataReader ExecuteReader(string statement)
	{
		DbDataReader dbDataReader = null;

		using (DbCommand command = GetCommandObject(statement, null))
		{
			if (command != null)
			{
				try
				{
					dbDataReader = command.ExecuteReader();
				}
				catch (Exception exception)
				{
					AbortTransaction();

					Log.Error(exception.ToString());

					throw;
				}
			}
		}

		return dbDataReader;
	}

	/// Method <c>GetDataField.</c>
	/// <summary>
	/// Gets a single field from a row of data.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <returns>the field object.</returns>
	public object GetDataField(string sql)
	{
		object datafield = null;
		DataRow dataRowOut = GetDataRow(sql);

		if (dataRowOut != null)
		{
			datafield = dataRowOut.ItemArray[0];
		}

		return datafield;
	}

	/// Method <c>GetDataRow.</c>
	/// <summary>
	/// Gets a single row of data.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <returns>DataRow.</returns>
	public DataRow GetDataRow(string sql)
	{
		return GetDataRow(sql, null);
	}

	/// Method <c>GetDataRow.</c>
	/// <summary>
	/// Gets a single row of data.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <param name="values">Parameter names and data values, separate from SQL.
	/// </param>
	/// <returns>DataRow, null on failure.</returns>
	public DataRow GetDataRow(
		string sql, IDictionary<string, object> values)
	{
		DataRow row = null;

		DataTable dataTable = GetDataTable(sql, values);

		if (dataTable?.Rows.Count > 0)
		{
			row = dataTable.Rows[0];
		}

		return row;
	}

	/// <summary>
	/// Gets a DataSet based on the given query.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <returns>DataSet or null on failure.</returns>
	public DataSet GetDataSet(string sql)
	{
		return GetDataSet(sql, null);
	}

	/// <summary>
	/// Gets a DataSet based on the given query.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <param name="values">Parameter names and data values, separate from SQL.
	/// </param>
	/// <returns>DataSet or null on failure.</returns>
	public DataSet GetDataSet(
		string sql, IDictionary<string, object> values)
	{
		DataSet dataSet = null;

		try
		{
			dataSet = new DataSet();
			dataSet.Locale = CultureInfo.InvariantCulture;

			using DbCommand command = GetCommandObject(sql, values);

			if (command != null)
			{
				DbDataAdapter dataAdapter = DataAdapter;

				if (dataAdapter != null)
				{
					dataAdapter.SelectCommand = command;
					dataAdapter.Fill(dataSet);
				}

				Log.Info(
					CultureInfo.InvariantCulture,
					m => m("OK - getDataSet - Query: {0}", sql));
			}
		}
		catch (Exception exception)
		{
			AbortTransaction();

			string message = Strings.Exception + exception;
			Log.Error(message);

			message = Strings.Command + sql;
			Log.Error(message);

			if (transactionFailed == true ||
				exception is not NullReferenceException)
			{
				throw;
			}
		}
		finally
		{
			if (databaseTransaction == null)
			{
				Close();
			}
		}

		return dataSet;
	}

	/// <summary>
	/// GetDataTable.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <returns>number of records retrieved.</returns>
	public DataTable GetDataTable(string sql)
	{
		return GetDataTable(sql, null);
	}

	/// <summary>
	/// GetDataTable.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <param name="values">Parameter names and data values, separate from SQL.
	/// </param>
	/// <returns>DataTable or null on failure.</returns>
	public DataTable GetDataTable(
		string sql, IDictionary<string, object> values)
	{
		DataTable dataTable = null;

		using DataSet dataSet = GetDataSet(sql, values);

		if (dataSet?.Tables.Count > 0)
		{
			dataTable = dataSet.Tables[0];
		}

		return dataTable;
	}

	/// <summary>
	/// Get the last insert id.
	/// </summary>
	/// <returns>The last insert id.</returns>
	/// <exception cref="NotImplementedException">Throws a not implemented
	/// exception for databases that do not have this support.</exception>
	public int GetLastInsertId()
	{
		int lastId = -1;
		string statement = null;

		switch (databaseType)
		{
			case DatabaseType.OleDb:
			case DatabaseType.SqlServer:
				statement = "SELECT @@IDENTITY";
				break;
			case DatabaseType.SQLite:
				statement = "SELECT LAST_INSERT_ROWID()";
				break;
			case DatabaseType.Unknown:
				break;
			case DatabaseType.Oracle:
				break;
			case DatabaseType.MySql:
				break;
			default:
				throw new NotImplementedException();
		}

		if (statement != null)
		{
			lastId = ExecuteScalar(statement);
		}

		return lastId;
	}

	/// Method <c>Insert.</c>
	/// <summary>
	/// Performs an Sql UPDATE command.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <returns>object item.</returns>
	public int Insert(string sql)
	{
		return Insert(sql, null);
	}

	/// Method <c>Insert.</c>
	/// <summary>
	/// Performs an Sql UPDATE command.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <param name="values">Parameter names and data values, separate from SQL.
	/// </param>
	/// <returns>object item.</returns>
	public int Insert(string sql, IDictionary<string, object> values)
	{
		ThrowIfTransactionFailed();

		int returnCode;
		bool finishTransaction = false;

		try
		{
			if (databaseTransaction == null)
			{
				BeginTransaction();
				finishTransaction = true;
			}

			// execute non query
			bool result = ExecuteNonQuery(sql, values);

			if (result == false)
			{
				Log.Warn("ExecuteNonQuery returns false");
			}

			// get id of effected row
			returnCode = GetLastInsertId();

			if (finishTransaction == true)
			{
				CommitTransaction();
			}
		}
		catch (Exception exception)
		{
			AbortTransaction();

			// An implicit transaction belongs to this Insert call.
			if (finishTransaction == true && databaseTransaction == null)
			{
				transactionFailed = false;
			}

			string message = Strings.Exception + exception;
			Log.Error(message);

			message = Strings.Command + sql;
			Log.Error(message);

			throw;
		}

		return returnCode;
	}

	/// Method <c>IsConnected.</c>
	/// <summary>
	/// Checks to see if the database is open and connected. Helper function
	/// for unit tests.
	/// </summary>
	/// <returns>true if connection is open, false otherwise.</returns>
	public bool IsConnected()
	{
		bool connected = false;

		if ((Connection != null) &&
			(Connection.State == ConnectionState.Open))
		{
			connected = true;
		}

		return connected;
	}

	/// <summary>
	/// Opens the database.
	/// </summary>
	/// <returns>A values indicating success or not.</returns>
	public bool Open()
	{
		return Initialize();
	}

	/// Method <c>Update.</c>
	/// <summary>
	/// Performs an Sql UPDATE command.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <returns>A value indicating success or not.</returns>
	public bool Update(string sql)
	{
		return ExecuteNonQuery(sql, null);
	}

	/// Method <c>Update.</c>
	/// <summary>
	/// Performs an SQL UPDATE command.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <param name="values">Parameter names and data values, separate from SQL.
	/// </param>
	/// <returns>A value indicating success or not.</returns>
	public bool Update(string sql, IDictionary<string, object> values)
	{
		return ExecuteNonQuery(sql, values);
	}

	/// <summary>
	/// Adds command parameters from a name/value dictionary.
	/// </summary>
	/// <param name="command">The command that receives the parameters.</param>
	/// <param name="values">The parameter names and values to add.</param>
	/// <returns>The updated parameter collection.</returns>
	internal static DbParameterCollection AddParameters(
		DbCommand command, IDictionary<string, object> values)
	{
		DbParameterCollection parameters = command.Parameters;

		foreach (KeyValuePair<string, object> valuePair in values)
		{
			DbParameter parameter = command.CreateParameter();
			parameter.ParameterName = valuePair.Key;
			parameter.Value = valuePair.Value ?? DBNull.Value;
			parameters.Add(parameter);
		}

		return parameters;
	}

	/// <summary>
	/// Rolls back an active transaction after an operation fails.
	/// </summary>
	internal void AbortTransaction()
	{
		if (databaseTransaction != null && transactionFailed == false)
		{
			transactionFailed = true;

			try
			{
				RollbackActiveTransaction();
			}
			catch (Exception exception) when
			(
				exception is DbException or
				InvalidOperationException or ArgumentException
			)
			{
				// Preserve the error from the operation that failed.
				Log.Error(Strings.Exception + exception);
			}
		}
	}

	/// <summary>
	/// Dispose.
	/// </summary>
	/// <param name="disposing">Indicates whether it is
	/// currently disposing.</param>
	protected virtual void Dispose(bool disposing)
	{
		if (disposing)
		{
			dataAdapter?.Dispose();
			dataAdapter = null;

			if (mySqlConnection != null)
			{
				mySqlConnection.Close();
				mySqlConnection.Dispose();
				mySqlConnection = null;
			}

			if (sqliteConnection != null)
			{
				sqliteConnection.Close();
				sqliteConnection.Dispose();
				sqliteConnection = null;
			}

			databaseTransaction?.Dispose();
			databaseTransaction = null;
			Connection?.Dispose();
			Connection = null;
		}
	}

	/// <summary>
	/// Creates a configured command for the current connection and optional
	/// parameters.
	/// </summary>
	/// <param name="sql">Trusted SQL command text.</param>
	/// <param name="values">Parameter names and data values, separate from SQL.
	/// </param>
	/// <returns>The configured database command.</returns>
	protected virtual DbCommand GetCommandObject(
		string sql, IDictionary<string, object> values)
	{
		ThrowIfTransactionFailed();

		DbCommand command = null;

		try
		{
			bool returnCode = Initialize();

			if (returnCode == true)
			{
				command = Command;

				if (values != null)
				{
					switch (databaseType)
					{
						case DatabaseType.MySql:
						case DatabaseType.SQLite:
						case DatabaseType.SqlServer:
							AddParameters(command, values);
							break;
						case DatabaseType.Oracle:
						case DatabaseType.Unknown:
						default:
							break;
					}
				}

				command.Transaction = databaseTransaction;
				command.Connection = Connection;
				command.CommandText = sql;
				command.CommandTimeout = TimeOut;
			}
		}
		catch (Exception exception)
		{
			AbortTransaction();

			string message = Strings.Exception + exception;
			Log.Error(message);

			message = Strings.Command + sql;
			Log.Error(message);

			throw;
		}

		return command;
	}

	/// <summary>
	/// Gets the database connection object.
	/// </summary>
	/// <param name="databaseType">The database type.</param>
	/// <param name="connectionText">The connection text.</param>
	/// <returns>A DbConnection object or null.</returns>
	protected virtual DbConnection GetConnectionObject(
		DatabaseType databaseType, string connectionText)
	{
		DbConnection connection = null;

		switch (databaseType)
		{
			case DatabaseType.MySql:
				MySqlConnection mySqlConnection = new(connectionText);
				connection = mySqlConnection;
				break;
			case DatabaseType.SQLite:
				SQLiteConnection sqliteConnection = new(connectionText);
				connection = sqliteConnection;
				break;
			case DatabaseType.SqlServer:
				connection = new SqlConnection(connectionText);
				break;
			case DatabaseType.Oracle:
			case DatabaseType.Unknown:
			default:
				break;
		}

		return connection;
	}

	/// <summary>
	/// Gets the table schema information for the associated database.
	/// </summary>
	/// <returns>The table of tables.</returns>
	protected virtual DataTable GetTables()
	{
		DataTable tables = Connection.GetSchema("Tables");

		return tables;
	}

	/// <summary>
	/// Maps a data row to a new item instance by matching columns to
	/// properties.
	/// </summary>
	/// <typeparam name="TItem">The item type to create.</typeparam>
	/// <param name="dataRow">The data row containing the source values.</param>
	/// <returns>A populated item instance.</returns>
	private static TItem GetItem<TItem>(DataRow dataRow)
	{
		Type localType = typeof(TItem);
		TItem instance = Activator.CreateInstance<TItem>();

		foreach (DataColumn column in dataRow.Table.Columns)
		{
			if (dataRow[column.ColumnName] != DBNull.Value)
			{
				PropertyInfo[] properitiesDetails =
					localType.GetProperties();

				foreach (PropertyInfo propertyDetails in
					properitiesDetails)
				{
					string singularPascalCase =
						GetSingularPascalName(column.ColumnName);

					if (propertyDetails.Name.Equals(
						column.ColumnName,
						StringComparison.OrdinalIgnoreCase) ||
						propertyDetails.Name.Equals(
						singularPascalCase,
						StringComparison.OrdinalIgnoreCase))
					{
						if (!propertyDetails.PropertyType.Name.Equals(
							column.DataType.Name,
							StringComparison.Ordinal))
						{
							object columnValue = Convert.ChangeType(
								dataRow[column.ColumnName],
								propertyDetails.PropertyType,
								CultureInfo.InvariantCulture);

							propertyDetails.SetValue(
								instance, columnValue, null);
						}
						else
						{
							propertyDetails.SetValue(
								instance, dataRow[column.ColumnName]);
						}

						break;
					}
				}
			}
		}

		return instance;
	}

	/// <summary>
	/// Converts a database column name to the singular Pascal-case property
	/// name used by value objects.
	/// </summary>
	/// <param name="columnName">The database column name.</param>
	/// <returns>The Pascal-case property name.</returns>
	private static string GetSingularPascalName(string columnName)
	{
		string result = TextCase.ConvertToPascalCaseFromKnr(columnName);

		return result;
	}

	/// <summary>
	/// The first column of the first row in the result set,
	/// or a null reference if the result set is empty.
	/// </summary>
	private int ExecuteScalar(string sql)
	{
		int result = 0;

		using (DbCommand command = GetCommandObject(sql, null))
		{
			if (command != null)
			{
				object field;

				try
				{
					field = command.ExecuteScalar();
				}
				catch (Exception exception)
				{
					AbortTransaction();

					Log.Error(exception.ToString());

					throw;
				}

				if (field != null)
				{
					result = Convert.ToInt32(
						field, CultureInfo.InvariantCulture);
				}
			}

			if (databaseTransaction == null)
			{
				Close();
			}
		}

		return result;
	}

	/// <summary>
	/// Prepares all necessary class variables by various constructors.
	/// </summary>
	private bool Initialize(bool forceReset = false)
	{
		bool returnValue;

		try
		{
			if (forceReset == true)
			{
				if ((Connection != null) &&
					(Connection.State == ConnectionState.Open))
				{
					Connection.Dispose();
					Connection = null;
				}
			}

			Connection ??= GetConnectionObject(databaseType, connectionText);

			if (Connection != null)
			{
				switch (Connection.State)
				{
					case ConnectionState.Closed:
						Connection.Open();
						break;
					case ConnectionState.Broken:
						Connection.Close();
						Connection.Open();
						break;
					default:
						// Open, Connecting, Executing, Fetching — do nothing
						break;
				}
			}

			returnValue = true;
		}
		catch (Exception exception)
		{
			AbortTransaction();

			string message = Strings.Exception + exception;
			Log.Error(message);

			throw;
		}

		return returnValue;
	}

	private void RollbackActiveTransaction()
	{
		if (databaseTransaction != null)
		{
			try
			{
				databaseTransaction.Rollback();
			}
			finally
			{
				// A transaction whose rollback fails cannot be reused, so
				// always release it to allow a new transaction to begin.
				databaseTransaction.Dispose();
				databaseTransaction = null;
			}
		}
	}

	private void ThrowIfTransactionFailed()
	{
		if (transactionFailed == true)
		{
			throw new InvalidOperationException(
				"The transaction failed. Roll it back or start a new " +
				"transaction before continuing.");
		}
	}
}
