using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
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

    private async Task<Connection> CreatePageAsync()
    {
        var settings = new ConnectionSettings { DatabaseFilePath = "known.db" };
        var page = new Connection(settings, settings.ToJson, () =>
        {
            TestedSettings = settings.ToJson();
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
