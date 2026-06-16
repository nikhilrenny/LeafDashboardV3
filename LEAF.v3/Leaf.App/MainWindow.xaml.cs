using Leaf.Views;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace Leaf;

public partial class MainWindow : FluentWindow
{
    private const double AspectRatio = 960.0 / 760.0;
    private const int MinW = 800;
    private const int MinH = (int)(MinW / AspectRatio);

    private const int WM_SIZING       = 0x0214;
    private const int WM_SYSCOMMAND   = 0x0112;
    private const int WM_NCLBUTTONDBLCLK = 0x00A3;
    private const int SC_MAXIMIZE     = 0xF030;
    private const int SC_RESTORE      = 0xF120;
    private const int HTCAPTION       = 2;
    private const int WMSZ_LEFT = 1, WMSZ_RIGHT = 2, WMSZ_TOP = 3;
    private const int WMSZ_TOPLEFT = 4, WMSZ_TOPRIGHT = 5;
    private const int WMSZ_BOTTOM = 6, WMSZ_BOTTOMLEFT = 7, WMSZ_BOTTOMRIGHT = 8;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    private bool _isPseudoMax = false;
    private double _prevLeft, _prevTop, _prevW, _prevH;

    public MainWindow()
    {
        InitializeComponent();
        MinWidth = MinW;
        MinHeight = MinH;
        App.Get<INavigationService>().SetNavigationControl(NavView);
        TitleBarControl.MaximizeActionOverride = (_, _) => { if (_isPseudoMax) RestoreSize(); else PseudoMaximize(); };
        SourceInitialized += (_, _) =>
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)
                      .AddHook(WndProc);
    }

    private void PseudoMaximize()
    {
        _prevLeft = Left; _prevTop = Top; _prevW = Width; _prevH = Height;
        var area = SystemParameters.WorkArea;
        double h = area.Height;
        double w = h * AspectRatio;
        if (w > area.Width) { w = area.Width; h = w / AspectRatio; }
        Width = w; Height = h;
        Left = area.Left + (area.Width  - w) / 2;
        Top  = area.Top;
        _isPseudoMax = true;
    }

    private void RestoreSize()
    {
        Width = _prevW; Height = _prevH;
        Left = _prevLeft; Top = _prevTop;
        _isPseudoMax = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_SYSCOMMAND)
        {
            int cmd = wParam.ToInt32() & 0xFFF0;
            if (cmd == SC_MAXIMIZE)
            {
                Dispatcher.BeginInvoke(_isPseudoMax ? RestoreSize : PseudoMaximize);
                handled = true;
                return IntPtr.Zero;
            }
            if (cmd == SC_RESTORE && _isPseudoMax)
            {
                Dispatcher.BeginInvoke(RestoreSize);
                handled = true;
                return IntPtr.Zero;
            }
        }

        if (msg == WM_NCLBUTTONDBLCLK && wParam.ToInt32() == HTCAPTION)
        {
            Dispatcher.BeginInvoke(_isPseudoMax ? RestoreSize : PseudoMaximize);
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == WM_SIZING)
        {
            var rc = Marshal.PtrToStructure<RECT>(lParam);
            int w = rc.Right - rc.Left;
            int h = rc.Bottom - rc.Top;
            int edge = wParam.ToInt32();

            if (edge == WMSZ_LEFT || edge == WMSZ_RIGHT ||
                edge == WMSZ_TOPLEFT || edge == WMSZ_TOPRIGHT ||
                edge == WMSZ_BOTTOMLEFT || edge == WMSZ_BOTTOMRIGHT)
                h = (int)(w / AspectRatio);
            else
                w = (int)(h * AspectRatio);

            if (w < MinW) { w = MinW; h = MinH; }

            rc.Right  = rc.Left + w;
            rc.Bottom = rc.Top  + h;
            Marshal.StructureToPtr(rc, lParam, true);
            handled = true;
        }

        return IntPtr.Zero;
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        NavView.Navigate(typeof(MeasurePage));
    }
}