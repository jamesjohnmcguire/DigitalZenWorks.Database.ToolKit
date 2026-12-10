//////////////////////////////////////////////////////////////////////////////
// <copyright file="LegacyApiCompatibilityTests.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System;
using System.Reflection;
using NUnit.Framework;

/// <summary>
/// Protects restored published signatures and their historical behavior.
/// </summary>
[TestFixture]
internal sealed class LegacyApiCompatibilityTests
{
	/// <summary>
	/// Legacy relationship operations remain available with migration advice.
	/// </summary>
	/// <param name="declaringType">The class declaring the legacy member.</param>
	/// <param name="methodName">The legacy method name.</param>
	/// <param name="replacement">The accessible replacement guidance.</param>
	[TestCase(
		typeof(DataStoreStructure),
		"GetForeignKeyRelationships",
		"ForeignKey.Create")]
	[TestCase(
		typeof(DataStoreStructure),
		"SetForeignKeys",
		"Table.ForeignKeys")]
	[TestCase(
		typeof(DataStoreStructure),
		"GetForeignKeyRelationship",
		"ForeignKey.Create")]
	[TestCase(
		typeof(DataStoreStructure),
		"GetRelationship",
		"GetForeignKey")]
	[TestCase(
		typeof(OleDbSchema),
		"GetRelationship",
		"GetForeignKey")]
	public void RelationshipMethodsRemainAvailableWithMigrationGuidance(
		Type declaringType, string methodName, string replacement)
	{
		BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
			BindingFlags.Static | BindingFlags.Instance |
			BindingFlags.DeclaredOnly;
		MethodInfo method = declaringType.GetMethod(methodName, flags);
		Assert.That(method, Is.Not.Null);
		ObsoleteAttribute obsolete =
			method.GetCustomAttribute<ObsoleteAttribute>();

		Assert.That(obsolete, Is.Not.Null);
		Assert.That(obsolete.IsError, Is.False);
		Assert.That(obsolete.Message, Does.Contain(replacement));
	}

	/// <summary>
	/// The restored property remains independent storage and does not change
	/// the column flags used by schema writers.
	/// </summary>
	[Test]
	public void PrimaryKeyPreservesLegacyStorageWithoutChangingColumnFlags()
	{
		Table table = SchemaFixtures.GetOrdersTable();
		SqlWriter writer = new();
		string originalSql = writer.GetTableCreateStatement(table);

#pragma warning disable CS0618 // Verify the retained published property.
		Assert.That(table.PrimaryKey, Is.Null);
		table.PrimaryKey = "productId";
		Assert.That(table.PrimaryKey, Is.EqualTo("productId"));
		Assert.That(table.Columns["id"].Primary, Is.True);
		Assert.That(table.Columns["productId"].Primary, Is.False);
		Assert.That(writer.GetTableCreateStatement(table), Is.EqualTo(originalSql));
		table.PrimaryKey = null;
		Assert.That(table.PrimaryKey, Is.Null);
#pragma warning restore CS0618

		PropertyInfo property = typeof(Table).GetProperty("PrimaryKey");
		Assert.That(property.GetMethod.IsPublic, Is.True);
		Assert.That(property.SetMethod.IsPublic, Is.True);
		ObsoleteAttribute obsolete =
			property.GetCustomAttribute<ObsoleteAttribute>();
		Assert.That(obsolete, Is.Not.Null);
		Assert.That(obsolete.IsError, Is.False);
		Assert.That(obsolete.Message, Does.Contain("Column.Primary"));
	}
}
