using System.Windows.Controls;
using System.Windows.Media;
using ScottPlot;
using ScottPlot.Plottables;
using Leaf.ViewModels;

namespace Leaf.Views;

public partial class MeasurePage : Page
{
    private static readonly ChannelId[] SpectralChannels =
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
    ];

    private readonly Dictionary<double, double> _wlToX = new();
    private bool _chartUnlocked = false;

    public MeasurePage()
    {
        InitializeComponent();
        ApplyTheme();
        SpectrumPlot.Visibility = System.Windows.Visibility.Hidden;
        CaptureStore.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CaptureStore.Selected))
            {
                _chartUnlocked = true;
                Dispatcher.Invoke(RefreshChart);
            }
        };
        CaptureStore.Instance.CaptureAdded += (_, _) => _chartUnlocked = true;
        if (DataContext is MeasureViewModel vm)
            vm.ReferenceFrameTaken += (_, _) => { _chartUnlocked = true; Dispatcher.Invoke(RefreshChart); };
        RefreshChart();
    }

    private void ApplyTheme()
    {
        var plot = SpectrumPlot.Plot;
        plot.FigureBackground.Color = ScottPlot.Color.FromARGB(0);
        plot.DataBackground.Color = ScottPlot.Color.FromARGB(0);
        plot.Grid.MajorLineColor = ScottPlot.Color.FromARGB(0x18_FF_FF_FF);
        plot.Axes.Top.IsVisible = false;
        plot.Axes.Right.IsVisible = false;
        plot.Axes.Bottom.Label.IsVisible = false;
        SpectrumPlot.Background = Brushes.Transparent;
        SpectrumPlot.UserInputProcessor.IsEnabled = false;
    }

    private void RefreshChart()
    {
        var plot = SpectrumPlot.Plot;
        plot.Clear();
        _wlToX.Clear();

        var capture = CaptureStore.Instance.Selected;
        if (capture is null || !_chartUnlocked) { SpectrumPlot.Refresh(); return; }
        SpectrumPlot.Visibility = System.Windows.Visibility.Visible;

        var bars = new List<Bar>();
        double x = 0;
        foreach (var id in SpectralChannels)
        {
            if (!capture.Channels.TryGetValue(id, out var value)) continue;
            var meta = ChannelRegistry.ById[id];
            bars.Add(new Bar
            {
                Position = x,
                Value = value,
                FillColor = WavelengthToColor(meta.WavelengthNm ?? 700)
                                .WithAlpha(meta.Source == Source.AS7263 ? 0.65f : 1f),
                Size = 0.85,
                LineWidth = 0,
            });
            if (meta.WavelengthNm.HasValue) _wlToX[(double)meta.WavelengthNm.Value] = x;
            x += 1.0;
        }

        plot.Add.Bars(bars);
        plot.Axes.SetLimitsX(-0.8, x - 0.2);

        plot.Axes.Bottom.TickLabelStyle.IsVisible = false;
        plot.Axes.Bottom.MajorTickStyle.Length = 0;
        plot.Axes.Bottom.MinorTickStyle.Length = 0;
        plot.Axes.Left.IsVisible = false;
        // Bar.Value is the raw sensor register count, not a pre-normalized
        // 0-1 reflectance fraction — a fixed 0-1.05 Y range clips almost
        // every real capture flat (either at the ceiling for any non-trivial
        // count, or flat-zero for a near-dark/LED-off capture). Autoscale to
        // the capture's own max instead, so bar heights reflect real
        // relative magnitude. 1.35x (not 1.15x) leaves headroom for the
        // marker circle + label text drawn above the tallest bar (peak/
        // trough/inflect annotations) so they don't clip against the plot
        // edge. Floor of 1.0 avoids a degenerate zero-height scale on an
        // all-zero (e.g. LED off) capture.
        double maxVal = bars.Count > 0 ? bars.Max(b => b.Value) : 0;
        plot.Axes.SetLimitsY(0, Math.Max(maxVal * 1.35, 1.0));

        DrawAnnotations(plot, capture.Channels);
        SpectrumPlot.Refresh();
    }

    private void DrawAnnotations(Plot plot, IReadOnlyDictionary<ChannelId, double> ch)
    {
        var peakColor = new ScottPlot.Color(0x1D, 0x9E, 0x75);
        var troughColor = new ScottPlot.Color(0xD8, 0x5A, 0x30);
        var inflColor = new ScottPlot.Color(0xBA, 0x75, 0x17);
        var zoneColor = new ScottPlot.Color(0x1D, 0x9E, 0x75, 28);
        var nirColor = new ScottPlot.Color(0x1D, 0x76, 0x9E, 220);

        var greenBands = new[] { ChannelId.AS7343_F4_515, ChannelId.AS7343_F5_550,
                                  ChannelId.AS7343_FY_555, ChannelId.AS7343_F6_600 };
        var peak = greenBands.Where(ch.ContainsKey).OrderByDescending(id => ch[id]).FirstOrDefault();
        if (peak != default && ChannelRegistry.ById[peak].WavelengthNm is int pw && _wlToX.TryGetValue(pw, out var xP))
            DrawMarker(plot, xP, ch[peak], peakColor, $"peak {pw}");

        var redBands = new[] { ChannelId.AS7343_FXL_640, ChannelId.AS7263_S_680, ChannelId.AS7343_F7_690 };
        var trough = redBands.Where(ch.ContainsKey).OrderBy(id => ch[id]).FirstOrDefault();
        if (trough != default && ChannelRegistry.ById[trough].WavelengthNm is int tw && _wlToX.TryGetValue(tw, out var xT))
            DrawMarker(plot, xT, ch[trough], troughColor, $"trough {tw}");

        var reBands = new[] { ChannelId.AS7343_F8_745, ChannelId.AS7263_T_730 };
        var re = reBands.Where(ch.ContainsKey).OrderByDescending(id => ch[id]).FirstOrDefault();
        if (re != default && ChannelRegistry.ById[re].WavelengthNm is int rw && _wlToX.TryGetValue(rw, out var xR))
            DrawMarker(plot, xR, ch[re], inflColor, $"inflect {rw}");

        if (TryNearestX(700, out var xLo) && TryNearestX(730, out var xHi))
        {
            var span = plot.Add.HorizontalSpan(xLo - 0.5, xHi + 0.5);
            span.FillStyle.Color = zoneColor;
            span.LineStyle.Color = zoneColor;
            span.LineStyle.Pattern = LinePattern.Dashed;
        }

        var nirXs = _wlToX.Where(kv => kv.Key >= 760).Select(kv => kv.Value).ToList();
        var nirVals = ch.Where(kv => ChannelRegistry.ById[kv.Key].WavelengthNm >= 760)
                        .Select(kv => kv.Value).ToList();
        if (nirXs.Count >= 2 && nirVals.Count >= 2)
        {
            var line = plot.Add.Line(nirXs.Min() - 0.4, nirVals.Average(),
                                     nirXs.Max() + 0.4, nirVals.Average());
            line.LineColor = nirColor;
            line.LineWidth = 2.5f;
            line.LinePattern = LinePattern.Dashed;
        }
    }

    private bool TryNearestX(double wl, out double x)
    {
        x = 0;
        if (_wlToX.Count == 0) return false;
        x = _wlToX.MinBy(kv => Math.Abs(kv.Key - wl)).Value;
        return true;
    }

    private static void DrawMarker(Plot plot, double x, double y,
                                   ScottPlot.Color color, string label)
    {
        var m = plot.Add.Marker(x, y);
        m.MarkerStyle.Shape = MarkerShape.OpenCircle;
        m.MarkerStyle.Size = 14;
        m.MarkerStyle.LineColor = color;
        m.MarkerStyle.LineWidth = 2;
        m.MarkerStyle.FillColor = ScottPlot.Colors.Transparent;

        var t = plot.Add.Text(label, x, y);
        t.LabelStyle.ForeColor = color;
        t.LabelStyle.FontSize = 18;
        t.LabelStyle.Bold = true;
        t.LabelStyle.Alignment = Alignment.LowerCenter;
        t.LabelStyle.OffsetY = -16;
    }

    private static ScottPlot.Color WavelengthToColor(double wl)
    {
        if (wl > 700)
        {
            var t = Math.Min(1.0, (wl - 700.0) / 300.0);
            var v = (byte)(170 - 40 * t);
            return new ScottPlot.Color(v, v, v);
        }
        double r = 0, g = 0, b = 0;
        if (wl >= 380 && wl < 440) { r = -(wl - 440) / (440 - 380); g = 0; b = 1; }
        else if (wl >= 440 && wl < 490) { r = 0; g = (wl - 440) / (490 - 440); b = 1; }
        else if (wl >= 490 && wl < 510) { r = 0; g = 1; b = -(wl - 510) / (510 - 490); }
        else if (wl >= 510 && wl < 580) { r = (wl - 510) / (580 - 510); g = 1; b = 0; }
        else if (wl >= 580 && wl < 645) { r = 1; g = -(wl - 645) / (645 - 580); b = 0; }
        else if (wl >= 645 && wl <= 700) { r = 1; g = 0; b = 0; }
        else { r = 0.5; g = 0; b = 0.5; }
        double factor = wl < 420 ? 0.3 + 0.7 * (wl - 380) / (420 - 380)
                      : wl > 645 ? 0.3 + 0.7 * (700 - wl) / (700 - 645)
                      : 1.0;
        const double gamma = 0.8;
        return new ScottPlot.Color(
            (byte)Math.Round(255 * Math.Pow(r * factor, gamma)),
            (byte)Math.Round(255 * Math.Pow(g * factor, gamma)),
            (byte)Math.Round(255 * Math.Pow(b * factor, gamma)));
    }
}
