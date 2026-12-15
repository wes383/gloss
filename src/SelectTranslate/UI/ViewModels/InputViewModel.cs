using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using SelectTranslate.Translation;

namespace SelectTranslate.UI.ViewModels;

public sealed class OptionItem
{
    public string Value { get; init; } = "";
    public string Label { get; init; } = "";
}

public partial class InputViewModel : ObservableObject
{
    public IReadOnlyList<OptionItem> Languages { get; } = PromptBuilder.Languages
        .Select(l => new OptionItem { Value = l.Value, Label = l.Label })
        .ToList();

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

    public void Reset(string defaultLanguage)
    {
        Text = "";
        SelectedLanguage = string.IsNullOrWhiteSpace(defaultLanguage) ? "zh-CN" : defaultLanguage;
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
