using Avalonia.Styling;
﻿using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Cuadro de mensaje: texto, adjuntos, menú de «/» (skills y comandos) y botón de enviar/detener. Se usa en el inicio y en el chat.</summary>
public sealed class Composer : Border
{
    private readonly AppController _c;
    private readonly Func<string, Task> _send;
    private readonly TextBox _box;
    private readonly WrapPanel _chips = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
    private readonly Popup _slash;
    private readonly ListBox _slashList = new() { Background = Ui.SurfaceHigh, MaxHeight = 280, MinWidth = 360 };
    private readonly Button _sendBtn;
    private List<(string Name, string Desc)> _sugeridos = new();

    public TextBox Box => _box;
    public bool SlashOpen => _slash.IsOpen;
    public int SlashCount => _sugeridos.Count;

    public Composer(AppController c, Func<string, Task> send, string placeholder, Control? left = null)
    {
        _c = c; _send = send;
        Background = Ui.SurfaceHigh; CornerRadius = new CornerRadius(26); Padding = new Thickness(14, 10, 10, 10);
        BorderBrush = Ui.Border; BorderThickness = new Thickness(1);

        _box = new TextBox
        {
            Watermark = placeholder, AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxHeight = 180, MinHeight = 38,
            Background = Ui.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.Text, FontSize = 15.5,
            Padding = new Thickness(4, 8),
        };
        foreach (var key in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "TextControlBackgroundDisabled",
                                    "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused", "TextControlBorderBrushDisabled" })
            _box.Resources[key] = Ui.Transparent;
        _box.Resources["TextControlBorderThemeThicknessFocused"] = new Thickness(0);
        _box.Resources["TextControlBorderThemeThickness"] = new Thickness(0);
        _box.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        _box.TextChanged += (_, _) => UpdateSlash();

        var attach = new Button
        {
            Background = Ui.Transparent, CornerRadius = new CornerRadius(16), Width = 32, Height = 32, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center,
            Content = new Avalonia.Controls.Shapes.Path
            {
                // el clip elegido para Wichi (mismo dibujo que en la app móvil)
                Data = Avalonia.Media.Geometry.Parse("M16.5,8 v7.5 a5,5 0 0 1 -10,0 V5.5 a3.5,3.5 0 0 1 7,0 v9.5 a2,2 0 0 1 -4,0 V7.5"),
                Stroke = Ui.Text, StrokeThickness = 1.7, StrokeLineCap = Avalonia.Media.PenLineCap.Round, StrokeJoin = Avalonia.Media.PenLineJoin.Round,
                Width = 17, Height = 17, Stretch = Avalonia.Media.Stretch.Uniform,
            },
        };
        // el clip nunca lleva círculo de fondo (ni al pasar el ratón, ni al pulsar, ni al enfocar)
        foreach (var key in new[] { "ButtonBackground", "ButtonBackgroundPointerOver", "ButtonBackgroundPressed", "ButtonBackgroundDisabled",
                                    "ButtonBorderBrush", "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed", "ButtonBorderBrushDisabled" })
            attach.Resources[key] = Ui.Transparent;
        attach.BorderThickness = new Thickness(0);
        attach.Focusable = false;
        ToolTip.SetTip(attach, "Adjuntar archivos o imágenes (también puedes arrastrarlos a la ventana)");
        attach.Click += async (_, _) => await PickFilesAsync();

        _sendBtn = new Button { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center, FontSize = 17, FontWeight = Avalonia.Media.FontWeight.Bold };
        _sendBtn.Click += async (_, _) => await OnSendClickAsync();

        var mic = new Button
        {
            Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(16), Width = 32, Height = 32, Padding = new Thickness(0), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Content = new Avalonia.Controls.Shapes.Path
            {
                // el micrófono de contorno elegido para Wichi (mismo dibujo que en la app móvil)
                Data = Avalonia.Media.Geometry.Parse("M12,2.5 a3,3 0 0 1 3,3 v6 a3,3 0 0 1 -6,0 v-6 a3,3 0 0 1 3,-3 z M5.5,11 a6.5,6.5 0 0 0 13,0 M12,17.5 v3.5 M8.5,21 h7"),
                Stroke = Ui.Text, StrokeThickness = 1.6, StrokeLineCap = Avalonia.Media.PenLineCap.Round, StrokeJoin = Avalonia.Media.PenLineJoin.Round,
                Width = 17, Height = 17, Stretch = Avalonia.Media.Stretch.Uniform,
            },
        };
        ToolTip.SetTip(mic, "Hablar. Con la voz activada en Ajustes, Wichi escucha y reconoce quién eres; si no, abre el dictado del sistema.");
        mic.Click += async (_, _) => { if (await VozServicio.EscuchaActivaAsync(_c)) await VozServicio.HablarAsync(_c, _send); else Dictate(); };

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto"), VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(attach);
        if (left != null) { left.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(left, 1); row.Children.Add(left); }
        var spacer = new Border(); Grid.SetColumn(spacer, 2); row.Children.Add(spacer);
        Grid.SetColumn(mic, 3); row.Children.Add(mic);
        Grid.SetColumn(_sendBtn, 4); row.Children.Add(_sendBtn);

        // Menú de «/» minimalista: una línea por comando (icono pequeño, nombre y una frase corta en gris), sin bordes ni cajas por fila
        _slashList.Styles.Add(new Avalonia.Styling.Style(x => x.OfType<ListBoxItem>()) { Setters = { new Avalonia.Styling.Setter(ListBoxItem.PaddingProperty, new Thickness(10, 0)), new Avalonia.Styling.Setter(ListBoxItem.MinHeightProperty, 0.0), new Avalonia.Styling.Setter(ListBoxItem.CornerRadiusProperty, new CornerRadius(8)), new Avalonia.Styling.Setter(ListBoxItem.MarginProperty, new Thickness(4, 1)) } });
        _slashList.Background = Ui.Transparent; _slashList.MaxHeight = 264; _slashList.Padding = new Thickness(0, 4);
        _slashList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<(string Name, string Desc)>((it, _) =>
        {
            var fila = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 10, Height = 34 };
            var ic = Icons.Make(IconoDe(it.Name), 17, Ui.Muted); ic.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
            fila.Children.Add(ic);
            fila.Children.Add(new TextBlock { Text = it.Name, FontSize = 13.5, FontWeight = Avalonia.Media.FontWeight.Medium, Foreground = Ui.Text, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            var corta = Corta(it.Desc);
            if (corta.Length > 0) fila.Children.Add(new TextBlock { Text = corta, FontSize = 12.5, Foreground = Ui.Muted, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis, MaxWidth = 360 });
            return fila;
        }, true);
        _slashList.PointerReleased += (_, _) => { if (_slashList.SelectedItem is ValueTuple<string, string> s) Pick(s); };
        _slash = new Popup
        {
            PlacementTarget = this, Placement = PlacementMode.TopEdgeAlignedLeft, IsLightDismissEnabled = false,
            Child = new Border { Background = Ui.SurfaceHigh, BorderBrush = Ui.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Child = _slashList, Margin = new Thickness(0, 0, 0, 6), BoxShadow = new Avalonia.Media.BoxShadows(new Avalonia.Media.BoxShadow { Blur = 18, Color = Avalonia.Media.Color.FromArgb(120, 0, 0, 0), OffsetY = 4 }) },
        };

        Child = Ui.VStack(0, _chips, _box, row, _slash);
        _c.Attachments.CollectionChanged += (_, _) => RebuildChips();
        _c.PropertyChanged += OnCtl;
        RebuildChips();
        Refresh();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    /// <summary>Dictado: pone el cursor en el cuadro y abre el dictado del sistema (Windows: Win+H). En otros sistemas explica el atajo.</summary>
    private void Dictate()
    {
        _box.Focus();
        if (OperatingSystem.IsWindows())
        {
            const byte LWIN = 0x5B, H = 0x48; const uint UP = 2;
            keybd_event(LWIN, 0, 0, UIntPtr.Zero); keybd_event(H, 0, 0, UIntPtr.Zero);
            keybd_event(H, 0, UP, UIntPtr.Zero); keybd_event(LWIN, 0, UP, UIntPtr.Zero);
        }
        else _c.Notice = OperatingSystem.IsMacOS() ? "Pulsa Fn dos veces para dictar sobre el cuadro de texto." : "Usa el dictado de tu sistema (por ejemplo, el de tu teclado) sobre el cuadro de texto.";
    }

    private void OnCtl(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppController.Busy) or nameof(AppController.Commands)) { Refresh(); UpdateSlash(); }
        if (e.PropertyName == nameof(AppController.PerfilActivo)) RebuildChips();
    }

    private static readonly Avalonia.Media.Imaging.Bitmap SendLogo = new(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/enviar.png")));

    private void Refresh()
    {
        if (_c.Busy && Box.Text.IsEmpty())
        {
            // el agente trabaja y no hay nada escrito: el botón detiene
            _sendBtn.Content = "■"; _sendBtn.Background = Ui.ErrorBg; _sendBtn.Foreground = Ui.Error;
            ToolTip.SetTip(_sendBtn, "Detener al agente");
        }
        else
        {
            // enviar: el logo de Wichi (su propia flecha es la flecha de enviar)
            _sendBtn.Content = new Image { Source = SendLogo, Width = 36, Height = 36 };
            _sendBtn.Background = Ui.Transparent;
            ToolTip.SetTip(_sendBtn, "Enviar (Enter)");
        }
    }

    private async Task OnSendClickAsync()
    {
        if (_c.Busy && Box.Text.IsEmpty()) { await _c.InterruptAsync(); return; }
        await SubmitAsync();
    }

    private async Task SubmitAsync()
    {
        var t = _box.Text ?? "";
        if (t.Trim().Length == 0 && _c.Attachments.Count == 0) return;
        _box.Text = "";
        _slash.IsOpen = false;
        _c.HablanteSiguiente = null; // lo escrito no lleva el trato de la última voz
        await _send(t);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_slash.IsOpen && _sugeridos.Count > 0)
        {
            if (e.Key == Key.Down) { _slashList.SelectedIndex = Math.Min(_sugeridos.Count - 1, _slashList.SelectedIndex + 1); _slashList.ScrollIntoView(_slashList.SelectedIndex); e.Handled = true; return; }
            if (e.Key == Key.Up) { _slashList.SelectedIndex = Math.Max(0, _slashList.SelectedIndex - 1); _slashList.ScrollIntoView(_slashList.SelectedIndex); e.Handled = true; return; }
            if (e.Key is Key.Tab or Key.Enter) { Pick(_sugeridos[Math.Max(0, _slashList.SelectedIndex)]); e.Handled = true; return; }
            if (e.Key == Key.Escape) { _slash.IsOpen = false; e.Handled = true; return; }
        }
        if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            e.Handled = true;
            _ = SubmitAsync();
        }
        // Pegar (Ctrl+V / Cmd+V en Mac): si el portapapeles trae archivos o una imagen, se adjuntan (como con el clip o
        // arrastrando); si no, se pega el texto a mano. Se toma el control completo del pegado porque, sin esto, pegar una
        // imagen copiada (p. ej. de una herramienta de recorte) no hacía nada: el cuadro de texto solo sabe pegar texto.
        else if (e.Key == Key.V && e.KeyModifiers.HasFlag(Atajos.Mod))
        {
            e.Handled = true;
            _ = PegarAsync();
        }
    }

    private async Task PegarAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        var cb = top?.Clipboard;
        if (cb == null) return;
        string[] formatos;
        try { formatos = await cb.GetFormatsAsync(); } catch { formatos = Array.Empty<string>(); }

        // 1) Archivos copiados (del explorador, o una imagen guardada como archivo)
        if (formatos.Contains(DataFormats.Files))
        {
            try
            {
                if (await cb.GetDataAsync(DataFormats.Files) is IEnumerable<IStorageItem> items)
                {
                    var alguno = false;
                    foreach (var it in items)
                    {
                        var path = it.TryGetLocalPath();
                        if (path == null) continue;
                        var a = await Task.Run(() => AttachReader.FromFile(path));
                        if (a != null) { _c.AddAttachment(a); alguno = true; } else _c.Notice = $"No se pudo adjuntar «{Path.GetFileName(path)}» (muy grande o ilegible).";
                    }
                    if (alguno) return;
                }
            }
            catch { }
        }

        // 2) Una imagen «pura» en el portapapeles. Primero los formatos que Avalonia puede leer como bytes (algunos
        // navegadores los ponen así); si no, el DIB clásico directo de Windows (P/Invoke: ver Win32Clipboard, hace
        // falta porque Avalonia con .NET 8 no puede leer el formato «System.Drawing.Bitmap» del portapapeles: lo
        // intenta deserializar con BinaryFormatter, deshabilitado por seguridad desde .NET 8).
        foreach (var formato in new[] { "PNG", "image/png", "public.png" })
        {
            if (!formatos.Contains(formato)) continue;
            try
            {
                if (await cb.GetDataAsync(formato) is byte[] bytes && bytes.Length > 0)
                {
                    var a = AttachReader.FromImageBytes(bytes, "imagen-pegada");
                    if (a != null) { _c.AddAttachment(a); return; }
                }
            }
            catch { }
        }
        if (Win32Clipboard.ReadDib() is { } dibBmp && AttachReader.FromImageBytes(dibBmp, "imagen-pegada") is { } a2) { _c.AddAttachment(a2); return; }

        // 3) Lo de siempre: texto, insertado donde estaba el cursor (o reemplazando la selección)
        string? texto;
        try { texto = await cb.GetTextAsync(); } catch { texto = null; }
        if (string.IsNullOrEmpty(texto)) return;
        var t = _box.Text ?? "";
        var ini = Math.Min(_box.SelectionStart, _box.SelectionEnd);
        var fin = Math.Max(_box.SelectionStart, _box.SelectionEnd);
        _box.Text = t[..Math.Min(ini, t.Length)] + texto + t[Math.Min(fin, t.Length)..];
        _box.CaretIndex = ini + texto.Length;
    }

    /// <summary>Primera frase de la descripción, a lo sumo ~64 caracteres.</summary>
    private static string Corta(string d)
    {
        d = (d ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        var i = d.IndexOfAny(new[] { '.', ':' });
        if (i > 8) d = d[..i];
        return d.Length > 64 ? d[..63].TrimEnd() + "…" : d;
    }

    /// <summary>Icono pequeño según el nombre del comando (si no se reconoce, una pieza genérica).</summary>
    private static string IconoDe(string n)
    {
        n = n.ToLowerInvariant();
        if (n.Contains("model") || n.Contains("effort")) return "chip";
        if (n.Contains("perm") || n.Contains("segur") || n.Contains("review")) return "escudo";
        if (n.Contains("search") || n.Contains("busc") || n.Contains("find")) return "buscar";
        if (n.Contains("agent") || n.Contains("task") || n.Contains("tarea")) return "robot";
        if (n.Contains("key") || n.Contains("clave") || n.Contains("login")) return "llave";
        if (n.Contains("config") || n.Contains("setting") || n.Contains("ajust")) return "ajustes";
        if (n.Contains("help") || n.Contains("ayuda") || n.Contains("init")) return "info";
        return "puzzle";
    }

    private void Pick((string Name, string Desc) s)
    {
        _box.Text = "/" + s.Name + " ";
        _box.CaretIndex = _box.Text.Length;
        _slash.IsOpen = false;
        _box.Focus();
    }

    /// <summary>Menú de «/»: al empezar el texto con / se muestran las skills y comandos que coinciden.</summary>
    private void UpdateSlash()
    {
        Refresh();
        var t = _box.Text ?? "";
        if (t.StartsWith('/') && !t.Contains(' ') && !t.Contains('\n'))
        {
            var p = t[1..];
            _sugeridos = _c.Commands.Where(x => x.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                .Concat(_c.Commands.Where(x => !x.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase) && x.Name.Contains(p, StringComparison.OrdinalIgnoreCase))).ToList();
            _slashList.ItemsSource = _sugeridos;
            if (_sugeridos.Count > 0) { _slashList.SelectedIndex = 0; _slash.MinWidth = Math.Max(360, Bounds.Width * 0.6); _slash.IsOpen = true; return; }
        }
        _slash.IsOpen = false;
    }

    private void RebuildChips()
    {
        _chips.Children.Clear();
        if (_c.PerfilActivo.Length > 0)
        {
            // Se ve siempre quién está «activo»: sus datos y su nota acompañan a lo que escribas.
            var quitar = new Button { Content = "✕", Padding = new Thickness(6, 0), Background = Ui.Transparent, Foreground = Ui.Muted, FontSize = 12 };
            quitar.Click += (_, _) => _c.UsarPerfil("", "");
            _chips.Children.Add(new Border
            {
                Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 3, 4, 3), Margin = new Thickness(0, 0, 6, 6),
                Child = Ui.HStack(4, Ui.Txt("Perfil: " + _c.PerfilActivoNombre, 12.5, Ui.Primary, wrap: false), quitar),
            });
        }
        foreach (var a in _c.Attachments.ToList())
        {
            var x = new Button { Content = "✕", Padding = new Thickness(6, 0), Background = Ui.Transparent, Foreground = Ui.Muted, FontSize = 12 };
            var att = a;
            x.Click += (_, _) => _c.Attachments.Remove(att);
            _chips.Children.Add(new Border
            {
                Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 3, 4, 3), Margin = new Thickness(0, 0, 6, 6),
                Child = Ui.HStack(4, Ui.Txt("Adjunto: " + a.Name, 12.5, Ui.Text, wrap: false), x),
            });
        }
    }

    private async Task PickFilesAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true, Title = "Adjuntar archivos o imágenes" });
        foreach (var f in files)
        {
            var path = f.TryGetLocalPath();
            if (path == null) continue;
            var a = await Task.Run(() => AttachReader.FromFile(path));
            if (a != null) _c.AddAttachment(a);
            else _c.Notice = $"No se pudo adjuntar «{Path.GetFileName(path)}» (muy grande o ilegible).";
        }
    }
}

internal static class StrExt
{
    public static bool IsEmpty(this string? s) => string.IsNullOrWhiteSpace(s);
}
