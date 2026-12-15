using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace SelectTranslate.Interop;

public sealed class HotkeyManager : IDisposable
{
    private const int HotkeyId = 0x5354;
    private readonly IntPtr _hwnd;
    private readonly HwndSource? _source;
    private bool _registered;

    public event Action? Pressed;

    public HotkeyManager(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
    }

    public bool Register(HotkeyGesture gesture, out int error)
    {
        Unregister();
        var modifiers = gesture.Modifiers | NativeMethods.MOD_NOREPEAT;
        if (NativeMethods.RegisterHotKey(_hwnd, HotkeyId, modifiers, (uint)gesture.VirtualKey))
        {
            _registered = true;
            error = 0;
            return true;
        }

        error = Marshal.GetLastWin32Error();
        return false;
    }

    public void Unregister()
    {
        if (_registered)
        {
            NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
            _registered = false;
        }
    }

    public void Dispose()
    {
        Unregister();
        _source?.RemoveHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke();
        }

        return IntPtr.Zero;
    }
}
