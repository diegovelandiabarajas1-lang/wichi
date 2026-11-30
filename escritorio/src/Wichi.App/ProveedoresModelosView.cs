using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Wichi.Core;

namespace Wichi.App;

/// <summary>
/// Configuración de proveedores de modelos y el modelo por defecto que responde de cada API.
/// Solo disponible en escritorio (Windows, macOS, Linux). NO en el APK de Android.
/// </summary>
public sealed class ProveedoresModelosView : UserControl
{
    private readonly AppController _c;
    private readonly StackPanel _lista = new() { Spacing = 8 };
    private readonly ScrollViewer _scroll;
    private readonly Button _btnAgregar;
    private TextBox? _txtNuevoNombre, _txtNuevaUrl, _txtNuevaDesc, _txtNuevaKey;
    private ComboBox? _cmbNuevaConfianza;
    private CheckBox? _chkNuevoActivo;

    public ProveedoresModelosView(AppController c)
    {
        _c = c;

        var title = Ui.Txt("Proveedores de modelos", 20, Ui.Text, FontWeight.SemiBold, wrap: false);
        title.Margin = new Thickness(18, 18, 18, 8);

        var sub = Ui.Txt(
            "Elige qué modelo responde de cada API (NVIDIA NIM, OpenAI, Anthropic, Ollama, Colibri…). " +
            "El modelo por defecto de cada proveedor es el que Wichi usará cuando selecciones ese proveedor en una conversación.",
            13, Ui.Muted, wrap: true);
        sub.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        sub.Margin = new Thickness(18, 0, 18, 16);

        var aviso = Ui.Txt(
            "⚠️ Esta configuración solo está disponible en Wichi para PC (Windows, macOS, Linux). " +
            "El APK de Android no incluye la configuración de proveedores.",
            12, Ui.Error, wrap: true);
        aviso.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        aviso.Margin = new Thickness(18, 0, 18, 16);

        _scroll = new ScrollViewer
        {
            Content = _lista,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };
        _scroll.Margin = new Thickness(18, 0, 18, 10);

        _btnAgregar = Ui.Btn("+ Agregar proveedor", () => MostrarFormularioNuevo(null), "primary");
        _btnAgregar.Margin = new Thickness(18, 0, 18, 8);

        var btnVolver = Ui.Btn("← Volver a Ajustes", () => _c.CloseSettings(), "text");
        btnVolver.Margin = new Thickness(18, 0, 18, 10);

        var root = new StackPanel { Spacing = 0 };
        root.Children.Add(title);
        root.Children.Add(sub);
        root.Children.Add(aviso);
        root.Children.Add(_scroll);
        root.Children.Add(_btnAgregar);
        root.Children.Add(btnVolver);

        Content = root;

        _c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.Proveedores)) CargarLista(); };
        CargarLista();
    }

    private void CargarLista()
    {
        _lista.Children.Clear();

        if (_c.Proveedores.Count == 0)
        {
            _lista.Children.Add(Ui.Txt("No hay proveedores configurados.", 13.5, Ui.Muted, wrap: false));
            return;
        }

        foreach (var p in _c.Proveedores)
        {
            _lista.Children.Add(CrearTarjetaProveedor(p));
        }
    }

    private Control CrearTarjetaProveedor(ProveedorInfo p)
    {
        var estadoChip = new Border
        {
            Background = p.Activado ? Ui.Green : Ui.SurfaceHigh,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 2),
            Child = Ui.Txt(p.Activado ? "Activo" : "Inactivo", 10, p.Activado ? Ui.OnPrimary : Ui.Muted, FontWeight.SemiBold, wrap: false),
        };

        var confianzaChip = new Border
        {
            Background = Ui.SurfaceHigh,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 2),
            Child = Ui.Txt(p.Confianza, 10, Ui.Muted, FontWeight.Normal, wrap: false),
        };

        var modeloDefectoTxt = Ui.Txt(
            p.ModeloPorDefecto ?? "(ninguno)",
            11, p.ModeloPorDefecto != null ? Ui.Text : Ui.Muted, FontWeight.Normal, wrap: false);
        modeloDefectoTxt.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;

        var btnCambiarModelo = Ui.Btn("Elegir modelo…", () => MostrarFormularioModelo(p), "text");
        btnCambiarModelo.IsEnabled = p.Activado && p.Modelos != null && p.Modelos.Count > 0;
        btnCambiarModelo.Margin = new Thickness(0, 6, 0, 0);

        var modelosTexto = p.Modelos != null && p.Modelos.Count > 0
            ? string.Join(" · ", p.Modelos.Select(m => m.Nombre))
            : "(sin modelos)";
        var modelosLista = Ui.Txt(modelosTexto, 10.5, Ui.Muted, wrap: true);
        modelosLista.TextWrapping = Avalonia.Media.TextWrapping.Wrap;

        var btnActivar = Ui.Btn(
            p.Activado ? "Apagar" : "Encender",
            () => _ = _c.ActivarProveedorAsync(p.Id, !p.Activado),
            p.Activado ? "text" : "primary");

        var btnEditar = Ui.Btn("Editar", () => MostrarFormularioNuevo(p), "text");
        var btnEliminar = Ui.Btn("Eliminar", () => Overlays.Confirm(
            "¿Eliminar proveedor?",
            "Se eliminará «" + p.Nombre + "» y sus credenciales. No se puede deshacer.",
            "Eliminar", () => _ = _c.EliminarProveedorAsync(p.Id)), "danger");

        var acciones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        acciones.Children.Add(btnActivar);
        acciones.Children.Add(btnEditar);
        acciones.Children.Add(btnEliminar);
        acciones.Children.Add(new Border { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch });
        acciones.Children.Add(btnCambiarModelo);

        var header = Ui.HStack(8,
            Ui.Txt(p.Nombre, 15, Ui.Text, FontWeight.SemiBold, wrap: false),
            estadoChip,
            confianzaChip,
            new Border { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch },
            Ui.Txt(p.TieneKey ? "✓ clave guardada" : "⚠ sin clave", 10.5, p.TieneKey ? Ui.OnPrimary : Ui.Accent, wrap: false));

        var urlTxt = Ui.Txt(p.BaseUrl, 11, Ui.Muted, wrap: false);
        urlTxt.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;

        var descTxt = Ui.Txt(p.Descripcion, 12, Ui.Text, wrap: true);
        descTxt.TextWrapping = Avalonia.Media.TextWrapping.Wrap;

        var modeloRow = Ui.HStack(8,
            Ui.Txt("Modelo por defecto:", 11, Ui.Muted, wrap: false),
            modeloDefectoTxt,
            new Border { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch },
            btnCambiarModelo);

        var modelosSection = p.Modelos != null && p.Modelos.Count > 0
            ? Ui.VStack(6, Ui.Txt("Modelos disponibles:", 10.5, Ui.Muted, wrap: false), modelosLista)
            : (Control)new Border();

        var tarjeta = Ui.Card(
            Ui.VStack(10,
                header,
                descTxt,
                urlTxt,
                modelosSection,
                Ui.HStack(8, estadoChip, confianzaChip),
                acciones,
                modeloRow),
            Ui.SurfaceHigh, 12, new Thickness(16));

        tarjeta.Margin = new Thickness(0, 0, 0, 8);
        return tarjeta;
    }

    private void MostrarFormularioNuevo(ProveedorInfo? editar)
    {
        var panel = new StackPanel { Spacing = 10 };
        var esNuevo = editar == null;

        _txtNuevoNombre = Ui.Input("Nombre (ej. OpenAI, Anthropic)");
        _txtNuevoNombre.Text = editar?.Nombre ?? "";
        _txtNuevaUrl = Ui.Input("baseURL (ej. https://api.openai.com/v1)");
        _txtNuevaUrl.Text = editar?.BaseUrl ?? "";
        _txtNuevaDesc = Ui.Input("Descripción / por qué usar esta ruta");
        _txtNuevaDesc.Text = editar?.Descripcion ?? "";
        _txtNuevaKey = Ui.Input("Clave de API (solo si la cambias)", password: true);
        _txtNuevaKey.Text = editar?.TieneKey == true ? "••••••••" : "";

        _cmbNuevaConfianza = new ComboBox { ItemsSource = new[] { "alta", "media", "baja" }, SelectedIndex = 0, Width = 120 };
        if (editar != null)
        {
            var idx = Array.IndexOf(new[] { "alta", "media", "baja" }, editar.Confianza);
            _cmbNuevaConfianza.SelectedIndex = idx >= 0 ? idx : 0;
        }

        _chkNuevoActivo = new CheckBox { Content = "Activado", IsChecked = editar?.Activado ?? true };

        var modelosNota = Ui.Txt(
            "Los modelos se descubren automáticamente al conectar al proveedor. " +
            "Elige cuál será el modelo por defecto (el que responde cuando seleccionas este proveedor).",
            11, Ui.Muted, wrap: true);
        modelosNota.TextWrapping = Avalonia.Media.TextWrapping.Wrap;

        var btnGuardar = Ui.Btn(esNuevo ? "Crear proveedor" : "Guardar cambios", () => GuardarProveedor(editar), "primary");
        var btnCancelar = Ui.Btn("Cancelar", () => _lista.Children.Remove(panel), "text");

        var form = Ui.VStack(12,
            Ui.Txt(esNuevo ? "Nuevo proveedor de modelo" : "Editar proveedor", 15, Ui.Text, FontWeight.SemiBold, wrap: false),
            _txtNuevoNombre,
            _txtNuevaUrl,
            _txtNuevaDesc,
            _txtNuevaKey,
            Ui.HStack(10, _chkNuevoActivo, new Border { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch }, Ui.Txt("Confianza:", 11, Ui.Muted, wrap: false), _cmbNuevaConfianza),
            modelosNota,
            Ui.HStack(10, btnCancelar, new Border { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch }, btnGuardar));

        var cardForm = Ui.Card(form, Ui.SurfaceHigh, 12, new Thickness(16));
        cardForm.Margin = new Thickness(18, 8, 18, 8);

        _lista.Children.Add(cardForm);
        _scroll.ScrollToEnd();
    }

    private async void GuardarProveedor(ProveedorInfo? editar)
    {
        var nombre = _txtNuevoNombre?.Text?.Trim() ?? "";
        var url = _txtNuevaUrl?.Text?.Trim() ?? "";
        var desc = _txtNuevaDesc?.Text?.Trim() ?? "";
        var key = _txtNuevaKey?.Text;
        var confianza = _cmbNuevaConfianza?.SelectedItem as string ?? "media";
        var activado = _chkNuevoActivo?.IsChecked ?? true;

        if (nombre.Length == 0) { _c.Notice = "El nombre es obligatorio."; return; }
        if (url.Length == 0) { _c.Notice = "La baseURL es obligatoria."; return; }

        try
        {
            if (editar == null)
                await _c.ActualizarProveedorAsync(nombre.ToLower().Replace(" ", "-"), nombre, url, desc, key, activado, confianza);
            else
                await _c.ActualizarProveedorAsync(editar.Id, nombre, url, desc, key, activado, confianza);

            _c.Notice = editar == null ? "Proveedor creado." : "Proveedor actualizado.";
            // Eliminar el panel de formulario dinámico (último child del scroll)
            if (_scroll.Content is StackPanel sp && sp.Children.Count > 0)
            {
                var ultimo = sp.Children[sp.Children.Count - 1];
                if (ultimo is Border bd && bd.Child is StackPanel) sp.Children.RemoveAt(sp.Children.Count - 1);
            }
        }
        catch (Exception e) { _c.Notice = "Error: " + e.Message; }
    }

    private void MostrarFormularioModelo(ProveedorInfo p)
    {
        var panel = new StackPanel { Spacing = 10 };
        var modelos = p.Modelos ?? new List<(string Id, string Nombre, string Descripcion)>();

        if (modelos.Count == 0)
        {
            panel.Children.Add(Ui.Txt("Este proveedor no tiene modelos cargados. Conecta al servidor para descubrirlos.", 13, Ui.Muted, wrap: true));
            panel.Children.Add(Ui.Btn("Cerrar", () => _lista.Children.Remove(panel), "text"));
            var cardVacio = Ui.Card(panel, Ui.SurfaceHigh, 12, new Thickness(16));
            cardVacio.Margin = new Thickness(18, 8, 18, 8);
            _lista.Children.Add(cardVacio);
            return;
        }

        var cmbModelo = new ComboBox { ItemsSource = modelos.Select(m => m.Nombre + " (" + m.Id + ")").ToList(), Width = 300 };
        var idxActual = modelos.Select(m => m.Id).ToList().IndexOf(p.ModeloPorDefecto ?? "");
        if (idxActual >= 0) cmbModelo.SelectedIndex = idxActual;
        else if (cmbModelo.Items.Count > 0) cmbModelo.SelectedIndex = 0;

        var btnGuardar = Ui.Btn("Guardar modelo por defecto", async () =>
        {
            var sel = cmbModelo.SelectedIndex;
            if (sel >= 0 && sel < modelos.Count)
            {
                await _c.EstablecerModeloPorDefectoAsync(p.Id, modelos[sel].Id);
                _c.Notice = "Modelo por defecto actualizado: " + modelos[sel].Nombre;
                _lista.Children.Remove(panel);
                CargarLista();
            }
        }, "primary");

        var btnCancelar = Ui.Btn("Cancelar", () => _lista.Children.Remove(panel), "text");

        panel.Children.Add(Ui.Txt("Modelo por defecto para «" + p.Nombre + "»", 15, Ui.Text, FontWeight.SemiBold, wrap: false));
        panel.Children.Add(Ui.Txt("Este modelo responderá cuando elijas este proveedor en una conversación.", 12, Ui.Muted, wrap: true));
        panel.Children.Add(cmbModelo);
        panel.Children.Add(Ui.HStack(10, btnCancelar, new Border { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch }, btnGuardar));

        var cardModelo = Ui.Card(panel, Ui.SurfaceHigh, 12, new Thickness(16));
        cardModelo.Margin = new Thickness(18, 8, 18, 8);
        _lista.Children.Add(cardModelo);
    }
}

/// <summary>Modelo de un proveedor (para uso interno de la vista).</summary>
internal sealed record ModeloProveedor(string Id, string Nombre, string Descripcion);