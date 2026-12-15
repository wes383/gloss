using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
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

    public TrayMenuWindow(Action showInput, Action showSettings, Action exit)
    {
        InitializeComponent();
        _showInput = showInput;
        _showSettings = showSettings;
        _exit = exit;
        Deactivated += (_, _) => HideMenu();
    }

    public void ShowAtCursor()
    {
        var animate = !IsVisible;
        if (animate)
        {
            Motion.PrepareEnter(MenuRoot, offsetY: -4, scale: 0.94);
        }

        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();

        var position = Forms.Cursor.Position;
        var screen = Forms.Screen.FromPoint(new Drawing.Point(position.X, position.Y));
        var dpi = VisualTreeHelper.GetDpi(this);
        var work = screen.WorkingArea;
        var workLeft = work.Left / dpi.DpiScaleX;
        var workTop = work.Top / dpi.DpiScaleY;
        var workRight = work.Right / dpi.DpiScaleX;
        var workBottom = work.Bottom / dpi.DpiScaleY;

        var left = position.X / dpi.DpiScaleX - 10;
        var top = position.Y / dpi.DpiScaleY - 10;
        if (left + ActualWidth > workRight - 4)
        {
            left = workRight - ActualWidth - 4;
        }

        if (top + ActualHeight > workBottom - 4)
        {
            top = workBottom - ActualHeight - 4;
        }

        Left = Math.Max(workLeft + 4, left);
        Top = Math.Max(workTop + 4, top);

        ForegroundHelper.ForceForeground(this);

        if (animate)
        {
            Motion.PlayEnter(MenuRoot, offsetY: -4, scale: 0.94, durationMs: 180);
        }
    }

    public void ForceClose()
    {
        Motion.Reset(MenuRoot);
        Close();
    }

    private void HideMenu()
    {
        Motion.Reset(MenuRoot);
        Hide();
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
