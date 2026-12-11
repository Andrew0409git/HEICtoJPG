using System;
using System.IO;
using System.Text;

namespace Heic2Jpg;

/// <summary>
/// Журнал приложения: error.log рядом с исполняемым файлом.
/// Все методы безопасны — сбой записи лога (нет прав, диск недоступен)
/// никогда не роняет конвертацию. Потокобезопасно.
/// </summary>
public static class Logger
{
    private const string FileName = "error.log";

    private static readonly object Gate = new();
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static string? _cachedLogPath;

    /// <summary>Каталог лога; null = папка exe. После смены вызвать ResetPathCache().</summary>
    public static string? LogDirectoryOverride { get; set; }

    /// <summary>Сбрасывает кэш пути error.log (например, после смены LogDirectoryOverride).</summary>
    public static void ResetPathCache()
    {
        lock (Gate) _cachedLogPath = null;
    }

    /// <summary>Метка старта процесса: режим, ОС, .NET и путь к exe — для диагностики.</summary>
    public static void LogStartup(string mode)
    {
        Info($"=== старт: {mode} | {Environment.OSVersion.VersionString} | " +
             $".NET {Environment.Version} | x64:{Environment.Is64BitProcess} | " +
             $"exe=\"{Environment.ProcessPath}\"");
    }

    public static void Info(string message)  => Write("INFO ", message);
    public static void Warn(string message)  => Write("WARN ", message);
    public static void Error(string message) => Write("ERROR", message);

    /// <summary>Ошибка с исключением: тип, сообщение и стек попадают в журнал.</summary>
    public static void Error(string message, Exception? ex)
    {
        Write("ERROR", message);
        if (ex == null) return;
        Write("ERROR", $"   {ex.GetType().FullName}: {ex.Message}");
        if (ex.StackTrace is { } stack)
            Write("ERROR", $"   {stack.Trim()}");
        if (ex.InnerException is { } inner)
            Write("ERROR", $"   внутреннее: {inner.GetType().FullName}: {inner.Message}");
    }

    private static void Write(string level, string message)
    {
        try
        {
            string path = ResolveLogPath();
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
            lock (Gate)
            {
                File.AppendAllText(path, line, Utf8NoBom);
            }
        }
        catch
        {
            // best-effort: журнал не должен ломать приложение
        }
    }

    private static string ResolveLogPath()
    {
        string dir;
        lock (Gate)
        {
            if (_cachedLogPath != null) return _cachedLogPath;
            dir = LogDirectoryOverride ?? AppContext.BaseDirectory;
            _cachedLogPath = Path.Combine(dir, FileName);
        }
        try { Directory.CreateDirectory(dir); } catch { /* best-effort */ }
        return _cachedLogPath;
    }
}
