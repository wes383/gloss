using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Gloss.Config;
using Gloss.Services;
using Gloss.UI.ViewModels;

namespace Gloss.UI.Views;

public partial class InputWindow : Window
{
    private readonly InputViewModel _viewModel;
    private bool _wasActive;
    private bool _allowClose;
    private int _motionVersion;

    public InputWindow(InputViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        SourceInitialized += (_, _) => ThemeManager.ApplyWindowChrome(this);
        Activated += (_, _) => _wasActive = true;
        Deactivated += (_, _) =>
        {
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
        _viewModel.Reset(config.TargetLanguage, config.BilingualEnabled, config.BilingualLanguageA, config.BilingualLanguageB);
        _wasActive = false;
        _motionVersion++;

        // Pre-position with an estimated height, then refine once layout has real dimensions.
        ForegroundHelper.CenterOnCursorScreen(this, Width, 196);
        Motion.PrepareEnter(RootGrid);
        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();
        ForegroundHelper.CenterOnCursorScreen(this, ActualWidth, ActualHeight);
        ForegroundHelper.ForceForeground(this);
        Motion.PlayEnter(RootGrid);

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
        _motionVersion++;
        Motion.Reset(RootGrid);
        Hide();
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
