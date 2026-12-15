using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using Gloss.Interop;

namespace Gloss.Services;

public static class ForegroundHelper
{
    /// <summary>
    /// Works around the Windows foreground lock so a background process can bring its window to front.
    /// </summary>
    public static void ForceForeground(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            var foreground = NativeMethods.GetForegroundWindow();
            var foregroundThread = NativeMethods.GetWindowThreadProcessId(foreground, out _);
            var currentThread = NativeMethods.GetCurrentThreadId();
            var attached = false;
            if (foregroundThread != 0 && foregroundThread != currentThread)
            {
                attached = NativeMethods.AttachThreadInput(currentThread, foregroundThread, true);
            }

            try
            {
                NativeMethods.BringWindowToTop(hwnd);
                NativeMethods.SetForegroundWindow(hwnd);
            }
            finally
            {
                if (attached)
                {
                    NativeMethods.AttachThreadInput(currentThread, foregroundThread, false);
                }
            }

            window.Activate();
            if (!window.IsActive)
            {
                NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
                window.Activate();
            }
        }
        catch (Exception ex)
        {
            LogService.Warn("ForceForeground failed: " + ex.Message);
        }
    }

    /// <summary>Positions the window near the mouse cursor, clamped to the working area of the cursor's monitor.</summary>
    public static void PositionNearCursor(Window window, double widthDip, double heightDip, double gapDip = 14)
    {
        if (!NativeMethods.GetCursorPos(out var cursor))
        {
            return;
        }

        var screen = Forms.Screen.FromPoint(new Drawing.Point(cursor.X, cursor.Y));
        var dpi = VisualTreeHelper.GetDpi(window);
        var scaleX = dpi.DpiScaleX;
        var scaleY = dpi.DpiScaleY;

        var work = screen.WorkingArea;
        var workLeft = work.Left / scaleX;
        var workTop = work.Top / scaleY;
        var workRight = work.Right / scaleX;
        var workBottom = work.Bottom / scaleY;

        var left = cursor.X / scaleX + gapDip;
        var top = cursor.Y / scaleY + gapDip;
        var maxLeft = workRight - widthDip - 8;
        var maxTop = workBottom - heightDip - 8;

        if (maxLeft < workLeft + 8)
        {
            maxLeft = workLeft + 8;
        }

        if (maxTop < workTop + 8)
        {
            maxTop = workTop + 8;
        }

        window.Left = Math.Max(workLeft + 8, Math.Min(left, maxLeft));
        window.Top = Math.Max(workTop + 8, Math.Min(top, maxTop));
    }

    /// <summary>Positions the window at the given DIP coordinates, clamped to the working area of the monitor they fall on.</summary>
    public static void PositionAt(Window window, double leftDip, double topDip, double widthDip, double heightDip)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        var screen = Forms.Screen.FromPoint(new Drawing.Point(
            (int)Math.Round(leftDip * dpi.DpiScaleX),
            (int)Math.Round(topDip * dpi.DpiScaleY)));
        var work = screen.WorkingArea;
        var workLeft = work.Left / dpi.DpiScaleX;
        var workTop = work.Top / dpi.DpiScaleY;
        var workRight = work.Right / dpi.DpiScaleX;
        var workBottom = work.Bottom / dpi.DpiScaleY;

        var maxLeft = Math.Max(workLeft + 8, workRight - widthDip - 8);
        var maxTop = Math.Max(workTop + 8, workBottom - heightDip - 8);
        window.Left = Math.Max(workLeft + 8, Math.Min(leftDip, maxLeft));
        window.Top = Math.Max(workTop + 8, Math.Min(topDip, maxTop));
    }

    /// <summary>Centers the window on the working area of the monitor that currently contains the mouse cursor.</summary>
    public static void CenterOnCursorScreen(Window window, double widthDip, double heightDip)
    {
        if (!NativeMethods.GetCursorPos(out var cursor))
        {
            return;
        }

        var screen = Forms.Screen.FromPoint(new Drawing.Point(cursor.X, cursor.Y));
        var dpi = VisualTreeHelper.GetDpi(window);
        var work = screen.WorkingArea;

        var workLeft = work.Left / dpi.DpiScaleX;
        var workTop = work.Top / dpi.DpiScaleY;
        var workWidth = work.Width / dpi.DpiScaleX;
        var workHeight = work.Height / dpi.DpiScaleY;

        window.Left = workLeft + Math.Max(0, (workWidth - widthDip) / 2);
        window.Top = workTop + Math.Max(0, (workHeight - heightDip) / 2);
    }
}
