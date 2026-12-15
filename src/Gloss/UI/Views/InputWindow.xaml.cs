using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Gloss.Config;
using Gloss.Services;
using Gloss.UI.ViewModels;

namespace Gloss.UI.Views;

public partial class InputWindow : Window
{
    private readonly InputViewModel _viewModel;
    private bool _isComposing;
    private bool _wasActive;
    private bool _allowClose;
    private int _motionVersion;
    private long _ignoreDeactivateUntil;

    public InputWindow(InputViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        InputBox.TextChanged += (_, _) => OnInputTextChanged();
        InputBox.LostKeyboardFocus += (_, _) =>
        {
            _isComposing = false;
            UpdatePlaceholder();
        };
        TextCompositionManager.AddPreviewTextInputStartHandler(InputBox, OnCompositionStart);
        TextCompositionManager.AddPreviewTextInputUpdateHandler(InputBox, OnCompositionUpdate);

        SourceInitialized += (_, _) => ThemeManager.ApplyWindowChrome(this);
        Activated += (_, _) => _wasActive = true;
        Deactivated += (_, _) =>
        {
            // Showing the window can briefly bounce activation before ForceForeground settles it; ignore that.
            if (Environment.TickCount64 < _ignoreDeactivateUntil)
            {
                return;
            }

            // Hide only after the window actually had focus, so a failed focus grab does not hide it immediately.
            if (_wasActive)
            {
                _wasActive = false;
                HideImmediate();
            }
        };
        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                HideImmediate();
            }
        };
    }

    public void ShowInput(AppConfig config)
    {
        _isComposing = false;
        _viewModel.Reset(config.TargetLanguage, config.BilingualEnabled, config.BilingualLanguageA, config.BilingualLanguageB);
        _wasActive = false;
        _ignoreDeactivateUntil = Environment.TickCount64 + 350;
        var animate = !IsVisible || Opacity < 1;
        var version = ++_motionVersion;

        if (animate)
        {
            // Measure first so the centered position does not shift after the window is shown.
            Motion.PrepareWindowEnter(this, RootGrid);
            RootGrid.Measure(new Size(Width, double.PositiveInfinity));
            ForegroundHelper.CenterOnCursorScreen(this, Width, RootGrid.DesiredSize.Height);
        }

        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();
        ForegroundHelper.CenterOnCursorScreen(this, ActualWidth, ActualHeight);
        ForegroundHelper.ForceForeground(this);

        if (animate)
        {
            Motion.RevealWindow(this, RootGrid, () => version == _motionVersion && IsVisible);
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            InputBox.Focus();
            Keyboard.Focus(InputBox);
            InputBox.CaretIndex = InputBox.Text.Length;
        }));
    }

    public void ForceClose()
    {
        _allowClose = true;
        Motion.Reset(RootGrid);
        Close();
    }

    private void HideImmediate()
    {
        var version = ++_motionVersion;
        Motion.Reset(RootGrid);
        Motion.HideCleared(this, RootGrid, () => version == _motionVersion, Hide);
    }

    private void HideAnimated()
    {
        var version = ++_motionVersion;
        Motion.PlayExit(RootGrid, () =>
        {
            if (version == _motionVersion)
            {
                HideImmediate();
            }
        });
    }

    private void Submit()
    {
        if (!_viewModel.CanTranslate)
        {
            return;
        }

        _viewModel.Submit();
    }

    private void Translate_Click(object sender, RoutedEventArgs e)
    {
        HideImmediate();
        Submit();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        HideAnimated();
    }

    private void InputBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Let the IME handle keys while composing (e.g. Enter confirming Chinese candidates).
        if (e.Key == Key.ImeProcessed)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideAnimated();
            return;
        }

        if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
        {
            e.Handled = true;
            HideImmediate();
            Submit();
        }
    }

    private void OnInputTextChanged()
    {
        if (!string.IsNullOrEmpty(InputBox.Text))
        {
            _isComposing = false;
        }

        UpdatePlaceholder();
    }

    private void OnCompositionStart(object sender, TextCompositionEventArgs e)
    {
        _isComposing = true;
        UpdatePlaceholder();
    }

    private void OnCompositionUpdate(object sender, TextCompositionEventArgs e)
    {
        _isComposing = !string.IsNullOrEmpty(e.TextComposition?.CompositionText);
        UpdatePlaceholder();
    }

    // Hide the overlay while the IME holds uncommitted composition text, which leaves TextBox.Text empty.
    private void UpdatePlaceholder()
    {
        InputPlaceholder.Visibility = string.IsNullOrEmpty(InputBox.Text) && !_isComposing
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void InputBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0)
        {
            return;
        }

        var viewer = FindScrollViewer(InputBox);
        if (viewer == null || viewer.ScrollableHeight <= 0)
        {
            return;
        }

        // TextBox ignores the wheel while unfocused; scroll its content host explicitly.
        e.Handled = true;
        var lines = SystemParameters.WheelScrollLines;
        var step = lines > 0 ? lines : Math.Max(1, viewer.ViewportHeight - 1);
        var target = Math.Clamp(viewer.VerticalOffset - e.Delta / 120.0 * step, 0, viewer.ScrollableHeight);
        viewer.ScrollToVerticalOffset(target);
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer viewer)
            {
                return viewer;
            }

            var nested = FindScrollViewer(child);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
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
