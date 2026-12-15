using System;
using System.Collections.ObjectModel;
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
    public ObservableCollection<OptionItem> Languages { get; } = new();

    [ObservableProperty]
    private string _text = "";

    [ObservableProperty]
    private bool _bilingual;

    [ObservableProperty]
    private string _selectedLanguage = "zh-CN";

    [ObservableProperty]
    private string _languageA = "zh-CN";

    [ObservableProperty]
    private string _languageB = "en";

    public bool CanTranslate => !string.IsNullOrWhiteSpace(Text);

    public event Action<string, string, string?, string?>? Submitted;

    partial void OnTextChanged(string value)
    {
        OnPropertyChanged(nameof(CanTranslate));
    }

    public void Reset(string defaultLanguage, bool bilingual, string languageA, string languageB)
    {
        Text = "";
        Languages.Clear();
        foreach (var language in PromptBuilder.Languages)
        {
            Languages.Add(new OptionItem { Value = language.Value, Label = language.Label });
        }

        Bilingual = bilingual;
        SelectedLanguage = string.IsNullOrWhiteSpace(defaultLanguage) ? "zh-CN" : defaultLanguage;
        LanguageA = string.IsNullOrWhiteSpace(languageA) ? "zh-CN" : languageA;
        LanguageB = string.IsNullOrWhiteSpace(languageB) ? "en" : languageB;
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

        if (Bilingual)
        {
            Submitted?.Invoke(text, PromptBuilder.AutoBilingual, LanguageA, LanguageB);
            return;
        }

        Submitted?.Invoke(text, SelectedLanguage, null, null);
    }
}
