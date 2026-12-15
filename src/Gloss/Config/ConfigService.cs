using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Gloss.Config;

public sealed class ConfigService
{
    public static string ConfigDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Gloss");

    public static string ConfigPath => Path.Combine(ConfigDirectory, "config.json");

    public static string LocalDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gloss");

    public bool Exists => File.Exists(ConfigPath);

    public AppConfig Load()
    {
        if (!File.Exists(ConfigPath))
        {
            return new AppConfig();
        }

        try
        {
            var json = File.ReadAllText(ConfigPath, Encoding.UTF8);
            var config = JsonSerializer.Deserialize(json, AppJsonContext.Default.AppConfig);
            if (config == null)
            {
                return new AppConfig();
            }

            Normalize(config);
            config.ApiKey = Unprotect(config.ApiKeyProtected);
            return config;
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to load config, falling back to defaults.", ex);
            return new AppConfig();
        }
    }

    public void Save(AppConfig config)
    {
        Normalize(config);
        config.ApiKeyProtected = Protect(config.ApiKey);
        Directory.CreateDirectory(ConfigDirectory);
        var json = JsonSerializer.Serialize(config, AppJsonContext.Default.AppConfig);
        var tempPath = ConfigPath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(false));
        File.Move(tempPath, ConfigPath, overwrite: true);
    }

    private static void Normalize(AppConfig config)
    {
        config.Provider ??= "";
        config.BaseUrl ??= "";
        config.Model ??= "";
        config.ApiKey ??= "";
        config.ApiKeyProtected ??= "";
        config.TargetLanguage = string.IsNullOrWhiteSpace(config.TargetLanguage) ? "zh-CN" : config.TargetLanguage;
        config.Hotkey ??= new HotkeyConfig();
        config.Hotkey.Modifiers ??= new System.Collections.Generic.List<string>();
        if (config.Hotkey.Modifiers.Count == 0)
        {
            config.Hotkey.Modifiers.AddRange(new[] { "Ctrl", "Alt" });
        }

        config.Hotkey.Key = string.IsNullOrWhiteSpace(config.Hotkey.Key) ? "T" : config.Hotkey.Key;
        config.PromptTemplate = string.IsNullOrWhiteSpace(config.PromptTemplate)
            ? AppConfig.DefaultPromptTemplate
            : config.PromptTemplate;
        const string legacyBilingualPrompt =
            "You are a professional translation engine for text between {languageA} and {languageB}. Detect the source language and translate the user's text into {targetLanguage}. Output only the translation with no explanations. Preserve the source's line breaks, lists, and code blocks; keep code, proper nouns, and brand names unchanged.";
        if (string.IsNullOrWhiteSpace(config.BilingualPromptTemplate)
            || config.BilingualPromptTemplate == legacyBilingualPrompt)
        {
            config.BilingualPromptTemplate = AppConfig.DefaultBilingualPromptTemplate;
        }

        if (!Translation.PromptBuilder.IsTemplateValid(config.PromptTemplate, false, out _))
        {
            config.PromptTemplate = AppConfig.DefaultPromptTemplate;
        }

        if (!Translation.PromptBuilder.IsTemplateValid(config.BilingualPromptTemplate, true, out _))
        {
            config.BilingualPromptTemplate = AppConfig.DefaultBilingualPromptTemplate;
        }

        if (config.MaxTextLength < 100)
        {
            config.MaxTextLength = 4000;
        }

        if (config.Theme != "dark" && config.Theme != "light")
        {
            config.Theme = "system";
        }

        config.UiLanguage = Localization.Loc.Normalize(config.UiLanguage);
    }

    public static string Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return "";
        }

        try
        {
            var bytes = Encoding.UTF8.GetBytes(plainText);
            var protectedBytes = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(protectedBytes);
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to protect API key.", ex);
            return "";
        }
    }

    public static string Unprotect(string protectedBase64)
    {
        if (string.IsNullOrWhiteSpace(protectedBase64))
        {
            return "";
        }

        try
        {
            var bytes = Convert.FromBase64String(protectedBase64);
            var plain = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex)
        {
            LogService.Warn("Failed to unprotect API key (different machine/user or corrupted data): " + ex.Message);
            return "";
        }
    }
}
