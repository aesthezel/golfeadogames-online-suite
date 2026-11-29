#if ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL
using System;
using System.Collections.Generic;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Events;
using GolfeadoGames.Online.Abstractions.Models;
using GolfeadoGames.Online.PurrNet.Voice.Filters;
using PurrNet;

namespace GolfeadoGames.Online.PurrNet.Voice
{
    /// <summary>
    /// Estrato A: implementación concreta de IVoiceChatService respaldada por PurrVoice (dev.purrnet.voice).
    /// Coordina el driver de PurrVoice, los 3 filtros críticos (Sender VAD/PTT, Server Proximity/Canales,
    /// Receiver Mute/Ganancia) y los PlayerVoiceBridge activos en escena.
    /// </summary>
    [DontPack]
    public sealed class PurrVoiceService : IVoiceChatService, IDisposable
    {
        #region Referencias
        private readonly OnlineEventBus _eventBus;
        private IPurrVoiceDriver _driver;
        #endregion

        #region Eventos
        /// <inheritdoc />
        public event Action<IReadOnlyList<string>> OnMicrophonesChanged;

        /// <inheritdoc />
        public event Action<VoiceTransmitMode> OnTransmitModeChanged;

        /// <inheritdoc />
        public event Action<bool> OnLocalMuteChanged;
        #endregion

        #region Estados
        private readonly VoiceSenderGateFilter _senderFilter;
        private readonly VoiceServerRoutingFilter _serverFilter;
        private readonly VoiceReceiverMixFilter _receiverFilter;
        private readonly Dictionary<string, PlayerVoiceBridge> _registeredBridges =
            new Dictionary<string, PlayerVoiceBridge>(16, StringComparer.Ordinal);
        private readonly Dictionary<string, float> _playerVoiceLevels =
            new Dictionary<string, float>(16, StringComparer.Ordinal);

        private IReadOnlyList<string> _availableMicrophones = Array.Empty<string>();
        private string _currentMicrophone = string.Empty;
        private VoiceChannelMode _activeChannelMode;
        private bool _isDisposed;
        #endregion

        #region Propiedades
        /// <summary>Instancia activa del servicio PurrVoice registrada por OnlineFacade para los PlayerVoiceBridge.</summary>
        public static PurrVoiceService Active { get; private set; }

        /// <summary>Configuración declarativa vigente de voz.</summary>
        public VoiceSettingsDTO Settings { get; }

        /// <summary>Driver activo hacia el paquete PurrVoice instalado.</summary>
        public IPurrVoiceDriver Driver => _driver;

        /// <summary>Filtro Sender (Noise Gate / VAD con hold time + Push-to-Talk).</summary>
        public VoiceSenderGateFilter SenderFilter => _senderFilter;

        /// <summary>Filtro Server autoritativo (Proximity Culling + canales Vivo/Muerto/Radio).</summary>
        public VoiceServerRoutingFilter ServerFilter => _serverFilter;

        /// <summary>Filtro Receiver local (mute y ganancia individual por jugador).</summary>
        public VoiceReceiverMixFilter ReceiverFilter => _receiverFilter;

        /// <inheritdoc />
        public bool IsAvailable => !_isDisposed && Settings.Enabled;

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
                _activeChannelMode = value;
                bool use3D = value == VoiceChannelMode.Proximity3D;
                foreach (var pair in _registeredBridges)
                {
                    if (pair.Value != null)
                    {
                        pair.Value.SetSpatialMode(use3D);
                    }
                }
            }
        }

        /// <inheritdoc />
        public string CurrentMicrophone => _currentMicrophone;
        #endregion

        #region Inicio
        /// <summary>
        /// Crea e inicializa el servicio PurrVoice con sus 3 filtros y driver por defecto (o inyectado).
        /// </summary>
        public PurrVoiceService(
            VoiceSettingsDTO settings,
            OnlineEventBus eventBus = null,
            IPurrVoiceDriver customDriver = null)
        {
            Settings = settings;
            _eventBus = eventBus;
            _driver = customDriver ?? new PurrVoiceReflectionDriver();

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

            RefreshMicrophones();

            Active = this;
            _eventBus?.PublishVoiceAvailability(IsAvailable);
        }
        #endregion

        #region Logica
        /// <summary>
        /// Permite reemplazar el driver por defecto por una implementación fuertemente tipada del juego.
        /// </summary>
        public void AttachDriver(IPurrVoiceDriver driver)
        {
            if (driver == null)
            {
                return;
            }

            _driver = driver;
            RefreshMicrophones();
        }

        /// <summary>
        /// Copia preferencias de usuario (modo, mute, umbral, micrófono) desde un servicio anterior (ej. NullVoiceChatService).
        /// </summary>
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
        public IReadOnlyList<string> GetAvailableMicrophones() => _availableMicrophones;

        /// <inheritdoc />
        public IReadOnlyList<string> RefreshMicrophones()
        {
            IReadOnlyList<string> detected = _driver != null
                ? _driver.GetAvailableMicrophones()
                : Array.Empty<string>();

            // Crear instantánea inmutable para que los suscriptores de UI no dependan de la lista reutilizable del driver.
            string[] snapshot = new string[detected.Count];
            for (int i = 0; i < detected.Count; i++)
            {
                snapshot[i] = detected[i];
            }

            _availableMicrophones = snapshot;

            // Si el micrófono seleccionado fue desconectado (ej. auriculares USB), degradar al primero disponible o vacío.
            if (!string.IsNullOrEmpty(_currentMicrophone) && !ContainsDevice(_availableMicrophones, _currentMicrophone))
            {
                _currentMicrophone = string.Empty;
            }

            if (string.IsNullOrEmpty(_currentMicrophone) && _availableMicrophones.Count > 0)
            {
                _currentMicrophone = _availableMicrophones[0];
            }

            OnMicrophonesChanged?.Invoke(_availableMicrophones);
            return _availableMicrophones;
        }

        /// <inheritdoc />
        public bool SelectMicrophone(string deviceName)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                return false;
            }

            if (!ContainsDevice(_availableMicrophones, deviceName))
            {
                RefreshMicrophones();
                if (!ContainsDevice(_availableMicrophones, deviceName))
                {
                    return false;
                }
            }

            _currentMicrophone = deviceName;

            // Aplicar cambio en caliente sobre el puente del jugador local dueño si ya está spawneado.
            foreach (var pair in _registeredBridges)
            {
                PlayerVoiceBridge bridge = pair.Value;
                if (bridge != null && bridge.isOwner)
                {
                    bridge.ApplySelectedMicrophone(_currentMicrophone);
                }
            }

            return true;
        }

        /// <inheritdoc />
        public void SetPlayerMuted(string playerKey, bool muted)
        {
            _receiverFilter.SetPlayerMuted(playerKey, muted);
            if (!string.IsNullOrWhiteSpace(playerKey) &&
                _registeredBridges.TryGetValue(playerKey, out PlayerVoiceBridge bridge) &&
                bridge != null)
            {
                bridge.RefreshReceiverMix();
            }
        }

        /// <inheritdoc />
        public bool IsPlayerMuted(string playerKey) => _receiverFilter.IsPlayerMuted(playerKey);

        /// <inheritdoc />
        public void SetPlayerVolume(string playerKey, float normalizedVolume)
        {
            _receiverFilter.SetPlayerVolume(playerKey, normalizedVolume);
            if (!string.IsNullOrWhiteSpace(playerKey) &&
                _registeredBridges.TryGetValue(playerKey, out PlayerVoiceBridge bridge) &&
                bridge != null)
            {
                bridge.RefreshReceiverMix();
            }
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

            return _playerVoiceLevels.TryGetValue(playerKey, out float level) ? level : 0f;
        }

        /// <inheritdoc />
        public void SetPlayerServerMuted(string playerKey, bool muted)
        {
            _serverFilter.SetServerMuted(playerKey, muted);
        }

        /// <inheritdoc />
        public bool IsPlayerServerMuted(string playerKey) => _serverFilter.IsServerMuted(playerKey);

        /// <inheritdoc />
        public void ReleaseLocalCapture()
        {
            _senderFilter.CloseGateImmediate();

            foreach (var pair in _registeredBridges)
            {
                PlayerVoiceBridge bridge = pair.Value;
                if (bridge != null)
                {
                    bridge.ReleaseVoiceResources();
                }
            }

            _driver?.ReleaseCapture(null);
        }

        /// <summary>
        /// Registra un PlayerVoiceBridge activo para permitir cambios de micrófono, canal y mute en caliente.
        /// </summary>
        internal void RegisterBridge(string playerKey, PlayerVoiceBridge bridge)
        {
            if (string.IsNullOrWhiteSpace(playerKey) || bridge == null)
            {
                return;
            }

            _registeredBridges[playerKey] = bridge;
        }

        /// <summary>
        /// Desregistra un PlayerVoiceBridge al despawnearse o desconectarse abruptamente el jugador.
        /// </summary>
        internal void UnregisterBridge(string playerKey, PlayerVoiceBridge bridge)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            if (_registeredBridges.TryGetValue(playerKey, out PlayerVoiceBridge existing) && existing == bridge)
            {
                _registeredBridges.Remove(playerKey);
            }

            _playerVoiceLevels.Remove(playerKey);
            _serverFilter.RemoveParticipant(playerKey);
        }

        /// <summary>
        /// Actualiza la amplitud de voz de un jugador y opcionalmente notifica al OnlineEventBus.
        /// </summary>
        internal void ReportPlayerVoiceLevel(string playerKey, float normalizedLevel, bool publishToBus = false)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            _playerVoiceLevels[playerKey] = normalizedLevel;
            if (publishToBus)
            {
                _eventBus?.PublishPlayerVoiceActivity(playerKey, normalizedLevel);
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            ReleaseLocalCapture();
            _registeredBridges.Clear();
            _playerVoiceLevels.Clear();
            _serverFilter.Clear();

            if (ReferenceEquals(Active, this))
            {
                Active = null;
            }

            _eventBus?.PublishVoiceAvailability(false);
        }

        private static bool ContainsDevice(IReadOnlyList<string> devices, string deviceName)
        {
            for (int i = 0; i < devices.Count; i++)
            {
                if (string.Equals(devices[i], deviceName, StringComparison.OrdinalIgnoreCase))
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
