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
    // Fast path for a warm UIA query; keeps clipboard fallback responsive.
    private static readonly TimeSpan UiaFastTimeout = TimeSpan.FromMilliseconds(280);

    // A cold UIA query (notably a browser enabling accessibility for the first time) can take well over a
    // second and block the target app's UI thread. Wait for it before injecting Ctrl+C, otherwise the copy
    // is queued behind the blocked UI thread and times out.
    private static readonly TimeSpan UiaHardTimeout = TimeSpan.FromMilliseconds(1200);

    private static readonly TimeSpan ClipboardWarmTimeout = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan ClipboardBlockedTimeout = TimeSpan.FromMilliseconds(1800);

    public TextCaptureService()
    {
        // Warm up the UI Automation client in the background so the first hotkey does not pay the cold-start
        // cost of loading UIAutomationClient and initializing COM.
        _ = Task.Run(WarmUpUia);
    }

    private static void WarmUpUia()
    {
        try
        {
            _ = AutomationElement.RootElement;
            _ = AutomationElement.FocusedElement;
        }
        catch
        {
            // Warm-up is best effort.
        }
    }

    public async Task<CaptureResult?> CaptureAsync(CancellationToken ct = default)
    {
        var stopwatch = Stopwatch.StartNew();

        var uiaTask = Task.Run(ReadSelectionFromFocusedElement, ct);
        var fast = await Task.WhenAny(uiaTask, Task.Delay(UiaFastTimeout, ct)).ConfigureAwait(true);
        var uiaPending = false;

        if (fast == uiaTask)
        {
            var text = await SafeUiaResultAsync(uiaTask).ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(text))
            {
                LogService.Info($"Capture succeeded via UIA ({text.Length} chars) in {stopwatch.ElapsedMilliseconds} ms.");
                return new CaptureResult(text.Trim(), CaptureSource.Uia);
            }
        }
        else
        {
            // Let a slow UIA call finish before sending Ctrl+C so the target's UI thread is free to process it.
            var remaining = UiaHardTimeout - UiaFastTimeout;
            var finished = await Task.WhenAny(uiaTask, Task.Delay(remaining, ct)).ConfigureAwait(true);
            if (finished == uiaTask)
            {
                var text = await SafeUiaResultAsync(uiaTask).ConfigureAwait(true);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    LogService.Info($"Capture succeeded via UIA after {stopwatch.ElapsedMilliseconds} ms ({text.Length} chars).");
                    return new CaptureResult(text.Trim(), CaptureSource.Uia);
                }
            }
            else
            {
                uiaPending = true;
                LogService.Info($"UIA still pending after {stopwatch.ElapsedMilliseconds} ms; trying clipboard fallback.");
            }
        }

        var clipboardTimeout = uiaPending ? ClipboardBlockedTimeout : ClipboardWarmTimeout;
        var clipboardText = await TryCaptureViaClipboardAsync(clipboardTimeout, ct).ConfigureAwait(true);
        if (!string.IsNullOrWhiteSpace(clipboardText))
        {
            LogService.Info($"Capture succeeded via clipboard fallback ({clipboardText.Length} chars) in {stopwatch.ElapsedMilliseconds} ms.");
            return new CaptureResult(clipboardText.Trim(), CaptureSource.Clipboard);
        }

        LogService.Info($"Capture found no selected text after {stopwatch.ElapsedMilliseconds} ms.");
        return null;
    }

    private static async Task<string?> SafeUiaResultAsync(Task<string?> task)
    {
        try
        {
            return await task.ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return null;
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

    private static async Task<string?> TryCaptureViaClipboardAsync(TimeSpan timeout, CancellationToken ct)
    {
        var beforeSequence = NativeMethods.GetClipboardSequenceNumber();
        var snapshot = ClipboardHelper.Snapshot();

        if (!KeyboardSender.SendCtrlC())
        {
            LogService.Warn("Clipboard fallback: failed to inject Ctrl+C (the foreground app may be elevated).");
            return null;
        }

        // Keep polling until text shows up: a browser may update the clipboard in several steps (or a
        // queued copy may land a bit late while the target app is still finishing UI Automation work).
        var stopwatch = Stopwatch.StartNew();
        var sawChange = false;
        string? text = null;

        while (stopwatch.Elapsed < timeout)
        {
            ct.ThrowIfCancellationRequested();

            if (NativeMethods.GetClipboardSequenceNumber() != beforeSequence)
            {
                sawChange = true;
                text = ClipboardHelper.TryReadText();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    break;
                }
            }

            await Task.Delay(sawChange ? 25 : 12, ct).ConfigureAwait(true);
        }

        var readSequence = NativeMethods.GetClipboardSequenceNumber();
        if (readSequence == beforeSequence)
        {
            LogService.Info($"Clipboard fallback: clipboard did not change within {timeout.TotalMilliseconds:0} ms.");
        }
        else if (string.IsNullOrWhiteSpace(text))
        {
            LogService.Info($"Clipboard fallback: clipboard changed but contained no text within {timeout.TotalMilliseconds:0} ms.");
        }

        // Restore the snapshot only if the clipboard was not changed again while we were reading it.
        if (snapshot != null && readSequence != beforeSequence)
        {
            await Task.Delay(30, ct).ConfigureAwait(true);
            if (NativeMethods.GetClipboardSequenceNumber() == readSequence
                && !ClipboardHelper.SetDataObjectWithRetry(snapshot))
            {
                LogService.Warn("Failed to restore clipboard snapshot.");
            }
        }

        return text;
    }
}
