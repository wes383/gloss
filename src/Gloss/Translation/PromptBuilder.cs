using System;
using System.Collections.Generic;
using System.Linq;
using Gloss.Config;

namespace Gloss.Translation;

public sealed record LanguageOption(string Value, string Label);

public static class PromptBuilder
{
    /// <summary>Sentinel target that translates Chinese to English and English to Chinese.</summary>
    public const string AutoBilingual = "auto";

    public static IReadOnlyList<LanguageOption> Languages { get; } = new List<LanguageOption>
    {
        new(AutoBilingual, "中文 ⇄ English"),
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

    public static string ResolveTargetLanguage(string text, string? targetLanguage)
    {
        if (!string.Equals(targetLanguage, AutoBilingual, StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrWhiteSpace(targetLanguage) ? "zh-CN" : targetLanguage;
        }

        var cjk = 0;
        var latin = 0;
        foreach (var ch in text)
        {
            if ((ch >= '\u4E00' && ch <= '\u9FFF') || (ch >= '\u3400' && ch <= '\u4DBF'))
            {
                cjk++;
            }
            else if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z'))
            {
                latin++;
            }
        }

        if (cjk == 0 && latin == 0)
        {
            return "zh-CN";
        }

        return cjk >= latin ? "en" : "zh-CN";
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
