using System;
using System.Windows;
using System.Windows.Input;
using SelectTranslate.Config;
using SelectTranslate.Interop;
using SelectTranslate.Localization;
using SelectTranslate.Services;
using SelectTranslate.UI.ViewModels;

namespace SelectTranslate.UI.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;
    private bool _allowClose;

    /// <summary>Returns true when the configuration was applied (including hotkey registration).</summary>
    public Func<AppConfig, bool>? SaveHandler { get; set; }

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        SourceInitialized += (_, _) => ThemeManager.ApplyWindowChrome(this);
        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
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
        ForegroundHelper.CenterOnCursorScreen(this, Width, Height);
        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();
        ForegroundHelper.CenterOnCursorScreen(this, ActualWidth, ActualHeight);
        ForegroundHelper.ForceForeground(this);
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void ShowPanel(string tag)
    {
        if (PanelGeneral == null)
        {
            return;
        }

        PanelGeneral.Visibility = tag == "general" ? Visibility.Visible : Visibility.Collapsed;
        PanelModel.Visibility = tag == "model" ? Visibility.Visible : Visibility.Collapsed;
        PanelTranslate.Visibility = tag == "translate" ? Visibility.Visible : Visibility.Collapsed;
        PanelAbout.Visibility = tag == "about" ? Visibility.Visible : Visibility.Collapsed;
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
        Hide();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ApiKey = ApiKeyBox.Password;
        await _viewModel.TestConnectionAsync();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ApiKey = ApiKeyBox.Password;
        if (!_viewModel.TryBuildConfig(out var config, out var error))
        {
            _viewModel.SetValidationError(error);
            return;
        }

        var handler = SaveHandler;
        if (handler != null && !handler(config))
        {
            _viewModel.SetValidationError(Loc.Get("Validation_HotkeyFailed"));
            return;
        }

        _viewModel.ClearValidationError();
        Hide();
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
