using Leaf;
using Leaf.Core;

namespace Leaf.Services;

public interface IDevice
{
    bool IsConnected { get; }
    string DeviceLabel { get; }
    Task<IReadOnlyDictionary<ChannelId, double>> ReadAsync(CancellationToken ct = default);
}