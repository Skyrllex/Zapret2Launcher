using System.Windows;
using System.Windows.Threading;
using Zapret2Launcher.Services;

namespace Zapret2Launcher;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Log.Init();
        DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainException;
        TaskScheduler.UnobservedTaskException += OnTaskException;
        base.OnStartup(e);
    }

    private void OnDispatcherException(object s, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("UI-исключение", e.Exception);
        MessageBox.Show(e.Exception.Message, "Ошибка",
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnDomainException(object s, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex) Log.Error("Фатальная ошибка", ex);
    }

    private void OnTaskException(object? s, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error("Task-исключение", e.Exception);
        e.SetObserved();
    }
}