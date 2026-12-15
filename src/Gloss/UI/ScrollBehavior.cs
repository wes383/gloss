using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Gloss.UI;

/// <summary>
/// Adds eased wheel scrolling to a ScrollViewer. Intended for pixel-based scrolling
/// (<c>CanContentScroll=False</c>) so the last item lands flush against the viewport.
/// Uses a single per-frame interpolation loop instead of restarting an animation for every
/// wheel event, which keeps high-frequency touchpad input smooth.
/// </summary>
public static class ScrollBehavior
{
    private static readonly ConditionalWeakTable<ScrollViewer, ScrollState> States = new();

    public static readonly DependencyProperty SmoothWheelProperty = DependencyProperty.RegisterAttached(
        "SmoothWheel",
        typeof(bool),
        typeof(ScrollBehavior),
        new PropertyMetadata(false, OnSmoothWheelChanged));

    public static bool GetSmoothWheel(DependencyObject obj) => (bool)obj.GetValue(SmoothWheelProperty);

    public static void SetSmoothWheel(DependencyObject obj, bool value) => obj.SetValue(SmoothWheelProperty, value);

    /// <summary>Wheel step in pixels, scaled to roughly a quarter of the viewport.</summary>
    internal static double GetStep(ScrollViewer viewer) => Math.Max(48.0, viewer.ViewportHeight * 0.26);

    /// <summary>Applies a raw mouse-wheel delta (120 per notch) to the viewer.</summary>
    internal static void ApplyWheel(ScrollViewer viewer, int delta)
    {
        if (delta == 0 || viewer.ScrollableHeight <= 0)
        {
            return;
        }

        var notches = delta / 120.0;
        if (viewer.CanContentScroll)
        {
            var lines = SystemParameters.WheelScrollLines;
            var step = lines > 0 ? lines : Math.Max(1, viewer.ViewportHeight - 1);
            var target = Math.Clamp(viewer.VerticalOffset - notches * step, 0, viewer.ScrollableHeight);
            viewer.ScrollToVerticalOffset(target);
            return;
        }

        ScrollByPixels(viewer, -notches * GetStep(viewer));
    }

    /// <summary>Stops any in-flight smooth scroll (for example when a dropdown closes).</summary>
    internal static void Cancel(ScrollViewer viewer)
    {
        if (States.TryGetValue(viewer, out var state))
        {
            state.Stop();
        }
    }

    /// <summary>Queues a pixel delta (positive scrolls down); the target accumulates across events.</summary>
    private static void ScrollByPixels(ScrollViewer viewer, double delta)
    {
        if (Math.Abs(delta) < 0.001)
        {
            return;
        }

        States.GetValue(viewer, static v => new ScrollState(v)).Add(delta);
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
            Cancel(viewer);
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
            ApplyWheel(inner, e.Delta);
            return;
        }

        if (viewer.ScrollableHeight <= 0)
        {
            return;
        }

        e.Handled = true;
        ApplyWheel(viewer, e.Delta);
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

    /// <summary>
    /// Frame-driven exponential follow toward a continuously updated target. Input events only move the
    /// target, so dense touchpad wheel events never restart or interrupt the animation.
    /// </summary>
    private sealed class ScrollState
    {
        private const double TimeConstantSeconds = 0.05;
        private const double SettleDistance = 0.35;

        private readonly ScrollViewer _viewer;
        private long _lastTimestamp;
        private bool _running;
        private double _current;
        private double _target;

        public ScrollState(ScrollViewer viewer)
        {
            _viewer = viewer;
        }

        public void Add(double delta)
        {
            if (!_running)
            {
                _current = _viewer.VerticalOffset;
                _target = _current;
            }

            _target = Math.Clamp(_target + delta, 0, _viewer.ScrollableHeight);
            if (!_running)
            {
                _running = true;
                _lastTimestamp = Stopwatch.GetTimestamp();
                CompositionTarget.Rendering += OnRendering;
            }
        }

        public void Stop()
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            CompositionTarget.Rendering -= OnRendering;
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            if (!_viewer.IsVisible || _viewer.ScrollableHeight <= 0)
            {
                Stop();
                return;
            }

            var now = Stopwatch.GetTimestamp();
            var dt = (now - _lastTimestamp) / (double)Stopwatch.Frequency;
            _lastTimestamp = now;
            if (dt <= 0)
            {
                return;
            }

            if (dt > 0.05)
            {
                dt = 0.05;
            }

            var diff = _target - _current;
            if (Math.Abs(diff) <= SettleDistance)
            {
                _current = _target;
                _viewer.ScrollToVerticalOffset(_current);
                Stop();
                return;
            }

            var factor = 1.0 - Math.Exp(-dt / TimeConstantSeconds);
            _current += diff * factor;
            _viewer.ScrollToVerticalOffset(_current);
        }
    }
}
