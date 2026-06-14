using Leaf.ViewModels;
using System.Windows.Controls;
using System.Windows.Input;

namespace Leaf.Views;

public partial class HistoryPage : System.Windows.Controls.Page
{
    public HistoryPage() => InitializeComponent();

    private void Row_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListViewItem { DataContext: CaptureRow row })
            ((HistoryViewModel)DataContext!).SelectCaptureCommand.Execute(row);
    }
}