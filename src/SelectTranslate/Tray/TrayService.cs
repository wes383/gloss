using System;
using System.Drawing;
using System.Windows;
using Forms = System.Windows.Forms;

namespace SelectTranslate.Tray;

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
            Text = "SelectTranslate",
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
            var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"))?.Stream;
            if (stream != null)
            {
                using (stream)
                {
                    return new Icon(stream);
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Warn("Failed to load app icon: " + ex.Message);
        }

        return SystemIcons.Application;
    }
}
