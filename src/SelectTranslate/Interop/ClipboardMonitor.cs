using System;
using System.Windows.Interop;

namespace SelectTranslate.Interop;

public sealed class ClipboardMonitor : IDisposable
{
    private readonly IntPtr _hwnd;
    private readonly HwndSource? _source;
    private bool _listening;

    public event Action? ClipboardUpdated;

    public ClipboardMonitor(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
        _listening = NativeMethods.AddClipboardFormatListener(hwnd);
        if (!_listening)
        {
            LogService.Warn("AddClipboardFormatListener failed; capture fallback will poll the clipboard sequence number.");
        }
    }

    public void Dispose()
    {
        if (_listening)
        {
            NativeMethods.RemoveClipboardFormatListener(_hwnd);
            _listening = false;
        }

        _source?.RemoveHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_CLIPBOARDUPDATE)
        {
            ClipboardUpdated?.Invoke();
        }

        return IntPtr.Zero;
    }
}
