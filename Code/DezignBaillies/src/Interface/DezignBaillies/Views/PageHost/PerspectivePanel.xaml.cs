using System.Windows;
using System.Windows.Controls;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Views.DialogHost;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows the saved perspectives, or the one that the user creates or modifies.</summary>
public partial class PerspectivePanel : UserControl
{
    public PerspectivePanel()
    {
        InitializeComponent();
        NameBox.IsVisibleChanged += (_, _) => FocusName();
    }

    private PerspectivesViewModel Perspectives => (PerspectivesViewModel)DataContext;

    /// <returns>False when the user wants to continue the edition of the perspective.</returns>
    public bool ConfirmDiscard(Window window) => !Perspectives.HasChanges
        || DialogService.Confirm(window, "Perspective", Perspectives.DiscardQuestion, "Discard");

    // The user first gives a name. After a visit to another tab, the focus stays where it is.
    private void FocusName()
    {
        if (NameBox.IsVisible && !Perspectives.HasChanges)
            NameBox.Focus();
    }

    private void New_Click(object sender, RoutedEventArgs e) => Perspectives.Start();

    private void Perspective_Click(object sender, RoutedEventArgs e) =>
        Perspectives.Open(GetPerspective(sender));

    private void Edit_Click(object sender, RoutedEventArgs e) => Perspectives.Edit(GetPerspective(sender));

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this)!;
        var item = GetPerspective(sender);
        var (question, readingError) = await Perspectives.GetDeleteQuestionAsync(item);
        if (question is null)
            DialogService.ShowError(window, "Delete perspective", $"The perspective \"{item.Name}\" could not be deleted: {readingError}");
        else if (DialogService.Confirm(window, "Delete perspective", question, "Delete") && await Perspectives.DeleteAsync(item) is { } error)
            DialogService.ShowError(window, "Delete perspective", $"The perspective \"{item.Name}\" could not be deleted: {error}");
    }

    private static PerspectiveItemViewModel GetPerspective(object sender) => (PerspectiveItemViewModel)((Button)sender).DataContext;

    private void Remove_Click(object sender, RoutedEventArgs e) =>
        Perspectives.Remove((PerspectiveTableViewModel)((Button)sender).DataContext);

    private async void Save_Click(object sender, RoutedEventArgs e) => await Perspectives.SaveAsync();

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmDiscard(Window.GetWindow(this)!))
            Perspectives.Cancel();
    }
}
