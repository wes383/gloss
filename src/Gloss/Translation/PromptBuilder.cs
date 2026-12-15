using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Gloss.Config;

namespace Gloss.Translation;

public sealed record LanguageOption(string Value, string Label);

public static class PromptBuilder
{
    /// <summary>Sentinel target that picks one of the configured bilingual pair based on the source text.</summary>
    public const string AutoBilingual = "auto";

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

    private static readonly HashSet<string> EnglishWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "is", "are", "was", "were", "be", "to", "of", "in", "that", "it", "for",
        "with", "you", "this", "have", "has", "not", "on", "at", "from", "by", "or", "but", "as",
        "an", "i", "we", "they", "he", "she", "will", "would", "can",
    };

    private static readonly HashSet<string> FrenchWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "le", "la", "les", "des", "de", "du", "un", "une", "et", "est", "en", "que", "qui", "dans",
        "pour", "pas", "sur", "avec", "ce", "cette", "sont", "au", "aux", "il", "elle", "je",
        "vous", "nous", "ne", "se", "mais", "ou",
    };

    private static readonly HashSet<string> GermanWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "der", "die", "das", "den", "dem", "des", "ein", "eine", "einen", "und", "ist", "sind",
        "nicht", "mit", "für", "auf", "von", "zu", "im", "in", "sich", "dass", "ich", "du", "er",
        "sie", "es", "wir", "haben", "wird", "werden", "aber", "oder",
    };

    private static readonly HashSet<string> SpanishWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "el", "la", "los", "las", "de", "del", "un", "una", "unos", "unas", "y", "es", "son", "en",
        "que", "por", "para", "con", "no", "se", "su", "sus", "al", "lo", "como", "más", "pero",
        "este", "esta", "estos", "yo", "tú", "él", "ella", "nosotros",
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

    /// <summary>
    /// Resolves the effective target language. For <see cref="AutoBilingual"/>, detects which side of the
    /// configured pair the source text is written in and returns the other language.
    /// </summary>
    public static string ResolveTargetLanguage(string text, string? targetLanguage, string? languageA, string? languageB)
    {
        if (!string.Equals(targetLanguage, AutoBilingual, StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrWhiteSpace(targetLanguage) ? "zh-CN" : targetLanguage;
        }

        var a = string.IsNullOrWhiteSpace(languageA) ? "zh-CN" : languageA;
        var b = string.IsNullOrWhiteSpace(languageB) ? "en" : languageB;
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
        {
            return b;
        }

        // When neither side matches the text, assume it is written in language A.
        var sourceIsB = ScoreLanguage(text, b) > ScoreLanguage(text, a);
        return sourceIsB ? a : b;
    }

    /// <summary>
    /// Single-target mode only allows {targetLanguage}; bilingual mode only allows {languageA} and {languageB}.
    /// </summary>
    public static bool IsTemplateValid(string? template, bool bilingual, out string? invalidToken)
    {
        invalidToken = null;
        if (string.IsNullOrEmpty(template))
        {
            return true;
        }

        foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(template, @"\{[A-Za-z_][A-Za-z0-9_]*\}"))
        {
            var token = match.Value;
            var allowed = bilingual
                ? string.Equals(token, "{languageA}", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(token, "{languageB}", StringComparison.OrdinalIgnoreCase)
                : string.Equals(token, "{targetLanguage}", StringComparison.OrdinalIgnoreCase);
            if (!allowed)
            {
                invalidToken = token;
                return false;
            }
        }

        return true;
    }

    public static string Build(
        string? template,
        string targetLanguage,
        string? languageA = null,
        string? languageB = null)
    {
        var text = string.IsNullOrWhiteSpace(template) ? AppConfig.DefaultPromptTemplate : template;
        return text
            .Replace("{targetLanguage}", GetLanguageName(targetLanguage), StringComparison.OrdinalIgnoreCase)
            .Replace("{languageA}", string.IsNullOrWhiteSpace(languageA) ? "" : GetLanguageName(languageA), StringComparison.OrdinalIgnoreCase)
            .Replace("{languageB}", string.IsNullOrWhiteSpace(languageB) ? "" : GetLanguageName(languageB), StringComparison.OrdinalIgnoreCase);
    }

    // Heuristic detector: script counts for non-Latin languages, diacritics and function words for Latin ones.
    private static double ScoreLanguage(string text, string code)
    {
        int cjk = 0, kana = 0, hangul = 0, cyrillic = 0, latin = 0;
        var latinChars = new StringBuilder();
        foreach (var ch in text)
        {
            if (ch >= '\u4E00' && ch <= '\u9FFF')
            {
                cjk++;
            }
            else if (ch >= '\u3040' && ch <= '\u30FF')
            {
                kana++;
            }
            else if (ch >= '\uAC00' && ch <= '\uD7AF')
            {
                hangul++;
            }
            else if (ch >= '\u0400' && ch <= '\u04FF')
            {
                cyrillic++;
            }
            else if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z'))
            {
                latin++;
                latinChars.Append(char.ToLowerInvariant(ch));
            }
            else if (char.IsWhiteSpace(ch))
            {
                latinChars.Append(' ');
            }
        }

        var lower = code.ToLowerInvariant();
        switch (lower)
        {
            case "zh-cn":
            case "zh-tw":
                // Kana presence marks Japanese rather than Chinese.
                return kana > 0 ? cjk * 0.3 : cjk;
            case "ja":
                return kana * 3.0 + cjk * 0.4;
            case "ko":
                return hangul * 2.0;
            case "ru":
                return cyrillic * 2.0;
        }

        double score = latin * 0.05;
        foreach (var ch in text)
        {
            var c = char.ToLowerInvariant(ch);
            var diacritics = lower switch
            {
                "fr" => "éèêëàâçùûôîïœ",
                "de" => "äöüß",
                "es" => "ñáéíóúü¿¡",
                _ => "",
            };
            if (diacritics.Contains(c))
            {
                score += 1.5;
            }
        }

        var stopwords = lower switch
        {
            "en" => EnglishWords,
            "fr" => FrenchWords,
            "de" => GermanWords,
            "es" => SpanishWords,
            _ => null,
        };
        if (stopwords != null)
        {
            foreach (var word in latinChars.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (stopwords.Contains(word))
                {
                    score += 1.0;
                }
            }
        }

        return score;
    }
}
