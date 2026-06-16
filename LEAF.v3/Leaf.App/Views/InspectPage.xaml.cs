using System.Windows;
using System.Windows.Controls;
using Leaf.Views;
using Wpf.Ui;

namespace Leaf.Views;

public partial class InspectPage : Page
{
    public InspectPage() => InitializeComponent();

    private void OnAnalyseClick(object sender, RoutedEventArgs e)
        => App.Get<INavigationService>().Navigate(typeof(AnalysePage));
}