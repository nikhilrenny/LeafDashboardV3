using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Leaf.Services;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace Leaf.ViewModels;

public partial class MeasureViewModel : ObservableObject
{
    private readonly IDevice _device = new SimulatorDevice();
    private readonly DispatcherTimer _ccmTimer;

    // Topbar
    [ObservableProperty] private string _captureId = "—";
    [ObservableProperty] private string _timestamp = "—";
    [ObservableProperty] private bool _hasCapture = false;

    // Tiles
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

    // Reference frames
    [ObservableProperty] private string _darkFrameAge = "not captured";
    [ObservableProperty] private bool _darkFrameStale = true;
    [ObservableProperty] private string _whiteRefAge = "not captured";
    [ObservableProperty] private bool _whiteRefStale = true;
    private DateTime? _darkFrameTime;
    private DateTime? _whiteRefTime;

    // CCM
    [ObservableProperty] private string _ccmCci = "";
    [ObservableProperty] private string _ccmSpecies = "";
    [ObservableProperty] private string _ccmLeafPosition = "";
    [ObservableProperty] private string _ccmNotes = "";
    [ObservableProperty] private string _cciDisplay = "—";
    [ObservableProperty] private string _leafCireDisplay = "—";
    [ObservableProperty] private string _deltaDisplay = "—";
    [ObservableProperty] private int _pairCount = 0;
    [ObservableProperty] private int _pairTarget = 20;

    public MeasureViewModel()
    {
        _ccmTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _ccmTimer.Tick += (_, _) => { _ccmTimer.Stop(); SaveCcm(); };
        _pairTarget = App.Settings.CcmCalibrationTarget;
    }

    [RelayCommand]
    private async Task CaptureAsync()
    {
        var channels = await _device.ReadAsync();
        var capture = new Capture { Channels = channels };
        CaptureStore.Instance.Add(capture);
        CaptureId = capture.CaptureId;
        Timestamp = capture.CapturedAtUtc.ToLocalTime().ToString("HH:mm:ss");
        HasCapture = true;
        CcmCci = ""; CcmLeafPosition = ""; CcmNotes = "";
        CcmSpecies = App.Settings.DefaultSpecies ?? "";
        UpdateTiles(channels);
    }

    [RelayCommand]
    private void TakeDarkFrame()
    {
        _darkFrameTime = DateTime.Now;
        RefreshFrameAges();
    }

    [RelayCommand]
    private void TakeWhiteRef()
    {
        _whiteRefTime = DateTime.Now;
        RefreshFrameAges();
    }

    private void RefreshFrameAges()
    {
        int staleMin = App.Settings.CcmStalenessMinutes;
        if (_darkFrameTime is DateTime d)
        {
            var age = DateTime.Now - d;
            DarkFrameAge = FormatAge(age) + (age.TotalMinutes > staleMin ? " · stale" : " · fresh");
            DarkFrameStale = age.TotalMinutes > staleMin;
        }
        if (_whiteRefTime is DateTime w)
        {
            var age = DateTime.Now - w;
            WhiteRefAge = FormatAge(age) + (age.TotalMinutes > staleMin ? " · stale" : " · fresh");
            WhiteRefStale = age.TotalMinutes > staleMin;
        }
    }

    private static string FormatAge(TimeSpan a) =>
        a.TotalSeconds < 60 ? "just now" :
        a.TotalHours < 1 ? $"{(int)a.TotalMinutes}m ago" :
                               $"{(int)a.TotalHours}h {a.Minutes}m ago";

    partial void OnCcmCciChanged(string _) => ResetCcmTimer();
    partial void OnCcmSpeciesChanged(string _) => ResetCcmTimer();
    partial void OnCcmLeafPositionChanged(string _) => ResetCcmTimer();
    partial void OnCcmNotesChanged(string _) => ResetCcmTimer();
    private void ResetCcmTimer() { _ccmTimer.Stop(); _ccmTimer.Start(); }

    private void SaveCcm()
    {
        var cap = CaptureStore.Instance.Selected;
        if (cap is null) return;
        double.TryParse(CcmCci, out var cci);
        var r = new CcmReading
        {
            Cci = string.IsNullOrWhiteSpace(CcmCci) ? null : cci,
            Species = CcmSpecies,
            LeafPosition = CcmLeafPosition,
            Notes = CcmNotes,
        };
        CaptureStore.Instance.PatchCcm(cap.CaptureId, r);
        CciDisplay = string.IsNullOrWhiteSpace(CcmCci) ? "—" : $"{cci:F1}";
        PairCount = CaptureStore.Instance.Captures.Count(c => c.Ccm?.Cci.HasValue == true);
    }

    private void UpdateTiles(IReadOnlyDictionary<ChannelId, double> ch)
    {
        var greenBands = new[] { ChannelId.AS7343_F4_515, ChannelId.AS7343_F5_550,
                                  ChannelId.AS7343_FY_555, ChannelId.AS7343_F6_600 };
        var peak = greenBands.Where(ch.ContainsKey).OrderByDescending(id => ch[id]).FirstOrDefault();
        if (peak != default) { GreenPeak = $"{ChannelRegistry.ById[peak].WavelengthNm} nm"; GreenPeakSub = "strong"; }

        var redBands = new[] { ChannelId.AS7343_FXL_640, ChannelId.AS7343_F7_690, ChannelId.AS7263_S_680 };
        var trough = redBands.Where(ch.ContainsKey).OrderBy(id => ch[id]).FirstOrDefault();
        if (trough != default) { RedTrough = $"{ChannelRegistry.ById[trough].WavelengthNm} nm"; RedTroughSub = "deep absorption"; }

        if (ch.TryGetValue(ChannelId.Fluor_F0, out var f0) &&
            ch.TryGetValue(ChannelId.Fluor_Fm, out var fm) && fm > 0)
        {
            double v = (fm - f0) / fm;
            FvFm = v.ToString("F2");
            FvFmStatus = v >= 0.75 ? "healthy PSII" : v >= 0.60 ? "mild stress" : "stressed";
            FvFmHealthy = v >= 0.75;
            FvFmMild = v >= 0.60 && v < 0.75;
            if (ch.TryGetValue(ChannelId.AS7263_U_760, out var r760) &&
                ch.TryGetValue(ChannelId.AS7263_T_730, out var r730) && r730 > 0)
                LeafCireDisplay = $"{(r760 / r730) - 1:F2}";
        }

        var reBands = new[] { ChannelId.AS7343_F8_745, ChannelId.AS7263_T_730 };
        var re = reBands.Where(ch.ContainsKey).OrderByDescending(id => ch[id]).FirstOrDefault();
        if (re != default) { RedEdge = $"{ChannelRegistry.ById[re].WavelengthNm} nm"; RedEdgeSub = "in healthy band"; }
    }
}