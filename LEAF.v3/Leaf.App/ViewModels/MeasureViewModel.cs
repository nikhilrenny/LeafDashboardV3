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

    // ── Single sensor status/control line ────────────────────────────────────
    // One row, live registers as the single source of truth when Serial is
    // connected (no separate "friendly" number that can drift from reality —
    // that drift was exactly the gain-4x-vs-actually-9 confusion earlier).
    // Falls back to the locally-tracked friendly value only in Simulator
    // mode, where there are no real registers to read. atime/astep/int are
    // directly editable — LostFocus pushes SET immediately.
    private static SerialDevice? SerialDev => App.Get<DeviceRouter>().Current as SerialDevice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(As7343GainDisplay))]
    private string _live343GainRaw = "";
    [ObservableProperty] private string _live343Atime = "—";
    [ObservableProperty] private string _live343Astep = "—";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(As7263GainDisplay))]
    private string _live263GainRaw = "";
    [ObservableProperty] private string _live263Int = "—";

    // Guards RefreshDeviceState's own GET-driven writes to Live343Atime etc.
    // from being mistaken for a user edit and pushed straight back as a SET.
    private bool _suppressPush;

    partial void OnLive343AtimeChanged(string value) => PushIfUserEdited("343", "atime", value);
    partial void OnLive343AstepChanged(string value) => PushIfUserEdited("343", "astep", value);
    partial void OnLive263IntChanged(string value)   => PushIfUserEdited("263", "inttime", value);

    private void PushIfUserEdited(string target, string attr, string value)
    {
        if (_suppressPush) return;
        var dev = SerialDev;
        if (dev is null || !int.TryParse(value, out var v)) return;
        _ = PushAttrAndRefresh(dev, target, attr, v);
    }

    private async Task PushAttrAndRefresh(SerialDevice dev, string target, string attr, int value)
    {
        await dev.SetAttrAsync(target, attr, value);
        await RefreshDeviceState();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRefreshDeviceState))]
    private bool _liveDeviceBusy = false;

    public bool CanRefreshDeviceState => !LiveDeviceBusy;

    // Simulator-mode fallback (SimulatorDevice ignores gain entirely, this is
    // purely cosmetic/persisted). AS7343: friendly {4,16,64}. AS7263: raw
    // code 0-3 — see As7263GainInfo.
    [ObservableProperty] private int _sensorAs7343Gain;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(As7263GainDisplay))]
    private int _sensorAs7263Gain;

    public string SensorAs7263GainLabel => As7263GainInfo.Label(SensorAs7263Gain);

    public string As7343GainDisplay =>
        SerialDev is not null && int.TryParse(Live343GainRaw, out var code)
            ? $"{0.5 * Math.Pow(2, code):0.#}×"
            : $"{SensorAs7343Gain}×";

    public string As7263GainDisplay =>
        SerialDev is not null && int.TryParse(Live263GainRaw, out var code)
            ? As7263GainInfo.Label(code)
            : SensorAs7263GainLabel;

    // LED state — firmware has no GET for LED, so this reflects "what this
    // session last commanded," not verified device truth.
    [ObservableProperty] private bool _led343On;
    [ObservableProperty] private bool _led263On;

    private static string LastToken(SerialDevice.CmdResult r) =>
        r.Ok ? r.Raw.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "?" : "err";

    [RelayCommand]
    private async Task RefreshDeviceState()
    {
        var dev = SerialDev;
        if (dev is null)
        {
            _suppressPush = true;
            Live343GainRaw = Live263GainRaw = "";
            Live343Atime = Live343Astep = Live263Int = "—";
            _suppressPush = false;
            return;
        }
        LiveDeviceBusy = true;
        try
        {
            var gain343 = LastToken(await dev.GetAttrAsync("343", "gain"));
            var atime343 = LastToken(await dev.GetAttrAsync("343", "atime"));
            var astep343 = LastToken(await dev.GetAttrAsync("343", "astep"));
            var gain263 = LastToken(await dev.GetAttrAsync("263", "gain"));
            var int263 = LastToken(await dev.GetAttrAsync("263", "inttime"));

            _suppressPush = true;
            Live343GainRaw = gain343;
            Live343Atime = atime343;
            Live343Astep = astep343;
            Live263GainRaw = gain263;
            Live263Int = int263;
            _suppressPush = false;

            DeviceStateSnapshot.As7343GainRaw = gain343;
            DeviceStateSnapshot.As7343Atime = atime343;
            DeviceStateSnapshot.As7343Astep = astep343;
            DeviceStateSnapshot.As7263GainRaw = gain263;
            DeviceStateSnapshot.As7263Int = int263;
        }
        finally { LiveDeviceBusy = false; }
    }

    // AS7343's friendly {4x,16x,64x} cycle maps onto real log2 gain codes
    // {3,5,7} (as7343.h AS7343_AGAIN enum, 0=0.5x...9=256x). Reads the
    // live code first rather than trusting a locally-tracked value, so a
    // click always recovers to a known-good state even if gain drifted
    // (e.g. was left at 9/256x by Device Control).
    private static readonly int[] As7343CycleCodes = [3, 5, 7];

    [RelayCommand]
    private async Task CycleAs7343Gain()
    {
        var dev = SerialDev;
        if (dev is null) { SensorAs7343Gain = SensorAs7343Gain switch { 4 => 16, 16 => 64, _ => 4 }; return; }
        var cur = await dev.GetAttrAsync("343", "gain");
        int curCode = int.TryParse(LastToken(cur), out var c) ? c : -1;
        int idx = Array.IndexOf(As7343CycleCodes, curCode);
        int nextCode = As7343CycleCodes[(idx + 1) % As7343CycleCodes.Length];
        await dev.SetAttrAsync("343", "gain", nextCode);
        await RefreshDeviceState();
    }

    // AS7263's 4 codes are already the raw register value — no translation.
    [RelayCommand]
    private async Task CycleAs7263Gain()
    {
        var dev = SerialDev;
        if (dev is null) { SensorAs7263Gain = (SensorAs7263Gain + 1) % 4; return; }
        var cur = await dev.GetAttrAsync("263", "gain");
        int curCode = int.TryParse(LastToken(cur), out var c) ? c : -1;
        int nextCode = (Math.Max(curCode, -1) + 1) % 4;
        await dev.SetAttrAsync("263", "gain", nextCode);
        await RefreshDeviceState();
    }

    [RelayCommand]
    private async Task ToggleLed343()
    {
        var dev = SerialDev;
        if (dev is null) return;
        bool turnOn = !Led343On;
        var result = turnOn
            ? await dev.SetLedAsync("343", true, SerialDevice.LinearizeLedDrive("343", 5))
            : await dev.SetLedAsync("343", false);
        if (result.Ok) { Led343On = turnOn; DeviceStateSnapshot.Led343On = turnOn; }
    }

    [RelayCommand]
    private async Task ToggleLed263()
    {
        var dev = SerialDev;
        if (dev is null) return;
        bool turnOn = !Led263On;
        var result = turnOn
            ? await dev.SetLedAsync("263", true, SerialDevice.LinearizeLedDrive("263", 5))
            : await dev.SetLedAsync("263", false);
        if (result.Ok) { Led263On = turnOn; DeviceStateSnapshot.Led263On = turnOn; }
    }

    [ObservableProperty] private bool _sensorConfigExpanded = false;

    [RelayCommand]
    private void ToggleSensorConfig() => SensorConfigExpanded = !SensorConfigExpanded;

    private int _sessionCaptureCount = 0;
    [ObservableProperty] private string _sessionCaptureText = "—";

    public ObservableCollection<string> PreviousSpecies { get; } = [];

    public MeasureViewModel()
    {
        _ccmTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _ccmTimer.Tick += (_, _) => { _ccmTimer.Stop(); SaveCcm(); };
        _pairTarget = App.Settings.CcmCalibrationTarget;
        _sensorAs7343Gain = App.Settings.As7343Gain;
        _sensorAs7263Gain = App.Settings.As7263Gain;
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

    // Actually captures now — was previously timestamp-only (no ReadAsync
    // call, no channel data stored at all). See calibration ADR entries.
    [RelayCommand]
    private async Task TakeDarkFrame()
    {
        var channels = await _device.ReadAsync();
        _darkFrameTime = DateTime.Now;
        CaptureStore.Instance.DarkFrameTime = _darkFrameTime;
        CaptureStore.Instance.DarkFrameChannels = channels;
        RefreshFrameAges();
        ReferenceFrameTaken?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task TakeWhiteRef()
    {
        var channels = await _device.ReadAsync();
        _whiteRefTime = DateTime.Now;
        CaptureStore.Instance.WhiteFrameTime = _whiteRefTime;
        CaptureStore.Instance.WhiteFrameChannels = channels;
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
        else
        {
            FvFm = "—";
            FvFmStatus = "no fluorescence hardware";
            FvFmHealthy = FvFmMild = false;
        }

        var reBands = new[] { ChannelId.AS7343_F8_745, ChannelId.AS7263_T_730 };
        var re = reBands.Where(ch.ContainsKey).OrderByDescending(id => ch[id]).FirstOrDefault();
        if (re != default) { RedEdge = $"{ChannelRegistry.ById[re].WavelengthNm} nm"; RedEdgeSub = "in healthy band"; }
    }
}
