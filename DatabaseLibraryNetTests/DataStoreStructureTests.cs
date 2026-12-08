//////////////////////////////////////////////////////////////////////////////
// <copyright file="DataStoreStructureTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// DataStoreStructure tests class.
/// </summary>
[TestFixture]
internal sealed class DataStoreStructureTests : BaseTestsSupport
{
	/// <summary>
	/// Schema reading preserves the decimal declaration of monetary data.
	/// </summary>
	[Test]
	public void PriceRetainsDecimalType()
	{
		using DataStoreStructure schema =
			new(DatabaseType.SQLite, DataSource);
		Table table = schema.GetTable("Orders");

		Assert.That(
			table.Columns["price"].ColumnType,
			Is.EqualTo(ColumnType.Decimal));
	}

	/// <summary>
	/// Export schema test.
	/// </summary>
	[Test]
	public void ExportSchema()
	{
		string schemaFile = DataSource + ".sql";

		bool result =
			DataDefinition.ExportSchema(DataSource, schemaFile);

		Assert.That(result, Is.True);

		string compareSqlFile = GetTestSqlFile();
		string compareText = File.ReadAllText(compareSqlFile);

		string text = File.ReadAllText(schemaFile);
		Assert.That(text, Is.EqualTo(compareText));
	}

	/// <summary>
	/// Foreign keys are still returned after an earlier schema read has
	/// closed the connection.
	/// </summary>
	/// <param name="readTableNamesFirst">
	/// Whether the earlier read is TableNames rather than GetConstraints.
	/// </param>
	[TestCase(true, TestName = "GetConstraintsAfterTableNamesKeepsForeignKeys")]
	[TestCase(false, TestName = "RepeatedGetConstraintsKeepsForeignKeys")]
	public void GetConstraintsAfterSchemaRead(bool readTableNamesFirst)
	{
		string tableName = "Sections";

		using DataStoreStructure schema =
			new(DatabaseType.SQLite, DataSource);

		if (readTableNamesFirst)
		{
			using DataTable tableNames = schema.TableNames;
		}
		else
		{
			using DataTable firstRead = schema.GetConstraints(tableName);
		}

		using DataTable constraints = schema.GetConstraints(tableName);

		Assert.That(constraints.Rows.Count, Is.EqualTo(3));
	}

	/// <summary>
	/// Column metadata passes flags and length to GetColumnType in the
	/// order its signature declares.
	/// </summary>
	[Test]
	public void FormatColumnPassesFlagsAndLengthInOrder()
	{
		const int flags = 234;
		const int length = 50;

		using DataTable metadata = new();
		metadata.Locale = CultureInfo.InvariantCulture;
		metadata.Columns.Add("COLUMN_NAME");
		metadata.Columns.Add("DATA_TYPE");
		metadata.Columns.Add("COLUMN_FLAGS");
		metadata.Columns.Add("CHARACTER_MAXIMUM_LENGTH");
		metadata.Columns.Add("IS_NULLABLE");
		metadata.Columns.Add("COLUMN_HASDEFAULT");
		metadata.Columns.Add("COLUMN_DEFAULT");
		metadata.Columns.Add("ORDINAL_POSITION");
		DataRow row = metadata.Rows.Add(
			"notes", "130", flags, length, "True", "False", null, 1);

		using ColumnTypeArgumentRecorder schema =
			new(DatabaseType.SQLite, DataSource);
		Column column = schema.FormatColumnFromDataRow(row);

		using (Assert.EnterMultipleScope())
		{
			Assert.That(column.Length, Is.EqualTo(length));
			Assert.That(schema.ReceivedFlags, Is.EqualTo(flags));
			Assert.That(schema.ReceivedLength, Is.EqualTo(length));
		}
	}

	/// <summary>
	/// Get constaints test.
	/// </summary>
	[Test]
	public void GetConstraints()
	{
		string tableName = "Sections";

		using DataStoreStructure schema =
			new(DatabaseType.SQLite, DataSource);

		DataTable constraints =
			schema.GetConstraints(tableName);

		int count = constraints.Rows.Count;

		Assert.That(count, Is.EqualTo(3));

		bool exists = constraints.Columns.Contains("ConstraintName");
		Assert.That(exists, Is.True);

		exists = constraints.Columns.Contains("TableName");
		Assert.That(exists, Is.True);

		exists = constraints.Columns.Contains("ColumnName");
		Assert.That(exists, Is.True);

		IEnumerable<DataRow> dataRows = constraints.Rows.Cast<DataRow>();
		IEnumerable<string> constraintNameStrings =
			dataRows.Select(row => row["ConstraintName"]?.ToString());
		IEnumerable<string> nonEmptyConstraintNames =
			constraintNameStrings.Where(
				name => !string.IsNullOrEmpty(name));
		List<string> constraintNames = [.. nonEmptyConstraintNames];

		// SQLite names foreign key constraints as FK_<table>_<n>_<m>
		Assert.That(constraintNames, Contains.Item("FK_Sections_0_0"));
		Assert.That(constraintNames, Contains.Item("FK_Sections_1_0"));

#if NOT_SQLITE
		bool hasPrimaryKeyLikeConstraint = constraintNames.Any(
			name => name.StartsWith("Index_", StringComparison.Ordinal));
		Assert.That(hasPrimaryKeyLikeConstraint, Is.True);

		bool hasCategoriesConstraint =
			constraintNames.Any(name => name.Contains(
				"Categories", StringComparison.Ordinal));
		Assert.That(hasCategoriesConstraint, Is.True);
#endif

		foreach (DataRow row in constraints.Rows)
		{
			tableName = row["TableName"]?.ToString();
			Assert.That(tableName, Is.EqualTo("Sections"));
		}
	}

	/// <summary>
	/// A table with outgoing and incoming references returns only its own keys.
	/// </summary>
	[Test]
	public void OwnedForeignKeysExcludeIncomingReferences()
	{
		using DataStoreStructure schema = new(DatabaseType.SQLite, DataSource);
		Collection<ForeignKey> keys =
			schema.GetForeignKeysOwnedByTable("Sections");

		string[] expectedTables = ["Categories", "Makers"];
		string[] expectedColumns = ["categoryId", "makerId"];
		Assert.That(keys.Count, Is.EqualTo(2));
		Assert.That(
			keys.Select(key => key.ReferencedTable),
			Is.EquivalentTo(expectedTables));
		Assert.That(
			keys.Select(key => key.ReferencingColumn),
			Is.EquivalentTo(expectedColumns));
		foreach (ForeignKey key in keys)
		{
			Assert.That(key.Name, Is.Not.Empty);
			Assert.That(key.ReferencingTable, Is.EqualTo("Sections"));
			Assert.That(key.ReferencedColumn, Is.EqualTo("id"));
			Assert.That(
				key.OnDeleteAction, Is.EqualTo(ConstraintAction.SetNull));
			Assert.That(
				key.OnUpdateAction, Is.EqualTo(ConstraintAction.Cascade));
		}
	}

	/// <summary>
	/// Being referenced by other tables does not imply ownership of a key.
	/// </summary>
	[Test]
	public void OwnedForeignKeysReturnEmptyForReferencedOnlyTable()
	{
		using DataStoreStructure schema = new(DatabaseType.SQLite, DataSource);

		Assert.That(schema.GetForeignKeysOwnedByTable("Makers"), Is.Empty);
	}

	/// <summary>
	/// A self-reference is owned by the table and is returned exactly once.
	/// </summary>
	[Test]
	public void OwnedForeignKeysIncludeSelfReferenceOnce()
	{
		using DataStoreStructure schema = new(DatabaseType.SQLite, DataSource);
		Collection<ForeignKey> keys =
			schema.GetForeignKeysOwnedByTable("Categories");

		Assert.That(keys.Count, Is.EqualTo(1));
		Assert.That(keys[0].ReferencingTable, Is.EqualTo("Categories"));
		Assert.That(keys[0].ReferencingColumn, Is.EqualTo("parentId"));
		Assert.That(keys[0].ReferencedTable, Is.EqualTo("Categories"));
		Assert.That(keys[0].ReferencedColumn, Is.EqualTo("id"));
	}

	/// <summary>
	/// Queries return independent collections, without accumulating results.
	/// </summary>
	[Test]
	public void OwnedForeignKeysReturnIndependentCollections()
	{
		using DataStoreStructure schema = new(DatabaseType.SQLite, DataSource);
		Collection<ForeignKey> first =
			schema.GetForeignKeysOwnedByTable("Sections");
		Collection<ForeignKey> second =
			schema.GetForeignKeysOwnedByTable("Sections");

		Assert.That(second, Is.Not.SameAs(first));
		first.Clear();
		Assert.That(second.Count, Is.EqualTo(2));
	}

	/// <summary>
	/// Get relationships test.
	/// </summary>
#pragma warning disable CS0618 // Verify the legacy relationship query.
	[Test]
	public void GetRelationships()
	{
		const string dependentTableName = "Sections";

		using DataStoreStructure schema =
			new(DatabaseType.SQLite, DataSource);

		Collection<Relationship> relationships =
			schema.GetRelationships(dependentTableName, null);

		int count = relationships.Count;

		Assert.That(count, Is.EqualTo(2));

		Relationship relationship = relationships[0];

		string name = relationship.ParentTable;
		Assert.That(name, Is.EqualTo("Sections"));

		name = relationship.ChildTable;
		Assert.That(name, Is.EqualTo("Makers"));

		Assert.That(relationship.ReferencingTable, Is.EqualTo("Sections"));
		Assert.That(relationship.ReferencingColumn, Is.EqualTo("makerId"));
		Assert.That(relationship.ReferencedTable, Is.EqualTo("Makers"));
		Assert.That(relationship.ReferencedColumn, Is.EqualTo("id"));
	}
#pragma warning restore CS0618

	/// <summary>
	/// Get schema test.
	/// </summary>
	[Test]
	public void GetSchema()
	{
		using DataStoreStructure schema =
			new(DatabaseType.SQLite, DataSource);

		Collection<Table> tables = schema.GetSchema();

		int count = tables.Count;
		Assert.That(count, Is.EqualTo(8));

		foreach (Table table in tables)
		{
			Assert.That(table.Name, Is.AnyOf(
				"Addresses",
				"Categories",
				"Contacts",
				"Makers",
				"Orders",
				"Products",
				"Sections",
				"Series"));
		}

		Table tableItem = tables[0];
		Assert.That(tableItem.Name, Is.EqualTo("Addresses"));

		count = tableItem.ForeignKeys.Count;
		Assert.That(count, Is.Zero);

		tableItem = tables[6];
		Assert.That(tableItem.Name, Is.EqualTo("Products"));

		count = tableItem.ForeignKeys.Count;
		Assert.That(count, Is.EqualTo(3));

		foreach (ForeignKey foreignKey in tableItem.ForeignKeys)
		{
			Assert.That(foreignKey.ReferencingTable, Is.EqualTo("Products"));
			Assert.That(foreignKey.ReferencedColumn, Is.EqualTo("id"));
			Assert.That(
				foreignKey.ReferencingColumn,
				Is.AnyOf("makerId", "sectionId", "seriesId"));
		}
	}

	/// <summary>
	/// GetTableColumns test.
	/// </summary>
	[Test]
	public void GetTableColumns()
	{
		const string tableName = "Addresses";

		using DataStoreStructure schema =
			new(DatabaseType.SQLite, DataSource);

		DataTable table = schema.GetTableColumns(tableName);

		Assert.That(table, Is.Not.Null);

		string name = table.TableName;
		Assert.That(name, Is.EqualTo("Columns"));
	}

	/// <summary>
	/// Import schema test.
	/// </summary>
	[Test]
	public void ImportSchema()
	{
		string sqlFile = GetTestSqlFile();

		string newDataSource = GetTestDatabasePath();

		SQLiteConnection.CreateFile(newDataSource);

		bool result =
			DataDefinition.ImportSchema(sqlFile, newDataSource);

		Assert.That(result, Is.True);
	}

	/// <summary>
	/// Order table test.
	/// </summary>
	[Test]
	public void OrderTables()
	{
		Collection<Table> tables = DataDefinition.GetSchema(DataSource);

		Collection<Table> orderedList = DataDefinition.OrderTables(tables);

		Table table = orderedList[0];
		string tableName = table.Name;
		Assert.That(tableName, Is.EqualTo("Addresses"));

		table = orderedList[1];
		tableName = table.Name;
		Assert.That(tableName, Is.EqualTo("Categories"));

		table = orderedList[2];
		tableName = table.Name;
		Assert.That(tableName, Is.EqualTo("Contacts"));

		table = orderedList[3];
		tableName = table.Name;
		Assert.That(tableName, Is.EqualTo("Makers"));

		table = orderedList[4];
		tableName = table.Name;
		Assert.That(tableName, Is.EqualTo("Sections"));

		table = orderedList[5];
		tableName = table.Name;
		Assert.That(tableName, Is.EqualTo("Series"));

		table = orderedList[6];
		tableName = table.Name;
		Assert.That(tableName, Is.EqualTo("Products"));
	}

	/// <summary>
	/// Records the flags and length passed to GetColumnType.
	/// </summary>
	private sealed class ColumnTypeArgumentRecorder(
		DatabaseType databaseType, string dataSource)
		: DataStoreStructure(databaseType, dataSource)
	{
		/// <summary>
		/// Gets the flags received by the last GetColumnType call.
		/// </summary>
		public int ReceivedFlags { get; private set; }

		/// <summary>
		/// Gets the length received by the last GetColumnType call.
		/// </summary>
		public int ReceivedLength { get; private set; }

		/// <inheritdoc/>
		protected override ColumnType GetColumnType(
			string dataType, int flags, int length)
		{
			ReceivedFlags = flags;
			ReceivedLength = length;

			return base.GetColumnType(dataType, flags, length);
		}
	}
}
