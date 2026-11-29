using GolfeadoGames.Online.Abstractions.Models;
using UnityEngine;

namespace GolfeadoGames.Online.Bootstrap
{
    /// <summary>
    /// Perfil declarativo de red del proyecto.
    /// Permite cambiar topología, proveedor de Relay y backend SpacetimeDB sin modificar código de gameplay.
    /// </summary>
    [CreateAssetMenu(fileName = "OnlineProfile", menuName = "GolfeadoGames/Online Suite/Online Profile")]
    public sealed class OnlineProfileSO : ScriptableObject
    {
        #region Configuracion
        [Header("Topología y Transporte")]
        [Tooltip("Selecciona qué capas online se activan según la Regla de Exclusión (HybridFull, P2PLightweight, SpacetimeOnly, OfflineLocal).")]
        [SerializeField] private OnlineTopologyMode _topologyMode = OnlineTopologyMode.P2PLightweight;

        [Tooltip("Proveedor de Relay / transporte utilizado en el plano de datos en tiempo real.")]
        [SerializeField] private OnlineTransportMode _transportMode = OnlineTransportMode.PurrRelay;

        [Header("SpacetimeDB (Plano de Control)")]
        [Tooltip("URI del servidor SpacetimeDB local o Maincloud (ej. http://127.0.0.1:3000 o https://maincloud.spacetimedb.com).")]
        [SerializeField] private string _spacetimeServerUri = "http://127.0.0.1:3000";

        [Tooltip("Nombre único global de la base de datos con prefijo de estudio en kebab-case para evitar colisiones 401/403.")]
        [SerializeField] private string _spacetimeDatabaseName = "golfeadogames-coop-game";

        [Header("Parámetros de Sala Cooperativa")]
        [Tooltip("Región por defecto publicada al crear nuevas salas.")]
        [SerializeField] private string _defaultRegion = "us-east";

        [Tooltip("Identificador del modo de juego por defecto (ej. friend_slop_coop).")]
        [SerializeField] private string _defaultGameModeId = "friend_slop_coop";

        [Tooltip("Capacidad máxima de jugadores por defecto al crear una sala.")]
        [Range(1, 16)]
        [SerializeField] private byte _defaultMaxPlayers = 4;

        [Tooltip("Permite que otros amigos entren a una partida ya iniciada (Late-Join).")]
        [SerializeField] private bool _defaultAllowLateJoin = true;

        [Header("Ajustes Avanzados de Relay")]
        [Tooltip("URL opcional de servidor maestro PurrTransport auto-hospedado. Déjalo vacío para usar el valor por defecto de PurrNet.")]
        [SerializeField] private string _purrMasterServerOverride = string.Empty;

        [Tooltip("Tiempo máximo en milisegundos esperando confirmación al abrir o unirse a una sesión.")]
        [Min(2000)]
        [SerializeField] private int _connectionTimeoutMs = 15000;

        [Tooltip("Si no está vacío, sobrescribe Application.version para filtrar compatibilidad de salas.")]
        [SerializeField] private string _appVersionOverride = string.Empty;

        [Header("Chat de Voz Modular (Multi-Proveedor Opt-In)")]
        [Tooltip("Habilita el subsistema de chat de voz en topologías online (ignorado en OfflineLocal, SpacetimeOnly y WebGL).")]
        [SerializeField] private bool _enableVoiceChat = true;

        [Tooltip("Proveedor de voz activo: UniVoicePurrNet (Opus MIT $0), NativePurrNet (ADPCM $0), UnityVivox (5K PCU gratis), PurrVoice (pago) o Disabled.")]
        [SerializeField] private VoiceProviderMode _voiceProviderMode = VoiceProviderMode.UniVoicePurrNet;

        [Tooltip("Modo de transmisión por defecto al iniciar el juego (VoiceActivity, PushToTalk o Muted).")]
        [SerializeField] private VoiceTransmitMode _defaultVoiceTransmitMode = VoiceTransmitMode.VoiceActivity;

        [Tooltip("Umbral RMS inicial del Noise Gate / VAD [0.0, 1.0] para evitar enviar ruido de fondo o respiración.")]
        [Range(0f, 1f)]
        [SerializeField] private float _defaultVoiceActivityThreshold = 0.04f;

        [Tooltip("Tiempo de retención en segundos (recomendado 0.25-0.35s) antes de cortar el VAD para no truncar sílabas finales.")]
        [Range(0f, 1f)]
        [SerializeField] private float _defaultVadHoldTimeSeconds = 0.30f;

        [Tooltip("Define si la voz inicia en Proximidad 3D (true) o Global 2D para Lobby (false).")]
        [SerializeField] private bool _defaultUse3DProximityVoice = true;

        [Tooltip("Distancia mínima en metros donde la voz 3D se reproduce al 100% de volumen.")]
        [Min(0.1f)]
        [SerializeField] private float _defaultVoiceMinDistance = 2.5f;

        [Tooltip("Distancia máxima en metros de atenuación del AudioSource 3D (silencio total).")]
        [Min(1f)]
        [SerializeField] private float _defaultVoiceMaxDistance = 30f;

        [Tooltip("Radio de culling autoritativo en el servidor (Host). Mantener ~20% mayor que MaxDistance para histéresis.")]
        [Min(1f)]
        [SerializeField] private float _defaultVoiceServerCullRadius = 36f;

        [Tooltip("Permite que jugadores eliminados sigan escuchando a jugadores vivos (los vivos nunca escuchan a muertos).")]
        [SerializeField] private bool _deadPlayersCanHearAlive = true;
        #endregion

        #region Propiedades
        /// <summary>Topología de red seleccionada para este entorno.</summary>
        public OnlineTopologyMode TopologyMode => _topologyMode;

        /// <summary>Modo de transporte/Relay configurado.</summary>
        public OnlineTransportMode TransportMode => _transportMode;

        /// <summary>URI del clúster SpacetimeDB.</summary>
        public string SpacetimeServerUri => _spacetimeServerUri;

        /// <summary>Nombre único de la base de datos SpacetimeDB.</summary>
        public string SpacetimeDatabaseName => _spacetimeDatabaseName;

        /// <summary>Región por defecto para nuevas salas.</summary>
        public string DefaultRegion => _defaultRegion;

        /// <summary>Modo de juego por defecto para nuevas salas.</summary>
        public string DefaultGameModeId => _defaultGameModeId;

        /// <summary>Capacidad máxima de jugadores por sala.</summary>
        public byte DefaultMaxPlayers => _defaultMaxPlayers;

        /// <summary>Indica si el Late-Join viene habilitado por defecto.</summary>
        public bool DefaultAllowLateJoin => _defaultAllowLateJoin;

        /// <summary>Servidor maestro personalizado opcional para PurrTransport.</summary>
        public string PurrMasterServerOverride => _purrMasterServerOverride;

        /// <summary>Timeout de conexión al transporte en milisegundos.</summary>
        public int ConnectionTimeoutMs => _connectionTimeoutMs;

        /// <summary>Versión de la aplicación usada para impedir cruces entre builds incompatibles.</summary>
        public string AppVersion => string.IsNullOrWhiteSpace(_appVersionOverride)
            ? Application.version
            : _appVersionOverride.Trim();

        /// <summary>Indica si el perfil habilita el subsistema de chat de voz.</summary>
        public bool EnableVoiceChat => _enableVoiceChat && _voiceProviderMode != VoiceProviderMode.Disabled;

        /// <summary>Proveedor de chat de voz seleccionado en este perfil.</summary>
        public VoiceProviderMode VoiceProviderMode => _enableVoiceChat ? _voiceProviderMode : VoiceProviderMode.Disabled;
        #endregion

        #region Logica
        /// <summary>
        /// Construye la configuración inmutable de chat de voz para inicializar el servicio activo.
        /// </summary>
        public VoiceSettingsDTO GetVoiceSettings()
        {
            return new VoiceSettingsDTO(
                enabled: _enableVoiceChat,
                defaultTransmitMode: _defaultVoiceTransmitMode,
                defaultVadThreshold: _defaultVoiceActivityThreshold,
                vadHoldTimeSeconds: _defaultVadHoldTimeSeconds,
                use3DProximityByDefault: _defaultUse3DProximityVoice,
                minHearingDistance: _defaultVoiceMinDistance,
                maxHearingDistance: _defaultVoiceMaxDistance,
                serverCullRadius: _defaultVoiceServerCullRadius,
                deadCanHearAlive: _deadPlayersCanHearAlive,
                providerMode: _voiceProviderMode);
        }

        /// <summary>
        /// Permite configurar valores iniciales desde herramientas de Editor (OnlineSetupWizard).
        /// </summary>
        public void ApplyPreset(
            OnlineTopologyMode topologyMode,
            OnlineTransportMode transportMode,
            string spacetimeServerUri,
            string spacetimeDatabaseName,
            string defaultGameModeId = "friend_slop_coop",
            byte defaultMaxPlayers = 4)
        {
            _topologyMode = topologyMode;
            _transportMode = transportMode;
            _spacetimeServerUri = spacetimeServerUri;
            _spacetimeDatabaseName = spacetimeDatabaseName;
            _defaultGameModeId = defaultGameModeId;
            _defaultMaxPlayers = defaultMaxPlayers;
        }
        #endregion
    }
}
