using System.Security.Cryptography;

namespace Wichi.Voz;

/// <summary>Los modelos se descargan la primera vez que se activa la voz (unos 190 MB) y se comprueba su suma.</summary>
public static class Modelos
{
    private const string Gh = "https://github.com/k2-fsa/sherpa-onnx/releases/download";
    private const string Hf = "https://huggingface.co/csukuangfj/sherpa-onnx-whisper-base/resolve/main";
    /// <summary>Identifica las huellas guardadas: huellas de modelos distintos no se comparan.</summary>
    public const string IdHablante = "campplus-zh-en-advanced";

    public sealed record Archivo(string Nombre, string Url, long Bytes, string Sha256);

    public static readonly Archivo[] Todos =
    {
        new("hablante.onnx", $"{Gh}/speaker-recongition-models/3dspeaker_speech_campplus_sv_zh_en_16k-common_advanced.onnx", 28281165, "53cab20ba8f2eb2f6e2d89ecc18e88ef3222169b61b4419cbc13666744a4574b"),
        new("silero_vad.onnx", $"{Gh}/asr-models/silero_vad.onnx", 643854, "9e2449e1087496d8d4caba907f23e0bd3f78d91fa552479bb9c23ac09cbb1fd6"),
        new("base-encoder.int8.onnx", $"{Hf}/base-encoder.int8.onnx", 29120534, "0b8fb1304b6109976038efff5ace81720e00386f3ff6b54ee8c75291ca0a1e11"),
        new("base-decoder.int8.onnx", $"{Hf}/base-decoder.int8.onnx", 130672026, "9759d217388a01b3a4c7c15533201067b48ae819c4daafc8624e64b9409dc02d"),
        new("base-tokens.txt", $"{Hf}/base-tokens.txt", 816730, "b34b360dbb493e781e479794586d661700670d65564001f23024971d1f2fa126"),
    };

    public static string CarpetaPorDefecto =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Wichi", "voz");

    public static long BytesTotales => Todos.Sum(a => a.Bytes);

    public static bool Listos(string carpeta) =>
        Todos.All(a => new FileInfo(Path.Combine(carpeta, a.Nombre)) is { Exists: true } f && f.Length == a.Bytes);

    /// <param name="progreso">Fracción de 0 a 1.</param>
    public static async Task DescargarAsync(string carpeta, IProgress<double>? progreso = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(carpeta);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        long hecho = 0;
        foreach (var a in Todos)
        {
            var destino = Path.Combine(carpeta, a.Nombre);
            if (File.Exists(destino) && await SumaAsync(destino, ct) == a.Sha256) { hecho += a.Bytes; continue; }
            var parcial = destino + ".parcial";
            using (var r = await http.GetAsync(a.Url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                r.EnsureSuccessStatusCode();
                await using var de = await r.Content.ReadAsStreamAsync(ct);
                await using var en = File.Create(parcial);
                var buf = new byte[1 << 17];
                int n;
                while ((n = await de.ReadAsync(buf, ct)) > 0)
                {
                    await en.WriteAsync(buf.AsMemory(0, n), ct);
                    hecho += n;
                    progreso?.Report((double)hecho / BytesTotales);
                }
            }
            if (await SumaAsync(parcial, ct) != a.Sha256) { File.Delete(parcial); throw new InvalidDataException($"La descarga de {a.Nombre} no coincide con la original: no se usa."); }
            File.Move(parcial, destino, true);
        }
        progreso?.Report(1);
    }

    private static async Task<string> SumaAsync(string ruta, CancellationToken ct)
    {
        await using var f = File.OpenRead(ruta);
        return Convert.ToHexString(await SHA256.HashDataAsync(f, ct)).ToLowerInvariant();
    }
}
