using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Windows.Media;

namespace Leaf.ViewModels;

// ── Channel toggle item ───────────────────────────────────────────────────────
public sealed class ChannelToggleItem : ObservableObject
{
    private readonly Action _onChanged;
    public ChannelId Id { get; init; }
    public string Label { get; init; } = "";
    public SolidColorBrush Brush { get; init; } = null!;

    private bool _isEnabled;
    public bool IsEnabled
    {
        get => _isEnabled;
        set { if (SetProperty(ref _isEnabled, value)) _onChanged(); }
    }

    // Silent set: updates UI without triggering save (used for batch toggle-all)
    public void SetSilent(bool value) { _isEnabled = value; OnPropertyChanged(nameof(IsEnabled)); }

    public ChannelToggleItem(Action onChanged) => _onChanged = onChanged;
}

// ── SettingsViewModel ─────────────────────────────────────────────────────────
public partial class SettingsViewModel : ObservableObject
{
    // ── Device ──────────────────────────────────────────────────────────────
    [ObservableProperty] private bool _isSimulator = true;
    [ObservableProperty] private string _serialPort = "";
    [ObservableProperty] private bool _serialConnected;
    [ObservableProperty] private int _as7343Integration;
    [ObservableProperty] private int _as7343Gain;
    // AS7263 gain — raw register code 0-3 (1x/3.7x/16x/64x), NOT a multiplier.
    // See As7263GainInfo. ComboBox binds SelectedIndex to this directly.
    [ObservableProperty] private int _as7263Gain;
    [ObservableProperty] private int _flourPulseCurrent;
    [ObservableProperty] private int _flourPulseDuration;

    public string[] As7263GainLabels => As7263GainInfo.Labels;

    // ── Simulator ────────────────────────────────────────────────────────────
    [ObservableProperty] private double _simChlorophyll;
    [ObservableProperty] private double _simWaterStress;
    [ObservableProperty] private double _simPsii;
    [ObservableProperty] private double _simNoise;

    // ── CCM ──────────────────────────────────────────────────────────────────
    [ObservableProperty] private string _defaultSpecies = "";
    [ObservableProperty] private int _calibrationTarget;
    [ObservableProperty] private int _stalenessMinutes;

    // ── Analysis ─────────────────────────────────────────────────────────────
    [ObservableProperty] private MatrixFormula _matrixFormula;
    [ObservableProperty] private MatrixAxisOrder _matrixOrder;

    // ── Computed ─────────────────────────────────────────────────────────────
    public bool IsSerial => !IsSimulator;
    public string BuildLabel => IsSimulator ? "simulator build" : "serial build";
    public string ConnectLabel => SerialConnected ? "Connected ✓" : "Connect";

    // ── Available COM ports ───────────────────────────────────────────────────
    public ObservableCollection<string> AvailablePorts { get; } = [];

    // ── Channel groups ────────────────────────────────────────────────────────
    public ObservableCollection<ChannelToggleItem> As7343Channels { get; } = [];
    public ObservableCollection<ChannelToggleItem> As7263Channels { get; } = [];
    public ObservableCollection<ChannelToggleItem> FluorChannels { get; } = [];

    public bool As7343AllOn => As7343Channels.All(c => c.IsEnabled);
    public bool As7263AllOn => As7263Channels.All(c => c.IsEnabled);
    public bool FluorAllOn => FluorChannels.All(c => c.IsEnabled);

    // ─────────────────────────────────────────────────────────────────────────
    public SettingsViewModel()
    {
        var s = App.Settings;

        // Device — guard zeroes that mean "settings file predates this field"
        IsSimulator = s.DeviceMode == DeviceMode.Simulator;
        SerialPort = s.SerialPort ?? "";
        As7343Integration = s.As7343IntegrationMs > 0 ? s.As7343IntegrationMs : 50;
        As7343Gain = s.As7343Gain > 0 ? s.As7343Gain : 4;
        // As7263Gain is a raw code 0-3 — 0 is a legitimate value (1x), not "unset".
        // SettingsStore.Load() already migrates/defaults it, so just take it as-is.
        As7263Gain = s.As7263Gain;
        FlourPulseCurrent = s.FluorPulseCurrentMa > 0 ? s.FluorPulseCurrentMa : 700;
        FlourPulseDuration = s.FluorPulseDurationMs > 0 ? s.FluorPulseDurationMs : 500;

        // Simulator
        SimChlorophyll = s.SimChlorophyllHealth;
        SimWaterStress = s.SimWaterStress;
        SimPsii = s.SimPsiiEfficiency;
        SimNoise = s.SimNoiseLevel;

        // CCM — guard zeroes
        DefaultSpecies = s.DefaultSpecies ?? "";
        CalibrationTarget = s.CcmCalibrationTarget > 0 ? s.CcmCalibrationTarget : 20;
        StalenessMinutes = s.CcmStalenessMinutes > 0 ? s.CcmStalenessMinutes : 30;

        // Analysis
        MatrixFormula = s.MatrixFormula;
        MatrixOrder = s.MatrixOrder;

        // Channels
        BuildChannels(s.DisabledChannels);
    }

    // ── Channel build ─────────────────────────────────────────────────────────
    private void BuildChannels(HashSet<ChannelId> disabled)
    {
        void Add(ObservableCollection<ChannelToggleItem> list,
                 ChannelId id, string label, string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            list.Add(new ChannelToggleItem(OnChannelToggled)
            {
                Id = id,
                Label = label,
                Brush = b,
                // set field directly to skip save during init
            });
            list[^1].SetSilent(!disabled.Contains(id));
        }

        // AS7343
        Add(As7343Channels, ChannelId.AS7343_F1_405, "405", "#9060C8");
        Add(As7343Channels, ChannelId.AS7343_F2_425, "425", "#6850D0");
        Add(As7343Channels, ChannelId.AS7343_FZ_450, "450", "#4080D8");
        Add(As7343Channels, ChannelId.AS7343_F3_475, "475", "#2098CC");
        Add(As7343Channels, ChannelId.AS7343_F4_515, "515", "#20B840");
        Add(As7343Channels, ChannelId.AS7343_F5_550, "550", "#90C820");
        Add(As7343Channels, ChannelId.AS7343_FY_555, "555", "#A8C010");
        Add(As7343Channels, ChannelId.AS7343_F6_600, "600", "#E08818");
        Add(As7343Channels, ChannelId.AS7343_FXL_640, "640", "#D84820");
        Add(As7343Channels, ChannelId.AS7343_F7_690, "690", "#C03018");
        Add(As7343Channels, ChannelId.AS7343_F8_745, "745", "#901808");
        Add(As7343Channels, ChannelId.AS7343_NIR_855, "855", "#601010");
        Add(As7343Channels, ChannelId.AS7343_Clear, "Clr", "#707070");
        Add(As7343Channels, ChannelId.AS7343_NIR, "Flk", "#585858");

        // AS7263
        Add(As7263Channels, ChannelId.AS7263_R_610, "610", "#E07018");
        Add(As7263Channels, ChannelId.AS7263_S_680, "680", "#C83020");
        Add(As7263Channels, ChannelId.AS7263_T_730, "730", "#A01808");
        Add(As7263Channels, ChannelId.AS7263_U_760, "760", "#781010");
        Add(As7263Channels, ChannelId.AS7263_V_810, "810", "#601010");
        Add(As7263Channels, ChannelId.AS7263_W_860, "860", "#481010");

        // Fluor
        Add(FluorChannels, ChannelId.Fluor_F0, "F0", "#3A70C0");
        Add(FluorChannels, ChannelId.Fluor_Fm, "Fm", "#5088D0");
    }

    private void OnChannelToggled()
    {
        OnPropertyChanged(nameof(As7343AllOn));
        OnPropertyChanged(nameof(As7263AllOn));
        OnPropertyChanged(nameof(FluorAllOn));
        Save();
    }

    [RelayCommand]
    private void ToggleGroupAll(string group)
    {
        var channels = group switch
        {
            "AS7263" => (IEnumerable<ChannelToggleItem>)As7263Channels,
            "Fluor" => FluorChannels,
            _ => As7343Channels,
        };
        bool anyOff = channels.Any(c => !c.IsEnabled);
        foreach (var c in channels) c.SetSilent(anyOff);
        OnPropertyChanged(nameof(As7343AllOn));
        OnPropertyChanged(nameof(As7263AllOn));
        OnPropertyChanged(nameof(FluorAllOn));
        Save();
    }

    // ── Commands ──────────────────────────────────────────────────────────────
    [RelayCommand] private void SetIsSimulatorTrue() => IsSimulator = true;
    [RelayCommand] private void SetIsSimulatorFalse() => IsSimulator = false;

    [RelayCommand]
    private void RefreshPorts()
    {
        var current = SerialPort;
        AvailablePorts.Clear();
        foreach (var p in SerialDevice.GetAvailablePorts())
            AvailablePorts.Add(p);
        // Restore selection or pick first available
        if (!string.IsNullOrEmpty(current) && AvailablePorts.Contains(current))
            SerialPort = current;
        else if (AvailablePorts.Count > 0)
            SerialPort = AvailablePorts[0];
    }

    [RelayCommand]
    private void ConnectSerial()
    {
        if (string.IsNullOrEmpty(SerialPort)) return;
        var router = App.Get<DeviceRouter>();
        var serial = new SerialDevice();
        try
        {
            serial.Connect(SerialPort);
            router.Switch(serial);
            SerialConnected = serial.IsConnected;
        }
        catch
        {
            SerialConnected = false;
        }
        OnPropertyChanged(nameof(ConnectLabel));
        Save();
    }

    [RelayCommand]
    private void OpenDeviceControl() => new Views.DeviceControlWindow().Show();

    [RelayCommand]
    private void OpenCommLog() => new Views.CommLogWindow().Show();

    [RelayCommand]
    private void OpenCaptureLog() => new Views.CaptureLogWindow().Show();

    [RelayCommand]
    private void SetMatrixFormula(string f) =>
        MatrixFormula = Enum.Parse<MatrixFormula>(f);

    [RelayCommand]
    private void SetMatrixOrder(string o) =>
        MatrixOrder = Enum.Parse<MatrixAxisOrder>(o);

    // ── Save ──────────────────────────────────────────────────────────────────
    private void Save()
    {
        var s = App.Settings;
        s.DeviceMode = IsSimulator ? DeviceMode.Simulator : DeviceMode.Serial;
        s.SerialPort = SerialPort;
        s.As7343IntegrationMs = As7343Integration;
        s.As7343Gain = As7343Gain;
        s.As7263Gain = As7263Gain;
        s.FluorPulseCurrentMa = FlourPulseCurrent;
        s.FluorPulseDurationMs = FlourPulseDuration;
        s.SimChlorophyllHealth = SimChlorophyll;
        s.SimWaterStress = SimWaterStress;
        s.SimPsiiEfficiency = SimPsii;
        s.SimNoiseLevel = SimNoise;
        s.DefaultSpecies = DefaultSpecies;
        s.CcmCalibrationTarget = CalibrationTarget;
        s.CcmStalenessMinutes = StalenessMinutes;
        s.MatrixFormula = MatrixFormula;
        s.MatrixOrder = MatrixOrder;

        s.DisabledChannels.Clear();
        foreach (var c in As7343Channels.Concat(As7263Channels).Concat(FluorChannels))
            if (!c.IsEnabled) s.DisabledChannels.Add(c.Id);

        SettingsStore.Save(s);

        if (App.Get<IDevice>() is SimulatorDevice sim)
        {
            sim.ChlorophyllHealth = SimChlorophyll;
            sim.WaterStress = SimWaterStress;
            sim.PsiiEfficiency = SimPsii;
            sim.NoiseLevel = SimNoise;
        }
    }

    // ── Partial callbacks (parameter must be named 'value') ───────────────────
    partial void OnIsSimulatorChanged(bool value) { OnPropertyChanged(nameof(IsSerial)); OnPropertyChanged(nameof(BuildLabel)); OnPropertyChanged(nameof(FooterText)); 
        if (value) { App.Get<DeviceRouter>().Switch(App.Get<SimulatorDevice>()); SerialConnected = false; OnPropertyChanged(nameof(ConnectLabel)); }
        else { RefreshPorts(); }
        Save(); }
    partial void OnSerialPortChanged(string value) => Save();
    partial void OnAs7343IntegrationChanged(int value) => Save();
    partial void OnAs7343GainChanged(int value) => Save();
    partial void OnAs7263GainChanged(int value) => Save();
    partial void OnFlourPulseCurrentChanged(int value) => Save();
    partial void OnFlourPulseDurationChanged(int value) => Save();
    partial void OnSimChlorophyllChanged(double value) => Save();
    partial void OnSimWaterStressChanged(double value) => Save();
    partial void OnSimPsiiChanged(double value) => Save();
    partial void OnSimNoiseChanged(double value) => Save();
    partial void OnDefaultSpeciesChanged(string value) => Save();
    partial void OnCalibrationTargetChanged(int value) => Save();
    partial void OnStalenessMinutesChanged(int value) => Save();
    partial void OnMatrixFormulaChanged(MatrixFormula value) => Save();
    partial void OnMatrixOrderChanged(MatrixAxisOrder value) => Save();

    public string FooterText => $"LEAF Dashboard  ·  v3.0  ·  {BuildLabel}";

}
