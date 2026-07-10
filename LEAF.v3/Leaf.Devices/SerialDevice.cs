using System.IO.Ports;
using Leaf.Core;

namespace Leaf.Devices;

/// <summary>
/// UART serial device speaking the real AMS_control_test.c wire protocol —
/// plain-text, one command per line, one response per line. Mirrors
/// AMSController in tools/ams_control_center.py; port to C# kept 1:1
/// deliberately so behaviour matches the proven Python tool.
///
/// Protocol (firmware/NRF/nrf_sensortest/src/examples/AMS_control_test.c):
///   PING                        -> OK PING <fw> <version>
///   CAP                         -> OK CAP v1,v2,...,v19
///   GET <343|263> <attr>        -> OK GET <target> <attr> <value>
///   SET <343|263> <attr> <val>  -> OK SET
///   AG [max]                    -> OK AG <settled_gain>
///   LED <343|263> ON [drive]    -> OK LED
///   LED <343|263> OFF           -> OK LED
///   CAL                         -> OK CAL f1,f2,f3,f4,f5,f6
///   (anything else)             -> ERR <reason>
///
/// Only one command may be in flight at a time (enforced by _lock) — the
/// firmware itself is single-threaded over one UART line buffer.
/// </summary>
public sealed class SerialDevice : IDevice, IDisposable
{
    private SerialPort? _port;
    private readonly SemaphoreSlim _lock = new(1, 1);

    // ── IDevice ───────────────────────────────────────────────────────────────
    public bool IsConnected => _port?.IsOpen == true;
    public string DeviceLabel => _port?.PortName ?? "Serial";

    // ── Lifecycle ─────────────────────────────────────────────────────────────
    public void Connect(string portName, int baudRate = 115200)
    {
        _port?.Close();
        _port?.Dispose();
        _port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
        {
            NewLine      = "\n",
            ReadTimeout  = 5000,   // ms — firmware CAP can take ~400ms+, leave headroom
            WriteTimeout = 2000,
            Encoding     = System.Text.Encoding.UTF8,
            DtrEnable    = true,   // firmware blocks in its boot loop (blinking red LED)
                                   // until it sees DTR asserted over USB CDC — .NET's
                                   // SerialPort defaults this to false, so without it
                                   // Open() "succeeds" but the board never reaches READY.
        };
        _port.Open();
    }

    public void Disconnect() => _port?.Close();

    public void Dispose()
    {
        _port?.Close();
        _port?.Dispose();
        _lock.Dispose();
    }

    // ── Comm log — feeds a separate popup log window ─────────────────────────
    // LogEntry fires from a background thread (Task.Run below) — subscribers
    // must marshal to the UI thread themselves (Dispatcher.Invoke) before
    // touching any WPF collection/control. RecentLog gives a freshly-opened
    // log window immediate history instead of starting blank.
    public sealed record CommLogEntry(DateTime Timestamp, string Direction, string Text);

    public event Action<CommLogEntry>? LogEntry;

    private readonly object _logGate = new();
    private readonly Queue<CommLogEntry> _logBuffer = new();
    private const int LogCapacity = 500;

    public IReadOnlyList<CommLogEntry> RecentLog
    {
        get { lock (_logGate) return _logBuffer.ToArray(); }
    }

    private void Log(string direction, string text)
    {
        var entry = new CommLogEntry(DateTime.Now, direction, text);
        lock (_logGate)
        {
            _logBuffer.Enqueue(entry);
            while (_logBuffer.Count > LogCapacity) _logBuffer.Dequeue();
        }
        LogEntry?.Invoke(entry);
    }

    // ── Raw command result ───────────────────────────────────────────────────
    public sealed record CmdResult(bool Ok, string Raw, string? Error = null);

    private async Task<CmdResult> SendAsync(string line, CancellationToken ct = default)
    {
        if (!IsConnected) return new CmdResult(false, "", "not connected");

        await _lock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                _port!.DiscardInBuffer();
                Log("TX", line);
                _port.WriteLine(line);
                string raw;
                try { raw = _port.ReadLine(); }
                catch (TimeoutException) { Log("RX", "<timeout>"); return new CmdResult(false, "", "timeout"); }

                raw = raw.Trim();
                Log("RX", raw);
                if (raw.StartsWith("ERR", StringComparison.Ordinal))
                    return new CmdResult(false, raw, raw.Length > 4 ? raw[4..] : "");
                return new CmdResult(raw.StartsWith("OK", StringComparison.Ordinal), raw);
            }, ct);
        }
        catch (OperationCanceledException) { return new CmdResult(false, "", "cancelled"); }
        catch (InvalidOperationException)  { return new CmdResult(false, "", "port closed"); }
        finally { _lock.Release(); }
    }

    // ── Control surface — mirrors AMSController methods 1:1 ─────────────────
    public Task<CmdResult> PingAsync(CancellationToken ct = default) => SendAsync("PING", ct);

    /// <summary>Raw CAP for display in the Device Control panel only — does
    /// NOT go through Capture/CaptureStore. Real captures still go through
    /// IDevice.ReadAsync via the normal Measure-tab flow.</summary>
    public Task<CmdResult> CaptureRawAsync(CancellationToken ct = default) => SendAsync("CAP", ct);

    public Task<CmdResult> AutogainAsync(int maxGain = 10, CancellationToken ct = default) =>
        SendAsync($"AG {maxGain}", ct);

    public Task<CmdResult> GetAttrAsync(string target, string attr, CancellationToken ct = default) =>
        SendAsync($"GET {Code(target)} {attr}", ct);

    public Task<CmdResult> SetAttrAsync(string target, string attr, int value, CancellationToken ct = default) =>
        SendAsync($"SET {Code(target)} {attr} {value}", ct);

    public Task<CmdResult> SetLedAsync(string target, bool on, int? drive = null, CancellationToken ct = default) =>
        SendAsync(on
            ? (drive.HasValue ? $"LED {Code(target)} ON {drive}" : $"LED {Code(target)} ON")
            : $"LED {Code(target)} OFF", ct);

    public Task<CmdResult> GetCalibrationAsync(CancellationToken ct = default) => SendAsync("CAL", ct);

    private static string Code(string target) => target switch
    {
        "as7343" or "343" => "343",
        "as7263" or "263" => "263",
        _ => target,
    };

    /// <summary>Maps a friendly 1–10 drive scale onto each chip's real
    /// LED_DRIVE register range — AS7343 is 7-bit (0–127), AS7263 is
    /// 2-bit (0–3). Matches linearize_led_drive() in ams_control_center.py.</summary>
    public static int LinearizeLedDrive(string target, int friendly)
    {
        friendly = Math.Clamp(friendly, 1, 10);
        int rawMax = (target is "as7343" or "343") ? 127 : 3;
        return (int)Math.Round((friendly - 1) / 9.0 * rawMax);
    }

    // ── IDevice.ReadAsync — issues CAP, parses the 19-value CSV response ────
    public async Task<IReadOnlyDictionary<ChannelId, double>> ReadAsync(CancellationToken ct = default)
    {
        var result = await SendAsync("CAP", ct);
        return result.Ok ? ParseCapture(result.Raw) : new Dictionary<ChannelId, double>();
    }

    // CAP response order — see as7343_map[] + the AS7263 loop in
    // AMS_control_test.c:
    //   13 AS7343 values: F1,F2,FZ,F3,F4,F5,FY,F6,FXL,F7,F8,Clear(VIS_1),NIR_855
    //   6  AS7263 values: R(610),S(680),T(730),U(760),V(810),W(860)
    // Fluorescence (F0/Fm) is never sent — no fluorescence firmware yet, so
    // those keys are simply absent; Capture's dictionary model tolerates that.
    // NOTE: "Clear" here is the AS7343's broadband VIS_1 duplicate channel
    // from its SMUX readout cycle, not a literally-named Clear register —
    // see ADR 013. The true Flicker-Detect (FD) channel is never sent at all.
    private static readonly ChannelId[] CaptureOrder =
    [
        ChannelId.AS7343_F1_405, ChannelId.AS7343_F2_425, ChannelId.AS7343_FZ_450,
        ChannelId.AS7343_F3_475, ChannelId.AS7343_F4_515, ChannelId.AS7343_F5_550,
        ChannelId.AS7343_FY_555, ChannelId.AS7343_F6_600, ChannelId.AS7343_FXL_640,
        ChannelId.AS7343_F7_690, ChannelId.AS7343_F8_745, ChannelId.AS7343_Clear,
        ChannelId.AS7343_NIR_855,
        ChannelId.AS7263_R_610, ChannelId.AS7263_S_680, ChannelId.AS7263_T_730,
        ChannelId.AS7263_U_760, ChannelId.AS7263_V_810, ChannelId.AS7263_W_860,
    ];

    private static IReadOnlyDictionary<ChannelId, double> ParseCapture(string raw)
    {
        // raw: "OK CAP 123,456,...,789"
        var result = new Dictionary<ChannelId, double>();
        var afterCmd = raw.Length > 7 ? raw[7..] : ""; // strip "OK CAP "
        var parts = afterCmd.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (int i = 0; i < parts.Length && i < CaptureOrder.Length; i++)
            if (double.TryParse(parts[i], out var v))
                result[CaptureOrder[i]] = v;
        return result;
    }

    // ── Utilities ─────────────────────────────────────────────────────────────
    /// <summary>Returns available COM port names, sorted.</summary>
    public static string[] GetAvailablePorts() =>
        SerialPort.GetPortNames().OrderBy(p => p).ToArray();
}
