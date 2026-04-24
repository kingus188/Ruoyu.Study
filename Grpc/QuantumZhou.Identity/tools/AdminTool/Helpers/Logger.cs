using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace AdminTool.Helpers;

public static class Logger
{
    private static readonly object _lock = new object();
    private static readonly string[] _logFilePaths;
    private static bool _initialized;

    static Logger()
    {
        var paths = new System.Collections.Generic.List<string>();

        var appDir = AppContext.BaseDirectory;
        if (!string.IsNullOrEmpty(appDir) && Directory.Exists(appDir))
        {
            var appLogDir = Path.Combine(appDir, "logs");
            try
            {
                Directory.CreateDirectory(appLogDir);
                var today = DateTime.Now.ToString("yyyyMMdd");
                paths.Add(Path.Combine(appLogDir, $"admin-tool-{today}.log"));
                Debug.WriteLine($"[Logger] App log path: {paths[paths.Count - 1]}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Logger] Failed to create app log dir: {ex.Message}");
            }
        }

        try
        {
            var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var logDir = Path.Combine(appDataPath, "AdminTool", "logs");
            Directory.CreateDirectory(logDir);
            var today = DateTime.Now.ToString("yyyyMMdd");
            paths.Add(Path.Combine(logDir, $"admin-tool-{today}.log"));
            Debug.WriteLine($"[Logger] AppData log path: {paths[paths.Count - 1]}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Logger] Failed to create AppData log dir: {ex.Message}");
        }

        _logFilePaths = paths.ToArray();
        _initialized = true;
        WriteLog("INFO", $"Logger initialized with {paths.Count} paths: {string.Join(", ", paths)}");
        Debug.WriteLine("[Logger] Initialized successfully");
    }

    public static void Info(string message)
    {
        WriteLog("INFO", message);
    }

    public static void Error(string message, Exception? ex = null)
    {
        var exMessage = ex != null ? $" Exception: {ex.GetType().FullName}: {ex.Message}\nStackTrace: {ex.StackTrace}" : "";
        WriteLog("ERROR", message + exMessage);
    }

    public static void Warn(string message)
    {
        WriteLog("WARN", message);
    }

    private static void WriteLog(string level, string message)
    {
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
        var logLine = $"[{timestamp}] [{level}] {message}";

        Debug.WriteLine(logLine);
        Console.WriteLine(logLine);

        if (!_initialized || _logFilePaths.Length == 0)
        {
            Debug.WriteLine($"[Logger] WARNING: Logger not initialized or no paths configured. Message: {logLine}");
            return;
        }

        lock (_lock)
        {
            foreach (var logFilePath in _logFilePaths)
            {
                try
                {
                    File.AppendAllText(logFilePath, logLine + Environment.NewLine);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[Logger] Failed to write to {logFilePath}: {ex.GetType().Name}: {ex.Message}");
                }
            }
        }
    }
}
