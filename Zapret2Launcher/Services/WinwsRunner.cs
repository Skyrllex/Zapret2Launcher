using System.Diagnostics;

namespace Zapret2Launcher.Services;

public sealed class WinwsRunner : IDisposable
{
    private Process? _proc;
    public bool IsRunning => _proc is { HasExited: false };
    public event Action<string>? OnStdout;
    public event Action<string>? OnStderr;
    public event Action<int>? OnExit;

 

    public static bool IsAnyWinwsRunning()
    {
        try
        {
            var procs = Process.GetProcessesByName("winws2");
            return procs.Length > 0;
        }
        catch { return false; }
    }

    public static void KillAllExternal()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("winws2"))
            {
                try { p.Kill(entireProcessTree: true); p.WaitForExit(2000); }
                catch { }
            }
        }
        catch (Exception ex) { Log.Error("KillAllExternal", ex); }
    }
    public void Start(IEnumerable<string> args, string workDir)
    {
        if (IsRunning) throw new InvalidOperationException("winws2 уже запущен");
        var argv = args.ToList();

        if (!TryStartNormal(argv, workDir))
            StartElevated(argv, workDir);   // fallback с UAC
    }

    private bool TryStartNormal(List<string> argv, string workDir)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = argv[0],
                WorkingDirectory = workDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var a in argv.Skip(1)) psi.ArgumentList.Add(a);

            _proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            _proc.OutputDataReceived += (_, e) => { if (e.Data != null) OnStdout?.Invoke(e.Data); };
            _proc.ErrorDataReceived += (_, e) => { if (e.Data != null) OnStderr?.Invoke(e.Data); };
            _proc.Exited += (_, _) => OnExit?.Invoke(_proc?.ExitCode ?? -1);
            _proc.Start();
            _proc.BeginOutputReadLine();
            _proc.BeginErrorReadLine();
            Thread.Sleep(800);
            if (_proc.HasExited)
            {
                Log.Warn($"winws2 упал сразу (код {_proc.ExitCode}), пробую с UAC...");
                _proc.Dispose(); _proc = null;
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"Обычный запуск не удался: {ex.Message}");
            return false;
        }
    }

    private void StartElevated(List<string> argv, string workDir)
    {
        var psi = new ProcessStartInfo
        {
            FileName = argv[0],
            WorkingDirectory = workDir,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            Arguments = BuildArgString(argv.Skip(1)),
        };
        _proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        _proc.Exited += (_, _) => OnExit?.Invoke(_proc?.ExitCode ?? -1);
        try { _proc.Start(); }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new OperationCanceledException("UAC отклонён пользователем", ex);
        }
        Log.Info("winws2 запущен с повышением прав (UAC)");
    }
   

    private static string BuildArgString(IEnumerable<string> args)
    {
        return string.Join(" ", args.Select(a =>
            a.Contains(' ') || a.Contains('"') || a.Contains('&') || a.Contains('=')
                ? "\"" + a.Replace("\"", "\\\"") + "\""
                : a));
    }
    public async Task StopAsync()
    {
        if (_proc is null) return;
        try
        {
            if (!_proc.HasExited) _proc.Kill(entireProcessTree: true);
            await _proc.WaitForExitAsync();
        }
        catch (Exception ex) { Log.Error("Остановка winws2", ex); }
        finally { _proc.Dispose(); _proc = null; }
    }

    public void Dispose() => _proc?.Dispose();
}