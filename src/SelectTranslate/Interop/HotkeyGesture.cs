using System;
using System.Collections.Generic;
using System.Windows.Input;
using SelectTranslate.Config;
using SelectTranslate.Interop;

namespace SelectTranslate.Interop;

public sealed class HotkeyGesture
{
    public bool Ctrl { get; init; }
    public bool Alt { get; init; }
    public bool Shift { get; init; }
    public bool Win { get; init; }
    public string KeyName { get; init; } = "T";
    public int VirtualKey { get; init; }

    public uint Modifiers
    {
        get
        {
            uint mods = 0;
            if (Alt)
            {
                mods |= NativeMethods.MOD_ALT;
            }

            if (Ctrl)
            {
                mods |= NativeMethods.MOD_CONTROL;
            }

            if (Shift)
            {
                mods |= NativeMethods.MOD_SHIFT;
            }

            if (Win)
            {
                mods |= NativeMethods.MOD_WIN;
            }

            return mods;
        }
    }

    public string DisplayText
    {
        get
        {
            var parts = new List<string>();
            if (Ctrl)
            {
                parts.Add("Ctrl");
            }

            if (Alt)
            {
                parts.Add("Alt");
            }

            if (Shift)
            {
                parts.Add("Shift");
            }

            if (Win)
            {
                parts.Add("Win");
            }

            parts.Add(KeyName);
            return string.Join("+", parts);
        }
    }

    public HotkeyConfig ToConfig()
    {
        var modifiers = new List<string>();
        if (Ctrl)
        {
            modifiers.Add("Ctrl");
        }

        if (Alt)
        {
            modifiers.Add("Alt");
        }

        if (Shift)
        {
            modifiers.Add("Shift");
        }

        if (Win)
        {
            modifiers.Add("Win");
        }

        return new HotkeyConfig { Modifiers = modifiers, Key = KeyName };
    }

    public static bool TryParse(HotkeyConfig? config, out HotkeyGesture gesture)
    {
        gesture = Default;
        if (config == null || string.IsNullOrWhiteSpace(config.Key))
        {
            return false;
        }

        var ctrl = false;
        var alt = false;
        var shift = false;
        var win = false;
        foreach (var raw in config.Modifiers ?? new List<string>())
        {
            switch ((raw ?? "").Trim().ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    ctrl = true;
                    break;
                case "alt":
                    alt = true;
                    break;
                case "shift":
                    shift = true;
                    break;
                case "win":
                case "windows":
                    win = true;
                    break;
            }
        }

        if (!TryGetVirtualKey(config.Key, out var vk, out var normalizedKey))
        {
            return false;
        }

        gesture = new HotkeyGesture
        {
            Ctrl = ctrl,
            Alt = alt,
            Shift = shift,
            Win = win,
            KeyName = normalizedKey,
            VirtualKey = vk,
        };
        return true;
    }

    public static HotkeyGesture Default => new()
    {
        Ctrl = true,
        Alt = true,
        KeyName = "T",
        VirtualKey = 0x54,
    };

    public static bool TryFromKey(ModifierKeys modifiers, Key key, out HotkeyGesture gesture)
    {
        gesture = Default;
        if (key == Key.System)
        {
            return false;
        }

        if (!TryMapWpfKey(key, out var vk, out var name))
        {
            return false;
        }

        var ctrl = (modifiers & ModifierKeys.Control) != 0;
        var alt = (modifiers & ModifierKeys.Alt) != 0;
        var shift = (modifiers & ModifierKeys.Shift) != 0;
        var win = (modifiers & ModifierKeys.Windows) != 0;

        // Regular keys must be combined with a modifier; F-keys may be standalone.
        if (!ctrl && !alt && !shift && !win && !name.StartsWith("F", StringComparison.Ordinal))
        {
            return false;
        }

        gesture = new HotkeyGesture
        {
            Ctrl = ctrl,
            Alt = alt,
            Shift = shift,
            Win = win,
            KeyName = name,
            VirtualKey = vk,
        };
        return true;
    }

    private static bool TryGetVirtualKey(string rawKey, out int vk, out string normalized)
    {
        vk = 0;
        normalized = "";
        var key = rawKey.Trim();
        if (key.Length == 0)
        {
            return false;
        }

        if (key.Length == 1)
        {
            var c = char.ToUpperInvariant(key[0]);
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
            {
                normalized = c.ToString();
                vk = c;
                return true;
            }
        }

        if (key.Equals("Space", StringComparison.OrdinalIgnoreCase))
        {
            normalized = "Space";
            vk = 0x20;
            return true;
        }

        if (key.Length >= 2 && (key[0] == 'F' || key[0] == 'f') && int.TryParse(key.AsSpan(1), out var fn) && fn >= 1 && fn <= 24)
        {
            normalized = "F" + fn;
            vk = 0x70 + fn - 1;
            return true;
        }

        return false;
    }

    private static bool TryMapWpfKey(Key key, out int vk, out string name)
    {
        vk = 0;
        name = "";
        if (key >= Key.A && key <= Key.Z)
        {
            name = key.ToString();
            vk = 0x41 + (key - Key.A);
            return true;
        }

        if (key >= Key.D0 && key <= Key.D9)
        {
            name = ((int)(key - Key.D0)).ToString();
            vk = 0x30 + (key - Key.D0);
            return true;
        }

        if (key >= Key.F1 && key <= Key.F24)
        {
            var fn = key - Key.F1 + 1;
            name = "F" + fn;
            vk = 0x70 + fn - 1;
            return true;
        }

        if (key == Key.Space)
        {
            name = "Space";
            vk = 0x20;
            return true;
        }

        return false;
    }

    public static bool IsModifierKey(Key key)
    {
        return key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;
    }
}
