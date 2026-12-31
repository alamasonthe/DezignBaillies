using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Bootstrap;
using DezignBaillies.Adapters;
using DezignBaillies.Services;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.ViewModels;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Views;
using DezignBaillies.Views.DialogHost;

namespace DezignBaillies
{
    public partial class App : System.Windows.Application
    {
        private IDisposable? _serviceProvider;

        // Runs before any other code of the application needs a library.
        static App()
        {
            AssemblyResolverService.Register();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var services = new ServiceCollection();
            services.Initialize(InterfaceTypeEnum.Wpf);
            AddInterface(services);

            ServiceProvider serviceProvider = services.BuildServiceProvider();
            _serviceProvider = serviceProvider;

            // The first use of Entity Framework is slow, so it does not wait for the modules and the window.
            var preparation = serviceProvider.GetRequiredService<DatabasesService>().PrepareStorageAsync();
            await serviceProvider.InitializeModulesAsync();

            var mainWindow = serviceProvider.GetRequiredService<MainWindow>();
            await mainWindow.LoadThemeAsync();
            mainWindow.Show();
            await mainWindow.LoadPanelsAsync();
            await mainWindow.LoadDatabasesAsync(preparation);
        }

        /// <summary>Everything that the window needs, besides the domain.</summary>
        public static void AddInterface(IServiceCollection services)
        {
            services.AddSingleton<UserPreferencesService>();
            services.AddSingleton<ModulesAdapter>();
            services.AddSingleton<ConnectionsService>();
            services.AddSingleton<DatabasesService>();
            services.AddSingleton<AnalysisService>();
            services.AddSingleton<DiagramService>();
            services.AddSingleton<ObjectContentService>();
            services.AddSingleton<DocumentationService>();
            services.AddSingleton<StatusService>();
            services.AddSingleton<IMessageDialog, MessageDialog>();
            services.AddSingleton<IFileDialog, FileDialog>();
            services.AddSingleton<IConnectionDialog, ConnectionDialog>();
            services.AddSingleton<PanelsViewModel>();
            services.AddSingleton<DatabaseListViewModel>();
            services.AddSingleton<ViewModelFactory>();
            services.AddSingleton<SavedDatabasesViewModel>();
            services.AddSingleton<MainWindow>();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _serviceProvider?.Dispose();

            base.OnExit(e);
        }

    }
}
