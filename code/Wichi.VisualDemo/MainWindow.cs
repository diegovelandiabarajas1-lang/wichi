using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Controls.Shapes;
using Wichi.VisualDemo.Views;

namespace Wichi.VisualDemo;

public partial class MainWindow : Window
{
    private readonly ContentControl _contentArea;
    private readonly StackPanel _sidebar;

    private static readonly SolidColorBrush BrandSurface = new(Color.Parse("#0B0C0F"));
    private static readonly SolidColorBrush BrandSide = new(Color.Parse("#121519"));
    private static readonly SolidColorBrush BrandSurfaceHigh = new(Color.Parse("#1F2329"));
    private static readonly SolidColorBrush BrandBorder = new(Color.Parse("#2A2F36"));
    private static readonly SolidColorBrush BrandText = new(Color.Parse("#E6E8EB"));
    private static readonly SolidColorBrush BrandMuted = new(Color.Parse("#9AA0A6"));
    private static readonly SolidColorBrush BrandPrimary = new(Color.Parse("#00FF88"));
    private static readonly SolidColorBrush BrandOnPrimary = new(Color.Parse("#06210D"));

    public MainWindow()
    {
        Title = "Wichi — Ecosistema de IA";
        Width = 1200;
        Height = 800;
        MinWidth = 900;
        MinHeight = 600;
        Background = BrandSurface;

        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("260,*"),
            RowDefinitions = new RowDefinitions("Auto,*")
        };

        // ========== SIDEBAR ==========
        _sidebar = new StackPanel
        {
            Spacing = 0,
            Margin = new Thickness(0, 16, 0, 0),
            Background = BrandSide
        };

        // Logo
        var logo = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Spacing = 8,
            Margin = new Thickness(20, 20, 20, 8)
        };
        logo.Children.Add(new TextBlock { Text = "W", FontSize = 24, FontWeight = FontWeight.Bold, Foreground = BrandPrimary });
        logo.Children.Add(new TextBlock { Text = "ichi", FontSize = 18, FontWeight = FontWeight.SemiBold, Foreground = BrandText, VerticalAlignment = VerticalAlignment.Center });
        _sidebar.Children.Add(logo);
        _sidebar.Children.Add(new TextBlock { Text = "ECOSISTEMA DE IA", FontSize = 10, Foreground = BrandMuted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 28) });

        _sidebar.Children.Add(new TextBlock { Text = "NAVEGACIÓN", FontSize = 10, Foreground = BrandMuted, Margin = new Thickness(20, 0, 20, 12) });

        void SidebarButton(string text, string shortcut, UserControl view, bool active = false)
        {
            var btn = new Button
            {
                Content = shortcut + "  " + text,
                Classes = { "sidebar-item" },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(14, 12),
                CornerRadius = new CornerRadius(10),
                Cursor = new Cursor(StandardCursorType.Hand),
                Background = active ? BrandSurfaceHigh : Brushes.Transparent,
                Foreground = active ? BrandPrimary : BrandText,
                FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal,
                BorderBrush = active ? BrandPrimary : null,
                BorderThickness = new Thickness(0, 0, 2, 0)
            };
            btn.Click += (_, _) =>
            {
                SetActive(btn);
                _contentArea.Content = view;
            };
            _sidebar.Children.Add(btn);
        }

        SidebarButton("Inicio", "■", new DashboardView(), true);
        SidebarButton("Chat", "●", new ChatView());
        SidebarButton("Servidores", "⌘", new ServersView());
        SidebarButton("Usuarios", "◐", new UsersView());
        SidebarButton("Ajustes", "⚙", new SettingsView());

        _sidebar.Children.Add(new Border { Height = 1, Background = BrandBorder, Margin = new Thickness(20, 24, 20, 8) });

        _sidebar.Children.Add(new TextBlock { Text = "INTEGRACIONES", FontSize = 10, Foreground = BrandMuted, Margin = new Thickness(20, 0, 20, 12) });

        SidebarButton("Slack", "S", new SlackView());
        SidebarButton("Discord", "D", new DiscordView());
        SidebarButton("Google Maps", "M", new MapsView());
        SidebarButton("GitHub", "G", new GithubView());

        _sidebar.Children.Add(new Border { Height = 1, Background = BrandBorder, Margin = new Thickness(20, 24, 20, 8) });

        var estadoPanel = new StackPanel { Margin = new Thickness(20, 0, 20, 20), Spacing = 8 };
        estadoPanel.Children.Add(new TextBlock { Text = "SISTEMA", FontSize = 10, Foreground = BrandMuted });
        var led1 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        led1.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = BrandPrimary });
        led1.Children.Add(new TextBlock { Text = "Motor local activo", FontSize = 12.5, Foreground = BrandText, VerticalAlignment = VerticalAlignment.Center });
        estadoPanel.Children.Add(led1);
        var led2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        led2.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.Parse("#00D4FF")) });
        led2.Children.Add(new TextBlock { Text = "Conectado a Cowork", FontSize = 12.5, Foreground = BrandText, VerticalAlignment = VerticalAlignment.Center });
        estadoPanel.Children.Add(led2);
        _sidebar.Children.Add(estadoPanel);

        var sidebarBorder = new Border
        {
            Child = _sidebar,
            BorderBrush = BrandBorder,
            BorderThickness = new Thickness(0, 0, 1, 0)
        };

        // ========== BARRA SUPERIOR ==========
        var topBar = new Border
        {
            Background = BrandSide,
            BorderBrush = BrandBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(20, 12, 24, 12),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                Children =
                {
                    new TextBlock { Text = "Panel de Control", FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = BrandText, VerticalAlignment = VerticalAlignment.Center },
                    new Button { Content = "🔔  Notificaciones", Classes = { "tonal" }, Margin = new Thickness(0, 0, 16, 0), HorizontalAlignment = HorizontalAlignment.Right },
                    new Button { Content = "👤  Perfil", Classes = { "primary" }, HorizontalAlignment = HorizontalAlignment.Right }
                }
            }
        };
        Grid.SetColumn(topBar, 1);

        // ========== ÁREA DE CONTENIDO ==========
        _contentArea = new ContentControl { Content = new DashboardView() };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = _contentArea };
        var contentBorder = new Border { Child = scroll, Background = BrandSurface };
        Grid.SetColumn(contentBorder, 1);
        Grid.SetRow(contentBorder, 1);

        root.Children.Add(sidebarBorder);
        root.Children.Add(topBar);
        root.Children.Add(contentBorder);

        Content = root;
    }

    private void SetActive(Button activeBtn)
    {
        foreach (var child in _sidebar.Children)
        {
            if (child is Button btn && btn.Classes.Contains("sidebar-item"))
            {
                btn.Classes.Remove("active");
                btn.Background = Brushes.Transparent;
                btn.Foreground = BrandMuted;
                btn.BorderBrush = null;
                btn.FontWeight = FontWeight.Normal;
            }
        }
        activeBtn.Classes.Add("active");
        activeBtn.Background = BrandSurfaceHigh;
        activeBtn.Foreground = BrandPrimary;
        activeBtn.BorderBrush = BrandPrimary;
        activeBtn.BorderThickness = new Thickness(0, 0, 2, 0);
        activeBtn.FontWeight = FontWeight.SemiBold;
    }
}
