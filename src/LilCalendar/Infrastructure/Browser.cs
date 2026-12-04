using System.ComponentModel;
using System.Diagnostics;

namespace LilCalendar.Infrastructure;

internal static class Browser
{
    /// <summary>Opens a web page in the default browser. Only https links are opened.</summary>
    public static void Open(Uri url)
    {
        if (url.Scheme != Uri.UriSchemeHttps)
        {
            Log.Warn("Didn't open a link that isn't https.");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Log.Warn($"Couldn't open the browser ({ex.GetType().Name}).");
        }
    }
}
