using System.Collections.Generic;

namespace Zapret2Launcher.Services;

public sealed class StrategyRotator
{
    private readonly Catalog _cat;
    private readonly WinwsRunner _runner;
    private readonly Func<string, Task<bool>> _check;
    private readonly Action<string>? _status;

    public StrategyRotator(
        Catalog cat, WinwsRunner runner,
        Func<string, Task<bool>> check, Action<string>? status = null)
    {
        _cat = cat; _runner = runner; _check = check; _status = status;
    }

    public async Task<Dictionary<string, string?>> FindAsync(
        IEnumerable<string> services, CancellationToken ct = default)
    {
        var list = services.Distinct().ToList();


        var candidates = list.ToDictionary(s => s, s => _cat.GetServiceStrategies(s));

        var idx = list.ToDictionary(s => s, _ => 0);


        var best = list.ToDictionary(s => s, _ => (string?)null);

        int maxAttempts = list.Sum(s => candidates[s].Count) + list.Count;
        int attempt = 0;

        while (attempt < maxAttempts && !ct.IsCancellationRequested)
        {
            attempt++;

            var unresolved = list.Where(s => best[s] == null).ToList();
            if (unresolved.Count == 0) break;


            var current = list.ToDictionary(s => s, s => candidates[s][idx[s]]);

            _status?.Invoke($"Попытка {attempt}: " +
                string.Join(", ", unresolved.Select(s =>
                    $"{s}={current[s].Name}")));

            var args = WinwsBuilder.Build(_cat, current);
            await _runner.StopAsync();

            try { _runner.Start(args, _cat.ZapretDir); }
            catch (Exception ex)
            {
                Log.Error($"Запуск стратегии {attempt}", ex);
                foreach (var s in unresolved) idx[s]++;
                continue;
            }

            await Task.Delay(1500, ct);
            if (!_runner.IsRunning)
            {
                Log.Warn($"winws2 упал на попытке {attempt}");
                foreach (var s in unresolved) idx[s]++;
                continue;
            }

            foreach (var s in unresolved)
            {
                ct.ThrowIfCancellationRequested();
                bool ok = false;
                try { ok = await _check(s); }
                catch (Exception ex) { Log.Error($"check {s}", ex); }

                if (ok)
                {
                    best[s] = current[s].Name;
                    Log.Info($"[✓] {s}: стратегия «{current[s].Name}» работает");
                }
                else
                {
                    Log.Warn($"[✗] {s}: «{current[s].Name}» не помогла");
                    idx[s]++;
                    if (idx[s] >= candidates[s].Count)
                        idx[s] = candidates[s].Count - 1;
                }
            }
        }
        foreach (var (svc, strat) in best)
        {
            if (strat != null)
                _cat.SelectedStrategies[svc] = strat;
        }
        _cat.Save();

        _status?.Invoke("Перебор завершён");
        return best;
    }
}