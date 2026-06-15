namespace Leaf.Services;

using Leaf.Core;

public sealed class SimulatorDevice : IDevice
{
    public bool IsConnected => true;
    public string DeviceLabel => "Simulator";

    public double ChlorophyllHealth { get; set; } = 0.85;
    public double WaterStress { get; set; } = 0.10;
    public double PsiiEfficiency { get; set; } = 0.83;
    public double NoiseLevel { get; set; } = 0.02;

    // Normalised base reflectance per channel (healthy leaf shape)
    private static readonly (ChannelId Id, double Base)[] As7343 =
    [
        (ChannelId.AS7343_F1_405,  0.12), (ChannelId.AS7343_F2_425,  0.14),
        (ChannelId.AS7343_FZ_450,  0.13), (ChannelId.AS7343_F3_475,  0.16),
        (ChannelId.AS7343_F4_515,  0.42), (ChannelId.AS7343_F5_550,  0.68),
        (ChannelId.AS7343_FY_555,  0.70), (ChannelId.AS7343_F6_600,  0.52),
        (ChannelId.AS7343_FXL_640, 0.28), (ChannelId.AS7343_F7_690,  0.08),
        (ChannelId.AS7343_F8_745,  0.38), (ChannelId.AS7343_NIR_855, 0.82),
        (ChannelId.AS7343_Clear,   1.00), (ChannelId.AS7343_NIR,     0.80),
    ];

    private static readonly (ChannelId Id, double Base)[] As7263 =
    [
        (ChannelId.AS7263_R_610, 0.30), (ChannelId.AS7263_S_680, 0.06),
        (ChannelId.AS7263_T_730, 0.35), (ChannelId.AS7263_U_760, 0.78),
        (ChannelId.AS7263_V_810, 0.84), (ChannelId.AS7263_W_860, 0.86),
    ];

    public Task<IReadOnlyDictionary<ChannelId, double>> ReadAsync(CancellationToken ct = default)
    {
        var d = new Dictionary<ChannelId, double>();

        foreach (var (id, base_) in As7343)
            d[id] = Jitter(base_ * ChlorophyllHealth, NoiseLevel);

        foreach (var (id, base_) in As7263)
            d[id] = Jitter(base_, NoiseLevel);

        // Fv/Fm = PsiiEfficiency  →  Fm = F0 / (1 - Fv/Fm)
        double f0 = Jitter(0.05, 0.005);
        double fm = f0 / Math.Max(1e-6, 1.0 - PsiiEfficiency);
        d[ChannelId.Fluor_F0] = f0;
        d[ChannelId.Fluor_Fm] = fm;

        return Task.FromResult<IReadOnlyDictionary<ChannelId, double>>(d);
    }

    private static double Jitter(double v, double noise) =>
        Math.Clamp(v + (Random.Shared.NextDouble() * 2 - 1) * noise, 0.0, 1.0);
}