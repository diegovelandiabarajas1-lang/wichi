using Wichi.Core;

// Pruebas unitarias del motor de notas (formato Obsidian) con una bóveda de EJEMPLO en una carpeta temporal.
// No toca ninguna bóveda real del usuario.
public static class BovedaTests
{
    private static bool ThrowsV(Action a) { try { a(); return false; } catch (VaultException) { return true; } }
    private static bool ThrowsI(Action a) { try { a(); return false; } catch (ImportException) { return true; } }

    public static int Run()
    {
        int fails = 0;
        void Check(string n, bool ok, string extra = "") { Console.WriteLine($"{(ok ? "OK  " : "FALLA")} {n} {extra}"); if (!ok) fails++; }
        var tmp = Path.Combine(Path.GetTempPath(), "wichi-boveda-" + Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(tmp);
        var NL = "\n";

        // ── Parser ──
        var txt = "---" + NL + "tags: [proyecto, ideas]" + NL + "aliases:" + NL + "  - Atajo" + NL + "title: Prueba" + NL + "---" + NL +
            "# Título uno" + NL + "Texto con [[Otra nota]] y [[Otra nota#Sección|con alias]] y [[Otra nota#^bloque1]] y ![[Imagen incrustada]] y [[#Título uno]]." + NL +
            "Un enlace [normal](sub/Hija.md#Parte%201) y uno externo [web](https://x.org/a.md) y [ancla](#x)." + NL +
            "Etiqueta #diario y #2024 (no es etiqueta) y a#b tampoco. Párrafo con ancla ^bloque1" + NL +
            "`[[En código]]` y" + NL + "```" + NL + "[[En bloque]] #nada" + NL + "```" + NL + "## Sub título ##" + NL;
        var pn = NoteParser.Parse(txt);
        var wl = pn.Links.Where(l => l.Kind == "wiki").ToList();
        Check("parser: wikilinks, alias, encabezado, bloque, embed y enlace al propio título", wl.Count == 5 && wl[0].Target == "Otra nota" && wl[1].Heading == "Sección" && wl[1].Alias == "con alias" && wl[2].Block == "bloque1" && wl[3].Embed && wl[4].Target == "" && wl[4].Heading == "Título uno", string.Join(" | ", wl.Select(x => x.Raw)));
        var ml = pn.Links.Where(l => l.Kind == "md").ToList();
        Check("parser: enlace Markdown relativo a .md (con fragmento) y se ignoran los externos", ml.Count == 1 && ml[0].Target == "sub/Hija.md" && ml[0].Heading == "Parte 1");
        Check("parser: no cuenta enlaces dentro de código", !pn.Links.Any(l => l.Target.Contains("En código") || l.Target.Contains("En bloque")));
        Check("parser: etiquetas del texto y del frontmatter (no «#2024», «a#b» ni «#Título» de un enlace)", pn.Tags.Count == 3 && pn.Tags.Contains("diario") && pn.Tags.Contains("proyecto") && pn.Tags.Contains("ideas") && !pn.Tags.Contains("2024") && !pn.Tags.Contains("b") && !pn.Tags.Contains("nada"), string.Join(",", pn.Tags));
        Check("parser: frontmatter, alias, encabezados y bloques", pn.Frontmatter["title"] == "Prueba" && pn.Aliases.Contains("Atajo") && pn.Headings.Count == 2 && pn.Headings[0].Text == "Título uno" && pn.Headings[1].Text == "Sub título" && pn.Blocks.Any(b => b.Id == "bloque1"), string.Join(";", pn.Headings.Select(h => h.Text)));

        // ── Bóveda de ejemplo ──
        var vroot = Path.Combine(tmp, "ejemplo"); Directory.CreateDirectory(vroot);
        var v0 = Vault.CreateNew(tmp, "ejemplo2");
        Check("crear nueva: .obsidian mínimo y nota de bienvenida", v0.IsObsidianVault && v0.Exists("Bienvenida.md") && File.Exists(Path.Combine(v0.Root, ".obsidian", "app.json")));
        Check("crear nueva: no pisa una carpeta con contenido", ThrowsV(() => Vault.CreateNew(tmp, "ejemplo2")));
        Directory.Delete(v0.Root, true);
        Directory.CreateDirectory(Path.Combine(vroot, ".obsidian")); File.WriteAllText(Path.Combine(vroot, ".obsidian", "app.json"), "{}");
        Directory.CreateDirectory(Path.Combine(vroot, "proyectos"));
        File.WriteAllText(Path.Combine(vroot, "Inicio.md"), "# Inicio" + NL + "Ver [[Ideas]] y [[proyectos/Plan|el plan]] y [[Plan#Meta]] y ![[Ideas]] y [md](proyectos/Plan.md) y [[Fantasma]] y [[Ideas#^uno|la idea]]." + NL);
        File.WriteAllText(Path.Combine(vroot, "Ideas.md"), "---" + NL + "aliases: [Ocurrencias]" + NL + "---" + NL + "Una idea. ^uno" + NL + "Vuelve a [[Inicio]]." + NL);
        File.WriteAllText(Path.Combine(vroot, "proyectos", "Plan.md"), "# Plan" + NL + "## Meta" + NL + "Ir a [[Ideas#^uno]]. Otra: [[Ocurrencias]]." + NL);
        File.WriteAllText(Path.Combine(vroot, "proyectos", "Ideas.md"), "# Ideas del proyecto" + NL);   // mismo nombre que Ideas.md de la raíz
        File.WriteAllText(Path.Combine(vroot, ".obsidian", "no-es-nota.md"), "[[Inicio]]");
        var v = Vault.Open(vroot);
        Check("escanea solo notas (ignora .obsidian) y respeta subcarpetas", v.Notes.Count == 4 && !v.Notes.Any(n => n.Rel.StartsWith(".obsidian")), string.Join(",", v.Notes.Select(n => n.Rel)));
        Check("resolución: por nombre, por ruta y por alias", v.Resolve("Inicio", "Ideas.md")?.Rel == "Inicio.md" && v.Resolve("proyectos/Plan", "Inicio.md")?.Rel == "proyectos/Plan.md" && v.Resolve("Ocurrencias", "Inicio.md")?.Rel == "Ideas.md");
        Check("resolución: con nombre repetido gana la misma carpeta, luego la ruta más corta", v.Resolve("Ideas", "proyectos/Plan.md")?.Rel == "proyectos/Ideas.md" && v.Resolve("Ideas", "Inicio.md")?.Rel == "Ideas.md");
        var bl = v.Backlinks("Ideas.md");
        Check("enlaces entrantes (backlinks) de Ideas.md", bl.Select(b => b.From).Distinct().OrderBy(x => x).SequenceEqual(new[] { "Inicio.md", "proyectos/Plan.md" }), string.Join(",", bl.Select(b => b.From)));
        var broken = v.Broken();
        Check("enlaces rotos: solo [[Fantasma]]", broken.Count == 1 && broken[0].Link.Target == "Fantasma" && broken[0].From == "Inicio.md", string.Join(",", broken.Select(b => b.Link.Target)));
        Check("búsqueda de texto y por nombre", v.Search("una idea").Any(h => h.Rel == "Ideas.md" && h.Line == 4) && v.Search("plan").Any(h => h.Rel == "proyectos/Plan.md"));

        // ── Escritura y renombrado ──
        var n1 = v.Create("", "Nota nueva");
        Check("crear nota (y no pisa una existente)", n1.Rel == "Nota nueva.md" && File.ReadAllText(Path.Combine(vroot, "Nota nueva.md")).StartsWith("# Nota nueva") && ThrowsV(() => v.Create("", "Nota nueva")));
        Check("ruta fuera de la bóveda rechazada (../ y absolutas)", ThrowsV(() => v.Write("../fuera.md", "x")) && ThrowsV(() => v.Full(@"C:\Windows\x.md")) && ThrowsV(() => v.Read("a/../../x.md")));
        var upd = v.Rename("Ideas.md", "Lluvia de ideas.md", true);
        var inicio = File.ReadAllText(Path.Combine(vroot, "Inicio.md"));
        Check("renombrar: actualiza enlaces entrantes conservando alias, bloque y embed", upd == 1 && inicio.Contains("[[Lluvia de ideas]]") && inicio.Contains("![[Lluvia de ideas]]") && inicio.Contains("[[Lluvia de ideas#^uno|la idea]]"), inicio.Replace("\n", " ⏎ "));
        Check("renombrar: no toca la otra nota «Ideas» (otra carpeta) ni los enlaces rotos", inicio.Contains("[[Fantasma]]") && File.ReadAllText(Path.Combine(vroot, "proyectos", "Plan.md")).Contains("[[Ideas#^uno]]") && v.Resolve("Ideas", "proyectos/Plan.md")?.Rel == "proyectos/Ideas.md");
        Check("renombrar: el alias sigue resolviendo a la nota renombrada", v.Resolve("Ocurrencias", "Inicio.md")?.Rel == "Lluvia de ideas.md");
        var v2 = Vault.Open(vroot);
        Check("renombrar: sin enlaces rotos nuevos y backlinks intactos", v2.Broken().Count == 1 && v2.Backlinks("Lluvia de ideas.md").Count >= 2);
        v2.Rename("proyectos/Plan.md", "archivo/Plan 2026.md", true);
        var inicio2 = File.ReadAllText(Path.Combine(vroot, "Inicio.md"));
        Check("mover: actualiza [[ruta]] y el enlace Markdown relativo", inicio2.Contains("[[archivo/Plan 2026|el plan]]") && inicio2.Contains("(archivo/Plan%202026.md)"), inicio2.Replace("\n", " ⏎ "));
        var tr = v2.Trash("Nota nueva.md");
        Check("papelera: la nota va a .trash de la bóveda (no se borra de verdad)", !File.Exists(Path.Combine(vroot, "Nota nueva.md")) && tr.StartsWith(".trash/") && File.Exists(Path.Combine(vroot, tr.Replace('/', Path.DirectorySeparatorChar))));
        Check("archivos que no son notas (.obsidian) quedan intactos", File.ReadAllText(Path.Combine(vroot, ".obsidian", "app.json")) == "{}");

        // ── Candidatos (con un obsidian.json de ejemplo, no el real) ──
        var fake = Path.Combine(tmp, "obsidian.json");
        File.WriteAllText(fake, "{\"vaults\":{\"a1\":{\"path\":" + System.Text.Json.JsonSerializer.Serialize(vroot) + "},\"a2\":{\"path\":\"Z:\\\\no-existe\"}}}");
        var cands = Vault.Candidates(fake, new string[0]);
        Check("candidatos desde obsidian.json: solo carpetas que existen", cands.Count == 1 && cands[0].Equals(Path.GetFullPath(vroot), StringComparison.OrdinalIgnoreCase));

        // ── Importación ──
        string MakeZip(string name, Action<System.IO.Compression.ZipArchive> fill) { var z = Path.Combine(tmp, name); using (var fs = File.Create(z)) using (var za = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)) fill(za); return z; }
        void Add(System.IO.Compression.ZipArchive za, string entry, string content) { var e = za.CreateEntry(entry); using var w = new StreamWriter(e.Open()); w.Write(content); }
        var okZip = MakeZip("bien.zip", za => { Add(za, "MiBoveda/.obsidian/app.json", "{}"); Add(za, "MiBoveda/.obsidian/plugins/x/main.js", "console.log('no se ejecuta')"); Add(za, "MiBoveda/Nota.md", "# Hola [[Otra]]"); Add(za, "MiBoveda/Otra.md", "x"); });
        var d1 = Path.Combine(tmp, "dest1");
        var r1 = VaultImporter.ImportZip(okZip, d1);
        Check("importar .zip: copia todo y detecta la raíz aunque .obsidian esté en una subcarpeta", r1.Files == 4 && r1.VaultRoot.EndsWith("MiBoveda") && Directory.Exists(Path.Combine(r1.VaultRoot, ".obsidian")) && Vault.Open(r1.VaultRoot).Notes.Count == 2, r1.VaultRoot);
        Check("importar: los plugins se copian pero no se ejecutan (solo quedan como archivos)", File.Exists(Path.Combine(r1.VaultRoot, ".obsidian", "plugins", "x", "main.js")));
        var evil = MakeZip("malo.zip", za => { Add(za, "ok/Nota.md", "x"); Add(za, "../../fuera-zip-slip.md", "PWNED"); });
        var d2 = Path.Combine(tmp, "dest2");
        Check("zip malicioso con ../: se RECHAZA y no queda nada escrito (ni dentro ni fuera)", ThrowsI(() => VaultImporter.ImportZip(evil, d2)) && !Directory.Exists(d2) && !File.Exists(Path.Combine(tmp, "..", "fuera-zip-slip.md")) && !File.Exists(Path.Combine(tmp, "fuera-zip-slip.md")) && !File.Exists(Path.Combine(tmp, "..", "..", "fuera-zip-slip.md")));
        var evil2 = MakeZip("malo2.zip", za => { Add(za, "/abs/Nota.md", "x"); });
        Check("zip con ruta absoluta rechazado", ThrowsI(() => VaultImporter.ImportZip(evil2, Path.Combine(tmp, "dest3"))));
        var evil3 = MakeZip("malo3.zip", za => { Add(za, "C:\\Windows\\Temp\\x.md", "x"); });
        Check("zip con unidad (C:\\…) rechazado", ThrowsI(() => VaultImporter.ImportZip(evil3, Path.Combine(tmp, "dest3b"))));
        var evil4 = MakeZip("malo4.zip", za => { Add(za, "ok\\..\\..\\fuera2.md", "x"); });
        Check("zip con ..\\ (separador de Windows) rechazado", ThrowsI(() => VaultImporter.ImportZip(evil4, Path.Combine(tmp, "dest3c"))));
        var bomb = MakeZip("bomba.zip", za => { var e = za.CreateEntry("grande.md", System.IO.Compression.CompressionLevel.SmallestSize); using var s = e.Open(); var z = new byte[1 << 20]; for (int i = 0; i < 12; i++) s.Write(z, 0, z.Length); });
        Check("bomba de compresión (12 MB de ceros en pocos KB) rechazada por proporción", ThrowsI(() => VaultImporter.ImportZip(bomb, Path.Combine(tmp, "dest4"))) && !Directory.Exists(Path.Combine(tmp, "dest4")));
        Check("límite de tamaño total", ThrowsI(() => VaultImporter.ImportZip(okZip, Path.Combine(tmp, "dest5"), new ImportLimits(MaxTotalBytes: 10))) && !Directory.Exists(Path.Combine(tmp, "dest5")));
        Check("límite de número de archivos", ThrowsI(() => VaultImporter.ImportZip(okZip, Path.Combine(tmp, "dest6"), new ImportLimits(MaxFiles: 2))));
        Directory.CreateDirectory(Path.Combine(tmp, "ocupada")); File.WriteAllText(Path.Combine(tmp, "ocupada", "mio.txt"), "no me pises");
        Check("no sobrescribe: destino con contenido rechazado y su contenido queda intacto", ThrowsI(() => VaultImporter.ImportZip(okZip, Path.Combine(tmp, "ocupada"))) && File.ReadAllText(Path.Combine(tmp, "ocupada", "mio.txt")) == "no me pises" && Directory.Exists(Path.Combine(tmp, "ocupada")));
        var bad = Path.Combine(tmp, "roto.zip"); File.WriteAllText(bad, "esto no es un zip");
        Check("zip dañado: mensaje claro", ThrowsI(() => VaultImporter.ImportZip(bad, Path.Combine(tmp, "dest7"))));
        var rf = VaultImporter.ImportFolder(vroot, Path.Combine(tmp, "copiaCarpeta"));
        Check("importar carpeta: copia la bóveda", Vault.Open(rf.VaultRoot).Notes.Count == Vault.Open(vroot).Notes.Count && Directory.Exists(Path.Combine(rf.VaultRoot, ".obsidian")));
        var sz = VaultImporter.Find7z();
        if (sz == null) Console.WriteLine("(7-Zip no está instalado en este PC: la prueba de .7z se omite; la validación de rutas del .7z usa la misma SafeRel que el .zip)");
        else
        {
            var seven = Path.Combine(tmp, "bien.7z");
            var pr = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(sz) { ArgumentList = { "a", seven, Path.Combine(vroot, "*"), "-bd" }, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!; pr.StandardOutput.ReadToEnd(); pr.WaitForExit();
            var r7 = VaultImporter.Import7z(seven, Path.Combine(tmp, "dest7z"));
            Check("importar .7z con 7-Zip", Vault.Open(r7.VaultRoot).Notes.Count == Vault.Open(vroot).Notes.Count);
        }
        // ── Preparar la bóveda para el agente (AGENTS.md + comandos) ──
        var ag = Path.Combine(tmp, "agente"); Directory.CreateDirectory(ag);
        File.WriteAllText(Path.Combine(ag, "AGENTS.md"), "# Mis reglas\n\nResponde corto.\n");
        File.WriteAllText(Path.Combine(ag, "Nota.md"), "# Nota\n");
        VaultAgent.Install(ag);
        var agText = File.ReadAllText(Path.Combine(ag, "AGENTS.md"));
        Check("agente: añade la sección sin tocar lo que ya había en AGENTS.md", agText.StartsWith("# Mis reglas") && agText.Contains("Responde corto.") && agText.Contains("## Base de conocimiento") && VaultAgent.IsInstalled(ag));
        Check("agente: crea /nota y /buscar-en-mi-base", File.Exists(Path.Combine(ag, ".opencode", "commands", "nota.md")) && File.Exists(Path.Combine(ag, ".opencode", "commands", "buscar-en-mi-base.md")));
        VaultAgent.Install(ag);
        Check("agente: instalar dos veces no duplica la sección", File.ReadAllText(Path.Combine(ag, "AGENTS.md")).Split("## Base de conocimiento").Length == 2);
        Check("agente: la sección menciona enlaces, .obsidian, confirmación y privacidad", agText.Contains("[[Nota]]") && agText.Contains(".obsidian") && agText.Contains("confirmación") && agText.Contains("Privacidad"));
        VaultAgent.Remove(ag);
        Check("agente: quitar deja el AGENTS.md original y borra los comandos propios", File.ReadAllText(Path.Combine(ag, "AGENTS.md")).Trim() == "# Mis reglas\n\nResponde corto.".Replace("\\n", "\n").Trim() && !Directory.Exists(Path.Combine(ag, ".opencode")) && File.Exists(Path.Combine(ag, "Nota.md")), File.ReadAllText(Path.Combine(ag, "AGENTS.md")).Replace("\n", "⏎"));
        var ag2 = Path.Combine(tmp, "agente2"); Directory.CreateDirectory(ag2);
        VaultAgent.Install(ag2); VaultAgent.Remove(ag2);
        Check("agente: si AGENTS.md lo creó la app, al quitar acceso se borra entero", !File.Exists(Path.Combine(ag2, "AGENTS.md")));

        try { Directory.Delete(tmp, true); } catch { }
        Console.WriteLine(fails == 0 ? "TODO BIEN" : $"{fails} FALLOS");
        return fails == 0 ? 0 : 1;
    }
}
