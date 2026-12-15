using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace Gloss.Interop;

public static class ClipboardHelper
{
    private const int RetryCount = 6;
    private const int RetryDelayMs = 20;

    /// <summary>
    /// Reads Unicode text from the clipboard once without long retries. Uses the raw Win32 clipboard first
    /// (fast, no OLE marshaling) and falls back to the WPF clipboard for less common formats.
    /// </summary>
    public static string? TryReadText()
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (NativeMethods.OpenClipboard(IntPtr.Zero))
            {
                try
                {
                    if (NativeMethods.IsClipboardFormatAvailable(NativeMethods.CF_UNICODETEXT))
                    {
                        var handle = NativeMethods.GetClipboardData(NativeMethods.CF_UNICODETEXT);
                        if (handle != IntPtr.Zero)
                        {
                            var pointer = NativeMethods.GlobalLock(handle);
                            if (pointer != IntPtr.Zero)
                            {
                                try
                                {
                                    var raw = Marshal.PtrToStringUni(pointer);
                                    if (!string.IsNullOrEmpty(raw))
                                    {
                                        return raw;
                                    }
                                }
                                finally
                                {
                                    NativeMethods.GlobalUnlock(handle);
                                }
                            }
                        }
                    }
                }
                finally
                {
                    NativeMethods.CloseClipboard();
                }

                break;
            }

            Thread.Sleep(10);
        }

        try
        {
            return Clipboard.ContainsText() ? Clipboard.GetText() : null;
        }
        catch (COMException)
        {
            return null;
        }
        catch (ExternalException)
        {
            return null;
        }
    }

    public static string? GetTextWithRetry(int attempts = RetryCount)
    {
        for (var i = 0; i < attempts; i++)
        {
            try
            {
                return Clipboard.ContainsText() ? Clipboard.GetText() : null;
            }
            catch (COMException)
            {
                Thread.Sleep(RetryDelayMs);
            }
            catch (ExternalException)
            {
                Thread.Sleep(RetryDelayMs);
            }
        }

        return null;
    }

    public static bool SetTextWithRetry(string text, int attempts = RetryCount)
    {
        for (var i = 0; i < attempts; i++)
        {
            try
            {
                Clipboard.SetDataObject(text, true);
                return true;
            }
            catch (COMException)
            {
                Thread.Sleep(RetryDelayMs);
            }
            catch (ExternalException)
            {
                Thread.Sleep(RetryDelayMs);
            }
        }

        return false;
    }

    public static bool SetDataObjectWithRetry(IDataObject data, int attempts = RetryCount)
    {
        for (var i = 0; i < attempts; i++)
        {
            try
            {
                Clipboard.SetDataObject(data, true);
                return true;
            }
            catch (COMException)
            {
                Thread.Sleep(RetryDelayMs);
            }
            catch (ExternalException)
            {
                Thread.Sleep(RetryDelayMs);
            }
        }

        return false;
    }

    /// <summary>
    /// Takes a best-effort snapshot of the current clipboard contents. Must be called on an STA thread.
    /// </summary>
    public static IDataObject? Snapshot(int attempts = RetryCount)
    {
        for (var i = 0; i < attempts; i++)
        {
            try
            {
                var source = Clipboard.GetDataObject();
                if (source == null)
                {
                    return null;
                }

                var copy = new DataObject();
                foreach (var format in source.GetFormats(false))
                {
                    try
                    {
                        var data = source.GetData(format, false);
                        if (data != null)
                        {
                            copy.SetData(format, data);
                        }
                    }
                    catch
                    {
                        // Some formats (e.g. COM-backed ones) cannot be copied; skip them.
                    }
                }

                foreach (var textFormat in new[] { DataFormats.UnicodeText, DataFormats.Text })
                {
                    try
                    {
                        if (source.GetDataPresent(textFormat, false))
                        {
                            var text = source.GetData(textFormat, false);
                            if (text != null)
                            {
                                copy.SetData(textFormat, text);
                            }
                        }
                    }
                    catch
                    {
                        // Ignore individual format failures.
                    }
                }

                return copy;
            }
            catch (COMException)
            {
                Thread.Sleep(RetryDelayMs);
            }
            catch (ExternalException)
            {
                Thread.Sleep(RetryDelayMs);
            }
        }

        return null;
    }
}
