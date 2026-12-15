using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace SelectTranslate.Interop;

public static class ClipboardHelper
{
    private const int RetryCount = 6;
    private const int RetryDelayMs = 20;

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
