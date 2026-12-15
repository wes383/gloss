using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Gloss.Translation;

namespace Gloss.UI.ViewModels;

public sealed class OptionItem
{
    public string Value { get; init; } = "";
    public string Label { get; init; } = "";

    // Used by the ComboBox selection box when no SelectionBoxItemTemplate is available.
    public override string ToString() => Label;
}

public partial class InputViewModel : ObservableObject
{
    private string _targetLanguage = "zh-CN";

    [ObservableProperty]
    private string _text = "";

    [ObservableProperty]
    private string _languageLabel = "简体中文";

    public bool CanTranslate => !string.IsNullOrWhiteSpace(Text);

    public event Action<string, string>? Submitted;

    partial void OnTextChanged(string value)
    {
        OnPropertyChanged(nameof(CanTranslate));
    }

    public void Reset(string defaultLanguage, bool bilingual, string languageA, string languageB)
    {
        Text = "";
        if (bilingual)
        {
            var a = PromptBuilder.GetLanguageName(languageA);
            var b = PromptBuilder.GetLanguageName(languageB);
            _targetLanguage = PromptBuilder.AutoBilingual;
            LanguageLabel = $"{a} ⇄ {b}";
            return;
        }

        _targetLanguage = string.IsNullOrWhiteSpace(defaultLanguage) ? "zh-CN" : defaultLanguage;
        LanguageLabel = PromptBuilder.GetLanguageName(_targetLanguage);
    }

    public void Submit()
    {
        if (!CanTranslate)
        {
            return;
        }

        var text = Text.Trim();
        if (text.Length == 0)
        {
            return;
        }

        Submitted?.Invoke(text, _targetLanguage);
    }
}
