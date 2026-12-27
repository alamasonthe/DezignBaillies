using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Bootstrap;
using DezignBaillies.Adapters;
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
            services.Initialize(ActivateContribution);
            services.AddSingleton<SettingsAdapter>();
            services.AddSingleton<ModulesAdapter>();
            services.AddSingleton<MainWindow>();

            ServiceProvider serviceProvider = services.BuildServiceProvider();
            _serviceProvider = serviceProvider;
            await serviceProvider.InitializeModulesAsync();

            var mainWindow = serviceProvider.GetRequiredService<MainWindow>();


            await mainWindow.LoadThemeAsync();
            mainWindow.Show();
        }

        private object ActivateContribution(IServiceProvider provider, Type implementation)
        {
            object Create() => ActivatorUtilities.CreateInstance(provider, implementation);

            if (!typeof(DispatcherObject).IsAssignableFrom(implementation))
                return Create();

            if (Dispatcher.HasShutdownStarted)
                throw new InvalidOperationException("The application dispatcher is shutting down.");

            return Dispatcher.CheckAccess() ? Create() : Dispatcher.Invoke<object>(Create);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _serviceProvider?.Dispose();

            base.OnExit(e);
        }

    }
}
