using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace SelectTranslate.Interop;

public static class KeyboardSender
{
    public static bool SendCtrlC()
    {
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
                    wScan = 0,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero,
                },
            },
        };
    }
}
