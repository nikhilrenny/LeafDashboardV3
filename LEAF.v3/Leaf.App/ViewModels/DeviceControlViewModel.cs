using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Leaf.Devices;

namespace Leaf.ViewModels;

/// <summary>
/// Full raw control surface for AS7343 + AS7263 — mirrors
/// tools/ams_control_center.py panel-for-panel. Talks directly to the
/// active SerialDevice; does NOT go through CaptureStore. Only meaningful
/// in Serial mode with a connected device.
///
/// Keeps DeviceStateSnapshot in sync on every successful Get/Set/LED/
/// Autogain call — this used to only happen from MeasureViewModel's own
/// controls, so anything set via this window never showed up in Capture
/// Log (every settings column read blank/OFF regardless of what was
/// actually on the device). See ADR log for the session this was found.
/// </summary>
public partial class DeviceControlViewModel : ObservableObject
{
    private static SerialDevice? Device => App.Get<DeviceRouter>().Current as SerialDevice;

    [ObservableProperty] private string _status = "Ready.";

    // ── AS7343 ────────────────────────────────────────────────────────────
    [ObservableProperty] private string _as343Gain = "";
    [ObservableProperty] private string _as343Atime = "";
    [ObservableProperty] private string _as343Astep = "";
    [ObservableProperty] private string _as343Wtime = "";
    [ObservableProperty] private string _autogainMax = "10";
    [ObservableProperty] private string _led343Drive = "5"; // friendly 1–10

    // ── AS7263 ────────────────────────────────────────────────────────────
    [ObservableProperty] private string _as263Gain = "";
    [ObservableProperty] private string _as263IntTime = "";
    [ObservableProperty] private string _led263Drive = "5"; // friendly 1–10
    [ObservableProperty] private string _calibrationText = "";

    // ── Shared plumbing ───────────────────────────────────────────────────
    private async Task RunAsync(Func<SerialDevice, Task<SerialDevice.CmdResult>> fn)
    {
        var dev = Device;
        if (dev is null) { Status = "Not connected — Serial mode + Connect required"; return; }
        Status = "Working…";
        var result = await fn(dev);
        Status = result.Ok
            ? result.Raw
            : $"ERR {result.Error ?? "unknown"}";
    }

    private static string LastToken(string raw) =>
        raw.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";

    // ── Global ────────────────────────────────────────────────────────────
    [RelayCommand] private Task Ping() => RunAsync(d => d.PingAsync());

    [RelayCommand]
    private Task Capture() => RunAsync(d => d.CaptureRawAsync());

    // ── AS7343 ────────────────────────────────────────────────────────────
    [RelayCommand]
    private Task Get343(string attr) => RunAsync(async d =>
    {
        var r = await d.GetAttrAsync("343", attr);
        if (r.Ok)
        {
            var v = LastToken(r.Raw);
            switch (attr)
            {
                case "gain":  As343Gain = v;  DeviceStateSnapshot.As7343GainRaw = v; break;
                case "atime": As343Atime = v; DeviceStateSnapshot.As7343Atime = v;   break;
                case "astep": As343Astep = v; DeviceStateSnapshot.As7343Astep = v;   break;
                case "wtime": As343Wtime = v; break; // not tracked in DeviceStateSnapshot/Capture Log yet
            }
        }
        return r;
    });

    [RelayCommand]
    private Task Set343(string attr)
    {
        var raw = attr switch
        {
            "gain"  => As343Gain,
            "atime" => As343Atime,
            "astep" => As343Astep,
            "wtime" => As343Wtime,
            _ => "",
        };
        if (!int.TryParse(raw, out var v)) { Status = $"invalid value: {raw}"; return Task.CompletedTask; }
        return RunAsync(async d =>
        {
            var r = await d.SetAttrAsync("343", attr, v);
            if (r.Ok)
            {
                switch (attr)
                {
                    case "gain":  DeviceStateSnapshot.As7343GainRaw = raw; break;
                    case "atime": DeviceStateSnapshot.As7343Atime = raw;  break;
                    case "astep": DeviceStateSnapshot.As7343Astep = raw;  break;
                }
            }
            return r;
        });
    }

    [RelayCommand]
    private Task Autogain()
    {
        var max = int.TryParse(AutogainMax, out var m) ? m : 10;
        return RunAsync(async d =>
        {
            var r = await d.AutogainAsync(max);
            // "OK AG <settled_gain>" — autogain only ever touches AS7343.
            if (r.Ok)
            {
                var settled = LastToken(r.Raw);
                As343Gain = settled;
                DeviceStateSnapshot.As7343GainRaw = settled;
            }
            return r;
        });
    }

    [RelayCommand]
    private Task Led343On()
    {
        var friendly = int.TryParse(Led343Drive, out var f) && f > 0 ? f : 5;
        return RunAsync(async d =>
        {
            var r = await d.SetLedAsync("343", true, SerialDevice.LinearizeLedDrive("343", friendly));
            if (r.Ok) DeviceStateSnapshot.Led343On = true;
            return r;
        });
    }

    [RelayCommand]
    private Task Led343Off() => RunAsync(async d =>
    {
        var r = await d.SetLedAsync("343", false);
        if (r.Ok) DeviceStateSnapshot.Led343On = false;
        return r;
    });

    // ── AS7263 ────────────────────────────────────────────────────────────
    [RelayCommand]
    private Task Get263(string attr) => RunAsync(async d =>
    {
        var r = await d.GetAttrAsync("263", attr);
        if (r.Ok)
        {
            var v = LastToken(r.Raw);
            switch (attr)
            {
                case "gain":    As263Gain = v;    DeviceStateSnapshot.As7263GainRaw = v; break;
                case "inttime": As263IntTime = v; DeviceStateSnapshot.As7263Int = v;      break;
            }
        }
        return r;
    });

    [RelayCommand]
    private Task Set263(string attr)
    {
        var raw = attr == "gain" ? As263Gain : As263IntTime;
        if (!int.TryParse(raw, out var v)) { Status = $"invalid value: {raw}"; return Task.CompletedTask; }
        return RunAsync(async d =>
        {
            var r = await d.SetAttrAsync("263", attr, v);
            if (r.Ok)
            {
                if (attr == "gain") DeviceStateSnapshot.As7263GainRaw = raw;
                else DeviceStateSnapshot.As7263Int = raw;
            }
            return r;
        });
    }

    [RelayCommand]
    private Task Led263On()
    {
        var friendly = int.TryParse(Led263Drive, out var f) && f > 0 ? f : 5;
        return RunAsync(async d =>
        {
            var r = await d.SetLedAsync("263", true, SerialDevice.LinearizeLedDrive("263", friendly));
            if (r.Ok) DeviceStateSnapshot.Led263On = true;
            return r;
        });
    }

    [RelayCommand]
    private Task Led263Off() => RunAsync(async d =>
    {
        var r = await d.SetLedAsync("263", false);
        if (r.Ok) DeviceStateSnapshot.Led263On = false;
        return r;
    });

    [RelayCommand]
    private Task ReadCalibration() => RunAsync(async d =>
    {
        var r = await d.GetCalibrationAsync();
        if (r.Ok) CalibrationText = r.Raw.Length > 7 ? r.Raw[7..] : r.Raw; // strip "OK CAL "
        return r;
    });
}
