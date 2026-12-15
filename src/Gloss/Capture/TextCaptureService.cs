using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Gloss.Interop;

namespace Gloss.Capture;

public enum CaptureSource
{
    None,
    Uia,
    Clipboard,
}

public sealed record CaptureResult(string Text, CaptureSource Source);

public sealed class TextCaptureService
{
    private static readonly TimeSpan UiaTimeout = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan ClipboardTimeout = TimeSpan.FromMilliseconds(350);

    private readonly ClipboardMonitor _clipboardMonitor;

    public TextCaptureService(ClipboardMonitor clipboardMonitor)
    {
        _clipboardMonitor = clipboardMonitor;
    }

    public async Task<CaptureResult?> CaptureAsync(CancellationToken ct = default)
    {
        var uiaText = await TryCaptureViaUiaAsync(ct).ConfigureAwait(true);
        if (!string.IsNullOrWhiteSpace(uiaText))
        {
            LogService.Info($"Capture succeeded via UIA ({uiaText.Length} chars).");
            return new CaptureResult(uiaText.Trim(), CaptureSource.Uia);
        }

        var clipboardText = await TryCaptureViaClipboardAsync(ct).ConfigureAwait(true);
        if (!string.IsNullOrWhiteSpace(clipboardText))
        {
            LogService.Info($"Capture succeeded via clipboard fallback ({clipboardText.Length} chars).");
            return new CaptureResult(clipboardText.Trim(), CaptureSource.Clipboard);
        }

        LogService.Info("Capture found no selected text.");
        return null;
    }

    private static async Task<string?> TryCaptureViaUiaAsync(CancellationToken ct)
    {
        var task = Task.Run(() => ReadSelectionFromFocusedElement(), ct);
        var completed = await Task.WhenAny(task, Task.Delay(UiaTimeout, ct)).ConfigureAwait(true);
        if (completed != task)
        {
            // UIA call is stuck on a slow target app; abandon it and fall back.
            return null;
        }

        try
        {
            return await task.ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            LogService.Warn("UIA capture threw: " + ex.Message);
            return null;
        }
    }

    private static string? ReadSelectionFromFocusedElement()
    {
        try
        {
            var focused = AutomationElement.FocusedElement;
            if (focused == null)
            {
                LogService.Info("UIA: no focused element.");
                return null;
            }

            if (focused.Current.IsPassword)
            {
                LogService.Info("UIA: focused element is a password field.");
                return null;
            }

            if (!focused.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject) || patternObject is not TextPattern textPattern)
            {
                LogService.Info("UIA: focused element does not support TextPattern.");
                return null;
            }

            var ranges = textPattern.GetSelection();
            if (ranges == null || ranges.Length == 0)
            {
                LogService.Info("UIA: selection is empty.");
                return null;
            }

            var builder = new StringBuilder();
            foreach (var range in ranges)
            {
                try
                {
                    var text = range.GetText(-1);
                    if (!string.IsNullOrEmpty(text))
                    {
                        builder.Append(text);
                    }
                }
                catch
                {
                    // Ignore individual range failures.
                }
            }

            return builder.ToString();
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or COMException or InvalidOperationException or UnauthorizedAccessException or ArgumentException or TimeoutException)
        {
            return null;
        }
        catch (Exception ex)
        {
            LogService.Warn("Unexpected UIA error: " + ex.Message);
            return null;
        }
    }

    private async Task<string?> TryCaptureViaClipboardAsync(CancellationToken ct)
    {
        var beforeSequence = NativeMethods.GetClipboardSequenceNumber();
        var snapshot = ClipboardHelper.Snapshot();

        var updated = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnClipboardUpdated()
        {
            if (NativeMethods.GetClipboardSequenceNumber() != beforeSequence)
            {
                updated.TrySetResult(true);
            }
        }

        _clipboardMonitor.ClipboardUpdated += OnClipboardUpdated;
        try
        {
            KeyboardSender.SendCtrlC();

            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed < ClipboardTimeout)
            {
                if (NativeMethods.GetClipboardSequenceNumber() != beforeSequence)
                {
                    break;
                }

                if (updated.Task.IsCompleted)
                {
                    break;
                }

                await Task.WhenAny(updated.Task, Task.Delay(15, ct)).ConfigureAwait(true);
            }

            var afterSequence = NativeMethods.GetClipboardSequenceNumber();
            if (afterSequence == beforeSequence)
            {
                // Nothing was copied (no selection, or the app ignored Ctrl+C).
                LogService.Info("Clipboard fallback: clipboard sequence did not change.");
                return null;
            }

            var text = ClipboardHelper.GetTextWithRetry();
            if (string.IsNullOrWhiteSpace(text))
            {
                LogService.Info("Clipboard fallback: copied content has no text.");
            }
            var readSequence = NativeMethods.GetClipboardSequenceNumber();

            // Restore the snapshot only if the clipboard was not changed again while we were reading it.
            if (snapshot != null && NativeMethods.GetClipboardSequenceNumber() == readSequence)
            {
                if (!ClipboardHelper.SetDataObjectWithRetry(snapshot))
                {
                    LogService.Warn("Failed to restore clipboard snapshot.");
                }
            }

            return text;
        }
        finally
        {
            _clipboardMonitor.ClipboardUpdated -= OnClipboardUpdated;
        }
    }
}
