using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Adapters;
using DezignBaillies.Views.DialogHost;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows the saved perspectives, or the one that the user is creating.</summary>
public partial class PerspectivePanel : UserControl
{
    public PerspectivePanel()
    {
        InitializeComponent();
        NameBox.IsVisibleChanged += (_, _) => FocusName();
    }

    private PerspectivesAdapter Perspectives => (PerspectivesAdapter)DataContext;

    /// <returns>False when the user wants to continue the creation of the perspective.</returns>
    public bool ConfirmDiscard(Window window) => !Perspectives.HasChanges
        || DialogService.Confirm(window, "New perspective", "The new perspective is not saved. Do you want to discard it?", "Discard");

    // The user first gives a name. After a visit to another tab, the focus stays where it is.
    private void FocusName()
    {
        if (NameBox.IsVisible && !Perspectives.HasChanges)
            NameBox.Focus();
    }

    private void New_Click(object sender, RoutedEventArgs e) => Perspectives.Start();

    private void Perspective_Click(object sender, RoutedEventArgs e) =>
        Perspectives.Open((PerspectiveItemAdapter)((Button)sender).DataContext);

    private void Remove_Click(object sender, RoutedEventArgs e) =>
        Perspectives.Remove((TableItemAdapter)((Button)sender).DataContext);

    private async void Save_Click(object sender, RoutedEventArgs e) => await Perspectives.SaveAsync();

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmDiscard(Window.GetWindow(this)!))
            Perspectives.Cancel();
    }
}
