//////////////////////////////////////////////////////////////////////////////
// <copyright file="CaseInsensitiveSqlWriter.cs" company="Digital Zen Works">
// Copyright © 2006 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.Database.ToolKit.Tests;

using System;

/// <summary>
/// Applies a case-insensitive collation to VARCHAR columns in writer tests.
/// </summary>
internal sealed class CaseInsensitiveSqlWriter : SqlWriter
{
	/// <inheritdoc/>
	protected override string GetColumnSql(
		Column column, bool isLast, bool useInlinePrimaryKey)
	{
		string sql = base.GetColumnSql(column, isLast, useInlinePrimaryKey);
		return sql.Replace(
			"VARCHAR(20)", "VARCHAR(20) COLLATE NOCASE", StringComparison.Ordinal);
	}
}
