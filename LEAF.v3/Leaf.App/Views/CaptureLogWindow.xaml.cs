using System.Windows;
using Leaf.ViewModels;
using Wpf.Ui.Controls;

namespace Leaf.Views;

public partial class CaptureLogWindow : FluentWindow
{
    public CaptureLogWindow()
    {
        InitializeComponent();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        (DataContext as CaptureLogViewModel)?.Detach();
    }
}
