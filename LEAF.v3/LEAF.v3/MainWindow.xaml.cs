using Leaf.Views;
using Wpf.Ui.Controls;

namespace Leaf;

public partial class MainWindow : FluentWindow
{
    public MainWindow() => InitializeComponent();

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        NavView.Navigate(typeof(MeasurePage));
    }
}
