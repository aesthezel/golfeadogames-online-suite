#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;

namespace GolfeadoGames.Online.PurrNet.Voice.Transport
{
    /// <summary>
    /// Búfer circular thread-safe con jitter buffer inicial (60 ms), recorte anti-latencia (240 ms)
    /// y remuestreo lineal (16 kHz → AudioSettings.outputSampleRate) para lectura desde OnAudioFilterRead.
    /// </summary>
    public sealed class VoiceJitterRingBuffer
    {
        #region Configuracion
        private readonly float[] _buffer;
        private readonly int _capacity;
        private readonly int _inputSampleRate;
        private readonly int _prebufferSamples;
        private readonly int _maxBufferedSamples;
        private readonly object _syncLock = new object();
        #endregion

        #region Estados
        private int _readIndex;
        private int _writeIndex;
        private int _count;
        private bool _isPlayingOut;
        private double _resamplePhase;
        private float _lastSample;
        #endregion

        #region Propiedades
        /// <summary>Frecuencia de muestreo de entrada configurada en Hz.</summary>
        public int InputSampleRate => _inputSampleRate;
        #endregion

        #region Inicio
        /// <summary>
        /// Crea un búfer circular preasignado sin asignaciones en tiempo de reproducción.
        /// </summary>
        public VoiceJitterRingBuffer(
            int inputSampleRate = 16000,
            int prebufferMs = 60,
            int maxBufferedMs = 240,
            int capacityMs = 500)
        {
            _inputSampleRate = inputSampleRate < 8000 ? 16000 : inputSampleRate;
            _prebufferSamples = Math.Max(160, (_inputSampleRate * prebufferMs) / 1000);
            _maxBufferedSamples = Math.Max(_prebufferSamples * 2, (_inputSampleRate * maxBufferedMs) / 1000);
            _capacity = Math.Max(_maxBufferedSamples + 640, (_inputSampleRate * capacityMs) / 1000);
            _buffer = new float[_capacity];
        }
        #endregion

        #region Logica
        /// <summary>
        /// Inserta un frame PCM mono decodificado desde el hilo principal de Unity.
        /// </summary>
        public void Enqueue(float[] samples, int sampleCount)
        {
            if (samples == null || sampleCount <= 0)
            {
                return;
            }

            int toWrite = Math.Min(sampleCount, samples.Length);
            lock (_syncLock)
            {
                for (int i = 0; i < toWrite; i++)
                {
                    _buffer[_writeIndex] = samples[i];
                    _writeIndex = (_writeIndex + 1) % _capacity;

                    if (_count < _capacity)
                    {
                        _count++;
                    }
                    else
                    {
                        _readIndex = (_readIndex + 1) % _capacity;
                    }
                }

                // Si hubo un pico de jitter, descartar muestras más antiguas para evitar latencia acumulada.
                if (_count > _maxBufferedSamples)
                {
                    int excess = _count - _prebufferSamples;
                    _readIndex = (_readIndex + excess) % _capacity;
                    _count -= excess;
                }

                if (!_isPlayingOut && _count >= _prebufferSamples)
                {
                    _isPlayingOut = true;
                }
            }
        }

        /// <summary>
        /// Lee y remuestrea audio al búfer intercalado de OnAudioFilterRead, devolviendo el RMS reproducido [0, 1].
        /// </summary>
        public float ReadResampled(float[] interleavedOutput, int channels, int outputSampleRate, float gain, bool muted)
        {
            if (interleavedOutput == null || channels <= 0 || outputSampleRate <= 0)
            {
                return 0f;
            }

            int frameCount = interleavedOutput.Length / channels;
            double step = (double)_inputSampleRate / outputSampleRate;
            double sumSquares = 0.0;

            lock (_syncLock)
            {
                if (!_isPlayingOut || _count == 0)
                {
                    Array.Clear(interleavedOutput, 0, interleavedOutput.Length);
                    return 0f;
                }

                for (int frame = 0; frame < frameCount; frame++)
                {
                    while (_resamplePhase >= 1.0 && _count > 0)
                    {
                        _lastSample = _buffer[_readIndex];
                        _readIndex = (_readIndex + 1) % _capacity;
                        _count--;
                        _resamplePhase -= 1.0;
                    }

                    float sampleValue;
                    if (_count > 0)
                    {
                        float nextSample = _buffer[_readIndex];
                        float frac = (float)_resamplePhase;
                        sampleValue = _lastSample + ((nextSample - _lastSample) * frac);
                    }
                    else
                    {
                        // Se vació el búfer: pausar hasta acumular nuevamente el colchón de jitter.
                        _isPlayingOut = false;
                        _resamplePhase = 0.0;
                        sampleValue = 0f;
                    }

                    _resamplePhase += step;

                    float finalSample = muted ? 0f : SoftClamp(sampleValue * gain);
                    sumSquares += finalSample * finalSample;

                    int baseIndex = frame * channels;
                    for (int ch = 0; ch < channels; ch++)
                    {
                        interleavedOutput[baseIndex + ch] = finalSample;
                    }
                }
            }

            return frameCount > 0 ? (float)Math.Sqrt(sumSquares / frameCount) : 0f;
        }

        /// <summary>Limpia inmediatamente cualquier audio pendiente (al silenciar, desconectar o despawnear).</summary>
        public void Clear()
        {
            lock (_syncLock)
            {
                _readIndex = 0;
                _writeIndex = 0;
                _count = 0;
                _isPlayingOut = false;
                _resamplePhase = 0.0;
                _lastSample = 0f;
                Array.Clear(_buffer, 0, _buffer.Length);
            }
        }

        private static float SoftClamp(float value)
        {
            if (value > 1f) return 1f;
            if (value < -1f) return -1f;
            return value;
        }
        #endregion
    }
}
#endif
