using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Wichi.Core;
using Wichi.Voz;

namespace Wichi.App;

/// <summary>Wichi Listener en el PC: graba, reconoce en este equipo y pide consentimiento antes de responder a alguien nuevo.</summary>
public static class VozServicio
{
    private static MotorVoz? _motor;
    public static string Carpeta => Modelos.CarpetaPorDefecto;
    public static bool ModelosListos => Modelos.Listos(Carpeta);
    private static bool _ocupado;

    private static async Task<MotorVoz> MotorAsync() => _motor ??= await Task.Run(() => new MotorVoz(Carpeta));

    /// <summary>Modo guardado en tu Wichi; null si tu Wichi es de una versión sin voz o no responde.</summary>
    public static async Task<JsonNode?> EstadoAsync(AppController c)
    {
        if (c.Api is not { } a) return null;
        try { return (await a.GetAsync("/api/voz"))?["data"]; } catch { return null; }
    }

    public static async Task<bool> EscuchaActivaAsync(AppController c) =>
        ModelosListos && (string?)(await EstadoAsync(c))?["modo"] is "reconocer" or "ofrecer";

    /// <summary>Graba una intervención, averigua quién habla y la envía.</summary>
    public static async Task HablarAsync(AppController c, Func<string, Task> enviar)
    {
        if (_ocupado || c.Api is not { } a) return;
        _ocupado = true;
        try
        {
            var audio = await GrabarAsync("Te escucho", "Habla y haz una pausa al terminar.", null);
            if (audio == null) return;
            var motor = await MotorAsync();
            var oido = await Task.Run(() => motor.Escuchar(audio));
            if (oido.Texto.Length == 0) { c.Notice = "No te he oído. Revisa el micrófono y vuelve a intentarlo."; return; }
            // null = no se sabe (vale el perfil elegido a mano); "" = es la voz de otra persona (no hereda ninguno).
            string? hablante = null;
            if (oido.Huella.Length > 0)
            {
                var r = (await a.PostAsync("/api/voz/escuchar", Muestra(oido)))?["data"];
                if ((string?)r?["estado"] == "conocido") hablante = (string?)r!["perfil"]?["id"];
                else if ((string?)r?["estado"] == "nuevo") hablante = await OfrecerAsync(c, (string?)r!["pendiente"]) ?? "";
                else if ((string?)r?["estado"] == "ignorado") hablante = "";
            }
            c.HablanteSiguiente = hablante;
            await enviar(oido.Texto);
        }
        catch (Exception e) { c.Notice = "Voz: " + e.Message; }
        finally { _ocupado = false; }
    }

    private static JsonObject Muestra(Oido o) => new() { ["vector"] = Numeros(o.Huella), ["modelo"] = Modelos.IdHablante, ["segundos"] = o.Segundos };
    private static JsonArray Numeros(float[] v) => new(v.Select(x => (JsonNode)JsonValue.Create((double)x)!).ToArray());

    /// <summary>Voz nueva: se pregunta a esa persona antes de contestarle. Devuelve el id del perfil si acepta.</summary>
    private static async Task<string?> OfrecerAsync(AppController c, string? pendiente)
    {
        var quiere = await SiNoAsync("No reconozco tu voz",
            "¿Quieres que Wichi te recuerde?\n\nSi aceptas, grabarás 20 segundos y se guardará una huella de tu voz, cifrada, en tu Wichi (no el audio). Sirve para tratarte como prefieras; no da permisos. Puedes borrarla en Ajustes.\n\nResponde la persona que habló.",
            "Sí, acepto", "No");
        if (quiere) return await RegistrarAsync(c, pendiente);
        if (c.Api is { } a) await a.PostAsync("/api/voz/rechazar", new JsonObject { ["pendiente"] = pendiente });
        return null;
    }

    /// <summary>Graba 20 s de habla (con el consentimiento ya dado) y crea un perfil, o añade la voz a <paramref name="perfil"/>.</summary>
    public static async Task<string?> RegistrarAsync(AppController c, string? pendiente = null, string? perfil = null, string? nombre = null)
    {
        if (c.Api is not { } a) return null;
        DatosPerfil? datos = null;
        if (perfil == null && (datos = await DatosAsync("Tu perfil", new DatosPerfil("", "", "", ""))) == null) return null;
        var motor = await MotorAsync();
        var audio = await GrabarAsync("Grabando tu voz",
            "Lee en voz alta o cuenta algo durante 20 segundos:\n«Hola Wichi, soy yo. Hoy quiero organizar mi día, revisar lo pendiente y que me recuerdes lo importante. Me gusta que me hables claro y sin rodeos. Con esto ya deberías reconocerme cuando te hable.»",
            20);
        if (audio == null) return null;
        var oido = await Task.Run(() => { var h = motor.SoloHabla(audio); return (seg: (double)h.Length / MotorVoz.Frecuencia, huella: motor.Huella(h)); });
        if (oido.seg < 20 || oido.huella.Length == 0) { c.Notice = $"Solo oí {oido.seg:0} s de habla y hacen falta 20. No se guardó nada."; return null; }
        var voz = new JsonObject { ["vector"] = Numeros(oido.huella), ["modelo"] = Modelos.IdHablante, ["segundos"] = oido.seg };
        JsonNode? r;
        if (perfil != null) r = await a.PutAsync($"/api/voz/perfil/{perfil}", new JsonObject { ["voz"] = voz, ["consiente"] = true });
        else
        {
            var cuerpo = datos!.Json();
            cuerpo["consiente"] = true; cuerpo["pendiente"] = pendiente; cuerpo["voz"] = voz;
            r = await a.PostAsync("/api/voz/perfil", cuerpo);
        }
        c.Notice = $"Listo, {datos?.Nombre ?? nombre}: ya te reconozco.";
        return (string?)r?["data"]?["id"];
    }

    // ───────── Diálogos ─────────
    public static Task<bool> SiNoAsync(string titulo, string texto, string si, string no)
    {
        var t = new TaskCompletionSource<bool>();
        Grid? capa = null;
        void Fin(bool v) { Overlays.Close(capa!); t.TrySetResult(v); }
        capa = Overlays.Show(Ui.VStack(14, Ui.Txt(titulo, 18, Ui.Text, FontWeight.SemiBold), Ui.Txt(texto, 14, Ui.Muted),
            Overlays.Buttons(Ui.Btn(no, () => Fin(false), "text"), Ui.Btn(si, () => Fin(true), "primary"))), 500);
        return t.Task;
    }

    public sealed record DatosPerfil(string Nombre, string Descripcion, string Trato, string Intereses)
    {
        public JsonObject Json() => new() { ["nombre"] = Nombre, ["descripcion"] = Descripcion, ["trato"] = Trato, ["intereses"] = Intereses };
    }

    public static Task<DatosPerfil?> DatosAsync(string titulo, DatosPerfil antes)
    {
        var t = new TaskCompletionSource<DatosPerfil?>();
        Grid? capa = null;
        var n = Ui.Input("Nombre"); n.Text = antes.Nombre;
        var d = Ui.Input("Descripción breve (se ve en la tarjeta)"); d.Text = antes.Descripcion; d.MaxLength = 200;
        var tr = Ui.Input("Cómo tratarte (de tú o de usted, tono…)"); tr.Text = antes.Trato;
        var i = Ui.Input("Intereses, separados por comas"); i.Text = antes.Intereses;
        void Fin(DatosPerfil? v) { Overlays.Close(capa!); t.TrySetResult(v); }
        capa = Overlays.Show(Ui.VStack(12, Ui.Txt(titulo, 18, Ui.Text, FontWeight.SemiBold), n, d, tr, i,
            Overlays.Buttons(Ui.Btn("Cancelar", () => Fin(null), "text"), Ui.Btn("Continuar", () => { var v = (n.Text ?? "").Trim(); if (v.Length > 0) Fin(new DatosPerfil(v, d.Text ?? "", tr.Text ?? "", i.Text ?? "")); }, "primary"))), 480);
        n.Focus();
        return t.Task;
    }

    /// <summary>Graba con un diálogo. Sin meta: termina tras una pausa. Con meta: al juntar esos segundos de habla.</summary>
    private static Task<float[]?> GrabarAsync(string titulo, string ayuda, int? meta)
    {
        var t = new TaskCompletionSource<float[]?>();
        var mic = new Microfono();
        mic.Empezar();
        Grid? capa = null;
        var estado = Ui.Txt("", 13.5, Ui.Primary);
        var reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        double hablado = 0, callado = 0;
        void Fin(bool usar)
        {
            reloj.Stop();
            var audio = mic.Parar();
            mic.Dispose();
            Overlays.Close(capa!);
            t.TrySetResult(usar ? audio : null);
        }
        reloj.Tick += (_, _) =>
        {
            if (mic.Nivel > 0.02f) { hablado += 0.1; callado = 0; } else callado += 0.1;
            estado.Text = meta is { } m ? $"{Math.Min(hablado, m):0} de {m} segundos de habla" : hablado > 0 ? "Oyendo…" : "Esperando tu voz…";
            // Para el registro se junta un margen: el detector de habla descarta después los huecos.
            if (meta is { } objetivo ? hablado >= objetivo * 1.3 : hablado >= 0.5 && callado >= 1.6) Fin(true);
            else if (mic.Segundos >= (meta is null ? 30 : 90)) Fin(true);
            else if (meta is null && hablado == 0 && mic.Segundos >= 8) Fin(true);
        };
        capa = Overlays.Show(Ui.VStack(14, Ui.Txt(titulo, 18, Ui.Text, FontWeight.SemiBold), Ui.Txt(ayuda, 14, Ui.Muted), estado,
            Overlays.Buttons(Ui.Btn("Cancelar", () => Fin(false), "text"), Ui.Btn("Listo", () => Fin(true), "primary"))), 500);
        reloj.Start();
        return t.Task;
    }
}
