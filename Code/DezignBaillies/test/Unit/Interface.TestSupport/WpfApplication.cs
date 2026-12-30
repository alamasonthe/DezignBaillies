using System.Runtime.ExceptionServices;
using System.Windows.Threading;

namespace TestSupport;

/// <summary>The real application, without its main window. WPF allows only one in each process.</summary>
public static class WpfApplication
{
    public static void Run(Action<DezignBaillies.App> check)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = new DezignBaillies.App();
                try
                {
                    app.InitializeComponent();
                    check(app);
                }
                finally
                {
                    app.Shutdown();
                }
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    /// <summary>Waits for a check in the thread of the application, which continues to work.</summary>
    public static void Wait(Func<Task> check)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var frame = new DispatcherFrame();
        var task = check();
        task.ContinueWith(_ => frame.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
        Dispatcher.PushFrame(frame);
        task.GetAwaiter().GetResult();
    }
}
