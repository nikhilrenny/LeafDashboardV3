using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Wpf.Ui.Controls;

namespace Leaf.Controls;

public partial class ReferenceFrameCard : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(ReferenceFrameCard),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IconSymbolProperty =
        DependencyProperty.Register(nameof(IconSymbol), typeof(SymbolRegular), typeof(ReferenceFrameCard),
            new PropertyMetadata(SymbolRegular.Empty));

    public static readonly DependencyProperty IsStaleProperty =
        DependencyProperty.Register(nameof(IsStale), typeof(bool), typeof(ReferenceFrameCard),
            new PropertyMetadata(false));

    public static readonly DependencyProperty AgeTextProperty =
        DependencyProperty.Register(nameof(AgeText), typeof(string), typeof(ReferenceFrameCard),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty RefreshCommandProperty =
        DependencyProperty.Register(nameof(RefreshCommand), typeof(ICommand), typeof(ReferenceFrameCard),
            new PropertyMetadata(null));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
    public SymbolRegular IconSymbol
    {
        get => (SymbolRegular)GetValue(IconSymbolProperty);
        set => SetValue(IconSymbolProperty, value);
    }
    public bool IsStale
    {
        get => (bool)GetValue(IsStaleProperty);
        set => SetValue(IsStaleProperty, value);
    }
    public string AgeText
    {
        get => (string)GetValue(AgeTextProperty);
        set => SetValue(AgeTextProperty, value);
    }
    public ICommand? RefreshCommand
    {
        get => (ICommand?)GetValue(RefreshCommandProperty);
        set => SetValue(RefreshCommandProperty, value);
    }

    public static readonly DependencyProperty HintTextProperty =
        DependencyProperty.Register(nameof(HintText), typeof(string), typeof(ReferenceFrameCard),
            new PropertyMetadata(string.Empty));

    public string HintText
    {
        get => (string)GetValue(HintTextProperty);
        set => SetValue(HintTextProperty, value);
    }

    public ReferenceFrameCard() => InitializeComponent();
}