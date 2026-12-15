using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gloss.Config;
using Gloss.Interop;
using Gloss.Localization;
using Gloss.Translation;

namespace Gloss.UI.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly HttpClient _http;
    private readonly TranslationCache _cache;
    private readonly DispatcherTimer _modelSaveTimer;
    private HotkeyGesture _gesture = HotkeyGesture.Default;
    private bool _hotkeyPromptActive;
    private bool _loading;
    private AppConfig? _current;

    /// <summary>Applies and persists a configuration; returns false when the hotkey cannot be registered.</summary>
    public Func<AppConfig, bool>? ApplyHandler { get; set; }

    public IReadOnlyList<OptionItem> ProviderOptions { get; private set; } = Array.Empty<OptionItem>();

    public IReadOnlyList<OptionItem> ThemeOptions { get; private set; } = Array.Empty<OptionItem>();

    /// <summary>Target languages keep their native names regardless of UI language.</summary>
    public IReadOnlyList<OptionItem> TargetLanguageOptions { get; } = PromptBuilder.Languages
        .Select(l => new OptionItem { Value = l.Value, Label = l.Label })
        .ToList();

    public IReadOnlyList<OptionItem> UiLanguageOptions { get; } = new List<OptionItem>
    {
        new() { Value = Loc.Chinese, Label = "简体中文" },
        new() { Value = Loc.English, Label = "English" },
    };

    public string AppVersion
    {
        get
        {
            var version = typeof(SettingsViewModel).Assembly.GetName().Version;
            return version == null ? "0.0.0" : $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    public SettingsViewModel(HttpClient http, TranslationCache cache)
    {
        _http = http;
        _cache = cache;
        _modelSaveTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(450),
        };
        _modelSaveTimer.Tick += (_, _) =>
        {
            _modelSaveTimer.Stop();
            ApplyModelIfValid();
        };
        RefreshLocalizedOptions();
        Loc.LanguageChanged += OnLanguageChanged;
    }

    [ObservableProperty]
    private string _selectedProvider = "";

    [ObservableProperty]
    private string _baseUrl = "";

    [ObservableProperty]
    private string _model = "";

    [ObservableProperty]
    private string _apiKey = "";

    [ObservableProperty]
    private string _targetLanguage = "zh-CN";

    [ObservableProperty]
    private bool _bilingualEnabled;

    [ObservableProperty]
    private string _bilingualLanguageA = "zh-CN";

    [ObservableProperty]
    private string _bilingualLanguageB = "en";

    [ObservableProperty]
    private string _promptTemplate = AppConfig.DefaultPromptTemplate;

    [ObservableProperty]
    private string _bilingualPromptTemplate = AppConfig.DefaultBilingualPromptTemplate;

    [ObservableProperty]
    private string _maxTextLengthText = "4000";

    [ObservableProperty]
    private bool _closeOnDeactivate = true;

    [ObservableProperty]
    private bool _cacheEnabled = true;

    [ObservableProperty]
    private bool _autoStart;

    [ObservableProperty]
    private string _theme = "system";

    [ObservableProperty]
    private string _uiLanguage = Loc.Chinese;

    [ObservableProperty]
    private string _hotkeyDisplay = "Ctrl+Alt+T";

    [ObservableProperty]
    private string _validationMessage = "";

    [ObservableProperty]
    private bool _hasValidationError;

    [ObservableProperty]
    private string _testStatus = "";

    [ObservableProperty]
    private bool _testOk;

    [ObservableProperty]
    private bool _testFailed;

    [ObservableProperty]
    private bool _isTesting;

    [ObservableProperty]
    private string _cacheInfo = "";

    public bool IsOpenAi => SelectedProvider == "openai";

    public bool CanTest => !IsTesting;

    partial void OnSelectedProviderChanged(string value)
    {
        OnPropertyChanged(nameof(IsOpenAi));
        if (value == "ollama" && string.IsNullOrWhiteSpace(BaseUrl))
        {
            BaseUrl = "http://localhost:11434/v1";
        }

        ClearTestStatus();
        ScheduleModelSave();
    }

    partial void OnBaseUrlChanged(string value)
    {
        ClearTestStatus();
        ScheduleModelSave();
    }

    partial void OnModelChanged(string value)
    {
        ClearTestStatus();
        ScheduleModelSave();
    }

    partial void OnApiKeyChanged(string value)
    {
        ClearTestStatus();
        ScheduleModelSave();
    }

    partial void OnIsTestingChanged(bool value) => OnPropertyChanged(nameof(CanTest));

    partial void OnAutoStartChanged(bool value) => ApplySetting(c => c.AutoStart = value);

    partial void OnCloseOnDeactivateChanged(bool value) => ApplySetting(c => c.CloseOnDeactivate = value);

    partial void OnThemeChanged(string value) => ApplySetting(c => c.Theme = value);

    partial void OnUiLanguageChanged(string value) => ApplySetting(c => c.UiLanguage = Loc.Normalize(value));

    partial void OnTargetLanguageChanged(string value) => ApplySetting(c => c.TargetLanguage = value);

    partial void OnBilingualEnabledChanged(bool value)
    {
        ApplySetting(c => c.BilingualEnabled = value);
        OnPropertyChanged(nameof(ActivePromptTemplate));
        if (!_loading && PromptBuilder.IsTemplateValid(value ? BilingualPromptTemplate : PromptTemplate, value, out _))
        {
            ClearValidationError();
        }
    }

    partial void OnBilingualLanguageAChanged(string value) => ApplySetting(c => c.BilingualLanguageA = value);

    partial void OnBilingualLanguageBChanged(string value) => ApplySetting(c => c.BilingualLanguageB = value);

    partial void OnCacheEnabledChanged(bool value) => ApplySetting(c => c.CacheEnabled = value);

    partial void OnPromptTemplateChanged(string value)
    {
        if (!_loading && !PromptBuilder.IsTemplateValid(value, false, out _))
        {
            SetValidationError(Loc.Get("Validation_PromptPlaceholderSingle"));
            OnPropertyChanged(nameof(ActivePromptTemplate));
            return;
        }

        ApplySetting(c => c.PromptTemplate = string.IsNullOrWhiteSpace(value) ? AppConfig.DefaultPromptTemplate : value);
        OnPropertyChanged(nameof(ActivePromptTemplate));
    }

    partial void OnBilingualPromptTemplateChanged(string value)
    {
        if (!_loading && !PromptBuilder.IsTemplateValid(value, true, out _))
        {
            SetValidationError(Loc.Get("Validation_PromptPlaceholderBilingual"));
            OnPropertyChanged(nameof(ActivePromptTemplate));
            return;
        }

        ApplySetting(c => c.BilingualPromptTemplate = string.IsNullOrWhiteSpace(value) ? AppConfig.DefaultBilingualPromptTemplate : value);
        OnPropertyChanged(nameof(ActivePromptTemplate));
    }

    /// <summary>The prompt template edited on the translate page, switched by bilingual mode.</summary>
    public string ActivePromptTemplate
    {
        get => BilingualEnabled ? BilingualPromptTemplate : PromptTemplate;
        set
        {
            if (BilingualEnabled)
            {
                if (BilingualPromptTemplate != value)
                {
                    BilingualPromptTemplate = value;
                }
            }
            else if (PromptTemplate != value)
            {
                PromptTemplate = value;
            }
        }
    }

    partial void OnMaxTextLengthTextChanged(string value)
    {
        if (_loading || _current == null)
        {
            return;
        }

        if (!int.TryParse(value.Trim(), out var maxLength) || maxLength < 100 || maxLength > 50000)
        {
            SetValidationError(Loc.Get("Validation_MaxLengthInvalid"));
            return;
        }

        ApplySetting(c => c.MaxTextLength = maxLength);
    }

    public void Load(AppConfig config)
    {
        _loading = true;
        try
        {
            _current = config.Clone();
            SelectedProvider = config.Provider ?? "";
            BaseUrl = config.BaseUrl ?? "";
            Model = config.Model ?? "";
            ApiKey = config.ApiKey ?? "";
            TargetLanguage = string.IsNullOrWhiteSpace(config.TargetLanguage) ? "zh-CN" : config.TargetLanguage;
            BilingualEnabled = config.BilingualEnabled;
            BilingualLanguageA = string.IsNullOrWhiteSpace(config.BilingualLanguageA) ? "zh-CN" : config.BilingualLanguageA;
            BilingualLanguageB = string.IsNullOrWhiteSpace(config.BilingualLanguageB) ? "en" : config.BilingualLanguageB;
            PromptTemplate = string.IsNullOrWhiteSpace(config.PromptTemplate) ? AppConfig.DefaultPromptTemplate : config.PromptTemplate;
            BilingualPromptTemplate = string.IsNullOrWhiteSpace(config.BilingualPromptTemplate) ? AppConfig.DefaultBilingualPromptTemplate : config.BilingualPromptTemplate;
            MaxTextLengthText = config.MaxTextLength.ToString();
            CloseOnDeactivate = config.CloseOnDeactivate;
            CacheEnabled = config.CacheEnabled;
            AutoStart = config.AutoStart;
            Theme = config.Theme;
            UiLanguage = Loc.Normalize(config.UiLanguage);

            _gesture = HotkeyGesture.TryParse(config.Hotkey, out var gesture) ? gesture : HotkeyGesture.Default;
            _hotkeyPromptActive = false;
            HotkeyDisplay = _gesture.DisplayText;

            ValidationMessage = "";
            HasValidationError = false;
            ClearTestStatus();
            RefreshLocalizedOptions();
        }
        finally
        {
            _loading = false;
        }
    }

    public void BeginHotkeyRecording()
    {
        _hotkeyPromptActive = true;
        HotkeyDisplay = Loc.Get("General_HotkeyPrompt");
    }

    public void EndHotkeyRecording()
    {
        if (_hotkeyPromptActive)
        {
            _hotkeyPromptActive = false;
            HotkeyDisplay = _gesture.DisplayText;
        }
    }

    public void RestoreHotkeyDisplay()
    {
        _hotkeyPromptActive = false;
        HotkeyDisplay = _gesture.DisplayText;
    }

    public void SetHotkey(HotkeyGesture gesture)
    {
        _hotkeyPromptActive = false;
        var handler = ApplyHandler;
        if (_current == null || handler == null)
        {
            _gesture = gesture;
            HotkeyDisplay = gesture.DisplayText;
            ClearValidationError();
            return;
        }

        var config = _current.Clone();
        config.Hotkey = gesture.ToConfig();
        if (!handler(config))
        {
            HotkeyDisplay = _gesture.DisplayText;
            SetValidationError(Loc.Get("Validation_HotkeyFailed"));
            return;
        }

        _current = config;
        _gesture = gesture;
        HotkeyDisplay = gesture.DisplayText;
        ClearValidationError();
    }

    public bool TryBuildConfig(out AppConfig config, out string error)
    {
        config = (_current ?? new AppConfig()).Clone();
        error = "";

        if (!PromptBuilder.IsTemplateValid(PromptTemplate, false, out _))
        {
            error = Loc.Get("Validation_PromptPlaceholderSingle");
            return false;
        }

        if (!PromptBuilder.IsTemplateValid(BilingualPromptTemplate, true, out _))
        {
            error = Loc.Get("Validation_PromptPlaceholderBilingual");
            return false;
        }

        if (string.IsNullOrWhiteSpace(SelectedProvider))
        {
            error = Loc.Get("Validation_ProviderRequired");
            return false;
        }

        if (SelectedProvider != "openai" && SelectedProvider != "ollama")
        {
            error = Loc.Get("Validation_ProviderUnknown");
            return false;
        }

        if (string.IsNullOrWhiteSpace(BaseUrl))
        {
            error = Loc.Get("Validation_BaseUrlRequired");
            return false;
        }

        var normalized = OpenAiCompatibleProvider.NormalizeBaseUrl(SelectedProvider, BaseUrl);
        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
        {
            error = Loc.Get("Validation_BaseUrlInvalid");
            return false;
        }

        if (string.IsNullOrWhiteSpace(Model))
        {
            error = Loc.Get("Validation_ModelRequired");
            return false;
        }

        if (SelectedProvider == "openai" && string.IsNullOrWhiteSpace(ApiKey))
        {
            error = Loc.Get("Validation_ApiKeyRequired");
            return false;
        }

        if (!int.TryParse(MaxTextLengthText.Trim(), out var maxLength) || maxLength < 100 || maxLength > 50000)
        {
            error = Loc.Get("Validation_MaxLengthInvalid");
            return false;
        }

        config.Provider = SelectedProvider;
        config.BaseUrl = normalized;
        config.Model = Model.Trim();
        config.ApiKey = ApiKey.Trim();
        config.TargetLanguage = TargetLanguage;
        config.BilingualEnabled = BilingualEnabled;
        config.BilingualLanguageA = BilingualLanguageA;
        config.BilingualLanguageB = BilingualLanguageB;
        config.PromptTemplate = string.IsNullOrWhiteSpace(PromptTemplate) ? AppConfig.DefaultPromptTemplate : PromptTemplate;
        config.BilingualPromptTemplate = string.IsNullOrWhiteSpace(BilingualPromptTemplate) ? AppConfig.DefaultBilingualPromptTemplate : BilingualPromptTemplate;
        config.MaxTextLength = maxLength;
        config.CloseOnDeactivate = CloseOnDeactivate;
        config.CacheEnabled = CacheEnabled;
        config.AutoStart = AutoStart;
        config.Theme = Theme;
        config.UiLanguage = Loc.Normalize(UiLanguage);
        config.Hotkey = _gesture.ToConfig();
        return true;
    }

    public async Task TestConnectionAsync()
    {
        if (IsTesting)
        {
            return;
        }

        if (!TryBuildConfig(out var config, out var error))
        {
            TestOk = false;
            TestFailed = true;
            TestStatus = error;
            return;
        }

        IsTesting = true;
        TestOk = false;
        TestFailed = false;
        TestStatus = Loc.Get("Model_Testing");

        try
        {
            var provider = new OpenAiCompatibleProvider(_http, config);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await provider.TestConnectionAsync(cts.Token);
            TestOk = true;
            TestFailed = false;
            TestStatus = Loc.Get("Model_TestOk");
        }
        catch (TranslationException ex)
        {
            TestOk = false;
            TestFailed = true;
            TestStatus = ex.Message;
        }
        catch (OperationCanceledException)
        {
            TestOk = false;
            TestFailed = true;
            TestStatus = Loc.Get("Model_TestTimeout");
        }
        catch (Exception ex)
        {
            TestOk = false;
            TestFailed = true;
            TestStatus = Loc.Format("Model_TestFailed", ex.Message);
            LogService.Warn("Test connection failed: " + ex.Message);
        }
        finally
        {
            IsTesting = false;
        }
    }

    public void SetValidationError(string message)
    {
        ValidationMessage = message;
        HasValidationError = true;
    }

    public void ClearValidationError()
    {
        ValidationMessage = "";
        HasValidationError = false;
    }

    [RelayCommand]
    private void ResetPrompt()
    {
        ActivePromptTemplate = BilingualEnabled
            ? AppConfig.DefaultBilingualPromptTemplate
            : AppConfig.DefaultPromptTemplate;
    }

    [RelayCommand]
    private void ClearCache()
    {
        _cache.Clear();
        CacheInfo = Loc.Get("Translate_CacheCleared");
    }

    private void ScheduleModelSave()
    {
        if (_loading || _current == null)
        {
            return;
        }

        _modelSaveTimer.Stop();
        _modelSaveTimer.Start();
    }

    /// <summary>Applies model fields as soon as the connection settings become valid; partial edits are ignored.</summary>
    private void ApplyModelIfValid()
    {
        if (_loading || _current == null || !TryBuildConfig(out var config, out _))
        {
            return;
        }

        var handler = ApplyHandler;
        if (handler == null || handler(config))
        {
            _current = config;
        }
    }

    private void ApplySetting(Action<AppConfig> mutate)
    {
        if (_loading || _current == null)
        {
            return;
        }

        var handler = ApplyHandler;
        var config = _current.Clone();
        mutate(config);
        if (handler == null || handler(config))
        {
            _current = config;
            ClearValidationError();
        }
    }

    private void OnLanguageChanged()
    {
        RefreshLocalizedOptions();
        if (_hotkeyPromptActive)
        {
            HotkeyDisplay = Loc.Get("General_HotkeyPrompt");
        }
    }

    private void RefreshLocalizedOptions()
    {
        // Replacing ItemsSource clears ComboBox selection; keep the current values and re-sync them.
        var provider = SelectedProvider;
        var theme = Theme;

        ProviderOptions = new List<OptionItem>
        {
            new() { Value = "openai", Label = Loc.Get("Model_Provider_OpenAI") },
            new() { Value = "ollama", Label = Loc.Get("Model_Provider_Ollama") },
        };
        ThemeOptions = new List<OptionItem>
        {
            new() { Value = "system", Label = Loc.Get("Theme_System") },
            new() { Value = "dark", Label = Loc.Get("Theme_Dark") },
            new() { Value = "light", Label = Loc.Get("Theme_Light") },
        };
        OnPropertyChanged(nameof(ProviderOptions));
        OnPropertyChanged(nameof(ThemeOptions));

        if (SelectedProvider != provider)
        {
            SelectedProvider = provider;
        }
        else
        {
            OnPropertyChanged(nameof(SelectedProvider));
        }

        if (Theme != theme)
        {
            Theme = theme;
        }
        else
        {
            OnPropertyChanged(nameof(Theme));
        }

        UpdateCacheInfo();
    }

    private void ClearTestStatus()
    {
        if (TestStatus.Length > 0)
        {
            TestStatus = "";
        }

        TestOk = false;
        TestFailed = false;
    }

    private void UpdateCacheInfo()
    {
        CacheInfo = Loc.Format("Translate_CacheInfo", _cache.Count);
    }
}
