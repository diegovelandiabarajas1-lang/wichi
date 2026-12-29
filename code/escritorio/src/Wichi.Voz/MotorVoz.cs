using SherpaOnnx;

namespace Wichi.Voz;

/// <summary>Lo que se oyó en una intervención: el texto, la huella de quien habló y cuántos segundos de habla había.</summary>
public sealed record Oido(string Texto, float[] Huella, double Segundos);

/// <summary>Huella de voz y transcripción, en este equipo. Todo el audio va a 16 kHz, un canal.</summary>
public sealed class MotorVoz : IDisposable
{
    public const int Frecuencia = 16000;
    private readonly string _carpeta;
    private readonly SpeakerEmbeddingExtractor _hablante;
    private readonly OfflineRecognizer _texto;

    public MotorVoz(string carpeta, string idioma = "es")
    {
        if (!Modelos.Listos(carpeta)) throw new InvalidOperationException("Faltan los modelos de voz: hay que descargarlos.");
        _carpeta = carpeta;
        var h = new SpeakerEmbeddingExtractorConfig { Model = Path.Combine(carpeta, "hablante.onnx"), NumThreads = 2 };
        _hablante = new SpeakerEmbeddingExtractor(h);
        var t = new OfflineRecognizerConfig();
        t.ModelConfig.Whisper.Encoder = Path.Combine(carpeta, "base-encoder.int8.onnx");
        t.ModelConfig.Whisper.Decoder = Path.Combine(carpeta, "base-decoder.int8.onnx");
        t.ModelConfig.Whisper.Language = idioma;
        t.ModelConfig.Whisper.Task = "transcribe";
        t.ModelConfig.Tokens = Path.Combine(carpeta, "base-tokens.txt");
        t.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 2, 2, 6);
        _texto = new OfflineRecognizer(t);
    }

    /// <summary>Quita los silencios: los segundos de habla y la huella se calculan solo sobre voz.</summary>
    public float[] SoloHabla(float[] audio)
    {
        var c = new VadModelConfig { SampleRate = Frecuencia };
        c.SileroVad.Model = Path.Combine(_carpeta, "silero_vad.onnx");
        c.SileroVad.Threshold = 0.5f;
        c.SileroVad.MinSilenceDuration = 0.25f;
        c.SileroVad.MinSpeechDuration = 0.25f;
        c.SileroVad.WindowSize = 512;
        using var vad = new VoiceActivityDetector(c, 120);
        var habla = new List<float>(audio.Length);
        void Recoger() { while (!vad.IsEmpty()) { habla.AddRange(vad.Front().Samples); vad.Pop(); } }
        for (var i = 0; i + 512 <= audio.Length; i += 512) { vad.AcceptWaveform(audio[i..(i + 512)]); Recoger(); }
        vad.Flush();
        Recoger();
        return habla.ToArray();
    }

    public float[] Huella(float[] habla)
    {
        using var s = _hablante.CreateStream();
        s.AcceptWaveform(Frecuencia, habla);
        s.InputFinished();
        return _hablante.IsReady(s) ? _hablante.Compute(s) : Array.Empty<float>();
    }

    public string Transcribir(float[] audio)
    {
        // Whisper admite 30 s por vez.
        var trozos = new List<string>();
        for (var i = 0; i < audio.Length; i += Frecuencia * 29)
        {
            using var s = _texto.CreateStream();
            // De fábrica corta a 6 tokens por segundo, poco para quien habla rápido en español.
            s.SetOption("max_tokens_per_second", "20");
            s.AcceptWaveform(Frecuencia, audio[i..Math.Min(audio.Length, i + Frecuencia * 29)]);
            _texto.Decode(s);
            trozos.Add(s.Result.Text.Trim());
        }
        return string.Join(" ", trozos).Trim();
    }

    public Oido Escuchar(float[] audio)
    {
        var habla = SoloHabla(audio);
        if (habla.Length < Frecuencia / 2) return new Oido("", Array.Empty<float>(), 0);
        return new Oido(Transcribir(audio), Huella(habla), (double)habla.Length / Frecuencia);
    }

    public void Dispose() { _hablante.Dispose(); _texto.Dispose(); }
}
