using Avalonia;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Controls;
using Wichi.App;
using Wichi.Core;

// Modo «--icon origen.webp carpetaSalida»: genera wichi.png (512), wichi-256.png y wichi.ico (16–256) con el logo recortado en círculo.
if (args.Length >= 3 && args[0] == "--icon") { MakeIcons(args[1], args[2]); return; }

if (args.Length >= 3 && args[0] == "--adaptive") { MakeAdaptive(args[1], args[2]); return; }

// Primer plano del icono adaptable de Android: círculo del logo (512) centrado en un lienzo transparente de 768 (zona segura).
if (args.Length >= 4 && args[0] == "--circle") { MakeCircle(args[1], args[2], int.Parse(args[3])); return; }

// Recorta la imagen en círculo (transparente fuera) a size x size px: para el botón de enviar.
static void MakeCircle(string src, string outFile, int size)
{
    using var bmp = SkiaSharp.SKBitmap.Decode(src) ?? throw new Exception("No pude leer la imagen");
    using var dst = new SkiaSharp.SKBitmap(size, size, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul);
    using var cv = new SkiaSharp.SKCanvas(dst);
    cv.Clear(SkiaSharp.SKColors.Transparent);
    using var path = new SkiaSharp.SKPath();
    path.AddCircle(size / 2f, size / 2f, size / 2f - 0.5f);
    cv.ClipPath(path, SkiaSharp.SKClipOperation.Intersect, true);
    using var paint = new SkiaSharp.SKPaint { FilterQuality = SkiaSharp.SKFilterQuality.High, IsAntialias = true };
    // la imagen trae un margen gris alrededor del círculo: se amplía un poco para que el círculo del logo llene el botón
    float m = size * 0.04f;
    cv.DrawBitmap(bmp, SkiaSharp.SKRect.Create(-m, -m, size + 2 * m, size + 2 * m), paint);
    using var img = SkiaSharp.SKImage.FromBitmap(dst);
    File.WriteAllBytes(outFile, img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray());
    Console.WriteLine("círculo generado: " + outFile);
}

static void MakeAdaptive(string src, string outFile)
{
    using var bmp = SkiaSharp.SKBitmap.Decode(src) ?? throw new Exception("No pude leer la imagen");
    const int can = 768, logo = 512;
    using var dst = new SkiaSharp.SKBitmap(can, can, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul);
    using var cv = new SkiaSharp.SKCanvas(dst);
    cv.Clear(SkiaSharp.SKColors.Transparent);
    using var path = new SkiaSharp.SKPath();
    path.AddCircle(can / 2f, can / 2f, logo / 2f - 0.5f);
    cv.ClipPath(path, SkiaSharp.SKClipOperation.Intersect, true);
    using var paint = new SkiaSharp.SKPaint { FilterQuality = SkiaSharp.SKFilterQuality.High, IsAntialias = true };
    cv.DrawBitmap(bmp, SkiaSharp.SKRect.Create((can - logo) / 2f, (can - logo) / 2f, logo, logo), paint);
    using var img = SkiaSharp.SKImage.FromBitmap(dst);
    File.WriteAllBytes(outFile, img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray());
    Console.WriteLine("primer plano generado: " + outFile);
}

static void MakeIcons(string src, string outDir)
{
    using var bmp = SkiaSharp.SKBitmap.Decode(src) ?? throw new Exception("No pude leer la imagen");
    Directory.CreateDirectory(outDir);
    byte[] Render(int size)
    {
        using var dst = new SkiaSharp.SKBitmap(size, size, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul);
        using var cv = new SkiaSharp.SKCanvas(dst);
        cv.Clear(SkiaSharp.SKColors.Transparent);
        using var path = new SkiaSharp.SKPath();
        path.AddCircle(size / 2f, size / 2f, size / 2f - 0.5f);
        cv.ClipPath(path, SkiaSharp.SKClipOperation.Intersect, true);
        using var paint = new SkiaSharp.SKPaint { FilterQuality = SkiaSharp.SKFilterQuality.High, IsAntialias = true };
        cv.DrawBitmap(bmp, SkiaSharp.SKRect.Create(size, size), paint);
        using var img = SkiaSharp.SKImage.FromBitmap(dst);
        return img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray();
    }
    File.WriteAllBytes(Path.Combine(outDir, "wichi.png"), Render(512));
    File.WriteAllBytes(Path.Combine(outDir, "wichi-256.png"), Render(256));
    var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
    var pngs = sizes.Select(Render).ToList();
    using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
    w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
    int offset = 6 + 16 * sizes.Length;
    for (int i = 0; i < sizes.Length; i++)
    {
        w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
        w.Write((byte)0); w.Write((byte)0); w.Write((ushort)1); w.Write((ushort)32); w.Write(pngs[i].Length); w.Write(offset);
        offset += pngs[i].Length;
    }
    foreach (var p in pngs) w.Write(p);
    File.WriteAllBytes(Path.Combine(outDir, "wichi.ico"), ms.ToArray());
    Console.WriteLine("iconos generados en " + outDir);
}

// Modo «--live carpeta»: UI con servidores y programas REALES (Docker y Wichinion local ya encendidos): Mi PC, adjuntos, QR, aviso y chat en vivo.
if (args.Length >= 2 && args[0] == "--onboarding") { Environment.ExitCode = OnboardingTests.Run(args[1]); return; }
if (args.Length >= 1 && args[0] == "--boveda") { Environment.ExitCode = BovedaTests.Run(); return; }
if (args.Length >= 1 && args[0] == "--boveda-agente") { RunBovedaAgente(); return; }
if (args.Length >= 2 && args[0] == "--boveda-ui") { RunBovedaUi(args[1]); return; }
if (args.Length >= 2 && args[0] == "--propio") { RunPropio(args[1]); return; }
if (args.Length >= 2 && args[0] == "--paquete") { RunPaquete(args[1]); return; }
if (args.Length >= 2 && args[0] == "--usage") { RunUsage(args[1]); return; }
if (args.Length >= 2 && args[0] == "--live") { RunLive(args[1]); return; }

static void RunLive(string outDir)
{
    Directory.CreateDirectory(outDir);
    AppPaths.Root = Path.Combine(Path.GetTempPath(), "wichi-live-" + Guid.NewGuid().ToString("N")[..8]);
    AppBuilder.Configure<Wichi.App.App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
    void Pump(double seconds, Func<bool>? until = null)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < seconds && !(until?.Invoke() ?? false))
        { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(30); }
    }
    int fails = 0;
    void Ok(string n, bool ok, string x = "") { Console.WriteLine($"{(ok ? "OK   " : "FALLA")} {n} {x}"); if (!ok) fails++; }
    Dispatcher.UIThread.Invoke(() =>
    {
        var c = new AppController(new MemorySecretStore());
        ((Wichi.App.App)Application.Current!).Controller = c;
        var win = new MainWindow(c) { Width = 1240, Height = 860 };
        win.Show();

        // 1) Mi PC con el estado real
        c.Screen = AppScreen.LocalStack;
        Pump(14, () => false);
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "20-mi-pc-real.png"));
        Console.WriteLine("20-mi-pc-real ok");

        // 2) Conectar a Mi PC y abrir el inicio
        var t = c.ConnectLocalAsync();
        Pump(60, () => t.IsCompleted); Pump(4);
        Ok("Conectar a Mi PC desde la app", c.Api != null && c.ServerKind == "local", c.Error ?? "");

        // 3) Adjuntos reales: texto, imagen (se reduce a JPEG), PDF/binario
        var dir = Path.Combine(AppPaths.Root, "adj"); Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "notas.md"), "# Notas MANGO-777");
        using (var bm = new SkiaSharp.SKBitmap(3000, 2000)) { using var cv = new SkiaSharp.SKCanvas(bm); cv.Clear(SkiaSharp.SKColors.SeaGreen); using var im = SkiaSharp.SKImage.FromBitmap(bm); File.WriteAllBytes(Path.Combine(dir, "foto.png"), im.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray()); }
        File.WriteAllBytes(Path.Combine(dir, "doc.bin"), new byte[2000]);
        var txt = AttachReader.FromFile(Path.Combine(dir, "notas.md")); var img = AttachReader.FromFile(Path.Combine(dir, "foto.png")); var bin = AttachReader.FromFile(Path.Combine(dir, "doc.bin"));
        Ok("adjunto de texto va dentro del mensaje", txt?.InlineText?.Contains("MANGO-777") == true);
        Ok("imagen grande se reduce a JPEG", img?.DataUri?.StartsWith("data:image/jpeg;base64,") == true, $"{img?.Size} bytes");
        Ok("archivo binario va como data URI", bin?.DataUri?.StartsWith("data:application/octet-stream") == true);
        Ok("archivo inexistente no rompe", AttachReader.FromFile(Path.Combine(dir, "no-existe.pdf")) == null);

        // 4) QR y aviso de escritorio
        var qr = Wichi.App.Qr.Make(ServerStore.Link(new Server("Mi PC", "http://localhost:4096", "x", "local")));
        Ok("genera el QR de conexión", qr != null && qr.PixelSize.Width > 100);
        new Wichi.App.DesktopNotifier().Notify("Wichi", "Prueba de aviso de escritorio");
        Ok("lanza el aviso de escritorio sin error", true);

        // 5) Chat de punta a punta escribiendo en el cuadro de la pantalla de inicio
        c.NewChat(); Pump(2);
        var comp = win.GetVisualDescendants().OfType<Composer>().First();
        comp.Box.Text = "/"; Pump(1);
        Ok("menú «/» con comandos reales", comp.SlashOpen && comp.SlashCount > 0, $"{comp.SlashCount} comandos");
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "21-menu-slash-real.png"));
        comp.Box.Text = "";
        c.AddAttachment(txt!);
        var send = c.StartWithAsync("local", "Lee el archivo adjunto y dime la palabra secreta. Responde corto.");
        Pump(150, () => c.Items.OfType<TextItem>().Any(x => x.Text.Contains("MANGO")) && !c.Busy);
        Pump(3);
        Ok("el agente responde en la pantalla de chat", c.Screen == AppScreen.Chat && c.Items.OfType<TextItem>().Any(x => x.Text.Length > 0));
        Ok("responde con el contenido del adjunto", c.Items.OfType<TextItem>().Any(x => x.Text.Contains("MANGO-777")));
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "22-chat-real.png"));
        Console.WriteLine("22-chat-real ok");
        // 6) historial real y ajustes
        var sid = c.Current?.Id;
        c.OpenHistory(); Pump(3);
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "23-historial-real.png"));
        // limpieza: solo la sesión de prueba creada aquí
        if (sid != null) { var d = c.DeleteSessionAsync(sid); Pump(20, () => d.IsCompleted); }
        Ok("borra la sesión de prueba", sid != null && !c.Sessions.Any(s => s.Id == sid));
        win.Close();
    });
    Console.WriteLine(fails == 0 ? "TODO OK" : fails + " FALLO(S)");
}

// Capturas de la interfaz SIN pantalla (Avalonia.Headless + Skia): se llena el controlador con datos de ejemplo.
AppPaths.Root = Path.Combine(Path.GetTempPath(), "wichi-shots-" + Guid.NewGuid().ToString("N")[..8]);
var outDir = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "wichi-shots");
Directory.CreateDirectory(outDir);

AppBuilder.Configure<Wichi.App.App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();

void Shot(string name, Action<AppController> setup, int w = 1240, int h = 820)
{
    Dispatcher.UIThread.Invoke(() =>
    {
        var c = new AppController(new MemorySecretStore());
        ((Wichi.App.App)Application.Current!).Controller = c;
        c.Servers = new List<Server> { new("Mi Cowork", "https://opencode-movil.onrender.com", "x", "cowork"), new("Mi PC", "http://192.168.1.5:4096", "x", "local") };
        c.ServerName = "Mi Cowork"; c.ServerKind = "cowork"; c.ServerUrl = "https://opencode-movil.onrender.com";
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        c.Sessions = new List<SessionInfo>
        {
            new("s1", "Pico y placa Bucaramanga mañana", now - 1000, "/workspace", "nvidia/nemotron-3.5-lightning-30b-a3b"),
            new("s2", "Revisar el contrato de DataPro", now - 3600_000, "/workspace", "nvidia/nemotron-3.5-lightning-30b-a3b"),
            new("s3", "Plan del curso de CUDA", now - 90_000_000, "/workspace", "nvidia/deepseek-v4.1-flash"),
            new("s4", "Ideas para el mod Nucleo", now - 400_000_000, "/workspace", "nvidia/glm-5.3-flash"),
        };
        c.Commands = new List<(string, string)> { ("init", "Crear AGENTS.md"), ("review", "Revisar los cambios"), ("debuggera", "Depura errores de forma sistemática"), ("planificadora", "Planifica y analiza arquitectura") };
        c.NeedsKey = false;
        setup(c);
        var win = new MainWindow(c) { Width = w, Height = h };
        win.Show();
        Dispatcher.UIThread.RunJobs();
        for (int i = 0; i < 6; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        var bmp = win.CaptureRenderedFrame();
        bmp?.Save(Path.Combine(outDir, name + ".png"));
        Console.WriteLine(name + (bmp == null ? " (sin imagen)" : " ok"));
        win.Close();
    });
}

Shot("01-inicio", c => c.Screen = AppScreen.Home);
Shot("02-chat", c =>
{
    c.Screen = AppScreen.Chat; c.Current = c.Sessions[0];
    c.TokensLine = "tokens: 1204 entrada · 388 salida";
    c.Items.Add(new UserItem { Key = "u1", Text = "¿Cuál es el pico y placa para mañana en Bucaramanga? Hazme también una tabla." });
    c.Items.Add(new ReasoningItem { Key = "r1", Text = "El usuario pregunta por el pico y placa de mañana. Debo buscar la regla vigente." });
    c.Items.Add(new ToolItem { Key = "t1", Name = "webfetch", Status = "listo", Summary = "https://www.bucaramanga.gov.co/pico-y-placa", Detail = "{\n  \"url\": \"https://www.bucaramanga.gov.co/pico-y-placa\"\n}" });
    c.Items.Add(new TextItem { Key = "a1", Text = "# Pico y placa\n\nMañana **miércoles** aplica a placas terminadas en `3` y `4`.\n\n| Día | Placas | Horario |\n|---|---|---|\n| Lunes | 1 y 2 | 6:00 a. m. – 7:00 p. m. |\n| Miércoles | 3 y 4 | 6:00 a. m. – 7:00 p. m. |\n\n- Aplica a carros particulares\n- *No* aplica a motos eléctricas\n\n1. Revisa tu placa\n2. Planea la ruta\n\n> Confirma siempre en la página oficial.\n\n```python\nplaca = 3\nprint(placa in (3, 4))\n```" });
    c.Items.Add(new NoteItem { Key = "n1", Text = "La ejecución terminó con error: Free usage limit reached." });
});
Shot("12-equipo-anidado", c =>
{
    var n = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    c.Sessions = new List<SessionInfo>
    {
        new("p1", "Tienda web: carrito y pagos", n - 1000, "/workspace", "nvidia/nemotron-3.5-lightning-30b-a3b", Team: true, Created: n - 600000),
        new("h1", "Equipo: Ana · Código", n - 5000, "/workspace", "nvidia/nemotron-3.5-lightning-30b-a3b", ParentId: "p1", Member: "Ana", Created: n - 500000),
        new("h2", "Equipo: Beto · Diseño", n - 6000, "/workspace", "nvidia/nemotron-3.5-lightning-30b-a3b", ParentId: "p1", Member: "Beto", Created: n - 400000),
        new("h3", "Equipo: Carla · Pruebas (con VM)", n - 7000, "/workspace", "nvidia/nemotron-3.5-lightning-30b-a3b", ParentId: "p1", Member: "Carla", Created: n - 300000),
        new("s2", "Revisar el contrato de DataPro", n - 3600_000, "/workspace", "nvidia/nemotron-3.5-lightning-30b-a3b"),
        new("p2", "Investigar precios de GPUs", n - 7200_000, "/workspace", "nvidia/nemotron-3.5-lightning-30b-a3b", Created: n - 7300000),
        new("h4", "Subagente: buscar en tiendas", n - 7100_000, "/workspace", "nvidia/nemotron-3.5-lightning-30b-a3b", ParentId: "p2", Created: n - 7250000),
    };
    c.Screen = AppScreen.Chat; c.Current = c.Sessions[0];
    c.Items.Add(new UserItem { Key = "u1", Text = "Construye la tienda: Ana el carrito, Beto el diseño y Carla las pruebas." });
});
Shot("03-historial", c => c.Screen = AppScreen.History);
Shot("04-ajustes", c => { c.Screen = AppScreen.Settings; c.NeedsKey = false; });
Shot("05-conectar", c => c.Screen = AppScreen.Connect);
Shot("06-crear-servidor", c => c.Screen = AppScreen.Setup);
Shot("07-clave-nvidia", c => { c.Screen = AppScreen.Home; c.NeedsKey = true; });
Shot("08-permiso", c =>
{
    c.Screen = AppScreen.Chat; c.Current = c.Sessions[0];
    c.Permissions.Add(new PermissionReq("p1", "s1", "bash", new List<string> { "rm -rf /workspace/tmp" }, "El agente quiere ejecutar un comando"));
});
Shot("09-servidor-dormido", c => { c.Screen = AppScreen.Home; c.PcOffDialog = true; });

// ── «Mi PC» con estados de ejemplo (NO ejecuta Docker ni nada: LocalStack.CheckHook devuelve datos falsos) ──
LocalStack.CheckHook = () => Task.FromResult(new List<ComponentState>
{
    new("docker", "Docker", "Corre el contenedor de Wichinion.", Level.Missing, "No está instalado."),
    new("container", "Wichinion (contenedor)", "Wichinion, el servidor de Wichi, en el puerto 4097.", Level.Stopped, "Necesita Docker encendido."),
    new("bridge", "Puente de Chrome", "Deja que el agente use tu Chrome (puerto 8765).", Level.Ok, "Activo.", true),
    new("gateway", "Pasarela de NVIDIA NIM", "Reintentos y respaldos para los modelos de NVIDIA (puerto 8780).", Level.Missing, "Falta la carpeta del stack (tools\nim-gateway).", true),
    new("node", "Node.js", "Lo usan el puente y la pasarela.", Level.Ok, "v24.9.0", true),
});
Shot("11-mi-pc-sin-docker", c => c.Screen = AppScreen.LocalStack, 1240, 1500);
LocalStack.CheckHook = () => Task.FromResult(new List<ComponentState>
{
    new("docker", "Docker", "Corre el contenedor de Wichinion.", Level.Ok, "Docker version 27.3.1"),
    new("container", "Wichinion (contenedor)", "Wichinion, el servidor de Wichi, en el puerto 4097.", Level.Ok, "Activo en http://localhost:4097"),
    new("bridge", "Puente de Chrome", "Deja que el agente use tu Chrome (puerto 8765).", Level.Stopped, "Apagado.", true),
    new("gateway", "Pasarela de NVIDIA NIM", "Reintentos y respaldos para los modelos de NVIDIA (puerto 8780).", Level.Ok, "Activa.", true),
    new("node", "Node.js", "Lo usan el puente y la pasarela.", Level.Ok, "v24.9.0", true),
});
Shot("12-mi-pc-listo", c => c.Screen = AppScreen.LocalStack, 1240, 1000);
LocalStack.CheckHook = null;

// ── Comprobaciones de interacción (menú «/») ──
Dispatcher.UIThread.Invoke(() =>
{
    var c = new AppController(new MemorySecretStore());
    ((Wichi.App.App)Application.Current!).Controller = c;
    c.Commands = new List<(string, string)> { ("init", "x"), ("review", "x"), ("debuggera", "x"), ("planificadora", "x") };
    c.Screen = AppScreen.Home; c.NeedsKey = false;
    var win = new MainWindow(c) { Width = 1000, Height = 700 };
    win.Show(); Dispatcher.UIThread.RunJobs();
    Composer Find(Avalonia.Visual v) => v.GetVisualDescendants().OfType<Composer>().First();
    var comp = Find(win);
    comp.Box.Text = "/"; Dispatcher.UIThread.RunJobs();
    Console.WriteLine($"menú «/»: abierto={comp.SlashOpen} elementos={comp.SlashCount} (esperado 4)");
    comp.Box.Text = "/de"; Dispatcher.UIThread.RunJobs();
    Console.WriteLine($"menú «/de»: abierto={comp.SlashOpen} elementos={comp.SlashCount} (esperado 1: debuggera)");
    comp.Box.Text = "/init hola"; Dispatcher.UIThread.RunJobs();
    Console.WriteLine($"menú con espacio: abierto={comp.SlashOpen} (esperado False)");
    comp.Box.Text = ""; comp.Box.Focus(); Dispatcher.UIThread.RunJobs();
    for (int i = 0; i < 6; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "13-foco.png"));
    Console.WriteLine("13-foco ok");
    // ratón encima del clip (estado «hover»): no debe aparecer ningún círculo
    var clip = comp.GetVisualDescendants().OfType<Button>().First();
    var pt = clip.TranslatePoint(new Point(clip.Bounds.Width / 2, clip.Bounds.Height / 2), win)!.Value;
    Avalonia.Headless.HeadlessWindowExtensions.MouseMove(win, pt);
    for (int i = 0; i < 6; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "14-hover-clip.png"));
    Console.WriteLine("14-hover ok");
    win.Close();
});

// ── Con el servidor real: conecta, y captura el inicio con datos reales ──
var claves = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(@"D:\Wichi\equipo\claves.json"));
var pw = claves!["diego"]!["password"]!.GetValue<string>();
Dispatcher.UIThread.Invoke(() =>
{
    var c = new AppController(new MemorySecretStore());
    ((Wichi.App.App)Application.Current!).Controller = c;
    var win = new MainWindow(c) { Width = 1240, Height = 820 };
    win.Show();
    var t = c.PickServerAsync(new Server("Cowork de Diego", "https://opencode-movil.onrender.com", pw, "cowork"));
    var sw = System.Diagnostics.Stopwatch.StartNew();
    while (!t.IsCompleted && sw.Elapsed.TotalSeconds < 120) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
    var sw2 = System.Diagnostics.Stopwatch.StartNew();
    while (sw2.Elapsed.TotalSeconds < 6) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(30); }
    Console.WriteLine($"real: pantalla={c.Screen} servidorOn={c.ServerOn} needsKey={c.NeedsKey} error={c.Error}");
    win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "10-servidor-real.png"));
    win.Close();
});


// Modo «--usage carpeta»: prueba el libro de consumo contra un servidor FALSO (HttpListener) y saca una captura de la pantalla.
static void RunUsage(string outDir)
{
    Directory.CreateDirectory(outDir);
    AppPaths.Root = Path.Combine(Path.GetTempPath(), "wichi-usage-" + Guid.NewGuid().ToString("N")[..8]);
    int fails = 0;
    void Check(string n, bool ok, string extra = "") { Console.WriteLine($"{(ok ? "OK  " : "FALLA")} {n} {extra}"); if (!ok) fails++; }

    var port = 18000 + Random.Shared.Next(1000);
    var lis = new System.Net.HttpListener(); lis.Prefixes.Add($"http://localhost:{port}/"); lis.Start();
    var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    int msgReqs = 0;
    long expIn = 0, expOut = 0, expRea = 0, expCr = 0;
    var all = new List<System.Text.Json.Nodes.JsonObject>();
    for (int i = 0; i < 150; i++)
    {
        long inT = 1000 + i * 37, outT = 200 + i * 5, rea = i % 3 == 0 ? 50 : 0, cr = i % 2 == 0 ? 400 : 0;
        expIn += inT; expOut += outT; expRea += rea; expCr += cr;
        all.Add(new()
        {
            ["id"] = "m" + i, ["type"] = "assistant",
            ["time"] = new System.Text.Json.Nodes.JsonObject { ["created"] = now - (long)(i * 2.7 * 86400000) - 1000, ["completed"] = now - (long)(i * 2.7 * 86400000) },
            ["tokens"] = new System.Text.Json.Nodes.JsonObject { ["input"] = inT, ["output"] = outT, ["reasoning"] = rea, ["cache"] = new System.Text.Json.Nodes.JsonObject { ["read"] = cr, ["write"] = 0 } },
            ["cost"] = 0, ["model"] = new System.Text.Json.Nodes.JsonObject { ["id"] = i % 2 == 0 ? "nemotron-3-ultra" : "deepseek-v4.1-flash" },
        });
        if (i % 10 == 0) all.Add(new() { ["id"] = "u" + i, ["type"] = "user" });           // este no cuenta
    }
    all.Add(new() { ["id"] = "sinTokens", ["type"] = "assistant", ["time"] = new System.Text.Json.Nodes.JsonObject { ["completed"] = now } });   // se ignora
    long updated = 111;
    var th = new Thread(() =>
    {
        while (lis.IsListening)
        {
            System.Net.HttpListenerContext ctx;
            try { ctx = lis.GetContext(); } catch { return; }
            var path = ctx.Request.Url!.AbsolutePath; var q = ctx.Request.QueryString;
            string body;
            if (path == "/api/session") body = "{\"data\":[{\"id\":\"s1\",\"title\":\"uno\",\"time\":{\"updated\":" + updated + "},\"location\":{\"directory\":\"/workspace\"}}]}";
            else if (path == "/api/session/s1/message")
            {
                msgReqs++;
                var arr = new System.Text.Json.Nodes.JsonArray(); string cursor = "";
                var page = q["cursor"] == "p2" ? all.Skip(100).ToList() : all.Take(100).ToList();
                foreach (var m in page) arr.Add(m.DeepClone());
                if (q["cursor"] != "p2" && all.Count > 100) cursor = ",\"cursor\":{\"next\":\"p2\"}";
                body = "{\"data\":" + arr.ToJsonString() + cursor + "}";
            }
            else body = "{}";
            var bytes = System.Text.Encoding.UTF8.GetBytes(body);
            ctx.Response.ContentType = "application/json"; ctx.Response.OutputStream.Write(bytes); ctx.Response.Close();
        }
    }) { IsBackground = true };
    th.Start();

    var api = new Api($"http://localhost:{port}", "x");
    var led = new UsageLedger();
    var sess = new List<SessionInfo> { new("s1", "uno", updated, "/workspace", "") };
    led.ScanAsync(api, "Mi Cowork", sess).GetAwaiter().GetResult();
    var tot = led.Between(0, long.MaxValue);
    Check("pagina con cursor (2 páginas) y cuenta solo mensajes del agente con tokens", led.Count == 150 && msgReqs == 2, $"registros={led.Count} peticiones={msgReqs}");
    Check("totales exactos (entrada/salida/razonamiento/caché)", tot.I == expIn && tot.O == expOut && tot.R == expRea && tot.Cr == expCr, $"{tot.I}/{tot.O}/{tot.R}/{tot.Cr}");
    led.ScanAsync(api, "Mi Cowork", sess).GetAwaiter().GetResult();
    Check("sin cambios en «updated» no vuelve a leer", msgReqs == 2);
    updated = 222; sess = new List<SessionInfo> { new("s1", "uno", updated, "/workspace", "") };
    led.ScanAsync(api, "Mi Cowork", sess).GetAwaiter().GetResult();
    Check("si «updated» cambia relee pero no duplica", msgReqs == 4 && led.Count == 150 && led.Between(0, long.MaxValue).I == expIn);
    Check("el libro se guardó en consumo.json y se recarga", File.Exists(Path.Combine(AppPaths.Root, "consumo.json")) && new UsageLedger().Count == 150);
    var sem = led.Series(UsageLedger.Kind.Semana, 12); var mes = led.Series(UsageLedger.Kind.Mes, 12); var an = led.Series(UsageLedger.Kind.Anio, 4);
    Check("series: 12 semanas, 12 meses, 4 años", sem.Count == 12 && mes.Count == 12 && an.Count == 4);
    Check("la suma de los años cubre todo (≈14 meses de datos caben en 2 años)", an.Sum(x => x.T.N) == 150, an.Sum(x => x.T.N).ToString());
    var lunes = UsageLedger.Monday(new DateTime(2026, 11, 19));
    Check("la semana empieza el lunes (19-nov-2026 es jueves → lunes 16)", lunes == new DateTime(2026, 11, 16));
    Check("formato abreviado", UsageLedger.Fmt(950) == "950" && UsageLedger.Fmt(1234) == "1,2 k" && UsageLedger.Fmt(3_400_000) == "3,4 M");

    AppBuilder.Configure<Wichi.App.App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
    Dispatcher.UIThread.Invoke(() =>
    {
        var c = new AppController(new MemorySecretStore());
        ((Wichi.App.App)Application.Current!).Controller = c;
        c.ServerName = "Mi Cowork"; c.ServerKind = "cowork";
        c.Usage.ScanAsync(api, "Mi Cowork", sess).GetAwaiter().GetResult();
        c.Screen = AppScreen.Usage;
        var win = new MainWindow(c) { Width = 1240, Height = 1500 };
        win.Show();
        for (int i = 0; i < 6; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "30-consumo.png"));
        win.Close();
    });
    lis.Stop();
    Console.WriteLine(fails == 0 ? "TODO BIEN" : $"{fails} FALLOS");
    Environment.ExitCode = fails == 0 ? 0 : 1;
}


// Modo «--paquete carpeta»: prueba la autoconexión por variables de entorno y el panel «Mi PC» en modo paquete (Colibri + Wichinion).
static void RunPaquete(string outDir)
{
    Directory.CreateDirectory(outDir);
    AppPaths.Root = Path.Combine(Path.GetTempPath(), "wichi-paquete-" + Guid.NewGuid().ToString("N")[..8]);
    int fails = 0;
    void Check(string n, bool ok, string extra = "") { Console.WriteLine($"{(ok ? "OK  " : "FALLA")} {n} {extra}"); if (!ok) fails++; }
    var stack = Path.Combine(Path.GetTempPath(), "wichi-stackdir-" + Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(stack);
    foreach (var f in new[] { "iniciar-stack.sh", "detener-stack.sh", "estado-stack.sh" }) File.WriteAllText(Path.Combine(stack, f), "#!/bin/sh" + (char)10 + "exit 0" + (char)10);
    const string secreto = "pw-de-prueba-9f3a";
    Check("sin variables: ApplyAutoServer no hace nada", !new AppController(new MemorySecretStore()).ApplyAutoServer() && LocalStack.PackageDir == null);
    Environment.SetEnvironmentVariable("WICHI_STACK_DIR", stack);
    Environment.SetEnvironmentVariable("WICHI_AUTOSERVER_URL", "http://127.0.0.1:4097/");
    Environment.SetEnvironmentVariable("WICHI_AUTOSERVER_PASSWORD", secreto);
    var secrets = new MemorySecretStore();
    var c = new AppController(secrets);
    Check("con variables: aplica el servidor local por defecto", c.ApplyAutoServer() && c.ServerName == "Wichinion (este Mac)" && c.ServerUrl == "http://127.0.0.1:4097" && c.ServerKind == "local" && c.Password == secreto);
    Environment.SetEnvironmentVariable("WICHI_AUTOSERVER_NAME", "Mi motor");
    Check("nombre opcional", c.ApplyAutoServer() && c.ServerName == "Mi motor");
    Check("modo paquete detectado", LocalStack.PackageDir == stack);
    var st = c.Stack.CheckPackageAsync().GetAwaiter().GetResult();
    Check("solo dos filas: colibri y wichinion (sin docker/puente/pasarela)", st.Select(x => x.Id).SequenceEqual(new[] { "colibri", "wichinion" }), string.Join(",", st.Select(x => x.Id + ":" + x.Level)));
    // un servidor falso que responde 200 en /health del puerto 4097 y 404 en el resto
    var lis = new System.Net.HttpListener(); lis.Prefixes.Add("http://127.0.0.1:4097/"); bool listening = false;
    try { lis.Start(); listening = true; } catch { }
    if (listening)
    {
        var th = new Thread(() => { while (lis.IsListening) { System.Net.HttpListenerContext x; try { x = lis.GetContext(); } catch { return; } x.Response.StatusCode = x.Request.Url!.AbsolutePath == "/health" ? 200 : 404; x.Response.Close(); } }) { IsBackground = true }; th.Start();
        var st2 = c.Stack.CheckPackageAsync().GetAwaiter().GetResult();
        Check("Wichinion en verde cuando /health responde 200; Colibri sigue apagado", st2.First(x => x.Id == "wichinion").IsOk && !st2.First(x => x.Id == "colibri").IsOk);
        lis.Stop();
    }
    else Console.WriteLine("(puerto 4097 ocupado: se omite la prueba del semáforo)");
    var ms = LocalStack.ParseModelStatus("modelo_listo=no" + (char)10 + "modelo_dir=/Users/d/modelos" + (char)10 + "modelo_descargando=si" + (char)10 + "carpeta_modelos=/Users/d/colibri-models" + (char)10 + "--- coli status" + (char)10 + "Metal: OK" + (char)10 + "modelo: ninguno" + (char)10);
    Check("estado del modelo: se interpreta la salida del script", !ms.Ready && ms.Dir == "/Users/d/modelos" && ms.Downloading && ms.ModelsFolder == "/Users/d/colibri-models" && ms.ColiStatus.Contains("Metal: OK") && ms.ColiStatus.Contains("modelo: ninguno"));
    var ms2 = LocalStack.ParseModelStatus("modelo_listo=si" + (char)13 + (char)10 + "modelo_descargando=no" + (char)13 + (char)10 + "carpeta_modelos=/x" + (char)13 + (char)10);
    Check("estado del modelo: listo, sin carpeta propia, finales de línea de Windows", ms2.Ready && ms2.Dir == null && !ms2.Downloading);
    // guardado: la contraseña no debe quedar en servidores.json
    var s = new ServerStore(secrets); s.Save(new List<Server> { new("Mi motor", "http://127.0.0.1:4097", secreto, "local") });
    var json = File.ReadAllText(Path.Combine(AppPaths.Root, "servidores.json"));
    Check("la contraseña NO está en servidores.json", !json.Contains(secreto));

    AppBuilder.Configure<Wichi.App.App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
    Dispatcher.UIThread.Invoke(() =>
    {
        var c2 = new AppController(new MemorySecretStore());
        ((Wichi.App.App)Application.Current!).Controller = c2;
        c2.ServerName = "Wichinion (este Mac)"; c2.ServerKind = "local"; c2.NeedsKey = false;
        c2.Screen = AppScreen.LocalStack;
        var win = new MainWindow(c2) { Width = 1240, Height = 760 };
        win.Show();
        for (int i = 0; i < 10; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(150); }
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "31-mi-pc-paquete.png"));
        win.Close();
    });
    foreach (var v in new[] { "WICHI_STACK_DIR", "WICHI_AUTOSERVER_URL", "WICHI_AUTOSERVER_PASSWORD", "WICHI_AUTOSERVER_NAME" }) Environment.SetEnvironmentVariable(v, null);
    Console.WriteLine(fails == 0 ? "TODO BIEN" : $"{fails} FALLOS");
    Environment.ExitCode = fails == 0 ? 0 : 1;
}


// Modo «--propio carpeta»: prueba el motor propio sin Docker CONTRA ESTE PC (solo lectura + encender/apagar Wichinion si el 4099 está libre; NUNCA enciende Colibri ni toca la descarga).
static void RunPropio(string outDir)
{
    Directory.CreateDirectory(outDir);
    AppPaths.Root = Path.Combine(Path.GetTempPath(), "wichi-propio-" + Guid.NewGuid().ToString("N")[..8]);
    int fails = 0;
    void Check(string n, bool ok, string extra = "") { Console.WriteLine($"{(ok ? "OK  " : "FALLA")} {n} {extra}"); if (!ok) fails++; }
    var c = new AppController(new MemorySecretStore());
    var s = c.Own.CheckAsync().GetAwaiter().GetResult();
    Console.WriteLine($"estado: motor={s.MotorDir} node={s.NodeOk} servidor={s.ServerUp} colibriDir={s.ColibriDir} python={s.PythonOk} colibriUp={s.ColibriUp} descargando={s.ModelDownloading} bytes={s.ModelBytes / 1e9:0.0}GB completo={s.ModelComplete}");
    Check("encuentra la carpeta de Wichinion y Node", s.MotorFound && s.NodeOk);
    Check("encuentra Colibri y Python", s.ColibriFound && s.PythonOk);
    if (!s.ServerUp && s.MotorFound && s.NodeOk)
    {
        var e = c.Own.StartServerAsync().GetAwaiter().GetResult();
        Check("Wichinion arranca como proceso hijo en 127.0.0.1:4099 (sin Docker)", e == null, e ?? "");
        var s2 = c.Own.CheckAsync().GetAwaiter().GetResult();
        Check("estado: servidor arriba", s2.ServerUp, $"modeloCargado={s2.ModelLoaded} cargando={s2.ModelLoading}");
        var srv = c.Own.AsServer();
        Check("AsServer apunta a 127.0.0.1:4099 y trae contraseña", srv.Url == "http://127.0.0.1:4099" && srv.Password.Length >= 16);
        try
        {
            using var api = new Api(srv.Url, srv.Password);
            var info = api.GetAsync("/api/info").GetAwaiter().GetResult();
            Check("la app puede hablar con él (GET /api/info con la clave)", info != null);
        }
        catch (Exception ex) { Check("la app puede hablar con él (GET /api/info con la clave)", false, ex.Message); }
        var e2 = c.Own.StopServerAsync().GetAwaiter().GetResult();
        Check("se apaga (solo el proceso node de ese puerto)", e2 == null && !c.Own.CheckAsync().GetAwaiter().GetResult().ServerUp, e2 ?? "");
    }
    else Console.WriteLine("(el puerto 4099 ya está en uso o falta Node/motor: se omite encender/apagar)");

    AppBuilder.Configure<Wichi.App.App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
    Dispatcher.UIThread.Invoke(() =>
    {
        var c2 = new AppController(new MemorySecretStore());
        ((Wichi.App.App)Application.Current!).Controller = c2;
        c2.NeedsKey = false; c2.Screen = AppScreen.LocalStack;
        var win = new MainWindow(c2) { Width = 1240, Height = 1700 };
        win.Show();
        for (int i = 0; i < 16; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(300); }
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "32-mi-pc-propio.png"));
        win.Close();
    });
    LocalStack.CheckHook = () => Task.FromResult(new List<ComponentState> { new("docker", "Docker", "Corre el contenedor de Wichinion.", Level.Missing, "No está instalado."), new("container", "Wichinion (contenedor)", "Wichinion, el servidor de Wichi, en el puerto 4097.", Level.Stopped, "Necesita Docker.") });
    Dispatcher.UIThread.Invoke(() =>
    {
        var c3 = new AppController(new MemorySecretStore());
        ((Wichi.App.App)Application.Current!).Controller = c3;
        c3.NeedsKey = false; c3.Screen = AppScreen.LocalStack;
        var win = new MainWindow(c3) { Width = 1240, Height = 900 };
        win.Show();
        for (int i = 0; i < 12; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(250); }
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "33-mi-wichi.png"));
        win.Close();
    });
    LocalStack.CheckHook = null;
    Console.WriteLine(fails == 0 ? "TODO BIEN" : $"{fails} FALLOS");
    Environment.ExitCode = fails == 0 ? 0 : 1;
}

// Modo «--boveda-ui carpeta»: capturas de las pantallas de la base de conocimiento con una bóveda de EJEMPLO (nunca la real del usuario).
static void RunBovedaUi(string outDir)
{
    Directory.CreateDirectory(outDir);
    var tmp = Path.Combine(Path.GetTempPath(), "wichi-bovedaui-" + Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(tmp);
    AppPaths.Root = Path.Combine(tmp, "datos");
    Vault.TestObsidianJson = Path.Combine(tmp, "no-existe.json"); Vault.TestRoots = new string[0];   // no se lee ninguna bóveda real
    var NL = "\n";
    var ejemplo = Path.Combine(tmp, "Mi base de ejemplo");
    var v = Vault.CreateNew(tmp, "Mi base de ejemplo");
    v.Write("Bienvenida.md", "# Bienvenida" + NL + NL + "Esta es una base de **ejemplo** con notas enlazadas." + NL + NL + "- Empieza por [[Proyectos/Wichi]]" + NL + "- Ideas sueltas en [[Ideas]] y [[Ideas#^semilla|la semilla]]" + NL + "- Algo que falta: [[Receta de arepas]]" + NL + NL + "#inicio #ejemplo" + NL);
    v.Write("Ideas.md", "---" + NL + "tags: [ideas]" + NL + "aliases: [Ocurrencias]" + NL + "---" + NL + "# Ideas" + NL + NL + "Una idea que vale la pena desarrollar. ^semilla" + NL + NL + "Relacionada con [[Proyectos/Wichi]]." + NL);
    v.Write("Proyectos/Wichi.md", "# Wichi" + NL + NL + "El asistente de IA. Ver [[Bienvenida]] y [[Ideas]]." + NL + NL + "## Tareas" + NL + "- [ ] Probar la base de conocimiento" + NL);
    v.Write("Proyectos/Wichi.md", "---" + NL + "tema: Base de conocimiento" + NL + "proyecto: Wichi" + NL + "tipo: Explicatorio" + NL + "---" + NL + "# Wichi" + NL + NL + "El asistente de IA. Ver [[Bienvenida]] y [[Ideas]]." + NL + NL + "## Tareas" + NL + "- [ ] Probar la base de conocimiento" + NL + NL + "```js" + NL + "const x = 1;" + NL + "```" + NL + NL + "#wichi" + NL);
    Directory.CreateDirectory(Path.Combine(ejemplo, "web"));
    File.WriteAllText(Path.Combine(ejemplo, "web", "pagina.html"), "<html><head><title>x</title><style>p{color:red}</style></head><body><h1>Página de prueba</h1><p>Un párrafo con <b>negrita</b>, <i>cursiva</i> y un <a href=\"../Ideas.md\">enlace a Ideas</a>.</p><ul><li>Uno</li><li>Dos</li></ul><table><tr><th>Nombre</th><th>Valor</th></tr><tr><td>A</td><td>1</td></tr></table><pre>codigo\n  sangrado</pre><script>alert(1)</script></body></html>");
    File.WriteAllText(Path.Combine(ejemplo, "web", "app.js"), "// Suma dos números\nfunction suma(a, b) {\n  const total = a + b; // resultado\n  return `Total: ${total}` + \"!\";\n}\nconsole.log(suma(2, 40), true, null);\n");
    using (var bm = new SkiaSharp.SKBitmap(200, 120)) { using var cv = new SkiaSharp.SKCanvas(bm); cv.Clear(SkiaSharp.SKColors.SeaGreen); using var im = SkiaSharp.SKImage.FromBitmap(bm); File.WriteAllBytes(Path.Combine(ejemplo, "web", "foto.png"), im.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray()); }
    AppBuilder.Configure<Wichi.App.App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
    void Frames(int n = 8) { for (int i = 0; i < n; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(120); } }
    Dispatcher.UIThread.Invoke(() =>
    {
        var c = new AppController(new MemorySecretStore());
        ((Wichi.App.App)Application.Current!).Controller = c;
        c.NeedsKey = false; c.ServerName = "Mi PC"; c.ServerKind = "local";
        c.Screen = AppScreen.Vault;
        var win = new MainWindow(c) { Width = 1320, Height = 860 };
        win.Show(); Frames();
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "40-base-inicio.png"));
        c.UseVault(ejemplo); Frames(10);
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "41-base-editor.png"));
        var vv = win.GetVisualDescendants().OfType<VaultView>().First();
        void Click(string label) { win.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == label).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Frames(8); }
        vv.OpenFile("Proyectos/Wichi.md"); Frames(8);
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "42-base-md-formato.png"));
        Click("</>");
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "43-base-md-codigo.png"));
        vv.OpenFile("web/pagina.html"); Frames(8);
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "44-base-html.png"));
        vv.OpenFile("web/app.js"); Frames(8);
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "45-base-js.png"));
        vv.OpenFile("web/foto.png"); Frames(8);
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "46-base-imagen.png"));
        vv.OpenFile("Bienvenida.md"); Frames(8);
        win.GetVisualDescendants().OfType<Button>().First(b => (b.Content as string ?? "").StartsWith("🔗")).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Frames(8);
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "47-base-enlazador.png"));
        var agente = win.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "🤖 Agente");
        agente.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Frames(8);
        win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, "48-base-agente.png"));
        win.Close();
    });
    Console.WriteLine("capturas en " + outDir);
}

// Modo «--boveda-agente»: con Wichinion «Sin Docker» de ESTE PC y una bóveda de EJEMPLO, comprueba por la API de archivos de Wichinion (la misma capa confinada
// que usan las herramientas del agente) que se puede listar, leer y crear una nota, que NO se sale de la bóveda, y que la bóveda ve la nota creada.
// OJO: no es una prueba con un modelo de lenguaje (eso necesita Colibri cargado o una clave de NVIDIA).
static void RunBovedaAgente()
{
    int fails = 0;
    void Check(string n, bool ok, string extra = "") { Console.WriteLine($"{(ok ? "OK  " : "FALLA")} {n} {extra}"); if (!ok) fails++; }
    var tmp = Path.Combine(Path.GetTempPath(), "wichi-bovedaag-" + Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(tmp);
    AppPaths.Root = Path.Combine(tmp, "datos");
    var NL = "\n";
    var v = Vault.CreateNew(tmp, "Base ejemplo");
    v.Write("Ideas.md", "# Ideas" + NL + "Una idea enlazada a [[Bienvenida]]." + NL);
    Environment.SetEnvironmentVariable("WICHI_OWN_PORT", "4199");                        // no pisa el Wichinion que ya corre en el 4099
    Environment.SetEnvironmentVariable("WICHI_OWN_DATA", Path.Combine(tmp, "datos-propios"));   // datos aparte
    var c = new AppController(new MemorySecretStore());
    c.UseVault(v.Root);
    c.SetVaultAgent(true);
    Check("dar acceso: AGENTS.md con la sección y comandos en la bóveda", VaultAgent.IsInstalled(v.Root) && File.Exists(Path.Combine(v.Root, ".opencode", "commands", "nota.md")));
    Check("«Sin Docker»: la bóveda pasa a ser la carpeta de trabajo del agente", c.VaultAgentAccess);
    var s0 = c.Own.CheckAsync().GetAwaiter().GetResult();
    if (s0.ServerUp || !s0.MotorFound || !s0.NodeOk) { Console.WriteLine("(Wichinion ya corre en el 4099 o falta Node/motor: se omite la prueba con el servidor)"); Environment.ExitCode = fails == 0 ? 0 : 1; return; }
    var e = c.Own.StartServerAsync().GetAwaiter().GetResult();
    Check("Wichinion arranca con la bóveda como carpeta de trabajo", e == null, e ?? "");
    try
    {
        var srv = c.Own.AsServer();
        using var api = new Api(srv.Url, srv.Password);
        var list = api.GetAsync("/api/fs/list?path=.").GetAwaiter().GetResult();
        var names = list.Arr("data").Objects().Select(x => x.Str("path")).ToList();
        Check("el servidor ve las notas de la bóveda (y su AGENTS.md)", names.Contains("Ideas.md") && names.Contains("Bienvenida.md") && names.Contains("AGENTS.md"), string.Join(",", names));
        using var http = new HttpClient(); http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("opencode:" + srv.Password)));
        var read = http.GetStringAsync(srv.Url + "/api/fs/read/Ideas.md").GetAwaiter().GetResult();
        Check("lee una nota", read.Contains("Una idea enlazada"));
        var wr = http.PostAsync(srv.Url + "/api/experimental/fs/write?path=" + Uri.EscapeDataString("Creada por el agente.md"), new StringContent("# Creada por el agente" + NL + "Enlaza a [[Ideas]] y a [[Nota que falta]]." + NL)).GetAwaiter().GetResult();
        Check("crea una nota nueva", wr.IsSuccessStatusCode && File.Exists(Path.Combine(v.Root, "Creada por el agente.md")), wr.StatusCode.ToString());
        var out1 = http.GetAsync(srv.Url + "/api/fs/read/" + Uri.EscapeDataString("../" + Path.GetFileName(tmp) + "/datos/fuera.txt")).GetAwaiter().GetResult();
        File.WriteAllText(Path.Combine(tmp, "secreto-fuera.txt"), "no debe leerse");
        var out2 = http.GetAsync(srv.Url + "/api/fs/read/" + Uri.EscapeDataString("../secreto-fuera.txt")).GetAwaiter().GetResult();
        Check("leer fuera de la bóveda (../) es RECHAZADO", !out2.IsSuccessStatusCode, ((int)out2.StatusCode).ToString());
        var out3 = http.PostAsync(srv.Url + "/api/experimental/fs/write?path=" + Uri.EscapeDataString("../escrito-fuera.md"), new StringContent("x")).GetAwaiter().GetResult();
        Check("escribir fuera de la bóveda (../) es RECHAZADO y no se crea nada", !out3.IsSuccessStatusCode && !File.Exists(Path.Combine(tmp, "escrito-fuera.md")), ((int)out3.StatusCode).ToString());
        v.Rescan();
        Check("la bóveda ve la nota creada por el servidor y su enlace roto", v.Exists("Creada por el agente.md") && v.Broken().Any(b => b.Link.Target == "Nota que falta") && v.Backlinks("Ideas.md").Any(b => b.From == "Creada por el agente.md"));
    }
    catch (Exception ex) { Check("prueba con el servidor", false, ex.Message); }
    finally { var e2 = c.Own.StopServerAsync().GetAwaiter().GetResult(); Check("Wichinion se apaga", e2 == null, e2 ?? ""); }
    c.SetVaultAgent(false);
    Check("quitar acceso: se retira lo que puso Wichi y quedan las notas", !VaultAgent.IsInstalled(v.Root) && File.Exists(Path.Combine(v.Root, "Ideas.md")) && File.Exists(Path.Combine(v.Root, "Creada por el agente.md")));
    try { Directory.Delete(tmp, true); } catch { }
    Console.WriteLine(fails == 0 ? "TODO BIEN" : $"{fails} FALLOS");
    Environment.ExitCode = fails == 0 ? 0 : 1;
}
