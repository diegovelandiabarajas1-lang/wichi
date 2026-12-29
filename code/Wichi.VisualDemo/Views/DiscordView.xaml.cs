using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Wichi.VisualDemo.Views;

public partial class DiscordView : UserControl
{
    public DiscordView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
