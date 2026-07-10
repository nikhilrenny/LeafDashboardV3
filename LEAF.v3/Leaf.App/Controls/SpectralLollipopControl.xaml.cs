using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Leaf.Controls;

public partial class SpectralLollipopControl : UserControl
{
    private static readonly ChannelId[] Channels =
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

    public SpectralLollipopControl()
    {
        InitializeComponent();
        Loaded += (_, _) => Redraw();
        SizeChanged += (_, _) => Redraw();
        CaptureStore.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CaptureStore.Selected))
                Dispatcher.Invoke(Redraw);
        };
    }

    private void Redraw()
    {
        LollipopCanvas.Children.Clear();
        var capture = CaptureStore.Instance.Selected;
        if (capture is null) return;

        var ch = capture.Channels;
        double w = LollipopCanvas.ActualWidth;
        double h = LollipopCanvas.ActualHeight;
        if (w < 10 || h < 10) return;

        const double padL = 10, padR = 10, padTop = 18, padBottom = 22;
        double plotH = h - padTop - padBottom;
        double baseline = padTop + plotH;

        var visible = Channels.Where(id => ch.ContainsKey(id)).ToList();
        double step = (w - padL - padR) / visible.Count;

        // val is a raw sensor register count, not a pre-normalized 0-1
        // fraction — normalize against this capture's own max so the
        // lollipop heights (and % labels) reflect real relative magnitude
        // instead of clipping off-canvas for any non-trivial reading.
        double maxVal = visible.Count > 0 ? visible.Max(id => ch[id]) : 0;
        maxVal = Math.Max(maxVal, 1e-9);

        // Baseline
        var bl = new Line
        {
            X1 = padL,
            Y1 = baseline,
            X2 = w - padR,
            Y2 = baseline,
            Stroke = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
            StrokeThickness = 1,
        };
        LollipopCanvas.Children.Add(bl);

        for (int i = 0; i < visible.Count; i++)
        {
            var id = visible[i];
            var meta = ChannelRegistry.ById[id];
            double val = ch[id];
            double norm = val / maxVal;
            double x = padL + (i + 0.5) * step;
            bool filled = meta.Source == Source.AS7343;
            var color = WavelengthToColor(meta.WavelengthNm ?? 700);

            double circleY = padTop + plotH * (1.0 - norm);
            const double r = 5;

            // Stem
            LollipopCanvas.Children.Add(new Line
            {
                X1 = x,
                Y1 = circleY + r,
                X2 = x,
                Y2 = baseline,
                Stroke = new SolidColorBrush(color),
                StrokeThickness = 2.5,
                Opacity = 0.5,
            });

            // Circle
            var circle = new Ellipse { Width = r * 2, Height = r * 2 };
            if (filled) { circle.Fill = new SolidColorBrush(color); }
            else { circle.Fill = Brushes.Transparent; circle.Stroke = new SolidColorBrush(color); circle.StrokeThickness = 2.5; }
            Canvas.SetLeft(circle, x - r);
            Canvas.SetTop(circle, circleY - r);
            LollipopCanvas.Children.Add(circle);

            // Value above circle — % of this capture's max channel, not an
            // absolute reflectance percentage (raw counts have no fixed
            // full-scale reference exposed here).
            AddText($"{norm * 100:F0}", x, circleY - r - 13, 9, "#FFFFFF", centered: true);

            // Wavelength below baseline
            if (meta.WavelengthNm.HasValue)
                AddText($"{meta.WavelengthNm}", x, baseline + 4, 9, "#73726C", centered: true);
        }
    }

    private void AddText(string text, double x, double y, double fontSize,
                         string hex, bool centered)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontFamily = new FontFamily("Cascadia Code"),
            Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
        };
        LollipopCanvas.Children.Add(tb);
        tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(tb, x + (centered ? -tb.DesiredSize.Width / 2 : 0));
        Canvas.SetTop(tb, y);
    }

    private static string ColorToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static Color WavelengthToColor(double wl)
    {
        if (wl > 700)
        {
            var t = Math.Min(1.0, (wl - 700.0) / 300.0);
            var v = (byte)(170 - 40 * t);
            return Color.FromRgb(v, v, v);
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
                      : wl > 645 ? 0.3 + 0.7 * (700 - wl) / (700 - 645) : 1.0;
        const double gamma = 0.8;
        return Color.FromRgb(
            (byte)Math.Round(255 * Math.Pow(r * factor, gamma)),
            (byte)Math.Round(255 * Math.Pow(g * factor, gamma)),
            (byte)Math.Round(255 * Math.Pow(b * factor, gamma)));
    }
}
