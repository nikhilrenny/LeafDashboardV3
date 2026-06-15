using Leaf;
using Leaf.Core;

namespace Leaf.Devices;

public interface IDevice
{
    bool IsConnected { get; }
    string DeviceLabel { get; }
    Task<IReadOnlyDictionary<ChannelId, double>> ReadAsync(CancellationToken ct = default);
}