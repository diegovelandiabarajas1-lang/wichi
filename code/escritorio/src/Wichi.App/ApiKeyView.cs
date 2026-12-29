using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Primer paso de una instalación nueva: elegir proveedor (NVIDIA recomendado) y pegar su clave de API.</summary>
public sealed class ApiKeyView : UserControl
{
    public ApiKeyView(AppController c)
    {
        var lista = new ComboBox { ItemsSource = CatalogoProveedores.Todos, SelectedItem = c.ProveedorElegido, MinWidth = 280, Background = Ui.SurfaceHigh, CornerRadius = new CornerRadius(12) };
        var guia = new StackPanel { Spacing = 10 };
        var clave = Ui.Input("", password: true);
        var error = Ui.Txt("", 13, Ui.Error);
        ProveedorClave Elegido() => lista.SelectedItem as ProveedorClave ?? CatalogoProveedores.Todos[0];

        void Pintar()
        {
            var p = Elegido();
            error.Text = "";
            clave.Watermark = p.Ejemplo;
            guia.Children.Clear();
            var pasos = Ui.VStack(4);
            for (var i = 0; i < p.Pasos.Count; i++) pasos.Children.Add(Ui.Txt($"{i + 1}. {p.Pasos[i]}", 13.5, Ui.Muted));
            guia.Children.Add(Ui.Card(Ui.VStack(10,
                Ui.Txt("Cómo conseguir tu clave de " + p.Nombre, 15, Ui.Text, FontWeight.SemiBold),
                pasos, Ui.Btn("Abrir la página de claves", () => Shell.Open(p.Url))), Ui.Surface, 16, new Thickness(16)));
        }
        lista.SelectionChanged += (_, _) => Pintar();
        Pintar();

        void Seguir() { if (c.GuardarClaveApi(Elegido(), clave.Text ?? "") is { } mal) error.Text = mal; else clave.Text = ""; }
        clave.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Seguir(); };
        var seguir = Ui.Btn("Guardar y continuar", Seguir, "primary"); seguir.Padding = new Thickness(26, 11);

        Content = Ui.Centered(Ui.VStack(14,
            ChoiceUi.Logo(),
            Ui.Txt("Pon tu clave de API", 30, Ui.Text, FontWeight.Light),
            Ui.Txt("Es lo que le da cerebro a Wichi. Recomendamos NVIDIA: la clave es gratis. Se guarda en el almacén seguro de tu equipo.", 14.5, Ui.Muted),
            Ui.VStack(4, Ui.Txt("Proveedor", 13, Ui.Muted), lista),
            guia,
            Ui.VStack(4, Ui.Txt("Tu clave", 13, Ui.Muted), clave),
            error, seguir), 620);
    }
}
