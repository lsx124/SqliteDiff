using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using Microsoft.Win32;
using SqliteDiff.Models;
using SqliteDiff.Services;

namespace SqliteDiff.ViewModels;

public class MainWindowViewModel : ViewModelBase
{
    private readonly SqliteDiffService _diffService;
    private readonly Dictionary<string, List<DiffRowItemViewModel>> _tableRows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TableColumnsViewModel> _tableColumns = new(StringComparer.OrdinalIgnoreCase);

    private string _leftDbPath = string.Empty;
    private string _rightDbPath = string.Empty;
    private bool _showDiffOnly = true;
    private bool _highlightDifferences = true;
    private string _searchText = string.Empty;
    private string _statusMessage = "请选择两个数据库文件后点击“对比分析”。";
    private TableItemViewModel? _selectedTable;
    private List<string> _currentLeftColumns = new();
    private List<string> _currentRightColumns = new();

    public ObservableCollection<TableItemViewModel> Tables { get; } = new();

    public ObservableCollection<DiffRowItemViewModel> CurrentRows { get; } = new();

    public ICollectionView CurrentRowsView { get; }

    public ICommand BrowseLeftDbCommand { get; }

    public ICommand BrowseRightDbCommand { get; }

    public ICommand AnalyzeCommand { get; }

    public string LeftDbPath
    {
        get => _leftDbPath;
        set
        {
            if (_leftDbPath == value)
            {
                return;
            }

            _leftDbPath = value;
            RaisePropertyChanged(nameof(LeftDbPath));
            RaisePropertyChanged(nameof(LeftDbName));
        }
    }

    public string RightDbPath
    {
        get => _rightDbPath;
        set
        {
            if (_rightDbPath == value)
            {
                return;
            }

            _rightDbPath = value;
            RaisePropertyChanged(nameof(RightDbPath));
            RaisePropertyChanged(nameof(RightDbName));
        }
    }

    public bool ShowDiffOnly
    {
        get => _showDiffOnly;
        set
        {
            if (_showDiffOnly == value)
            {
                return;
            }

            _showDiffOnly = value;
            RaisePropertyChanged(nameof(ShowDiffOnly));
            RaisePropertyChanged(nameof(ShowAll));
            CurrentRowsView.Refresh();
        }
    }

    public bool HighlightDifferences
    {
        get => _highlightDifferences;
        set
        {
            if (_highlightDifferences == value)
            {
                return;
            }

            _highlightDifferences = value;
            RaisePropertyChanged(nameof(HighlightDifferences));
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
            {
                return;
            }

            _searchText = value;
            RaisePropertyChanged(nameof(SearchText));
            CurrentRowsView.Refresh();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            if (_statusMessage == value)
            {
                return;
            }

            _statusMessage = value;
            RaisePropertyChanged(nameof(StatusMessage));
        }
    }

    public TableItemViewModel? SelectedTable
    {
        get => _selectedTable;
        set
        {
            if (_selectedTable == value)
            {
                return;
            }

            _selectedTable = value;
            RaisePropertyChanged(nameof(SelectedTable));
            LoadTableRows(_selectedTable?.TableName);
        }
    }

    public List<string> CurrentLeftColumns
    {
        get => _currentLeftColumns;
        set
        {
            _currentLeftColumns = value;
            RaisePropertyChanged(nameof(CurrentLeftColumns));
        }
    }

    public List<string> CurrentRightColumns
    {
        get => _currentRightColumns;
        set
        {
            _currentRightColumns = value;
            RaisePropertyChanged(nameof(CurrentRightColumns));
        }
    }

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
        BrowseLeftDbCommand = new RelayCommand(BrowseLeftDb);
        BrowseRightDbCommand = new RelayCommand(BrowseRightDb);
        AnalyzeCommand = new RelayCommand(Analyze);

        CurrentRowsView = CollectionViewSource.GetDefaultView(CurrentRows);
        CurrentRowsView.Filter = item => FilterCurrentRows(item);
    }

    private void BrowseLeftDb()
    {
        var selectedPath = SelectDbFile();
        if (!string.IsNullOrWhiteSpace(selectedPath))
        {
            LeftDbPath = selectedPath;
        }
    }

    private void BrowseRightDb()
    {
        var selectedPath = SelectDbFile();
        if (!string.IsNullOrWhiteSpace(selectedPath))
        {
            RightDbPath = selectedPath;
        }
    }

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
        CurrentLeftColumns = new List<string>();
        CurrentRightColumns = new List<string>();

        foreach (var table in result.Tables)
        {
            Tables.Add(new TableItemViewModel(table.TableName, table.HasDifference, table.LeftColumns, table.RightColumns));
            _tableColumns[table.TableName] = new TableColumnsViewModel(table.LeftColumns, table.RightColumns);
            _tableRows[table.TableName] = table.Rows
                .Select(row => new DiffRowItemViewModel(row.Key, row.LeftValues, row.RightValues, row.LeftDiffFlags, row.RightDiffFlags, row.IsDifferent))
                .ToList();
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
            CurrentLeftColumns = new List<string>();
            CurrentRightColumns = new List<string>();
            return;
        }

        CurrentLeftColumns = columns.LeftColumns.ToList();
        CurrentRightColumns = columns.RightColumns.ToList();

        foreach (var row in rows)
        {
            CurrentRows.Add(row);
        }

        CurrentRowsView.Refresh();
    }

    private bool FilterCurrentRows(object? item)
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

           return row.Key.IndexOf(SearchText, StringComparison.OrdinalIgnoreCase) >= 0
               || row.LeftValues.Values.Any(value => value.IndexOf(SearchText, StringComparison.OrdinalIgnoreCase) >= 0)
               || row.RightValues.Values.Any(value => value.IndexOf(SearchText, StringComparison.OrdinalIgnoreCase) >= 0);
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
