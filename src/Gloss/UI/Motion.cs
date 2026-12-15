using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Gloss.UI;

/// <summary>
/// Shared window and panel motion helpers. All animations only touch Opacity and transforms
/// so they stay on the compositor thread and never trigger layout passes.
/// </summary>
public static class Motion
{
    public const int EnterDurationMs = 230;
    public const int ExitDurationMs = 130;

    private static CubicEase EaseOut() => new() { EasingMode = EasingMode.EaseOut };

    private static CubicEase EaseIn() => new() { EasingMode = EasingMode.EaseIn };

    /// <summary>Places the element in its pre-enter state so the first rendered frame does not flash.</summary>
    public static void PrepareEnter(FrameworkElement root, double offsetY = 10, double scale = 0.985)
    {
        var (scaleTransform, translate) = EnsureTransform(root);
        ClearAnimations(root, scaleTransform, translate);
        root.Opacity = 0;
        scaleTransform.ScaleX = scale;
        scaleTransform.ScaleY = scale;
        translate.X = 0;
        translate.Y = offsetY;
    }

    /// <summary>Prepares a layered window and its root for an animated entrance without flashing stale content.</summary>
    public static void PrepareWindowEnter(Window window, FrameworkElement root, double offsetY = 10, double scale = 0.985)
    {
        window.Opacity = 0;
        PrepareEnter(root, offsetY, scale);
    }

    /// <summary>
    /// Starts the entrance one composition frame after a window is shown, once the transparent first frame
    /// has replaced any surface retained from the previous show.
    /// </summary>
    public static void RevealWindow(
        Window window,
        FrameworkElement root,
        Func<bool> isCurrent,
        double offsetY = 10,
        double scale = 0.985,
        int durationMs = EnterDurationMs)
    {
        EventHandler? handler = null;
        handler = (_, _) =>
        {
            CompositionTarget.Rendering -= handler;
            if (!isCurrent() || !window.IsVisible)
            {
                return;
            }

            window.Opacity = 1;
            PlayEnter(root, offsetY, scale, durationMs);
        };

        CompositionTarget.Rendering += handler;
    }

    public static void PlayEnter(FrameworkElement root, double offsetY = 10, double scale = 0.985, int durationMs = EnterDurationMs)
    {
        var (scaleTransform, translate) = EnsureTransform(root);
        var ease = EaseOut();
        var duration = TimeSpan.FromMilliseconds(durationMs);
        root.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(scale, 1, duration) { EasingFunction = ease });
        scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(scale, 1, duration) { EasingFunction = ease });
        translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(offsetY, 0, duration) { EasingFunction = ease });
    }

    /// <summary>
    /// Fades the element out and invokes <paramref name="completed"/> on the UI thread once done.
    /// Callers are responsible for resetting the element (via <see cref="Reset"/>) before hiding.
    /// </summary>
    public static void PlayExit(FrameworkElement root, Action completed, int durationMs = ExitDurationMs, double scale = 0.985)
    {
        var (scaleTransform, translate) = EnsureTransform(root);
        var ease = EaseIn();
        var duration = TimeSpan.FromMilliseconds(durationMs);
        var fade = new DoubleAnimation(root.Opacity, 0, duration)
        {
            EasingFunction = ease,
            FillBehavior = FillBehavior.HoldEnd,
        };
        fade.Completed += (_, _) => completed();
        root.BeginAnimation(UIElement.OpacityProperty, fade);
        scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, scale, duration) { EasingFunction = ease });
        scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, scale, duration) { EasingFunction = ease });
        translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, 4, duration) { EasingFunction = ease });
    }

    /// <summary>Clears any running animation and restores the visible base state.</summary>
    public static void Reset(FrameworkElement root)
    {
        var (scaleTransform, translate) = EnsureTransform(root);
        ClearAnimations(root, scaleTransform, translate);
        root.Opacity = 1;
        scaleTransform.ScaleX = 1;
        scaleTransform.ScaleY = 1;
        translate.X = 0;
        translate.Y = 0;
    }

    /// <summary>
    /// Clears a layered window's surface before hiding it. Windows keeps the last presented frame of a
    /// hidden layered window, so a plain Show() would flash that stale frame before the new one arrives.
    /// The actual Hide is deferred a couple of frames so the transparent frame is presented first.
    /// </summary>
    public static void HideCleared(Window window, FrameworkElement root, Func<bool> isCurrent, Action hide, int delayMs = 50)
    {
        window.Opacity = 0;
        root.Opacity = 0;

        // Background priority runs after the render pass has submitted the cleared frame.
        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(delayMs),
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (isCurrent() && window.IsVisible)
            {
                hide();
            }
        };
        timer.Start();
    }

    /// <summary>Fades and slides a panel in from the right, used when switching settings sections.</summary>
    public static void Reveal(FrameworkElement element, double offsetX = 10, int durationMs = 220)
    {
        var (_, translate) = EnsureTransform(element);
        var ease = EaseOut();
        var duration = TimeSpan.FromMilliseconds(durationMs);
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(offsetX, 0, duration) { EasingFunction = ease });
    }

    private static void ClearAnimations(FrameworkElement root, ScaleTransform scaleTransform, TranslateTransform translate)
    {
        root.BeginAnimation(UIElement.OpacityProperty, null);
        scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        translate.BeginAnimation(TranslateTransform.XProperty, null);
        translate.BeginAnimation(TranslateTransform.YProperty, null);
    }

    private static (ScaleTransform Scale, TranslateTransform Translate) EnsureTransform(FrameworkElement root)
    {
        if (root.RenderTransform is TransformGroup { Children.Count: 2 } group
            && group.Children[0] is ScaleTransform existingScale
            && group.Children[1] is TranslateTransform existingTranslate)
        {
            return (existingScale, existingTranslate);
        }

        root.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = new ScaleTransform(1, 1);
        var translate = new TranslateTransform(0, 0);
        root.RenderTransform = new TransformGroup { Children = { scale, translate } };
        return (scale, translate);
    }
}
