using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using LilCalendar.Infrastructure;
using LilCalendar.ViewModels;

namespace LilCalendar;

internal partial class AboutWindow : Window
{
    public AboutWindow(UpdateViewModel updates)
    {
        InitializeComponent();
        DataContext = updates;
        GuideLink.NavigateUri = AppInfo.UserGuide;
        ProjectLink.NavigateUri = AppInfo.ProjectPage;
        LicenseLink.NavigateUri = AppInfo.License;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.SetDarkTitleBar(new WindowInteropHelper(this).Handle, ThemeManager.IsDark);
        AppIcon.Source = LoadIcon(AppIcon.Width * VisualTreeHelper.GetDpi(this).DpiScaleX);
    }

    /// <summary>Picks the icon frame closest to (but not smaller than) the size on screen, so it stays crisp.</summary>
    private static BitmapSource? LoadIcon(double pixels)
    {
        try
        {
            var decoder = BitmapDecoder.Create(
                new Uri("pack://application:,,,/Assets/LilCalendar.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            return decoder.Frames
                .OrderBy(frame => frame.PixelWidth < pixels ? 1 : 0)
                .ThenBy(frame => Math.Abs(frame.PixelWidth - pixels))
                .ThenByDescending(frame => frame.Format.BitsPerPixel)
                .FirstOrDefault();
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException)
        {
            Log.Warn($"Couldn't load the app icon ({ex.GetType().Name}).");
            return null;
        }
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Browser.Open(e.Uri);
        e.Handled = true;
    }
}
