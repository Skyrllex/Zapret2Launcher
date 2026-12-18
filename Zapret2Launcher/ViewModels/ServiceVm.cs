using System.ComponentModel;
using System.Runtime.CompilerServices;
using Zapret2Launcher.Services;

namespace Zapret2Launcher.ViewModels;

public sealed class ServiceVm : INotifyPropertyChanged
{
    public string Name { get; }
    public ServiceDef Def { get; }

    private bool _selected;
    public event Action? SelectionChanged;
    public bool Selected
    {
        get => _selected;
        set { if (_selected != value) { _selected = value; OnPropertyChanged(); SelectionChanged?.Invoke(); } }
    }


    private string _status = "—";
    public string Status
    {
        get => _status;
        set { if (_status != value) { _status = value; OnPropertyChanged(); } }
    }

    private bool? _ok;
    public bool? Ok
    {
        get => _ok;
        set { if (_ok != value) { _ok = value; OnPropertyChanged(); } }
    }

    private string _detail = "";
    public string Detail
    {
        get => _detail;
        set { if (_detail != value) { _detail = value; OnPropertyChanged(); } }
    }
    private bool _locked;
    public bool Locked
    {
        get => _locked;
        set { if (_locked != value) { _locked = value; OnPropertyChanged(); } }
    }
    public ServiceVm(string name, ServiceDef def) { Name = name; Def = def; }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));


}