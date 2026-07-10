namespace Leaf.ViewModels;

/// <summary>
/// AS7263's real gain register (as7263_gain_t in as7263.h) is a 2-bit code
/// with non-uniform steps — NOT the {4,16,64} friendly set AS7343 uses.
/// Values stored in AppSettings.As7263Gain / MeasureViewModel.SensorAs7263Gain
/// are this raw code (0–3), not a multiplier. See ADR — AS7263 gain fix.
/// </summary>
public static class As7263GainInfo
{
    public static readonly string[] Labels = ["1×", "3.7×", "16×", "64×"];

    public static string Label(int code) => code is >= 0 and < 4 ? Labels[code] : "?";
}
