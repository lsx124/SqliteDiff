using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using SqliteDiff.Models;
using SqliteDiff.Services;

namespace SqliteDiff.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly SqliteDiffService _diffService;
    private readonly Dictionary<string, List<DiffRowItemViewModel>> _tableRows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TableColumnsViewModel> _tableColumns = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LeftDbName))]
    private string _leftDbPath = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RightDbName))]
    private string _rightDbPath = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAll))]
    private bool _showDiffOnly = true;

    [ObservableProperty]
    private bool _highlightDifferences = true;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _statusMessage = "请选择两个数据库文件后点击“对比分析”。";

    [ObservableProperty]
    private TableItemViewModel? _selectedTable;

    [ObservableProperty]
    private List<string> _currentLeftColumns = [];

    [ObservableProperty]
    private List<string> _currentRightColumns = [];

    public ObservableCollection<TableItemViewModel> Tables { get; } = [];

    public ObservableCollection<DiffRowItemViewModel> CurrentRows { get; } = [];

    public ICollectionView CurrentRowsView { get; }

    public bool ShowAll
    {
        get => !ShowDiffOnly;
        set => ShowDiffOnly = !value;
    }

    public string LeftDbName => GetDbDisplayName(LeftDbPath, "数据库 A");

    public string RightDbName => GetDbDisplayName(RightDbPath, "数据库 B");

    public MainWindowViewModel(SqliteDiffService diffService)
    {
        _diffService = diffService;
        CurrentRowsView = CollectionViewSource.GetDefaultView(CurrentRows);
        CurrentRowsView.Filter = FilterCurrentRows;
    }

    partial void OnSelectedTableChanged(TableItemViewModel? value)
    {
        LoadTableRows(value?.TableName);
    }

    partial void OnShowDiffOnlyChanged(bool value)
    {
        CurrentRowsView.Refresh();
    }

    partial void OnSearchTextChanged(string value)
    {
        CurrentRowsView.Refresh();
    }

    [RelayCommand]
    private void BrowseLeftDb()
    {
        var selectedPath = SelectDbFile();
        if (!string.IsNullOrWhiteSpace(selectedPath))
        {
            LeftDbPath = selectedPath;
        }
    }

    [RelayCommand]
    private void BrowseRightDb()
    {
        var selectedPath = SelectDbFile();
        if (!string.IsNullOrWhiteSpace(selectedPath))
        {
            RightDbPath = selectedPath;
        }
    }

    [RelayCommand]
    private void Analyze()
    {
        if (!ValidatePath(LeftDbPath) || !ValidatePath(RightDbPath))
        {
            StatusMessage = "数据库路径无效，请重新选择。";
            return;
        }

        try
        {
            var result = _diffService.Analyze(LeftDbPath, RightDbPath);
            BuildAnalysisResult(result);
            StatusMessage = $"分析完成，共 {Tables.Count} 张表，差异表 {Tables.Count(table => table.HasDifference)} 张。";
        }
        catch (Exception ex)
        {
            StatusMessage = $"分析失败：{ex.Message}";
        }
    }

    public void SetDatabasePath(string filePath, bool isLeft)
    {
        if (!ValidatePath(filePath))
        {
            return;
        }

        if (isLeft)
        {
            LeftDbPath = filePath;
            return;
        }

        RightDbPath = filePath;
    }

    private void BuildAnalysisResult(DiffAnalysisResult result)
    {
        Tables.Clear();
        _tableRows.Clear();
        _tableColumns.Clear();
        CurrentRows.Clear();
        CurrentLeftColumns = [];
        CurrentRightColumns = [];

        foreach (var table in result.Tables)
        {
            Tables.Add(new TableItemViewModel(table.TableName, table.HasDifference, table.LeftColumns, table.RightColumns));
            _tableColumns[table.TableName] = new TableColumnsViewModel(table.LeftColumns, table.RightColumns);
            _tableRows[table.TableName] =
            [
                .. table.Rows.Select(row => new DiffRowItemViewModel(row.Key, row.LeftValues, row.RightValues, row.LeftDiffFlags, row.RightDiffFlags, row.IsDifferent))
            ];
        }

        SelectedTable = Tables.FirstOrDefault();
    }

    private void LoadTableRows(string? tableName)
    {
        CurrentRows.Clear();

        if (string.IsNullOrWhiteSpace(tableName)
            || !_tableRows.TryGetValue(tableName, out var rows)
            || !_tableColumns.TryGetValue(tableName, out var columns))
        {
            CurrentLeftColumns = [];
            CurrentRightColumns = [];
            return;
        }

        CurrentLeftColumns = [.. columns.LeftColumns];
        CurrentRightColumns = [.. columns.RightColumns];

        foreach (var row in rows)
        {
            CurrentRows.Add(row);
        }

        CurrentRowsView.Refresh();
    }

    private bool FilterCurrentRows(object item)
    {
        if (item is not DiffRowItemViewModel row)
        {
            return false;
        }

        if (ShowDiffOnly && !row.IsDifferent)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        return row.Key.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
             || row.LeftValues.Values.Any(value => value.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
             || row.RightValues.Values.Any(value => value.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
    }

    private static string? SelectDbFile()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "SQLite 文件 (*.db;*.sqlite;*.sqlite3)|*.db;*.sqlite;*.sqlite3|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private static bool ValidatePath(string path)
    {
        return !string.IsNullOrWhiteSpace(path) && File.Exists(path);
    }

    private static string GetDbDisplayName(string path, string fallback)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return $"{fallback}（未选择）";
        }

        var fileName = Path.GetFileName(path);
        return string.IsNullOrWhiteSpace(fileName) ? path : fileName;
    }
}

public sealed class TableItemViewModel
{
    public string TableName { get; }
    public bool HasDifference { get; }
    public IReadOnlyList<string> LeftColumns { get; }
    public IReadOnlyList<string> RightColumns { get; }

    public TableItemViewModel(string tableName, bool hasDifference, IReadOnlyList<string> leftColumns, IReadOnlyList<string> rightColumns)
    {
        TableName = tableName;
        HasDifference = hasDifference;
        LeftColumns = leftColumns;
        RightColumns = rightColumns;
    }
}

public sealed class DiffRowItemViewModel
{
    public string Key { get; }
    public IReadOnlyDictionary<string, string> LeftValues { get; }
    public IReadOnlyDictionary<string, string> RightValues { get; }
    public IReadOnlyDictionary<string, bool> LeftDiffFlags { get; }
    public IReadOnlyDictionary<string, bool> RightDiffFlags { get; }
    public bool IsDifferent { get; }

    public DiffRowItemViewModel(
        string key,
        IReadOnlyDictionary<string, string> leftValues,
        IReadOnlyDictionary<string, string> rightValues,
        IReadOnlyDictionary<string, bool> leftDiffFlags,
        IReadOnlyDictionary<string, bool> rightDiffFlags,
        bool isDifferent)
    {
        Key = key;
        LeftValues = leftValues;
        RightValues = rightValues;
        LeftDiffFlags = leftDiffFlags;
        RightDiffFlags = rightDiffFlags;
        IsDifferent = isDifferent;
    }
}

public sealed class TableColumnsViewModel
{
    public IReadOnlyList<string> LeftColumns { get; }
    public IReadOnlyList<string> RightColumns { get; }

    public TableColumnsViewModel(IReadOnlyList<string> leftColumns, IReadOnlyList<string> rightColumns)
    {
        LeftColumns = leftColumns;
        RightColumns = rightColumns;
    }
}
