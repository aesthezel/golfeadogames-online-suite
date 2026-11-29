#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;

namespace GolfeadoGames.Online.PurrNet.Voice.Transport
{
    /// <summary>
    /// Contrato puro de códec de audio para el transporte de voz sobre PurrNet (IMA-ADPCM o UniVoice Concentus Opus).
    /// </summary>
    public interface IVoiceAudioCodec : IDisposable
    {
        /// <summary>Identificador numérico del códec enviado en la cabecera de VoiceAudioPacket.</summary>
        byte CodecId { get; }

        /// <summary>Nombre legible del códec activo para diagnóstico y telemetría.</summary>
        string CodecName { get; }

        /// <summary>Frecuencia de muestreo mono esperada en Hz (por defecto 16000 Hz).</summary>
        int SampleRate { get; }

        /// <summary>Cantidad de muestras por frame de 20 ms (320 muestras a 16000 Hz).</summary>
        int FrameSamples { get; }

        /// <summary>Codifica un frame mono PCM float [-1, 1] al buffer de salida y devuelve los bytes escritos.</summary>
        int Encode(float[] pcmInput, int sampleCount, byte[] outputBuffer);

        /// <summary>Decodifica un payload comprimido al buffer PCM float [-1, 1] y devuelve las muestras escritas.</summary>
        int Decode(byte[] encodedInput, int byteCount, float[] pcmOutput);
    }
}
#endif
