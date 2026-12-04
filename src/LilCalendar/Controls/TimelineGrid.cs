using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using LilCalendar.Core;
using LilCalendar.ViewModels;

namespace LilCalendar.Controls;

/// <summary>Draws the hour lines, half-hour lines, and hour labels behind the events.</summary>
internal sealed class TimelineGrid : FrameworkElement
{
    public static readonly DependencyProperty HourMarksProperty = DependencyProperty.Register(
        nameof(HourMarks), typeof(IReadOnlyList<HourMark>), typeof(TimelineGrid),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TotalMinutesProperty = DependencyProperty.Register(
        nameof(TotalMinutes), typeof(double), typeof(TimelineGrid),
        new FrameworkPropertyMetadata(1440.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PixelsPerMinuteProperty = DependencyProperty.Register(
        nameof(PixelsPerMinute), typeof(double), typeof(TimelineGrid),
        new FrameworkPropertyMetadata(1.2, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GutterWidthProperty = DependencyProperty.Register(
        nameof(GutterWidth), typeof(double), typeof(TimelineGrid),
        new FrameworkPropertyMetadata(56.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(TimelineGrid),
        new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HalfHourLineBrushProperty = DependencyProperty.Register(
        nameof(HalfHourLineBrush), typeof(Brush), typeof(TimelineGrid),
        new FrameworkPropertyMetadata(Brushes.WhiteSmoke, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(TimelineGrid), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(
        typeof(TimelineGrid), new FrameworkPropertyMetadata(SystemFonts.MessageFontSize, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner(
        typeof(TimelineGrid), new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    public IReadOnlyList<HourMark>? HourMarks
    {
        get => (IReadOnlyList<HourMark>?)GetValue(HourMarksProperty);
        set => SetValue(HourMarksProperty, value);
    }

    public double TotalMinutes
    {
        get => (double)GetValue(TotalMinutesProperty);
        set => SetValue(TotalMinutesProperty, value);
    }

    public double PixelsPerMinute
    {
        get => (double)GetValue(PixelsPerMinuteProperty);
        set => SetValue(PixelsPerMinuteProperty, value);
    }

    public double GutterWidth
    {
        get => (double)GetValue(GutterWidthProperty);
        set => SetValue(GutterWidthProperty, value);
    }

    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public Brush HalfHourLineBrush
    {
        get => (Brush)GetValue(HalfHourLineBrushProperty);
        set => SetValue(HalfHourLineBrushProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public FontFamily FontFamily
    {
        get => (FontFamily)GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, TotalMinutes * PixelsPerMinute);

    protected override void OnRender(DrawingContext dc)
    {
        var marks = HourMarks;
        if (marks is null || marks.Count == 0)
        {
            return;
        }

        var width = ActualWidth;
        var ppm = PixelsPerMinute;
        var gutter = GutterWidth;
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var hourPen = new Pen(LineBrush, 1);
        hourPen.Freeze();
        var halfPen = new Pen(HalfHourLineBrush, 1);
        halfPen.Freeze();

        for (var i = 0; i < marks.Count; i++)
        {
            var mark = marks[i];
            var nextMinute = i + 1 < marks.Count ? marks[i + 1].Minute : TotalMinutes;
            if (nextMinute - mark.Minute >= 60)
            {
                DrawLine(dc, halfPen, gutter, width, (mark.Minute + 30) * ppm);
            }

            var y = mark.Minute * ppm;
            DrawLine(dc, hourPen, gutter, width, y);

            var text = new FormattedText(
                DisplayFormat.HourLabel(mark.WallClock), CultureInfo.CurrentCulture, FlowDirection,
                typeface, FontSize, Foreground, pixelsPerDip);
            var x = Math.Max(0, gutter - 8 - text.Width);
            dc.DrawText(text, new Point(x, y - (text.Height / 2)));
        }
    }

    private static void DrawLine(DrawingContext dc, Pen pen, double from, double to, double y)
    {
        var guidelines = new GuidelineSet([], [y + 0.5]);
        guidelines.Freeze();
        dc.PushGuidelineSet(guidelines);
        dc.DrawLine(pen, new Point(from, y + 0.5), new Point(to, y + 0.5));
        dc.Pop();
    }
}
