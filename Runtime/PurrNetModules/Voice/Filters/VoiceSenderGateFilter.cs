#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.PurrNet.Voice.Filters
{
    /// <summary>
    /// Filtro 1 (Sender-side): Noise Gate / VAD basado en RMS con tiempo de retención (hold time)
    /// y soporte nativo de Push-to-Talk. Garantiza 0 bytes/s en silencio sin cortar sílabas finales.
    /// </summary>
    public sealed class VoiceSenderGateFilter
    {
        #region Configuracion
        private VoiceTransmitMode _transmitMode;
        private float _vadThreshold;
        private float _holdTimeSeconds;
        #endregion

        #region Estados
        private bool _isLocalMuted;
        private bool _isPushToTalkHeld;
        private float _remainingHoldSeconds;
        private float _currentRmsLevel;
        private bool _isGateOpen;
        #endregion

        #region Propiedades
        /// <summary>Modo de transmisión activo (VoiceActivity, PushToTalk o Muted).</summary>
        public VoiceTransmitMode TransmitMode
        {
            get => _transmitMode;
            set
            {
                _transmitMode = value;
                if (_transmitMode == VoiceTransmitMode.Muted)
                {
                    CloseGateImmediate();
                }
            }
        }

        /// <summary>Indica si el jugador silenció su micrófono localmente.</summary>
        public bool IsLocalMuted
        {
            get => _isLocalMuted;
            set
            {
                _isLocalMuted = value;
                if (_isLocalMuted)
                {
                    CloseGateImmediate();
                }
            }
        }

        /// <summary>Indica si la tecla de Push-to-Talk está actualmente presionada.</summary>
        public bool IsPushToTalkHeld
        {
            get => _isPushToTalkHeld;
            set => _isPushToTalkHeld = value;
        }

        /// <summary>Umbral RMS del Noise Gate en rango [0.0, 1.0].</summary>
        public float VadThreshold
        {
            get => _vadThreshold;
            set => _vadThreshold = value < 0f ? 0f : (value > 1f ? 1f : value);
        }

        /// <summary>Tiempo de retención (cola recomendada de 0.25s a 0.35s) antes de cortar la transmisión.</summary>
        public float HoldTimeSeconds
        {
            get => _holdTimeSeconds;
            set => _holdTimeSeconds = value < 0f ? 0f : value;
        }

        /// <summary>Último valor RMS calculado para medidores de micrófono en UI.</summary>
        public float CurrentRmsLevel => _currentRmsLevel;

        /// <summary>Indica si el gate permite actualmente emitir paquetes Opus a la red.</summary>
        public bool IsGateOpen => _isGateOpen;
        #endregion

        #region Inicio
        /// <summary>
        /// Crea el filtro Sender con los parámetros base definidos por el perfil online.
        /// </summary>
        public VoiceSenderGateFilter(
            VoiceTransmitMode transmitMode = VoiceTransmitMode.VoiceActivity,
            float vadThreshold = 0.04f,
            float holdTimeSeconds = 0.30f)
        {
            _transmitMode = transmitMode;
            _vadThreshold = vadThreshold < 0f ? 0f : (vadThreshold > 1f ? 1f : vadThreshold);
            _holdTimeSeconds = holdTimeSeconds < 0f ? 0f : holdTimeSeconds;
        }
        #endregion

        #region Logica
        /// <summary>
        /// Calcula el nivel RMS (Root Mean Square) de un bloque de muestras PCM en [-1, 1].
        /// </summary>
        public static float ComputeRms(float[] samples, int count)
        {
            if (samples == null || count <= 0)
            {
                return 0f;
            }

            int length = count > samples.Length ? samples.Length : count;
            double sumSquares = 0d;
            for (int i = 0; i < length; i++)
            {
                float sample = samples[i];
                sumSquares += sample * sample;
            }

            return (float)Math.Sqrt(sumSquares / length);
        }

        /// <summary>
        /// Evalúa si el bloque de audio actual debe transmitirse a la red dado su nivel RMS y deltaTime.
        /// </summary>
        public bool EvaluateGate(float rmsLevel, float deltaTimeSeconds)
        {
            _currentRmsLevel = rmsLevel < 0f ? 0f : (rmsLevel > 1f ? 1f : rmsLevel);

            if (_isLocalMuted || _transmitMode == VoiceTransmitMode.Muted)
            {
                CloseGateImmediate();
                return false;
            }

            if (_transmitMode == VoiceTransmitMode.PushToTalk)
            {
                _isGateOpen = _isPushToTalkHeld;
                _remainingHoldSeconds = _isGateOpen ? _holdTimeSeconds : 0f;
                return _isGateOpen;
            }

            // Modo VoiceActivity: abrir al superar el umbral y sostener durante HoldTimeSeconds para no cortar sílabas finales.
            if (_currentRmsLevel >= _vadThreshold)
            {
                _remainingHoldSeconds = _holdTimeSeconds;
                _isGateOpen = true;
                return true;
            }

            if (_remainingHoldSeconds > 0f)
            {
                _remainingHoldSeconds -= deltaTimeSeconds > 0f ? deltaTimeSeconds : 0f;
                if (_remainingHoldSeconds > 0f)
                {
                    _isGateOpen = true;
                    return true;
                }
            }

            _remainingHoldSeconds = 0f;
            _isGateOpen = false;
            return false;
        }

        /// <summary>
        /// Procesa un búfer PCM completo: evalúa el gate y silencia el búfer si el paquete debe descartarse.
        /// Devuelve true si el paquete puede enviarse por red; false si debe descartarse (0 bytes/s).
        /// </summary>
        public bool ProcessPcmFrame(float[] pcmSamples, int sampleCount, float deltaTimeSeconds)
        {
            float rms = ComputeRms(pcmSamples, sampleCount);
            bool shouldTransmit = EvaluateGate(rms, deltaTimeSeconds);

            if (!shouldTransmit && pcmSamples != null && sampleCount > 0)
            {
                int length = sampleCount > pcmSamples.Length ? pcmSamples.Length : sampleCount;
                Array.Clear(pcmSamples, 0, length);
            }

            return shouldTransmit;
        }

        /// <summary>
        /// Cierra inmediatamente el gate y reinicia el temporizador de retención.
        /// </summary>
        public void CloseGateImmediate()
        {
            _remainingHoldSeconds = 0f;
            _isGateOpen = false;
        }
        #endregion
    }
}
#endif
