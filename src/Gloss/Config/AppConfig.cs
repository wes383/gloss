using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gloss.Config;

public sealed class HotkeyConfig
{
    public List<string> Modifiers { get; set; } = new() { "Ctrl", "Alt" };
    public string Key { get; set; } = "T";
}

public sealed class AppConfig
{
    public const string DefaultPromptTemplate =
        "You are a professional translation engine. Translate the user's text into {targetLanguage}. Output only the translation with no explanations. Preserve the source's line breaks, lists, and code blocks; keep code, proper nouns, and brand names unchanged.";

    public const string DefaultBilingualPromptTemplate =
        "You are a professional translation engine for text between {languageA} and {languageB}. If the text is in {languageA}, translate it into {languageB}; if it is in {languageB}, translate it into {languageA}. Output only the translation with no explanations. Preserve the source's line breaks, lists, and code blocks; keep code, proper nouns, and brand names unchanged.";

    public int Version { get; set; } = 1;

    /// <summary>Empty string means the user has not chosen a model provider yet (no preset provider).</summary>
    public string Provider { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "";
    public string ApiKeyProtected { get; set; } = "";

    [JsonIgnore]
    public string ApiKey { get; set; } = "";

    public string TargetLanguage { get; set; } = "zh-CN";

    /// <summary>When true, translates between BilingualLanguageA and BilingualLanguageB based on the detected source.</summary>
    public bool BilingualEnabled { get; set; } = false;
    public string BilingualLanguageA { get; set; } = "zh-CN";
    public string BilingualLanguageB { get; set; } = "en";
    public HotkeyConfig Hotkey { get; set; } = new();
    public string PromptTemplate { get; set; } = DefaultPromptTemplate;
    public string BilingualPromptTemplate { get; set; } = DefaultBilingualPromptTemplate;
    public int MaxTextLength { get; set; } = 4000;
    public bool CloseOnDeactivate { get; set; } = true;
    public bool CacheEnabled { get; set; } = true;
    public bool AutoStart { get; set; } = false;
    public string Theme { get; set; } = "system";

    /// <summary>UI language: "zh-CN" or "en-US".</summary>
    public string UiLanguage { get; set; } = "zh-CN";

    [JsonIgnore]
    public bool IsConfigured
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Provider) || string.IsNullOrWhiteSpace(BaseUrl) || string.IsNullOrWhiteSpace(Model))
            {
                return false;
            }

            if (Provider == "ollama")
            {
                return true;
            }

            return Provider == "openai" && !string.IsNullOrWhiteSpace(ApiKey);
        }
    }

    public AppConfig Clone()
    {
        return new AppConfig
        {
            Version = Version,
            Provider = Provider,
            BaseUrl = BaseUrl,
            Model = Model,
            ApiKeyProtected = ApiKeyProtected,
            ApiKey = ApiKey,
            TargetLanguage = TargetLanguage,
            BilingualEnabled = BilingualEnabled,
            BilingualLanguageA = BilingualLanguageA,
            BilingualLanguageB = BilingualLanguageB,
            Hotkey = new HotkeyConfig
            {
                Modifiers = Hotkey.Modifiers.ToList(),
                Key = Hotkey.Key,
            },
            PromptTemplate = PromptTemplate,
            BilingualPromptTemplate = BilingualPromptTemplate,
            MaxTextLength = MaxTextLength,
            CloseOnDeactivate = CloseOnDeactivate,
            CacheEnabled = CacheEnabled,
            AutoStart = AutoStart,
            Theme = Theme,
            UiLanguage = UiLanguage,
        };
    }
}
