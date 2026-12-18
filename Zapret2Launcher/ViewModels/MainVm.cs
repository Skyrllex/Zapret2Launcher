using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using Zapret2Launcher.Services;

namespace Zapret2Launcher.ViewModels;

public sealed class MainVm : INotifyPropertyChanged
{
    public Catalog Catalog { get; }
    public ObservableCollection<ServiceVm> Services { get; } = new();
    public ObservableCollection<string> LogLines { get; } = new();
    public WinwsRunner Runner { get; } = new();

    public MainVm()
    {

        Catalog = Catalog.LoadOrCreate();

        if (string.IsNullOrWhiteSpace(Catalog.ZapretDir))
            Catalog.ZapretDir = Path.Combine(AppContext.BaseDirectory, "zapret2");

        Log.OnLog += (level, line) =>
        {
            var d = Application.Current?.Dispatcher;
            if (d == null || d.CheckAccess())
            {
                LogLines.Add(line);
                while (LogLines.Count > 5000) LogLines.RemoveAt(0);
            }
            else
            {
                d.BeginInvoke(new Action(() =>
                {
                    LogLines.Add(line);
                    while (LogLines.Count > 5000) LogLines.RemoveAt(0);
                }), DispatcherPriority.Background);
            }
        };


        TryLocateZapret();


        foreach (var (name, def) in Catalog.Services)
        {
            var vm = new ServiceVm(name, def);
            vm.SelectionChanged += OnServiceSelectionChanged;
            Services.Add(vm);
        }


        Runner.OnStdout += line => Log.Winws(line);
        Runner.OnStderr += line => Log.Winws("[err] " + line);
        Runner.OnExit += code =>
        {
            var d = Application.Current?.Dispatcher;
            d?.BeginInvoke(new Action(() =>
            {
                IsRunning = false;
                LastExit = code;
                StatusText = "Остановлен";
                Log.Warn($"winws2 завершился с кодом {code}");
            }), DispatcherPriority.Background);
        };


        LogLines.Add($"[{DateTime.Now:HH:mm:ss}] [Info] Лог-файл: {Log.LogPath}");
        LogLines.Add($"[{DateTime.Now:HH:mm:ss}] [Info] ZapretDir: {Catalog.ZapretDir}");
        LogLines.Add($"[{DateTime.Now:HH:mm:ss}] [Info] WinwsExe: {Catalog.WinwsExe}");
        LogLines.Add($"[{DateTime.Now:HH:mm:ss}] [Info] Сервисов: {Services.Count}, стратегий: {Catalog.Strategies.Count}");
        RestoreSelection();
    }

    private void RestoreSelection()
    {
        var saved = Catalog.SelectedServices;
        if (saved == null || saved.Count == 0)
        {

            foreach (var vm in Services)
                if (vm.Name is "youtube" or "discord" or "telegram")
                    vm.Selected = true;
            return;
        }
        foreach (var vm in Services)
            vm.Selected = saved.Contains(vm.Name);
    }
    private void OnServiceSelectionChanged()
    {
        Catalog.SelectedServices = Services
            .Where(s => s.Selected)
            .Select(s => s.Name)
            .ToList();
        Catalog.Save();
    }
    public void SelectAll(bool value)
    {
        foreach (var vm in Services)
            vm.Selected = value;
    }


    public List<ServiceVm> SelectedServices() =>
        Services.Where(s => s.Selected).ToList();

    private bool _isRunning;
    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (_isRunning != value)
            {
                _isRunning = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsStopped));
            }
        }
    }
    public bool IsStopped => !IsRunning;

    private int? _lastExit;
    public int? LastExit
    {
        get => _lastExit;
        set { _lastExit = value; OnPropertyChanged(); }
    }

    private string _statusText = "Остановлен";
    public string StatusText
    {
        get => _statusText;
        set { if (_statusText != value) { _statusText = value; OnPropertyChanged(); } }
    }

    private string _updateProgress = "";
    public string UpdateProgress
    {
        get => _updateProgress;
        set { if (_updateProgress != value) { _updateProgress = value; OnPropertyChanged(); } }
    }


    private void TryLocateZapret()
    {
        var expected = Path.Combine(Catalog.ZapretDir, Catalog.WinwsExe);
        if (File.Exists(expected)) return;

        var root = ZapretLocator.FindRoot(AppContext.BaseDirectory);
        if (root == null) return;

        var exe = ZapretLocator.FindWinwsExe(root);
        if (exe == null) return;
        Catalog.ZapretDir = root;
        Catalog.WinwsExe = Path.GetRelativePath(root, exe);
        Log.Info($"zapret2 найден: root={root}, exe={Catalog.WinwsExe}");
        Catalog.Save();
    }

    public async Task CheckAsync(IEnumerable<ServiceVm> vms)
    {
        foreach (var vm in vms)
        {
            vm.Status = "проверка...";
            vm.Ok = null;
            vm.Detail = "";
            try
            {
                var res = await ConnectivityTester.CheckServiceAsync(vm.Def);
                var ok = res.All(r => r.Ok);
                vm.Ok = ok;
                vm.Status = ok ? "доступно" : "недоступно";
                vm.Detail = string.Join("; ",
                    res.Select(r => $"{(r.Ok ? "✓" : "✗")}{r.Target}({r.Ms}ms)"));
                Log.Info($"check {vm.Name}: {(ok ? "OK" : "FAIL")} — {vm.Detail}");
            }
            catch (Exception ex)
            {
                vm.Ok = false;
                vm.Status = "ошибка";
                vm.Detail = ex.Message;
                Log.Error($"check {vm.Name}", ex);
            }
        }
    }


    private Dictionary<string, StrategyDef> BuildStrategyMap(IEnumerable<ServiceVm> selected)
    {
        var map = new Dictionary<string, StrategyDef>();
        foreach (var vm in selected)
            map[vm.Name] = Catalog.GetDefaultStrategy(vm.Name);
        return map;
    }



    public async Task StartOnlyAsync()
    {
        var selected = SelectedServices();
        if (selected.Count == 0)
        {
            MessageBox.Show("Выберите хотя бы один сервис");
            return;
        }
        if (!File.Exists(Path.Combine(Catalog.ZapretDir, Catalog.WinwsExe)))
        {
            MessageBox.Show("winws2.exe не найден. Сначала «Обновить из GitHub».");
            return;
        }

        if (WinwsRunner.IsAnyWinwsRunning() || Runner.IsRunning)
        {
            var r = MessageBox.Show(
                "winws2.exe уже запущен.\n\nОстановить его и запустить с новыми настройками?",
                "zapret2", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes)
            {
                Log.Info("Запуск отменён — winws2 уже работает");
                return;
            }
            WinwsRunner.KillAllExternal();
            await Runner.StopAsync();
            await Task.Delay(500);
        }

        var current = selected.ToDictionary(
            s => s.Name,
            s => Catalog.GetDefaultStrategy(s.Name));

        try
        {
            var args = WinwsBuilder.Build(Catalog, current);
            Log.Info("Запуск: " + string.Join(" ", args));
            Runner.Start(args, Catalog.ZapretDir);
            IsRunning = true;
            StatusText = "Работает";
            LastExit = null;
            await Task.Delay(1500);
            if (!Runner.IsRunning) { IsRunning = false; StatusText = "Упал"; return; }


            await CheckAsync(selected);
            var broken = selected.Where(s => s.Ok != true).ToList();
            if (broken.Count > 0)
            {
                Log.Warn($"Закреплённые стратегии не работают: {string.Join(", ", broken.Select(s => s.Name))}");

                foreach (var vm in broken)
                    Catalog.SelectedStrategies.Remove(vm.Name);
                Catalog.Save();
                StatusText = "Работает (часть не закреплена)";
            }
            else
            {
                StatusText = "Работает";
            }
        }
        catch (OperationCanceledException)
        {
            IsRunning = false;
            StatusText = "Остановлен (UAC отклонён)";
        }
        catch (Exception ex)
        {
            Log.Error("Старт winws2", ex);
            MessageBox.Show(ex.Message, "Ошибка запуска");
        }
    }

    public async Task AutoFindAsync()
    {
        var selected = SelectedServices();
        if (selected.Count == 0) { MessageBox.Show("Выберите сервис"); return; }
        if (!File.Exists(Path.Combine(Catalog.ZapretDir, Catalog.WinwsExe)))
        {
            MessageBox.Show("winws2.exe не найден");
            return;
        }

        if (WinwsRunner.IsAnyWinwsRunning())
        {
            var r = MessageBox.Show("winws2 уже запущен. Остановить для автоподбора?", "zapret2",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes) return;
            WinwsRunner.KillAllExternal();
            await Runner.StopAsync();
            await Task.Delay(500);
        }


        var all = selected.ToDictionary(
            s => s.Name,
            s => Catalog.GetServiceStrategies(s.Name));


        var current = selected.ToDictionary(
            s => s.Name,
            s => Catalog.GetDefaultStrategy(s.Name));


        var fixedServices = new HashSet<string>();

        int maxRounds = all.Values.Max(l => l.Count) + 1;

        for (int round = 1; round <= maxRounds; round++)
        {
            await StopAsync();
            try
            {
                var args = WinwsBuilder.Build(Catalog, current);
                Log.Info($"[round {round}] Запуск: " + string.Join(" ", args));
                Runner.Start(args, Catalog.ZapretDir);
                IsRunning = true;
                StatusText = $"Автоподбор (попытка {round})";
                LastExit = null;
            }
            catch (OperationCanceledException) { IsRunning = false; StatusText = "UAC отклонён"; return; }
            catch (Exception ex) { Log.Error($"[round {round}] Старт", ex); IsRunning = false; return; }

            await Task.Delay(1500);
            if (!Runner.IsRunning)
            {
                Log.Warn($"[round {round}] winws2 не работает, сдвигаю стратегии");
                foreach (var vm in selected.Where(s => !fixedServices.Contains(s.Name)))
                    AdvanceStrategy(vm.Name, all, current);
                continue;
            }

            await CheckAsync(selected);


            foreach (var vm in selected)
            {
                if (vm.Ok == true && !fixedServices.Contains(vm.Name))
                {
                    fixedServices.Add(vm.Name);
                    Catalog.SelectedStrategies[vm.Name] = current[vm.Name].Name;
                    Log.Info($"[✓] {vm.Name}: закреплена стратегия «{current[vm.Name].Name}»");
                }
            }
            Catalog.Save();

            var broken = selected.Where(s => !fixedServices.Contains(s.Name)).ToList();
            if (broken.Count == 0)
            {
                Log.Info($"[round {round}] Все сервисы нашли стратегии");
                break;
            }

            Log.Warn($"[round {round}] Не найдено: {string.Join(", ", broken.Select(s => s.Name))}");

            bool anyShifted = false;
            foreach (var vm in broken)
            {
                if (AdvanceStrategy(vm.Name, all, current))
                    anyShifted = true;
            }

            if (!anyShifted)
            {
                Log.Warn($"[round {round}] Стратегии кончились");
                break;
            }
        }

        if (Runner.IsRunning)
        {
            var okCount = Services.Count(s => s.Selected && fixedServices.Contains(s.Name));
            var total = Services.Count(s => s.Selected);
            StatusText = $"Работает ({okCount}/{total} закреплено)";
        }
    }

    private static bool AdvanceStrategy(
        string serviceName,
        Dictionary<string, IReadOnlyList<StrategyDef>> all,
        Dictionary<string, StrategyDef> current)
    {
        var list = all[serviceName];
        var cur = current[serviceName];
        int idx = 0;
        for (int i = 0; i < list.Count; i++)
            if (list[i].Name == cur.Name) { idx = i; break; }
        if (idx + 1 < list.Count)
        {
            current[serviceName] = list[idx + 1];
            return true;
        }
        return false;
    }

    private static void ShiftAll(
        Dictionary<string, StrategyDef> current,
        Dictionary<string, IReadOnlyList<StrategyDef>> all)
    {
        foreach (var name in current.Keys.ToList())
        {
            var list = all[name];
            var cur = current[name];

            int idx = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Name == cur.Name) { idx = i; break; }
            }

            if (idx + 1 < list.Count)
                current[name] = list[idx + 1];
        }
    }

    public async Task StopAsync()
    {
        try
        {
            await Runner.StopAsync();
            IsRunning = false;
            StatusText = "Остановлен";
            Log.Info("winws2 остановлен");
        }
        catch (Exception ex) { Log.Error("Стоп", ex); }
    }

    public async Task UpdateAsync()
    {
        UpdateProgress = "обновление...";
        var prog = new Progress<string>(s =>
        {
            UpdateProgress = s;
            Log.Info("[update] " + s);
        });
        try
        {
            await RepoUpdater.UpdateAllAsync(Catalog.ZapretDir, prog);
            UpdateProgress = "готово";
            TryLocateZapret();
        }
        catch (Exception ex)
        {
            Log.Error("Обновление", ex);
            UpdateProgress = "ошибка: " + ex.Message;
            MessageBox.Show(ex.Message, "Ошибка обновления",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }




    private static void Dispatch(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) a();
        else d.BeginInvoke(a, DispatcherPriority.Background);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));


}