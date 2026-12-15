using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SelectTranslate.Services;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace SelectTranslate.Tray;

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
        Deactivated += (_, _) => Hide();
    }

    public void ShowAtCursor()
    {
        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();

        var position = Forms.Cursor.Position;
        var screen = Forms.Screen.FromPoint(position);
        var dpi = VisualTreeHelper.GetDpi(this);
        var work = screen.WorkingArea;
        var workLeft = work.Left / dpi.DpiScaleX;
        var workTop = work.Top / dpi.DpiScaleY;
        var workRight = work.Right / dpi.DpiScaleX;
        var workBottom = work.Bottom / dpi.DpiScaleY;

        var left = position.X / dpi.DpiScaleX - 6;
        var top = position.Y / dpi.DpiScaleY - 6;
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
    }

    public void ForceClose()
    {
        Close();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Hide();
        }
    }

    private void Input_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _showInput();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _showSettings();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _exit();
    }
}
