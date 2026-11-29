#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;
using System.Collections.Generic;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Events;
using GolfeadoGames.Online.Abstractions.Models;
using GolfeadoGames.Online.PurrNet.Voice.Filters;
using PurrNet;
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Voice.Transport
{
    /// <summary>
    /// Servicio de Chat de Voz $0 sobre PurrNet Channel.Unreliable que implementa IVoiceChatService.
    /// Soporta tanto UniVoicePurrNet (códec Opus vía com.adrenak.univoice / Concentus MIT) como
    /// NativePurrNet (códec IMA-ADPCM 4-bit en C# puro), reutilizando los 3 filtros críticos GGOS.
    /// </summary>
    [DontPack]
    public sealed class PurrNetVoiceService : IVoiceChatService, IDisposable
    {
        #region Configuracion
        private readonly VoiceSettingsDTO _settings;
        private readonly OnlineEventBus _eventBus;
        private readonly VoiceSenderGateFilter _senderFilter;
        private readonly VoiceServerRoutingFilter _serverFilter;
        private readonly VoiceReceiverMixFilter _receiverFilter;
        private readonly IVoiceAudioCodec _codec;
        private readonly PurrNetVoiceTransportBridge _transportBridge;
        #endregion

        #region Eventos
        /// <inheritdoc />
        public event Action<IReadOnlyList<string>> OnMicrophonesChanged;

        /// <inheritdoc />
        public event Action<VoiceTransmitMode> OnTransmitModeChanged;

        /// <inheritdoc />
        public event Action<bool> OnLocalMuteChanged;

        /// <summary>Evento interno para propagar cambios de canal 3D↔2D a todos los PlayerNetworkVoiceBridge.</summary>
        internal event Action<VoiceChannelMode> OnChannelModeChanged;

        /// <summary>Evento interno para notificar cambio de micrófono en caliente al bridge dueño.</summary>
        internal event Action<string> OnSelectedMicrophoneChanged;

        /// <summary>Evento interno para liberar inmediatamente la captura local del micrófono.</summary>
        internal event Action OnReleaseLocalCaptureRequested;

        /// <summary>Evento interno para refrescar mute/ganancia en el jugador remoto indicado.</summary>
        internal event Action<string> OnRemoteMixUpdated;
        #endregion

        #region Estados
        private readonly List<string> _cachedMicrophones = new List<string>(8);
        private readonly Dictionary<string, float> _voiceLevelsByPlayer = new Dictionary<string, float>(16, StringComparer.Ordinal);
        private string _currentMicrophone = string.Empty;
        private VoiceChannelMode _activeChannelMode;
        private bool _isDisposed;
        #endregion

        #region Propiedades
        /// <summary>Instancia activa del servicio de voz $0 sobre PurrNet para enlace con PlayerNetworkVoiceBridge.</summary>
        public static PurrNetVoiceService Active { get; private set; }

        /// <summary>Configuración inmutable de voz del perfil activo.</summary>
        public VoiceSettingsDTO Settings => _settings;

        /// <summary>Filtro 1 (Sender-side): VAD RMS + hold time + PTT.</summary>
        public VoiceSenderGateFilter SenderFilter => _senderFilter;

        /// <summary>Filtro 2 (Server-side): Proximity Culling autoritativo + Dead→Alive + Radio.</summary>
        public VoiceServerRoutingFilter ServerFilter => _serverFilter;

        /// <summary>Filtro 3 (Receiver-side): mute individual y ganancia [0.0, 2.0].</summary>
        public VoiceReceiverMixFilter ReceiverFilter => _receiverFilter;

        /// <summary>Códec activo (UniVoice Concentus Opus o IMA-ADPCM 4-bit nativo).</summary>
        public IVoiceAudioCodec Codec => _codec;

        /// <summary>Puente de transporte PurrNet sobre Channel.Unreliable.</summary>
        public PurrNetVoiceTransportBridge TransportBridge => _transportBridge;

        /// <summary>Nombre legible del proveedor y códec activos para HUD/diagnóstico.</summary>
        public string ActiveBackendLabel => _codec != null ? _codec.CodecName : "Sin códec";

        /// <inheritdoc />
        public bool IsAvailable => !_isDisposed && _settings.Enabled && _transportBridge != null && _codec != null;

        /// <inheritdoc />
        public VoiceTransmitMode TransmitMode
        {
            get => _senderFilter.TransmitMode;
            set
            {
                if (_senderFilter.TransmitMode == value)
                {
                    return;
                }

                _senderFilter.TransmitMode = value;
                OnTransmitModeChanged?.Invoke(value);
            }
        }

        /// <inheritdoc />
        public bool IsLocalMuted
        {
            get => _senderFilter.IsLocalMuted;
            set
            {
                if (_senderFilter.IsLocalMuted == value)
                {
                    return;
                }

                _senderFilter.IsLocalMuted = value;
                OnLocalMuteChanged?.Invoke(value);
            }
        }

        /// <inheritdoc />
        public bool IsPushToTalkHeld
        {
            get => _senderFilter.IsPushToTalkHeld;
            set => _senderFilter.IsPushToTalkHeld = value;
        }

        /// <inheritdoc />
        public float VoiceActivityThreshold
        {
            get => _senderFilter.VadThreshold;
            set => _senderFilter.VadThreshold = value;
        }

        /// <inheritdoc />
        public float VadHoldTimeSeconds
        {
            get => _senderFilter.HoldTimeSeconds;
            set => _senderFilter.HoldTimeSeconds = value;
        }

        /// <inheritdoc />
        public VoiceChannelMode ActiveChannelMode
        {
            get => _activeChannelMode;
            set
            {
                if (_activeChannelMode == value)
                {
                    return;
                }

                _activeChannelMode = value;
                OnChannelModeChanged?.Invoke(value);
            }
        }

        /// <inheritdoc />
        public string CurrentMicrophone => _currentMicrophone;
        #endregion

        #region Inicio
        /// <summary>
        /// Inicializa el servicio de voz sobre PurrNet eligiendo UniVoice Opus (Concentus MIT) o IMA-ADPCM nativo.
        /// </summary>
        public PurrNetVoiceService(
            VoiceSettingsDTO settings,
            OnlineEventBus eventBus,
            PurrNetVoiceTransportBridge transportBridge)
        {
            _settings = settings;
            _eventBus = eventBus;
            _transportBridge = transportBridge;

            _senderFilter = new VoiceSenderGateFilter(
                settings.DefaultTransmitMode,
                settings.DefaultVadThreshold,
                settings.VadHoldTimeSeconds);

            _serverFilter = new VoiceServerRoutingFilter(
                settings.ServerCullRadius,
                settings.DeadCanHearAlive);

            _receiverFilter = new VoiceReceiverMixFilter();
            _activeChannelMode = settings.Use3DProximityByDefault
                ? VoiceChannelMode.Proximity3D
                : VoiceChannelMode.Global2D;

            // Resolver códec: si se pidió UniVoicePurrNet y com.adrenak.univoice está presente, usar Concentus Opus;
            // en caso contrario (o si se pidió NativePurrNet), usar IMA-ADPCM 4-bit en C# puro.
            if (settings.ProviderMode == VoiceProviderMode.UniVoicePurrNet &&
                UniVoiceOpusCodec.TryCreate(out IVoiceAudioCodec opusCodec))
            {
                _codec = opusCodec;
            }
            else
            {
                _codec = new ImaAdpcmVoiceCodec();
            }

            if (_transportBridge != null)
            {
                _transportBridge.Bind(null, _serverFilter);
            }

            Active = this;
            RefreshMicrophones();
            _eventBus?.PublishVoiceAvailability(IsAvailable);
        }
        #endregion

        #region Logica
        /// <summary>Copia preferencias del usuario desde un servicio previo (por ejemplo NullVoiceChatService).</summary>
        public void ImportPreferencesFrom(IVoiceChatService previous)
        {
            if (previous == null || ReferenceEquals(previous, this))
            {
                return;
            }

            TransmitMode = previous.TransmitMode;
            IsLocalMuted = previous.IsLocalMuted;
            VoiceActivityThreshold = previous.VoiceActivityThreshold;
            VadHoldTimeSeconds = previous.VadHoldTimeSeconds;
            ActiveChannelMode = previous.ActiveChannelMode;

            if (!string.IsNullOrWhiteSpace(previous.CurrentMicrophone))
            {
                SelectMicrophone(previous.CurrentMicrophone);
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<string> GetAvailableMicrophones() => _cachedMicrophones;

        /// <inheritdoc />
        public IReadOnlyList<string> RefreshMicrophones()
        {
            _cachedMicrophones.Clear();

            try
            {
                string[] devices = Microphone.devices;
                if (devices != null)
                {
                    for (int i = 0; i < devices.Length; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(devices[i]))
                        {
                            _cachedMicrophones.Add(devices[i]);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PurrNetVoiceService] No se pudieron enumerar los micrófonos del SO: {ex.Message}");
            }

            if (!string.IsNullOrEmpty(_currentMicrophone) && !ContainsDevice(_currentMicrophone))
            {
                _currentMicrophone = string.Empty;
            }

            if (string.IsNullOrEmpty(_currentMicrophone) && _cachedMicrophones.Count > 0)
            {
                _currentMicrophone = _cachedMicrophones[0];
            }

            OnMicrophonesChanged?.Invoke(_cachedMicrophones);
            return _cachedMicrophones;
        }

        /// <inheritdoc />
        public bool SelectMicrophone(string deviceName)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                return false;
            }

            if (!ContainsDevice(deviceName))
            {
                RefreshMicrophones();
                if (!ContainsDevice(deviceName))
                {
                    return false;
                }
            }

            _currentMicrophone = deviceName;
            OnSelectedMicrophoneChanged?.Invoke(_currentMicrophone);
            return true;
        }

        /// <inheritdoc />
        public void SetPlayerMuted(string playerKey, bool muted)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            _receiverFilter.SetPlayerMuted(playerKey, muted);
            OnRemoteMixUpdated?.Invoke(playerKey);
        }

        /// <inheritdoc />
        public bool IsPlayerMuted(string playerKey) => _receiverFilter.IsPlayerMuted(playerKey);

        /// <inheritdoc />
        public void SetPlayerVolume(string playerKey, float normalizedVolume)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            _receiverFilter.SetPlayerVolume(playerKey, normalizedVolume);
            OnRemoteMixUpdated?.Invoke(playerKey);
        }

        /// <inheritdoc />
        public float GetPlayerVolume(string playerKey) => _receiverFilter.GetPlayerVolume(playerKey);

        /// <inheritdoc />
        public float GetPlayerVoiceLevel(string playerKey)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return 0f;
            }

            return _voiceLevelsByPlayer.TryGetValue(playerKey, out float level) ? level : 0f;
        }

        /// <inheritdoc />
        public void SetPlayerServerMuted(string playerKey, bool muted)
        {
            _serverFilter.SetServerMuted(playerKey, muted);
        }

        /// <inheritdoc />
        public bool IsPlayerServerMuted(string playerKey)
        {
            return _serverFilter.IsServerMuted(playerKey);
        }

        /// <inheritdoc />
        public void ReleaseLocalCapture()
        {
            OnReleaseLocalCaptureRequested?.Invoke();
            _transportBridge?.ResetSequences();
        }

        /// <summary>Registra la amplitud de voz de un jugador y opcionalmente la publica en OnlineEventBus.</summary>
        internal void ReportPlayerVoiceLevel(string playerKey, float normalizedLevel, bool publishToEventBus)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            float clamped = Mathf.Clamp01(normalizedLevel);
            _voiceLevelsByPlayer[playerKey] = clamped;

            if (publishToEventBus)
            {
                _eventBus?.PublishPlayerVoiceActivity(playerKey, clamped);
            }
        }

        /// <summary>Elimina el nivel en caché de un jugador que abandonó la escena.</summary>
        internal void ClearPlayerVoiceLevel(string playerKey)
        {
            if (!string.IsNullOrWhiteSpace(playerKey))
            {
                _voiceLevelsByPlayer.Remove(playerKey);
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            ReleaseLocalCapture();
            _isDisposed = true;
            _codec?.Dispose();
            _serverFilter.Clear();
            _receiverFilter.Clear();
            _voiceLevelsByPlayer.Clear();

            if (Active == this)
            {
                Active = null;
            }

            _eventBus?.PublishVoiceAvailability(false);
        }

        private bool ContainsDevice(string deviceName)
        {
            for (int i = 0; i < _cachedMicrophones.Count; i++)
            {
                if (string.Equals(_cachedMicrophones[i], deviceName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
        #endregion
    }
}
#endif
