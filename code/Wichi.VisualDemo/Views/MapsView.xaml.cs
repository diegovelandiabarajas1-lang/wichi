using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Wichi.VisualDemo.Views;

public partial class MapsView : UserControl
{
    public MapsView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
