using CommunityToolkit.Mvvm.ComponentModel;
using Leaf.Services;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace Leaf.ViewModels;

public sealed class ChannelRow
{
    public string Name { get; init; } = "";
    public string Wavelength { get; init; } = "—";
    public string ValueText { get; init; } = "";
    public double HeadroomFraction { get; init; }
    public string HeadroomPct { get; init; } = "";
}

public partial class InspectViewModel : ObservableObject
{
    private const double AdcMax = 65535.0;

    // Topbar
    [ObservableProperty] private string _captureId = "—";
    [ObservableProperty] private string _timestamp = "—";

    // Tiles — same property names as SpectrumTileStrip bindings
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

    // Fluorescence card
    [ObservableProperty] private string _f0Display = "—";
    [ObservableProperty] private string _fmDisplay = "—";
    [ObservableProperty] private string _fvDisplay = "—";
    [ObservableProperty] private bool _hasFluorescence = false;

    // Per-channel rows, one collection per source
    public ObservableCollection<ChannelRow> As7343Rows { get; } = [];
    public ObservableCollection<ChannelRow> As7263Rows { get; } = [];
    public ObservableCollection<ChannelRow> FluorRows { get; } = [];

    public InspectViewModel()
    {
        CaptureStore.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CaptureStore.Selected))
                Refresh(CaptureStore.Instance.Selected);
        };
        Refresh(CaptureStore.Instance.Selected);
    }

    private void Refresh(Capture? capture)
    {
        if (capture is null) { ClearAll(); return; }
        CaptureId = capture.CaptureId;
        Timestamp = capture.CapturedAtUtc.ToLocalTime().ToString("HH:mm:ss");
        var ch = capture.Channels;
        UpdateTiles(ch);
        UpdateFluorescence(ch);
        UpdateChannelRows(ch);
    }

    private void ClearAll()
    {
        CaptureId = Timestamp = "—";
        GreenPeak = RedTrough = FvFm = RedEdge = "—";
        F0Display = FmDisplay = FvDisplay = "—";
        FvFmHealthy = FvFmMild = HasFluorescence = false;
        FvFmStatus = "";
        As7343Rows.Clear(); As7263Rows.Clear(); FluorRows.Clear();
    }

    private void UpdateTiles(IReadOnlyDictionary<ChannelId, double> ch)
    {
        var greenBands = new[] { ChannelId.AS7343_F4_515, ChannelId.AS7343_F5_550,
                                  ChannelId.AS7343_FY_555, ChannelId.AS7343_F6_600 };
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
        if (ch.TryGetValue(ChannelId.Fluor_F0, out var f0) &&
            ch.TryGetValue(ChannelId.Fluor_Fm, out var fm) && fm > 0)
        {
            double fv = fm - f0;
            double ratio = fv / fm;
            F0Display = $"{f0:F0}"; FmDisplay = $"{fm:F0}"; FvDisplay = $"{fv:F0}";
            FvFm = ratio.ToString("F2");
            FvFmStatus = ratio >= 0.75 ? "healthy PSII" : ratio >= 0.60 ? "mild stress" : "stressed";
            FvFmHealthy = ratio >= 0.75;
            FvFmMild = ratio >= 0.60 && ratio < 0.75;
            HasFluorescence = true;
        }
        else
        {
            HasFluorescence = false;
            FvFm = "—"; FvFmStatus = ""; FvFmHealthy = false; FvFmMild = false;
        }
    }

    private void UpdateChannelRows(IReadOnlyDictionary<ChannelId, double> ch)
    {
        As7343Rows.Clear(); As7263Rows.Clear(); FluorRows.Clear();

        foreach (var meta in ChannelRegistry.All)
        {
            if (!ch.TryGetValue(meta.Id, out var val)) continue;
            double headroom = 1.0 - Math.Min(val / AdcMax, 1.0);
            var row = new ChannelRow
            {
                Name = meta.Name,
                Wavelength = meta.WavelengthNm.HasValue ? $"{meta.WavelengthNm} nm" : "—",
                ValueText = $"{val:F0}",
                HeadroomFraction = headroom,
                HeadroomPct = $"{headroom * 100:F0}%",
            };
            switch (meta.Source)
            {
                case Source.AS7343: As7343Rows.Add(row); break;
                case Source.AS7263: As7263Rows.Add(row); break;
                case Source.Fluorescence: FluorRows.Add(row); break;
            }
        }
    }
}