using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Leaf.ViewModels;

namespace Leaf.Controls;

public partial class SpectralRadarControl : UserControl
{
    public SpectralRadarControl()
    {
        InitializeComponent();
        RadarCanvas.Loaded      += (_, _) => Redraw();
        RadarCanvas.SizeChanged += (_, _) => Redraw();
        DataContextChanged      += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is INotifyPropertyChanged old) old.PropertyChanged -= OnVmChanged;
        if (e.NewValue is INotifyPropertyChanged @new) @new.PropertyChanged += OnVmChanged;
        Redraw();
    }

    private void OnVmChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(InspectViewModel.RadarUvBlue) or nameof(InspectViewModel.RadarGreen)
                           or nameof(InspectViewModel.RadarRed)    or nameof(InspectViewModel.RadarRedEdge)
                           or nameof(InspectViewModel.RadarNir)    or nameof(InspectViewModel.RadarFluor))
            Dispatcher.Invoke(Redraw);
    }

    private void Redraw()
    {
        var cv = RadarCanvas;
        double W = cv.ActualWidth, H = cv.ActualHeight;
        if (W < 20 || H < 20) return;
        cv.Children.Clear();

        var vm = DataContext as InspectViewModel;
        double[] vals   = [vm?.RadarUvBlue ?? 0, vm?.RadarGreen ?? 0, vm?.RadarRed ?? 0,
                           vm?.RadarRedEdge ?? 0, vm?.RadarNir ?? 0, vm?.RadarFluor ?? 0];
        string[] labels = ["UV-Blue", "Green", "Red", "Red-edge", "NIR", "Fluor"];
        string[] hexes  = ["#9472f5", "#2bcc87", "#e07070", "#f5a623", "#5ba4f5", "#a88bf5"];

        double cx = W / 2, cy = H / 2 - 4;
        double R = Math.Min(W, H) * 0.33;
        const int n = 6;

        double ang(int i) => (double)i / n * 2 * Math.PI - Math.PI / 2;
        Point pt(int i, double r) => new(cx + Math.Cos(ang(i)) * r, cy + Math.Sin(ang(i)) * r);

        var gridBr   = new SolidColorBrush(Color.FromArgb(13, 255, 255, 255));
        var gridStBr = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255));
        var muteBr   = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x84));

        // Concentric rings
        foreach (double frac in new[] { 0.25, 0.5, 0.75, 1.0 })
        {
            var ring = new Polygon
            {
                Stroke = frac == 1.0 ? gridStBr : gridBr,
                StrokeThickness = 0.5,
                Fill = Brushes.Transparent
            };
            for (int i = 0; i < n; i++) ring.Points.Add(pt(i, R * frac));
            cv.Children.Add(ring);
        }

        // Spokes
        for (int i = 0; i < n; i++)
        {
            var tip = pt(i, R);
            cv.Children.Add(new Line { X1 = cx, Y1 = cy, X2 = tip.X, Y2 = tip.Y, Stroke = gridBr, StrokeThickness = 0.5 });
        }

        // Data polygon — fill + stroke
        var dataFill = new Polygon
        {
            Fill = new SolidColorBrush(Color.FromArgb(28, 43, 204, 135)),
            Stroke = Brushes.Transparent
        };
        var dataLine = new Polygon
        {
            Fill = Brushes.Transparent,
            Stroke = new SolidColorBrush(Color.FromArgb(155, 43, 204, 135)),
            StrokeThickness = 1.5
        };
        for (int i = 0; i < n; i++)
        {
            var p = pt(i, R * Math.Max(0.03, vals[i]));
            dataFill.Points.Add(p);
            dataLine.Points.Add(p);
        }
        cv.Children.Add(dataFill);
        cv.Children.Add(dataLine);

        // Markers + labels
        for (int i = 0; i < n; i++)
        {
            var dotP = pt(i, R * Math.Max(0.03, vals[i]));
            var col  = (Color)ColorConverter.ConvertFromString(hexes[i]);
            var br   = new SolidColorBrush(col);

            var outer = new Ellipse { Width = 8, Height = 8, Fill = br };
            Canvas.SetLeft(outer, dotP.X - 4); Canvas.SetTop(outer, dotP.Y - 4);
            cv.Children.Add(outer);

            var inner = new Ellipse { Width = 5, Height = 5, Fill = new SolidColorBrush(Color.FromArgb(200, 28, 28, 28)) };
            Canvas.SetLeft(inner, dotP.X - 2.5); Canvas.SetTop(inner, dotP.Y - 2.5);
            cv.Children.Add(inner);

            var core = new Ellipse { Width = 3, Height = 3, Fill = br };
            Canvas.SetLeft(core, dotP.X - 1.5); Canvas.SetTop(core, dotP.Y - 1.5);
            cv.Children.Add(core);

            // Label position: right side = left-align, left side = right-align, top/bot = centre
            double a = ang(i), lr = R + 28;
            double lx = cx + Math.Cos(a) * lr, ly = cy + Math.Sin(a) * lr;
            double estW = labels[i].Length * 6.5;
            double tx = Math.Cos(a) > 0.15 ? lx
                      : Math.Cos(a) < -0.15 ? lx - estW
                      : lx - estW / 2;
            // push top/bottom labels away from shape edge
            double tyOff = Math.Sin(a) < -0.5 ? -18 : Math.Sin(a) > 0.5 ? 4 : -7;

            var tbLbl = new TextBlock { Text = labels[i], FontSize = 10, Foreground = br };
            Canvas.SetLeft(tbLbl, tx); Canvas.SetTop(tbLbl, ly + tyOff);
            cv.Children.Add(tbLbl);

            var tbPct = new TextBlock { Text = $"{vals[i] * 100:F0}%", FontSize = 9, Foreground = muteBr };
            Canvas.SetLeft(tbPct, tx); Canvas.SetTop(tbPct, ly + tyOff + 12);
            cv.Children.Add(tbPct);
        }
    }
}
