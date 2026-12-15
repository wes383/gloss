using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Gloss.Interop;

namespace Gloss.UI;

/// <summary>
/// Routes wheel input to an open ComboBox dropdown. The popup is a non-activating window,
/// so Windows delivers wheel messages to the focused main window; without this hook the
/// page behind the dropdown scrolls instead of the item list.
/// </summary>
public static class ComboBoxScrollBehavior
{
    public static readonly DependencyProperty WheelScrollProperty = DependencyProperty.RegisterAttached(
        "WheelScroll",
        typeof(bool),
        typeof(ComboBoxScrollBehavior),
        new PropertyMetadata(false, OnWheelScrollChanged));

    private static readonly DependencyProperty HookStateProperty = DependencyProperty.RegisterAttached(
        "HookState",
        typeof(WheelHook),
        typeof(ComboBoxScrollBehavior),
        new PropertyMetadata(null));

    public static bool GetWheelScroll(DependencyObject obj) => (bool)obj.GetValue(WheelScrollProperty);

    public static void SetWheelScroll(DependencyObject obj, bool value) => obj.SetValue(WheelScrollProperty, value);

    private static void OnWheelScrollChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ComboBox combo)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            combo.DropDownOpened += OnDropDownOpened;
            combo.DropDownClosed += OnDropDownClosed;
            combo.Unloaded += OnUnloaded;
        }
        else
        {
            combo.DropDownOpened -= OnDropDownOpened;
            combo.DropDownClosed -= OnDropDownClosed;
            combo.Unloaded -= OnUnloaded;
            Detach(combo);
        }
    }

    private static void OnDropDownOpened(object? sender, EventArgs e)
    {
        if (sender is not ComboBox combo)
        {
            return;
        }

        Detach(combo);

        var window = Window.GetWindow(combo);
        var popup = combo.Template.FindName("Popup", combo) as Popup;
        var content = popup?.Child as FrameworkElement;
        var viewer = content != null ? FindScrollViewer(content) : null;
        if (window == null || content == null || viewer == null)
        {
            return;
        }

        var hook = new WheelHook(window, combo, content, viewer);
        window.PreviewMouseWheel += hook.Handler;
        combo.SetValue(HookStateProperty, hook);
    }

    private static void OnDropDownClosed(object? sender, EventArgs e)
    {
        if (sender is ComboBox combo)
        {
            Detach(combo);
        }
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is ComboBox combo)
        {
            Detach(combo);
        }
    }

    private static void Detach(ComboBox combo)
    {
        if (combo.GetValue(HookStateProperty) is WheelHook hook)
        {
            hook.Window.PreviewMouseWheel -= hook.Handler;
            combo.SetValue(HookStateProperty, null);
        }
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer viewer)
        {
            return viewer;
        }

        if (root is Border { Child: DependencyObject child })
        {
            return FindScrollViewer(child);
        }

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var found = FindScrollViewer(VisualTreeHelper.GetChild(root, i));
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static bool IsCursorOver(FrameworkElement element)
    {
        if (!element.IsVisible || !NativeMethods.GetCursorPos(out var cursor))
        {
            return false;
        }

        try
        {
            var topLeft = element.PointToScreen(new Point(0, 0));
            var dpi = VisualTreeHelper.GetDpi(element);
            var right = topLeft.X + element.ActualWidth * dpi.DpiScaleX;
            var bottom = topLeft.Y + element.ActualHeight * dpi.DpiScaleY;
            return cursor.X >= topLeft.X && cursor.X <= right && cursor.Y >= topLeft.Y && cursor.Y <= bottom;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private sealed class WheelHook
    {
        public WheelHook(Window window, ComboBox combo, FrameworkElement content, ScrollViewer viewer)
        {
            Window = window;
            Content = content;
            Viewer = viewer;
            Handler = (_, args) =>
            {
                if (!IsCursorOver(Content) && !IsCursorOver(combo))
                {
                    return;
                }

                args.Handled = true;
                var notches = args.Delta / 120.0;
                ScrollBehavior.ScrollBy(Viewer, -notches * ScrollBehavior.GetStep(Viewer));
            };
        }

        public Window Window { get; }

        public FrameworkElement Content { get; }

        public ScrollViewer Viewer { get; }

        public MouseWheelEventHandler Handler { get; }
    }
}
