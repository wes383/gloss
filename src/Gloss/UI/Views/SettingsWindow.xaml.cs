using System;
using System.Windows;
using System.Windows.Input;
using Gloss.Config;
using Gloss.Interop;
using Gloss.Services;
using Gloss.UI.ViewModels;

namespace Gloss.UI.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;
    private bool _allowClose;
    private int _motionVersion;
    private FrameworkElement? _activePanel;

    /// <summary>Returns true when the configuration was applied (including hotkey registration).</summary>
    public Func<AppConfig, bool>? SaveHandler { get; set; }

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _viewModel.ApplyHandler = config => SaveHandler?.Invoke(config) ?? true;
        DataContext = viewModel;
        SourceInitialized += (_, _) => ThemeManager.ApplyWindowChrome(this);
        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                HideImmediate();
            }
        };
    }

    public void LoadFromConfig(AppConfig config)
    {
        _viewModel.Load(config);
        ApiKeyBox.Password = _viewModel.ApiKey;
        GeneralNav.IsChecked = true;
        ShowPanel("general");
        _viewModel.ClearValidationError();
    }

    public void ShowSettings()
    {
        var animate = !IsVisible || Opacity < 1;
        var version = ++_motionVersion;
        if (animate)
        {
            Motion.PrepareWindowEnter(this, RootGrid);
        }

        ForegroundHelper.CenterOnCursorScreen(this, Width, Height);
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

    private void ShowPanel(string tag)
    {
        if (PanelGeneral == null)
        {
            return;
        }

        var target = tag switch
        {
            "model" => PanelModel,
            "translate" => PanelTranslate,
            "about" => PanelAbout,
            _ => PanelGeneral,
        };

        if (ReferenceEquals(_activePanel, target))
        {
            if (target.Visibility != Visibility.Visible)
            {
                target.Visibility = Visibility.Visible;
            }

            return;
        }

        if (_activePanel != null)
        {
            _activePanel.Visibility = Visibility.Collapsed;
        }

        _activePanel = target;
        target.Visibility = Visibility.Visible;
        Motion.Reveal(target);
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag })
        {
            ShowPanel(tag);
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

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        HideAnimated();
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ApiKey = ApiKeyBox.Password;
        await _viewModel.TestConnectionAsync();
    }

    private void UiLanguageBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (UiLanguageBox.SelectedItem is OptionItem item && _viewModel.UiLanguage != item.Value)
        {
            _viewModel.UiLanguage = item.Value;
        }
    }

    private void ApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_viewModel.ApiKey != ApiKeyBox.Password)
        {
            _viewModel.ApiKey = ApiKeyBox.Password;
        }
    }

    private void HotkeyBox_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        HotkeyBox.Focus();
        e.Handled = true;
    }

    private void HotkeyBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _viewModel.BeginHotkeyRecording();
    }

    private void HotkeyBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _viewModel.EndHotkeyRecording();
    }

    private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (HotkeyGesture.IsModifierKey(key))
        {
            e.Handled = true;
            return;
        }

        if (key == Key.Escape)
        {
            e.Handled = true;
            _viewModel.RestoreHotkeyDisplay();
            Keyboard.ClearFocus();
            return;
        }

        if (HotkeyGesture.TryFromKey(Keyboard.Modifiers, key, out var gesture))
        {
            _viewModel.SetHotkey(gesture);
            Keyboard.ClearFocus();
        }

        e.Handled = true;
    }
}
