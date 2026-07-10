using System.Windows;
using Leaf.ViewModels;
using Wpf.Ui.Controls;

namespace Leaf.Views;

public partial class CommLogWindow : FluentWindow
{
    public CommLogWindow()
    {
        InitializeComponent();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        (DataContext as CommLogViewModel)?.Detach();
    }
}
