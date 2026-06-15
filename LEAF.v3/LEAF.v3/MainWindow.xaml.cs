using Leaf.Views;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace Leaf;

public partial class MainWindow : FluentWindow
{
    public MainWindow()
    {
        InitializeComponent();
        App.Get<INavigationService>().SetNavigationControl(NavView); 
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        NavView.Navigate(typeof(MeasurePage));
    }
}
