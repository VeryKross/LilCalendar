using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace LilCalendar.Infrastructure;

internal enum AppTheme
{
    Light,
    Dark,
    HighContrast,
}

/// <summary>
/// Follows the Windows app mode (light or dark), accent color, contrast theme, and text size.
/// Every color and font size is published as a dynamic resource so that changes apply without a restart.
/// </summary>
internal static class ThemeManager
{
    private static readonly Color DefaultAccent = Color.FromRgb(0x00, 0x78, 0xD4);

    public static AppTheme Current { get; private set; }

    public static bool IsDark => Current == AppTheme.Dark;

    public static void Apply(ResourceDictionary resources)
    {
        Current = SystemParameters.HighContrast ? AppTheme.HighContrast : AppsUseLightTheme() ? AppTheme.Light : AppTheme.Dark;

        if (Current == AppTheme.HighContrast)
        {
            ApplyHighContrast(resources);
        }
        else
        {
            ApplyPalette(resources, Current == AppTheme.Dark);
        }

        var scale = ReadTextScale();
        TextScale = scale;
        resources["SmallFontSize"] = 10.0 * scale;
        resources["CaptionFontSize"] = 11.0 * scale;
        resources["BodyFontSize"] = 13.0 * scale;
        resources["SubtitleFontSize"] = 15.0 * scale;
        resources["TitleFontSize"] = 18.0 * scale;
        resources["TimelinePixelsPerMinute"] = 1.2 * scale;
        resources["TimelineGutterWidth"] = 56.0 * scale;
    }

    /// <summary>The Windows "Text size" accessibility setting, from 1.0 to 2.25.</summary>
    public static double TextScale { get; private set; } = 1.0;

    private static void ApplyPalette(ResourceDictionary r, bool dark)
    {
        var (baseAccent, accentFill) = ReadAccent(dark);
        var timeline = dark ? Rgb(0x20, 0x20, 0x20) : Rgb(0xFF, 0xFF, 0xFF);

        Set(r, "WindowBackgroundBrush", dark ? Rgb(0x2B, 0x2B, 0x2B) : Rgb(0xF3, 0xF3, 0xF3));
        Set(r, "TimelineBackgroundBrush", timeline);
        Set(r, "PopupBackgroundBrush", dark ? Rgb(0x2C, 0x2C, 0x2C) : Rgb(0xFF, 0xFF, 0xFF));
        Set(r, "PopupBorderBrush", dark ? Rgb(0x48, 0x48, 0x48) : Rgb(0xD1, 0xD1, 0xD1));
        Set(r, "PrimaryTextBrush", dark ? Rgb(0xFF, 0xFF, 0xFF) : Rgb(0x1B, 0x1B, 0x1B));
        Set(r, "SecondaryTextBrush", dark ? Rgb(0xC8, 0xC8, 0xC8) : Rgb(0x5C, 0x5C, 0x5C));
        Set(r, "DividerBrush", dark ? Rgb(0x40, 0x40, 0x40) : Rgb(0xDE, 0xDE, 0xDE));
        Set(r, "GridLineBrush", dark ? Rgb(0x3A, 0x3A, 0x3A) : Rgb(0xE3, 0xE3, 0xE3));
        Set(r, "HalfHourLineBrush", dark ? Rgb(0x2C, 0x2C, 0x2C) : Rgb(0xF2, 0xF2, 0xF2));
        Set(r, "HoverBrush", dark ? Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x0F, 0x00, 0x00, 0x00));
        Set(r, "PressedBrush", dark ? Color.FromArgb(0x0C, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x18, 0x00, 0x00, 0x00));
        Set(r, "HoverBorderBrush", Colors.Transparent);
        Set(r, "FocusBrush", dark ? Rgb(0xFF, 0xFF, 0xFF) : Rgb(0x1B, 0x1B, 0x1B));
        Set(r, "AccentBrush", accentFill);
        Set(r, "AccentTextBrush", dark ? Rgb(0x00, 0x00, 0x00) : Rgb(0xFF, 0xFF, 0xFF));
        Set(r, "AccentForegroundBrush", dark ? accentFill : Blend(baseAccent, Rgb(0, 0, 0), 0.15));
        Set(r, "EventBackgroundBrush", Blend(baseAccent, timeline, dark ? 0.38 : 0.17));
        Set(r, "EventHoverBackgroundBrush", Blend(baseAccent, timeline, dark ? 0.48 : 0.26));
        Set(r, "EventBorderBrush", Blend(baseAccent, timeline, dark ? 0.7 : 0.45));
        Set(r, "EventBarBrush", accentFill);
        Set(r, "EventTextBrush", dark ? Rgb(0xFF, 0xFF, 0xFF) : Rgb(0x1B, 0x1B, 0x1B));
        Set(r, "EventSecondaryTextBrush", dark ? Rgb(0xDD, 0xDD, 0xDD) : Rgb(0x42, 0x42, 0x42));
        Set(r, "OutOfOfficeBarBrush", dark ? Rgb(0xB1, 0x9C, 0xD9) : Rgb(0x87, 0x64, 0xB8));
        Set(r, "NowLineBrush", dark ? Rgb(0xFF, 0x8A, 0x80) : Rgb(0xC4, 0x2B, 0x1C));
        Set(r, "NowTextBrush", dark ? Rgb(0x00, 0x00, 0x00) : Rgb(0xFF, 0xFF, 0xFF));
        Set(r, "WarningBrush", dark ? Rgb(0xFC, 0xE1, 0x00) : Rgb(0x9D, 0x5D, 0x00));
        Set(r, "ErrorBrush", dark ? Rgb(0xFF, 0x99, 0xA4) : Rgb(0xC4, 0x2B, 0x1C));
        r["TentativeBarBrush"] = Stripes(accentFill, timeline);
    }

    private static void ApplyHighContrast(ResourceDictionary r)
    {
        r["WindowBackgroundBrush"] = SystemColors.WindowBrush;
        r["TimelineBackgroundBrush"] = SystemColors.WindowBrush;
        r["PopupBackgroundBrush"] = SystemColors.WindowBrush;
        r["PopupBorderBrush"] = SystemColors.WindowTextBrush;
        r["PrimaryTextBrush"] = SystemColors.WindowTextBrush;
        r["SecondaryTextBrush"] = SystemColors.WindowTextBrush;
        r["DividerBrush"] = SystemColors.WindowTextBrush;
        r["GridLineBrush"] = SystemColors.GrayTextBrush;
        r["HalfHourLineBrush"] = SystemColors.WindowBrush;
        r["HoverBrush"] = SystemColors.WindowBrush;
        r["PressedBrush"] = SystemColors.WindowBrush;
        r["HoverBorderBrush"] = SystemColors.HotTrackBrush;
        r["FocusBrush"] = SystemColors.WindowTextBrush;
        r["AccentBrush"] = SystemColors.HighlightBrush;
        r["AccentTextBrush"] = SystemColors.HighlightTextBrush;
        r["AccentForegroundBrush"] = SystemColors.HotTrackBrush;
        r["EventBackgroundBrush"] = SystemColors.WindowBrush;
        r["EventHoverBackgroundBrush"] = SystemColors.WindowBrush;
        r["EventBorderBrush"] = SystemColors.WindowTextBrush;
        r["EventBarBrush"] = SystemColors.WindowTextBrush;
        r["EventTextBrush"] = SystemColors.WindowTextBrush;
        r["EventSecondaryTextBrush"] = SystemColors.WindowTextBrush;
        r["OutOfOfficeBarBrush"] = SystemColors.WindowTextBrush;
        r["NowLineBrush"] = SystemColors.HighlightBrush;
        r["NowTextBrush"] = SystemColors.HighlightTextBrush;
        r["WarningBrush"] = SystemColors.WindowTextBrush;
        r["ErrorBrush"] = SystemColors.WindowTextBrush;
        r["TentativeBarBrush"] = Stripes(SystemColors.WindowTextColor, SystemColors.WindowColor);
    }

    private static bool AppsUseLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
        }
        catch (Exception)
        {
            return true;
        }
    }

    /// <summary>Returns the base accent and the shade Windows uses for accent fills in the current mode.</summary>
    private static (Color Base, Color Fill) ReadAccent(bool dark)
    {
        try
        {
            using var accentKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent");
            if (accentKey?.GetValue("AccentPalette") is byte[] { Length: >= 32 } palette)
            {
                // Eight RGBA entries: light 3, light 2, light 1, base, dark 1, dark 2, dark 3, and a neutral.
                var baseColor = Color.FromRgb(palette[12], palette[13], palette[14]);
                var fillIndex = dark ? 1 : 4;
                return (baseColor, Color.FromRgb(palette[fillIndex * 4], palette[(fillIndex * 4) + 1], palette[(fillIndex * 4) + 2]));
            }

            using var dwmKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (dwmKey?.GetValue("AccentColor") is int abgr)
            {
                var accent = Color.FromRgb((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
                return (accent, dark ? Blend(accent, Colors.White, 0.55) : accent);
            }
        }
        catch (Exception)
        {
        }

        return (DefaultAccent, dark ? Color.FromRgb(0x60, 0xCD, 0xFF) : DefaultAccent);
    }

    private static double ReadTextScale()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility");
            if (key?.GetValue("TextScaleFactor") is int percent && percent is >= 100 and <= 225)
            {
                return percent / 100.0;
            }
        }
        catch (Exception)
        {
        }

        return 1.0;
    }

    private static Brush Stripes(Color stripe, Color gap)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(4, 4),
            MappingMode = BrushMappingMode.Absolute,
            SpreadMethod = GradientSpreadMethod.Repeat,
            GradientStops =
            {
                new GradientStop(stripe, 0),
                new GradientStop(stripe, 0.5),
                new GradientStop(gap, 0.5),
                new GradientStop(gap, 1),
            },
        };
        brush.Freeze();
        return brush;
    }

    private static void Set(ResourceDictionary resources, string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }

    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    private static Color Blend(Color top, Color bottom, double amount) => Color.FromRgb(
        (byte)Math.Round((top.R * amount) + (bottom.R * (1 - amount))),
        (byte)Math.Round((top.G * amount) + (bottom.G * (1 - amount))),
        (byte)Math.Round((top.B * amount) + (bottom.B * (1 - amount))));
}
