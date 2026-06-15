namespace Leaf.Core;

public sealed class Capture
{
    public string CaptureId { get; init; } = GenerateId();
    public DateTime CapturedAtUtc { get; init; } = DateTime.UtcNow;

    public IReadOnlyDictionary<ChannelId, double> Channels { get; init; }
        = new Dictionary<ChannelId, double>();

    public CcmReading? Ccm { get; set; }
    public string? Species { get; set; }
    public string? LeafPosition { get; set; }
    public string? Notes { get; set; }

    private static string GenerateId()
    {
        var b = new byte[3];
        Random.Shared.NextBytes(b);
        return "cap_" + Convert.ToHexString(b).ToLower();
    }
}