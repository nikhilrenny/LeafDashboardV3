using System.IO.Ports;
using System.Text.Json;
using Leaf.Core;

namespace Leaf.Devices;

/// <summary>
/// UART serial device — line-delimited JSON, one in-flight command at a time.
/// Protocol: see docs/v1_protocol.md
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
            ReadTimeout  = 5000,   // ms — throws TimeoutException on stall
            WriteTimeout = 2000,
            Encoding     = System.Text.Encoding.UTF8,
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

    // ── IDevice.ReadAsync ─────────────────────────────────────────────────────
    public async Task<IReadOnlyDictionary<ChannelId, double>> ReadAsync(
        CancellationToken ct = default)
    {
        if (!IsConnected)
            return new Dictionary<ChannelId, double>();

        await _lock.WaitAsync(ct);
        try
        {
            var line = await Task.Run(() =>
            {
                _port!.WriteLine("{\"cmd\":\"read\"}");
                return _port.ReadLine();          // blocks up to ReadTimeout ms
            }, ct);

            return ParseResponse(line);
        }
        catch (OperationCanceledException) { return new Dictionary<ChannelId, double>(); }
        catch (TimeoutException)           { return new Dictionary<ChannelId, double>(); }
        catch (InvalidOperationException)  { return new Dictionary<ChannelId, double>(); } // port closed mid-read
        finally { _lock.Release(); }
    }

    // ── Utilities ─────────────────────────────────────────────────────────────
    /// <summary>Returns available COM port names, sorted.</summary>
    public static string[] GetAvailablePorts() =>
        SerialPort.GetPortNames().OrderBy(p => p).ToArray();

    // ── Response parsing ──────────────────────────────────────────────────────
    private static IReadOnlyDictionary<ChannelId, double> ParseResponse(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line.Trim());
            var root = doc.RootElement;

            if (!root.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
                return new Dictionary<ChannelId, double>();

            var result = new Dictionary<ChannelId, double>();
            foreach (var (key, id) in ChannelKeyMap)
                if (root.TryGetProperty(key, out var val))
                    result[id] = val.GetDouble();

            return result;
        }
        catch (JsonException) { return new Dictionary<ChannelId, double>(); }
    }

    // JSON key → ChannelId mapping (matches v1_protocol.md short-key table)
    private static readonly (string Key, ChannelId Id)[] ChannelKeyMap =
    [
        ("F1",     ChannelId.AS7343_F1_405),
        ("F2",     ChannelId.AS7343_F2_425),
        ("FZ",     ChannelId.AS7343_FZ_450),
        ("F3",     ChannelId.AS7343_F3_475),
        ("F4",     ChannelId.AS7343_F4_515),
        ("F5",     ChannelId.AS7343_F5_550),
        ("FY",     ChannelId.AS7343_FY_555),
        ("F6",     ChannelId.AS7343_F6_600),
        ("FXL",    ChannelId.AS7343_FXL_640),
        ("F7",     ChannelId.AS7343_F7_690),
        ("F8",     ChannelId.AS7343_F8_745),
        ("NIR855", ChannelId.AS7343_NIR_855),
        ("Clr",    ChannelId.AS7343_Clear),
        ("NIR",    ChannelId.AS7343_NIR),
        ("R",      ChannelId.AS7263_R_610),
        ("S",      ChannelId.AS7263_S_680),
        ("T",      ChannelId.AS7263_T_730),
        ("U",      ChannelId.AS7263_U_760),
        ("V",      ChannelId.AS7263_V_810),
        ("W",      ChannelId.AS7263_W_860),
        ("F0",     ChannelId.Fluor_F0),
        ("Fm",     ChannelId.Fluor_Fm),
    ];
}
