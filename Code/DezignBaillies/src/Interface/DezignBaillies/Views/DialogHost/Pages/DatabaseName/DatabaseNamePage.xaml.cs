using System.Windows;
using System.Windows.Controls;

namespace DezignBaillies.Views.DialogHost.Pages.DatabaseName;

public partial class DatabaseNamePage : UserControl
{
    private Func<string, Task<string?>> _save;

    /// <param name="save">Saves the database and returns the reason of a refusal, or null when it is saved.</param>
    public DatabaseNamePage(string proposedName, Func<string, Task<string?>> save)
    {
        _save = save;
        InitializeComponent();
        NameBox.Text = proposedName;
        NameBox.SelectAll();
    }

    public async Task<bool> SaveAsync()
    {
        try
        {
            ErrorText.Text = await _save(NameBox.Text) ?? "";
        }
        catch (Exception error)
        {
            // The entered name stays in the page, so the user can try again.
            ErrorText.Text = $"The database could not be saved: {error.Message}";
        }

        return ErrorText.Text.Length == 0;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        // A disabled dialog cannot be cancelled while the database is being saved.
        var dialog = Window.GetWindow(this);
        dialog.IsEnabled = false;
        var saved = await SaveAsync();
        dialog.IsEnabled = true;

        if (saved)
            dialog.DialogResult = true;
        else
            NameBox.Focus();
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ErrorText.Text = "";
    }
}
