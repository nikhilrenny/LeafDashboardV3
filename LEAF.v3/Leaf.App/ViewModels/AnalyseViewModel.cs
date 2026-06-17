using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;

namespace Leaf.ViewModels;

// ── Shared brush helper ───────────────────────────────────
file static class B
{
    public static SolidColorBrush Frz(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
}

// ── Data types ────────────────────────────────────────────

public sealed class IndexCard
{
    private static readonly SolidColorBrush SGreen = B.Frz(Color.FromRgb(29, 158, 117));
    private static readonly SolidColorBrush SAmber = B.Frz(Color.FromRgb(186, 117, 23));
    private static readonly SolidColorBrush SGray = B.Frz(Color.FromRgb(154, 154, 154));

    public required string Symbol { get; init; }
    public required string Formula { get; init; }
    public required string ValueText { get; init; }
    public required bool Available { get; init; }
    public required bool InRange { get; init; }
    public required string RangeHint { get; init; }

    public required string Description { get; init; }

    public SolidColorBrush StatusBrush => Available ? (InRange ? SGreen : SAmber) : SGray;
    public double AvailableOpacity => Available ? 1.0 : 0.4;
}

public sealed class IndexGroup
{
    public required string Name { get; init; }
    public required SolidColorBrush AccentBrush { get; init; }
    public required IReadOnlyList<IndexCard> Cards { get; init; }
}

public sealed class MatrixCell
{
    public required SolidColorBrush Background { get; init; }
    public required string Tooltip { get; init; }
}

public sealed class MatrixRow
{
    public required string Label { get; init; }
    public required IReadOnlyList<MatrixCell> Cells { get; init; }
}

// ── ViewModel ─────────────────────────────────────────────

public partial class AnalyseViewModel : ObservableObject
{
    private static readonly ChannelId[] MatrixChannels =
    [
        ChannelId.AS7343_F1_405,  ChannelId.AS7343_F2_425,  ChannelId.AS7343_FZ_450,
        ChannelId.AS7343_F3_475,  ChannelId.AS7343_F4_515,  ChannelId.AS7343_F5_550,
        ChannelId.AS7343_FY_555,  ChannelId.AS7343_F6_600,  ChannelId.AS7263_R_610,
        ChannelId.AS7343_FXL_640, ChannelId.AS7263_S_680,   ChannelId.AS7343_F7_690,
        ChannelId.AS7263_T_730,   ChannelId.AS7343_F8_745,  ChannelId.AS7263_U_760,
        ChannelId.AS7263_V_810,   ChannelId.AS7343_NIR_855, ChannelId.AS7263_W_860,
    ];

    private static readonly SolidColorBrush AccGreen = B.Frz(Color.FromRgb(29, 158, 117));
    private static readonly SolidColorBrush AccCoral = B.Frz(Color.FromRgb(216, 90, 48));
    private static readonly SolidColorBrush AccAmber = B.Frz(Color.FromRgb(186, 117, 23));
    private static readonly SolidColorBrush AccBlue = B.Frz(Color.FromRgb(58, 123, 213));

    [ObservableProperty] private string _captureId = "—";
    [ObservableProperty] private string _timestamp = "—";
    [ObservableProperty] private Visibility _indicesVisible = Visibility.Visible;
    [ObservableProperty] private Visibility _matrixVisible = Visibility.Collapsed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoCapture))]
    private bool _hasCapture = false;

    public bool NoCapture => !HasCapture;

    public IReadOnlyList<IndexGroup> Groups { get; private set; } = [];
    public ObservableCollection<MatrixRow> MatrixRows { get; } = [];
    public string[] MatrixLabels { get; private set; } = [];

    public AnalyseViewModel()
    {
        CaptureStore.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CaptureStore.Selected))
                Refresh(CaptureStore.Instance.Selected);
        };
        
    }

    [RelayCommand]
    private void ShowIndices()
        => (IndicesVisible, MatrixVisible) = (Visibility.Visible, Visibility.Collapsed);

    [RelayCommand]
    private void ShowMatrix()
        => (IndicesVisible, MatrixVisible) = (Visibility.Collapsed, Visibility.Visible);

    private void Refresh(Capture? capture)
    {
        if (capture is null)
        {
            CaptureId = Timestamp = "—";
            Groups = []; OnPropertyChanged(nameof(Groups));
            MatrixLabels = []; OnPropertyChanged(nameof(MatrixLabels));
            MatrixRows.Clear();
            HasCapture = false;
            return;
        }
        HasCapture = true;
        CaptureId = capture.CaptureId;
        Timestamp = capture.CapturedAtUtc.ToLocalTime().ToString("HH:mm:ss");
        var ch = capture.Channels;
        Groups = BuildGroups(ch);
        OnPropertyChanged(nameof(Groups));
        MatrixLabels = MatrixChannels
            .Select(id => ChannelRegistry.ById[id].WavelengthNm?.ToString() ?? "—")
            .ToArray();
        OnPropertyChanged(nameof(MatrixLabels));
        MatrixRows.Clear();
        foreach (var row in BuildMatrixRows(ch)) MatrixRows.Add(row);
    }

    // ── Index helpers ──

    private static double? Ndi(IReadOnlyDictionary<ChannelId, double> ch, ChannelId a, ChannelId b)
    {
        if (!ch.TryGetValue(a, out var va) || !ch.TryGetValue(b, out var vb)) return null;
        double s = va + vb;
        return s == 0 ? 0.0 : (vb - va) / s;
    }

    private static double? Rat(IReadOnlyDictionary<ChannelId, double> ch, ChannelId n, ChannelId d)
    {
        if (!ch.TryGetValue(n, out var vn) || !ch.TryGetValue(d, out var vd) || vd == 0) return null;
        return vn / vd;
    }

    private static IndexCard Card(string sym, string formula, double? val,
                               double min, double max, string hint, string desc = "")
    {
        bool avail = val.HasValue;
        bool inRange = avail && val!.Value >= min && val.Value <= max;
        return new IndexCard
        {
            Symbol = sym,
            Formula = formula,
            ValueText = avail ? val!.Value.ToString("F3") : "—",
            Available = avail,
            InRange = inRange,
            RangeHint = hint,
            Description = desc,
        };
    }

    private static IReadOnlyList<IndexGroup> BuildGroups(IReadOnlyDictionary<ChannelId, double> ch)
    {
        // ── Greenness ──
        var cire = Rat(ch, ChannelId.AS7263_U_760, ChannelId.AS7263_T_730) is double r ? r - 1 : (double?)null;
        IndexCard[] green =
        [
            Card("NDVI",  "(R760−R690)/(R760+R690)", Ndi(ch, ChannelId.AS7343_F7_690, ChannelId.AS7263_U_760), 0.6, 1.0, "healthy 0.60–1.0", "Normalized Difference Vegetation Index. Measures general plant greenness and biomass density."),
            Card("GNDVI", "(R760−R555)/(R760+R555)", Ndi(ch, ChannelId.AS7343_FY_555, ChannelId.AS7263_U_760), 0.5, 0.9, "healthy 0.50–0.90", "Green NDVI. More sensitive than NDVI at high chlorophyll concentrations."),
            Card("NDRE",  "(R760−R730)/(R760+R730)", Ndi(ch, ChannelId.AS7263_T_730,  ChannelId.AS7263_U_760), 0.2, 0.5, "healthy 0.20–0.50", "Red-edge variant. Tracks chlorophyll in the most stress-sensitive spectral region."),
            Card("CIre",  "(R760/R730)−1",           cire,                                                       1.0, 3.0, "healthy 1.0–3.0", "Chlorophyll Index red-edge. Linear with chlorophyll content, does not saturate like red-band indices."),
        ];

        // ── Stress ──
        var pri = Ndi(ch, ChannelId.AS7343_FY_555, ChannelId.AS7343_F4_515);
        IndexCard[] stress =
        [
            Card("PRI", "(R515−R555)/(R515+R555)", pri is double p ? -p : null, -0.1, 0.1, "healthy −0.1 to +0.1", "Photochemical Reflectance Index. Tracks xanthophyll cycle and light-use efficiency in real time."),
            Card("WI",  "R810/R860 (proxy)",        Rat(ch, ChannelId.AS7263_V_810, ChannelId.AS7263_W_860), 0.9, 1.2, "healthy 0.90–1.20", "Water Index proxy. NIR ratio sensitive to leaf hydration and turgor status."),
        ];

        // ── Pigment — corrected CRI/ARI formulas ──
        // CRI = (1/R515) − (1/R550)  — Gitelson carotenoid index
        // ARI = (1/R550) − (1/R690)  — Gitelson anthocyanin index
        ch.TryGetValue(ChannelId.AS7343_F4_515, out var r515);
        ch.TryGetValue(ChannelId.AS7343_F5_550, out var r550);
        ch.TryGetValue(ChannelId.AS7343_F7_690, out var r690);
        double? cri = r515 > 0 && r550 > 0 ? (1.0 / r515) - (1.0 / r550) : null;
        double? ari = r550 > 0 && r690 > 0 ? (1.0 / r550) - (1.0 / r690) : null;
        IndexCard[] pigment =
        [
            Card("CRI", "(1/R515)−(1/R550)", cri, 0, 8,   "higher = more carotenoids", "Carotenoid Reflectance Index. Elevated values indicate photoprotective pigment accumulation under stress."),
            Card("ARI", "(1/R550)−(1/R690)", ari, 0, 0.2, "higher = more anthocyanins", "Anthocyanin Reflectance Index. Elevated under cold stress, nitrogen deficit, or senescence."),
        ];

        // ── Fluorescence ──
        double? fvfm = null;
        if (ch.TryGetValue(ChannelId.Fluor_F0, out var f0) &&
            ch.TryGetValue(ChannelId.Fluor_Fm, out var fm) && fm > 0)
            fvfm = (fm - f0) / fm;
        IndexCard[] fluor = [Card("Fv/Fm", "(Fm−F0)/Fm", fvfm, 0.75, 1.0, "healthy ≥0.75", "Maximum quantum yield of PSII. Healthy plants converge on ~0.83 across all species. Values below 0.75 indicate stress.")];

        return
        [
            new IndexGroup { Name = "Greenness",    AccentBrush = AccGreen, Cards = green   },
            new IndexGroup { Name = "Stress",       AccentBrush = AccCoral, Cards = stress  },
            new IndexGroup { Name = "Pigment",      AccentBrush = AccAmber, Cards = pigment },
            new IndexGroup { Name = "Fluorescence", AccentBrush = AccBlue,  Cards = fluor   },
        ];
    }

    // ── Matrix helpers ──

    private static IReadOnlyList<MatrixRow> BuildMatrixRows(IReadOnlyDictionary<ChannelId, double> ch)
    {
        int n = MatrixChannels.Length;
        var labels = MatrixChannels
            .Select(id => ChannelRegistry.ById[id].WavelengthNm?.ToString() ?? "—")
            .ToArray();
        var rows = new List<MatrixRow>(n);
        for (int i = 0; i < n; i++)
        {
            var cells = new List<MatrixCell>(n);
            for (int j = 0; j < n; j++)
            {
                if (i == j)
                {
                    cells.Add(new MatrixCell { Background = B.Frz(Color.FromRgb(30, 30, 30)), Tooltip = "—" });
                    continue;
                }
                var ndi = Ndi(ch, MatrixChannels[i], MatrixChannels[j]);
                cells.Add(new MatrixCell
                {
                    Background = NdiBrush(ndi ?? double.NaN),
                    Tooltip = ndi.HasValue
                        ? $"({labels[j]}−{labels[i]})/({labels[j]}+{labels[i]}) = {ndi.Value:F3}"
                        : "—",
                });
            }
            rows.Add(new MatrixRow { Label = labels[i], Cells = cells });
        }
        return rows;
    }

    private static SolidColorBrush NdiBrush(double v)
    {
        if (double.IsNaN(v)) return B.Frz(Color.FromRgb(40, 40, 40));
        v = Math.Clamp(v, -1.0, 1.0);
        Color c = v < 0
            ? Lerp(Color.FromRgb(58, 123, 213), Color.FromRgb(55, 55, 55), v + 1.0)
            : Lerp(Color.FromRgb(55, 55, 55), Color.FromRgb(29, 158, 117), v);
        return B.Frz(c);
    }

    private static Color Lerp(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t),
        (byte)(a.G + (b.G - a.G) * t),
        (byte)(a.B + (b.B - a.B) * t));
}