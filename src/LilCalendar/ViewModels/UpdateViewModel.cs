using System.Net;
using System.Net.Http;
using System.Windows.Input;
using System.Windows.Threading;
using LilCalendar.Core.Updates;
using LilCalendar.Infrastructure;

namespace LilCalendar.ViewModels;

internal enum UpdateCheckState
{
    NotChecked,
    Checking,
    UpToDate,
    NoReleases,
    Available,
    Failed,
}

/// <summary>
/// Asks GitHub for the latest release about once a day, in the background and well after startup. The answer is
/// saved, so "update available" shows right away the next time LilCalendar starts, without waiting for the network.
/// </summary>
internal sealed class UpdateViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan TimerInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan CheckEvery = TimeSpan.FromDays(1);

    private static GitHubReleaseClient? client;

    private readonly AppSettings settings;
    private readonly TimeProvider time;
    private readonly DispatcherTimer timer;
    private readonly RelayCommand checkNowCommand;
    private CancellationTokenSource? checkCts;
    private ReleaseInfo? latest;
    private UpdateCheckState state;
    private bool disposed;

    public UpdateViewModel(AppSettings settings, TimeProvider time, Dispatcher dispatcher)
    {
        this.settings = settings;
        this.time = time;
        latest = RestoreLatest(settings);
        state = settings.UpdateCheckedAt is null ? UpdateCheckState.NotChecked : StateFor(latest);

        checkNowCommand = new RelayCommand(() => _ = CheckAsync(), () => state != UpdateCheckState.Checking);
        OpenReleaseCommand = new RelayCommand(() => Browser.Open(latest?.PageUrl ?? AppInfo.Releases));
        timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = FirstCheckDelay };
        timer.Tick += OnTimerTick;
    }

    public string CurrentVersion => AppInfo.DisplayVersion;

    public UpdateCheckState State
    {
        get => state;
        private set
        {
            if (SetProperty(ref state, value))
            {
                OnPropertyChanged(nameof(IsChecking));
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(LastCheckedText));
                OnPropertyChanged(nameof(IsUpdateAvailable));
                OnPropertyChanged(nameof(LatestVersion));
                OnPropertyChanged(nameof(MoreOptionsToolTip));
                checkNowCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsChecking => state == UpdateCheckState.Checking;

    /// <summary>True when a release newer than this build is known, even if the latest check failed.</summary>
    public bool IsUpdateAvailable => latest?.IsNewerThan(AppInfo.Version) == true;

    public string? LatestVersion => latest?.Version.ToString(3);

    public string MoreOptionsToolTip => IsUpdateAvailable ? $"More options (version {LatestVersion} is available)" : "More options";

    public string StatusText => state switch
    {
        UpdateCheckState.Checking => "Checking for updates…",
        UpdateCheckState.UpToDate => "You have the latest version.",
        UpdateCheckState.NoReleases => "No releases have been published yet.",
        UpdateCheckState.Available => $"Version {LatestVersion} is available.",
        UpdateCheckState.Failed => IsUpdateAvailable
            ? $"Version {LatestVersion} is available. (The latest check didn't finish.)"
            : "Couldn't check for updates. Check your internet connection and try again.",
        _ => CheckAutomatically ? "LilCalendar checks for updates once a day." : "Automatic update checks are off.",
    };

    public string? LastCheckedText => settings.UpdateCheckedAt is { } checkedAt ? $"Last checked {DescribeWhen(checkedAt)}" : null;

    /// <summary>Whether LilCalendar checks for updates on its own. "Check now" works either way.</summary>
    public bool CheckAutomatically
    {
        get => !settings.DisableUpdateCheck;
        set
        {
            if (value == CheckAutomatically)
            {
                return;
            }

            settings.DisableUpdateCheck = !value;
            settings.Save();
            Log.Info(value ? "Automatic update checks turned on" : "Automatic update checks turned off");
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusText));
            if (value && IsDue())
            {
                _ = CheckAsync();
            }
        }
    }

    public ICommand CheckNowCommand => checkNowCommand;

    public ICommand OpenReleaseCommand { get; }

    /// <summary>Starts the background checks; call once the first frame is on screen.</summary>
    public void Start()
    {
        if (!disposed)
        {
            timer.Start();
        }
    }

    public async Task CheckAsync()
    {
        if (disposed || state == UpdateCheckState.Checking)
        {
            return;
        }

        State = UpdateCheckState.Checking;
        using var cts = new CancellationTokenSource();
        checkCts = cts;
        try
        {
            client ??= new GitHubReleaseClient(CreateHttpClient(), AppInfo.Repository);
            var release = await client.GetLatestAsync(cts.Token);
            latest = release;
            settings.UpdateCheckedAt = time.GetUtcNow();
            settings.LatestVersion = release?.Version.ToString(3);
            settings.LatestReleaseUrl = release?.PageUrl.AbsoluteUri;
            settings.Save();
            Log.Info(release is null ? "Update check: no published release" : $"Update check: latest release is {release.Version.ToString(3)}");
            State = StateFor(release);
        }
        catch (UpdateCheckException ex)
        {
            Log.Warn($"Update check failed: {ex.Message}{(ex.InnerException is { } inner ? $" ({inner.GetType().Name})" : string.Empty)}");
            State = UpdateCheckState.Failed;
        }
        catch (OperationCanceledException) when (disposed)
        {
        }
        finally
        {
            checkCts = null;
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        timer.Stop();
        checkCts?.Cancel();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        timer.Interval = TimerInterval;
        if (CheckAutomatically && IsDue())
        {
            _ = CheckAsync();
        }
    }

    private bool IsDue()
    {
        if (settings.UpdateCheckedAt is not { } checkedAt)
        {
            return true;
        }

        var age = time.GetUtcNow() - checkedAt;
        return age >= CheckEvery || age < TimeSpan.Zero;
    }

    private static UpdateCheckState StateFor(ReleaseInfo? release) =>
        release is null ? UpdateCheckState.NoReleases
        : release.IsNewerThan(AppInfo.Version) ? UpdateCheckState.Available
        : UpdateCheckState.UpToDate;

    private static ReleaseInfo? RestoreLatest(AppSettings settings)
    {
        if (ReleaseInfo.ParseTag(settings.LatestVersion) is not { } version)
        {
            return null;
        }

        var page = Uri.TryCreate(settings.LatestReleaseUrl, UriKind.Absolute, out var url)
            && url.Scheme == Uri.UriSchemeHttps
            && url.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                ? url
                : AppInfo.Releases;
        return new ReleaseInfo(version, page);
    }

    private string DescribeWhen(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, time.LocalTimeZone).DateTime;
        var today = TimeZoneInfo.ConvertTime(time.GetUtcNow(), time.LocalTimeZone).Date;
        var day = local.Date == today ? "today"
            : local.Date == today.AddDays(-1) ? "yesterday"
            : DisplayFormat.MonthDay(local);
        return $"{day} at {DisplayFormat.Time(local)}";
    }

    private static HttpClient CreateHttpClient()
    {
        var http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);
        return http;
    }
}
