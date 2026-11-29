#if ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL
using GolfeadoGames.Online.Abstractions.Models;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Voice
{
    /// <summary>
    /// Estrato C (NetworkBehaviour en el prefab del jugador): conecta PurrVoicePlayer con el ciclo de vida
    /// de PurrNet, desactiva red/captura en Singleplayer (LocalTransport), aplica regla anti-eco para el dueño,
    /// alterna Proximidad 3D ↔ Lobby 2D, alimenta los 3 filtros críticos y suaviza Lip Sync / HUD.
    /// </summary>
    public sealed class PlayerVoiceBridge : NetworkBehaviour
    {
        #region Referencias
        [Header("Referencias")]
        [Tooltip("Componente PurrVoicePlayer del paquete dev.purrnet.voice adjunto a este prefab.")]
        [SerializeField] private MonoBehaviour _purrVoicePlayer;

        [Tooltip("Componente opcional PurrLipSync para leer amplitud y fonemas en tiempo real.")]
        [SerializeField] private Component _purrLipSync;

        [Tooltip("AudioSource del hijo VoiceEmitter (altura de cabeza y ~= 1.65m) usado por AudioSourceVoiceProvider.")]
        [SerializeField] private AudioSource _voiceAudioSource;

        [Tooltip("Transform opcional (mandíbula o icono indicador de voz) escalado suavemente según la amplitud.")]
        [SerializeField] private Transform _jawOrIndicatorTransform;
        #endregion

        #region Configuracion
        [Header("Configuración de Proximidad 3D / Lobby 2D")]
        [Tooltip("Activa atenuación espacial 3D para gameplay o audio plano 2D para Lobby.")]
        [SerializeField] private bool _use3DProximity = true;

        [Tooltip("Distancia mínima (m) a la que la voz se escucha al 100% de volumen.")]
        [Min(0.1f)]
        [SerializeField] private float _minHearingDistance = 2.5f;

        [Tooltip("Distancia máxima (m) de silencio total. El Server Cull Radius debe ser ligeramente mayor (~1.2x).")]
        [Min(1f)]
        [SerializeField] private float _maxHearingDistance = 30f;

        [Header("Visuales / Lip Sync")]
        [Tooltip("Velocidad de suavizado de la amplitud de voz para indicadores HUD y animación de boca.")]
        [Min(1f)]
        [SerializeField] private float _lipSyncSmoothSpeed = 18f;

        [Tooltip("Multiplicador máximo de escala adicional aplicado al Transform indicador cuando el jugador habla.")]
        [Range(0f, 1.5f)]
        [SerializeField] private float _indicatorMaxScaleBoost = 0.35f;

        [Tooltip("Publica actualizaciones significativas de amplitud en OnlineEventBus (útil para IA que escucha jugadores).")]
        [SerializeField] private bool _publishActivityToEventBus = false;
        #endregion

        #region Estados
        [Header("Estados (NO TOCAR - AUTO)")]
        [Tooltip("Clave única del jugador en los servicios de voz (PlayerID de PurrNet o Identity mapeada).")]
        [SerializeField] private string _playerKey = string.Empty;

        [Tooltip("Indica si la sesión actual corre sobre LocalTransport (Singleplayer sin voz en red).")]
        [SerializeField] private bool _isSingleplayer;

        [Tooltip("Indica si el jugador está vivo para las reglas del filtro autoritativo de servidor.")]
        [SerializeField] private bool _isAlive = true;

        [Tooltip("Indica si el jugador tiene activa la radio / walkie-talkie.")]
        [SerializeField] private bool _isRadioActive;

        [Tooltip("Frecuencia de radio activa para enrutamiento sin chequeo de distancia.")]
        [SerializeField] private byte _radioFrequency;

        [Tooltip("Amplitud suavizada actual [0.0, 1.0] para depuración y Lip Sync.")]
        [SerializeField] private float _smoothedAmplitude;

        [DontPack] private PurrVoiceService _voiceService;
        private Vector3 _indicatorBaseScale = Vector3.one;
        private bool _hasIndicatorBaseScale;
        private bool _lastEffectiveLocalMuted;
        private float _lastReportedBusLevel;
        #endregion

        #region Propiedades
        /// <summary>Clave de red o identidad usada para mute/volumen individual y reportes de amplitud.</summary>
        public string PlayerKey => _playerKey;

        /// <summary>Amplitud suavizada actual en rango [0.0, 1.0].</summary>
        public float SmoothedAmplitude => _smoothedAmplitude;

        /// <summary>Indica si el jugador está operando en modo 3D de proximidad o 2D global.</summary>
        public bool Use3DProximity => _use3DProximity;
        #endregion

        #region Inicio
        private void Awake()
        {
            if (_jawOrIndicatorTransform != null)
            {
                _indicatorBaseScale = _jawOrIndicatorTransform.localScale;
                _hasIndicatorBaseScale = true;
            }
        }

        /// <inheritdoc />
        protected override void OnSpawned(bool asServer)
        {
            base.OnSpawned(asServer);

            _isSingleplayer = networkManager != null && networkManager.transport is LocalTransport;
            _voiceService = _voiceService ?? PurrVoiceService.Active;

            if (string.IsNullOrEmpty(_playerKey))
            {
                _playerKey = ResolveDefaultPlayerKey();
            }

            if (asServer)
            {
                // En el servidor/Host solo alimentamos el filtro de enrutamiento autoritativo;
                // la configuración de AudioSource y captura local corre en el pase de cliente (asServer == false).
                PushServerParticipantSnapshot();
                return;
            }

            if (_voiceService != null)
            {
                _use3DProximity = _voiceService.ActiveChannelMode == VoiceChannelMode.Proximity3D;
                _minHearingDistance = _voiceService.Settings.MinHearingDistance;
                _maxHearingDistance = _voiceService.Settings.MaxHearingDistance;
                _voiceService.RegisterBridge(_playerKey, this);
            }

            ConfigureAudioSpatialMode();

            if (_isSingleplayer)
            {
                // En Singleplayer sobre LocalTransport desactivamos la captura/red de voz para ahorrar recursos.
                ReleaseVoiceResources();
                return;
            }

            SetVoiceComponentEnabled(true);

            if (isOwner)
            {
                // Regla anti-eco: el AudioSource del prefab de gameplay del propio dueño nunca hace loopback local.
                if (_voiceAudioSource != null)
                {
                    _voiceAudioSource.mute = true;
                }

                ApplyLocalUserPreferences();
            }
            else
            {
                RefreshReceiverMix();
            }
        }

        /// <inheritdoc />
        protected override void OnDespawned(bool asServer)
        {
            base.OnDespawned(asServer);
            CleanupOnExit();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            CleanupOnExit();
        }
        #endregion

        #region Logica
        /// <summary>
        /// Permite inyectar una instancia explícita de PurrVoiceService (útil en pruebas automatizadas).
        /// </summary>
        public void BindVoiceService(PurrVoiceService voiceService)
        {
            _voiceService = voiceService;
        }

        /// <summary>
        /// Asocia una clave persistente externa (ej. Identity de SpacetimeDB mapeada por RosterModule).
        /// </summary>
        public void OverridePlayerKey(string externalPlayerKey)
        {
            if (string.IsNullOrWhiteSpace(externalPlayerKey) ||
                string.Equals(_playerKey, externalPlayerKey, System.StringComparison.Ordinal))
            {
                return;
            }

            if (_voiceService != null && !string.IsNullOrEmpty(_playerKey))
            {
                _voiceService.UnregisterBridge(_playerKey, this);
            }

            _playerKey = externalPlayerKey;

            if (_voiceService != null && isSpawned)
            {
                _voiceService.RegisterBridge(_playerKey, this);
                RefreshReceiverMix();
            }
        }

        /// <summary>
        /// Alterna dinámicamente entre Proximidad 3D (Gameplay) y Audio 2D plano (Lobby).
        /// </summary>
        public void SetSpatialMode(bool use3DProximity)
        {
            _use3DProximity = use3DProximity;
            ConfigureAudioSpatialMode();
        }

        /// <summary>
        /// Actualiza el estado de gameplay (Vivo/Muerto, Radio) evaluado por el filtro de servidor.
        /// </summary>
        public void UpdateGameplayVoiceState(bool isAlive, bool isRadioActive, byte radioFrequency = 0)
        {
            _isAlive = isAlive;
            _isRadioActive = isRadioActive;
            _radioFrequency = radioFrequency;

            if (isServer)
            {
                PushServerParticipantSnapshot();
            }
        }

        /// <summary>
        /// Aplica en caliente un cambio de micrófono del menú de ajustes sobre el jugador local.
        /// </summary>
        public void ApplySelectedMicrophone(string deviceName)
        {
            if (!isOwner || _isSingleplayer || _voiceService == null)
            {
                return;
            }

            _voiceService.Driver?.ChangeMicrophone(_purrVoicePlayer, deviceName);
        }

        /// <summary>
        /// Reaplica mute individual y ganancia local desde VoiceReceiverMixFilter sobre este jugador remoto.
        /// </summary>
        public void RefreshReceiverMix()
        {
            if (isOwner || _voiceService == null)
            {
                return;
            }

            bool isMuted = _voiceService.ReceiverFilter.IsPlayerMuted(_playerKey);
            _voiceService.Driver?.SetPlayerMuted(_purrVoicePlayer, isMuted);
            _voiceService.ReceiverFilter.ApplyToAudioSource(_playerKey, _voiceAudioSource);
        }

        /// <summary>
        /// Detiene inmediatamente audio y captura local (evita micrófono activo en menú o búfer congelado en Alt+F4).
        /// </summary>
        public void ReleaseVoiceResources()
        {
            if (_voiceAudioSource != null)
            {
                _voiceAudioSource.Stop();
                _voiceAudioSource.mute = true;
            }

            if (isOwner && _voiceService != null)
            {
                _voiceService.Driver?.ReleaseCapture(_purrVoicePlayer);
            }
            else
            {
                SetVoiceComponentEnabled(false);
            }
        }

        private void Update()
        {
            if (!isSpawned || _isSingleplayer)
            {
                return;
            }

            if (isServer)
            {
                PushServerParticipantSnapshot();
            }

            if (_voiceService == null)
            {
                return;
            }

            if (isOwner)
            {
                UpdateSenderGateState();
            }

            UpdateVoiceVisuals();
        }

        private void ConfigureAudioSpatialMode()
        {
            if (_voiceAudioSource == null)
            {
                return;
            }

            _voiceAudioSource.playOnAwake = false;
            _voiceAudioSource.spatialBlend = _use3DProximity ? 1f : 0f;
            // Crítico: desactivar Doppler para evitar cambios de tono molestos al correr.
            _voiceAudioSource.dopplerLevel = 0f;
            _voiceAudioSource.minDistance = _minHearingDistance;
            _voiceAudioSource.maxDistance = _maxHearingDistance;
        }

        private void ApplyLocalUserPreferences()
        {
            if (_voiceService == null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(_voiceService.CurrentMicrophone))
            {
                _voiceService.Driver?.ChangeMicrophone(_purrVoicePlayer, _voiceService.CurrentMicrophone);
            }

            // Sincronizar mute inicial de forma inmediata.
            bool initialMuted = _voiceService.IsLocalMuted ||
                                _voiceService.TransmitMode == VoiceTransmitMode.Muted ||
                                (_voiceService.TransmitMode == VoiceTransmitMode.PushToTalk && !_voiceService.IsPushToTalkHeld);
            _lastEffectiveLocalMuted = !initialMuted;
            ApplyLocalMuteIfChanged(initialMuted);
        }

        private void UpdateSenderGateState()
        {
            // Evaluar el filtro Sender (PTT / Noise Gate VAD con hold time).
            float currentLevel = _voiceService.Driver != null
                ? _voiceService.Driver.ReadVoiceLevel(_purrVoicePlayer, _purrLipSync, null)
                : 0f;

            bool shouldTransmit = _voiceService.SenderFilter.EvaluateGate(currentLevel, Time.deltaTime);
            ApplyLocalMuteIfChanged(!shouldTransmit);
        }

        private void ApplyLocalMuteIfChanged(bool muted)
        {
            if (_lastEffectiveLocalMuted == muted)
            {
                return;
            }

            _lastEffectiveLocalMuted = muted;
            _voiceService?.Driver?.SetPlayerMuted(_purrVoicePlayer, muted);
        }

        private void UpdateVoiceVisuals()
        {
            float rawLevel = 0f;
            if (_voiceService.Driver != null)
            {
                AudioSource sourceForRms = isOwner ? null : _voiceAudioSource;
                rawLevel = _voiceService.Driver.ReadVoiceLevel(_purrVoicePlayer, _purrLipSync, sourceForRms);
            }

            _smoothedAmplitude = Mathf.Lerp(_smoothedAmplitude, rawLevel, Time.deltaTime * _lipSyncSmoothSpeed);

            bool shouldPublish = _publishActivityToEventBus &&
                                 Mathf.Abs(_smoothedAmplitude - _lastReportedBusLevel) >= 0.02f;
            if (shouldPublish)
            {
                _lastReportedBusLevel = _smoothedAmplitude;
            }

            _voiceService.ReportPlayerVoiceLevel(_playerKey, _smoothedAmplitude, shouldPublish);

            if (_jawOrIndicatorTransform != null && _hasIndicatorBaseScale)
            {
                float scaleFactor = 1f + (_smoothedAmplitude * _indicatorMaxScaleBoost);
                _jawOrIndicatorTransform.localScale = _indicatorBaseScale * scaleFactor;
            }
        }

        private void PushServerParticipantSnapshot()
        {
            if (_voiceService == null || string.IsNullOrEmpty(_playerKey))
            {
                return;
            }

            Vector3 pos = transform.position;
            VoiceChannelMode channel = !_isAlive
                ? VoiceChannelMode.DeadOnly
                : (_isRadioActive
                    ? VoiceChannelMode.Radio
                    : (_use3DProximity ? VoiceChannelMode.Proximity3D : VoiceChannelMode.Global2D));

            VoiceServerParticipantState snapshot = new VoiceServerParticipantState(
                _playerKey,
                pos.x,
                pos.y,
                pos.z,
                _isAlive,
                _isRadioActive,
                _radioFrequency,
                _voiceService.IsPlayerServerMuted(_playerKey),
                channel);

            _voiceService.ServerFilter.UpsertParticipant(in snapshot);
        }

        private string ResolveDefaultPlayerKey()
        {
            if (owner.HasValue)
            {
                return owner.Value.ToString();
            }

            if (id.HasValue)
            {
                return id.Value.ToString();
            }

            return $"net-{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this)}";
        }

        private void SetVoiceComponentEnabled(bool isEnabled)
        {
            if (_purrVoicePlayer != null)
            {
                _purrVoicePlayer.enabled = isEnabled;
            }
        }

        private void CleanupOnExit()
        {
            ReleaseVoiceResources();

            if (_voiceService != null && !string.IsNullOrEmpty(_playerKey))
            {
                _voiceService.UnregisterBridge(_playerKey, this);
            }
        }
        #endregion
    }
}
#endif
