using Leaf.Core;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Leaf.Core.Services;

public sealed class CaptureStore : INotifyPropertyChanged
{
    public static readonly CaptureStore Instance = new();
    private CaptureStore() { }

    private readonly List<Capture> _captures = [];
    public IReadOnlyList<Capture> Captures => _captures;

    private Capture? _selected;
    public Capture? Selected
    {
        get => _selected;
        set { _selected = value; OnPropertyChanged(); }
    }

    private DateTime? _darkFrameTime;
    private DateTime? _whiteFrameTime;
    private IReadOnlyDictionary<ChannelId, double>? _darkFrameChannels;
    private IReadOnlyDictionary<ChannelId, double>? _whiteFrameChannels;

    public DateTime? DarkFrameTime
    {
        get => _darkFrameTime;
        set { _darkFrameTime = value; OnPropertyChanged(); }
    }

    public DateTime? WhiteFrameTime
    {
        get => _whiteFrameTime;
        set { _whiteFrameTime = value; OnPropertyChanged(); }
    }

    /// <summary>Full 19-channel raw snapshot from the dark reference capture
    /// (LED off). Null until TakeDarkFrame has actually captured — was
    /// previously never populated at all (timestamp-only bug, see ADR
    /// calibration entries).</summary>
    public IReadOnlyDictionary<ChannelId, double>? DarkFrameChannels
    {
        get => _darkFrameChannels;
        set { _darkFrameChannels = value; OnPropertyChanged(); }
    }

    /// <summary>Full 19-channel raw snapshot from the white reference
    /// capture (LED on, PTFE/paper target). Null until TakeWhiteRef has
    /// actually captured.</summary>
    public IReadOnlyDictionary<ChannelId, double>? WhiteFrameChannels
    {
        get => _whiteFrameChannels;
        set { _whiteFrameChannels = value; OnPropertyChanged(); }
    }

    /// <summary>True only when both reference frames have real captured
    /// data behind them — the precondition for ReflectanceEngine to
    /// produce meaningful output.</summary>
    public bool HasCalibration => DarkFrameChannels is not null && WhiteFrameChannels is not null;

    public void Add(Capture c)
    {
        _captures.Add(c);
        CaptureSerializer.Append(c);
        Selected = c;
        OnPropertyChanged(nameof(Captures));
        CaptureAdded?.Invoke(this, c);
    }

    public void PatchCcm(string captureId, CcmReading reading)
    {
        var c = _captures.FirstOrDefault(x => x.CaptureId == captureId);
        if (c is null) return;
        c.Ccm = reading;
        CaptureSerializer.Append(c);
    }

    public void LoadFromDisk()
    {
        _captures.Clear();
        var byId = new Dictionary<string, Capture>();
        foreach (var c in CaptureSerializer.LoadAll())
            byId[c.CaptureId] = c;
        _captures.AddRange(byId.Values.OrderBy(c => c.CapturedAtUtc));
        Selected = _captures.LastOrDefault();
        OnPropertyChanged(nameof(Captures));
        OnPropertyChanged(nameof(Selected));
    }

    public event EventHandler<Capture>? CaptureAdded;
    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}
