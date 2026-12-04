using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Threading;
using LilCalendar.Core;
using LilCalendar.Core.Caching;
using LilCalendar.Core.Graph;
using LilCalendar.Infrastructure;
using LilCalendar.Services;
using Microsoft.Win32;

namespace LilCalendar.ViewModels;

internal enum ContentState
{
    Ready,
    Loading,
    Connect,
    Unavailable,
}

internal enum StatusTone
{
    Normal,
    Warning,
    Error,
}

/// <summary>
/// Drives the day view. The cached snapshot for a date is shown immediately; a refresh then runs in the
/// background and its result is applied only if the user is still looking at the same date and account.
/// </summary>
internal sealed class MainViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ActivationRefreshAfter = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PrefetchInterval = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan PrefetchRetryAfterFailure = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan PeriodicRefresh = TimeSpan.FromMinutes(5);

    private readonly ConnectionFactory factory;
    private readonly TimeProvider time;
    private readonly DispatcherTimer minuteTimer;
    private readonly DispatcherTimer refreshTimer;
    private readonly Dispatcher dispatcher;

    private ICalendarConnection connection;
    private DateOnly today;
    private DateOnly selectedDate;
    private DaySnapshot? snapshot;
    private DaySchedule schedule;
    private int requestId;
    private CancellationTokenSource? refreshCts;
    private CancellationTokenSource? prefetchCts;
    private bool refreshInFlight;
    private bool prefetchInFlight;
    private bool connecting;
    private bool signingIn;
    private ConnectResult? connectResult;
    private CalendarSourceException? lastError;
    private DateTimeOffset? lastSuccess;
    private DateTimeOffset lastPrefetch = DateTimeOffset.MinValue;
    private bool scrollPending;
    private bool allDayExpanded;
    private bool started;
    private bool disposed;
    private IReadOnlyList<EventItemViewModel> allDayItems = [];

    private string dateHeading = string.Empty;
    private bool isTodaySelected;
    private IReadOnlyList<WeekDayViewModel> weekDays = [];
    private WeekDayViewModel? selectedWeekDay;
    private IReadOnlyList<EventItemViewModel> allDayEvents = [];
    private IReadOnlyList<EventItemViewModel> timedEvents = [];
    private IReadOnlyList<HourMark> hourMarks = [];
    private double totalMinutes = 1440;
    private double nowMinute = double.NaN;
    private string nowLabel = string.Empty;
    private EventItemViewModel? selectedEvent;
    private ContentState state = ContentState.Loading;
    private string overlayTitle = string.Empty;
    private string overlayMessage = string.Empty;
    private string? overlayPrimaryText;
    private ICommand? overlayPrimaryCommand;
    private string? overlaySecondaryText;
    private ICommand? overlaySecondaryCommand;
    private string statusText = string.Empty;
    private string? statusDetail;
    private StatusTone statusTone;
    private string? statusActionText;
    private ICommand? statusActionCommand;
    private bool isRefreshing;

    public MainViewModel(ICalendarConnection connection, ConnectionFactory factory, TimeProvider time, Dispatcher dispatcher)
    {
        this.connection = connection;
        this.factory = factory;
        this.time = time;
        this.dispatcher = dispatcher;
        schedule = DaySchedule.Build(DateOnly.FromDateTime(DateTime.Today), time.LocalTimeZone, []);

        MonthPicker = new MonthPickerViewModel(date => SelectDate(date));
        PreviousDayCommand = new RelayCommand(() => SelectDate(selectedDate.AddDays(-1)));
        NextDayCommand = new RelayCommand(() => SelectDate(selectedDate.AddDays(1)));
        PreviousWeekCommand = new RelayCommand(() => SelectDate(selectedDate.AddDays(-7)));
        NextWeekCommand = new RelayCommand(() => SelectDate(selectedDate.AddDays(7)));
        TodayCommand = new RelayCommand(GoToToday);
        RefreshCommand = new RelayCommand(RequestRefresh);
        SignInCommand = new RelayCommand(() => _ = SignInAsync());
        SignOutCommand = new RelayCommand(() => _ = SignOutAsync());
        ToggleSampleCommand = new RelayCommand(() => ReplaceConnection(factory.Create(sample: !IsSampleMode)));
        ToggleAllDayCommand = new RelayCommand(() =>
        {
            allDayExpanded = !allDayExpanded;
            UpdateAllDay();
        });
        CloseDetailsCommand = new RelayCommand(() => SelectedEvent = null);
        OpenConnectionSettingsCommand = new RelayCommand(() => OpenConnectionSettingsRequested?.Invoke());

        minuteTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
        minuteTimer.Tick += (_, _) => OnMinuteTick();
        refreshTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = PeriodicRefresh };
        refreshTimer.Tick += (_, _) =>
        {
            if (!IsWindowMinimized)
            {
                RequestRefresh();
            }
        };
    }

    /// <summary>Asks the view to scroll the timeline so that this minute of the day is near the top.</summary>
    public event Action<double>? ScrollRequested;

    public Action? OpenConnectionSettingsRequested { get; set; }

    public bool IsWindowMinimized { get; set; }

    public DateOnly Today => today;

    public DateOnly SelectedDate => selectedDate;

    public MonthPickerViewModel MonthPicker { get; }

    public ICommand PreviousDayCommand { get; }

    public ICommand NextDayCommand { get; }

    public ICommand PreviousWeekCommand { get; }

    public ICommand NextWeekCommand { get; }

    public ICommand TodayCommand { get; }

    public ICommand RefreshCommand { get; }

    public ICommand SignInCommand { get; }

    public ICommand SignOutCommand { get; }

    public ICommand ToggleSampleCommand { get; }

    public ICommand ToggleAllDayCommand { get; }

    public ICommand CloseDetailsCommand { get; }

    public ICommand OpenConnectionSettingsCommand { get; }

    public string DateHeading
    {
        get => dateHeading;
        private set => SetProperty(ref dateHeading, value);
    }

    public bool IsTodaySelected
    {
        get => isTodaySelected;
        private set => SetProperty(ref isTodaySelected, value);
    }

    public IReadOnlyList<WeekDayViewModel> WeekDays
    {
        get => weekDays;
        private set => SetProperty(ref weekDays, value);
    }

    public WeekDayViewModel? SelectedWeekDay
    {
        get => selectedWeekDay;
        set
        {
            // The list box clears its selection when the week is replaced; keep the current day in that case.
            if (value is null || value == selectedWeekDay)
            {
                return;
            }

            SelectDate(value.Date);
        }
    }

    public IReadOnlyList<EventItemViewModel> AllDayEvents
    {
        get => allDayEvents;
        private set => SetProperty(ref allDayEvents, value);
    }

    public bool HasAllDayEvents => allDayItems.Count > 0;

    public bool HasAllDayOverflow => allDayItems.Count > 1;

    public string AllDayToggleText => allDayExpanded ? "Show less" : $"+{allDayItems.Count - 1} more";

    public string AllDayToggleAutomationName => allDayExpanded
        ? "Show fewer all-day events"
        : $"Show {allDayItems.Count - 1} more all-day events";

    public IReadOnlyList<EventItemViewModel> TimedEvents
    {
        get => timedEvents;
        private set => SetProperty(ref timedEvents, value);
    }

    public IReadOnlyList<HourMark> HourMarks
    {
        get => hourMarks;
        private set => SetProperty(ref hourMarks, value);
    }

    public double TotalMinutes
    {
        get => totalMinutes;
        private set => SetProperty(ref totalMinutes, value);
    }

    /// <summary>The current minute of the selected day, or NaN when the selected day isn't today.</summary>
    public double NowMinute
    {
        get => nowMinute;
        private set => SetProperty(ref nowMinute, value);
    }

    public string NowLabel
    {
        get => nowLabel;
        private set => SetProperty(ref nowLabel, value);
    }

    public EventItemViewModel? SelectedEvent
    {
        get => selectedEvent;
        set
        {
            if (SetProperty(ref selectedEvent, value))
            {
                OnPropertyChanged(nameof(IsDetailsOpen));
            }
        }
    }

    public bool IsDetailsOpen => selectedEvent is not null;

    public ContentState State
    {
        get => state;
        private set
        {
            if (SetProperty(ref state, value))
            {
                OnPropertyChanged(nameof(IsOverlayVisible));
                OnPropertyChanged(nameof(IsLoading));
            }
        }
    }

    public bool IsOverlayVisible => state != ContentState.Ready;

    public bool IsLoading => state == ContentState.Loading;

    public bool IsEmptyDay => state == ContentState.Ready && schedule.IsEmpty;

    public string OverlayTitle
    {
        get => overlayTitle;
        private set => SetProperty(ref overlayTitle, value);
    }

    public string OverlayMessage
    {
        get => overlayMessage;
        private set => SetProperty(ref overlayMessage, value);
    }

    public string? OverlayPrimaryText
    {
        get => overlayPrimaryText;
        private set => SetProperty(ref overlayPrimaryText, value);
    }

    public ICommand? OverlayPrimaryCommand
    {
        get => overlayPrimaryCommand;
        private set => SetProperty(ref overlayPrimaryCommand, value);
    }

    public string? OverlaySecondaryText
    {
        get => overlaySecondaryText;
        private set => SetProperty(ref overlaySecondaryText, value);
    }

    public ICommand? OverlaySecondaryCommand
    {
        get => overlaySecondaryCommand;
        private set => SetProperty(ref overlaySecondaryCommand, value);
    }

    public string StatusText
    {
        get => statusText;
        private set => SetProperty(ref statusText, value);
    }

    /// <summary>The full error message, shown as a tooltip on the status text.</summary>
    public string? StatusDetail
    {
        get => statusDetail;
        private set => SetProperty(ref statusDetail, value);
    }

    public StatusTone StatusTone
    {
        get => statusTone;
        private set => SetProperty(ref statusTone, value);
    }

    public string? StatusActionText
    {
        get => statusActionText;
        private set => SetProperty(ref statusActionText, value);
    }

    public ICommand? StatusActionCommand
    {
        get => statusActionCommand;
        private set => SetProperty(ref statusActionCommand, value);
    }

    public bool IsRefreshing
    {
        get => isRefreshing;
        private set => SetProperty(ref isRefreshing, value);
    }

    public bool IsSampleMode => connection.Kind == ConnectionKind.Sample;

    public bool IsMicrosoft365 => connection.Kind == ConnectionKind.Microsoft365;

    public bool IsSignedIn => connection.Kind == ConnectionKind.Microsoft365 && connection.Repository is not null;

    public string AccountMenuText => IsSignedIn
        ? connection.AccountName is { Length: > 0 } name ? $"Sign out ({name})" : "Sign out"
        : "Sign in…";

    public ICommand AccountMenuCommand => IsSignedIn ? SignOutCommand : SignInCommand;

    private TimeZoneInfo Zone => connection.Repository?.Zone ?? time.LocalTimeZone;

    /// <summary>Shows today from the local snapshot, synchronously, before the window first renders.</summary>
    public void Initialize()
    {
        today = TodayNow();
        selectedDate = today;
        BuildWeek();
        UpdateHeading();

        var cached = connection.Repository?.GetCached(today);
        Log.Info(cached is null ? "Snapshot miss" : $"Snapshot hit ({cached.Events.Count} events)");
        ApplySnapshot(cached, scroll: true);
    }

    /// <summary>Starts refreshing and the clocks; call once the first frame is on screen.</summary>
    public void Start()
    {
        if (started)
        {
            return;
        }

        started = true;
        ScheduleMinuteTick();
        minuteTimer.Start();
        refreshTimer.Start();
        SystemEvents.TimeChanged += OnSystemTimeChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        UpdateState();
        _ = ConnectAndRefreshAsync();
    }

    public void OnActivated()
    {
        if (started && !refreshInFlight && (lastSuccess is null || time.GetUtcNow() - lastSuccess > ActivationRefreshAfter))
        {
            RequestRefresh();
        }
    }

    public void GoToToday()
    {
        if (selectedDate == today)
        {
            RequestScroll();
            if (snapshot is null || time.GetUtcNow() - snapshot.FetchedAt > StaleAfter)
            {
                RequestRefresh();
            }

            return;
        }

        SelectDate(today);
    }

    public void SelectDate(DateOnly date, bool force = false)
    {
        if (date == selectedDate && !force)
        {
            return;
        }

        CancelRefresh();
        selectedDate = date;
        lastError = null;
        SelectedEvent = null;
        allDayExpanded = false;
        BuildWeek();
        UpdateHeading();

        var repository = connection.Repository;
        var cached = repository?.GetCached(date);
        ApplySnapshot(cached, scroll: true);
        if (started && repository is not null && (cached is null || time.GetUtcNow() - cached.FetchedAt > StaleAfter))
        {
            _ = RefreshAsync();
        }
    }

    public void RequestRefresh()
    {
        if (connection.Repository is null)
        {
            if (!connecting && !signingIn && connection.Kind == ConnectionKind.Microsoft365)
            {
                _ = ConnectAndRefreshAsync();
            }

            return;
        }

        _ = RefreshAsync();
    }

    public void ReplaceConnection(ICalendarConnection replacement)
    {
        CancelRefresh();
        CancelPrefetch();
        connection = replacement;
        connectResult = null;
        connecting = false;
        signingIn = false;
        OnPropertyChanged(nameof(IsSampleMode));
        OnPropertyChanged(nameof(IsMicrosoft365));
        Log.Info($"Connection changed to {replacement.Kind}");
        OnConnectionChanged();
        if (started)
        {
            _ = ConnectAndRefreshAsync();
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        minuteTimer.Stop();
        refreshTimer.Stop();
        SystemEvents.TimeChanged -= OnSystemTimeChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        CancelRefresh();
        CancelPrefetch();
    }

    private async Task ConnectAndRefreshAsync()
    {
        var current = connection;
        if (current.Repository is null)
        {
            if (current.Kind == ConnectionKind.NotConfigured)
            {
                UpdateState();
                return;
            }

            connecting = true;
            UpdateState();
            ConnectResult result;
            try
            {
                result = await current.EnsureConnectedAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                Log.Error("Connecting failed", ex);
                result = new ConnectResult(
                    ConnectStatus.Failed, new CalendarSourceException(CalendarErrorKind.ServiceError, "Couldn't connect to Microsoft 365.", ex));
            }

            if (current != connection || disposed)
            {
                return;
            }

            connecting = false;
            connectResult = result;
            Log.Info($"Connect result: {result.Status}{(result.Error is null ? string.Empty : " " + result.Error.Kind)}");
            OnConnectionChanged();
            if (result.Status != ConnectStatus.Ready)
            {
                return;
            }
        }

        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        var repository = connection.Repository;
        if (repository is null || refreshInFlight || disposed)
        {
            return;
        }

        var id = ++requestId;
        var cts = new CancellationTokenSource();
        refreshCts = cts;
        refreshInFlight = true;
        IsRefreshing = true;
        UpdateState();

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await repository.RefreshAsync(selectedDate, cts.Token);
            if (id != requestId)
            {
                return;
            }

            lastError = null;
            lastSuccess = time.GetUtcNow();
            Log.Info($"Refresh done in {stopwatch.ElapsedMilliseconds} ms ({result.Events.Count} events)");
            ApplySnapshot(result, scroll: scrollPending);
            RaiseAccountProperties();
            _ = PrefetchAsync(repository);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
        }
        catch (CalendarSourceException ex)
        {
            if (id == requestId)
            {
                lastError = ex;
                Log.Warn($"Refresh failed after {stopwatch.ElapsedMilliseconds} ms: {ex.Kind}");
            }
        }
        catch (Exception ex)
        {
            if (id == requestId)
            {
                lastError = new CalendarSourceException(CalendarErrorKind.ServiceError, "Something went wrong while loading your calendar.", ex);
                Log.Error("Refresh failed", ex);
            }
        }
        finally
        {
            if (id == requestId)
            {
                refreshInFlight = false;
                refreshCts = null;
                IsRefreshing = false;
                UpdateState();
            }

            cts.Dispose();
        }
    }

    /// <summary>Loads the days around today in one request so that nearby days open instantly, even offline.</summary>
    private async Task PrefetchAsync(CalendarRepository repository)
    {
        var startedAt = time.GetUtcNow();
        if (prefetchInFlight || startedAt - lastPrefetch < PrefetchInterval || disposed)
        {
            return;
        }

        prefetchInFlight = true;
        lastPrefetch = startedAt;
        var cts = new CancellationTokenSource();
        prefetchCts = cts;
        try
        {
            var anchor = today;
            var days = await repository.PrefetchAsync(anchor.AddDays(-1), anchor.AddDays(7), cts.Token);
            repository.PurgeOutside(anchor.AddDays(-7), anchor.AddDays(14));
            Log.Info($"Prefetched {days.Count} days");

            if (repository != connection.Repository || refreshInFlight || cts.IsCancellationRequested)
            {
                return;
            }

            var match = days.FirstOrDefault(d => d.Date == selectedDate);
            if (match is null)
            {
                return;
            }

            lastError = null;
            if (snapshot is not null && snapshot.Events.SequenceEqual(match.Events))
            {
                snapshot = match;
                UpdateState();
            }
            else
            {
                ApplySnapshot(match, scroll: scrollPending);
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            lastPrefetch = startedAt - PrefetchInterval + PrefetchRetryAfterFailure;
            Log.Warn($"Prefetch failed: {(ex is CalendarSourceException cse ? cse.Kind.ToString() : ex.GetType().Name)}");
        }
        finally
        {
            prefetchInFlight = false;
            if (prefetchCts == cts)
            {
                prefetchCts = null;
            }

            cts.Dispose();
        }
    }

    private async Task SignInAsync()
    {
        if (connection.Kind == ConnectionKind.NotConfigured)
        {
            OpenConnectionSettingsRequested?.Invoke();
            return;
        }

        if (signingIn)
        {
            return;
        }

        var current = connection;
        signingIn = true;
        UpdateState();
        ConnectResult result;
        try
        {
            result = await current.SignInInteractiveAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            Log.Error("Sign-in failed", ex);
            result = new ConnectResult(ConnectStatus.Failed, new CalendarSourceException(CalendarErrorKind.ServiceError, "Sign-in didn't work.", ex));
        }

        if (current != connection || disposed)
        {
            return;
        }

        signingIn = false;
        Log.Info($"Interactive sign-in: {result.Status}");
        if (result.Status == ConnectStatus.Ready)
        {
            connectResult = result;
            CancelRefresh();
            CancelPrefetch();
            OnConnectionChanged();
            await RefreshAsync();
            return;
        }

        if (result.Status == ConnectStatus.Failed)
        {
            if (connection.Repository is null)
            {
                connectResult = result;
            }
            else
            {
                lastError = result.Error;
            }
        }

        UpdateState();
    }

    private async Task SignOutAsync()
    {
        CancelRefresh();
        CancelPrefetch();
        try
        {
            await connection.SignOutAsync();
        }
        catch (Exception ex)
        {
            Log.Error("Sign-out failed", ex);
        }

        connectResult = new ConnectResult(ConnectStatus.SignInRequired);
        OnConnectionChanged();
    }

    private void OnConnectionChanged()
    {
        lastError = null;
        lastSuccess = null;
        lastPrefetch = DateTimeOffset.MinValue;
        ApplySnapshot(connection.Repository?.GetCached(selectedDate), scroll: snapshot is null);
        RaiseAccountProperties();
    }

    private void ApplySnapshot(DaySnapshot? value, bool scroll)
    {
        var zone = Zone;
        snapshot = value;
        schedule = DaySchedule.Build(selectedDate, zone, value?.Events ?? []);

        var timed = schedule.TimedEvents.Select(p => new EventItemViewModel(p.Event, selectedDate, zone, p)).ToList();
        allDayItems = schedule.AllDayEvents.Select(e => new EventItemViewModel(e, selectedDate, zone)).ToList();
        TimedEvents = timed;
        UpdateAllDay();
        HourMarks = schedule.HourMarks;
        TotalMinutes = schedule.TotalMinutes;

        if (SelectedEvent is { } selected)
        {
            SelectedEvent = timed.Concat(allDayItems).FirstOrDefault(i => i.Event.Id == selected.Event.Id);
        }

        UpdateNow();
        if (scroll)
        {
            RequestScroll();
        }

        UpdateState();
    }

    private void UpdateAllDay()
    {
        AllDayEvents = allDayExpanded || allDayItems.Count <= 1 ? allDayItems : allDayItems.Take(1).ToList();
        OnPropertyChanged(nameof(HasAllDayEvents));
        OnPropertyChanged(nameof(HasAllDayOverflow));
        OnPropertyChanged(nameof(AllDayToggleText));
        OnPropertyChanged(nameof(AllDayToggleAutomationName));
    }

    private void RequestScroll()
    {
        // For another day the best position depends on its first event, so scroll again once data arrives.
        scrollPending = snapshot is null && selectedDate != today;
        ScrollRequested?.Invoke(ScrollTargetMinute());
    }

    private double ScrollTargetMinute()
    {
        double target;
        if (!double.IsNaN(NowMinute))
        {
            target = NowMinute - 60;
        }
        else if (schedule.TimedEvents.Count > 0)
        {
            target = schedule.TimedEvents.Min(e => e.StartMinute) - 30;
        }
        else
        {
            target = schedule.HourMarks.FirstOrDefault(m => m.WallClock.Hour == 8) is { WallClock.Hour: 8 } mark ? mark.Minute : 480;
        }

        return Math.Clamp(target, 0, schedule.TotalMinutes);
    }

    private void UpdateNow()
    {
        var now = time.GetUtcNow();
        var minute = selectedDate == today ? schedule.MinuteOf(now) : null;
        NowMinute = minute ?? double.NaN;
        NowLabel = DisplayFormat.Clock(TimeZoneInfo.ConvertTime(now, Zone).DateTime);
        foreach (var item in TimedEvents)
        {
            if (minute is null)
            {
                item.IsPast = false;
            }
            else
            {
                item.UpdatePast(now);
            }
        }
    }

    private void UpdateHeading()
    {
        DateHeading = DisplayFormat.Heading(selectedDate, today);
        IsTodaySelected = selectedDate == today;
    }

    private void BuildWeek()
    {
        if (weekDays.Count != 7 || weekDays[0].Date != WeekDayViewModel.StartOfWeek(selectedDate) || weekDays.All(d => d.IsToday != (d.Date == today)) is false)
        {
            WeekDays = WeekDayViewModel.WeekOf(selectedDate, today);
        }

        selectedWeekDay = weekDays.FirstOrDefault(d => d.Date == selectedDate);
        OnPropertyChanged(nameof(SelectedWeekDay));
    }

    private void UpdateState()
    {
        var repository = connection.Repository;
        var newState = ContentState.Loading;
        var title = "Loading your day…";
        var message = string.Empty;
        (string? Text, ICommand? Command) primary = (null, null);
        (string? Text, ICommand? Command) secondary = (null, null);

        if (connection.Kind == ConnectionKind.NotConfigured)
        {
            newState = ContentState.Connect;
            title = "Connect your calendar";
            message = "LilCalendar reads your Microsoft 365 calendar through an app registration in your organization. " +
                "Enter its client ID to get started, or look around with sample data.";
            primary = ("Connection settings…", OpenConnectionSettingsCommand);
            secondary = ("Try sample data", ToggleSampleCommand);
        }
        else if (repository is null)
        {
            if (connecting || signingIn)
            {
                title = signingIn ? "Waiting for you to sign in…" : "Connecting to Microsoft 365…";
            }
            else
            {
                newState = ContentState.Connect;
                title = "Sign in to see your day";
                message = connectResult is { Status: ConnectStatus.Failed, Error: { } error }
                    ? error.Message
                    : "Sign in with your work or school account to show your Microsoft 365 calendar.";
                primary = ("Sign in", SignInCommand);
                secondary = ("Connection settings…", OpenConnectionSettingsCommand);
            }
        }
        else if (snapshot is not null)
        {
            newState = ContentState.Ready;
        }
        else if (!refreshInFlight && !signingIn && started && lastError is { } error)
        {
            newState = ContentState.Unavailable;
            message = error.Message;
            primary = ("Retry", RefreshCommand);
            switch (error.Kind)
            {
                case CalendarErrorKind.SignInRequired:
                    newState = ContentState.Connect;
                    title = "Sign in again";
                    primary = ("Sign in", SignInCommand);
                    secondary = ("Retry", RefreshCommand);
                    break;
                case CalendarErrorKind.AccessDenied:
                    title = "Access denied";
                    secondary = ("Sign in with another account", SignInCommand);
                    break;
                case CalendarErrorKind.Offline:
                    title = "You're offline";
                    message = "Connect to the internet to see this day. Days you've viewed recently stay available offline.";
                    break;
                case CalendarErrorKind.Throttled:
                    title = "Microsoft 365 is busy";
                    message = "Try again in a minute.";
                    break;
                default:
                    title = "Couldn't load this day";
                    secondary = IsMicrosoft365 ? ("Connection settings…", OpenConnectionSettingsCommand) : (null, null);
                    break;
            }
        }

        State = newState;
        OverlayTitle = title;
        OverlayMessage = message;
        OverlayPrimaryText = primary.Text;
        OverlayPrimaryCommand = primary.Command;
        OverlaySecondaryText = secondary.Text;
        OverlaySecondaryCommand = secondary.Command;
        OnPropertyChanged(nameof(IsEmptyDay));
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var text = string.Empty;
        var tone = StatusTone.Normal;
        (string? Text, ICommand? Command) action = (null, null);

        if (state == ContentState.Ready && snapshot is not null)
        {
            var stamp = Stamp(snapshot.FetchedAt);
            if (signingIn)
            {
                text = $"Signing in… · Updated {stamp}";
            }
            else if (IsRefreshing)
            {
                text = $"Updated {stamp} · Refreshing…";
            }
            else if (lastError is { } error)
            {
                (text, tone, action) = error.Kind switch
                {
                    CalendarErrorKind.Offline => ($"Offline · Updated {stamp}", StatusTone.Warning, ("Retry", RefreshCommand)),
                    CalendarErrorKind.Throttled => ($"Microsoft 365 is busy · Updated {stamp}", StatusTone.Warning, ("Retry", RefreshCommand)),
                    CalendarErrorKind.SignInRequired => ($"Sign-in required · Updated {stamp}", StatusTone.Error, ("Reconnect", SignInCommand)),
                    CalendarErrorKind.AccessDenied => ($"Access denied · Updated {stamp}", StatusTone.Error, ("Reconnect", SignInCommand)),
                    _ => ($"Couldn't refresh · Updated {stamp}", StatusTone.Warning, ((string?)"Retry", (ICommand?)RefreshCommand)),
                };
            }
            else
            {
                text = $"Updated {stamp}";
            }
        }

        StatusText = text;
        StatusTone = tone;
        StatusDetail = state == ContentState.Ready ? lastError?.Message : null;
        StatusActionText = action.Text;
        StatusActionCommand = action.Command;
    }

    private string Stamp(DateTimeOffset fetchedAt)
    {
        var local = TimeZoneInfo.ConvertTime(fetchedAt, Zone).DateTime;
        return DateOnly.FromDateTime(local) == today ? DisplayFormat.Time(local) : $"{DisplayFormat.MonthDay(local)}, {DisplayFormat.Time(local)}";
    }

    private void RaiseAccountProperties()
    {
        OnPropertyChanged(nameof(IsSignedIn));
        OnPropertyChanged(nameof(AccountMenuText));
        OnPropertyChanged(nameof(AccountMenuCommand));
        OnPropertyChanged(nameof(IsSampleMode));
        OnPropertyChanged(nameof(IsMicrosoft365));
    }

    private void CancelRefresh()
    {
        requestId++;
        refreshCts?.Cancel();
        refreshCts = null;
        refreshInFlight = false;
        IsRefreshing = false;
    }

    private void CancelPrefetch()
    {
        prefetchCts?.Cancel();
        prefetchCts = null;
    }

    private void OnMinuteTick()
    {
        if (disposed)
        {
            return;
        }

        var newToday = TodayNow();
        if (newToday != today)
        {
            Log.Info("Date changed");
            var wasTodaySelected = selectedDate == today;
            today = newToday;
            lastPrefetch = DateTimeOffset.MinValue;
            if (wasTodaySelected)
            {
                SelectDate(newToday);
            }
            else
            {
                BuildWeek();
                UpdateHeading();
            }
        }

        UpdateNow();
        UpdateStatus();
        ScheduleMinuteTick();
    }

    private void ScheduleMinuteTick()
    {
        var now = time.GetLocalNow();
        var untilNextMinute = TimeSpan.FromSeconds(60 - now.Second) - TimeSpan.FromMilliseconds(now.Millisecond);
        minuteTimer.Interval = untilNextMinute + TimeSpan.FromMilliseconds(50);
    }

    private void OnSystemTimeChanged(object? sender, EventArgs e) => dispatcher.BeginInvoke(() =>
    {
        if (disposed)
        {
            return;
        }

        Log.Info("System time or time zone changed");
        TimeZoneInfo.ClearCachedData();
        GraphEventParser.ClearZoneCache();
        connection.Repository?.ForgetMemory();
        var wasTodaySelected = selectedDate == today;
        today = TodayNow();
        lastPrefetch = DateTimeOffset.MinValue;
        SelectDate(wasTodaySelected ? today : selectedDate, force: true);
        ScheduleMinuteTick();
    });

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume)
        {
            return;
        }

        dispatcher.BeginInvoke(() =>
        {
            if (disposed)
            {
                return;
            }

            Log.Info("Resumed from sleep");
            OnMinuteTick();
            RequestRefresh();
        });
    }

    private DateOnly TodayNow() => DayRange.Today(time.LocalTimeZone, time.GetUtcNow());
}
