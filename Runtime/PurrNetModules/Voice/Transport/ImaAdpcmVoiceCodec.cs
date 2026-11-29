#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;

namespace GolfeadoGames.Online.PurrNet.Voice.Transport
{
    /// <summary>
    /// Códec IMA-ADPCM 4-bit por bloque (sin estado entre paquetes UDP) en C# puro.
    /// Comprime un frame de 20 ms a 16 kHz mono (320 muestras float = 1280 B) en exactamente 164 bytes,
    /// manteniéndose muy por debajo del MTU y tolerando pérdida de paquetes sin desincronizarse.
    /// </summary>
    public sealed class ImaAdpcmVoiceCodec : IVoiceAudioCodec
    {
        #region Configuracion
        public const int DefaultSampleRate = 16000;
        public const int DefaultFrameSamples = 320; // 20 ms a 16 kHz mono
        private const int HeaderBytes = 4;

        private static readonly int[] IndexTable =
        {
            -1, -1, -1, -1, 2, 4, 6, 8,
            -1, -1, -1, -1, 2, 4, 6, 8
        };

        private static readonly int[] StepTable =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17,
            19, 21, 23, 25, 28, 31, 34, 37, 41, 45,
            50, 55, 60, 66, 73, 80, 88, 97, 107, 118,
            130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
            337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066,
            2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358,
            5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899,
            15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
        };
        #endregion

        #region Propiedades
        /// <inheritdoc />
        public byte CodecId => VoiceAudioPacket.CodecImaAdpcm;

        /// <inheritdoc />
        public string CodecName => "IMA-ADPCM 4-bit (Nativo $0)";

        /// <inheritdoc />
        public int SampleRate => DefaultSampleRate;

        /// <inheritdoc />
        public int FrameSamples => DefaultFrameSamples;
        #endregion

        #region Logica
        /// <inheritdoc />
        public int Encode(float[] pcmInput, int sampleCount, byte[] outputBuffer)
        {
            if (pcmInput == null || outputBuffer == null || sampleCount <= 0)
            {
                return 0;
            }

            int clampedSamples = Math.Min(sampleCount, pcmInput.Length);
            int payloadBytes = (clampedSamples + 1) / 2;
            int totalBytes = HeaderBytes + payloadBytes;
            if (outputBuffer.Length < totalBytes)
            {
                return 0;
            }

            // Cabecera por paquete: muestra inicial de 16 bits + stepIndex inicial (autocontenido ante pérdidas UDP).
            int predictor = FloatToInt16(pcmInput[0]);
            int stepIndex = 0;

            outputBuffer[0] = (byte)(predictor & 0xFF);
            outputBuffer[1] = (byte)((predictor >> 8) & 0xFF);
            outputBuffer[2] = (byte)stepIndex;
            outputBuffer[3] = (byte)(clampedSamples & 0xFF);

            int outOffset = HeaderBytes;
            bool highNibble = false;
            byte currentByte = 0;

            for (int i = 1; i < clampedSamples; i++)
            {
                int sample = FloatToInt16(pcmInput[i]);
                int step = StepTable[stepIndex];
                int diff = sample - predictor;
                int nibble = 0;

                if (diff < 0)
                {
                    nibble = 8;
                    diff = -diff;
                }

                int vpDiff = step >> 3;
                if (diff >= step)
                {
                    nibble |= 4;
                    diff -= step;
                    vpDiff += step;
                }

                step >>= 1;
                if (diff >= step)
                {
                    nibble |= 2;
                    diff -= step;
                    vpDiff += step;
                }

                step >>= 1;
                if (diff >= step)
                {
                    nibble |= 1;
                    vpDiff += step;
                }

                predictor += (nibble & 8) != 0 ? -vpDiff : vpDiff;
                if (predictor > 32767) predictor = 32767;
                else if (predictor < -32768) predictor = -32768;

                stepIndex += IndexTable[nibble];
                if (stepIndex < 0) stepIndex = 0;
                else if (stepIndex > 88) stepIndex = 88;

                if (!highNibble)
                {
                    currentByte = (byte)(nibble & 0x0F);
                    highNibble = true;
                }
                else
                {
                    currentByte |= (byte)((nibble & 0x0F) << 4);
                    outputBuffer[outOffset++] = currentByte;
                    highNibble = false;
                }
            }

            if (highNibble && outOffset < outputBuffer.Length)
            {
                outputBuffer[outOffset++] = currentByte;
            }

            return outOffset;
        }

        /// <inheritdoc />
        public int Decode(byte[] encodedInput, int byteCount, float[] pcmOutput)
        {
            if (encodedInput == null || pcmOutput == null || byteCount <= HeaderBytes || pcmOutput.Length == 0)
            {
                return 0;
            }

            int clampedBytes = Math.Min(byteCount, encodedInput.Length);
            int predictor = (short)(encodedInput[0] | (encodedInput[1] << 8));
            int stepIndex = encodedInput[2];
            if (stepIndex < 0) stepIndex = 0;
            else if (stepIndex > 88) stepIndex = 88;

            int outIndex = 0;
            pcmOutput[outIndex++] = predictor / 32768f;

            for (int i = HeaderBytes; i < clampedBytes && outIndex < pcmOutput.Length; i++)
            {
                byte packed = encodedInput[i];
                DecodeNibble(packed & 0x0F, ref predictor, ref stepIndex);
                pcmOutput[outIndex++] = predictor / 32768f;

                if (outIndex >= pcmOutput.Length)
                {
                    break;
                }

                DecodeNibble((packed >> 4) & 0x0F, ref predictor, ref stepIndex);
                pcmOutput[outIndex++] = predictor / 32768f;
            }

            return outIndex;
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }

        private static void DecodeNibble(int nibble, ref int predictor, ref int stepIndex)
        {
            int step = StepTable[stepIndex];
            int vpDiff = step >> 3;
            if ((nibble & 4) != 0) vpDiff += step;
            if ((nibble & 2) != 0) vpDiff += step >> 1;
            if ((nibble & 1) != 0) vpDiff += step >> 2;

            predictor += (nibble & 8) != 0 ? -vpDiff : vpDiff;
            if (predictor > 32767) predictor = 32767;
            else if (predictor < -32768) predictor = -32768;

            stepIndex += IndexTable[nibble];
            if (stepIndex < 0) stepIndex = 0;
            else if (stepIndex > 88) stepIndex = 88;
        }

        private static int FloatToInt16(float sample)
        {
            if (sample > 1f) sample = 1f;
            else if (sample < -1f) sample = -1f;
            return (int)(sample * 32767f);
        }
        #endregion
    }
}
#endif
