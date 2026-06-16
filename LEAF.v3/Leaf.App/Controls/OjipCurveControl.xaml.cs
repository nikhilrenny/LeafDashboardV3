using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Leaf.ViewModels;

namespace Leaf.Controls;

public partial class OjipCurveControl : UserControl
{
    public OjipCurveControl()
    {
        InitializeComponent();
        OjipCanvas.Loaded      += (_, _) => Redraw();
        OjipCanvas.SizeChanged += (_, _) => Redraw();
        DataContextChanged     += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is INotifyPropertyChanged old) old.PropertyChanged -= OnVmChanged;
        if (e.NewValue is INotifyPropertyChanged @new) @new.PropertyChanged += OnVmChanged;
        Redraw();
    }

    private void OnVmChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(InspectViewModel.F0Value)
                           or nameof(InspectViewModel.FmValue)
                           or nameof(InspectViewModel.HasFluorescence))
            Dispatcher.Invoke(Redraw);
    }

    private void Redraw()
    {
        var cv = OjipCanvas;
        double W = cv.ActualWidth, H = cv.ActualHeight;
        if (W < 20 || H < 20) return;
        cv.Children.Clear();

        var vm = DataContext as InspectViewModel;
        double f0 = vm?.F0Value ?? 0;
        double fm = vm?.FmValue ?? 0;
        bool hasData = vm?.HasFluorescence == true && fm > 0;

        const double padL = 46, padR = 12, padT = 18, padB = 26;
        double pw = W - padL - padR;
        double ph = H - padT - padB;
        if (pw < 10 || ph < 10) return;

        const double tMin = -1.301; // log10(0.05 ms)
        const double tMax =  3.079; // log10(1200 ms)
        double yMax = hasData ? fm * 1.18 : 1.0;
        if (yMax <= 0) yMax = 1;

        double xp(double lt) => padL + (lt - tMin) / (tMax - tMin) * pw;
        double yp(double v)  => padT + ph * (1.0 - v / yMax);

        var gridBr   = new SolidColorBrush(Color.FromArgb(14, 255, 255, 255));
        var muteBr   = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x84));
        var purpleBr = new SolidColorBrush(Color.FromRgb(0x94, 0x72, 0xf5));
        var fillBr   = new SolidColorBrush(Color.FromArgb(38, 148, 114, 245));

        // Horizontal grid lines + y labels
        double[] yFracs = [0, 0.25, 0.5, 0.75, 1.0];
        foreach (var f in yFracs)
        {
            double v = f * yMax;
            double cy = yp(v);
            AddLine(cv, padL, cy, padL + pw, cy, gridBr, 0.5);
            string lbl = hasData
                ? (f == 0 ? "0" : f == 1.0 ? "Fm" : $"{f * 100:F0}%")
                : $"{f:F2}";
            var tb = MakeTb(lbl, 9, muteBr);
            Canvas.SetRight(tb, W - padL + 4);
            Canvas.SetTop(tb, cy - 6);
            cv.Children.Add(tb);
        }

        // Vertical grid + x axis tick labels
        var xTicks = new (double ms, string lbl)[] { (0.1, ".1"), (1, "1"), (10, "10"), (100, "100"), (1000, "1000") };
        foreach (var (ms, lbl) in xTicks)
        {
            double cx = xp(Math.Log10(ms));
            AddLine(cv, cx, padT, cx, padT + ph, gridBr, 0.5);
            var tb = MakeTb(lbl, 9, muteBr);
            Canvas.SetLeft(tb, cx - 8);
            Canvas.SetTop(tb, padT + ph + 4);
            cv.Children.Add(tb);
        }

        // X axis label
        var xLbl = MakeTb("Time (ms, log scale)", 9, muteBr);
        Canvas.SetLeft(xLbl, padL + pw / 2 - 50);
        Canvas.SetTop(xLbl, H - 13);
        cv.Children.Add(xLbl);

        if (!hasData)
        {
            var msg = MakeTb("No fluorescence data — take a capture", 12, muteBr);
            Canvas.SetLeft(msg, W / 2 - 115);
            Canvas.SetTop(msg, H / 2 - 8);
            cv.Children.Add(msg);
            return;
        }

        // OJIP synthesis
        double lj = Math.Log10(2), li = Math.Log10(30), lp = Math.Log10(300);
        double fj = f0 + (fm - f0) * 0.58;
        double fi = f0 + (fm - f0) * 0.82;

        double ojip(double lt)
        {
            if (lt <= lj) return f0 + (fj - f0) * Math.Pow((lt - tMin) / (lj - tMin), 0.5);
            if (lt <= li) return fj + (fi - fj) * Math.Pow((lt - lj) / (li - lj), 0.70);
            if (lt <= lp) return fi + (fm - fi) * Math.Pow((lt - li) / (lp - li), 0.55);
            return fm - fm * 0.04 * (lt - lp) / (tMax - lp);
        }

        const int N = 280;
        var curvePts = new List<Point>(N + 1);
        for (int i = 0; i <= N; i++)
        {
            double lt = tMin + (double)i / N * (tMax - tMin);
            curvePts.Add(new Point(xp(lt), yp(ojip(lt))));
        }

        // Filled area under curve
        var poly = new Polygon { Fill = fillBr, Stroke = Brushes.Transparent };
        foreach (var p in curvePts) poly.Points.Add(p);
        poly.Points.Add(new Point(padL + pw, padT + ph));
        poly.Points.Add(new Point(padL, padT + ph));
        cv.Children.Add(poly);

        // Curve line
        cv.Children.Add(new Polyline
        {
            Stroke = purpleBr, StrokeThickness = 2,
            Points = new PointCollection(curvePts)
        });

        // Inflection markers
        var markers = new[]
        {
            (Math.Log10(0.05), f0, "O", "F₀",  "#5ba4f5"),
            (Math.Log10(2),    fj, "J", "2ms",  "#f5a623"),
            (Math.Log10(30),   fi, "I", "30ms", "#e07070"),
            (Math.Log10(300),  fm, "P", "Fm",   "#2bcc87"),
        };

        foreach (var (lt, val, letter, sub, hex) in markers)
        {
            double mx = xp(lt), my = yp(val);
            var col  = (Color)ColorConverter.ConvertFromString(hex);
            var br   = new SolidColorBrush(col);
            var dimBr = new SolidColorBrush(Color.FromArgb(70, col.R, col.G, col.B));

            var dash = new Line
            {
                X1 = mx, Y1 = my, X2 = mx, Y2 = padT + ph,
                Stroke = dimBr, StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 3, 3 }
            };
            cv.Children.Add(dash);

            var dot = new Ellipse { Width = 8, Height = 8, Fill = br };
            Canvas.SetLeft(dot, mx - 4); Canvas.SetTop(dot, my - 4);
            cv.Children.Add(dot);

            var tbL = MakeTb(letter, 11, br, FontWeights.Bold);
            Canvas.SetLeft(tbL, mx - 5); Canvas.SetTop(tbL, my - 22);
            cv.Children.Add(tbL);

            var tbS = MakeTb(sub, 9, muteBr);
            Canvas.SetLeft(tbS, mx - 8); Canvas.SetTop(tbS, my - 35);
            cv.Children.Add(tbS);
        }
    }

    private static void AddLine(Canvas cv, double x1, double y1, double x2, double y2, Brush br, double thick)
        => cv.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = br, StrokeThickness = thick });

    private static TextBlock MakeTb(string text, double size, Brush fg, FontWeight? w = null)
    {
        var tb = new TextBlock { Text = text, FontSize = size, Foreground = fg };
        if (w.HasValue) tb.FontWeight = w.Value;
        return tb;
    }
}
