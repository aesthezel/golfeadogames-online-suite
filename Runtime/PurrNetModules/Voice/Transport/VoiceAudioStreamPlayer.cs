#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Voice.Transport
{
    /// <summary>
    /// Componente ligero adjunto al mismo GameObject que el AudioSource 3D (hijo VoiceEmitter).
    /// Ejecuta OnAudioFilterRead sobre un AudioClip silencioso en bucle para que la espacialización 3D,
    /// la curva de atenuación Custom Rolloff y el AudioMixer de Unity funcionen de forma 100% nativa.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class VoiceAudioStreamPlayer : MonoBehaviour
    {
        #region Estados
        private AudioSource _audioSource;
        private AudioClip _silentCarrierClip;
        private VoiceJitterRingBuffer _ringBuffer;
        private int _outputSampleRate = 48000;
        private volatile float _gain = 1f;
        private volatile bool _isMuted;
        private volatile float _currentRms;
        #endregion

        #region Propiedades
        /// <summary>Nivel RMS más reciente reproducido por este emisor remoto [0.0, 1.0].</summary>
        public float CurrentRms => _currentRms;

        /// <summary>Ganancia aplicada al audio de este jugador remoto [0.0, 2.0].</summary>
        public float Gain
        {
            get => _gain;
            set => _gain = Mathf.Clamp(value, 0f, 2f);
        }

        /// <summary>Indica si el audio de este jugador remoto está silenciado localmente.</summary>
        public bool IsMuted
        {
            get => _isMuted;
            set => _isMuted = value;
        }
        #endregion

        #region Inicio
        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            _outputSampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
        }

        private void OnDestroy()
        {
            StopStream();
            if (_silentCarrierClip != null)
            {
                Destroy(_silentCarrierClip);
                _silentCarrierClip = null;
            }
        }
        #endregion

        #region Logica
        /// <summary>Inicializa el búfer de jitter e inicia el carrier silencioso en el AudioSource.</summary>
        public void InitializeStream(int inputSampleRate = 16000)
        {
            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
            }

            _outputSampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;

            if (_ringBuffer == null || _ringBuffer.InputSampleRate != inputSampleRate)
            {
                _ringBuffer = new VoiceJitterRingBuffer(inputSampleRate);
            }

            if (_silentCarrierClip == null)
            {
                // Clip silencioso de 1 segundo para mantener activo el grafo de audio 3D de Unity.
                _silentCarrierClip = AudioClip.Create("VoiceStreamCarrier", _outputSampleRate, 1, _outputSampleRate, false);
            }

            if (_audioSource != null)
            {
                _audioSource.clip = _silentCarrierClip;
                _audioSource.loop = true;
                _audioSource.playOnAwake = false;
                if (!_audioSource.isPlaying)
                {
                    _audioSource.Play();
                }
            }
        }

        /// <summary>Encola muestras PCM mono decodificadas para reproducción continua.</summary>
        public void PushDecodedSamples(float[] pcmSamples, int sampleCount)
        {
            if (_ringBuffer == null)
            {
                InitializeStream();
            }

            _ringBuffer.Enqueue(pcmSamples, sampleCount);
        }

        /// <summary>Detiene y vacía el búfer de reproducción.</summary>
        public void StopStream()
        {
            _ringBuffer?.Clear();
            _currentRms = 0f;

            if (_audioSource != null && _audioSource.isPlaying)
            {
                _audioSource.Stop();
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (_ringBuffer == null || data == null || channels <= 0)
            {
                _currentRms = 0f;
                return;
            }

            _currentRms = _ringBuffer.ReadResampled(data, channels, _outputSampleRate, _gain, _isMuted);
        }
        #endregion
    }
}
#endif
