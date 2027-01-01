using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using DezignBaillies.Contracts.Databases;
using Microsoft.Win32;
using SqlServer;

namespace SqlServerWPF;

public partial class Connection : UserControl, IConnectionPage
{
    private ConnectionSettings _settings;
    private IDatabaseNaming _naming;
    private Func<string, Task<(bool Success, string? ErrorMessage)>> _testConnection;
    private Func<string, Task<IList<string>>> _getDatabaseNames;
    private string _proposedName = "";
    private int _invalidFieldCount;

    // The settings already saved can be kept without a test, for example to change only the name. Null for a new connection.
    private string? _savedSettings;

    // A test result is only valid for the settings that were tested.
    private bool _isTested;

    private Button ConnectButton { get; set; }

    public Connection(ConnectionSettings settings, IDatabaseNaming naming,
        Func<string, Task<(bool Success, string? ErrorMessage)>> testConnection,
        Func<string, Task<IList<string>>> getDatabaseNames)
    {
        _settings = settings;
        _naming = naming;
        _testConnection = testConnection;
        _getDatabaseNames = getDatabaseNames;
        InitializeComponent();
        ConnectButton = (Button)Resources["ConnectButton"];
        DataContext = settings;
        Password.Password = settings.Password;
        ShowSignInFields();
        ShowSavedConnection();
        ProposeName();
    }

    private void ShowSavedConnection()
    {
        if (_naming.CurrentName is null)
            return;

        // Settings that this Windows account could not read are empty here, so they must be entered and tested.
        if (_settings.Server.Length > 0)
            _savedSettings = GetConnectionSettingsJson();
        AutomationProperties.SetName(ConnectButton, "Save");
        DatabaseName.Text = _naming.CurrentName;
    }

    public string GetDatabaseName() => DatabaseName.Text.Trim();

    public string GetConnectionSettingsJson() => _settings.ToJson();

    private void SettingChanged(object? sender, DataTransferEventArgs e)
    {
        if (e.TargetObject == Authentication)
            ShowSignInFields();
        if (e.TargetObject == Database)
            ProposeName();

        ClearResult();
    }

    // The text of a timeout may not be a number. The settings then keep the previous value.
    private void ValidationChanged(object? sender, ValidationErrorEventArgs e)
    {
        _invalidFieldCount += e.Action == ValidationErrorEventAction.Added ? 1 : -1;
        ClearResult();
    }

    // A password box does not support bindings.
    private void Password_Changed(object sender, RoutedEventArgs e)
    {
        _settings.Password = Password.Password;
        ClearResult();
    }

    private void DatabaseName_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateConnectButton();
    }

    private void ShowSignInFields()
    {
        var authentication = _settings.Authentication;
        var isServicePrincipal = authentication == AuthenticationEnum.EntraServicePrincipal;

        UserNameField.Visibility = authentication.UsesUserName() ? Visibility.Visible : Visibility.Collapsed;
        UserNameLabel.Content = authentication switch
        {
            AuthenticationEnum.SqlLogin => "_User name",
            AuthenticationEnum.EntraServicePrincipal => "_Client ID",
            AuthenticationEnum.EntraInteractive or AuthenticationEnum.EntraIntegrated => "_User name (optional)",
            _ => "_Client ID (optional)"
        };

        PasswordField.Visibility = authentication.UsesPassword() ? Visibility.Visible : Visibility.Collapsed;
        PasswordLabel.Content = isServicePrincipal ? "Client _secret" : "_Password";

        // A hidden password must not be saved.
        if (!authentication.UsesPassword())
            Password.Clear();
    }

    private void ProposeName()
    {
        // A name entered by the user is never replaced.
        if (DatabaseName.Text.Length > 0 && DatabaseName.Text != _proposedName)
            return;

        _proposedName = _settings.GetBaseName().Length == 0 ? "" : _naming.Propose(_settings.GetBaseName());
        DatabaseName.Text = _proposedName;
    }

    private void ClearResult()
    {
        _isTested = false;
        ShowResult("");
        UpdateConnectButton();
    }

    private bool IsSaved => _invalidFieldCount == 0 && GetConnectionSettingsJson() == _savedSettings;

    private void UpdateConnectButton()
    {
        var nameError = _naming.GetError(DatabaseName.Text);
        ConnectButton.IsEnabled = (_isTested || IsSaved) && nameError is null;

        // An empty page is not an error yet.
        var isEmpty = Database.Text.Length == 0 && DatabaseName.Text.Length == 0;
        NameError.Text = isEmpty ? "" : nameError ?? "";
    }

    private void Browse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Select the certificate of the server",
            Filter = "Certificates (*.cer, *.crt, *.pem, *.der)|*.cer;*.crt;*.pem;*.der|All files (*.*)|*.*"
        };
        if (picker.ShowDialog(Window.GetWindow(this)) == true)
            ServerCertificatePath.SetCurrentValue(TextBox.TextProperty, picker.FileName);
    }

    private async void ListDatabases(object sender, RoutedEventArgs e)
    {
        await RunAsync("Reading the databases...", async settings =>
        {
            var names = await _getDatabaseNames(settings);
            if (GetConnectionSettingsJson() != settings)
                return;

            var text = Database.Text;
            Database.ItemsSource = names;
            Database.Text = text;
            Database.IsDropDownOpen = names.Count > 0;
            ShowResult(names.Count == 0 ? "This login cannot open any database." : "");
        });
    }

    private async void Test(object sender, RoutedEventArgs e)
    {
        await RunAsync("Testing the connection...", async settings =>
        {
            var (success, errorMessage) = await _testConnection(settings);
            if (GetConnectionSettingsJson() != settings)
                return;

            if (!success)
            {
                ShowResult(errorMessage ?? "The connection failed.", "Error");
                return;
            }

            _isTested = true;
            UpdateConnectButton();
            ShowResult("Connection successful.", "Success");
        });
    }

    /// <summary>Runs one action on the server at a time, with the settings entered at this moment.</summary>
    private async Task RunAsync(string message, Func<string, Task> action)
    {
        ClearResult();
        if (_invalidFieldCount > 0)
        {
            ShowResult("Enter the timeouts as whole numbers.", "Error");
            return;
        }

        SetServerButtonsEnabled(false);
        ShowResult(message);
        var settings = GetConnectionSettingsJson();
        try
        {
            await action(settings);
        }
        catch (Exception error)
        {
            // The result of older settings is no longer useful.
            if (GetConnectionSettingsJson() == settings)
                ShowResult(error.Message, "Error");
        }
        SetServerButtonsEnabled(true);
    }

    private void SetServerButtonsEnabled(bool isEnabled)
    {
        TestButton.IsEnabled = isEnabled;
        ListButton.IsEnabled = isEnabled;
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
