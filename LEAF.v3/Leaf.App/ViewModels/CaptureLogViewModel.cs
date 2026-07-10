using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Leaf.Core.Services;
using Microsoft.Win32;

namespace Leaf.ViewModels;

public sealed record CaptureLogEntry(
    DateTime Timestamp, string CaptureId,
    string As7343Gain, string As7343Atime, string As7343Astep, bool Led343,
    string As7263Gain, string As7263Int, bool Led263,
    int MaxRaw, int OkCount, int LowCount, int NearSatCount,
    IReadOnlyList<string> ChannelValues);

/// <summary>
/// One row per capture taken this session, annotated with the sensor
/// settings that were most recently known to be active (via
/// DeviceStateSnapshot — not re-queried live, to avoid adding round-trips
/// to every capture), a quick read on how that capture came out (max raw
/// count, ok/low/near-sat channel counts), and every individual channel's
/// raw value. Meant for bench tuning — "what gain/atime/astep combo
/// actually worked" — not as a replacement for History.
/// </summary>
public sealed partial class CaptureLogViewModel : ObservableObject
{
    public ObservableCollection<CaptureLogEntry> Entries { get; } = [];

    // Fixed channel order (wavelength-ascending across both sensors, then
    // fluorescence) — same order used for column headers and every row's
    // ChannelValues, so header cell N always lines up with value cell N.
    private static readonly ChannelId[] AllChannelsOrder =
    [
        ChannelId.AS7343_F1_405,  ChannelId.AS7343_F2_425,
        ChannelId.AS7343_FZ_450,  ChannelId.AS7343_F3_475,
        ChannelId.AS7343_F4_515,  ChannelId.AS7343_F5_550,
        ChannelId.AS7343_FY_555,  ChannelId.AS7343_F6_600,
        ChannelId.AS7263_R_610,   ChannelId.AS7343_FXL_640,
        ChannelId.AS7263_S_680,   ChannelId.AS7343_F7_690,
        ChannelId.AS7263_T_730,   ChannelId.AS7343_F8_745,
        ChannelId.AS7263_U_760,   ChannelId.AS7263_V_810,
        ChannelId.AS7343_NIR_855, ChannelId.AS7263_W_860,
        ChannelId.AS7343_Clear,   ChannelId.AS7343_NIR,
        ChannelId.Fluor_F0,       ChannelId.Fluor_Fm,
    ];

    public List<string> ChannelHeaders { get; } =
        AllChannelsOrder.Select(id =>
        {
            var meta = ChannelRegistry.ById[id];
            return meta.WavelengthNm.HasValue ? meta.WavelengthNm.Value.ToString() : meta.Name;
        }).ToList();

    // Same conservative 16-bit-ceiling categorization as InspectViewModel's
    // Channel Diagnostics table, kept in sync deliberately — see that
    // file's comments on why this is a ceiling, not a bench-calibrated
    // saturation point.
    private const double Noise = 0.02;
    private const double RawFullScale = 65535.0;

    public CaptureLogViewModel()
    {
        foreach (var c in CaptureStore.Instance.Captures)
            Entries.Add(BuildEntry(c));
        CaptureStore.Instance.CaptureAdded += OnCaptureAdded;
    }

    private void OnCaptureAdded(object? sender, Capture capture) =>
        Application.Current.Dispatcher.BeginInvoke(() => Entries.Add(BuildEntry(capture)));

    private static CaptureLogEntry BuildEntry(Capture capture)
    {
        int ok = 0, low = 0, nearSat = 0;
        double maxRaw = 0;
        foreach (var kv in capture.Channels)
        {
            var meta = ChannelRegistry.ById[kv.Key];
            if (meta.Source == Source.Fluorescence) continue; // not raw ADC counts
            maxRaw = Math.Max(maxRaw, kv.Value);
            double v01 = Math.Clamp(kv.Value / RawFullScale, 0.0, 1.0);
            double headroom = 1.0 - v01;
            double snr = v01 > 1e-4 ? Math.Clamp(20.0 * Math.Log10(v01 / Noise), 0.0, 50.0) : 0.0;
            if (headroom < 0.05) nearSat++;
            else if (snr < 15.0) low++;
            else ok++;
        }

        var channelValues = AllChannelsOrder
            .Select(id => capture.Channels.TryGetValue(id, out var v) ? v.ToString("F0") : "—")
            .ToList();

        return new CaptureLogEntry(
            capture.CapturedAtUtc.ToLocalTime(), capture.CaptureId,
            DeviceStateSnapshot.As7343GainRaw, DeviceStateSnapshot.As7343Atime, DeviceStateSnapshot.As7343Astep,
            DeviceStateSnapshot.Led343On,
            DeviceStateSnapshot.As7263GainRaw, DeviceStateSnapshot.As7263Int,
            DeviceStateSnapshot.Led263On,
            (int)maxRaw, ok, low, nearSat, channelValues);
    }

    [RelayCommand] private void Clear() => Entries.Clear();

    [RelayCommand]
    private void Export()
    {
        var dlg = new SaveFileDialog
        {
            FileName = $"leaf-capture-log-{DateTime.Now:yyyyMMdd-HHmmss}.csv",
            Filter = "CSV file (*.csv)|*.csv",
        };
        if (dlg.ShowDialog() != true) return;

        var sb = new StringBuilder();
        sb.Append("Time,CaptureId,As7343Gain,As7343Atime,As7343Astep,Led343,As7263Gain,As7263Int,Led263,MaxRaw,Ok,Low,NearSat");
        foreach (var h in ChannelHeaders) sb.Append(',').Append(h);
        sb.AppendLine();

        foreach (var e in Entries)
        {
            sb.Append(e.Timestamp.ToString("yyyy-MM-dd HH:mm:ss")).Append(',')
              .Append(e.CaptureId).Append(',')
              .Append(e.As7343Gain).Append(',')
              .Append(e.As7343Atime).Append(',')
              .Append(e.As7343Astep).Append(',')
              .Append(e.Led343 ? "ON" : "OFF").Append(',')
              .Append(e.As7263Gain).Append(',')
              .Append(e.As7263Int).Append(',')
              .Append(e.Led263 ? "ON" : "OFF").Append(',')
              .Append(e.MaxRaw).Append(',')
              .Append(e.OkCount).Append(',')
              .Append(e.LowCount).Append(',')
              .Append(e.NearSatCount);
            foreach (var v in e.ChannelValues) sb.Append(',').Append(v);
            sb.AppendLine();
        }

        File.WriteAllText(dlg.FileName, sb.ToString());
    }

    public void Detach() => CaptureStore.Instance.CaptureAdded -= OnCaptureAdded;
}
