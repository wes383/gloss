using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows;
using System.Windows.Media;
using Gloss.Interop;
using Forms = System.Windows.Forms;
using MediaColor = System.Windows.Media.Color;
using DrawingColor = System.Drawing.Color;
using DrawingBrush = System.Drawing.SolidBrush;

namespace Gloss.Tray;

public sealed class TrayService : IDisposable
{
    private readonly Action _showInput;
    private readonly Action _showSettings;
    private readonly Action _exit;
    private Forms.NotifyIcon? _notifyIcon;
    private TrayMenuWindow? _menuWindow;
    private Icon? _icon;

    public TrayService(Action showInput, Action showSettings, Action exit)
    {
        _showInput = showInput;
        _showSettings = showSettings;
        _exit = exit;
    }

    public void Initialize()
    {
        _icon = LoadIcon();
        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "Gloss",
            Icon = _icon,
            Visible = true,
        };
        _notifyIcon.DoubleClick += (_, _) => _showInput();
        _notifyIcon.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Right)
            {
                ShowMenu();
            }
        };
    }

    public void ShowBalloon(string title, string text, bool warning = false)
    {
        try
        {
            _notifyIcon?.ShowBalloonTip(4000, title, text,
                warning ? Forms.ToolTipIcon.Warning : Forms.ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            LogService.Warn("Failed to show tray balloon: " + ex.Message);
        }
    }

    public void Dispose()
    {
        if (_notifyIcon != null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }

        _icon?.Dispose();
        _icon = null;

        try
        {
            _menuWindow?.ForceClose();
        }
        catch
        {
            // Ignore.
        }
    }

    private void ShowMenu()
    {
        if (_menuWindow == null)
        {
            _menuWindow = new TrayMenuWindow(_showInput, _showSettings, _exit);
        }

        _menuWindow.ShowAtCursor();
    }

    private static Icon LoadIcon()
    {
        try
        {
            return CreateDotIcon();
        }
        catch (Exception ex)
        {
            LogService.Warn("Failed to create tray icon: " + ex.Message);
            return SystemIcons.Application;
        }
    }

    /// <summary>Draws a solid accent-colored dot as the tray icon.</summary>
    private static Icon CreateDotIcon()
    {
        const int size = 32;
        const float inset = 5f;

        MediaColor accent = (Application.Current?.TryFindResource("AccentBrush") as SolidColorBrush)?.Color
                            ?? MediaColor.FromRgb(0x10, 0xB9, 0x81);

        using var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(DrawingColor.Transparent);
            using var brush = new DrawingBrush(DrawingColor.FromArgb(255, accent.R, accent.G, accent.B));
            g.FillEllipse(brush, inset, inset, size - inset * 2, size - inset * 2);
        }

        IntPtr hIcon = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }
}
