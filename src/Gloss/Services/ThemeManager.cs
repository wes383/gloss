using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using Gloss.Interop;

namespace Gloss.Services;

public static class ThemeManager
{
    public static bool IsDark { get; private set; } = true;

    public static event Action? ThemeChanged;

    public static void Apply(string? theme)
    {
        var dark = (theme ?? "system") switch
        {
            "dark" => true,
            "light" => false,
            _ => IsSystemDark(),
        };
        ApplyDark(dark);
    }

    public static bool IsSystemDark()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            return value is int i ? i == 0 : true;
        }
        catch
        {
            return true;
        }
    }

    private static void ApplyDark(bool dark)
    {
        var app = Application.Current;
        if (app == null)
        {
            return;
        }

        var uri = new Uri(dark ? "Themes/Tokens.Dark.xaml" : "Themes/Tokens.Light.xaml", UriKind.Relative);
        var dictionary = new ResourceDictionary { Source = uri };
        var merged = app.Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d => d.Contains("AppBgBrush"));
        if (existing != null)
        {
            merged[merged.IndexOf(existing)] = dictionary;
        }
        else
        {
            merged.Add(dictionary);
        }

        IsDark = dark;

        foreach (Window window in app.Windows)
        {
            ApplyWindowChrome(window);
        }

        ThemeChanged?.Invoke();
    }

    public static void ApplyWindowChrome(Window window)
    {
        // Layered windows draw their own rounded shell; DWM chrome would add a second frame around it.
        if (window.AllowsTransparency)
        {
            return;
        }

        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            NativeMethods.ApplyDwmChrome(hwnd, IsDark);
        }
        catch
        {
            // Best effort.
        }
    }
}
