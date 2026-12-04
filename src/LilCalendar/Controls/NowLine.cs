using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace LilCalendar.Controls;

/// <summary>The current-time marker: a pill with the time in the gutter, a dot, and a line across the day.</summary>
internal sealed class NowLine : FrameworkElement
{
    public static readonly DependencyProperty MinuteProperty = DependencyProperty.Register(
        nameof(Minute), typeof(double), typeof(NowLine), new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(NowLine), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PixelsPerMinuteProperty = DependencyProperty.Register(
        nameof(PixelsPerMinute), typeof(double), typeof(NowLine), new FrameworkPropertyMetadata(1.2, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GutterWidthProperty = DependencyProperty.Register(
        nameof(GutterWidth), typeof(double), typeof(NowLine), new FrameworkPropertyMetadata(56.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(NowLine), new FrameworkPropertyMetadata(Brushes.Red, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextBrushProperty = DependencyProperty.Register(
        nameof(TextBrush), typeof(Brush), typeof(NowLine), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(
        typeof(NowLine), new FrameworkPropertyMetadata(SystemFonts.MessageFontSize, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner(
        typeof(NowLine), new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    public NowLine()
    {
        IsHitTestVisible = false;
    }

    public double Minute
    {
        get => (double)GetValue(MinuteProperty);
        set => SetValue(MinuteProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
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

    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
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

    protected override Size MeasureOverride(Size availableSize) => default;

    protected override void OnRender(DrawingContext dc)
    {
        if (double.IsNaN(Minute))
        {
            return;
        }

        var y = Minute * PixelsPerMinute;
        var gutter = GutterWidth;
        var pen = new Pen(LineBrush, 2);
        pen.Freeze();
        dc.DrawLine(pen, new Point(gutter, y), new Point(ActualWidth, y));
        dc.DrawEllipse(LineBrush, null, new Point(gutter, y), 4, 4);

        if (string.IsNullOrEmpty(Label))
        {
            return;
        }

        var text = new FormattedText(
            Label, CultureInfo.CurrentCulture, FlowDirection,
            new Typeface(FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            FontSize, TextBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var pillWidth = text.Width + 10;
        var pillHeight = text.Height + 2;
        var pill = new Rect(Math.Max(0, gutter - 6 - pillWidth), y - (pillHeight / 2), pillWidth, pillHeight);
        dc.DrawRoundedRectangle(LineBrush, null, pill, pillHeight / 2, pillHeight / 2);
        dc.DrawText(text, new Point(pill.X + 5, pill.Y + 1));
    }
}
