namespace Leaf.Core.Engines;

/// <summary>
/// Relative reflectance calibration — the empirically-grounded half of
/// calibration (ADR 015/016). Pure function: no state, no I/O, testable
/// in isolation. R = (sample - dark) / (white - dark) per channel, same
/// gain/atime/astep required across all three captures for the result to
/// mean anything (not enforced here — caller's responsibility).
///
/// This is the first real implementation of the "IndexEngine" pattern
/// described in ADR 005 but never actually built in the v3 restructure —
/// establishing it here rather than leaving reflectance math inline in a
/// ViewModel like everything else currently is.
/// </summary>
public static class ReflectanceEngine
{
    /// <summary>
    /// Computes per-channel relative reflectance. A channel is included in
    /// the result only if it's present in all three inputs and has a
    /// non-degenerate (white - dark) denominator — missing or degenerate
    /// channels are silently omitted, not fabricated as zero or NaN.
    /// </summary>
    public static IReadOnlyDictionary<ChannelId, double> Compute(
        IReadOnlyDictionary<ChannelId, double> sample,
        IReadOnlyDictionary<ChannelId, double> dark,
        IReadOnlyDictionary<ChannelId, double> white)
    {
        var result = new Dictionary<ChannelId, double>();

        foreach (var (id, sampleVal) in sample)
        {
            if (!dark.TryGetValue(id, out var darkVal)) continue;
            if (!white.TryGetValue(id, out var whiteVal)) continue;

            var denom = whiteVal - darkVal;
            if (Math.Abs(denom) < 1e-6) continue; // degenerate: white ~= dark, channel never lit

            // Not hard-clamped to [0,1] — small excursions beyond that
            // range are real information (sensor noise, or a sample
            // brighter than the white reference at that wavelength) and
            // hiding them behind a clamp would mask a bad reference frame
            // rather than surface it. Loosely bounded only to catch
            // gross garbage (wrong channel matched, corrupted capture).
            var r = (sampleVal - darkVal) / denom;
            result[id] = Math.Clamp(r, -1.0, 3.0);
        }

        return result;
    }

    /// <summary>
    /// Same as <see cref="Compute"/> but also reports which requested
    /// channels were skipped and why — useful for surfacing "this channel
    /// has no valid reflectance" in diagnostics rather than it just
    /// silently vanishing from downstream index math.
    /// </summary>
    public static (IReadOnlyDictionary<ChannelId, double> Reflectance,
                   IReadOnlyList<ChannelId> MissingFromDark,
                   IReadOnlyList<ChannelId> MissingFromWhite,
                   IReadOnlyList<ChannelId> DegenerateWhiteDark)
        ComputeWithDiagnostics(
            IReadOnlyDictionary<ChannelId, double> sample,
            IReadOnlyDictionary<ChannelId, double> dark,
            IReadOnlyDictionary<ChannelId, double> white)
    {
        var result = new Dictionary<ChannelId, double>();
        var missingDark = new List<ChannelId>();
        var missingWhite = new List<ChannelId>();
        var degenerate = new List<ChannelId>();

        foreach (var (id, sampleVal) in sample)
        {
            if (!dark.TryGetValue(id, out var darkVal)) { missingDark.Add(id); continue; }
            if (!white.TryGetValue(id, out var whiteVal)) { missingWhite.Add(id); continue; }

            var denom = whiteVal - darkVal;
            if (Math.Abs(denom) < 1e-6) { degenerate.Add(id); continue; }

            var r = (sampleVal - darkVal) / denom;
            result[id] = Math.Clamp(r, -1.0, 3.0);
        }

        return (result, missingDark, missingWhite, degenerate);
    }
}
