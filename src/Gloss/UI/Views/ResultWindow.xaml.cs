using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Gloss.Services;
using Gloss.UI.ViewModels;

namespace Gloss.UI.Views;

public partial class ResultWindow : Window
{
    private const double OriginalExpandedHeight = 180;

    private readonly ResultViewModel _viewModel;
    private bool _wasActive;
    private bool _allowClose;
    private int _motionVersion;
    private int _originalVersion;
    private long _ignoreDeactivateUntil;

    public Func<bool>? CloseOnDeactivateProvider { get; set; }

    public ResultWindow(ResultViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        SourceInitialized += (_, _) => ThemeManager.ApplyWindowChrome(this);
        Activated += (_, _) => _wasActive = true;
        Deactivated += (_, _) =>
        {
            // Showing the window can briefly bounce activation (the OS foreground lock or the hotkey's
            // owner reclaiming focus) before ForceForeground settles it. Do not hide during that window.
            if (Environment.TickCount64 < _ignoreDeactivateUntil)
            {
                return;
            }

            if (!_wasActive)
            {
                return;
            }

            _wasActive = false;
            if (CloseOnDeactivateProvider?.Invoke() ?? true)
            {
                HideWithCancel();
            }
        };
        PreviewKeyDown += OnPreviewKeyDown;
        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                HideWithCancel();
            }
        };
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public void ShowResult(double? anchorLeft = null, double? anchorTop = null)
    {
        _ignoreDeactivateUntil = Environment.TickCount64 + 350;
        var animate = !IsVisible || Opacity < 1;
        var version = ++_motionVersion;
        var hasAnchor = anchorLeft.HasValue && anchorTop.HasValue;
        if (animate)
        {
            Motion.PrepareWindowEnter(this, RootGrid);
        }

        if (!IsVisible)
        {
            // Pre-position using the measured content height so the first frame does not appear at a stale spot.
            RootGrid.Measure(new Size(Width, double.PositiveInfinity));
            if (hasAnchor)
            {
                ForegroundHelper.PositionAt(this, anchorLeft!.Value, anchorTop!.Value, Width, RootGrid.DesiredSize.Height);
            }
            else
            {
                ForegroundHelper.PositionNearCursor(this, Width, RootGrid.DesiredSize.Height);
            }

            Show();
        }

        UpdateLayout();
        if (hasAnchor)
        {
            ForegroundHelper.PositionAt(this, anchorLeft!.Value, anchorTop!.Value, ActualWidth, ActualHeight);
        }
        else
        {
            ForegroundHelper.PositionNearCursor(this, ActualWidth, ActualHeight);
        }

        ForegroundHelper.ForceForeground(this);

        if (animate)
        {
            Motion.RevealWindow(this, RootGrid, () => version == _motionVersion && IsVisible);
        }

        LogService.Info($"Result window shown: visible={IsVisible}, active={IsActive}, pos={Left:0},{Top:0}, size={ActualWidth:0}x{ActualHeight:0}.");
    }

    public void HideWithCancel()
    {
        LogService.Info("Result window hidden because it lost focus.");
        _viewModel.Cancel();
        _wasActive = false;
        HideImmediate();
    }

    private void HideAnimatedWithCancel()
    {
        _viewModel.Cancel();
        _wasActive = false;
        var version = ++_motionVersion;
        Motion.PlayExit(RootGrid, () =>
        {
            if (version == _motionVersion)
            {
                HideImmediate();
            }
        });
    }

    private void HideImmediate()
    {
        var version = ++_motionVersion;
        Motion.Reset(RootGrid);
        Motion.HideCleared(this, RootGrid, () => version == _motionVersion, Hide);
    }

    public void ForceClose()
    {
        _allowClose = true;
        _viewModel.Cancel();
        Motion.Reset(RootGrid);
        Close();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideAnimatedWithCancel();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ResultViewModel.IsOriginalExpanded))
        {
            AnimateOriginal(_viewModel.IsOriginalExpanded);
            return;
        }

        if (e.PropertyName != nameof(ResultViewModel.TranslatedText))
        {
            return;
        }

        if (string.IsNullOrEmpty(_viewModel.TranslatedText))
        {
            ContentScroll.ScrollToTop();
            return;
        }

        if (_viewModel.IsStreaming)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => ContentScroll.ScrollToEnd()));
        }
    }

    private void AnimateOriginal(bool expand)
    {
        _originalVersion++;

        if (!IsVisible)
        {
            SnapOriginal(expand);
            return;
        }

        if (expand)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            OriginalPanel.Visibility = Visibility.Visible;
            OriginalPanel.BeginAnimation(FrameworkElement.MaxHeightProperty,
                new DoubleAnimation(0, OriginalExpandedHeight, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            OriginalPanel.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            return;
        }

        var version = _originalVersion;
        var current = double.IsNaN(OriginalPanel.ActualHeight) ? 0 : Math.Max(0, OriginalPanel.ActualHeight);
        var shrink = new DoubleAnimation(current, 0, TimeSpan.FromMilliseconds(150))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
        };
        shrink.Completed += (_, _) =>
        {
            if (version == _originalVersion)
            {
                SnapOriginal(false);
            }
        };
        OriginalPanel.BeginAnimation(FrameworkElement.MaxHeightProperty, shrink);
        OriginalPanel.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(OriginalPanel.Opacity, 0, TimeSpan.FromMilliseconds(130)));
    }

    private void SnapOriginal(bool expand)
    {
        OriginalPanel.BeginAnimation(FrameworkElement.MaxHeightProperty, null);
        OriginalPanel.BeginAnimation(UIElement.OpacityProperty, null);
        OriginalPanel.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
        OriginalPanel.MaxHeight = expand ? OriginalExpandedHeight : 0;
        OriginalPanel.Opacity = expand ? 1 : 0;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        HideAnimatedWithCancel();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // DragMove can throw if the button was released already.
            }
        }
    }

    private enum WordKind
    {
        Word,
        Cjk,
        Space,
        Symbol,
    }

    // WPF plain TextBox has no triple-click paragraph selection, and the window root's drag handler
    // can absorb multi-clicks; implement both explicitly on the read-only result text.
    private void TranslatedBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox box || e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            if (SelectWordAt(box, e.GetPosition(box)))
            {
                e.Handled = true;
            }
        }
        else if (e.ClickCount == 3)
        {
            if (SelectParagraphAt(box, e.GetPosition(box)))
            {
                e.Handled = true;
            }
        }
    }

    private static bool SelectWordAt(TextBox box, Point point)
    {
        var text = box.Text;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var index = box.GetCharacterIndexFromPoint(point, true);
        if (index < 0 || index >= text.Length || text[index] is '\r' or '\n')
        {
            return false;
        }

        index = AlignToCodePoint(text, index);
        var kind = Classify(text, index);
        if (kind == WordKind.Symbol && IsApostropheBetweenWords(text, index))
        {
            kind = WordKind.Word;
        }

        var start = index;
        var end = StepForward(text, index);
        while (start > 0)
        {
            var previous = StepBack(text, start);
            if (!BelongsToKind(text, previous, kind))
            {
                break;
            }

            start = previous;
        }

        while (end < text.Length)
        {
            var next = AlignToCodePoint(text, end);
            if (!BelongsToKind(text, next, kind))
            {
                break;
            }

            end = StepForward(text, next);
        }

        box.Focus();
        box.Select(start, end - start);
        return true;
    }

    private static bool SelectParagraphAt(TextBox box, Point point)
    {
        var text = box.Text;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var index = box.GetCharacterIndexFromPoint(point, true);
        if (index < 0)
        {
            return false;
        }

        index = Math.Min(index, text.Length - 1);
        var start = index;
        while (start > 0 && text[start - 1] != '\n' && text[start - 1] != '\r')
        {
            start--;
        }

        var end = index;
        while (end < text.Length && text[end] != '\n' && text[end] != '\r')
        {
            end++;
        }

        if (start == end)
        {
            return false;
        }

        box.Focus();
        box.Select(start, end - start);
        return true;
    }

    private static bool BelongsToKind(string text, int index, WordKind kind)
    {
        var candidate = Classify(text, index);
        if (candidate == kind)
        {
            // Do not let a double-click on a space swallow line breaks and indentation.
            return kind != WordKind.Space || text[index] is not ('\r' or '\n');
        }

        return kind == WordKind.Word && IsApostropheBetweenWords(text, index);
    }

    private static int CodePointAt(string text, int index)
    {
        return index + 1 < text.Length && char.IsSurrogatePair(text[index], text[index + 1])
            ? char.ConvertToUtf32(text[index], text[index + 1])
            : text[index];
    }

    private static bool IsApostropheBetweenWords(string text, int index)
    {
        var codePoint = CodePointAt(text, index);
        if (codePoint != '\'' && codePoint != 0x2019)
        {
            return false;
        }

        if (index == 0)
        {
            return false;
        }

        var previous = StepBack(text, index);
        var next = StepForward(text, index);
        return next < text.Length
            && Classify(text, previous) == WordKind.Word
            && Classify(text, AlignToCodePoint(text, next)) == WordKind.Word;
    }

    private static WordKind Classify(string text, int index)
    {
        var codePoint = CodePointAt(text, index);
        if (IsCjk(codePoint))
        {
            return WordKind.Cjk;
        }

        if (char.IsWhiteSpace(text, index))
        {
            return WordKind.Space;
        }

        return char.IsLetterOrDigit(text, index) || codePoint == '_' ? WordKind.Word : WordKind.Symbol;
    }

    private static bool IsCjk(int codePoint) => codePoint switch
    {
        >= 0x3040 and <= 0x30FF => true,    // Hiragana and katakana
        >= 0x3400 and <= 0x4DBF => true,    // CJK Extension A
        >= 0x4E00 and <= 0x9FFF => true,    // CJK Unified Ideographs
        >= 0xAC00 and <= 0xD7AF => true,    // Hangul syllables
        >= 0xF900 and <= 0xFAFF => true,    // CJK Compatibility Ideographs
        >= 0x20000 and <= 0x2FA1F => true,  // CJK Extensions B-F and compatibility supplement
        _ => codePoint == 0x3005,           // Ideographic iteration mark (々)
    };

    private static int AlignToCodePoint(string text, int index)
    {
        return index > 0 && char.IsLowSurrogate(text[index]) && char.IsHighSurrogate(text[index - 1])
            ? index - 1
            : index;
    }

    private static int StepBack(string text, int index)
    {
        return index >= 2 && char.IsSurrogatePair(text[index - 2], text[index - 1]) ? index - 2 : index - 1;
    }

    private static int StepForward(string text, int index)
    {
        return index + 1 < text.Length && char.IsSurrogatePair(text[index], text[index + 1]) ? index + 2 : index + 1;
    }
}
