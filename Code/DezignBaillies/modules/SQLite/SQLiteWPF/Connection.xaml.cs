using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DezignBaillies.Contracts.Databases;
using Microsoft.Win32;
using SQLite;

namespace SQLiteWPF;

public partial class Connection : UserControl, IConnectionPage
{
    private ConnectionSettings _settings;
    private IDatabaseNaming _naming;
    private Func<string, Task<(bool Success, string? ErrorMessage)>> _testConnection;
    private string _proposedName = "";
    private bool _isTested;

    // The file already saved can be kept without a test, for example to change only the name. Null for a new connection.
    private string? _savedSettings;

    private Button ConnectButton { get; set; }

    public Connection(ConnectionSettings settings, IDatabaseNaming naming,
        Func<string, Task<(bool Success, string? ErrorMessage)>> testConnection)
    {
        _settings = settings;
        _naming = naming;
        _testConnection = testConnection;
        InitializeComponent();
        ConnectButton = (Button)Resources["ConnectButton"];
        ShowSavedConnection();
        DataContext = settings;
    }

    private void ShowSavedConnection()
    {
        if (_naming.CurrentName is null)
            return;

        // Settings that this Windows account could not read are empty here, so they must be entered and tested.
        if (_settings.DatabaseFilePath.Length > 0)
            _savedSettings = GetConnectionSettingsJson();
        AutomationProperties.SetName(ConnectButton, "Save");
        DatabaseName.Text = _naming.CurrentName;
    }

    public string GetDatabaseName() => DatabaseName.Text.Trim();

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
        _isTested = false;
        ShowResult("");
        ProposeName();
        UpdateConnectButton();
    }

    private void DatabaseName_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateConnectButton();
    }

    private void ProposeName()
    {
        // A name entered by the user is never replaced.
        if (DatabaseName.Text.Length > 0 && DatabaseName.Text != _proposedName)
            return;

        _proposedName = _naming.Propose(_settings.GetBaseName());
        DatabaseName.Text = _proposedName;
    }

    private void UpdateConnectButton()
    {
        var nameError = _naming.GetError(DatabaseName.Text);
        ConnectButton.IsEnabled = (_isTested || GetConnectionSettingsJson() == _savedSettings) && nameError is null;

        // An empty page is not an error yet.
        var isEmpty = FilePath.Text.Length == 0 && DatabaseName.Text.Length == 0;
        NameError.Text = isEmpty ? "" : nameError ?? "";
    }

    private async void Test(object sender, RoutedEventArgs e)
    {
        var testedPath = FilePath.Text;
        _isTested = false;
        UpdateConnectButton();
        TestButton.IsEnabled = false;
        ShowResult("Testing the connection...");

        var (success, errorMessage) = await RunTestAsync();

        TestButton.IsEnabled = true;
        if (FilePath.Text != testedPath)
            return;

        _isTested = success;
        UpdateConnectButton();
        if (success)
            ShowResult("Connection successful.", "Success");
        else
            ShowResult(errorMessage ?? "The connection failed.", "Error");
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

    private void ShowResult(string message, string? state = null)
    {
        TestMark.Tag = state;
        TestMark.Visibility = state is null ? Visibility.Collapsed : Visibility.Visible;
        TestResult.SetResourceReference(StyleProperty, state == "Error" ? "Text.Error" : "Text.Detail");
        TestResult.Text = message;
    }

    private void Connect(object sender, RoutedEventArgs e)
    {
        Window.GetWindow(this).DialogResult = true;
    }
}
