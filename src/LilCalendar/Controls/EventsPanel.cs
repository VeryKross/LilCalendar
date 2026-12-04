using System.Windows;
using System.Windows.Controls;

namespace LilCalendar.Controls;

/// <summary>
/// Places each event card at its time of day and in its overlap column. Children carry their position in the
/// attached <c>StartMinute</c>, <c>EndMinute</c>, <c>Column</c>, and <c>ColumnCount</c> properties.
/// </summary>
internal sealed class EventsPanel : Panel
{
    private const double LeftInset = 4;
    private const double RightInset = 8;
    private const double ColumnGap = 2;
    private const double MinimumHeight = 16;

    public static readonly DependencyProperty StartMinuteProperty = DependencyProperty.RegisterAttached(
        "StartMinute", typeof(double), typeof(EventsPanel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentArrange | FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static readonly DependencyProperty EndMinuteProperty = DependencyProperty.RegisterAttached(
        "EndMinute", typeof(double), typeof(EventsPanel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentArrange | FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static readonly DependencyProperty ColumnProperty = DependencyProperty.RegisterAttached(
        "Column", typeof(int), typeof(EventsPanel), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsParentArrange | FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static readonly DependencyProperty ColumnCountProperty = DependencyProperty.RegisterAttached(
        "ColumnCount", typeof(int), typeof(EventsPanel), new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsParentArrange | FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static readonly DependencyProperty TotalMinutesProperty = DependencyProperty.Register(
        nameof(TotalMinutes), typeof(double), typeof(EventsPanel), new FrameworkPropertyMetadata(1440.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty PixelsPerMinuteProperty = DependencyProperty.Register(
        nameof(PixelsPerMinute), typeof(double), typeof(EventsPanel), new FrameworkPropertyMetadata(1.2, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty GutterWidthProperty = DependencyProperty.Register(
        nameof(GutterWidth), typeof(double), typeof(EventsPanel), new FrameworkPropertyMetadata(56.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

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

    public static double GetStartMinute(DependencyObject element) => (double)element.GetValue(StartMinuteProperty);

    public static void SetStartMinute(DependencyObject element, double value) => element.SetValue(StartMinuteProperty, value);

    public static double GetEndMinute(DependencyObject element) => (double)element.GetValue(EndMinuteProperty);

    public static void SetEndMinute(DependencyObject element, double value) => element.SetValue(EndMinuteProperty, value);

    public static int GetColumn(DependencyObject element) => (int)element.GetValue(ColumnProperty);

    public static void SetColumn(DependencyObject element, int value) => element.SetValue(ColumnProperty, value);

    public static int GetColumnCount(DependencyObject element) => (int)element.GetValue(ColumnCountProperty);

    public static void SetColumnCount(DependencyObject element, int value) => element.SetValue(ColumnCountProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        foreach (UIElement child in InternalChildren)
        {
            var rect = Place(child, width);
            child.Measure(rect.Size);
        }

        return new Size(width, TotalMinutes * PixelsPerMinute);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Arrange(Place(child, finalSize.Width));
        }

        return finalSize;
    }

    private Rect Place(UIElement child, double width)
    {
        var ppm = PixelsPerMinute;
        var left = GutterWidth + LeftInset;
        var available = Math.Max(0, width - RightInset - left);
        var count = Math.Max(1, GetColumnCount(child));
        var column = Math.Clamp(GetColumn(child), 0, count - 1);
        var columnWidth = Math.Max(0, (available - (ColumnGap * (count - 1))) / count);
        var top = GetStartMinute(child) * ppm;
        var height = Math.Max(MinimumHeight, ((GetEndMinute(child) - GetStartMinute(child)) * ppm) - 1);
        return new Rect(left + (column * (columnWidth + ColumnGap)), top + 1, columnWidth, height);
    }
}
