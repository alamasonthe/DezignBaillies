using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.Views.Controls;

/// <summary>Saved databases, with the actions on each one.</summary>
public partial class DatabaseList : UserControl
{
    public event Action<DatabaseItemViewModel>? Opened;
    public event Action<DatabaseItemViewModel>? AnalyzeRequested;
    public event Action<DatabaseItemViewModel>? EditRequested;
    public event Action<DatabaseItemViewModel>? RemoveRequested;

    public DatabaseList() => InitializeComponent();

    public IList<DatabaseItemViewModel> Items
    {
        get => (IList<DatabaseItemViewModel>?)Rows.ItemsSource ?? [];
        set
        {
            // New lines would lose the keyboard.
            if (!value.SequenceEqual(Items))
                Rows.ItemsSource = value;
        }
    }

    /// <summary>Shows which databases are being analyzed.</summary>
    public void ShowAnalyses(AnalysisService analysis)
    {
        foreach (var item in Items)
            item.TakeAnalysis(analysis);
    }

    /// <summary>Moves the keyboard to the first database, if there is one.</summary>
    public void FocusFirst() => Rows.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

    private void Open_Click(object sender, RoutedEventArgs e) => Opened?.Invoke(GetItem(sender));

    private void Analyze_Click(object sender, RoutedEventArgs e) => AnalyzeRequested?.Invoke(GetItem(sender));

    private void Edit_Click(object sender, RoutedEventArgs e) => EditRequested?.Invoke(GetItem(sender));

    private void Remove_Click(object sender, RoutedEventArgs e) => RemoveRequested?.Invoke(GetItem(sender));

    private static DatabaseItemViewModel GetItem(object sender) => (DatabaseItemViewModel)((FrameworkElement)sender).DataContext;
}
