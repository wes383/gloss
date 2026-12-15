# Gloss

A lightweight, tray-resident translation tool for Windows. Select text in any app, press the global hotkey, and Gloss streams the translation from an LLM into a compact popup. When nothing is selected, the hotkey opens an input window instead.

## Features

- **Selection translation** — captures the selected text via UI Automation, falling back to a simulated `Ctrl+C` when needed, then streams the translation into a result window.
- **Input translation** — press `Enter` to translate, `Shift+Enter` for a newline, `Esc` to close.
- **Any OpenAI-compatible endpoint** — works with OpenAI-compatible APIs and local Ollama (`/v1/chat/completions`) through a single provider.
- **Bilingual mode** — optionally choose any two languages (A ⇄ B); Gloss detects the source language and translates into the other one. Single-target mode and bilingual mode keep separate prompt templates.
- **Streaming output** — SSE/NDJSON parsing with throttled UI updates, stop, and regenerate (bypasses cache).
- **Translation cache** — keyed by model, target language, system prompt, and source text; can be disabled or cleared.
- **Customizable hotkey** — record any key combination in settings; conflicts are detected and reported.
- **Themes** — custom Linear-inspired dark/light theme with smooth motion; follows the system by default.
- **Localization** — Simplified Chinese and English UI, switched at runtime.
- **System integration** — tray icon with a custom menu, single instance, auto-start option, DPI-aware multi-monitor placement, and a global exception handler with file logging.
- **API key protection** — stored encrypted with Windows DPAPI (CurrentUser), never written in plain text.

## Requirements

- Windows 10/11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/) (`net10.0-windows`, WPF + Windows Forms)

## Build and Run

```powershell
# Build
dotnet build src/Gloss

# Run
dotnet run --project src/Gloss
```

Publish a self-contained single file (profile in `src/Gloss/Properties/PublishProfiles/win-x64.pubxml`):

```powershell
dotnet publish src/Gloss -c Release -p:PublishProfile=win-x64
```

## Usage

1. Start Gloss; it lives in the system tray. On first run (or before a model is configured) the settings window opens automatically.
2. In **Settings → Model**, choose a provider (OpenAI-compatible or Ollama), fill in `BaseUrl`, `Model`, and (for OpenAI-compatible services) `API Key`, then use **Test connection** to verify.
3. Select text in any application and press the hotkey (default `Ctrl+Alt+T`):
   - With a selection, the translated result appears in the result window.
   - Without a selection, the input window opens; type or paste text and press `Enter`. The result window appears at the input window's position.
4. Right-click the tray icon to open the input window, open settings, or exit.

### Settings

Changes apply immediately; there is no global Save button.

- **General** — hotkey, auto-start, hide-on-deactivate, theme, UI language.
- **Model** — provider, BaseUrl, Model, API key; connection test.
- **Translation** — target language or bilingual mode (language A / language B), prompt template (placeholders are restricted per mode), max text length, cache.
- **About** — version.

### Prompt placeholders

- Single-target mode: `{targetLanguage}` only.
- Bilingual mode: `{languageA}` and `{languageB}` only.

Templates using placeholders from the other mode are rejected with a validation message.

## Configuration and Data

| Item | Location |
| --- | --- |
| Configuration | `%APPDATA%\Gloss\config.json` |
| Cache | `%LOCALAPPDATA%\Gloss\cache\cache.json` |
| Logs | `%LOCALAPPDATA%\Gloss\logs\` |

The API key is persisted as DPAPI-protected ciphertext in `ApiKeyProtected`.

## Project Structure

```text
src/Gloss/
├── App.xaml / App.xaml.cs        # Startup, single instance, tray wiring, global exceptions
├── Assets/app.ico
├── Capture/                      # Selected-text capture (UIA + clipboard fallback)
├── Config/                       # AppConfig, JSON source-gen context, ConfigService
├── Interop/                      # Win32 P/Invoke, hotkey manager, clipboard monitor, input helpers
├── Localization/Loc.cs           # zh-CN / en-US strings and runtime switching
├── Services/                     # AppCoordinator, theme, foreground/positioning, logging, auto-start
├── Themes/                       # Linear-style tokens (dark/light) and control templates
├── Translation/                  # Prompt builder, OpenAI-compatible provider, SSE parser, cache
├── Tray/                         # NotifyIcon service and custom tray menu window
└── UI/
    ├── Motion.cs                 # Shared enter/exit animations
    ├── ScrollBehavior.cs         # Smooth wheel scrolling helpers
    ├── ComboBoxScrollBehavior.cs # Routes wheel input to open dropdowns
    ├── RoundedClip.cs            # Rounded window content clipping
    ├── ViewModels/               # Input / Result / Settings view models
    └── Views/                    # InputWindow, ResultWindow, SettingsWindow
```

## Tech Stack

- .NET 10, WPF, CommunityToolkit.Mvvm 8.4.2
- `System.Text.Json` with source-generated contexts
- Custom SSE parser (no third-party networking dependencies)
- WPF layered windows for custom rounded-corner chrome
