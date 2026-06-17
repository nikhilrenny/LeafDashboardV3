using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using Leaf.Core.Services;
using Leaf.Views;
using Wpf.Ui;

namespace Leaf.ViewModels;

public partial class MeasureViewModel : ObservableObject
{
    private readonly IDevice _device = App.Get<IDevice>();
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

    public string As7343Config => $"gain {App.Settings.As7343Gain}× · {App.Settings.As7343IntegrationMs} ms";
    public string As7263Config => $"gain {App.Settings.As7263Gain}×";
    public string FluorConfig  => $"{App.Settings.FluorPulseCurrentMa} mA · {App.Settings.FluorPulseDurationMs} ms";

    public static readonly List<int> GainOptions = [4, 16, 64];

    [ObservableProperty] private bool _sensorConfigExpanded = false;
    [ObservableProperty] private int _sensorAs7343Gain;
    [ObservableProperty] private int _sensorAs7343IntMs;
    [ObservableProperty] private int _sensorAs7263Gain;
    [ObservableProperty] private int _sensorFluorCurrentMa;
    [ObservableProperty] private int _sensorFluorDurationMs;

    partial void OnSensorAs7343GainChanged(int v)    { App.Settings.As7343Gain = v;           SettingsStore.Save(App.Settings); OnPropertyChanged(nameof(As7343Config)); }
    partial void OnSensorAs7343IntMsChanged(int v)   { App.Settings.As7343IntegrationMs = v;  SettingsStore.Save(App.Settings); OnPropertyChanged(nameof(As7343Config)); }
    partial void OnSensorAs7263GainChanged(int v)    { App.Settings.As7263Gain = v;           SettingsStore.Save(App.Settings); OnPropertyChanged(nameof(As7263Config)); }
    partial void OnSensorFluorCurrentMaChanged(int v){ App.Settings.FluorPulseCurrentMa = v;  SettingsStore.Save(App.Settings); OnPropertyChanged(nameof(FluorConfig)); }
    partial void OnSensorFluorDurationMsChanged(int v){ App.Settings.FluorPulseDurationMs = v; SettingsStore.Save(App.Settings); OnPropertyChanged(nameof(FluorConfig)); }

    [RelayCommand]
    private void ToggleSensorConfig() => SensorConfigExpanded = !SensorConfigExpanded;

    [RelayCommand]
    private void CycleAs7343Gain() => SensorAs7343Gain = SensorAs7343Gain switch { 4 => 16, 16 => 64, _ => 4 };

    [RelayCommand]
    private void CycleAs7263Gain() => SensorAs7263Gain = SensorAs7263Gain switch { 4 => 16, 16 => 64, _ => 4 };

    private int _sessionCaptureCount = 0;
    [ObservableProperty] private string _sessionCaptureText = "—";

    public ObservableCollection<string> PreviousSpecies { get; } = [];

    public MeasureViewModel()
    {
        _ccmTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _ccmTimer.Tick += (_, _) => { _ccmTimer.Stop(); SaveCcm(); };
        _pairTarget = App.Settings.CcmCalibrationTarget;
        _sensorAs7343Gain    = App.Settings.As7343Gain;
        _sensorAs7343IntMs   = App.Settings.As7343IntegrationMs;
        _sensorAs7263Gain    = App.Settings.As7263Gain;
        _sensorFluorCurrentMa  = App.Settings.FluorPulseCurrentMa;
        _sensorFluorDurationMs = App.Settings.FluorPulseDurationMs;
        LoadPreviousSpecies();
    }

    private void LoadPreviousSpecies()
    {
        var species = CaptureStore.Instance.Captures
            .Select(c => c.Ccm?.Species)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s)
            .ToList();
        PreviousSpecies.Clear();
        foreach (var s in species) PreviousSpecies.Add(s!);
    }

    [RelayCommand]
    private void NavigateToInspect()
        => App.Get<INavigationService>().Navigate(typeof(InspectPage));

    [RelayCommand]
    private async Task CaptureAsync()
    {
        var channels = await _device.ReadAsync();
        var capture = new Capture { Channels = channels };
        CaptureStore.Instance.Add(capture);
        _sessionCaptureCount++;
        SessionCaptureText = $"Capture {_sessionCaptureCount} of session";
        CaptureId = capture.CaptureId;
        Timestamp = capture.CapturedAtUtc.ToLocalTime().ToString("HH:mm:ss");
        HasCapture = true;
        CcmCci = ""; CcmLeafPosition = ""; CcmNotes = "";
        CcmSpecies = App.Settings.DefaultSpecies ?? "";
        UpdateTiles(channels);
    }

    public event EventHandler? ReferenceFrameTaken;

    [RelayCommand]
    private void TakeDarkFrame()
    {
        _darkFrameTime = DateTime.Now;
        CaptureStore.Instance.DarkFrameTime = _darkFrameTime;
        RefreshFrameAges();
        ReferenceFrameTaken?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void TakeWhiteRef()
    {
        _whiteRefTime = DateTime.Now;
        CaptureStore.Instance.WhiteFrameTime = _whiteRefTime;
        RefreshFrameAges();
        ReferenceFrameTaken?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshFrameAges()
    {
        int staleMin = Math.Max(1, App.Settings.CcmStalenessMinutes);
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
        if (!string.IsNullOrWhiteSpace(CcmSpecies) && !PreviousSpecies.Contains(CcmSpecies, StringComparer.OrdinalIgnoreCase))
            PreviousSpecies.Add(CcmSpecies);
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