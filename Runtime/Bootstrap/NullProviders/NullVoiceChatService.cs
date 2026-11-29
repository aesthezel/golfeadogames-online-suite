using System;
using System.Collections.Generic;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Bootstrap.NullProviders
{
    /// <summary>
    /// Implementación nula de IVoiceChatService inyectada automáticamente en modos OfflineLocal,
    /// SpacetimeOnly, WebGL o cuando dev.purrnet.voice no está instalado.
    /// Permite a la UI de Ajustes operar sin checks de null ni tocar el hardware de micrófono.
    /// </summary>
    public sealed class NullVoiceChatService : IVoiceChatService
    {
        #region Eventos
        /// <inheritdoc />
        public event Action<IReadOnlyList<string>> OnMicrophonesChanged;

        /// <inheritdoc />
        public event Action<VoiceTransmitMode> OnTransmitModeChanged;

        /// <inheritdoc />
        public event Action<bool> OnLocalMuteChanged;
        #endregion

        #region Estados
        private readonly Dictionary<string, float> _playerVolumes =
            new Dictionary<string, float>(8, StringComparer.Ordinal);
        private readonly HashSet<string> _mutedPlayers = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _serverMutedPlayers = new HashSet<string>(StringComparer.Ordinal);

        private VoiceTransmitMode _transmitMode = VoiceTransmitMode.VoiceActivity;
        private bool _isLocalMuted;
        private bool _isPushToTalkHeld;
        private float _voiceActivityThreshold = 0.04f;
        private float _vadHoldTimeSeconds = 0.30f;
        private VoiceChannelMode _activeChannelMode = VoiceChannelMode.Proximity3D;
        private string _currentMicrophone = string.Empty;
        #endregion

        #region Propiedades
        /// <inheritdoc />
        public bool IsAvailable => false;

        /// <inheritdoc />
        public VoiceTransmitMode TransmitMode
        {
            get => _transmitMode;
            set
            {
                if (_transmitMode == value)
                {
                    return;
                }

                _transmitMode = value;
                OnTransmitModeChanged?.Invoke(value);
            }
        }

        /// <inheritdoc />
        public bool IsLocalMuted
        {
            get => _isLocalMuted;
            set
            {
                if (_isLocalMuted == value)
                {
                    return;
                }

                _isLocalMuted = value;
                OnLocalMuteChanged?.Invoke(value);
            }
        }

        /// <inheritdoc />
        public bool IsPushToTalkHeld
        {
            get => _isPushToTalkHeld;
            set => _isPushToTalkHeld = value;
        }

        /// <inheritdoc />
        public float VoiceActivityThreshold
        {
            get => _voiceActivityThreshold;
            set => _voiceActivityThreshold = value < 0f ? 0f : (value > 1f ? 1f : value);
        }

        /// <inheritdoc />
        public float VadHoldTimeSeconds
        {
            get => _vadHoldTimeSeconds;
            set => _vadHoldTimeSeconds = value < 0f ? 0f : value;
        }

        /// <inheritdoc />
        public VoiceChannelMode ActiveChannelMode
        {
            get => _activeChannelMode;
            set => _activeChannelMode = value;
        }

        /// <inheritdoc />
        public string CurrentMicrophone => _currentMicrophone;
        #endregion

        #region Logica
        /// <summary>
        /// Copia las preferencias del usuario desde una instancia previa para no perder ajustes al cambiar de modo.
        /// </summary>
        public void ImportPreferencesFrom(IVoiceChatService previous)
        {
            if (previous == null || ReferenceEquals(previous, this))
            {
                return;
            }

            _transmitMode = previous.TransmitMode;
            _isLocalMuted = previous.IsLocalMuted;
            _voiceActivityThreshold = previous.VoiceActivityThreshold;
            _vadHoldTimeSeconds = previous.VadHoldTimeSeconds;
            _activeChannelMode = previous.ActiveChannelMode;
            _currentMicrophone = previous.CurrentMicrophone ?? string.Empty;
        }

        /// <inheritdoc />
        public IReadOnlyList<string> GetAvailableMicrophones() => Array.Empty<string>();

        /// <inheritdoc />
        public IReadOnlyList<string> RefreshMicrophones()
        {
            IReadOnlyList<string> empty = Array.Empty<string>();
            OnMicrophonesChanged?.Invoke(empty);
            return empty;
        }

        /// <inheritdoc />
        public bool SelectMicrophone(string deviceName)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                return false;
            }

            _currentMicrophone = deviceName;
            return false;
        }

        /// <inheritdoc />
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

        /// <inheritdoc />
        public bool IsPlayerMuted(string playerKey)
        {
            return !string.IsNullOrWhiteSpace(playerKey) && _mutedPlayers.Contains(playerKey);
        }

        /// <inheritdoc />
        public void SetPlayerVolume(string playerKey, float normalizedVolume)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            float clamped = normalizedVolume < 0f ? 0f : (normalizedVolume > 2f ? 2f : normalizedVolume);
            _playerVolumes[playerKey] = clamped;
        }

        /// <inheritdoc />
        public float GetPlayerVolume(string playerKey)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return 1f;
            }

            return _playerVolumes.TryGetValue(playerKey, out float volume) ? volume : 1f;
        }

        /// <inheritdoc />
        public float GetPlayerVoiceLevel(string playerKey) => 0f;

        /// <inheritdoc />
        public void SetPlayerServerMuted(string playerKey, bool muted)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            if (muted)
            {
                _serverMutedPlayers.Add(playerKey);
            }
            else
            {
                _serverMutedPlayers.Remove(playerKey);
            }
        }

        /// <inheritdoc />
        public bool IsPlayerServerMuted(string playerKey)
        {
            return !string.IsNullOrWhiteSpace(playerKey) && _serverMutedPlayers.Contains(playerKey);
        }

        /// <inheritdoc />
        public void ReleaseLocalCapture()
        {
            // Sin captura activa en modo nulo.
        }
        #endregion
    }
}
