#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;
using System.Reflection;
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Voice.Transport
{
    /// <summary>
    /// Códec Opus (MIT) respaldado por UniVoice (com.adrenak.univoice + Concentus-Unity) mediante reflexión cacheada.
    /// Mantiene cero referencia rígida en .asmdef (Regla de Exclusión GGOS) y comprime frames de 20 ms a 16 kHz
    /// en ~60-80 bytes (~24 kbps). Si UniVoice no está instalado, TryCreate devuelve false limpiamente.
    /// </summary>
    public sealed class UniVoiceOpusCodec : IVoiceAudioCodec
    {
        #region Configuracion
        public const int DefaultSampleRate = 16000;
        public const int DefaultFrameSamples = 320; // 20 ms a 16 kHz mono (exacto para Opus)
        private const int DefaultBitrate = 24000;
        #endregion

        #region Estados
        private static bool _typesResolved;
        private static Type _audioFrameType;
        private static Type _encodeFilterType;
        private static Type _decodeFilterType;
        private static Type _frequenciesEnumType;
        private static FieldInfo _frameTimestampField;
        private static FieldInfo _frameFrequencyField;
        private static FieldInfo _frameChannelsField;
        private static FieldInfo _frameSamplesField;
        private static MethodInfo _encodeRunMethod;
        private static MethodInfo _decodeRunMethod;

        private readonly object _encodeFilter;
        private readonly object _decodeFilter;
        private readonly byte[] _pcmFloatBytesBuffer = new byte[DefaultFrameSamples * sizeof(float)];
        private readonly object[] _singleArg = new object[1];
        #endregion

        #region Propiedades
        /// <inheritdoc />
        public byte CodecId => VoiceAudioPacket.CodecOpusConcentus;

        /// <inheritdoc />
        public string CodecName => "UniVoice Opus (Concentus MIT 24 kbps)";

        /// <inheritdoc />
        public int SampleRate => DefaultSampleRate;

        /// <inheritdoc />
        public int FrameSamples => DefaultFrameSamples;

        /// <summary>Indica si el ensamblado de UniVoice (ConcentusEncodeFilter / DecodeFilter) está presente.</summary>
        public static bool IsUniVoiceRuntimeAvailable
        {
            get
            {
                EnsureReflectionResolved();
                return _audioFrameType != null && _encodeFilterType != null && _decodeFilterType != null;
            }
        }
        #endregion

        #region Inicio
        private UniVoiceOpusCodec(object encodeFilter, object decodeFilter)
        {
            _encodeFilter = encodeFilter;
            _decodeFilter = decodeFilter;
        }

        /// <summary>
        /// Intenta instanciar los filtros Opus reales de UniVoice (ConcentusEncodeFilter y ConcentusDecodeFilter).
        /// </summary>
        public static bool TryCreate(out IVoiceAudioCodec codec, int bitrate = DefaultBitrate)
        {
            codec = null;
            EnsureReflectionResolved();

            if (_audioFrameType == null || _encodeFilterType == null || _decodeFilterType == null ||
                _encodeRunMethod == null || _decodeRunMethod == null)
            {
                return false;
            }

            try
            {
                object freqEnumValue = _frequenciesEnumType != null
                    ? Enum.ToObject(_frequenciesEnumType, DefaultSampleRate)
                    : (object)DefaultSampleRate;

                object encoder = Activator.CreateInstance(
                    _encodeFilterType,
                    new object[] { freqEnumValue, 2, 3, bitrate, 4096 });

                object decoder = Activator.CreateInstance(
                    _decodeFilterType,
                    new object[] { 4096 });

                if (encoder == null || decoder == null)
                {
                    return false;
                }

                codec = new UniVoiceOpusCodec(encoder, decoder);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UniVoiceOpusCodec] No se pudo inicializar Concentus desde UniVoice; se usará fallback nativo: {ex.Message}");
                return false;
            }
        }
        #endregion

        #region Logica
        /// <inheritdoc />
        public int Encode(float[] pcmInput, int sampleCount, byte[] outputBuffer)
        {
            if (pcmInput == null || outputBuffer == null || sampleCount <= 0)
            {
                return 0;
            }

            int samplesToCopy = Math.Min(sampleCount, Math.Min(pcmInput.Length, DefaultFrameSamples));
            int floatBytesLength = samplesToCopy * sizeof(float);
            byte[] pcmBytes = floatBytesLength == _pcmFloatBytesBuffer.Length
                ? _pcmFloatBytesBuffer
                : new byte[floatBytesLength];

            Buffer.BlockCopy(pcmInput, 0, pcmBytes, 0, floatBytesLength);

            object frame = BuildAudioFrame(pcmBytes);
            _singleArg[0] = frame;
            object encodedFrame = _encodeRunMethod.Invoke(_encodeFilter, _singleArg);
            byte[] encodedBytes = _frameSamplesField.GetValue(encodedFrame) as byte[];

            if (encodedBytes == null || encodedBytes.Length == 0 || encodedBytes.Length > outputBuffer.Length)
            {
                return 0;
            }

            Buffer.BlockCopy(encodedBytes, 0, outputBuffer, 0, encodedBytes.Length);
            return encodedBytes.Length;
        }

        /// <inheritdoc />
        public int Decode(byte[] encodedInput, int byteCount, float[] pcmOutput)
        {
            if (encodedInput == null || pcmOutput == null || byteCount <= 0)
            {
                return 0;
            }

            byte[] packetSlice = encodedInput;
            if (byteCount != encodedInput.Length)
            {
                packetSlice = new byte[byteCount];
                Buffer.BlockCopy(encodedInput, 0, packetSlice, 0, byteCount);
            }

            object frame = BuildAudioFrame(packetSlice);
            _singleArg[0] = frame;
            object decodedFrame = _decodeRunMethod.Invoke(_decodeFilter, _singleArg);
            byte[] floatBytes = _frameSamplesField.GetValue(decodedFrame) as byte[];

            if (floatBytes == null || floatBytes.Length < sizeof(float))
            {
                return 0;
            }

            int decodedSamples = Math.Min(floatBytes.Length / sizeof(float), pcmOutput.Length);
            Buffer.BlockCopy(floatBytes, 0, pcmOutput, 0, decodedSamples * sizeof(float));
            return decodedSamples;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_encodeFilter is IDisposable encDisp) encDisp.Dispose();
            if (_decodeFilter is IDisposable decDisp) decDisp.Dispose();
        }

        private object BuildAudioFrame(byte[] payload)
        {
            object frame = Activator.CreateInstance(_audioFrameType);
            _frameTimestampField.SetValue(frame, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            _frameFrequencyField.SetValue(frame, DefaultSampleRate);
            _frameChannelsField.SetValue(frame, 1);
            _frameSamplesField.SetValue(frame, payload);
            return frame;
        }

        private static void EnsureReflectionResolved()
        {
            if (_typesResolved)
            {
                return;
            }

            _typesResolved = true;
            _audioFrameType = FindType("Adrenak.UniVoice.AudioFrame");
            _encodeFilterType = FindType("Adrenak.UniVoice.Filters.ConcentusEncodeFilter");
            _decodeFilterType = FindType("Adrenak.UniVoice.Filters.ConcentusDecodeFilter");
            _frequenciesEnumType = FindType("Adrenak.UniVoice.Filters.ConcentusFrequencies");

            if (_audioFrameType != null)
            {
                _frameTimestampField = _audioFrameType.GetField("timestamp");
                _frameFrequencyField = _audioFrameType.GetField("frequency");
                _frameChannelsField = _audioFrameType.GetField("channelCount");
                _frameSamplesField = _audioFrameType.GetField("samples");
            }

            if (_encodeFilterType != null)
            {
                _encodeRunMethod = _encodeFilterType.GetMethod("Run");
            }

            if (_decodeFilterType != null)
            {
                _decodeRunMethod = _decodeFilterType.GetMethod("Run");
            }
        }

        private static Type FindType(string fullName)
        {
            return Type.GetType($"{fullName}, Adrenak.UniVoice.Runtime", throwOnError: false);
        }
        #endregion
    }
}
#endif
