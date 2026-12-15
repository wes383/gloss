using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Gloss.Interop;

public static class KeyboardSender
{
    private static readonly ushort[] HotkeyModifiers =
    {
        NativeMethods.VK_CONTROL,
        NativeMethods.VK_MENU,
        NativeMethods.VK_SHIFT,
        NativeMethods.VK_LWIN,
        NativeMethods.VK_RWIN,
    };

    public static bool SendCtrlC()
    {
        // The hotkey is triggered while the user may still hold Ctrl/Alt/Shift, which would turn
        // the synthetic Ctrl+C into Ctrl+Alt+C (or similar) and break copy. Wait for release first.
        WaitForHotkeyRelease(700);

        // Make sure Alt/Shift/Win are not stuck down; Ctrl is managed by the synthetic sequence below.
        ReleaseModifiers(NativeMethods.VK_MENU, NativeMethods.VK_SHIFT, NativeMethods.VK_LWIN, NativeMethods.VK_RWIN);

        var size = Marshal.SizeOf<NativeMethods.INPUT>();
        var down = new[]
        {
            CreateKeyInput(NativeMethods.VK_CONTROL, 0),
            CreateKeyInput(NativeMethods.VK_C, 0),
        };
        var up = new[]
        {
            CreateKeyInput(NativeMethods.VK_C, NativeMethods.KEYEVENTF_KEYUP),
            CreateKeyInput(NativeMethods.VK_CONTROL, NativeMethods.KEYEVENTF_KEYUP),
        };

        var sentDown = NativeMethods.SendInput((uint)down.Length, down, size);
        Thread.Sleep(30);
        var sentUp = NativeMethods.SendInput((uint)up.Length, up, size);
        return sentDown == down.Length && sentUp == up.Length;
    }

    private static void WaitForHotkeyRelease(int timeoutMs)
    {
        var start = Environment.TickCount64;
        while (Environment.TickCount64 - start < timeoutMs)
        {
            if (!HotkeyModifiers.Any(IsKeyDown))
            {
                return;
            }

            Thread.Sleep(10);
        }
    }

    private static void ReleaseModifiers(params ushort[] virtualKeys)
    {
        foreach (var vk in virtualKeys)
        {
            if (IsKeyDown(vk))
            {
                var input = new[] { CreateKeyInput(vk, NativeMethods.KEYEVENTF_KEYUP) };
                NativeMethods.SendInput(1, input, Marshal.SizeOf<NativeMethods.INPUT>());
            }
        }
    }

    private static bool IsKeyDown(ushort virtualKey)
    {
        return (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }

    private static NativeMethods.INPUT CreateKeyInput(ushort virtualKey, uint flags)
    {
        return new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = virtualKey,
                    wScan = (ushort)NativeMethods.MapVirtualKey(virtualKey, 0),
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero,
                },
            },
        };
    }
}
