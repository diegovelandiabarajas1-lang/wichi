using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Wichi.Core;
using Wichi.Voz;

namespace Wichi.App;

/// <summary>Ajustes → Perfiles y voz: una tarjeta por persona (Wichi Identity) y debajo cuándo escuchar (Wichi Listener).</summary>
public sealed class VozView : UserControl
{
    private readonly AppController _c;
    private readonly StackPanel _raiz = new() { Spacing = 14 };
    private string? _abierto;   // id del perfil que se está viendo por dentro

    public VozView(AppController c)
    {
        _c = c;
        Content = _raiz;
        _ = PintarAsync();
    }

    private static Control Seccion(string titulo, params Control[] cuerpo) =>
        Ui.Card(Ui.VStack(10, new Control[] { Ui.Txt(titulo, 16, Ui.Text, FontWeight.SemiBold) }.Concat(cuerpo).ToArray()), Ui.SurfaceHigh, 18, new Thickness(18));
    private static Control Nota(string t) => Ui.Txt(t, 13.5, Ui.Muted);

    private async Task PintarAsync()
    {
        var estado = await VozServicio.EstadoAsync(_c);
        _raiz.Children.Clear();
        if (estado == null)
        {
            _raiz.Children.Add(Seccion("Perfiles", Nota("Tu Wichi no responde o es de una versión sin perfiles. Enciéndelo desde «Mi Wichi»; si ya estaba encendido, apágalo y vuelve a encenderlo para actualizarlo.")));
            return;
        }
        var perfiles = (estado["perfiles"] as JsonArray ?? new JsonArray()).OfType<JsonObject>().ToList();
        // la nota de la base de conocimiento manda: se copia al perfil antes de enseñarlo
        foreach (var p in perfiles)
        {
            CrearNota(Id(p), Texto(p, "nombre"), Texto(p, "nota"));   // los creados desde el celular aún no la tienen
            await _c.SincronizarNotaAsync(Id(p));
        }
        var modo = (string?)estado["modo"] ?? "apagado";

        if (_abierto != null && perfiles.FirstOrDefault(p => Id(p) == _abierto) is { } elegido) { _raiz.Children.Add(Detalle(elegido, modo)); return; }
        _abierto = null;

        var tarjetas = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var p in perfiles) tarjetas.Children.Add(Tarjeta(p));
        tarjetas.Children.Add(TarjetaNueva());
        _raiz.Children.Add(tarjetas);

        if (!VozServicio.ModelosListos) _raiz.Children.Add(SeccionDescarga());
        else
        {
            string? mic = null;
            try { mic = Microfono.Nombre(); } catch { }
            _raiz.Children.Add(Seccion("Micrófono", Nota(mic ?? "No encuentro ningún micrófono. Conecta uno para usar la voz.")));
        }
        _raiz.Children.Add(SeccionModo(modo));
    }

    // ───────── Tarjetas ─────────
    private static string Id(JsonObject p) => (string?)p["id"] ?? "";
    private static string Texto(JsonObject p, string campo) => (string?)p[campo] ?? "";
    private static string Intereses(JsonObject p) => string.Join(", ", (p["intereses"] as JsonArray)?.Select(x => (string?)x) ?? Array.Empty<string?>());

    private static Bitmap? Imagen(JsonObject p)
    {
        var uri = Texto(p, "imagen");
        var i = uri.IndexOf(',');
        if (i < 0) return null;
        try { return new Bitmap(new MemoryStream(Convert.FromBase64String(uri[(i + 1)..]))); } catch { return null; }
    }

    /// <summary>Lo de arriba de la tarjeta: tu imagen, la portada creada con IA o la inicial.</summary>
    private static Control Cabecera(JsonObject p, double alto, CornerRadius redondeo)
    {
        if (Imagen(p) is { } img) return new Border { Height = alto, CornerRadius = redondeo, ClipToBounds = true, Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill } };
        var colores = (p["portada"]?["colores"] as JsonArray)?.Select(x => (string?)x ?? "").ToArray();
        IBrush fondo = Ui.SurfaceTop;
        if (colores is { Length: 2 })
            fondo = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse(colores[0]), 0), new GradientStop(Color.Parse(colores[1]), 1) },
            };
        var simbolos = string.Join(" ", (p["portada"]?["simbolos"] as JsonArray)?.Select(x => (string?)x) ?? Array.Empty<string?>());
        var nombre = Texto(p, "nombre");
        var centro = Ui.Txt(simbolos.Length > 0 ? simbolos : nombre.Length > 0 ? nombre[..1].ToUpperInvariant() : "?", alto / 4, simbolos.Length > 0 ? Brushes.White : Ui.Muted, FontWeight.SemiBold, wrap: false);
        centro.HorizontalAlignment = HorizontalAlignment.Center; centro.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Height = alto, CornerRadius = redondeo, Background = fondo, Child = centro };
    }

    private static Border Marco(Control contenido) => new()
    {
        Width = 210, Height = 330, Margin = new Thickness(0, 0, 14, 14), CornerRadius = new CornerRadius(24), Background = Ui.SurfaceHigh,
        BorderBrush = Ui.Border, BorderThickness = new Thickness(1), Child = contenido,
    };

    /// <summary>La etiqueta del nombre: una cinta con filo de color a la izquierda.</summary>
    private static Control EtiquetaNombre(string nombre)
    {
        var t = Ui.Txt(nombre, 15, Ui.Text, FontWeight.SemiBold, wrap: false);
        t.TextTrimming = TextTrimming.CharacterEllipsis; t.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border { Margin = new Thickness(18, 12, 18, 0), Padding = new Thickness(10, 6), CornerRadius = new CornerRadius(8), Background = Ui.SurfaceTop, BorderBrush = Ui.Primary, BorderThickness = new Thickness(3, 0, 0, 0), Child = t };
    }

    private Control Tarjeta(JsonObject p)
    {
        var descripcion = Texto(p, "descripcion") is { Length: > 0 } d ? d : Intereses(p) is { Length: > 0 } i ? i : "Sin descripción todavía.";
        var resumen = Ui.Txt(descripcion, 13, Ui.Muted);
        resumen.TextAlignment = TextAlignment.Center; resumen.MaxLines = 4; resumen.TextTrimming = TextTrimming.WordEllipsis; resumen.Margin = new Thickness(16, 12, 16, 0);
        var entrar = Ui.Btn("→", () => { _abierto = Id(p); _ = PintarAsync(); }, "tonal", 64);
        entrar.HorizontalAlignment = HorizontalAlignment.Center; entrar.HorizontalContentAlignment = HorizontalAlignment.Center; entrar.Margin = new Thickness(0, 0, 0, 14);
        ToolTip.SetTip(entrar, "Ver el perfil");
        var cuerpo = new DockPanel();
        var arriba = Cabecera(p, 140, new CornerRadius(23, 23, 0, 0));
        DockPanel.SetDock(arriba, Dock.Top); DockPanel.SetDock(entrar, Dock.Bottom);
        cuerpo.Children.Add(arriba); cuerpo.Children.Add(entrar);
        cuerpo.Children.Add(Ui.VStack(0, EtiquetaNombre(Texto(p, "nombre") + (Id(p) == _c.PerfilActivo ? "  ✓" : "")), resumen));
        return Marco(cuerpo);
    }

    private Control TarjetaNueva()
    {
        var mas = new Button
        {
            Content = new TextBlock { Text = "+", FontSize = 72, FontWeight = FontWeight.Light, Foreground = Ui.Primary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            Background = Ui.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(24),
        };
        ToolTip.SetTip(mas, "Crear un perfil");
        mas.Click += async (_, _) =>
        {
            if (await VozServicio.DatosAsync("Nuevo perfil", new("", "", "", "")) is not { } d || _c.Api is not { } a) return;
            try
            {
                var r = await a.PostAsync("/api/voz/perfil", d.Json());
                _abierto = (string?)r?["data"]?["id"];
                if (_abierto != null) CrearNota(_abierto, d.Nombre, "");
            }
            catch (Exception e) { _c.Notice = "Perfil: " + e.Message; }
            await PintarAsync();
        };
        return Marco(mas);
    }

    private void CrearNota(string id, string nombre, string texto)
    {
        if (_c.BaseDeConocimiento() is not { } v) return;
        try { if (NotasIdentidad.Buscar(v.Root, id) == null) NotasIdentidad.Escribir(v.Root, id, nombre, texto); }
        catch (Exception e) { _c.Notice = "No pude crear la nota en tu base de conocimiento: " + e.Message; }
    }

    // ───────── Dentro de un perfil ─────────
    private Control Detalle(JsonObject p, string modo)
    {
        var id = Id(p);
        var nombre = Texto(p, "nombre");
        var conVoz = (bool?)p["tieneVoz"] == true;
        var activo = id == _c.PerfilActivo;
        var cambios = (string campo, JsonNode? valor) => HacerAsync(a => a.PutAsync($"/api/voz/perfil/{id}", new JsonObject { [campo] = valor }));

        var cuadro = Ui.Input("Lo que Wichi debe saber de esta persona: preferencias, datos, contexto…");
        cuadro.AcceptsReturn = true; cuadro.TextWrapping = TextWrapping.Wrap; cuadro.MinHeight = 140; cuadro.MaxHeight = 320; cuadro.MaxLength = 8000;
        var vault = _c.BaseDeConocimiento();
        string? archivo = null;
        try { if (vault != null) archivo = NotasIdentidad.Buscar(vault.Root, id); cuadro.Text = archivo != null ? NotasIdentidad.Leer(archivo) : Texto(p, "nota"); }
        catch { cuadro.Text = Texto(p, "nota"); }

        var guardarNota = Ui.Btn("Guardar nota", async () =>
        {
            var texto = cuadro.Text ?? "";
            try { if (_c.BaseDeConocimiento() is { } v) NotasIdentidad.Escribir(v.Root, id, nombre, texto); }
            catch (Exception e) { _c.Notice = "No pude guardar la nota: " + e.Message; return; }
            await cambios("nota", texto);
        }, "primary");

        var acciones = new WrapPanel();
        void Accion(Button b) { b.Margin = new Thickness(0, 0, 8, 8); acciones.Children.Add(b); }
        Accion(Ui.Btn(activo ? "Dejar de usar" : "Usar este perfil", async () =>
        {
            if (activo) _c.UsarPerfil("", "");
            else
            {
                _c.UsarPerfil(id, nombre);
                // con todo apagado Wichi no aplica ningún perfil: se enciende solo Identity, sin escuchar voces
                if (modo == "apagado") await CambiarModoAsync("perfiles", false);
            }
            await PintarAsync();
        }, "primary"));
        Accion(Ui.Btn("Editar datos", async () =>
        {
            if (await VozServicio.DatosAsync("Editar perfil", new(nombre, Texto(p, "descripcion"), Texto(p, "trato"), Intereses(p))) is { } d)
                await HacerAsync(a => a.PutAsync($"/api/voz/perfil/{id}", d.Json()));
        }));
        Button? portada = null;
        portada = Ui.Btn("Portada con IA", async () =>
        {
            portada!.IsEnabled = false; portada.Content = "Creando portada… (hasta 1 min)";
            await HacerAsync(async a =>
            {
                var r = await a.PostAsync($"/api/voz/perfil/{id}/portada", new JsonObject());
                if (Texto(p, "imagen").Length > 0) await a.PutAsync($"/api/voz/perfil/{id}", new JsonObject { ["imagen"] = "" });
                return r;
            });
        });
        Accion(portada);
        Accion(Ui.Btn("Elegir imagen…", async () => { if (await ElegirImagenAsync() is { } uri) await cambios("imagen", uri); }));
        if (Texto(p, "imagen").Length > 0 || p["portada"] is JsonObject)
            Accion(Ui.Btn("Quitar imagen", () => _ = HacerAsync(a => a.PutAsync($"/api/voz/perfil/{id}", new JsonObject { ["imagen"] = "", ["portada"] = new JsonObject() }))));
        if (VozServicio.ModelosListos)
            Accion(Ui.Btn(conVoz ? "Volver a grabar la voz" : "Añadir su voz", async () =>
            {
                if (!await VozServicio.SiNoAsync("Antes de grabar", "La persona que va a hablar tiene que estar de acuerdo: se guardará una huella de su voz, cifrada, en tu Wichi.", "Está de acuerdo", "Cancelar")) return;
                try { await VozServicio.RegistrarAsync(_c, perfil: id, nombre: nombre); } catch (Exception e) { _c.Notice = "Voz: " + e.Message; }
                await PintarAsync();
            }));
        if (conVoz) Accion(Ui.Btn("Olvidar voz", () => Overlays.Confirm("¿Olvidar la voz?", $"{nombre} conserva su perfil, pero Wichi deja de reconocer su voz.", "Olvidar", () => _ = cambios("olvidarVoz", true))));
        Accion(Ui.Btn("Borrar perfil", () => Overlays.Confirm("¿Borrar el perfil?", $"Se borra el perfil de {nombre} y su huella de voz. No se puede deshacer." + (archivo != null ? " Su nota se queda en tu base de conocimiento." : ""), "Borrar", () =>
        {
            if (activo) _c.UsarPerfil("", "");
            _abierto = null;
            _ = HacerAsync(a => a.DeleteAsync($"/api/voz/perfil/{id}"));
        }), "danger"));

        var datos = new List<Control>();
        void Dato(string titulo, string valor) { if (valor.Length > 0) datos.Add(Ui.VStack(2, Ui.Txt(titulo, 12, Ui.Muted), Ui.Txt(valor, 14, Ui.Text))); }
        Dato("Descripción", Texto(p, "descripcion"));
        Dato("Cómo tratarlo", Texto(p, "trato"));
        Dato("Intereses", Intereses(p));
        Dato("Voz", conVoz ? "Wichi la reconoce" : "Sin voz registrada");

        var dondeNota = vault != null
            ? $"Es su nota en tu base de conocimiento ({NotasIdentidad.Carpeta}/). También puedes editarla allí."
            : "No tienes una base de conocimiento activa: la nota se guarda con el perfil. Si activas una, se crea allí.";
        var volver = Ui.Btn("← Todos los perfiles", () => { _abierto = null; _ = PintarAsync(); }, "text");
        volver.HorizontalAlignment = HorizontalAlignment.Left;

        return Ui.VStack(14, volver,
            Ui.VStack(0, Cabecera(p, 180, new CornerRadius(20)), EtiquetaNombre(nombre)),
            acciones,
            Seccion("Sus datos", datos.ToArray()),
            Seccion("Base de conocimiento", Nota(dondeNota + " Lo que pongas aquí se envía al modelo de IA cuando hablas como esta persona."), cuadro, guardarNota));
    }

    /// <summary>Una imagen tuya, reducida para que viaje con el perfil a tus otros aparatos.</summary>
    private async Task<string?> ElegirImagenAsync()
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return null;
        var f = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Imagen del perfil", FileTypeFilter = new[] { FilePickerFileTypes.ImageAll } });
        if (f.Count == 0) return null;
        try
        {
            foreach (var ancho in new[] { 480, 360, 240 })
            {
                await using var s = await f[0].OpenReadAsync();
                using var img = Bitmap.DecodeToWidth(s, ancho);
                using var m = new MemoryStream();
                img.Save(m);
                var uri = "data:image/png;base64," + Convert.ToBase64String(m.ToArray());
                if (uri.Length <= 590_000) return uri;
            }
            _c.Notice = "Esa imagen sigue siendo demasiado grande.";
        }
        catch (Exception e) { _c.Notice = "No pude abrir la imagen: " + e.Message; }
        return null;
    }

    // ───────── Voz ─────────
    private Control SeccionDescarga()
    {
        var avance = new ProgressBar { Minimum = 0, Maximum = 1, IsVisible = false };
        Button? boton = null;
        boton = Ui.Btn($"Descargar ({Modelos.BytesTotales / 1_000_000} MB)", async () =>
        {
            boton!.IsEnabled = false; avance.IsVisible = true;
            try { await Modelos.DescargarAsync(VozServicio.Carpeta, new Progress<double>(v => avance.Value = v)); await PintarAsync(); }
            catch (Exception e) { _c.Notice = "No pude descargar la voz: " + e.Message; boton.IsEnabled = true; avance.IsVisible = false; }
        }, "primary");
        return Seccion("Modelos de voz", Nota("Para reconocer voces y entender lo que dices, todo dentro de este PC. Se descargan una vez."), boton, avance);
    }

    private Control SeccionModo(string actual)
    {
        var opciones = new[]
        {
            ("apagado", "Apagado", "No usa perfiles ni escucha quién habla."),
            ("perfiles", "Solo perfiles", "Usa el perfil que elijas, sin identificar voces."),
            ("reconocer", "Reconocer guardadas", "Reconoce a quien ya tiene voz registrada. A los demás no les pregunta ni guarda nada suyo."),
            ("ofrecer", "Reconocer y ofrecer perfil", "A una voz nueva le pregunta, antes de responderle, si quiere un perfil."),
        };
        var filas = opciones.Select(o =>
        {
            var (id, nombre, ayuda) = o;
            var b = Ui.Btn((id == actual ? "● " : "○ ") + nombre, async () => await CambiarModoAsync(id, false), id == actual ? "primary" : "tonal", 260);
            return (Control)Ui.VStack(2, b, Nota(ayuda));
        }).ToArray();
        return Seccion("Cuándo escuchar", filas.Append(Nota("Al reconocer, el botón del micrófono del chat graba y entiende en este PC; si no, abre el dictado de Windows o macOS.")).ToArray());
    }

    private async Task CambiarModoAsync(string modo, bool enterado)
    {
        if (_c.Api is not { } a) return;
        try
        {
            var r = (await a.PutAsync("/api/voz/modo", new JsonObject { ["modo"] = modo, ["enterado"] = enterado }))?["data"];
            if ((string?)r?["aviso"] is { } aviso) Overlays.Confirm("¿Dejar de ofrecer perfiles?", aviso, "Entiendo, desactivar", () => _ = CambiarModoAsync(modo, true));
            else await PintarAsync();
        }
        catch (Exception e) { _c.Notice = "Voz: " + e.Message; }
    }

    private async Task HacerAsync(Func<Api, Task<JsonNode?>> accion)
    {
        if (_c.Api is not { } a) return;
        try { await accion(a); } catch (Exception e) { _c.Notice = "Perfil: " + e.Message; }
        await PintarAsync();
    }
}
