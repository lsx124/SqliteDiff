namespace SqliteDiff.Models;

public sealed class DiffAnalysisResult
{
    public List<TableDiffResult> Tables { get; set; } = new();
}

public sealed class TableDiffResult
{
    public string TableName { get; set; } = string.Empty;
    public bool HasDifference { get; set; }
    public List<string> LeftColumns { get; set; } = new();
    public List<string> RightColumns { get; set; } = new();
    public List<DiffRowResult> Rows { get; set; } = new();
}

public sealed class DiffRowResult
{
    public string Key { get; set; } = string.Empty;
    public Dictionary<string, string> LeftValues { get; set; } = new();
    public Dictionary<string, string> RightValues { get; set; } = new();
    public Dictionary<string, bool> LeftDiffFlags { get; set; } = new();
    public Dictionary<string, bool> RightDiffFlags { get; set; } = new();
    public bool IsDifferent { get; set; }
}
