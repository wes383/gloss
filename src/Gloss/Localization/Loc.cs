using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

namespace Gloss.Localization;

/// <summary>
/// Tiny runtime localization service. Bind XAML to the indexer via:
/// {Binding [Key], Source={x:Static loc:Loc.Instance}}
/// Changing the language raises PropertyChanged("Item[]") so all bindings refresh.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public const string Chinese = "zh-CN";
    public const string English = "en-US";

    public static Loc Instance { get; } = new();

    public static string CurrentLanguage { get; private set; } = Chinese;

    public static event Action? LanguageChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    private static readonly Dictionary<string, string> Zh = new()
    {
        ["Common_Close"] = "关闭",
        ["Common_CloseEsc"] = "关闭 (Esc)",
        ["Common_Cancel"] = "取消",
        ["Common_Save"] = "保存",
        ["Common_Translate"] = "翻译",
        ["Common_Stop"] = "停止",
        ["Common_Regenerate"] = "重新生成",
        ["Common_Settings"] = "设置",

        ["Input_Title"] = "翻译",
        ["Input_Placeholder"] = "输入要翻译的文字…",
        ["Input_Hint"] = "Enter 翻译 · Shift+Enter 换行 · Esc 关闭",
        ["Input_HintTranslate"] = "翻译",
        ["Input_HintNewline"] = "换行",
        ["Input_HintClose"] = "关闭",

        ["Result_ToggleOriginal_Show"] = "原文",
        ["Result_ToggleOriginal_Hide"] = "收起原文",
        ["Result_ToggleOriginal_Tip"] = "展开或收起原文",
        ["Result_CopyTip"] = "复制译文",
        ["Result_Translating"] = "翻译中",
        ["Result_Route"] = "自动检测 → {0}",
        ["Result_Truncated"] = "原文超长，已截断",

        ["Status_Translating"] = "翻译中…",
        ["Status_Cache"] = "来自缓存",
        ["Status_Stopped"] = "已停止",
        ["Status_Copied"] = "已复制",
        ["Status_CopyFailed"] = "复制失败，剪贴板被占用",

        ["Error_NoContent"] = "模型没有返回内容，请重试或检查模型配置。",
        ["Error_TranslationFailed"] = "翻译失败：{0}",

        ["Settings_Title"] = "设置",
        ["Settings_Nav_General"] = "常规",
        ["Settings_Nav_Model"] = "模型",
        ["Settings_Nav_Translate"] = "翻译",
        ["Settings_Nav_About"] = "关于",

        ["General_Title"] = "常规",
        ["General_Subtitle"] = "热键、窗口行为与外观。",
        ["General_HotkeyLabel"] = "翻译热键",
        ["General_HotkeyHint"] = "点击后按下新的组合键；普通按键需搭配 Ctrl / Alt / Shift / Win 之一，F1–F24 可单独使用。",
        ["General_HotkeyPrompt"] = "请按下组合键…",
        ["General_AutoStartTitle"] = "开机自启",
        ["General_AutoStartDesc"] = "登录 Windows 后自动在托盘启动",
        ["General_CloseOnDeactivateTitle"] = "失焦自动隐藏",
        ["General_CloseOnDeactivateDesc"] = "点击其他窗口时收起结果窗",
        ["General_ThemeTitle"] = "主题",
        ["General_ThemeDesc"] = "跟随系统或固定深色 / 浅色",
        ["General_LanguageTitle"] = "界面语言",
        ["General_LanguageDesc"] = "切换界面文字，立即生效",

        ["Theme_System"] = "跟随系统",
        ["Theme_Dark"] = "深色",
        ["Theme_Light"] = "浅色",
        ["UiLanguage_Chinese"] = "简体中文",
        ["UiLanguage_English"] = "English",

        ["Model_Title"] = "模型",
        ["Model_Subtitle"] = "选择模型服务并填写连接信息。不预设任何服务商，全部由你自行配置。",
        ["Model_ProviderLabel"] = "模型服务",
        ["Model_ProviderPlaceholder"] = "选择模型服务…",
        ["Model_Provider_OpenAI"] = "OpenAI 兼容",
        ["Model_Provider_Ollama"] = "Ollama（本地）",
        ["Model_BaseUrlLabel"] = "BaseUrl",
        ["Model_BaseUrlPlaceholder"] = "例如 https://api.example.com/v1 或 http://localhost:11434/v1",
        ["Model_ModelLabel"] = "模型名称（Model）",
        ["Model_ModelPlaceholder"] = "填写服务商提供的模型名称",
        ["Model_ApiKeyLabel"] = "API Key",
        ["Model_ApiKeyHint"] = "使用 Windows DPAPI 加密保存，不会明文写入配置文件；Ollama 可留空。",
        ["Model_OllamaHint"] = "本地 Ollama：BaseUrl 使用 http://localhost:11434/v1，Model 填本机已拉取的模型名，并确保已运行 ollama serve。",
        ["Model_TestButton"] = "测试连接",
        ["Model_Testing"] = "正在测试连接…",
        ["Model_TestOk"] = "连接成功，模型可用。",
        ["Model_TestTimeout"] = "连接超时，请检查网络或确认本地模型服务已启动。",
        ["Model_TestFailed"] = "测试失败：{0}",

        ["Translate_Title"] = "翻译",
        ["Translate_Subtitle"] = "目标语言、提示词与缓存设置。",
        ["Translate_TargetLanguageLabel"] = "目标语言",
        ["Translate_BilingualTitle"] = "双语互转",
        ["Translate_BilingualDesc"] = "自动识别原文：若是语言 A 则译为语言 B，反之译为语言 A",
        ["Translate_BilingualLabelA"] = "语言 A",
        ["Translate_BilingualLabelB"] = "语言 B",
        ["Translate_PromptLabel"] = "提示词模板",
        ["Translate_PromptReset"] = "恢复默认",
        ["Translate_PromptHint"] = "单语模式仅支持 {targetLanguage}；双语互转仅支持 {languageA} 和 {languageB}。",
        ["Translate_MaxLengthLabel"] = "最大文本长度",
        ["Translate_MaxLengthHint"] = "超过该长度的原文会被截断（100–50000）。",
        ["Translate_CacheTitle"] = "翻译缓存",
        ["Translate_CacheDesc"] = "按原文、模型与目标语言缓存译文",
        ["Translate_ClearCache"] = "清空缓存",
        ["Translate_CacheInfo"] = "已缓存 {0} 条译文",
        ["Translate_CacheCleared"] = "缓存已清空",


        ["Validation_ProviderRequired"] = "请先选择模型服务（OpenAI 兼容或 Ollama）。",
        ["Validation_ProviderUnknown"] = "未知的模型服务类型。",
        ["Validation_BaseUrlRequired"] = "请填写 BaseUrl。",
        ["Validation_BaseUrlInvalid"] = "BaseUrl 格式不正确，应以 http:// 或 https:// 开头。",
        ["Validation_ModelRequired"] = "请填写模型名称（Model）。",
        ["Validation_ApiKeyRequired"] = "使用 OpenAI 兼容服务时需要填写 API Key。",
        ["Validation_PromptPlaceholderSingle"] = "单语模式下，提示词只能使用 {targetLanguage} 占位符。",
        ["Validation_PromptPlaceholderBilingual"] = "双语互转模式下，提示词只能使用 {languageA} 和 {languageB} 占位符。",
        ["Validation_MaxLengthInvalid"] = "最大文本长度需为 100–50000 之间的整数。",
        ["Validation_HotkeyFailed"] = "热键注册失败：该组合键可能已被其他程序占用，请更换。",

        ["Tray_Input"] = "输入翻译",
        ["Tray_Settings"] = "设置",
        ["Tray_Exit"] = "退出",
        ["Balloon_HotkeyTitle"] = "热键不可用",
        ["Balloon_HotkeyText"] = "热键 {0} 已被占用，请在设置中改绑。",

        ["Err_ApiKeyInvalid"] = "API Key 无效或没有权限，请在设置中检查 API Key。",
        ["Err_NotFound"] = "接口或模型不存在（404）{0}。请检查 BaseUrl 与 Model。",
        ["Err_RateLimited"] = "请求过于频繁或额度不足（429）{0}。",
        ["Err_BadRequest"] = "请求参数有误（400）{0}。请检查 Model 与 BaseUrl。",
        ["Err_Server"] = "模型服务端错误（{0}）{1}。",
        ["Err_GenericStatus"] = "模型服务返回错误（{0}）{1}。",
        ["Err_DetailSuffix"] = "：{0}",
        ["Err_Unparseable"] = "模型返回了无法解析的内容，请检查 BaseUrl 是否为 OpenAI 兼容接口（通常以 /v1 结尾）。",
        ["Err_Timeout"] = "请求超时，请检查网络或模型服务是否响应。",
        ["Err_ConnectOpenAi"] = "无法连接到模型服务（{0}），请检查 BaseUrl 与网络连接。",
        ["Err_ConnectOllama"] = "无法连接到 Ollama（{0}）。请确认已运行 ollama serve，并已拉取模型 {1}（ollama pull {1}）。",
        ["Err_ConnectTimeout"] = "连接超时，请检查网络或确认本地模型服务已启动。",
        ["Err_FormatNotOpenAi"] = "服务已响应，但返回格式不符合 OpenAI 兼容协议。请检查 BaseUrl 是否正确（通常以 /v1 结尾）。",
        ["Err_ModelError"] = "模型服务返回错误：{0}",
    };

    private static readonly Dictionary<string, string> En = new()
    {
        ["Common_Close"] = "Close",
        ["Common_CloseEsc"] = "Close (Esc)",
        ["Common_Cancel"] = "Cancel",
        ["Common_Save"] = "Save",
        ["Common_Translate"] = "Translate",
        ["Common_Stop"] = "Stop",
        ["Common_Regenerate"] = "Regenerate",
        ["Common_Settings"] = "Settings",

        ["Input_Title"] = "Translate",
        ["Input_Placeholder"] = "Type or paste text to translate…",
        ["Input_Hint"] = "Enter to translate · Shift+Enter for newline · Esc to close",
        ["Input_HintTranslate"] = "translate",
        ["Input_HintNewline"] = "newline",
        ["Input_HintClose"] = "close",

        ["Result_ToggleOriginal_Show"] = "Source",
        ["Result_ToggleOriginal_Hide"] = "Hide source",
        ["Result_ToggleOriginal_Tip"] = "Show or hide source text",
        ["Result_CopyTip"] = "Copy translation",
        ["Result_Translating"] = "Translating",
        ["Result_Route"] = "Auto-detect → {0}",
        ["Result_Truncated"] = "Source truncated (too long)",

        ["Status_Translating"] = "Translating…",
        ["Status_Cache"] = "From cache",
        ["Status_Stopped"] = "Stopped",
        ["Status_Copied"] = "Copied",
        ["Status_CopyFailed"] = "Copy failed: clipboard is busy",

        ["Error_NoContent"] = "The model returned no content. Try again or check the model settings.",
        ["Error_TranslationFailed"] = "Translation failed: {0}",

        ["Settings_Title"] = "Settings",
        ["Settings_Nav_General"] = "General",
        ["Settings_Nav_Model"] = "Model",
        ["Settings_Nav_Translate"] = "Translation",
        ["Settings_Nav_About"] = "About",

        ["General_Title"] = "General",
        ["General_Subtitle"] = "Hotkey, window behavior, and appearance.",
        ["General_HotkeyLabel"] = "Translation hotkey",
        ["General_HotkeyHint"] = "Click and press a new key combination. Regular keys need Ctrl / Alt / Shift / Win; F1–F24 can be used alone.",
        ["General_HotkeyPrompt"] = "Press a key combination…",
        ["General_AutoStartTitle"] = "Launch at startup",
        ["General_AutoStartDesc"] = "Start in the system tray after signing in to Windows",
        ["General_CloseOnDeactivateTitle"] = "Hide when unfocused",
        ["General_CloseOnDeactivateDesc"] = "Hide the result window when you click another window",
        ["General_ThemeTitle"] = "Theme",
        ["General_ThemeDesc"] = "Follow the system, or force dark / light",
        ["General_LanguageTitle"] = "Interface language",
        ["General_LanguageDesc"] = "Switch UI text; applies immediately",

        ["Theme_System"] = "System",
        ["Theme_Dark"] = "Dark",
        ["Theme_Light"] = "Light",
        ["UiLanguage_Chinese"] = "简体中文",
        ["UiLanguage_English"] = "English",

        ["Model_Title"] = "Model",
        ["Model_Subtitle"] = "Choose a model service and enter its connection details. No provider is preset — everything is up to you.",
        ["Model_ProviderLabel"] = "Provider",
        ["Model_ProviderPlaceholder"] = "Select a provider…",
        ["Model_Provider_OpenAI"] = "OpenAI-compatible",
        ["Model_Provider_Ollama"] = "Ollama (local)",
        ["Model_BaseUrlLabel"] = "BaseUrl",
        ["Model_BaseUrlPlaceholder"] = "e.g. https://api.example.com/v1 or http://localhost:11434/v1",
        ["Model_ModelLabel"] = "Model name",
        ["Model_ModelPlaceholder"] = "Enter the model name provided by your service",
        ["Model_ApiKeyLabel"] = "API Key",
        ["Model_ApiKeyHint"] = "Encrypted with Windows DPAPI and never stored in plain text. Optional for Ollama.",
        ["Model_OllamaHint"] = "Local Ollama: set BaseUrl to http://localhost:11434/v1 and Model to a pulled model name; make sure `ollama serve` is running.",
        ["Model_TestButton"] = "Test connection",
        ["Model_Testing"] = "Testing connection…",
        ["Model_TestOk"] = "Connection succeeded. Model is ready.",
        ["Model_TestTimeout"] = "Connection timed out. Check your network or make sure the local model service is running.",
        ["Model_TestFailed"] = "Test failed: {0}",

        ["Translate_Title"] = "Translation",
        ["Translate_Subtitle"] = "Target language, prompt, and cache.",
        ["Translate_TargetLanguageLabel"] = "Target language",
        ["Translate_BilingualTitle"] = "Bilingual mode",
        ["Translate_BilingualDesc"] = "Auto-detect the source: language A translates to B, and B to A",
        ["Translate_BilingualLabelA"] = "Language A",
        ["Translate_BilingualLabelB"] = "Language B",
        ["Translate_PromptLabel"] = "Prompt template",
        ["Translate_PromptReset"] = "Reset to default",
        ["Translate_PromptHint"] = "Single mode supports only {targetLanguage}; bilingual mode supports only {languageA} and {languageB}.",
        ["Translate_MaxLengthLabel"] = "Maximum text length",
        ["Translate_MaxLengthHint"] = "Longer source text is truncated (100–50000).",
        ["Translate_CacheTitle"] = "Translation cache",
        ["Translate_CacheDesc"] = "Cache translations by source text, model, and target language",
        ["Translate_ClearCache"] = "Clear cache",
        ["Translate_CacheInfo"] = "{0} cached translations",
        ["Translate_CacheCleared"] = "Cache cleared",

        ["Validation_ProviderRequired"] = "Choose a model service first (OpenAI-compatible or Ollama).",
        ["Validation_ProviderUnknown"] = "Unknown model service type.",
        ["Validation_BaseUrlRequired"] = "BaseUrl is required.",
        ["Validation_BaseUrlInvalid"] = "Invalid BaseUrl: it must start with http:// or https://.",
        ["Validation_ModelRequired"] = "Model name is required.",
        ["Validation_ApiKeyRequired"] = "An API key is required for OpenAI-compatible services.",
        ["Validation_PromptPlaceholderSingle"] = "单语模式下，提示词只能使用 {targetLanguage} 占位符。",
        ["Validation_PromptPlaceholderBilingual"] = "双语互转模式下，提示词只能使用 {languageA} 和 {languageB} 占位符。",
        ["Validation_PromptPlaceholderSingle"] = "Single-target mode only allows the {targetLanguage} placeholder.",
        ["Validation_PromptPlaceholderBilingual"] = "Bilingual mode only allows the {languageA} and {languageB} placeholders.",
        ["Validation_MaxLengthInvalid"] = "Maximum text length must be an integer between 100 and 50000.",
        ["Validation_HotkeyFailed"] = "Failed to register hotkey: it may be in use by another program. Choose another one.",

        ["Tray_Input"] = "Translate input",
        ["Tray_Settings"] = "Settings",
        ["Tray_Exit"] = "Exit",
        ["Balloon_HotkeyTitle"] = "Hotkey unavailable",
        ["Balloon_HotkeyText"] = "Hotkey {0} is already in use. Rebind it in Settings.",

        ["Err_ApiKeyInvalid"] = "Invalid API key or no permission. Check the API key in Settings.",
        ["Err_NotFound"] = "Endpoint or model not found (404){0}. Check BaseUrl and Model.",
        ["Err_RateLimited"] = "Rate limited or out of quota (429){0}.",
        ["Err_BadRequest"] = "Bad request (400){0}. Check Model and BaseUrl.",
        ["Err_Server"] = "Model service error ({0}){1}.",
        ["Err_GenericStatus"] = "Model service returned an error ({0}){1}.",
        ["Err_DetailSuffix"] = ": {0}",
        ["Err_Unparseable"] = "The model returned unparseable content. Check that BaseUrl points to an OpenAI-compatible endpoint (usually ending with /v1).",
        ["Err_Timeout"] = "Request timed out. Check your network or whether the model service is responding.",
        ["Err_ConnectOpenAi"] = "Could not connect to the model service ({0}). Check BaseUrl and your network connection.",
        ["Err_ConnectOllama"] = "Could not connect to Ollama ({0}). Make sure `ollama serve` is running and the model {1} is pulled (`ollama pull {1}`).",
        ["Err_ConnectTimeout"] = "Connection timed out. Check your network or make sure the local model service is running.",
        ["Err_FormatNotOpenAi"] = "The service responded, but the format is not OpenAI-compatible. Check BaseUrl (usually ending with /v1).",
        ["Err_ModelError"] = "Model service error: {0}",
    };

    public string this[string key] => Get(key);

    public static string Get(string key)
    {
        var table = CurrentLanguage == English ? En : Zh;
        if (table.TryGetValue(key, out var value))
        {
            return value;
        }

        return Zh.TryGetValue(key, out var fallback) ? fallback : key;
    }

    public static string Format(string key, params object?[] args)
    {
        return string.Format(CultureInfo.InvariantCulture, Get(key), args);
    }

    public static void SetLanguage(string? language)
    {
        var normalized = string.Equals(language, English, StringComparison.OrdinalIgnoreCase) ? English : Chinese;
        if (normalized == CurrentLanguage)
        {
            return;
        }

        CurrentLanguage = normalized;
        var handler = Instance.PropertyChanged;
        if (handler != null)
        {
            // "Item[]" notifies indexer bindings; the empty name covers bindings that expect a full refresh.
            handler(Instance, new PropertyChangedEventArgs("Item[]"));
            handler(Instance, new PropertyChangedEventArgs(string.Empty));
        }

        LanguageChanged?.Invoke();
    }

    public static string Normalize(string? language)
    {
        return string.Equals(language, English, StringComparison.OrdinalIgnoreCase) ? English : Chinese;
    }
}
