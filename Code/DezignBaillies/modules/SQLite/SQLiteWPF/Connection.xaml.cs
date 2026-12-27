using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Contracts.Contributions;
using Microsoft.Win32;
using SQLite;

namespace SQLiteWPF;

public partial class Connection : UserControl, IConnectionPage
{
    private ConnectionSettings _settings;
    private Func<string, Task<(bool Success, string? ErrorMessage)>> _testConnection;

    private Button ConnectButton { get; set; }

    public Connection(ConnectionSettings settings,
        Func<string, Task<(bool Success, string? ErrorMessage)>> testConnection)
    {
        _settings = settings;
        _testConnection = testConnection;
        InitializeComponent();
        ConnectButton = (Button)Resources["ConnectButton"];
        DataContext = settings;
    }

    public string GetConnectionSettingsJson() => _settings.ToJson();

    private void Browse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Select a SQLite database",
            Filter = "SQLite databases (*.db, *.sqlite, *.sqlite3, *.db3)|*.db;*.sqlite;*.sqlite3;*.db3|All files (*.*)|*.*"
        };
        if (picker.ShowDialog(Window.GetWindow(this)) == true)
            FilePath.SetCurrentValue(TextBox.TextProperty, picker.FileName);
    }

    private void FilePath_TextChanged(object sender, TextChangedEventArgs e)
    {
        // A test result is only valid for the path that was tested.
        ConnectButton.IsEnabled = false;
        TestResult.Text = "";
    }

    private async void Test(object sender, RoutedEventArgs e)
    {
        var testedPath = FilePath.Text;
        ConnectButton.IsEnabled = false;
        TestButton.IsEnabled = false;
        ShowResult("Testing the connection...", "App.TextMuted");

        var (success, errorMessage) = await RunTestAsync();

        TestButton.IsEnabled = true;
        if (FilePath.Text != testedPath)
            return;

        ConnectButton.IsEnabled = success;
        if (success)
            ShowResult("Connection successful.", "App.StatusSuccess");
        else
            ShowResult(errorMessage ?? "The connection failed.", "App.Danger");
    }

    private async Task<(bool Success, string? ErrorMessage)> RunTestAsync()
    {
        try
        {
            return await _testConnection(GetConnectionSettingsJson());
        }
        catch (Exception error)
        {
            return (false, error.Message);
        }
    }

    private void ShowResult(string message, string brushKey)
    {
        TestResult.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        TestResult.Text = message;
    }

    private void Connect(object sender, RoutedEventArgs e)
    {
        Window.GetWindow(this).DialogResult = true;
    }
}
