using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Leaf.Devices;

namespace Leaf.ViewModels;

/// <summary>
/// Live TX/RX log of every command sent to and response received from the
/// active SerialDevice. Re-attaches automatically if the device is swapped
/// (e.g. reconnect on a different port) via DeviceRouter.PropertyChanged.
/// </summary>
public sealed partial class CommLogViewModel : ObservableObject
{
    public ObservableCollection<SerialDevice.CommLogEntry> Entries { get; } = [];

    private SerialDevice? _device;
    private const int MaxVisible = 500;

    public CommLogViewModel()
    {
        var router = App.Get<DeviceRouter>();
        router.PropertyChanged += OnRouterChanged;
        Attach();
    }

    private void OnRouterChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeviceRouter.Current))
            Application.Current.Dispatcher.Invoke(Reattach);
    }

    private void Attach()
    {
        _device = App.Get<DeviceRouter>().Current as SerialDevice;
        if (_device is null) return;
        foreach (var entry in _device.RecentLog) Entries.Add(entry);
        _device.LogEntry += OnLogEntry;
    }

    private void Reattach()
    {
        if (_device is not null) _device.LogEntry -= OnLogEntry;
        Entries.Clear();
        Attach();
    }

    private void OnLogEntry(SerialDevice.CommLogEntry entry)
    {
        // Fires from a background thread — marshal before touching the
        // ObservableCollection bound to a WPF ListView.
        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            Entries.Add(entry);
            while (Entries.Count > MaxVisible) Entries.RemoveAt(0);
        });
    }

    [RelayCommand] private void Clear() => Entries.Clear();

    public void Detach()
    {
        if (_device is not null) _device.LogEntry -= OnLogEntry;
        App.Get<DeviceRouter>().PropertyChanged -= OnRouterChanged;
    }
}
