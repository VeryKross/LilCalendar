using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using LilCalendar.Core;
using LilCalendar.Core.Caching;
using LilCalendar.Infrastructure;
using LilCalendar.Services;
using LilCalendar.ViewModels;
using Microsoft.Win32;

namespace LilCalendar;

public partial class App : Application
{
    private SingleInstance? singleInstance;
    private MainWindow? window;
    private int themeChangePending;
    private volatile bool closing;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            Start(e.Args);
        }
        catch (Exception ex)
        {
            Log.Error("Startup failed", ex);
            MessageBox.Show(
                $"LilCalendar couldn't start.\n\n{ex.Message}",
                "LilCalendar",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        singleInstance?.Dispose();
        Log.Info($"Exit with code {e.ApplicationExitCode}");
        base.OnExit(e);
    }

    private void Start(string[] args)
    {
        Log.Info($"LilCalendar {AppInfo.InformationalVersion} starting");

        var (sample, failure) = ParseArguments(args);

        singleInstance = SingleInstance.TryStart(OnLaunchedAgain);
        if (singleInstance is null)
        {
            Log.Info("Another instance is running; asked it to come forward");
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Unobserved task exception", args.Exception.GetBaseException());
            args.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled exception", args.ExceptionObject as Exception);

        ThemeManager.Apply(Resources);
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));

        // SystemEvents spins up a hidden window on its own thread; keep that off the path to the first frame.
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged);

        var settings = AppSettings.Load();
        var store = new SnapshotStore(AppPaths.CacheDirectory, DataProtection.Protect, DataProtection.Unprotect);

        var mainWindow = new MainWindow();
        window = mainWindow;
        var factory = new ConnectionFactory(settings, store, TimeProvider.System, failure);
        var updates = new UpdateViewModel(settings, TimeProvider.System, Dispatcher);
        var viewModel = new MainViewModel(factory.Create(sample), factory, updates, TimeProvider.System, Dispatcher);

        mainWindow.Attach(viewModel, settings, factory);
        mainWindow.Closing += OnMainWindowClosing;
        viewModel.Initialize();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    /// <summary>Runs on a thread-pool thread when LilCalendar is launched while this instance is running.</summary>
    private void OnLaunchedAgain()
    {
        if (closing)
        {
            Relaunch();
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (closing)
            {
                Relaunch();
            }
            else
            {
                window?.BringToFront();
            }
        });
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (e.Cancel)
        {
            return;
        }

        // The window closes whenever you switch apps, so the next launch may come while this process is still exiting.
        // Give up the single-instance slot now so that launch opens a new window instead of signaling this one.
        closing = true;
        singleInstance?.Dispose();
        singleInstance = null;
    }

    /// <summary>A launch that signaled this instance just as it began closing would otherwise show nothing.</summary>
    private static void Relaunch()
    {
        Log.Info("Launched again while closing; starting a new instance");
        try
        {
            if (Environment.ProcessPath is { } path)
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = false })?.Dispose();
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Log.Error("Couldn't start a new instance", ex);
        }
    }

    /// <summary>Supports <c>--sample</c> and <c>--sample-fail=offline|error|busy|denied</c> for demos and testing.</summary>
    private static (bool Sample, CalendarErrorKind? Failure) ParseArguments(string[] args)
    {
        var sample = false;
        CalendarErrorKind? failure = null;
        foreach (var arg in args)
        {
            if (arg.Equals("--sample", StringComparison.OrdinalIgnoreCase))
            {
                sample = true;
            }
            else if (arg.StartsWith("--sample-fail=", StringComparison.OrdinalIgnoreCase))
            {
                sample = true;
                failure = arg["--sample-fail=".Length..].ToLowerInvariant() switch
                {
                    "offline" => CalendarErrorKind.Offline,
                    "busy" => CalendarErrorKind.Throttled,
                    "denied" => CalendarErrorKind.AccessDenied,
                    _ => CalendarErrorKind.ServiceError,
                };
            }
        }

        return (sample, failure);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unhandled UI exception", e.Exception);
        e.Handled = true;
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color
            or UserPreferenceCategory.VisualStyle or UserPreferenceCategory.Accessibility))
        {
            return;
        }

        if (Interlocked.Exchange(ref themeChangePending, 1) == 1)
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            Interlocked.Exchange(ref themeChangePending, 0);
            ThemeManager.Apply(Resources);
            foreach (Window open in Windows)
            {
                NativeMethods.SetDarkTitleBar(new WindowInteropHelper(open).Handle, ThemeManager.IsDark);
            }
        });
    }
}
