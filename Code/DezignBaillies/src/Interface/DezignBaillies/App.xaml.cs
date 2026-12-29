using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Bootstrap;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Views;

namespace DezignBaillies
{
    public partial class App : System.Windows.Application
    {
        private IDisposable? _serviceProvider;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var services = new ServiceCollection();
            services.Initialize(InterfaceTypeEnum.Wpf);
            services.AddSingleton<SettingsAdapter>();
            services.AddSingleton<ModulesAdapter>();
            services.AddSingleton<ConnectionsAdapter>();
            services.AddSingleton<DatabasesAdapter>();
            services.AddSingleton<AnalysisAdapter>();
            services.AddSingleton<DiagramAdapter>();
            services.AddSingleton<MainWindow>();

            ServiceProvider serviceProvider = services.BuildServiceProvider();
            _serviceProvider = serviceProvider;

            // The first use of Entity Framework is slow, so it does not wait for the modules and the window.
            var preparation = serviceProvider.GetRequiredService<DatabasesAdapter>().PrepareStorageAsync();
            await serviceProvider.InitializeModulesAsync();

            var mainWindow = serviceProvider.GetRequiredService<MainWindow>();


            await mainWindow.LoadThemeAsync();
            mainWindow.Show();
            await mainWindow.LoadPanelsAsync();
            await mainWindow.LoadDatabasesAsync(preparation);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _serviceProvider?.Dispose();

            base.OnExit(e);
        }

    }
}
