using CommunityToolkit.Mvvm.ComponentModel;
using Leaf.Core.Engines;
using Leaf.Core.Services;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace Leaf.ViewModels;

public enum ChannelFlag { Ok, Low, NearSat }

public sealed class ChannelRow
{
    public string Name { get; init; } = "";
    public string Wavelength { get; init; } = "—";
    public string ValueText { get; init; } = "";
    // New: calibrated relative reflectance, "—" until a real dark+white
    // pair exists (CaptureStore.HasCalibration). See ReflectanceEngine.
    public string ReflectancePct { get; init; } = "—";
    public double HeadroomFraction { get; init; }
    public string HeadroomPct { get; init; } = "";
    public double SnrDb { get; init; }
    public string SnrDbText { get; init; } = "";
    public string SnrLevel { get; init; } = "high";
    public ChannelFlag Flag { get; init; } = ChannelFlag.Ok;
    public string FlagText { get; init; } = "ok";
}

public sealed class StressSignal
{
    public string Signal { get; init; } = "";
    public string Value { get; init; } = "";
    public string Status { get; init; } = "";
    public string StatusClass { get; init; } = "ok";
    public string DotColor => StatusClass switch { "warn" => "#BA7517", "bad" => "#D85A30", _ => "#1D9E75" };
}

public sealed class HeatmapGroup
{
    public string Source { get; init; } = "";
    public IReadOnlyList<ChannelRow> Rows { get; init; } = [];
}

public partial class InspectViewModel : ObservableObject
{
    private const double Noise = 0.02;

    // Topbar
    [ObservableProperty] private string _captureId = "—";
    [ObservableProperty] private string _timestamp = "—";

    // Context strip
    [ObservableProperty] private string _as7343Context = "";
    [ObservableProperty] private string _as7263Context = "";
    [ObservableProperty] private string _fluorContext = "";
    [ObservableProperty] private string _darkFrameAge = "—";
    [ObservableProperty] private string _whiteRefAge = "—";
    [ObservableProperty] private bool _darkFrameStale = false;
    [ObservableProperty] private bool _whiteRefStale = false;
    [ObservableProperty] private bool _showDarkWarn = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoCapture))]
    private bool _hasCapture = false;

    public bool NoCapture => !HasCapture;

    // True only when a real dark+white pair exists — see ReflectanceEngine.
    // Distinct from DarkFrameStale/WhiteRefStale (which are about *age*,
    // not *existence*, of the reference frames).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoCalibration))]
    private bool _hasCalibration = false;

    public bool NoCalibration => !HasCalibration;

    private IReadOnlyDictionary<ChannelId, double>? _reflectance;

    // Spectral tiles (kept for stress matrix + FluorescenceCard bindings)
    [ObservableProperty] private string _greenPeak = "—";
    [ObservableProperty] private string _greenPeakSub = "reflectance maximum";
    [ObservableProperty] private string _redTrough = "—";
    [ObservableProperty] private string _redTroughSub = "chlorophyll a absorption";
    [ObservableProperty] private string _fvFm = "—";
    [ObservableProperty] private string _fvFmStatus = "";
    [ObservableProperty] private bool _fvFmHealthy = false;
    [ObservableProperty] private bool _fvFmMild = false;
    [ObservableProperty] private string _redEdge = "—";
    [ObservableProperty] private string _redEdgeSub = "inflection wavelength";
    private double _fvFmValue = -1;

    // FluorescenceCard + OjipCurveControl
    [ObservableProperty] private string _f0Display = "—";
    [ObservableProperty] private string _fmDisplay = "—";
    [ObservableProperty] private string _fvDisplay = "—";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoFluorescence))]
    private bool _hasFluorescence = false;
    [ObservableProperty] private double _f0Value = 0;
    [ObservableProperty] private double _fmValue = 0;

    public bool NoFluorescence => !HasFluorescence;

    // Quality tiles
    [ObservableProperty] private int _captureScore = 0;
    [ObservableProperty] private string _captureScoreLabel = "—";
    [ObservableProperty] private string _fmF0Text = "—";
    [ObservableProperty] private bool _fmF0Healthy = false;
    [ObservableProperty] private string _phiPText = "—";
    [ObservableProperty] private double _phiPFraction = 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalChannels), nameof(HasLow), nameof(HasNearSat))]
    private int _okCount = 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalChannels), nameof(HasLow), nameof(HasNearSat))]
    private int _lowCount = 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalChannels), nameof(HasLow), nameof(HasNearSat))]
    private int _nearSatCount = 0;

    public int TotalChannels => OkCount + LowCount + NearSatCount;
    public bool HasLow => LowCount > 0;
    public bool HasNearSat => NearSatCount > 0;

    // Energy partitioning
    [ObservableProperty] private double _phiP = 0;
    [ObservableProperty] private double _phiNpq = 0;
    [ObservableProperty] private double _phiF = 0;
    [ObservableProperty] private string _phiPPct = "—";
    [ObservableProperty] private string _phiNpqPct = "—";
    [ObservableProperty] private string _phiFPct = "—";
    [ObservableProperty] private string _energySummary = "";
    [ObservableProperty] private string _energySource = "";

    // Spectral fingerprint radar axes (0–1 normalised)
    [ObservableProperty] private double _radarUvBlue = 0;
    [ObservableProperty] private double _radarGreen = 0;
    [ObservableProperty] private double _radarRed = 0;
    [ObservableProperty] private double _radarRedEdge = 0;
    [ObservableProperty] private double _radarNir = 0;
    [ObservableProperty] private double _radarFluor = 0;

    // Collections
    public ObservableCollection<ChannelRow> As7343Rows { get; } = [];
    public ObservableCollection<ChannelRow> As7263Rows { get; } = [];
    public ObservableCollection<ChannelRow> FluorRows { get; } = [];
    public ObservableCollection<StressSignal> StressSignals { get; } = [];
    public ObservableCollection<HeatmapGroup> HeatmapGroups { get; } = [];

    public InspectViewModel()
    {
        UpdateContextStrip();
        CaptureStore.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CaptureStore.Selected))
                Refresh(CaptureStore.Instance.Selected);
        };
        CaptureStore.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(CaptureStore.DarkFrameTime)
                               or nameof(CaptureStore.WhiteFrameTime))
                UpdateContextStrip();
            // Reference frames changed — recompute reflectance for whatever
            // capture is currently shown, don't wait for a new selection.
            if (e.PropertyName is nameof(CaptureStore.DarkFrameChannels)
                               or nameof(CaptureStore.WhiteFrameChannels))
                Refresh(CaptureStore.Instance.Selected);
        };
    }

    private void Refresh(Capture? capture)
    {
        if (capture is null) { ClearAll(); return; }
        HasCapture = true;
        CaptureId = capture.CaptureId;
        Timestamp = capture.CapturedAtUtc.ToLocalTime().ToString("HH:mm:ss");
        var ch = capture.Channels;

        var store = CaptureStore.Instance;
        HasCalibration = store.HasCalibration;
        _reflectance = HasCalibration
            ? ReflectanceEngine.Compute(ch, store.DarkFrameChannels!, store.WhiteFrameChannels!)
            : null;

        UpdateContextStrip();
        UpdateTiles(ch);
        UpdateFluorescence(ch);
        UpdateChannelRows(ch);
        UpdateStressMatrix(ch);
        UpdateRadarAxes(ch);
        UpdateQualityTiles();
    }

    private void ClearAll()
    {
        CaptureId = Timestamp = "—";
        GreenPeak = RedTrough = FvFm = RedEdge = "—";
        F0Display = FmDisplay = FvDisplay = "—";
        FvFmHealthy = FvFmMild = HasFluorescence = ShowDarkWarn = false;
        HasCalibration = false; _reflectance = null;
        FvFmStatus = ""; _fvFmValue = -1;
        FmF0Text = PhiPText = "—"; FmF0Healthy = false;
        PhiP = PhiNpq = PhiF = PhiPFraction = F0Value = FmValue = 0;
        PhiPPct = PhiNpqPct = PhiFPct = "—"; EnergySummary = "";
        EnergySource = "";
        RadarUvBlue = RadarGreen = RadarRed = RadarRedEdge = RadarNir = RadarFluor = 0;
        CaptureScore = OkCount = LowCount = NearSatCount = 0;
        CaptureScoreLabel = "—";
        As7343Rows.Clear(); As7263Rows.Clear(); FluorRows.Clear();
        StressSignals.Clear(); HeatmapGroups.Clear();
        HasCapture = false;
    }

    private void UpdateContextStrip()
    {
        var s = SettingsStore.Load();
        As7343Context = $"gain {s.As7343Gain}× · {s.As7343IntegrationMs} ms";
        // AS7263Gain is a raw code 0-3 (1x/3.7x/16x/64x) — see As7263GainInfo.
        As7263Context = $"gain {As7263GainInfo.Label(s.As7263Gain)}";
        FluorContext = $"{s.FluorPulseCurrentMa} mA · {s.FluorPulseDurationMs} ms";

        int staleMin = Math.Max(1, s.CcmStalenessMinutes);

        if (CaptureStore.Instance.DarkFrameTime is DateTime d)
        {
            var age = DateTime.Now - d;
            DarkFrameAge = FormatAge(age);
            DarkFrameStale = age.TotalMinutes > staleMin;
        }
        else { DarkFrameAge = "—"; DarkFrameStale = true; }

        if (CaptureStore.Instance.WhiteFrameTime is DateTime w)
        {
            var age = DateTime.Now - w;
            WhiteRefAge = FormatAge(age);
            WhiteRefStale = age.TotalMinutes > staleMin;
        }
        else { WhiteRefAge = "—"; WhiteRefStale = true; }

        ShowDarkWarn = DarkFrameStale;
    }

    private static string FormatAge(TimeSpan a) =>
        a.TotalSeconds < 60 ? "just now" :
        a.TotalHours < 1 ? $"{(int)a.TotalMinutes}m ago" :
                              $"{(int)a.TotalHours}h {a.Minutes}m ago";

    private void UpdateTiles(IReadOnlyDictionary<ChannelId, double> ch)
    {
        var greenBands = new[] { ChannelId.AS7343_F4_515, ChannelId.AS7343_FY_555,
                                  ChannelId.AS7343_F5_550, ChannelId.AS7343_F6_600 };
        var peak = greenBands.Where(ch.ContainsKey).OrderByDescending(id => ch[id]).FirstOrDefault();
        if (peak != default)
        { GreenPeak = $"{ChannelRegistry.ById[peak].WavelengthNm} nm"; GreenPeakSub = "strong"; }

        var redBands = new[] { ChannelId.AS7343_FXL_640, ChannelId.AS7343_F7_690, ChannelId.AS7263_S_680 };
        var trough = redBands.Where(ch.ContainsKey).OrderBy(id => ch[id]).FirstOrDefault();
        if (trough != default)
        { RedTrough = $"{ChannelRegistry.ById[trough].WavelengthNm} nm"; RedTroughSub = "deep absorption"; }

        var reBands = new[] { ChannelId.AS7343_F8_745, ChannelId.AS7263_T_730 };
        var re = reBands.Where(ch.ContainsKey).OrderByDescending(id => ch[id]).FirstOrDefault();
        if (re != default)
        { RedEdge = $"{ChannelRegistry.ById[re].WavelengthNm} nm"; RedEdgeSub = "in healthy band"; }
    }

    private void UpdateFluorescence(IReadOnlyDictionary<ChannelId, double> ch)
    {
        if (!ch.TryGetValue(ChannelId.Fluor_F0, out var f0) ||
            !ch.TryGetValue(ChannelId.Fluor_Fm, out var fm) || fm <= 0)
        {
            HasFluorescence = false; FvFm = "—"; FvFmStatus = "no fluorescence hardware";
            FvFmHealthy = FvFmMild = false; _fvFmValue = -1;
            FmF0Text = "—"; FmF0Healthy = false; F0Value = FmValue = 0;
            PhiP = PhiNpq = PhiF = PhiPFraction = 0;
            PhiPPct = PhiNpqPct = PhiFPct = "—"; EnergySummary = ""; PhiPText = "—";
            return;
        }
        double fv = fm - f0, ratio = fv / fm;
        _fvFmValue = ratio;
        F0Value = f0; FmValue = fm;
        F0Display = $"{f0:F3}"; FmDisplay = $"{fm:F3}"; FvDisplay = $"{fv:F3}";
        FvFm = ratio.ToString("F2");
        FvFmStatus = ratio >= 0.75 ? "healthy PSII" : ratio >= 0.60 ? "mild stress" : "stressed";
        FvFmHealthy = ratio >= 0.75;
        FvFmMild = ratio >= 0.60 && ratio < 0.75;
        HasFluorescence = true;

        double fmF0 = fm / Math.Max(f0, 1e-9);
        FmF0Text = $"{fmF0:F2}×"; FmF0Healthy = fmF0 >= 3.0;

        double pF = f0 / fm, pP = ratio, pNPQ = Math.Max(0.0, 1.0 - pP - pF);
        PhiP = pP; PhiNpq = pNPQ; PhiF = pF;
        PhiPPct = $"{pP * 100:F0}%"; PhiNpqPct = $"{pNPQ * 100:F0}%"; PhiFPct = $"{pF * 100:F0}%";
        PhiPFraction = pP; PhiPText = PhiPPct;
        EnergySummary = "φP + φNPQ + φF = 100%";
        EnergySource = $"derived from Fv/Fm = {ratio:F2}";
    }

    // AS7343 and AS7263 channel registers are raw 16-bit ADC counts
    // (0-65535 per their datasheets) — NOT pre-normalized 0-1 values. This
    // is a conservative absolute ceiling, not the tighter, settings-
    // dependent real saturation point (as7343_max_counts() =
    // (ATIME+1)x(ASTEP+1), still unverified against the full datasheet —
    // see project notes). A channel can show "ok" here while still being
    // practically saturated for its current ATIME/ASTEP. Fluorescence
    // channels are simulator-only synthetic values already in a 0-1-ish
    // domain and are left unscaled.
    private const double RawFullScale = 65535.0;

    private void UpdateChannelRows(IReadOnlyDictionary<ChannelId, double> ch)
    {
        As7343Rows.Clear(); As7263Rows.Clear(); FluorRows.Clear();
        foreach (var meta in ChannelRegistry.All)
        {
            if (!ch.TryGetValue(meta.Id, out var val)) continue;
            double fullScale = meta.Source == Source.Fluorescence ? 1.0 : RawFullScale;
            double v01 = Math.Clamp(val / fullScale, 0.0, 1.0), headroom = 1.0 - v01;
            double snr = v01 > 1e-4 ? Math.Clamp(20.0 * Math.Log10(v01 / Noise), 0.0, 50.0) : 0.0;
            var flag = headroom < 0.05 ? ChannelFlag.NearSat : snr < 15.0 ? ChannelFlag.Low : ChannelFlag.Ok;
            string reflPct = "—";
            if (_reflectance is not null && _reflectance.TryGetValue(meta.Id, out var r))
                reflPct = $"{r * 100:F0}%";
            var row = new ChannelRow
            {
                Name = meta.Name,
                Wavelength = meta.WavelengthNm.HasValue ? $"{meta.WavelengthNm} nm" : "—",
                ValueText = $"{val:F0}",
                ReflectancePct = reflPct,
                HeadroomFraction = headroom,
                HeadroomPct = $"{headroom * 100:F0}%",
                SnrDb = snr,
                SnrDbText = $"{snr:F0}",
                SnrLevel = snr >= 30 ? "high" : snr >= 20 ? "mid" : "low",
                Flag = flag,
                FlagText = flag switch { ChannelFlag.NearSat => "near-sat", ChannelFlag.Low => "low", _ => "ok" },
            };
            switch (meta.Source)
            {
                case Source.AS7343: As7343Rows.Add(row); break;
                case Source.AS7263: As7263Rows.Add(row); break;
                case Source.Fluorescence: FluorRows.Add(row); break;
            }
        }
        HeatmapGroups.Clear();
        if (As7343Rows.Count > 0) HeatmapGroups.Add(new HeatmapGroup { Source = "AS7343", Rows = [.. As7343Rows] });
        if (As7263Rows.Count > 0) HeatmapGroups.Add(new HeatmapGroup { Source = "AS7263", Rows = [.. As7263Rows] });
        if (FluorRows.Count > 0) HeatmapGroups.Add(new HeatmapGroup { Source = "Fluor", Rows = [.. FluorRows] });
    }

    private void UpdateStressMatrix(IReadOnlyDictionary<ChannelId, double> ch)
    {
        StressSignals.Clear();
        StressSignals.Add(new StressSignal
        {
            Signal = "PSII efficiency",
            Value = _fvFmValue >= 0 ? FvFm : "—",
            Status = _fvFmValue >= 0.75 ? "healthy" : _fvFmValue >= 0.60 ? "mild" : _fvFmValue >= 0 ? "stressed" : "—",
            StatusClass = _fvFmValue >= 0.75 ? "ok" : _fvFmValue >= 0.60 ? "warn" : "bad",
        });
        StressSignals.Add(new StressSignal
        {
            Signal = "Chlorophyll status",
            Value = RedEdge,
            Status = RedEdgeSub == "in healthy band" ? "in range" : "check range",
            StatusClass = RedEdgeSub == "in healthy band" ? "ok" : "warn",
        });
        if (ch.TryGetValue(ChannelId.AS7263_U_760, out var u760) && ch.TryGetValue(ChannelId.AS7263_W_860, out var w860))
        {
            double slope = w860 - u760;
            StressSignals.Add(new StressSignal
            {
                Signal = "Cell turgor (NIR slope)",
                Value = $"{slope:+0.00;-0.00}",
                Status = slope >= 0 ? "normal" : "low",
                StatusClass = slope >= 0 ? "ok" : "warn",
            });
        }

        // PRI: only computed against calibrated reflectance now, not raw
        // counts — a ratio of two raw ADC values isn't a meaningful PRI
        // (both scale with gain/exposure together, so it "looks" stable,
        // but it's not the physical quantity PRI is supposed to be).
        // Shows "—" rather than a plausible-looking but meaningless number
        // when no dark+white pair exists yet.
        if (_reflectance is not null &&
            _reflectance.TryGetValue(ChannelId.AS7343_F4_515, out var refl515) &&
            _reflectance.TryGetValue(ChannelId.AS7343_FY_555, out var refl555))
        {
            double denom = refl515 + refl555;
            double pri = Math.Abs(denom) > 1e-6 ? (refl515 - refl555) / denom : 0;
            bool ok = pri is >= -0.15 and <= 0.05;
            StressSignals.Add(new StressSignal
            {
                Signal = "Light-use efficiency",
                Value = $"PRI {pri:+0.00;-0.00}",
                Status = ok ? "in range" : "outside range",
                StatusClass = ok ? "ok" : "warn",
            });
        }
        else
        {
            StressSignals.Add(new StressSignal
            {
                Signal = "Light-use efficiency",
                Value = "—",
                Status = "needs dark+white ref",
                StatusClass = "warn",
            });
        }

        if (ch.TryGetValue(ChannelId.Fluor_F0, out var f0s) && ch.TryGetValue(ChannelId.Fluor_Fm, out var fms) && f0s > 1e-9)
        {
            double r = fms / f0s;
            StressSignals.Add(new StressSignal
            {
                Signal = "Rxn centre opening",
                Value = $"{r:F2}×",
                Status = r >= 3.0 ? "open" : "limited",
                StatusClass = r >= 3.0 ? "ok" : "warn",
            });
        }
    }

    private void UpdateRadarAxes(IReadOnlyDictionary<ChannelId, double> ch)
    {
        static double Avg(IReadOnlyDictionary<ChannelId, double> d, params ChannelId[] ids)
            => ids.Where(d.ContainsKey).Select(id => d[id]).DefaultIfEmpty(0).Average();

        // UV-Blue: divide by 0.20 so typical healthy value (~0.13) maps to ~65% on radar
        RadarUvBlue = Math.Clamp(Avg(ch, ChannelId.AS7343_F1_405, ChannelId.AS7343_F2_425, ChannelId.AS7343_FZ_450) / 0.20, 0, 1);
        RadarGreen = Math.Clamp(Avg(ch, ChannelId.AS7343_F4_515, ChannelId.AS7343_FY_555, ChannelId.AS7343_F5_550), 0, 1);
        RadarRed = Math.Clamp(Avg(ch, ChannelId.AS7343_FXL_640, ChannelId.AS7343_F7_690), 0, 1);
        RadarRedEdge = Math.Clamp(Avg(ch, ChannelId.AS7343_F8_745, ChannelId.AS7263_T_730, ChannelId.AS7263_U_760), 0, 1);
        RadarNir = Math.Clamp(Avg(ch, ChannelId.AS7263_V_810, ChannelId.AS7263_W_860), 0, 1);
        RadarFluor = Math.Clamp(_fvFmValue >= 0 ? _fvFmValue : 0, 0, 1);
    }

    private void UpdateQualityTiles()
    {
        int ok = 0, low = 0, nearSat = 0;
        foreach (var row in As7343Rows.Concat(As7263Rows).Concat(FluorRows))
            switch (row.Flag) { case ChannelFlag.Ok: ok++; break; case ChannelFlag.Low: low++; break; case ChannelFlag.NearSat: nearSat++; break; }
        OkCount = ok; LowCount = low; NearSatCount = nearSat;
        int score = 100;
        if (ShowDarkWarn) score -= 10;
        score -= Math.Min(low * 5, 20);
        score -= Math.Min(nearSat * 15, 30);
        CaptureScore = Math.Max(score, 0);
        int warns = low + nearSat;
        string grade = CaptureScore >= 85 ? "Good" : CaptureScore >= 70 ? "Fair" : "Poor";
        CaptureScoreLabel = warns > 0 ? $"{grade} · {warns} warning{(warns > 1 ? "s" : "")}" : grade;
    }
}
