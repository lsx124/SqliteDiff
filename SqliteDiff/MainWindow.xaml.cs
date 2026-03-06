using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Data;
using SqliteDiff.Services;
using SqliteDiff.ViewModels;

namespace SqliteDiff;

public partial class MainWindow : Window
{
    private ScrollViewer? _leftScrollViewer;
    private ScrollViewer? _rightScrollViewer;
    private bool _isSyncingScroll;

    public MainWindow()
    {
        InitializeComponent();

        var vm = new MainWindowViewModel(new SqliteDiffService());
        vm.PropertyChanged += ViewModel_PropertyChanged;
        DataContext = vm;

        Loaded += MainWindow_Loaded;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        RebuildDataGridColumns();
        AttachScrollSync();
    }

    private void DbPath_PreviewDragOver(object sender, DragEventArgs e)
    {
        var hasFile = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = hasFile ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void LeftDbPath_Drop(object sender, DragEventArgs e)
    {
        SetDbPathByDrop(e, true);
    }

    private void RightDbPath_Drop(object sender, DragEventArgs e)
    {
        SetDbPathByDrop(e, false);
    }

    private void SetDbPathByDrop(DragEventArgs e, bool isLeft)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
        {
            return;
        }

        var firstFile = files[0];
        if (DataContext is MainWindowViewModel vm)
        {
            vm.SetDatabasePath(firstFile, isLeft);
        }
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.CurrentLeftColumns)
            or nameof(MainWindowViewModel.CurrentRightColumns)
            or nameof(MainWindowViewModel.SelectedTable))
        {
            RebuildDataGridColumns();
        }
    }

    private void RebuildDataGridColumns()
    {
        if (DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        LeftDataGrid.Columns.Clear();
        RightDataGrid.Columns.Clear();

        foreach (var column in vm.CurrentLeftColumns)
        {
            LeftDataGrid.Columns.Add(CreateValueColumn(column, isLeft: true));
        }

        foreach (var column in vm.CurrentRightColumns)
        {
            RightDataGrid.Columns.Add(CreateValueColumn(column, isLeft: false));
        }
    }

    private static DataGridTextColumn CreateValueColumn(string columnName, bool isLeft)
    {
        var bindingPath = isLeft
            ? $"LeftValues[{columnName}]"
            : $"RightValues[{columnName}]";

        var diffFlagPath = isLeft
            ? $"LeftDiffFlags[{columnName}]"
            : $"RightDiffFlags[{columnName}]";

        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brushes.Black));

        var trigger = new DataTrigger
        {
            Binding = new Binding(diffFlagPath),
            Value = true
        };
        trigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brushes.Red));
        style.Triggers.Add(trigger);

        return new DataGridTextColumn
        {
            Header = columnName,
            Width = 160,
            Binding = new Binding(bindingPath),
            ElementStyle = style
        };
    }

    private void AttachScrollSync()
    {
        _leftScrollViewer = FindDescendant<ScrollViewer>(LeftDataGrid);
        _rightScrollViewer = FindDescendant<ScrollViewer>(RightDataGrid);

        if (_leftScrollViewer is null || _rightScrollViewer is null)
        {
            return;
        }

        _leftScrollViewer.ScrollChanged -= LeftScrollViewer_ScrollChanged;
        _rightScrollViewer.ScrollChanged -= RightScrollViewer_ScrollChanged;

        _leftScrollViewer.ScrollChanged += LeftScrollViewer_ScrollChanged;
        _rightScrollViewer.ScrollChanged += RightScrollViewer_ScrollChanged;
    }

    private void LeftScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_isSyncingScroll || _rightScrollViewer is null)
        {
            return;
        }

        _isSyncingScroll = true;
        _rightScrollViewer.ScrollToHorizontalOffset(e.HorizontalOffset);
        _rightScrollViewer.ScrollToVerticalOffset(e.VerticalOffset);
        _isSyncingScroll = false;
    }

    private void RightScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_isSyncingScroll || _leftScrollViewer is null)
        {
            return;
        }

        _isSyncingScroll = true;
        _leftScrollViewer.ScrollToHorizontalOffset(e.HorizontalOffset);
        _leftScrollViewer.ScrollToVerticalOffset(e.VerticalOffset);
        _isSyncingScroll = false;
    }

    private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);

            if (child is T result)
            {
                return result;
            }

            var nested = FindDescendant<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }
}