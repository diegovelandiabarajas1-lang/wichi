using System.Runtime.InteropServices;
using PortAudioSharp;
using PaStream = PortAudioSharp.Stream;

namespace Wichi.Voz;

/// <summary>Graba del micrófono predeterminado a 16 kHz. El audio se queda en memoria y no se guarda en disco.</summary>
public sealed class Microfono : IDisposable
{
    private static readonly object Candado = new();
    private static bool _iniciado;
    private readonly List<float> _audio = new();
    private PaStream? _flujo;
    private PaStream.Callback? _alLlegar;   // se guarda para que el recolector no lo libere mientras graba

    private static void Iniciar()
    {
        lock (Candado) { if (!_iniciado) { PortAudio.Initialize(); _iniciado = true; } }
    }

    public static string? Nombre()
    {
        Iniciar();
        var d = PortAudio.DefaultInputDevice;
        return d == PortAudio.NoDevice ? null : PortAudio.GetDeviceInfo(d).name;
    }

    public double Segundos { get { lock (_audio) return (double)_audio.Count / MotorVoz.Frecuencia; } }
    /// <summary>Volumen del último tramo, de 0 a 1, para el indicador.</summary>
    public float Nivel { get; private set; }

    public void Empezar()
    {
        Iniciar();
        var d = PortAudio.DefaultInputDevice;
        if (d == PortAudio.NoDevice) throw new InvalidOperationException("No encuentro ningún micrófono.");
        var p = new StreamParameters { device = d, channelCount = 1, sampleFormat = SampleFormat.Float32, suggestedLatency = PortAudio.GetDeviceInfo(d).defaultLowInputLatency };
        lock (_audio) _audio.Clear();
        _alLlegar = (IntPtr entrada, IntPtr _, uint cuantos, ref StreamCallbackTimeInfo _, StreamCallbackFlags _, IntPtr _) =>
        {
            var trozo = new float[cuantos];
            Marshal.Copy(entrada, trozo, 0, (int)cuantos);
            var max = 0f;
            foreach (var x in trozo) max = Math.Max(max, Math.Abs(x));
            Nivel = max;
            lock (_audio) if (_audio.Count < MotorVoz.Frecuencia * 120) _audio.AddRange(trozo);
            return StreamCallbackResult.Continue;
        };
        _flujo = new PaStream(p, null, MotorVoz.Frecuencia, 512, StreamFlags.ClipOff, _alLlegar, IntPtr.Zero);
        _flujo.Start();
    }

    public float[] Audio() { lock (_audio) return _audio.ToArray(); }

    public float[] Parar()
    {
        _flujo?.Stop();
        _flujo?.Dispose();
        _flujo = null;
        return Audio();
    }

    public void Dispose() => Parar();
}
