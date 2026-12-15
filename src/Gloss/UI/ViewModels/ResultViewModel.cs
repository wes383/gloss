using System;
using System.Text;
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

public partial class ResultViewModel : ObservableObject
{
    private readonly DispatcherTimer _flushTimer;
    private readonly StringBuilder _buffer = new();
    private int _lastFlushedLength;
    private CancellationTokenSource? _cts;
    private int _runVersion;

    private string? _lastText;
    private string? _lastLanguage;
    private ITranslationProvider? _lastProvider;
    private AppConfig? _lastConfig;
    private TranslationCache? _lastCache;

    private string _routeLanguageCode = "zh-CN";
    private string _statusKey = "";
    private string? _statusArg;

    public ResultViewModel()
    {
        _flushTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(40),
        };
        _flushTimer.Tick += (_, _) => Flush();
        Loc.LanguageChanged += OnLanguageChanged;
    }

    [ObservableProperty]
    private string _sourceText = "";

    [ObservableProperty]
    private string _translatedText = "";

    [ObservableProperty]
    private string _routeText = "";

    [ObservableProperty]
    private string _modelLabel = "";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _errorMessage = "";

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isStreaming;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private bool _isTruncated;

    [ObservableProperty]
    private bool _isOriginalExpanded;

    public bool ShowLoading => IsLoading && TranslatedText.Length == 0;

    public bool ShowContent => TranslatedText.Length > 0;

    public bool ShowError => HasError;

    public bool ShowStop => IsLoading || IsStreaming;

    public bool ShowRegenerate => !IsLoading && !IsStreaming && _lastConfig != null && (HasError || TranslatedText.Length > 0);

    public string OriginalToggleLabel => Loc.Get(IsOriginalExpanded ? "Result_ToggleOriginal_Hide" : "Result_ToggleOriginal_Show");

    partial void OnTranslatedTextChanged(string value)
    {
        OnPropertyChanged(nameof(ShowLoading));
        OnPropertyChanged(nameof(ShowContent));
        OnPropertyChanged(nameof(ShowRegenerate));
    }

    partial void OnIsLoadingChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowLoading));
        OnPropertyChanged(nameof(ShowStop));
        OnPropertyChanged(nameof(ShowRegenerate));
    }

    partial void OnIsStreamingChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowStop));
        OnPropertyChanged(nameof(ShowRegenerate));
    }

    partial void OnHasErrorChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowError));
        OnPropertyChanged(nameof(ShowRegenerate));
    }

    partial void OnIsOriginalExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(OriginalToggleLabel));
    }

    private void OnLanguageChanged()
    {
        UpdateRouteText();
        ApplyStatus();
        OnPropertyChanged(nameof(OriginalToggleLabel));
    }

    private void UpdateRouteText()
    {
        RouteText = Loc.Format("Result_Route", PromptBuilder.GetLanguageName(_routeLanguageCode));
    }

    private void SetStatus(string key, string? arg = null)
    {
        _statusKey = key;
        _statusArg = arg;
        ApplyStatus();
    }

    private void ApplyStatus()
    {
        StatusText = _statusKey switch
        {
            "" => "",
            "model" => _statusArg ?? ModelLabel,
            _ => Loc.Format(_statusKey, _statusArg ?? ""),
        };
    }

    public void Setup(string text, string targetLanguage, ITranslationProvider provider, bool truncated)
    {
        Cancel();
        _lastText = text;
        _lastProvider = provider;
        _lastLanguage = targetLanguage;
        _lastConfig = null;
        _lastCache = null;

        SourceText = text;
        _routeLanguageCode = targetLanguage;
        UpdateRouteText();
        ModelLabel = provider.DisplayName;
        IsTruncated = truncated;

        _buffer.Clear();
        _lastFlushedLength = 0;
        TranslatedText = "";
        ErrorMessage = "";
        HasError = false;
        IsLoading = false;
        IsStreaming = false;
        IsOriginalExpanded = false;
        SetStatus("");
        OnPropertyChanged(nameof(ShowRegenerate));
    }

    public async Task RunAsync(string targetLanguage, ITranslationProvider provider, AppConfig config, TranslationCache cache)
    {
        if (string.IsNullOrEmpty(_lastText))
        {
            return;
        }

        Cancel();
        var version = ++_runVersion;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        _lastLanguage = targetLanguage;
        _lastProvider = provider;
        _lastConfig = config;
        _lastCache = cache;

        ErrorMessage = "";
        HasError = false;
        _buffer.Clear();
        _lastFlushedLength = 0;
        TranslatedText = "";
        IsLoading = true;
        IsStreaming = false;
        IsOriginalExpanded = false;
        SetStatus("Status_Translating");
        OnPropertyChanged(nameof(ShowRegenerate));

        var systemPrompt = BuildSystemPrompt(config, targetLanguage);
        var key = TranslationCache.BuildKey(config.Model, targetLanguage, systemPrompt, _lastText);
        if (config.CacheEnabled && cache.TryGet(key, out var cached) && !string.IsNullOrEmpty(cached))
        {
            TranslatedText = cached;
            IsLoading = false;
            SetStatus("Status_Cache");
            return;
        }

        _flushTimer.Start();
        try
        {
            await foreach (var chunk in provider.StreamAsync(_lastText, targetLanguage, systemPrompt, ct))
            {
                if (ct.IsCancellationRequested)
                {
                    break;
                }

                if (IsLoading)
                {
                    IsLoading = false;
                    IsStreaming = true;
                }

                _buffer.Append(chunk);
            }

            Flush();
            if (version != _runVersion || ct.IsCancellationRequested)
            {
                return;
            }

            var result = _buffer.ToString();
            if (string.IsNullOrEmpty(result))
            {
                HasError = true;
                ErrorMessage = Loc.Get("Error_NoContent");
                SetStatus("");
            }
            else
            {
                if (config.CacheEnabled)
                {
                    cache.Put(key, result);
                }

                SetStatus("model", provider.DisplayName);
            }
        }
        catch (OperationCanceledException)
        {
            if (version == _runVersion)
            {
                Flush();
                SetStatus("Status_Stopped");
            }
        }
        catch (TranslationException ex)
        {
            if (version == _runVersion)
            {
                Flush();
                HasError = true;
                ErrorMessage = ex.Message;
                SetStatus("");
            }

            LogService.Warn("Translation failed: " + ex.Message);
        }
        catch (Exception ex)
        {
            if (version == _runVersion)
            {
                Flush();
                HasError = true;
                ErrorMessage = Loc.Format("Error_TranslationFailed", ex.Message);
                SetStatus("");
            }

            LogService.Error("Unexpected translation error", ex);
        }
        finally
        {
            // A newer run (or Cancel) superseded this one; leave UI state to the newer owner.
            if (version == _runVersion)
            {
                IsLoading = false;
                IsStreaming = false;
                _flushTimer.Stop();
                Flush();
            }
        }
    }

    public void Cancel()
    {
        _runVersion++;
        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // Ignore.
        }

        _flushTimer.Stop();
        if (IsLoading || IsStreaming)
        {
            IsLoading = false;
            IsStreaming = false;
            SetStatus("Status_Stopped");
        }
    }

    [RelayCommand]
    private async Task CopyAsync()
    {
        if (string.IsNullOrEmpty(TranslatedText))
        {
            return;
        }

        if (ClipboardHelper.SetTextWithRetry(TranslatedText))
        {
            SetStatus("Status_Copied");
            await Task.Delay(1500);
            if (_statusKey == "Status_Copied")
            {
                SetStatus("model", ModelLabel);
            }
        }
        else
        {
            SetStatus("Status_CopyFailed");
        }
    }

    [RelayCommand]
    private void Stop()
    {
        Cancel();
    }

    [RelayCommand]
    private async Task RegenerateAsync()
    {
        if (_lastText == null || _lastLanguage == null || _lastProvider == null || _lastConfig == null || _lastCache == null)
        {
            return;
        }

        await RunAsync(_lastLanguage, _lastProvider, _lastConfig, _lastCache);
    }

    [RelayCommand]
    private void ToggleOriginal()
    {
        IsOriginalExpanded = !IsOriginalExpanded;
    }

    private static string BuildSystemPrompt(AppConfig config, string targetLanguage)
    {
        if (!config.BilingualEnabled)
        {
            return PromptBuilder.Build(config.PromptTemplate, targetLanguage);
        }

        // The caller already resolved the target to the opposite side of the pair.
        var a = config.BilingualLanguageA;
        var b = config.BilingualLanguageB;
        string? source = null;
        if (string.Equals(targetLanguage, a, StringComparison.OrdinalIgnoreCase))
        {
            source = b;
        }
        else if (string.Equals(targetLanguage, b, StringComparison.OrdinalIgnoreCase))
        {
            source = a;
        }

        var template = string.IsNullOrWhiteSpace(config.BilingualPromptTemplate)
            ? AppConfig.DefaultBilingualPromptTemplate
            : config.BilingualPromptTemplate;
        return PromptBuilder.Build(template, targetLanguage, a, b, source);
    }

    private void Flush()
    {
        if (_buffer.Length == _lastFlushedLength)
        {
            return;
        }

        _lastFlushedLength = _buffer.Length;
        TranslatedText = _buffer.ToString();
    }
}
