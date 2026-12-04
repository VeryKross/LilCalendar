using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using LilCalendar.Infrastructure;
using LilCalendar.Services;
using LilCalendar.ViewModels;

namespace LilCalendar;

internal partial class MainWindow : Window
{
    private const double ScreenMargin = 16;

    /// <summary>How long input must be idle after the window loses focus before it closes, so a taskbar click can finish.</summary>
    private const long AutoCloseSettleMilliseconds = 150;

    private readonly DispatcherTimer autoCloseTimer;
    private long lastInputHeldAt;
    private MainViewModel? viewModel;
    private AppSettings? settings;
    private ConnectionFactory? factory;
    private double? pendingScrollMinute;
    private Button? detailsSource;
    private ConnectionSettingsWindow? settingsWindow;
    private AboutWindow? aboutWindow;

    public MainWindow()
    {
        InitializeComponent();

        // Placement="Bottom" right-aligns popups when Windows is set to right-handed (touch) menus.
        PickerPopup.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
        [
            new CustomPopupPlacement(new Point(offset.X, targetSize.Height + offset.Y), PopupPrimaryAxis.Horizontal),
            new CustomPopupPlacement(new Point(offset.X, -popupSize.Height - offset.Y), PopupPrimaryAxis.Horizontal),
        ];

        autoCloseTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(50) };
        autoCloseTimer.Tick += AutoCloseTimer_Tick;
    }

    private MainViewModel ViewModel => viewModel ?? throw new InvalidOperationException("The window hasn't been attached to a view model.");

    /// <summary>Connects the window to its view model and restores the saved size. Call before the view model initializes.</summary>
    public void Attach(MainViewModel model, AppSettings appSettings, ConnectionFactory connectionFactory)
    {
        viewModel = model;
        settings = appSettings;
        factory = connectionFactory;
        DataContext = model;
        model.ScrollRequested += OnScrollRequested;
        model.OpenConnectionSettingsRequested = ShowConnectionSettings;
        model.MonthPicker.Chosen += OnDateChosen;
        model.PropertyChanged += OnViewModelPropertyChanged;
        PlaceOnCursorMonitor(appSettings.Width, appSettings.Height);
    }

    /// <summary>Brings the window forward, for example when the app is launched again while already running.</summary>
    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Show();
        Activate();
        NativeMethods.SetForegroundWindow(new WindowInteropHelper(this).Handle);
        viewModel?.GoToToday();
    }

    public void ApplyTitleBarTheme() => NativeMethods.SetDarkTitleBar(new WindowInteropHelper(this).Handle, ThemeManager.IsDark);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyTitleBarTheme();
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        Log.Info($"First frame after {Log.SinceProcessStart.TotalMilliseconds:F0} ms");
        viewModel?.Start();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        autoCloseTimer.Stop();
        viewModel?.OnActivated();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (ShouldAutoClose)
        {
            lastInputHeldAt = Environment.TickCount64;
            autoCloseTimer.Start();
        }
    }

    /// <summary>
    /// Closes the window once another app is active, like the Windows Calendar flyout, so every open starts on today
    /// with fresh data. Stays open until a calendar is connected, since setting one up means visiting a browser.
    /// </summary>
    private bool ShouldAutoClose => settings is { KeepOpen: false } && viewModel is ({ IsPublishedCalendar: true } or { IsSampleMode: true });

    private void AutoCloseTimer_Tick(object? sender, EventArgs e)
    {
        // A dialog may send you to a browser (for a calendar link, say); closing the dialog activates this window again.
        if (IsActive || !ShouldAutoClose || settingsWindow is not null || aboutWindow is not null)
        {
            autoCloseTimer.Stop();
            return;
        }

        // Clicking the taskbar button deactivates the window on mouse down; wait to see whether the click minimizes it
        // or brings it back. Likewise, Alt+Tab may land back on this window.
        if (NativeMethods.IsMouseButtonOrAltDown())
        {
            lastInputHeldAt = Environment.TickCount64;
            return;
        }

        if (Environment.TickCount64 - lastInputHeldAt < AutoCloseSettleMilliseconds || NativeMethods.IsForegroundWindowInCurrentProcess())
        {
            return;
        }

        autoCloseTimer.Stop();
        Log.Info("Closing because another app is active");
        Close();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (viewModel is not null)
        {
            viewModel.IsWindowMinimized = WindowState == WindowState.Minimized;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || settings is null)
        {
            return;
        }

        var size = WindowState == WindowState.Normal ? new Size(ActualWidth, ActualHeight) : RestoreBounds.Size;
        if (!size.IsEmpty && size.Width > 0 && size.Height > 0
            && (settings.Width is not { } w || Math.Abs(w - size.Width) > 0.5 || settings.Height is not { } h || Math.Abs(h - size.Height) > 0.5))
        {
            settings.Width = Math.Round(size.Width);
            settings.Height = Math.Round(size.Height);
            settings.Save();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        autoCloseTimer.Stop();
        viewModel?.Dispose();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled || viewModel is null || PickerPopup.IsOpen || Keyboard.FocusedElement is TextBox)
        {
            return;
        }

        var modifiers = Keyboard.Modifiers;
        switch (e.Key)
        {
            case Key.Left when modifiers == ModifierKeys.Control:
                viewModel.PreviousDayCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Right when modifiers == ModifierKeys.Control:
                viewModel.NextDayCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Left when modifiers == (ModifierKeys.Control | ModifierKeys.Shift):
                viewModel.PreviousWeekCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Right when modifiers == (ModifierKeys.Control | ModifierKeys.Shift):
                viewModel.NextWeekCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.G when modifiers == ModifierKeys.Control:
                OpenPicker();
                e.Handled = true;
                break;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || viewModel is null)
        {
            return;
        }

        if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None)
        {
            viewModel.RequestRefresh();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (viewModel.IsDetailsOpen)
            {
                viewModel.SelectedEvent = null;
            }
            else if (PickerPopup.IsOpen)
            {
                ClosePicker();
            }
            else
            {
                Close();
            }

            e.Handled = true;
        }
    }

    private void PlaceOnCursorMonitor(double? savedWidth, double? savedHeight)
    {
        if (savedWidth is { } width && width >= MinWidth)
        {
            Width = width;
        }

        if (savedHeight is { } height && height >= MinHeight)
        {
            Height = height;
        }

        if (NativeMethods.GetCursorMonitorWorkArea() is not { } area)
        {
            return;
        }

        Width = Math.Max(MinWidth, Math.Min(Width, area.Width - ScreenMargin));
        Height = Math.Max(MinHeight, Math.Min(Height, area.Height - ScreenMargin));
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
        Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
    }

    private void OnScrollRequested(double minute)
    {
        pendingScrollMinute = minute;
        TryApplyScroll();
    }

    private void Timeline_LayoutUpdated(object? sender, EventArgs e)
    {
        if (pendingScrollMinute is not null)
        {
            TryApplyScroll();
        }
    }

    private void TryApplyScroll()
    {
        if (pendingScrollMinute is not { } minute || Timeline.ExtentHeight <= 0 || Timeline.ViewportHeight <= 0)
        {
            return;
        }

        pendingScrollMinute = null;
        var pixelsPerMinute = FindResource("TimelinePixelsPerMinute") is double ppm ? ppm : 1.2;
        Timeline.ScrollToVerticalOffset(Math.Max(0, minute * pixelsPerMinute));
    }

    private void EventCard_Click(object sender, RoutedEventArgs e)
    {
        if (viewModel is null || sender is not Button { DataContext: EventItemViewModel item } button)
        {
            return;
        }

        detailsSource = button;
        viewModel.SelectedEvent = item;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => DetailsClose.Focus());
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.IsDetailsOpen) when viewModel is { IsDetailsOpen: false }:
                if (DetailsPanel.IsKeyboardFocusWithin)
                {
                    RestoreFocusAfterDetails();
                }

                detailsSource = null;
                break;
            case nameof(MainViewModel.StatusText) when viewModel is { StatusTone: not StatusTone.Normal }:
                Announce(StatusLabel);
                break;
            case nameof(MainViewModel.OverlayTitle) when viewModel is { IsOverlayVisible: true }:
                Announce(OverlayTitleText);
                break;
        }
    }

    private void RestoreFocusAfterDetails()
    {
        var source = detailsSource;
        if (source is not null && source.IsVisible && PresentationSource.FromVisual(source) is not null)
        {
            source.Focus();
        }
        else
        {
            Timeline.Focus();
        }
    }

    private static void Announce(UIElement element)
    {
        if (!AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            return;
        }

        var peer = UIElementAutomationPeer.FromElement(element) ?? UIElementAutomationPeer.CreatePeerForElement(element);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void MoreButton_Click(object sender, RoutedEventArgs e)
    {
        MoreMenu.DataContext = DataContext;
        MoreMenu.PlacementTarget = MoreButton;
        MoreMenu.Placement = PlacementMode.Bottom;
        MoreMenu.IsOpen = true;
    }

    private void MoreMenu_Opened(object sender, RoutedEventArgs e) =>
        AutoCloseMenuItem.IsChecked = settings is { KeepOpen: false };

    private void AutoCloseMenu_Click(object sender, RoutedEventArgs e)
    {
        if (settings is null)
        {
            return;
        }

        settings.KeepOpen = !AutoCloseMenuItem.IsChecked;
        settings.Save();
        Log.Info(settings.KeepOpen ? "Close automatically turned off" : "Close automatically turned on");
    }

    private void GoToDateMenu_Click(object sender, RoutedEventArgs e) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, OpenPicker);

    private void AboutMenu_Click(object sender, RoutedEventArgs e) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, ShowAbout);

    private void ShowAbout()
    {
        if (viewModel is null)
        {
            return;
        }

        if (aboutWindow is not null)
        {
            aboutWindow.Activate();
            return;
        }

        aboutWindow = new AboutWindow(viewModel.Updates) { Owner = this };
        try
        {
            aboutWindow.ShowDialog();
        }
        finally
        {
            aboutWindow = null;
        }
    }

    private void OpenPicker()
    {
        if (!PickerPopup.IsOpen)
        {
            PickerPopup.IsOpen = true;
        }
    }

    private void ClosePicker()
    {
        PickerPopup.IsOpen = false;
        Heading.Focus();
    }

    private void OnDateChosen()
    {
        if (PickerPopup.IsOpen)
        {
            ClosePicker();
        }
    }

    private void PickerPopup_Opened(object? sender, EventArgs e)
    {
        var model = ViewModel;
        model.MonthPicker.Reset(model.SelectedDate, model.Today);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => FocusPickerDay(model.SelectedDate));
    }

    private void Picker_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var picker = ViewModel.MonthPicker;
        if (e.Key == Key.Escape)
        {
            ClosePicker();
            e.Handled = true;
            return;
        }

        if (e.Key is Key.PageUp or Key.PageDown)
        {
            var focused = FocusedPickerDate() ?? picker.Month;
            var target = focused.AddMonths(e.Key == Key.PageUp ? -1 : 1);
            picker.ShowMonth(target);
            FocusPickerDay(target);
            e.Handled = true;
            return;
        }

        if (FocusedPickerDate() is not { } current || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        var days = e.Key switch
        {
            Key.Left => -1,
            Key.Right => 1,
            Key.Up => -7,
            Key.Down => 7,
            _ => 0,
        };

        if (days == 0)
        {
            return;
        }

        var next = current.AddDays(days);
        if (next.Month != picker.Month.Month || next.Year != picker.Month.Year)
        {
            picker.ShowMonth(next);
        }

        FocusPickerDay(next);
        e.Handled = true;
    }

    private DateOnly? FocusedPickerDate() =>
        Keyboard.FocusedElement is FrameworkElement { DataContext: MonthDayViewModel day } && PickerDays.IsKeyboardFocusWithin
            ? day.Date
            : null;

    private void FocusPickerDay(DateOnly date)
    {
        PickerDays.UpdateLayout();
        Button? fallback = null;
        foreach (var button in FindDescendants<Button>(PickerDays))
        {
            if (button.DataContext is not MonthDayViewModel day)
            {
                continue;
            }

            if (day.Date == date)
            {
                button.Focus();
                return;
            }

            if (fallback is null && day.IsInMonth)
            {
                fallback = button;
            }
        }

        fallback?.Focus();
    }

    private static IEnumerable<T> FindDescendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in FindDescendants<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private void ShowConnectionSettings()
    {
        if (settings is null || factory is null || viewModel is null)
        {
            return;
        }

        if (settingsWindow is not null)
        {
            settingsWindow.Activate();
            return;
        }

        settingsWindow = new ConnectionSettingsWindow(settings, factory.Store) { Owner = this };
        try
        {
            if (settingsWindow.ShowDialog() == true)
            {
                viewModel.ReplaceConnection(factory.Create(sample: false));
            }
        }
        finally
        {
            settingsWindow = null;
        }
    }
}
