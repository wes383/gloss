using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using SelectTranslate.Services;
using SelectTranslate.UI.ViewModels;

namespace SelectTranslate.UI.Views;

public partial class ResultWindow : Window
{
    private readonly ResultViewModel _viewModel;
    private bool _wasActive;
    private bool _allowClose;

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

    public void ShowResult()
    {
        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();
        ForegroundHelper.PositionNearCursor(this, ActualWidth, ActualHeight);
        ForegroundHelper.ForceForeground(this);
    }

    public void HideWithCancel()
    {
        _viewModel.Cancel();
        _wasActive = false;
        Hide();
    }

    public void ForceClose()
    {
        _allowClose = true;
        _viewModel.Cancel();
        Close();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideWithCancel();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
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

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        HideWithCancel();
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
