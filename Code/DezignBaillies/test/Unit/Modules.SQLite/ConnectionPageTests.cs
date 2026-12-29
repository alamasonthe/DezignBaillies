using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using DezignBaillies.Contracts.Databases;
using SQLite;
using SQLiteWPF;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ConnectionPageTests
{
    private string? TestedSettings { get; set; }
    private TaskCompletionSource<(bool Success, string? ErrorMessage)> Test { get; set; } = new();

    [Fact]
    public async Task ConnectIsEnabledOnlyForASuccessfullyTestedPath()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync();
            Assert.False(GetConnectButton(page).IsEnabled);
            Assert.Equal("known.db", GetPath(page).Text);

            GetPath(page).Text = "first.db";
            Click(page);
            Assert.Equal("""{"DatabaseFilePath":"first.db"}""", TestedSettings);
            Assert.Equal(TestedSettings, page.GetConnectionSettingsJson());
            Assert.False(GetTestButton(page).IsEnabled);
            Assert.False(GetConnectButton(page).IsEnabled);

            await FinishTestAsync(true, null);
            Assert.True(GetTestButton(page).IsEnabled);
            Assert.True(GetConnectButton(page).IsEnabled);
            Assert.Equal("Connection successful.", GetResult(page));

            GetPath(page).Text = "second.db";
            Assert.False(GetConnectButton(page).IsEnabled);
            Assert.Empty(GetResult(page));
        });
    }

    [Fact]
    public async Task FailedTestShowsItsError()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync();
            Click(page);
            await FinishTestAsync(false, "Not a database.");

            Assert.Equal("Not a database.", GetResult(page));
            Assert.False(GetConnectButton(page).IsEnabled);
            Assert.True(GetTestButton(page).IsEnabled);
        });
    }

    [Fact]
    public async Task UnexpectedErrorIsShownInThePage()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync();
            Click(page);
            Test.SetException(new InvalidOperationException("Unexpected."));
            await WaitForUiAsync();

            Assert.Equal("Unexpected.", GetResult(page));
            Assert.False(GetConnectButton(page).IsEnabled);
        });
    }

    [Fact]
    public async Task ResultIsIgnoredWhenThePathChangedDuringTheTest()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync();
            Click(page);
            GetPath(page).Text = "changed.db";
            await FinishTestAsync(true, null);

            Assert.Empty(GetResult(page));
            Assert.False(GetConnectButton(page).IsEnabled);
            Assert.True(GetTestButton(page).IsEnabled);
        });
    }

    [Fact]
    public async Task ProposedNameFollowsTheFileUntilTheUserChangesIt()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync();
            Assert.Equal("known", page.GetDatabaseName());

            GetPath(page).Text = @"C:\Data\used.db";
            Assert.Equal("used-2", page.GetDatabaseName());

            GetName(page).Text = " My name ";
            GetPath(page).Text = "other.db";
            Assert.Equal("My name", page.GetDatabaseName());

            GetName(page).Text = "";
            Assert.Equal("Enter a name.", GetNameError(page));
            GetPath(page).Text = "last.db";
            Assert.Equal("last", page.GetDatabaseName());
            Assert.Empty(GetNameError(page));
        });
    }

    [Fact]
    public async Task ConnectRequiresASuccessfulTestAndAFreeName()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync();
            GetName(page).Text = "used";
            Assert.Equal("The name is used.", GetNameError(page));
            Click(page);
            await FinishTestAsync(true, null);
            Assert.False(GetConnectButton(page).IsEnabled);

            GetName(page).Text = "free";
            Assert.True(GetConnectButton(page).IsEnabled);
            Assert.Equal("Connection successful.", GetResult(page));

            GetName(page).Text = "";
            Assert.False(GetConnectButton(page).IsEnabled);
        });
    }

    [Fact]
    public async Task EmptyPageShowsNoError()
    {
        await RunOnUiThreadAsync(async () =>
        {
            var page = await CreatePageAsync("");
            Assert.Empty(page.GetDatabaseName());
            Assert.Empty(GetNameError(page));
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
                var created = new Connection(new ConnectionSettings { DatabaseFilePath = path }, new NamingStub { CurrentName = "My name" }, _ => Task.FromResult((true, (string?)null)));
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
            ((TextBox)page.FindName("FilePath")).Text = "changed";
            await WaitForUiAsync();
            Assert.False(GetConnectButton(page).IsEnabled);
            Assert.Equal("Other name", page.GetDatabaseName());
            ((TextBox)page.FindName("FilePath")).Text = "saved";
            await WaitForUiAsync();
            Assert.True(GetConnectButton(page).IsEnabled);
            Assert.Equal(saved, page.GetConnectionSettingsJson());

            // These settings could not be read, so they are entered again.
            Assert.False(GetConnectButton(await CreateAsync("")).IsEnabled);
        });
    }

    private async Task<Connection> CreatePageAsync(string path = "known.db")
    {
        var settings = new ConnectionSettings { DatabaseFilePath = path };
        var page = new Connection(settings, new NamingStub(), json =>
        {
            TestedSettings = json;
            return Test.Task;
        });
        await WaitForUiAsync();
        return page;
    }

    private async Task FinishTestAsync(bool success, string? errorMessage)
    {
        Test.SetResult((success, errorMessage));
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

    private static TextBox GetName(Connection page) => (TextBox)page.FindName("DatabaseName");
    private static string GetNameError(Connection page) => ((TextBlock)page.FindName("NameError")).Text;
    private static TextBox GetPath(Connection page) => (TextBox)page.FindName("FilePath");
    private static Button GetTestButton(Connection page) => (Button)page.FindName("TestButton");
    private static Button GetConnectButton(Connection page) => (Button)page.Resources["ConnectButton"];
    private static string GetResult(Connection page) => ((TextBlock)page.FindName("TestResult")).Text;

    private static void Click(Connection page)
    {
        GetTestButton(page).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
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
