using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using Gloss.Capture;
using Gloss.Config;
using Gloss.Interop;
using Gloss.Localization;
using Gloss.Tray;
using Gloss.Translation;
using Gloss.UI.ViewModels;
using Gloss.UI.Views;

namespace Gloss.Services;

public sealed class AppCoordinator : IDisposable
{
    private readonly ConfigService _configService;
    private readonly HttpClient _http;
    private readonly TranslationCache _cache;
    private readonly TextCaptureService _capture;
    private readonly HotkeyManager _hotkey;
    private readonly TrayService _tray;

    private AppConfig _config;
    private HotkeyGesture _gesture = HotkeyGesture.Default;

    private InputWindow? _inputWindow;
    private InputViewModel? _inputViewModel;
    private ResultWindow? _resultWindow;
    private ResultViewModel? _resultViewModel;
    private SettingsWindow? _settingsWindow;
    private SettingsViewModel? _settingsViewModel;
    private bool _handlingHotkey;

    public AppCoordinator(
        ConfigService configService,
        HttpClient http,
        TranslationCache cache,
        TextCaptureService capture,
        HotkeyManager hotkey,
        TrayService tray,
        AppConfig config)
    {
        _configService = configService;
        _http = http;
        _cache = cache;
        _capture = capture;
        _hotkey = hotkey;
        _tray = tray;
        _config = config;
        _hotkey.Pressed += OnHotkeyPressed;
    }

    public AppConfig CurrentConfig => _config;

    public void Initialize()
    {
        if (!HotkeyGesture.TryParse(_config.Hotkey, out var gesture))
        {
            gesture = HotkeyGesture.Default;
        }

        _gesture = gesture;
        if (_hotkey.Register(gesture, out var error))
        {
            LogService.Info($"Registered global hotkey {gesture.DisplayText}.");
        }
        else
        {
            LogService.Warn($"Failed to register hotkey {gesture.DisplayText}, Win32 error {error}.");
            _tray.ShowBalloon(Loc.Get("Balloon_HotkeyTitle"), Loc.Format("Balloon_HotkeyText", gesture.DisplayText), warning: true);
        }

        AutoStartService.Apply(_config.AutoStart);
    }

    public void ShowInput()
    {
        if (!_config.IsConfigured)
        {
            ShowSettings();
            return;
        }

        EnsureInputWindow();
        _inputWindow!.ShowInput(_config);
    }

    public void ShowSettings()
    {
        EnsureSettingsWindow();
        _settingsWindow!.LoadFromConfig(_config.Clone());
        _settingsWindow.ShowSettings();
    }

    /// <summary>Applies settings from the settings window. Returns false if the hotkey could not be registered.</summary>
    public bool ApplyConfig(AppConfig newConfig)
    {
        if (!HotkeyGesture.TryParse(newConfig.Hotkey, out var newGesture))
        {
            LogService.Warn("Invalid hotkey in settings.");
            return false;
        }

        var hotkeyChanged = newGesture.DisplayText != _gesture.DisplayText || newGesture.VirtualKey != _gesture.VirtualKey;
        if (hotkeyChanged)
        {
            if (!_hotkey.Register(newGesture, out var error))
            {
                LogService.Warn($"Failed to register new hotkey {newGesture.DisplayText}, Win32 error {error}. Restoring previous hotkey.");
                _hotkey.Register(_gesture, out _);
                return false;
            }

            _gesture = newGesture;
        }

        try
        {
            _configService.Save(newConfig);
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to save configuration", ex);
        }

        var previous = _config;
        _config = newConfig;
        Loc.SetLanguage(_config.UiLanguage);

        if (!string.Equals(previous.Theme, newConfig.Theme, StringComparison.Ordinal))
        {
            ThemeManager.Apply(_config.Theme);
        }

        if (previous.AutoStart != newConfig.AutoStart)
        {
            AutoStartService.Apply(_config.AutoStart);
        }

        LogService.Info("Configuration applied.");
        return true;
    }

    public void Dispose()
    {
        _hotkey.Pressed -= OnHotkeyPressed;
        CancelActiveTranslation();

        try
        {
            _inputWindow?.ForceClose();
            _resultWindow?.ForceClose();
            _settingsWindow?.ForceClose();
        }
        catch (Exception ex)
        {
            LogService.Warn("Failed to close windows on exit: " + ex.Message);
        }
    }

    private void OnHotkeyPressed()
    {
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => _ = HandleHotkeyAsync()));
    }

    private async Task HandleHotkeyAsync()
    {
        if (_handlingHotkey)
        {
            LogService.Info("Hotkey ignored: previous capture is still running.");
            return;
        }

        _handlingHotkey = true;
        try
        {
            CancelActiveTranslation();

            if (!_config.IsConfigured)
            {
                LogService.Info("Hotkey pressed but model provider is not configured; opening settings.");
                ShowSettings();
                return;
            }

            LogService.Info($"Hotkey pressed in {DescribeForegroundProcess()}; capturing selection.");
            var result = await _capture.CaptureAsync();
            if (result != null && !string.IsNullOrWhiteSpace(result.Text))
            {
                var target = _config.BilingualEnabled ? PromptBuilder.AutoBilingual : _config.TargetLanguage;
                await TranslateAndShowAsync(result.Text, target);
            }
            else
            {
                ShowInput();
            }
        }
        catch (Exception ex)
        {
            LogService.Error("Hotkey handling failed", ex);
        }
        finally
        {
            _handlingHotkey = false;
        }
    }

    private void CancelActiveTranslation()
    {
        _resultViewModel?.Cancel();
    }

    private static string DescribeForegroundProcess()
    {
        try
        {
            var hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
            {
                return "unknown";
            }

            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0)
            {
                return "unknown";
            }

            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        catch
        {
            return "unknown";
        }
    }

    private void EnsureInputWindow()
    {
        if (_inputWindow != null)
        {
            return;
        }

        _inputViewModel = new InputViewModel();
        _inputViewModel.Submitted += OnInputSubmitted;
        _inputWindow = new InputWindow(_inputViewModel);
    }

    private void OnInputSubmitted(string text, string targetLanguage, string? languageA, string? languageB)
    {
        // The result window replaces the input window at the same spot instead of following the cursor.
        double? anchorLeft = _inputWindow?.Left;
        double? anchorTop = _inputWindow?.Top;
        _ = TranslateAndShowAsync(text, targetLanguage, languageA, languageB, anchorLeft, anchorTop);
    }

    private void EnsureResultWindow()
    {
        if (_resultWindow != null)
        {
            return;
        }

        _resultViewModel = new ResultViewModel();
        _resultWindow = new ResultWindow(_resultViewModel)
        {
            CloseOnDeactivateProvider = () => _config.CloseOnDeactivate,
        };
    }

    private void EnsureSettingsWindow()
    {
        if (_settingsWindow != null)
        {
            return;
        }

        _settingsViewModel = new SettingsViewModel(_http, _cache);
        _settingsWindow = new SettingsWindow(_settingsViewModel)
        {
            SaveHandler = ApplyConfig,
        };
    }

    private Task TranslateAndShowAsync(string rawText, string targetLanguage, string? languageA = null, string? languageB = null, double? anchorLeft = null, double? anchorTop = null)
    {
        if (!_config.IsConfigured)
        {
            ShowSettings();
            return Task.CompletedTask;
        }

        var text = rawText.Trim();
        if (text.Length == 0)
        {
            return Task.CompletedTask;
        }

        var config = _config;
        if (_config.BilingualEnabled && !string.IsNullOrWhiteSpace(languageA) && !string.IsNullOrWhiteSpace(languageB))
        {
            config = _config.Clone();
            config.BilingualLanguageA = languageA;
            config.BilingualLanguageB = languageB;
        }

        targetLanguage = PromptBuilder.ResolveTargetLanguage(text, targetLanguage, config.BilingualLanguageA, config.BilingualLanguageB);

        var maxLength = Math.Max(100, config.MaxTextLength);
        var truncated = false;
        if (text.Length > maxLength)
        {
            text = text[..maxLength];
            truncated = true;
        }

        EnsureResultWindow();
        LogService.Info($"Showing result window for {text.Length} chars (target {targetLanguage}, bilingual {config.BilingualEnabled}).");
        var provider = new OpenAiCompatibleProvider(_http, config);
        _resultViewModel!.Setup(text, targetLanguage, provider, truncated);
        // Start the run first so the loading row is part of the initial layout pass that sizes the window.
        var run = _resultViewModel.RunAsync(targetLanguage, provider, config, _cache);
        _resultWindow!.ShowResult(anchorLeft, anchorTop);
        _ = run;
        return Task.CompletedTask;
    }
}
