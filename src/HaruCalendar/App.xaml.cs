using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace HaruCalendar;

public partial class App : System.Windows.Application
{
    private const string InstanceMutexName = @"Local\VEGA.VisualEventGuidanceAssistant.Instance";
    private const string ActivationEventName = @"Local\VEGA.VisualEventGuidanceAssistant.Activate";
    private Mutex? _instanceMutex;
    private EventWaitHandle? _activationEvent;
    private RegisteredWaitHandle? _activationWait;

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceMutex = new Mutex(true, InstanceMutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            using var activationSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
            activationSignal.Set();
            Shutdown();
            return;
        }

        _activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
        _activationWait = ThreadPool.RegisterWaitForSingleObject(
            _activationEvent,
            (_, _) => Dispatcher.BeginInvoke(() =>
            {
                if (MainWindow is MainWindow window)
                {
                    window.EnterInteractionMode();
                }
            }),
            null,
            Timeout.Infinite,
            false);

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _activationWait?.Unregister(null);
        _activationEvent?.Dispose();
        if (_instanceMutex is not null)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // 소유권이 없는 비정상 종료 경로에서는 해제할 수 없다.
            }

            _instanceMutex.Dispose();
        }

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteCrashLog(e.Exception);
        e.Handled = true;

        System.Windows.MessageBox.Show(
            "예기치 않은 오류가 발생했습니다. 일정 데이터는 보존됩니다.\n\n" +
            "오류 기록: %LocalAppData%\\HaruCalendar\\logs\\crash.log",
            "VEGA",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        Shutdown(-1);
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            WriteCrashLog(exception);
        }
    }

    private static void WriteCrashLog(Exception exception)
    {
        try
        {
            var logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HaruCalendar",
                "logs");
            Directory.CreateDirectory(logDirectory);

            var entry = $"[{DateTimeOffset.Now:O}]{Environment.NewLine}{exception}{Environment.NewLine}{new string('-', 72)}{Environment.NewLine}";
            File.AppendAllText(Path.Combine(logDirectory, "crash.log"), entry);
        }
        catch
        {
            // 오류 기록 실패가 원래 예외 처리를 방해하지 않도록 한다.
        }
    }
}
