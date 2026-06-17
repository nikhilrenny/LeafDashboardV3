using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Leaf.Views;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Media;
using System.IO;
using System.Text;
using Wpf.Ui;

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
    private const int DefaultPageSize = 20;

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
                _ = LoadDefaultAsync();
        };
        _ = LoadDefaultAsync();
    }

    // ── Default view: last 20, disk I/O off UI thread ──────────────────────
    private async Task LoadDefaultAsync()
    {
        var rows = await Task.Run(() =>
        {
            var captures = CaptureStore.Instance.Captures; // disk load happens here
            UpdateStats(captures);
            return captures
                .OrderByDescending(x => x.CapturedAtUtc)
                .Take(DefaultPageSize)
                .Select(BuildRow)
                .ToList();
        });

        ApplyRows(rows);
    }

    // ── Search: runs against full capture list ─────────────────────────────
    private async Task SearchAsync(string query)
    {
        var rows = await Task.Run(() =>
        {
            var captures = CaptureStore.Instance.Captures; // already cached after first load
            return captures
                .OrderByDescending(x => x.CapturedAtUtc)
                .Where(c =>
                    c.CaptureId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (c.Species?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
                .Select(BuildRow)
                .ToList();
        });

        ApplyRows(rows);
    }

    private void ApplyRows(List<CaptureRow> rows)
    {
        _allRows.Clear();
        foreach (var r in rows) _allRows.Add(r);
        FilteredView.Refresh();
    }

    private void UpdateStats(IReadOnlyList<Capture> captures)
    {
        int ccm = captures.Count(c => c.Ccm?.Cci.HasValue == true);
        // Marshal to UI thread
        System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
            StatsText = $"{captures.Count} captures · {ccm} CCM pairs");
    }

    // ── Filter predicate: QuickFilter only (text search rebuilds _allRows) ─
    private bool FilterPredicate(object obj)
    {
        if (obj is not CaptureRow r) return false;
        return QuickFilter switch
        {
            "CCM" => r.HasCcm,
            "Stressed" => r.StatusText is "mild stress" or "stressed",
            _ => true,
        };
    }

    partial void OnSearchTextChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            _ = LoadDefaultAsync();
        else
            _ = SearchAsync(value);
    }

    partial void OnQuickFilterChanged(string value) => FilteredView.Refresh();

    [RelayCommand] private void SetFilter(string f) => QuickFilter = f;

    [RelayCommand]
    private void SelectCapture(CaptureRow row)
    {
        CaptureStore.Instance.Selected = row.Source;
        App.Get<INavigationService>().Navigate(typeof(InspectPage));
    }

    [RelayCommand]
    private void ExportCsv()
    {
        var captures = CaptureStore.Instance.Captures;
        if (!captures.Any()) return;

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"leaf_export_{DateTime.Now:yyyyMMdd_HHmmss}",
            DefaultExt = ".csv",
            Filter = "CSV files|*.csv",
        };
        if (dlg.ShowDialog() != true) return;

        var columns = new[]
        {
            ChannelId.AS7343_F1_405,  ChannelId.AS7343_F2_425,  ChannelId.AS7343_FZ_450,
            ChannelId.AS7343_F3_475,  ChannelId.AS7343_F4_515,  ChannelId.AS7343_F5_550,
            ChannelId.AS7343_FY_555,  ChannelId.AS7343_F6_600,  ChannelId.AS7263_R_610,
            ChannelId.AS7343_FXL_640, ChannelId.AS7263_S_680,   ChannelId.AS7343_F7_690,
            ChannelId.AS7263_T_730,   ChannelId.AS7343_F8_745,  ChannelId.AS7263_U_760,
            ChannelId.AS7263_V_810,   ChannelId.AS7343_NIR_855, ChannelId.AS7263_W_860,
            ChannelId.Fluor_F0,       ChannelId.Fluor_Fm,
        };

        var sb = new StringBuilder();
        sb.Append("capture_id,captured_at_utc,species,leaf_position,notes,ccm_cci");
        foreach (var id in columns) sb.Append($",{id}");
        sb.AppendLine();

        foreach (var c in captures.OrderBy(x => x.CapturedAtUtc))
        {
            sb.Append($"{c.CaptureId},{c.CapturedAtUtc:o}");
            sb.Append($",{Esc(c.Ccm?.Species)},{Esc(c.Ccm?.LeafPosition)},{Esc(c.Ccm?.Notes)}");
            sb.Append($",{c.Ccm?.Cci?.ToString("F1") ?? ""}");
            foreach (var id in columns)
                sb.Append($",{(c.Channels.TryGetValue(id, out var v) ? v.ToString("F4") : "")}");
            sb.AppendLine();
        }

        File.WriteAllText(dlg.FileName, sb.ToString());
    }

    private static string Esc(string? s) =>
        string.IsNullOrEmpty(s) ? "" : s.Contains(',') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;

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