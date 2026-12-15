using System;
using System.Collections.Generic;
using System.Linq;
using SelectTranslate.Config;

namespace SelectTranslate.Translation;

public sealed record LanguageOption(string Value, string Label);

public static class PromptBuilder
{
    public static IReadOnlyList<LanguageOption> Languages { get; } = new List<LanguageOption>
    {
        new("zh-CN", "简体中文"),
        new("zh-TW", "繁体中文"),
        new("en", "English"),
        new("ja", "日本語"),
        new("ko", "한국어"),
        new("fr", "Français"),
        new("de", "Deutsch"),
        new("es", "Español"),
        new("ru", "Русский"),
    };

    public static string GetLanguageName(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return "简体中文";
        }

        var match = Languages.FirstOrDefault(l => string.Equals(l.Value, code, StringComparison.OrdinalIgnoreCase));
        return match?.Label ?? code;
    }

    public static string Build(string? template, string targetLanguage)
    {
        var text = string.IsNullOrWhiteSpace(template) ? AppConfig.DefaultPromptTemplate : template;
        var name = GetLanguageName(targetLanguage);
        return text
            .Replace("{targetLanguage}", name, StringComparison.OrdinalIgnoreCase)
            .Replace("{sourceLanguage}", "the automatically detected source language", StringComparison.OrdinalIgnoreCase);
    }
}
