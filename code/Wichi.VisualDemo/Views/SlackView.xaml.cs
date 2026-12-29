using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Wichi.VisualDemo.Views;

public partial class SlackView : UserControl
{
    public SlackView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
