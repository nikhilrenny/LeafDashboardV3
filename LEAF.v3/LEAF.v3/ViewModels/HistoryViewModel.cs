using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Leaf.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Media;

namespace Leaf.ViewModels;

public sealed class MiniBar
{
    public double Height { get; init; }
    public SolidColorBrush Fill { get; init; } = null!;
}

public sealed class CaptureRow
{
    public required string CaptureId { get; init; }
    public required string TimeText { get; init; }
    public required string DateGroup { get; init; }
    public required string FvFmText { get; init; }
    public required string StatusText { get; init; }
    public required SolidColorBrush StatusBrush { get; init; }
    public required string CcmText { get; init; }
    public required bool HasCcm { get; init; }
    public required IReadOnlyList<MiniBar> MiniSpectrum { get; init; }
    public required Capture Source { get; init; }
}

public partial class HistoryViewModel : ObservableObject
{
    // ── Shared brushes ──
    private static readonly SolidColorBrush SGreen = Frz(Color.FromRgb(29, 158, 117));
    private static readonly SolidColorBrush SAmber = Frz(Color.FromRgb(186, 117, 23));
    private static readonly SolidColorBrush SRed = Frz(Color.FromRgb(216, 90, 48));
    private static readonly SolidColorBrush SGray = Frz(Color.FromRgb(154, 154, 154));

    private static readonly (ChannelId Id, SolidColorBrush Brush)[] _specCh =
    [
        (ChannelId.AS7343_F4_515,  Frz(Color.FromRgb(100, 220,  80))),
        (ChannelId.AS7343_FY_555,  Frz(Color.FromRgb(160, 220,  50))),
        (ChannelId.AS7263_R_610,   Frz(Color.FromRgb(240, 160,  40))),
        (ChannelId.AS7343_F7_690,  Frz(Color.FromRgb(220,  60,  40))),
        (ChannelId.AS7263_T_730,   Frz(Color.FromRgb(160,  30,  30))),
        (ChannelId.AS7263_U_760,   Frz(Color.FromRgb(100,  20,  60))),
    ];

    private readonly ObservableCollection<CaptureRow> _allRows = [];
    public ICollectionView FilteredView { get; }

    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private string _quickFilter = "All";
    [ObservableProperty] private string _statsText = "0 captures";

    public HistoryViewModel()
    {
        var cvs = new CollectionViewSource { Source = _allRows };
        cvs.GroupDescriptions.Add(new PropertyGroupDescription(nameof(CaptureRow.DateGroup)));
        FilteredView = cvs.View;
        FilteredView.Filter = FilterPredicate;

        CaptureStore.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(CaptureStore.Captures) or nameof(CaptureStore.Selected))
                Rebuild();
        };
        Rebuild();
    }

    partial void OnSearchTextChanged(string _) => FilteredView.Refresh();
    partial void OnQuickFilterChanged(string _) => FilteredView.Refresh();

    [RelayCommand] private void SetFilter(string f) => QuickFilter = f;

    [RelayCommand]
    private void SelectCapture(CaptureRow row)
        => CaptureStore.Instance.Selected = row.Source;

    private bool FilterPredicate(object obj)
    {
        if (obj is not CaptureRow r) return false;
        if (!string.IsNullOrWhiteSpace(SearchText) &&
            !r.CaptureId.Contains(SearchText, StringComparison.OrdinalIgnoreCase) &&
            !(r.Source.Species?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false))
            return false;
        return QuickFilter switch
        {
            "CCM" => r.HasCcm,
            "Stressed" => r.StatusText is "mild stress" or "stressed",
            _ => true,
        };
    }

    private void Rebuild()
    {
        _allRows.Clear();
        var captures = CaptureStore.Instance.Captures;
        foreach (var c in captures.OrderByDescending(x => x.CapturedAtUtc))
            _allRows.Add(BuildRow(c));
        int ccm = captures.Count(c => c.Ccm?.Cci.HasValue == true);
        StatsText = $"{captures.Count} captures · {ccm} CCM pairs";
        FilteredView.Refresh();
    }

    private static CaptureRow BuildRow(Capture c)
    {
        var ch = c.Channels;
        var fvfmText = "—";
        var statusText = "—";
        var statusBrush = SGray;

        if (ch.TryGetValue(ChannelId.Fluor_F0, out var f0) &&
            ch.TryGetValue(ChannelId.Fluor_Fm, out var fm) && fm > 0)
        {
            double v = (fm - f0) / fm;
            fvfmText = v.ToString("F2");
            statusText = v >= 0.75 ? "healthy" : v >= 0.60 ? "mild stress" : "stressed";
            statusBrush = v >= 0.75 ? SGreen : v >= 0.60 ? SAmber : SRed;
        }

        var local = c.CapturedAtUtc.ToLocalTime();
        var today = DateTime.Today;
        var group = local.Date == today ? "Today"
                  : local.Date == today.AddDays(-1) ? "Yesterday"
                  : local.ToString("dddd d MMM yyyy");

        bool hasCcm = c.Ccm?.Cci.HasValue == true;
        string ccmText = hasCcm ? $"CCM {c.Ccm!.Cci!.Value:F1}" : "";

        double maxVal = _specCh.Max(s => ch.TryGetValue(s.Id, out var v) ? v : 0);
        if (maxVal == 0) maxVal = 1;
        var bars = _specCh.Select(s =>
        {
            ch.TryGetValue(s.Id, out var val);
            return new MiniBar { Height = Math.Max(2, val / maxVal * 24), Fill = s.Brush };
        }).ToList();

        return new CaptureRow
        {
            CaptureId = c.CaptureId,
            TimeText = local.ToString("HH:mm:ss"),
            DateGroup = group,
            FvFmText = fvfmText,
            StatusText = statusText,
            StatusBrush = statusBrush,
            CcmText = ccmText,
            HasCcm = hasCcm,
            MiniSpectrum = bars,
            Source = c,
        };
    }

    private static SolidColorBrush Frz(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
}