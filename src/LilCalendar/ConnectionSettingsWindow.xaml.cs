using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Navigation;
using LilCalendar.Core.Caching;
using LilCalendar.Core.Ics;
using LilCalendar.Infrastructure;
using LilCalendar.Services;

namespace LilCalendar;

internal partial class ConnectionSettingsWindow : Window
{
    private readonly AppSettings settings;
    private readonly SnapshotStore store;

    public ConnectionSettingsWindow(AppSettings settings, SnapshotStore store)
    {
        this.settings = settings;
        this.store = store;
        InitializeComponent();
        UrlBox.Text = settings.GetCalendarUrl()?.AbsoluteUri ?? string.Empty;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.SetDarkTitleBar(new WindowInteropHelper(this).Handle, ThemeManager.IsDark);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var text = UrlBox.Text.Trim();
        Uri? url = null;
        if (text.Length > 0 && !IcsFeed.TryNormalizeUrl(text, out url))
        {
            ShowError("That doesn't look like a calendar link. Paste the ICS link that Outlook shows after you publish your calendar; it starts with https:// or webcal://.");
            UrlBox.Focus();
            UrlBox.SelectAll();
            return;
        }

        var previous = settings.GetCalendarUrl();
        if (previous is not null && previous != url)
        {
            store.Clear(PublishedCalendarConnection.CacheKeyFor(previous));
        }

        settings.SetCalendarUrl(url);
        settings.Save();
        Log.Info(url is null ? "Calendar link removed" : "Calendar link saved");
        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Warn($"Couldn't open the browser ({ex.GetType().Name}).");
        }

        e.Handled = true;
    }
}
