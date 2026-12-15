using System;
using System.IO;
using System.Text;

namespace SelectTranslate;

public static class LogService
{
    private static readonly object Gate = new();
    private static string _directory = "";

    public static string LogDirectory
    {
        get
        {
            EnsureInitialized();
            return _directory;
        }
    }

    public static void Initialize()
    {
        EnsureInitialized();
    }

    private static void EnsureInitialized()
    {
        if (_directory.Length > 0)
        {
            return;
        }

        try
        {
            _directory = Path.Combine(Config.ConfigService.LocalDataDirectory, "logs");
            Directory.CreateDirectory(_directory);
            Cleanup();
        }
        catch
        {
            _directory = Path.Combine(Path.GetTempPath(), "SelectTranslate", "logs");
            try
            {
                Directory.CreateDirectory(_directory);
            }
            catch
            {
                // Logging must never crash the app.
            }
        }
    }

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message) => Write("WARN", message, null);

    public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        try
        {
            EnsureInitialized();
            lock (Gate)
            {
                var path = Path.Combine(_directory, $"app-{DateTime.Now:yyyyMMdd}.log");
                var line = $"{DateTime.Now:HH:mm:ss.fff} [{level}] {message}";
                if (exception != null)
                {
                    line += Environment.NewLine + exception;
                }

                File.AppendAllText(path, line + Environment.NewLine, new UTF8Encoding(false));
            }
        }
        catch
        {
            // Swallow logging failures.
        }
    }

    private static void Cleanup()
    {
        try
        {
            foreach (var file in Directory.GetFiles(_directory, "app-*.log"))
            {
                if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-7))
                {
                    File.Delete(file);
                }
            }
        }
        catch
        {
            // Ignore cleanup failures.
        }
    }
}
