using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DezignBaillies.Adapters;

namespace DezignBaillies.Views.Controls;

/// <summary>Saved databases, with the actions on each one.</summary>
public partial class DatabaseList : UserControl
{
    public event Action<DatabaseItemAdapter>? Opened;
    public event Action<DatabaseItemAdapter>? AnalyzeRequested;
    public event Action<DatabaseItemAdapter>? EditRequested;
    public event Action<DatabaseItemAdapter>? RemoveRequested;

    public DatabaseList() => InitializeComponent();

    public IList<DatabaseItemAdapter> Items
    {
        get => (IList<DatabaseItemAdapter>?)Rows.ItemsSource ?? [];
        set
        {
            // New lines would lose the keyboard.
            if (!value.SequenceEqual(Items))
                Rows.ItemsSource = value;
        }
    }

    /// <summary>Shows which databases are being analyzed.</summary>
    public void ShowAnalyses(AnalysisAdapter analysis)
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

    private static DatabaseItemAdapter GetItem(object sender) => (DatabaseItemAdapter)((FrameworkElement)sender).DataContext;
}
