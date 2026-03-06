namespace SqliteDiff.Models;

public sealed class DiffAnalysisResult
{
    public required List<TableDiffResult> Tables { get; init; }
}

public sealed class TableDiffResult
{
    public required string TableName { get; init; }
    public required bool HasDifference { get; init; }
    public required List<string> LeftColumns { get; init; }
    public required List<string> RightColumns { get; init; }
    public required List<DiffRowResult> Rows { get; init; }
}

public sealed class DiffRowResult
{
    public required string Key { get; init; }
    public required Dictionary<string, string> LeftValues { get; init; }
    public required Dictionary<string, string> RightValues { get; init; }
    public required Dictionary<string, bool> LeftDiffFlags { get; init; }
    public required Dictionary<string, bool> RightDiffFlags { get; init; }
    public required bool IsDifferent { get; init; }
}
