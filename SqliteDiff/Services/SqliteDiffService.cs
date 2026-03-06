using System.Data.SQLite;
using SqliteDiff.Models;

namespace SqliteDiff.Services;

public sealed class SqliteDiffService
{
    private const string StatusColumnName = "状态";

    public DiffAnalysisResult Analyze(string leftDbPath, string rightDbPath)
    {
        using var leftConnection = new SQLiteConnection($"Data Source={leftDbPath}");
        using var rightConnection = new SQLiteConnection($"Data Source={rightDbPath}");

        leftConnection.Open();
        rightConnection.Open();

        var leftTables = GetUserTables(leftConnection);
        var rightTables = GetUserTables(rightConnection);

        var allTableNames = leftTables.Union(rightTables).OrderBy(name => name, StringComparer.OrdinalIgnoreCase);
        var tableResults = new List<TableDiffResult>();

        foreach (var tableName in allTableNames)
        {
            var existsInLeft = leftTables.Contains(tableName);
            var existsInRight = rightTables.Contains(tableName);

            if (!existsInLeft || !existsInRight)
            {
                tableResults.Add(new TableDiffResult
                {
                    TableName = tableName,
                    HasDifference = true,
                    LeftColumns = [StatusColumnName],
                    RightColumns = [StatusColumnName],
                    Rows =
                    [
                        new DiffRowResult
                        {
                            Key = "[TABLE]",
                            LeftValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                [StatusColumnName] = existsInLeft ? "存在" : "缺失"
                            },
                            RightValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                [StatusColumnName] = existsInRight ? "存在" : "缺失"
                            },
                            LeftDiffFlags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
                            {
                                [StatusColumnName] = true
                            },
                            RightDiffFlags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
                            {
                                [StatusColumnName] = true
                            },
                            IsDifferent = true
                        }
                    ]
                });

                continue;
            }

            var leftColumns = GetColumns(leftConnection, tableName);
            var rightColumns = GetColumns(rightConnection, tableName);

            var leftColumnNames = leftColumns.Select(column => column.Name).ToList();
            var rightColumnNames = rightColumns.Select(column => column.Name).ToList();

            var schemaDiff = !leftColumnNames.SequenceEqual(rightColumnNames, StringComparer.OrdinalIgnoreCase);
            var pkColumns = leftColumns.Where(column => column.PkOrder > 0).OrderBy(column => column.PkOrder).Select(column => column.Name).ToList();

            if (pkColumns.Count == 0)
            {
                pkColumns = rightColumns.Where(column => column.PkOrder > 0).OrderBy(column => column.PkOrder).Select(column => column.Name).ToList();
            }

            var leftRows = ReadTableRows(leftConnection, tableName, leftColumnNames, pkColumns);
            var rightRows = ReadTableRows(rightConnection, tableName, rightColumnNames, pkColumns);

            var allKeys = leftRows.Keys.Union(rightRows.Keys).OrderBy(key => key, StringComparer.Ordinal);
            var diffRows = new List<DiffRowResult>();

            foreach (var key in allKeys)
            {
                leftRows.TryGetValue(key, out var leftRow);
                rightRows.TryGetValue(key, out var rightRow);

                var leftValues = BuildSideValues(leftColumnNames, leftRow);
                var rightValues = BuildSideValues(rightColumnNames, rightRow);

                var leftDiffFlags = BuildDiffFlags(leftColumnNames, leftRow, rightRow, rightColumnNames);
                var rightDiffFlags = BuildDiffFlags(rightColumnNames, rightRow, leftRow, leftColumnNames);
                var isDifferent = leftDiffFlags.Values.Any(flag => flag) || rightDiffFlags.Values.Any(flag => flag);

                diffRows.Add(new DiffRowResult
                {
                    Key = key,
                    LeftValues = leftValues,
                    RightValues = rightValues,
                    LeftDiffFlags = leftDiffFlags,
                    RightDiffFlags = rightDiffFlags,
                    IsDifferent = isDifferent
                });
            }

            tableResults.Add(new TableDiffResult
            {
                TableName = tableName,
                HasDifference = schemaDiff || diffRows.Any(row => row.IsDifferent),
                LeftColumns = leftColumnNames,
                RightColumns = rightColumnNames,
                Rows = diffRows
            });
        }

        return new DiffAnalysisResult
        {
            Tables = tableResults
        };
    }

    private static HashSet<string> GetUserTables(SQLiteConnection connection)
    {
        const string sql = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name;";

        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;

        using var reader = cmd.ExecuteReader();
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        while (reader.Read())
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }

    private static List<TableColumn> GetColumns(SQLiteConnection connection, string tableName)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({QuoteIdentifier(tableName)});";

        using var reader = cmd.ExecuteReader();
        var columns = new List<TableColumn>();

        while (reader.Read())
        {
            columns.Add(new TableColumn(
                name: reader.GetString(1),
                pkOrder: reader.GetInt32(5)));
        }

        return columns;
    }

    private static Dictionary<string, Dictionary<string, string>> ReadTableRows(
        SQLiteConnection connection,
        string tableName,
        IReadOnlyList<string> columns,
        IReadOnlyList<string> pkColumns)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT rowid, * FROM {QuoteIdentifier(tableName)};";

        using var reader = cmd.ExecuteReader();
        var rows = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        while (reader.Read())
        {
            var rowData = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var index = 1; index < reader.FieldCount; index++)
            {
                rowData[reader.GetName(index)] = reader.IsDBNull(index) ? null : reader.GetValue(index);
            }

            var key = BuildRowKey(rowData, pkColumns, reader.GetInt64(0));
            key = EnsureUniqueKey(rows, key);

            var content = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var column in columns)
            {
                content[column] = FormatValue(GetDictionaryValue(rowData, column));
            }

            rows[key] = content;
        }

        return rows;
    }

    private static Dictionary<string, string> BuildSideValues(
        IReadOnlyList<string> columns,
        Dictionary<string, string>? row)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var column in columns)
        {
            values[column] = GetDictionaryValue(row, column) ?? string.Empty;
        }

        return values;
    }

    private static Dictionary<string, bool> BuildDiffFlags(
        IReadOnlyList<string> sideColumns,
        Dictionary<string, string>? sideRow,
        Dictionary<string, string>? otherRow,
        IReadOnlyList<string> otherColumns)
    {
        var flags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var otherColumnSet = new HashSet<string>(otherColumns, StringComparer.OrdinalIgnoreCase);

        foreach (var column in sideColumns)
        {
            if (!otherColumnSet.Contains(column))
            {
                flags[column] = true;
                continue;
            }

            var sideValue = GetDictionaryValue(sideRow, column) ?? string.Empty;
            var otherValue = GetDictionaryValue(otherRow, column) ?? string.Empty;
            flags[column] = !string.Equals(sideValue, otherValue, StringComparison.Ordinal);
        }

        return flags;
    }

    private static string BuildRowKey(Dictionary<string, object?> rowData, IReadOnlyList<string> pkColumns, long rowId)
    {
        if (pkColumns.Count == 0)
        {
            return $"rowid={rowId}";
        }

        return string.Join(
            "|",
            pkColumns.Select(column => $"{column}={FormatValue(GetDictionaryValue(rowData, column))}"));
    }

    private static string EnsureUniqueKey(Dictionary<string, Dictionary<string, string>> existingRows, string key)
    {
        if (!existingRows.ContainsKey(key))
        {
            return key;
        }

        var suffix = 2;
        var candidate = $"{key}#{suffix}";

        while (existingRows.ContainsKey(candidate))
        {
            suffix++;
            candidate = $"{key}#{suffix}";
        }

        return candidate;
    }

    private static string FormatValue(object? value)
    {
        if (value is null)
        {
            return "NULL";
        }

        return value switch
        {
            byte[] bytes => BitConverter.ToString(bytes).Replace("-", string.Empty),
            _ => value.ToString() ?? string.Empty
        };
    }

    private static string QuoteIdentifier(string identifier)
    {
        return $"\"{identifier.Replace("\"", "\"\"")}\"";
    }

    private static TValue? GetDictionaryValue<TValue>(Dictionary<string, TValue>? source, string key)
    {
        if (source is null)
        {
            return default;
        }

        return source.TryGetValue(key, out var value) ? value : default;
    }

    private sealed class TableColumn
    {
        public string Name { get; }
        public int PkOrder { get; }

        public TableColumn(string name, int pkOrder)
        {
            Name = name;
            PkOrder = pkOrder;
        }
    }
}
