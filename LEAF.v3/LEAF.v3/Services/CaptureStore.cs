using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Leaf.Services;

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

    public void Add(Capture c)
    {
        _captures.Add(c);
        CaptureSerializer.Append(c);
        Selected = c;
        OnPropertyChanged(nameof(Captures));
    }

    public void PatchCcm(string captureId, CcmReading reading)
    {
        var c = _captures.FirstOrDefault(x => x.CaptureId == captureId);
        if (c is null) return;
        c.Ccm = reading;
        CaptureSerializer.Append(c);   // last-record-wins
    }

    public void LoadFromDisk()
    {
        _captures.Clear();
        // Deduplicate: last occurrence of each CaptureId wins
        var byId = new Dictionary<string, Capture>();
        foreach (var c in CaptureSerializer.LoadAll())
            byId[c.CaptureId] = c;
        _captures.AddRange(byId.Values.OrderBy(c => c.CapturedAtUtc));
        Selected = _captures.LastOrDefault();
        OnPropertyChanged(nameof(Captures));
        OnPropertyChanged(nameof(Selected));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}