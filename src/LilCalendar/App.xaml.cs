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
        Log.Info($"LilCalendar {typeof(App).Assembly.GetName().Version} starting");

        var (sample, failure) = ParseArguments(args);

        singleInstance = SingleInstance.TryStart(() => Dispatcher.BeginInvoke(() => window?.BringToFront()));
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
        var factory = new ConnectionFactory(
            settings, store, () => new WindowInteropHelper(mainWindow).Handle, TimeProvider.System, failure);
        var viewModel = new MainViewModel(factory.Create(sample), factory, TimeProvider.System, Dispatcher);

        mainWindow.Attach(viewModel, settings, factory);
        viewModel.Initialize();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    /// <summary>Supports <c>--sample</c> and <c>--sample-fail=offline|error|auth|busy|denied</c> for demos and testing.</summary>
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
                    "auth" => CalendarErrorKind.SignInRequired,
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
