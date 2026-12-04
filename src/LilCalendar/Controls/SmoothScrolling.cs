using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LilCalendar.Controls;

/// <summary>
/// Smooth, proportional mouse-wheel and touchpad scrolling for a <see cref="ScrollViewer"/>, with a rubber-band
/// bounce at either end. WPF's own handling moves a fixed distance for every wheel message, which makes precision
/// touchpads (which send many small messages) scroll far too fast.
/// </summary>
public static class SmoothScrolling
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(SmoothScrolling), new PropertyMetadata(false, OnIsEnabledChanged));

    private static readonly DependencyProperty ScrollerProperty = DependencyProperty.RegisterAttached(
        "Scroller", typeof(Scroller), typeof(SmoothScrolling));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer)
        {
            return;
        }

        (viewer.GetValue(ScrollerProperty) as Scroller)?.Detach();
        viewer.ClearValue(ScrollerProperty);
        if (e.NewValue is true)
        {
            viewer.SetValue(ScrollerProperty, new Scroller(viewer));
        }
    }

    /// <summary>
    /// Tracks a logical position that may run past either end. The part within range is the scroll offset; the
    /// part beyond it is shown, with resistance, by translating the content.
    /// </summary>
    private sealed class Scroller
    {
        private const double PixelsPerLine = 16;
        private const double FollowSeconds = 0.07;
        private const double SpringBackSeconds = 0.11;
        private const double SettleAfterSeconds = 0.09;
        private const double MaxOverscroll = 160;
        private const double MaxStretch = 90;

        private readonly ScrollViewer viewer;
        private readonly TranslateTransform stretch = new();
        private readonly Stopwatch sinceInput = new();
        private UIElement? content;
        private double position;
        private double target;
        private double expectedOffset = double.NaN;
        private TimeSpan lastFrame;
        private bool animating;

        public Scroller(ScrollViewer viewer)
        {
            this.viewer = viewer;
            viewer.PreviewMouseWheel += OnMouseWheel;
            viewer.ScrollChanged += OnScrollChanged;
        }

        private double Max => Math.Max(0, viewer.ScrollableHeight);

        public void Detach()
        {
            Stop();
            viewer.PreviewMouseWheel -= OnMouseWheel;
            viewer.ScrollChanged -= OnScrollChanged;
        }

        private void OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled || Keyboard.Modifiers != ModifierKeys.None || viewer.ScrollableHeight <= 0 && !animating)
            {
                return;
            }

            e.Handled = true;
            var lines = SystemParameters.WheelScrollLines;
            var perNotch = lines > 0 ? lines * PixelsPerLine : viewer.ViewportHeight;
            var distance = -e.Delta / (double)Mouse.MouseWheelDeltaForOneLine * perNotch;

            if (!SystemParameters.ClientAreaAnimation)
            {
                viewer.ScrollToVerticalOffset(Math.Clamp(viewer.VerticalOffset + distance, 0, Max));
                return;
            }

            if (!animating)
            {
                position = target = viewer.VerticalOffset;
            }

            target = Math.Clamp(target + distance, -MaxOverscroll, Max + MaxOverscroll);
            sinceInput.Restart();
            Start();
        }

        private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            // Scrolling from elsewhere (the scroll bar, keyboard, or code) takes over from the animation.
            if (animating && e.VerticalChange != 0 && Math.Abs(viewer.VerticalOffset - expectedOffset) > 0.5)
            {
                Stop();
            }
        }

        private void Start()
        {
            if (animating)
            {
                return;
            }

            animating = true;
            lastFrame = TimeSpan.Zero;
            content = viewer.Content as UIElement;
            if (content is not null)
            {
                content.RenderTransform = stretch;
            }

            CompositionTarget.Rendering += OnRendering;
        }

        private void Stop()
        {
            if (!animating)
            {
                return;
            }

            animating = false;
            CompositionTarget.Rendering -= OnRendering;
            stretch.Y = 0;
            expectedOffset = double.NaN;
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            var now = ((RenderingEventArgs)e).RenderingTime;
            if (now == lastFrame)
            {
                return;
            }

            var seconds = lastFrame == TimeSpan.Zero ? 1 / 60.0 : Math.Min((now - lastFrame).TotalSeconds, 0.1);
            lastFrame = now;

            var max = Max;
            var overscrolled = target < 0 || target > max;
            if (overscrolled && sinceInput.Elapsed.TotalSeconds > SettleAfterSeconds)
            {
                target = Math.Clamp(target, 0, max);
            }

            var tau = overscrolled || position < 0 || position > max ? SpringBackSeconds : FollowSeconds;
            position += (target - position) * (1 - Math.Exp(-seconds / tau));
            var done = Math.Abs(target - position) < 0.3 && target >= 0 && target <= max;
            if (done)
            {
                position = target;
            }

            var offset = Math.Clamp(position, 0, max);
            if (Math.Abs(offset - viewer.VerticalOffset) > 0.01)
            {
                expectedOffset = offset;
                viewer.ScrollToVerticalOffset(offset);
            }

            stretch.Y = -Stretch(position - offset);
            if (done)
            {
                Stop();
            }
        }

        /// <summary>Rubber-band resistance: the farther past the end, the less the content moves.</summary>
        private static double Stretch(double overscroll) =>
            Math.Sign(overscroll) * MaxStretch * (1 - 1 / (Math.Abs(overscroll) / MaxStretch * 0.55 + 1));
    }
}
