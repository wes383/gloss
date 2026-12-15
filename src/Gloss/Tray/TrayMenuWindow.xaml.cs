using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Gloss.Interop;
using Gloss.Services;
using Gloss.UI;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Gloss.Tray;

public partial class TrayMenuWindow : Window
{
    private readonly Action _showInput;
    private readonly Action _showSettings;
    private readonly Action _exit;
    private NativeMethods.LowLevelMouseProc? _mouseProc;
    private IntPtr _mouseHook;
    private int _visibilityVersion;
    private int _motionVersion;
    private long _ignoreDeactivateUntil;

    public TrayMenuWindow(Action showInput, Action showSettings, Action exit)
    {
        InitializeComponent();
        _showInput = showInput;
        _showSettings = showSettings;
        _exit = exit;
        Deactivated += (_, _) =>
        {
            // Showing the menu can briefly bounce activation before ForceForeground settles it.
            if (Environment.TickCount64 < _ignoreDeactivateUntil)
            {
                return;
            }

            HideMenu();
        };
    }

    public void ShowAtCursor()
    {
        _visibilityVersion++;
        _ignoreDeactivateUntil = Environment.TickCount64 + 350;
        var animate = !IsVisible || Opacity < 1;
        var version = ++_motionVersion;

        if (animate)
        {
            Motion.PrepareWindowEnter(this, MenuRoot, offsetY: -4, scale: 0.94);
            MenuRoot.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        PositionAtCursor(
            animate ? MenuRoot.DesiredSize.Width : ActualWidth,
            animate ? MenuRoot.DesiredSize.Height : ActualHeight);

        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();
        PositionAtCursor(ActualWidth, ActualHeight);
        InstallOutsideClickHook();
        ForegroundHelper.ForceForeground(this);

        if (animate)
        {
            Motion.RevealWindow(this, MenuRoot, () => version == _motionVersion && IsVisible,
                offsetY: -4, scale: 0.94, durationMs: 180);
        }
    }

    private void PositionAtCursor(double widthDip, double heightDip)
    {
        var position = Forms.Cursor.Position;
        var screen = Forms.Screen.FromPoint(new Drawing.Point(position.X, position.Y));
        var dpi = VisualTreeHelper.GetDpi(this);
        var work = screen.WorkingArea;
        var workLeft = work.Left / dpi.DpiScaleX;
        var workTop = work.Top / dpi.DpiScaleY;
        var workRight = work.Right / dpi.DpiScaleX;
        var workBottom = work.Bottom / dpi.DpiScaleY;

        var left = position.X / dpi.DpiScaleX - 6;
        var top = position.Y / dpi.DpiScaleY - 6;
        if (left + widthDip > workRight - 4)
        {
            left = workRight - widthDip - 4;
        }

        if (top + heightDip > workBottom - 4)
        {
            top = workBottom - heightDip - 4;
        }

        Left = Math.Max(workLeft + 4, left);
        Top = Math.Max(workTop + 4, top);
    }

    public void ForceClose()
    {
        _motionVersion++;
        UninstallOutsideClickHook();
        Motion.Reset(MenuRoot);
        Close();
    }

    private void HideMenu()
    {
        _visibilityVersion++;
        var version = ++_motionVersion;
        UninstallOutsideClickHook();
        Motion.Reset(MenuRoot);
        Motion.HideCleared(this, MenuRoot, () => version == _motionVersion, Hide);
    }

    private void InstallOutsideClickHook()
    {
        if (_mouseHook != IntPtr.Zero)
        {
            return;
        }

        try
        {
            _mouseProc = MouseHookProc;
            _mouseHook = NativeMethods.SetWindowsHookEx(
                NativeMethods.WH_MOUSE_LL,
                _mouseProc,
                NativeMethods.GetModuleHandle(null),
                0);
            if (_mouseHook == IntPtr.Zero)
            {
                _mouseProc = null;
                LogService.Warn("Failed to install mouse hook for tray menu outside-click detection.");
            }
        }
        catch (Exception ex)
        {
            _mouseProc = null;
            _mouseHook = IntPtr.Zero;
            LogService.Warn("Failed to install mouse hook: " + ex.Message);
        }
    }

    private void UninstallOutsideClickHook()
    {
        if (_mouseHook == IntPtr.Zero)
        {
            return;
        }

        try
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
        }
        catch (Exception ex)
        {
            LogService.Warn("Failed to uninstall mouse hook: " + ex.Message);
        }

        _mouseHook = IntPtr.Zero;
        _mouseProc = null;
    }

    private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && IsVisible && IsPointerDown(wParam.ToInt32()) && IsCursorOutsideWindow())
        {
            var version = _visibilityVersion;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (version == _visibilityVersion)
                {
                    HideMenu();
                }
            }));
        }

        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private static bool IsPointerDown(int message)
    {
        return message == NativeMethods.WM_LBUTTONDOWN
            || message == NativeMethods.WM_RBUTTONDOWN
            || message == NativeMethods.WM_MBUTTONDOWN
            || message == NativeMethods.WM_XBUTTONDOWN;
    }

    private bool IsCursorOutsideWindow()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !NativeMethods.GetCursorPos(out var cursor) || !NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            return false;
        }

        return cursor.X < rect.Left || cursor.X >= rect.Right || cursor.Y < rect.Top || cursor.Y >= rect.Bottom;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideMenu();
        }
    }

    private void Input_Click(object sender, RoutedEventArgs e)
    {
        HideMenu();
        _showInput();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        HideMenu();
        _showSettings();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        HideMenu();
        _exit();
    }
}
