using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Gloss.UI;

/// <summary>
/// Adds eased wheel scrolling to a ScrollViewer. Intended for pixel-based scrolling
/// (<c>CanContentScroll=False</c>) so the last item lands flush against the viewport.
/// </summary>
public static class ScrollBehavior
{
    public static readonly DependencyProperty SmoothWheelProperty = DependencyProperty.RegisterAttached(
        "SmoothWheel",
        typeof(bool),
        typeof(ScrollBehavior),
        new PropertyMetadata(false, OnSmoothWheelChanged));

    private static readonly DependencyProperty AnimatedOffsetProperty = DependencyProperty.RegisterAttached(
        "AnimatedOffset",
        typeof(double),
        typeof(ScrollBehavior),
        new PropertyMetadata(0.0, OnAnimatedOffsetChanged));

    public static bool GetSmoothWheel(DependencyObject obj) => (bool)obj.GetValue(SmoothWheelProperty);

    public static void SetSmoothWheel(DependencyObject obj, bool value) => obj.SetValue(SmoothWheelProperty, value);

    /// <summary>Wheel step in pixels, scaled to roughly a quarter of the viewport.</summary>
    internal static double GetStep(ScrollViewer viewer) => Math.Max(48.0, viewer.ViewportHeight * 0.26);

    /// <summary>Scrolls by a pixel delta (positive scrolls down) with an eased animation.</summary>
    internal static void ScrollBy(ScrollViewer viewer, double delta)
    {
        if (viewer.ScrollableHeight <= 0 || Math.Abs(delta) < 0.01)
        {
            return;
        }

        var current = viewer.VerticalOffset;
        var target = Math.Clamp(current + delta, 0, viewer.ScrollableHeight);
        if (Math.Abs(target - current) < 0.01)
        {
            return;
        }

        // Persist the pre-animation offset as the base value so replacing an in-flight animation never snaps back.
        viewer.SetCurrentValue(AnimatedOffsetProperty, current);
        viewer.BeginAnimation(AnimatedOffsetProperty, new DoubleAnimation(current, target, TimeSpan.FromMilliseconds(190))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.HoldEnd,
        });
    }

    private static void OnSmoothWheelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            viewer.PreviewMouseWheel += OnPreviewMouseWheel;
        }
        else
        {
            viewer.PreviewMouseWheel -= OnPreviewMouseWheel;
        }
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ScrollViewer viewer || e.Delta == 0)
        {
            return;
        }

        // Scroll an inner scrollable region under the cursor (e.g. a multiline TextBox) before the page.
        var inner = FindInnerScrollable(e.OriginalSource as DependencyObject, viewer);
        if (inner != null)
        {
            e.Handled = true;
            ScrollViewerByWheel(inner, e.Delta);
            return;
        }

        if (viewer.ScrollableHeight <= 0)
        {
            return;
        }

        e.Handled = true;
        ScrollViewerByWheel(viewer, e.Delta);
    }

    private static void ScrollViewerByWheel(ScrollViewer viewer, int delta)
    {
        var notches = delta / 120.0;
        if (viewer.CanContentScroll)
        {
            var lines = SystemParameters.WheelScrollLines;
            var step = lines > 0 ? lines : Math.Max(1, viewer.ViewportHeight - 1);
            var target = Math.Clamp(viewer.VerticalOffset - notches * step, 0, viewer.ScrollableHeight);
            viewer.ScrollToVerticalOffset(target);
            return;
        }

        ScrollBy(viewer, -notches * GetStep(viewer));
    }

    private static ScrollViewer? FindInnerScrollable(DependencyObject? source, ScrollViewer boundary)
    {
        var current = source;
        while (current != null && !ReferenceEquals(current, boundary))
        {
            if (current is ScrollViewer { ScrollableHeight: > 0 } inner)
            {
                return inner;
            }

            current = current is Visual
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return null;
    }

    private static void OnAnimatedOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ScrollViewer viewer)
        {
            viewer.ScrollToVerticalOffset((double)e.NewValue);
        }
    }
}
