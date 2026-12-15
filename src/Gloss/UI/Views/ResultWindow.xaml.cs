using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Gloss.Services;
using Gloss.UI.ViewModels;

namespace Gloss.UI.Views;

public partial class ResultWindow : Window
{
    private const double OriginalExpandedHeight = 180;

    private readonly ResultViewModel _viewModel;
    private bool _wasActive;
    private bool _allowClose;
    private int _motionVersion;
    private int _originalVersion;
    private long _ignoreDeactivateUntil;

    public Func<bool>? CloseOnDeactivateProvider { get; set; }

    public ResultWindow(ResultViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        SourceInitialized += (_, _) => ThemeManager.ApplyWindowChrome(this);
        Activated += (_, _) => _wasActive = true;
        Deactivated += (_, _) =>
        {
            // Showing the window can briefly bounce activation (the OS foreground lock or the hotkey's
            // owner reclaiming focus) before ForceForeground settles it. Do not hide during that window.
            if (Environment.TickCount64 < _ignoreDeactivateUntil)
            {
                return;
            }

            if (!_wasActive)
            {
                return;
            }

            _wasActive = false;
            if (CloseOnDeactivateProvider?.Invoke() ?? true)
            {
                HideWithCancel();
            }
        };
        PreviewKeyDown += OnPreviewKeyDown;
        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                HideWithCancel();
            }
        };
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public void ShowResult(double? anchorLeft = null, double? anchorTop = null)
    {
        _ignoreDeactivateUntil = Environment.TickCount64 + 350;
        var animate = !IsVisible || Opacity < 1;
        var version = ++_motionVersion;
        var hasAnchor = anchorLeft.HasValue && anchorTop.HasValue;
        if (animate)
        {
            Motion.PrepareWindowEnter(this, RootGrid);
        }

        if (!IsVisible)
        {
            // Pre-position using the measured content height so the first frame does not appear at a stale spot.
            RootGrid.Measure(new Size(Width, double.PositiveInfinity));
            if (hasAnchor)
            {
                ForegroundHelper.PositionAt(this, anchorLeft!.Value, anchorTop!.Value, Width, RootGrid.DesiredSize.Height);
            }
            else
            {
                ForegroundHelper.PositionNearCursor(this, Width, RootGrid.DesiredSize.Height);
            }

            Show();
        }

        UpdateLayout();
        if (hasAnchor)
        {
            ForegroundHelper.PositionAt(this, anchorLeft!.Value, anchorTop!.Value, ActualWidth, ActualHeight);
        }
        else
        {
            ForegroundHelper.PositionNearCursor(this, ActualWidth, ActualHeight);
        }

        ForegroundHelper.ForceForeground(this);

        if (animate)
        {
            Motion.RevealWindow(this, RootGrid, () => version == _motionVersion && IsVisible);
        }

        LogService.Info($"Result window shown: visible={IsVisible}, active={IsActive}, pos={Left:0},{Top:0}, size={ActualWidth:0}x{ActualHeight:0}.");
    }

    public void HideWithCancel()
    {
        LogService.Info("Result window hidden because it lost focus.");
        _viewModel.Cancel();
        _wasActive = false;
        HideImmediate();
    }

    private void HideAnimatedWithCancel()
    {
        _viewModel.Cancel();
        _wasActive = false;
        var version = ++_motionVersion;
        Motion.PlayExit(RootGrid, () =>
        {
            if (version == _motionVersion)
            {
                HideImmediate();
            }
        });
    }

    private void HideImmediate()
    {
        _motionVersion++;
        Motion.Reset(RootGrid);
        Hide();
    }

    public void ForceClose()
    {
        _allowClose = true;
        _viewModel.Cancel();
        Motion.Reset(RootGrid);
        Close();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideAnimatedWithCancel();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ResultViewModel.IsOriginalExpanded))
        {
            AnimateOriginal(_viewModel.IsOriginalExpanded);
            return;
        }

        if (e.PropertyName != nameof(ResultViewModel.TranslatedText))
        {
            return;
        }

        if (string.IsNullOrEmpty(_viewModel.TranslatedText))
        {
            ContentScroll.ScrollToTop();
            return;
        }

        if (_viewModel.IsStreaming)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => ContentScroll.ScrollToEnd()));
        }
    }

    private void AnimateOriginal(bool expand)
    {
        _originalVersion++;

        if (!IsVisible)
        {
            SnapOriginal(expand);
            return;
        }

        if (expand)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            OriginalPanel.Visibility = Visibility.Visible;
            OriginalPanel.BeginAnimation(FrameworkElement.MaxHeightProperty,
                new DoubleAnimation(0, OriginalExpandedHeight, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            OriginalPanel.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            return;
        }

        var version = _originalVersion;
        var current = double.IsNaN(OriginalPanel.ActualHeight) ? 0 : Math.Max(0, OriginalPanel.ActualHeight);
        var shrink = new DoubleAnimation(current, 0, TimeSpan.FromMilliseconds(150))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
        };
        shrink.Completed += (_, _) =>
        {
            if (version == _originalVersion)
            {
                SnapOriginal(false);
            }
        };
        OriginalPanel.BeginAnimation(FrameworkElement.MaxHeightProperty, shrink);
        OriginalPanel.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(OriginalPanel.Opacity, 0, TimeSpan.FromMilliseconds(130)));
    }

    private void SnapOriginal(bool expand)
    {
        OriginalPanel.BeginAnimation(FrameworkElement.MaxHeightProperty, null);
        OriginalPanel.BeginAnimation(UIElement.OpacityProperty, null);
        OriginalPanel.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
        OriginalPanel.MaxHeight = expand ? OriginalExpandedHeight : 0;
        OriginalPanel.Opacity = expand ? 1 : 0;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        HideAnimatedWithCancel();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // DragMove can throw if the button was released already.
            }
        }
    }
}
