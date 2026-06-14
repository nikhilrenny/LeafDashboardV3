using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Leaf.Services;

namespace Leaf.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    // ── Device ──
    [ObservableProperty] private bool   _isSimulator = true;
    [ObservableProperty] private string _serialPort  = "";
    [ObservableProperty] private int    _as7343Integration;
    [ObservableProperty] private int    _as7343Gain;
    [ObservableProperty] private int    _as7263Gain;
    [ObservableProperty] private int    _flourPulseCurrent;
    [ObservableProperty] private int    _flourPulseDuration;

    // ── Simulator ──
    [ObservableProperty] private double _simChlorophyll;
    [ObservableProperty] private double _simWaterStress;
    [ObservableProperty] private double _simPsii;
    [ObservableProperty] private double _simNoise;

    // ── CCM ──
    [ObservableProperty] private string _defaultSpecies   = "";
    [ObservableProperty] private int    _calibrationTarget;
    [ObservableProperty] private int    _stalenessMinutes;

    public bool IsSerial => !IsSimulator;

    public SettingsViewModel()
    {
        var s = App.Settings;
        IsSimulator          = s.DeviceMode == DeviceMode.Simulator;
        SerialPort           = s.SerialPort ?? "";
        As7343Integration    = s.As7343IntegrationMs;
        As7343Gain           = s.As7343Gain;
        As7263Gain           = s.As7263Gain;
        FlourPulseCurrent    = s.FluorPulseCurrentMa;
        FlourPulseDuration   = s.FluorPulseDurationMs;
        SimChlorophyll       = s.SimChlorophyllHealth;
        SimWaterStress       = s.SimWaterStress;
        SimPsii              = s.SimPsiiEfficiency;
        SimNoise             = s.SimNoiseLevel;
        DefaultSpecies       = s.DefaultSpecies ?? "";
        CalibrationTarget    = s.CcmCalibrationTarget;
        StalenessMinutes     = s.CcmStalenessMinutes;
    }

    [RelayCommand] private void SetIsSimulatorTrue()  => IsSimulator = true;
    [RelayCommand] private void SetIsSimulatorFalse() => IsSimulator = false;

    private void Save()
    {
        var s = App.Settings;
        s.DeviceMode           = IsSimulator ? DeviceMode.Simulator : DeviceMode.Serial;
        s.SerialPort           = SerialPort;
        s.As7343IntegrationMs  = As7343Integration;
        s.As7343Gain           = As7343Gain;
        s.As7263Gain           = As7263Gain;
        s.FluorPulseCurrentMa  = FlourPulseCurrent;
        s.FluorPulseDurationMs = FlourPulseDuration;
        s.SimChlorophyllHealth = SimChlorophyll;
        s.SimWaterStress       = SimWaterStress;
        s.SimPsiiEfficiency    = SimPsii;
        s.SimNoiseLevel        = SimNoise;
        s.DefaultSpecies       = DefaultSpecies;
        s.CcmCalibrationTarget = CalibrationTarget;
        s.CcmStalenessMinutes  = StalenessMinutes;
        SettingsStore.Save(s);

        if (App.Get<IDevice>() is SimulatorDevice sim)
        {
            sim.ChlorophyllHealth = SimChlorophyll;
            sim.WaterStress       = SimWaterStress;
            sim.PsiiEfficiency    = SimPsii;
            sim.NoiseLevel        = SimNoise;
        }
    }

    partial void OnIsSimulatorChanged(bool _)
    {
        OnPropertyChanged(nameof(IsSerial));
        Save();
    }

    partial void OnSerialPortChanged(string _)         => Save();
    partial void OnAs7343IntegrationChanged(int _)     => Save();
    partial void OnAs7343GainChanged(int _)            => Save();
    partial void OnAs7263GainChanged(int _)            => Save();
    partial void OnFlourPulseCurrentChanged(int _)     => Save();
    partial void OnFlourPulseDurationChanged(int _)    => Save();
    partial void OnSimChlorophyllChanged(double _)     => Save();
    partial void OnSimWaterStressChanged(double _)     => Save();
    partial void OnSimPsiiChanged(double _)            => Save();
    partial void OnSimNoiseChanged(double _)           => Save();
    partial void OnDefaultSpeciesChanged(string _)     => Save();
    partial void OnCalibrationTargetChanged(int _)     => Save();
    partial void OnStalenessMinutesChanged(int _)      => Save();
}
