# Gloss

A lightweight tray-resident translation tool for Windows. Select text and press the global hotkey to translate it with an OpenAI-compatible or Ollama model; with no selection, the hotkey opens an input window.

## Features

- Selection translation and input translation
- OpenAI-compatible APIs and Ollama
- Bilingual mode (any two languages, auto-detected direction) or a single target language
- Streaming results, stop, regenerate, copy, and translation cache
- Configurable hotkey, theme, and UI language (Chinese / English)
- Tray icon, auto-start, single instance

## Requirements

- Windows 10/11
- .NET 10 SDK

## Build and Run

```powershell
dotnet build src/Gloss
dotnet run --project src/Gloss
```

## Usage

1. Launch Gloss; it runs in the system tray. On first run, configure the provider, BaseUrl, Model, and API key in Settings.
2. Select text in any app and press `Ctrl+Alt+T` (default hotkey) to see the translation.
3. With no selection, press the hotkey to open the input window; press `Enter` to translate.
4. Right-click the tray icon to open the input window, settings, or exit.

Settings changes apply immediately.

## Data

- Config: `%APPDATA%\Gloss\config.json`
- Cache and logs: `%LOCALAPPDATA%\Gloss\`
