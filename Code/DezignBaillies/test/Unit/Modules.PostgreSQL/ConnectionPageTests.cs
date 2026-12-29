using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using DezignBaillies.Contracts.Databases;
using PostgreSQL;
using PostgreSQLWPF;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ConnectionPageTests
{
    private string? SentSettings { get; set; }
    private TaskCompletionSource<(bool Success, string? ErrorMessage)> TestResult { get; set; } = new();
    private Func<Task<IList<string>>> GetNames { get; set; } = () => Task.FromResult<IList<string>>([]);

    [Fact]
    public async Task AnyChangeOfASettingCancelsTheTest()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync(new ConnectionSettings());
            var changes = new List<Action>
            {
                () => Find<TextBox>(page, "Server").Text += "x",
                () => Find<ComboBox>(page, "Database").Text += "x",
                () => Find<TextBox>(page, "UserName").Text += "x",
                () => Find<PasswordBox>(page, "Password").Password += "x",
                () => Find<TextBox>(page, "Port").Text = "5433",
                () => Find<ComboBox>(page, "Encryption").SelectedValue = EncryptionEnum.Prefer,
                () => Find<TextBox>(page, "RootCertificatePath").Text += "x",
                () => Find<TextBox>(page, "ClientCertificatePath").Text += "x",
                () => Find<TextBox>(page, "ClientKeyPath").Text += "x",
                () => Find<PasswordBox>(page, "ClientKeyPassword").Password += "x",
                () => Find<TextBox>(page, "ConnectTimeout").Text = "31",
                () => Find<TextBox>(page, "CommandTimeout").Text = "32",
                () => Find<TextBox>(page, "AdditionalProperties").Text += "x",
                () => Find<ComboBox>(page, "Authentication").SelectedValue = AuthenticationEnum.PasswordFile,
                () => Find<TextBox>(page, "PasswordFilePath").Text += "x"
            };
            foreach (var change in changes)
            {
                await TestAsync(page, true);
                Assert.True(GetConnectButton(page).IsEnabled);
                var before = page.GetConnectionSettingsJson();

                change();
                await WaitForUiAsync();

                Assert.NotEqual(before, page.GetConnectionSettingsJson());
                Assert.False(GetConnectButton(page).IsEnabled);
                Assert.Empty(GetResult(page));
            }
        });
    }

    [Fact]
    public async Task EnteredSettingsAreTestedAndReturned()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync(new ConnectionSettings());
            Find<TextBox>(page, "UserName").Text = "user";
            Find<PasswordBox>(page, "Password").Password = "secret";
            await TestAsync(page, true);

            Assert.Equal(SentSettings, page.GetConnectionSettingsJson());
            var settings = SentSettings!.ToConnectionSettings();
            Assert.Equal("server", settings.Server);
            Assert.Equal("Sales", settings.Database);
            Assert.Equal("secret", settings.Password);
            Assert.Equal("Connection successful.", GetResult(page));
        });
    }

    [Theory]
    [InlineData(AuthenticationEnum.Password, "_User name", true, false)]
    [InlineData(AuthenticationEnum.PasswordFile, "_User name", false, true)]
    [InlineData(AuthenticationEnum.Windows, "_User name (optional)", false, false)]
    [InlineData(AuthenticationEnum.NoPassword, "_User name", false, false)]
    public async Task OnlyTheFieldsOfTheAuthenticationAreShown(AuthenticationEnum authentication, string userName, bool hasPassword, bool hasFile)
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync(new ConnectionSettings { Password = "secret" });
            Find<ComboBox>(page, "Authentication").SelectedValue = authentication;
            await WaitForUiAsync();

            Assert.Equal(userName, Find<Label>(page, "UserNameLabel").Content);
            Assert.Equal(hasPassword, IsVisible(page, "PasswordField"));
            Assert.Equal(hasFile, IsVisible(page, "PasswordFileField"));
            Assert.Equal(hasPassword, page.GetConnectionSettingsJson().Contains("secret"));
        });
    }

    [Fact]
    public async Task SavedSettingsAreShown()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync(new ConnectionSettings { Port = 6000, Password = "secret", ClientKeyPassword = "key" });

            Assert.Equal("6000", Find<TextBox>(page, "Port").Text);
            Assert.Equal("secret", Find<PasswordBox>(page, "Password").Password);
            Assert.Equal("key", Find<PasswordBox>(page, "ClientKeyPassword").Password);
            Assert.Equal(EncryptionEnum.VerifyFull, Find<ComboBox>(page, "Encryption").SelectedValue);
        });
    }

    [Theory]
    [InlineData("ConnectTimeout")]
    [InlineData("Port")]
    public async Task TextInsteadOfANumberPreventsTheTest(string field)
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync(new ConnectionSettings());
            await TestAsync(page, true);
            SentSettings = null;

            Find<TextBox>(page, field).Text = "abc";
            Assert.False(GetConnectButton(page).IsEnabled);
            Click(page, "TestButton");
            Assert.Null(SentSettings);
            Assert.Equal("Enter the port and the timeouts as whole numbers.", GetResult(page));

            Find<TextBox>(page, field).Text = "20";
            await TestAsync(page, true);
            Assert.True(GetConnectButton(page).IsEnabled);
        });
    }

    [Fact]
    public async Task ResultIsIgnoredWhenTheSettingsChangedDuringTheTest()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync(new ConnectionSettings());
            Click(page, "TestButton");
            Assert.False(Find<Button>(page, "TestButton").IsEnabled);
            Find<TextBox>(page, "Server").Text = "other";
            TestResult.SetResult((true, null));
            await WaitForUiAsync();

            Assert.Empty(GetResult(page));
            Assert.False(GetConnectButton(page).IsEnabled);
            Assert.True(Find<Button>(page, "TestButton").IsEnabled);
        });
    }

    [Fact]
    public async Task FailuresAreShownInThePage()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync(new ConnectionSettings());
            await TestAsync(page, false);
            Assert.Equal("Refused.", GetResult(page));
            Assert.False(GetConnectButton(page).IsEnabled);

            GetNames = () => throw new InvalidOperationException("Unreachable.");
            Click(page, "ListButton");
            await WaitForUiAsync();
            Assert.Equal("Unreachable.", GetResult(page));
            Assert.True(Find<Button>(page, "ListButton").IsEnabled);
        });
    }

    [Fact]
    public async Task DatabasesOfTheServerCanBeSelected()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync(new ConnectionSettings());
            GetNames = () => Task.FromResult<IList<string>>(["Archive", "Sales"]);
            Click(page, "ListButton");
            await WaitForUiAsync();

            var list = Find<ComboBox>(page, "Database");
            Assert.Equal(["Archive", "Sales"], list.Items.Cast<string>());
            Assert.Equal("Sales", list.Text);

            list.SelectedItem = "Archive";
            await WaitForUiAsync();
            Assert.Equal("Archive", page.GetConnectionSettingsJson().ToConnectionSettings().Database);
            Assert.Equal("Archive", page.GetDatabaseName());
        });
    }

    [Fact]
    public async Task ProposedNameFollowsTheDatabaseUntilTheUserChangesIt()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync(new ConnectionSettings());
            Assert.Equal("Sales", page.GetDatabaseName());

            Find<ComboBox>(page, "Database").Text = "used";
            Assert.Equal("used-2", page.GetDatabaseName());

            Find<TextBox>(page, "DatabaseName").Text = " My name ";
            Find<ComboBox>(page, "Database").Text = "other";
            Assert.Equal("My name", page.GetDatabaseName());

            await TestAsync(page, true);
            Find<TextBox>(page, "DatabaseName").Text = "used";
            Assert.False(GetConnectButton(page).IsEnabled);
            Assert.Equal("The name is used.", Find<TextBlock>(page, "NameError").Text);
        });
    }

    [Fact]
    public async Task EmptyPageShowsNoError()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = new Connection(new ConnectionSettings(), new NamingStub(), _ => TestResult.Task, _ => GetNames());
            await WaitForUiAsync();

            Assert.Empty(page.GetDatabaseName());
            Assert.Empty(Find<TextBlock>(page, "NameError").Text);
            Assert.False(GetConnectButton(page).IsEnabled);
        });
    }

    [Fact]
    public async Task SavedConnectionIsShownAndCanBeKeptWithoutATest()
    {
        await RunOnUiThreadAsync(async () =>
        {
            async Task<Connection> CreateAsync(string path)
            {
                var created = new Connection(new ConnectionSettings { Server = path, Database = "shop", UserName = "user", Password = "secret" }, new NamingStub { CurrentName = "My name" }, _ => Task.FromResult((true, (string?)null)), _ => GetNames());
                await WaitForUiAsync();
                return created;
            }

            var page = await CreateAsync("saved");
            var saved = page.GetConnectionSettingsJson();
            Assert.Equal("My name", page.GetDatabaseName());
            Assert.Equal("Save", AutomationProperties.GetName(GetConnectButton(page)));
            Assert.True(GetConnectButton(page).IsEnabled);

            // A new name does not need a test, but other settings do.
            ((TextBox)page.FindName("DatabaseName")).Text = "used";
            Assert.False(GetConnectButton(page).IsEnabled);
            ((TextBox)page.FindName("DatabaseName")).Text = "Other name";
            Assert.True(GetConnectButton(page).IsEnabled);
            ((TextBox)page.FindName("Server")).Text = "changed";
            await WaitForUiAsync();
            Assert.False(GetConnectButton(page).IsEnabled);
            Assert.Equal("Other name", page.GetDatabaseName());
            ((TextBox)page.FindName("Server")).Text = "saved";
            await WaitForUiAsync();
            Assert.True(GetConnectButton(page).IsEnabled);
            Assert.Equal(saved, page.GetConnectionSettingsJson());

            Assert.Contains("secret", saved);
            ((PasswordBox)page.FindName("Password")).Password = "another";
            Assert.False(GetConnectButton(page).IsEnabled);

            // These settings could not be read, so they are entered again.
            Assert.False(GetConnectButton(await CreateAsync("")).IsEnabled);
        });
    }

    private async Task<Connection> CreatePageAsync(ConnectionSettings settings)
    {
        settings.Server = "server";
        settings.Database = "Sales";
        settings.UserName = "user";
        var page = new Connection(settings, new NamingStub(), json =>
        {
            SentSettings = json;
            return TestResult.Task;
        }, _ => GetNames());
        await WaitForUiAsync();
        return page;
    }

    private async Task TestAsync(Connection page, bool success)
    {
        TestResult = new();
        Click(page, "TestButton");
        TestResult.SetResult((success, success ? null : "Refused."));
        await WaitForUiAsync();
    }

    private class NamingStub : IDatabaseNaming
    {
        public string? CurrentName { get; set; }

        public string Propose(string baseName) => baseName == "used" ? "used-2" : baseName;

        public string? GetError(string name) => name switch
        {
            "" => "Enter a name.",
            "used" => "The name is used.",
            _ => null
        };
    }

    private static T Find<T>(Connection page, string name) => (T)page.FindName(name);
    private static Button GetConnectButton(Connection page) => (Button)page.Resources["ConnectButton"];
    private static string GetResult(Connection page) => Find<TextBlock>(page, "TestResult").Text;

    private static bool IsVisible(Connection page, string field) => Find<StackPanel>(page, field).Visibility == Visibility.Visible;

    private static void Click(Connection page, string button)
    {
        Find<Button>(page, button).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    // Bindings and continuations use the dispatcher queue.
    private static async Task WaitForUiAsync()
    {
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static Task RunOnUiThreadAsync(Func<Task> action)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    await action();
                    result.SetResult();
                }
                catch (Exception error)
                {
                    result.SetException(error);
                }
                finally
                {
                    dispatcher.InvokeShutdown();
                }
            });
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return result.Task;
    }
}
