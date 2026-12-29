using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Wichi.App;
using Wichi.Core;

/// <summary>Pruebas de la guía de inicio: cuenta (crear / iniciar sesión) → «¿En qué modo comenzarás? Local o Cloud» → pasos de siempre.</summary>
public static class OnboardingTests
{
    public static int Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        int fails = 0;
        void Check(string n, bool ok, string extra = "") { Console.WriteLine($"{(ok ? "OK  " : "FALLA")} {n} {extra}"); if (!ok) fails++; }
        var tmp = Path.Combine(Path.GetTempPath(), "wichi-onb-" + Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(tmp);
        AppPaths.Root = Path.Combine(tmp, "datos");
        const string pw = "una-clave-larga-123";

        // ── Validación ──
        Check("validar: nombre corto, con espacios o con «:» se rechaza", AccountStore.Validate("ab", pw, pw) != null && AccountStore.Validate("mi nombre", pw, pw) != null && AccountStore.Validate("a:b", pw, pw) != null);
        Check("validar: contraseña de menos de 12 se rechaza (Wichinion la exige)", AccountStore.Validate("diego", "corta123", "corta123") != null);
        Check("validar: contraseñas distintas se rechazan al crear, pero no se pide repetir al iniciar sesión", AccountStore.Validate("diego", pw, pw + "x") != null && AccountStore.Validate("diego", pw) == null);
        Check("validar: nombre y contraseña correctos", AccountStore.Validate("Diego.V-1", pw, pw) == null);

        // ── Almacén ──
        var secrets = new MemorySecretStore();
        var store = new AccountStore(secrets);
        store.Save(new AccountInfo("diego", pw));
        Check("cuenta: el JSON no lleva la contraseña y se recarga del almacén seguro", !File.ReadAllText(Path.Combine(AppPaths.Root, "cuenta.json")).Contains(pw) && store.Load() is { Name: "diego" } a && a.Password == pw);
        store.Clear();
        Check("cuenta: al cerrar sesión se borra todo", store.Load() == null && !File.Exists(Path.Combine(AppPaths.Root, "cuenta.json")));

        // ── Flujo del controlador ──
        var c = new AppController(new MemorySecretStore());
        Check("instalación nueva: empieza en «crea una cuenta»", c.Screen == AppScreen.Account && !c.HasAccount);
        Check("crear: contraseñas distintas → error y se queda", !c.CreateAccount("diego", pw, "otra-distinta-123") && c.AccountError != null && c.Screen == AppScreen.Account);
        Check("crear: contraseña corta → error", !c.CreateAccount("diego", "corta", "corta") && c.Screen == AppScreen.Account);
        Check("crear: correcto → pide la clave de API", c.CreateAccount("diego", pw, pw) && c.Screen == AppScreen.ApiKey && c.HasAccount && c.AccountError == null);
        var c2 = new AppController(new MemorySecretStore());   // otro equipo (otro almacén): iniciar sesión solo pide nombre y contraseña
        Check("iniciar sesión (equipo nuevo): nombre y contraseña bastan y pide la clave de API", c2.SignIn("diego", pw) && c2.Screen == AppScreen.ApiKey);
        Check("iniciar sesión con cuenta existente: si no coincide, error", !c2.SignIn("diego", "otra-clave-larga-1") && c2.AccountError != null && !c2.SignIn("otro", pw));
        Check("clave mal escrita: explica qué revisar y no avanza", c.GuardarClaveApi(CatalogoProveedores.Todos[0], "hola") != null && c.Screen == AppScreen.ApiKey);
        Check("clave correcta: va a «Mi Wichi»", c.GuardarClaveApi(CatalogoProveedores.Todos[0], "nvapi-prueba-no-secreta") == null && c.Screen == AppScreen.LocalStack);
        c.ChooseMode("local");
        Check("Local: va directo a «Mi Wichi»", c.Screen == AppScreen.LocalStack);
        var c3 = new AppController(new MemorySecretStore()); c3.CreateAccount("ana", pw, pw);
        c3.ChooseMode("cloud");
        Check("Cloud: pregunta dónde hospedar (Render o VPS propio)", c3.Screen == AppScreen.CloudChoice);
        c3.ChooseCloudHost("render");
        Check("Cloud → Render: asistente de siempre para crear el servidor", c3.Screen == AppScreen.Setup && c3.SetupKind == "cowork");
        c3.ChooseMode("cloud"); c3.ChooseCloudHost("vps");
        Check("Cloud → Configurar VPS propio: abre la guía", c3.Screen == AppScreen.Vps);
        c3.SignOut();
        Check("cerrar sesión: vuelve a «crea una cuenta» y olvida la cuenta", c3.Screen == AppScreen.Account && !c3.HasAccount);
        var lk = ServerStore.Link(new Server("Mi motor", "http://127.0.0.1:4099", pw, "local", "diego"));
        Check("enlace de conexión: lleva el usuario cuando no es «opencode» y lo recupera", ServerStore.ParseLink(lk) is { User: "diego" } && ServerStore.ParseLink(ServerStore.Link(new Server("x", "http://a:1", "p", "local"))) is { User: "opencode" });

        // ── Guía del VPS: comandos correctos y sin filtrar la contraseña ──
        var ssh = VpsGuide.SshCommand("ubuntu", "203.0.113.10");
        var scp = VpsGuide.ScpCommand(@"D:\Wichi\motor", "ubuntu", "203.0.113.10");
        Check("VPS: comando de conexión y de copia (solo src y package.json, nunca datos)", ssh == "ssh ubuntu@203.0.113.10" && scp == "scp -r \"D:\\Wichi\\motor\\src\" \"D:\\Wichi\\motor\\package.json\" ubuntu@203.0.113.10:~/" && !scp.Contains("data"), scp);
        const string rara = "p@ss$HOME`id`'\"\\x-123456";
        var inst = VpsGuide.InstallScript("diego", rara);
        Check("VPS: el script lleva usuario, contraseña y solo escucha en 127.0.0.1", inst.Contains("MOTOR_USER=diego") && inst.Contains("MOTOR_PASSWORD=" + rara) && inst.Contains("MOTOR_HOST=127.0.0.1") && inst.Contains("chmod 600 /etc/wichinion.env"));
        Check("VPS: la contraseña solo está en el script de instalación (no en los otros comandos)", !ssh.Contains(rara) && !scp.Contains(rara) && !VpsGuide.CaddyScript("wichi.midominio.com").Contains(rara) && !VpsGuide.NodeInstall().Contains(rara));
        Check("VPS: dominio y datos válidos / inválidos", VpsGuide.ValidDomain("wichi.midominio.com") && !VpsGuide.ValidDomain("http://x.com") && !VpsGuide.ValidDomain("a b.com") && !VpsGuide.ValidDomain("midominio") && VpsGuide.SafeToken("203.0.113.10") && !VpsGuide.SafeToken("1.2.3.4; rm -rf /") && !VpsGuide.SafeToken(""));
        var bash = new[] { @"D:\Git\Git\usr\bin\bash.exe", @"C:\Program Files\Git\bin\bash.exe", @"C:\Program Files\Git\usr\bin\bash.exe" }.FirstOrDefault(File.Exists);
        if (bash == null) Console.WriteLine("(no hay bash en este PC: se omite la comprobación de sintaxis de los scripts del VPS)");
        else
        {
            string Sh(string script, string args) { var f = Path.Combine(tmp, "s" + Guid.NewGuid().ToString("N")[..6] + ".sh"); File.WriteAllText(f, script.Replace("\r", ""), new System.Text.UTF8Encoding(false)); var psi = new System.Diagnostics.ProcessStartInfo(bash, args.Replace("{f}", f.Replace('\\', '/'))) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true }; using var pr = System.Diagnostics.Process.Start(psi)!; var o = pr.StandardOutput.ReadToEnd() + pr.StandardError.ReadToEnd(); pr.WaitForExit(); return pr.ExitCode + "|" + o; }
            Check("VPS: sintaxis de bash válida (script de instalación, HTTPS y Node)", Sh(inst, "-n {f}").StartsWith("0|") && Sh(VpsGuide.CaddyScript("wichi.midominio.com"), "-n {f}").StartsWith("0|") && Sh(VpsGuide.NodeInstall(), "-n {f}").StartsWith("0|"));
            // el heredoc entre comillas escribe la contraseña tal cual: se ejecuta solo ese trozo contra un archivo temporal
            var lines = inst.Split('\n').ToList(); int ia = lines.FindIndex(l => l.Contains("/etc/wichinion.env >/dev/null")), ib = lines.FindIndex(ia + 1, l => l == "WICHI_ENV");
            var envFile = Path.Combine(tmp, "env-prueba").Replace('\\', '/');
            var piece = "tee " + envFile + " >/dev/null <<'WICHI_ENV'\n" + string.Join("\n", lines.Skip(ia + 1).Take(ib - ia)) + "\n";
            Sh(piece, "{f}");
            Check("VPS: el archivo de entorno guarda la contraseña EXACTA (con $, `, comillas y \\)", File.Exists(Path.Combine(tmp, "env-prueba")) && File.ReadAllLines(Path.Combine(tmp, "env-prueba")).Contains("MOTOR_PASSWORD=" + rara));
        }

        // ── Wichinion real con la cuenta (puerto 4199, datos aparte; no toca el 4099) ──
        Environment.SetEnvironmentVariable("WICHI_OWN_PORT", "4199");
        Environment.SetEnvironmentVariable("WICHI_OWN_DATA", Path.Combine(tmp, "datos-propios"));
        var s0 = c.Own.CheckAsync().GetAwaiter().GetResult();
        if (s0.ServerUp || !s0.MotorFound || !s0.NodeOk) Console.WriteLine("(el puerto 4199 está ocupado o falta Node/motor: se omite la prueba con Wichinion real)");
        else
        {
            var e = c.Own.StartServerAsync().GetAwaiter().GetResult();
            Check("Wichinion arranca con el usuario y la contraseña de la cuenta", e == null, e ?? "");
            var srv = c.Own.AsServer();
            Check("el servidor propio usa el nombre de la cuenta como usuario", srv.User == "diego" && srv.Password == pw && srv.Url == "http://127.0.0.1:4199");
            try { using var ok = new Api(srv.Url, srv.Password, srv.User); Check("conectar con la cuenta: /api/info responde", ok.GetAsync("/api/info").GetAwaiter().GetResult() != null); } catch (Exception ex) { Check("conectar con la cuenta", false, ex.Message); }
            try { using var bad = new Api(srv.Url, srv.Password, "opencode"); bad.GetAsync("/api/info").GetAwaiter().GetResult(); Check("el usuario viejo «opencode» ya NO entra", false); } catch (ApiError ae) { Check("el usuario viejo «opencode» ya NO entra (401)", ae.Code == 401, ae.Code.ToString()); }
            try { using var bad2 = new Api(srv.Url, "otra-clave-larga-1", "diego"); bad2.GetAsync("/api/info").GetAwaiter().GetResult(); Check("una contraseña distinta no entra", false); } catch (ApiError ae) { Check("una contraseña distinta no entra (401)", ae.Code == 401); }
            Check("la contraseña quedó en un archivo propio de la app (no en el de Diego)", File.Exists(Path.Combine(AppPaths.Root, "propio", "clave-wichinion-cuenta.txt")));
            var e2 = c.Own.StopServerAsync().GetAwaiter().GetResult();
            Check("Wichinion se apaga", e2 == null, e2 ?? "");
        }

        // ── Capturas ──
        AppBuilder.Configure<Wichi.App.App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
        void Shot(string name, Action<AppController> setup, Action<MainWindow>? after = null, int w = 1240, int h = 820)
        {
            Dispatcher.UIThread.Invoke(() =>
            {
                AppPaths.Root = Path.Combine(tmp, "caps-" + name);
                var cc = new AppController(new MemorySecretStore());
                ((Wichi.App.App)Application.Current!).Controller = cc;
                cc.NeedsKey = false; setup(cc);
                var win = new MainWindow(cc) { Width = w, Height = h };
                win.Show();
                for (int i = 0; i < 8; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(100); }
                after?.Invoke(win);
                for (int i = 0; i < 6; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(100); }
                win.CaptureRenderedFrame()?.Save(Path.Combine(outDir, name + ".png"));
                win.Close();
            });
        }
        Shot("50-hola-crea-cuenta", _ => { });
        Shot("51-hola-inicia-sesion", _ => { }, win => { var b = win.GetVisualDescendants().OfType<Button>().First(x => (x.Content as string)?.StartsWith("Ya tengo cuenta") == true); b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); });
        Shot("52-modo-local-o-cloud", cc => cc.CreateAccount("diego", pw, pw));
        Shot("53-cloud-crear-servidor", cc => { cc.CreateAccount("diego", pw, pw); cc.ChooseMode("cloud"); });
        Shot("54-conectar-wichinion", cc => { cc.CreateAccount("diego", pw, pw); cc.Screen = AppScreen.Connect; });
        Shot("55-ajustes-cuenta", cc => { cc.CreateAccount("diego", pw, pw); cc.Screen = AppScreen.Settings; });
        Shot("56-docker-o-sin-docker", cc => { cc.CreateAccount("diego", pw, pw); cc.ChooseMode("local"); });
        Shot("57-cloud-render-o-vps", cc => { cc.CreateAccount("diego", pw, pw); cc.ChooseMode("cloud"); });
        Shot("58-vps-guia", cc => { cc.CreateAccount("diego", pw, pw); cc.ChooseMode("cloud"); cc.ChooseCloudHost("vps"); }, null, 1240, 1900);

        try { Directory.Delete(tmp, true); } catch { }
        foreach (var v in new[] { "WICHI_OWN_PORT", "WICHI_OWN_DATA" }) Environment.SetEnvironmentVariable(v, null);
        Console.WriteLine(fails == 0 ? "TODO BIEN" : $"{fails} FALLOS");
        return fails == 0 ? 0 : 1;
    }
}
