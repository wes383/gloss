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
    private string _selectedLanguage = "zh-CN";

    public bool CanTranslate => !string.IsNullOrWhiteSpace(Text);

    public event Action<string, string>? Submitted;

    partial void OnTextChanged(string value)
    {
        OnPropertyChanged(nameof(CanTranslate));
    }

    public void Reset(string defaultLanguage, bool bilingual, string languageA, string languageB)
    {
        Text = "";
        Languages.Clear();
        if (bilingual)
        {
            var a = PromptBuilder.GetLanguageName(languageA);
            var b = PromptBuilder.GetLanguageName(languageB);
            Languages.Add(new OptionItem { Value = PromptBuilder.AutoBilingual, Label = $"{a} ⇄ {b}" });
        }

        foreach (var language in PromptBuilder.Languages)
        {
            Languages.Add(new OptionItem { Value = language.Value, Label = language.Label });
        }

        SelectedLanguage = bilingual
            ? PromptBuilder.AutoBilingual
            : string.IsNullOrWhiteSpace(defaultLanguage) ? "zh-CN" : defaultLanguage;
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

        Submitted?.Invoke(text, SelectedLanguage);
    }
}
