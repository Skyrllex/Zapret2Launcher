using System.IO;

namespace Zapret2Launcher.Services;

public enum LogLevel { Info, Warn, Error, Winws }

public static class Log
{
    private static readonly object Sync = new();
    private static string _file = "";
    private static StreamWriter? _writer;

    public static event Action<LogLevel, string>? OnLog;

    public static string LogPath => _file;

    public static void Init()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zapret2Launcher", "logs");
        Directory.CreateDirectory(dir);
        _file = Path.Combine(dir, $"zapret2_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        _writer = new StreamWriter(_file, append: false) { AutoFlush = true };
        Info($"=== Старт {DateTime.Now:O} ===");
        Info($"Лог: {_file}");
    }

    public static void Info(string msg) => Write(LogLevel.Info, msg);
    public static void Warn(string msg) => Write(LogLevel.Warn, msg);
    public static void Winws(string msg) => Write(LogLevel.Winws, msg);

    public static void Error(string msg, Exception? ex = null)
    {
        var full = ex is null ? msg : $"{msg}: {ex.GetType().Name}: {ex.Message}\n{ex}";
        Write(LogLevel.Error, full);
    }

    private static void Write(LogLevel level, string msg)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] [{level}] {msg}";
        lock (Sync) { try { _writer?.WriteLine(line); } catch { } }
        try { OnLog?.Invoke(level, line); }
        catch (Exception ex)
        {
            lock (Sync) { try { _writer?.WriteLine($"[Log.OnLog] {ex}"); } catch { } }
        }
    }
    public static void Shutdown()
    {
        lock (Sync) { try { _writer?.Flush(); _writer?.Dispose(); } catch { } _writer = null; }
    }
}