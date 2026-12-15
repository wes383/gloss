using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using SelectTranslate.Services;
using SelectTranslate.UI.ViewModels;

namespace SelectTranslate.UI.Views;

public partial class InputWindow : Window
{
    private readonly InputViewModel _viewModel;
    private bool _wasActive;
    private bool _allowClose;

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
                Hide();
            }
        };
        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
            }
        };
    }

    public void ShowInput(string defaultLanguage)
    {
        _viewModel.Reset(defaultLanguage);
        _wasActive = false;

        // Pre-position with an estimated height, then refine once layout has real dimensions.
        ForegroundHelper.CenterOnCursorScreen(this, Width, 196);
        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();
        ForegroundHelper.CenterOnCursorScreen(this, ActualWidth, ActualHeight);
        ForegroundHelper.ForceForeground(this);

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
        Close();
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
        Hide();
        Submit();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Hide();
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
            Hide();
            return;
        }

        if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
        {
            e.Handled = true;
            Hide();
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
