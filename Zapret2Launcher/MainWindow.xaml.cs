using System.Windows;
using Zapret2Launcher.Services;
using Zapret2Launcher.ViewModels;

namespace Zapret2Launcher;

public partial class MainWindow : Window
{
    private readonly MainVm _vm = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        _vm.LogLines.CollectionChanged += (_, __) =>
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (LogList.Items.Count > 0)
                    LogList.ScrollIntoView(LogList.Items[LogList.Items.Count - 1]);
            }), System.Windows.Threading.DispatcherPriority.ContextIdle);
        };

        foreach (var s in _vm.Services)
            s.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ServiceVm.Selected))
                    UpdateSelectAllCheck();
            };

        UpdateSelectAllCheck();
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
        => await _vm.StartOnlyAsync();

    private async void OnAutoFindClick(object sender, RoutedEventArgs e)
        => await _vm.AutoFindAsync();

    private async void OnStopClick(object sender, RoutedEventArgs e)
        => await _vm.StopAsync();

    private async void OnUpdateClick(object sender, RoutedEventArgs e)
        => await _vm.UpdateAsync();

    private void UpdateSelectAllCheck()
    {
        var total = _vm.Services.Count;
        var selected = _vm.Services.Count(s => s.Selected);
        SelectAllCheck.IsChecked = total > 0 && selected == total;
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        var value = SelectAllCheck.IsChecked == true;
        _vm.SelectAll(value);
    }

    private void OnOpenLogsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var dir = System.IO.Path.GetDirectoryName(Services.Log.LogPath);
            if (!string.IsNullOrEmpty(dir) && System.IO.Directory.Exists(dir))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = dir,
                    UseShellExecute = true
                });
        }
        catch (Exception ex) { Services.Log.Error("Открытие логов", ex); }
    }
    private async void OnCheckClick(object sender, RoutedEventArgs e)
    {
        var sel = _vm.SelectedServices();
        if (sel.Count == 0)
        {
            _vm.SelectAll(true);
            sel = _vm.SelectedServices();
        }
        await _vm.CheckAsync(sel);
    }
    private void OnHyperlinkClick(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = e.Uri.AbsoluteUri,
                UseShellExecute = true
            });
        }
        catch (Exception ex) { Services.Log.Error("Открытие ссылки", ex); }
        e.Handled = true;
    }
}