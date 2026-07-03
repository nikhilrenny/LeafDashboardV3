using System.ComponentModel;
using Leaf.Core;

namespace Leaf.Devices;

/// <summary>
/// Runtime wrapper around the active IDevice. Switch() swaps the inner device
/// without touching the DI container — all ViewModels stay transparent.
/// </summary>
public sealed class DeviceRouter : IDevice, INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private IDevice _inner;

    public DeviceRouter(IDevice initial) => _inner = initial;

    // ── IDevice ───────────────────────────────────────────────────────────────
    public bool IsConnected => _inner.IsConnected;
    public string DeviceLabel => _inner.DeviceLabel;

    public Task<IReadOnlyDictionary<ChannelId, double>> ReadAsync(CancellationToken ct = default)
        => _inner.ReadAsync(ct);

    // ── Router ────────────────────────────────────────────────────────────────
    public IDevice Current => _inner;

    public string StatusLabel => IsConnected
        ? $"{DeviceLabel} active"
        : $"{DeviceLabel} disconnected";

    /// <summary>
    /// Swap the active device. Disposes the old device if it implements IDisposable.
    /// </summary>
    public void Switch(IDevice device)
    {
        if (_inner is IDisposable d && !ReferenceEquals(_inner, device))
            d.Dispose();

        _inner = device;
        Notify(nameof(IsConnected));
        Notify(nameof(DeviceLabel));
        Notify(nameof(StatusLabel));
        Notify(nameof(Current));
    }

    private void Notify(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
