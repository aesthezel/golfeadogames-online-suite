#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Voice.Filters
{
    /// <summary>
    /// Filtro 3 (Receiver-side): gestiona mute individual y ganancia personalizada por amigo [0.0, 2.0],
    /// aplicando recorte suave (soft clamp [-1.0, 1.0]) para evitar saturación/clipping.
    /// </summary>
    public sealed class VoiceReceiverMixFilter
    {
        #region Configuracion
        public const float DefaultPlayerGain = 1.0f;
        public const float MinPlayerGain = 0.0f;
        public const float MaxPlayerGain = 2.0f;
        #endregion

        #region Estados
        private readonly Dictionary<string, float> _perPlayerGain =
            new Dictionary<string, float>(16, StringComparer.Ordinal);
        private readonly HashSet<string> _mutedPlayers = new HashSet<string>(StringComparer.Ordinal);
        #endregion

        #region Logica
        /// <summary>
        /// Silencia o reactiva localmente a un jugador remoto sin afectar al resto de la sala.
        /// </summary>
        public void SetPlayerMuted(string playerKey, bool muted)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            if (muted)
            {
                _mutedPlayers.Add(playerKey);
            }
            else
            {
                _mutedPlayers.Remove(playerKey);
            }
        }

        /// <summary>
        /// Indica si el jugador especificado se encuentra silenciado localmente.
        /// </summary>
        public bool IsPlayerMuted(string playerKey)
        {
            return !string.IsNullOrWhiteSpace(playerKey) && _mutedPlayers.Contains(playerKey);
        }

        /// <summary>
        /// Ajusta la ganancia individual de un amigo en rango [0.0, 2.0].
        /// </summary>
        public void SetPlayerVolume(string playerKey, float normalizedVolume)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            _perPlayerGain[playerKey] = Mathf.Clamp(normalizedVolume, MinPlayerGain, MaxPlayerGain);
        }

        /// <summary>
        /// Obtiene la ganancia configurada (independiente de si está silenciado temporalmente).
        /// </summary>
        public float GetPlayerVolume(string playerKey)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return DefaultPlayerGain;
            }

            return _perPlayerGain.TryGetValue(playerKey, out float gain) ? gain : DefaultPlayerGain;
        }

        /// <summary>
        /// Devuelve la ganancia efectiva actual: 0.0 si el jugador está muteado, o su ganancia configurada.
        /// </summary>
        public float GetEffectiveGain(string playerKey)
        {
            if (IsPlayerMuted(playerKey))
            {
                return 0f;
            }

            return GetPlayerVolume(playerKey);
        }

        /// <summary>
        /// Aplica ganancia y soft-clipping [-1.0, 1.0] directamente sobre un búfer PCM decodificado.
        /// </summary>
        public void ProcessPcmBuffer(string playerKey, float[] pcmSamples, int sampleCount)
        {
            if (pcmSamples == null || sampleCount <= 0)
            {
                return;
            }

            int length = sampleCount > pcmSamples.Length ? pcmSamples.Length : sampleCount;
            float gain = GetEffectiveGain(playerKey);

            if (gain <= 0.0001f)
            {
                Array.Clear(pcmSamples, 0, length);
                return;
            }

            if (Mathf.Approximately(gain, 1.0f))
            {
                return;
            }

            for (int i = 0; i < length; i++)
            {
                pcmSamples[i] = SoftClampSample(pcmSamples[i] * gain);
            }
        }

        /// <summary>
        /// Sincroniza mute y volumen efectivo en el AudioSource del AudioSourceVoiceProvider remoto.
        /// </summary>
        public void ApplyToAudioSource(string playerKey, AudioSource targetSource, float baseVolume = 1.0f)
        {
            if (targetSource == null)
            {
                return;
            }

            bool muted = IsPlayerMuted(playerKey);
            float effectiveGain = muted ? 0f : GetPlayerVolume(playerKey) * Mathf.Clamp01(baseVolume);
            targetSource.mute = muted || effectiveGain <= 0.0001f;
            // Unity AudioSource.volume se acota a [0, 1]; ganancias > 1.0 requieren ProcessPcmBuffer o AudioMixerGroup.
            targetSource.volume = Mathf.Clamp01(effectiveGain);
        }

        /// <summary>
        /// Aplica saturación suave en [-1.0, 1.0] cuando la ganancia amplifica la señal por encima de 1.0.
        /// </summary>
        public static float SoftClampSample(float sample)
        {
            if (sample >= 1.0f)
            {
                return 1.0f;
            }

            if (sample <= -1.0f)
            {
                return -1.0f;
            }

            // Curva cúbica suave cerca de los extremos para evitar distorsión dura por clipping.
            if (sample > 0.85f || sample < -0.85f)
            {
                return (float)Math.Tanh(sample);
            }

            return sample;
        }

        /// <summary>
        /// Limpia las ganancias personalizadas y mutes locales al cerrar una sesión.
        /// </summary>
        public void Clear()
        {
            _perPlayerGain.Clear();
            _mutedPlayers.Clear();
        }
        #endregion
    }
}
#endif
