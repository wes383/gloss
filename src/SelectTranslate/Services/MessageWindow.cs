using System;
using System.Windows;
using System.Windows.Interop;

namespace SelectTranslate.Services;

/// <summary>
/// Tiny invisible top-level window used as the message sink for global hotkeys and clipboard notifications.
/// </summary>
public sealed class MessageWindow : Window
{
    public IntPtr Handle { get; private set; }

    public MessageWindow()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Width = 1;
        Height = 1;
        Left = -32000;
        Top = -32000;
        Opacity = 0;
        Focusable = false;
        IsHitTestVisible = false;
        Show();
        Handle = new WindowInteropHelper(this).Handle;
    }
}
