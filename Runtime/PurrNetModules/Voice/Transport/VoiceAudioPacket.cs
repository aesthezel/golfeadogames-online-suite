#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using PurrNet;
using PurrNet.Packing;

namespace GolfeadoGames.Online.PurrNet.Voice.Transport
{
    /// <summary>
    /// Paquete compacto de voz serializado por PurrNet (IPackedAuto) sobre Channel.Unreliable.
    /// Soporta tanto UniVoice Opus (Concentus, ~60-80 B) como IMA-ADPCM 4-bit (~164 B) en frames de 20 ms.
    /// </summary>
    public struct VoiceAudioPacket : IPackedAuto
    {
        /// <summary>Identificador del códec IMA-ADPCM 4-bit en C# puro (sin dependencias externas).</summary>
        public const byte CodecImaAdpcm = 0;

        /// <summary>Identificador del códec Opus vía UniVoice / Concentus (MIT).</summary>
        public const byte CodecOpusConcentus = 1;

        /// <summary>PlayerID del emisor sobrescrito autoritativamente por el servidor (Host).</summary>
        public PlayerID SenderId;

        /// <summary>Número de secuencia modular para descartar paquetes UDP viejos o duplicados.</summary>
        public ushort Sequence;

        /// <summary>Frecuencia de muestreo del frame codificado (por defecto 16000 Hz mono).</summary>
        public int SampleRate;

        /// <summary>Códec utilizado (0 = IMA-ADPCM, 1 = Opus Concentus).</summary>
        public byte CodecId;

        /// <summary>Payload de audio comprimido listo para reenvío sin decodificar en el Host.</summary>
        public byte[] Payload;
    }
}
#endif
