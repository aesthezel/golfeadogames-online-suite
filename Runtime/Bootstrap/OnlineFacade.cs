using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Events;
using GolfeadoGames.Online.Abstractions.Models;
using GolfeadoGames.Online.Bootstrap.NullProviders;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

#if ONLINE_USE_PURRNET
using GolfeadoGames.Online.PurrNet.Core;
using GolfeadoGames.Online.Transports;
#endif

#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using GolfeadoGames.Online.PurrNet.Voice.Transport;
#endif

#if ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL
using GolfeadoGames.Online.PurrNet.Voice;
#endif

#if ONLINE_USE_SPACETIMEDB
using GolfeadoGames.Online.Spacetime;
#endif

namespace GolfeadoGames.Online.Bootstrap
{
    /// <summary>
    /// Fachada única de entrada para UI y Gameplay.
    /// Orquesta los puertos del hexágono (Singleplayer sobre LocalTransport, salas por código de invitación
    /// en SpacetimeDB + Relay Agnóstico, y transición sincronizada de escenas con PurrNet).
    /// </summary>
    public sealed class OnlineFacade : MonoBehaviour
    {
        #region Referencias
        [Header("Referencias")]
        [Tooltip("Perfil activo para modo multijugador (ej. Profile_Hybrid_LocalSpacetime o Profile_Dev_PurrRelay).")]
        [SerializeField] private OnlineProfileSO _activeProfile;

        [Tooltip("Perfil dedicado a modo Singleplayer sobre LocalTransport sin sockets ni red externa.")]
        [SerializeField] private OnlineProfileSO _offlineProfile;
        #endregion

        #region Configuracion
        [Header("Configuración")]
        [Tooltip("Inicializa automáticamente la fachada y sus adaptadores al ejecutarse Awake.")]
        [SerializeField] private bool _autoInitializeOnAwake = true;

        [Tooltip("Mantiene viva esta instancia de OnlineFacade entre cargas de escena.")]
        [SerializeField] private bool _dontDestroyOnLoad = true;

        [Tooltip("Tiempo máximo en milisegundos esperando el ticket privado de transporte (my_lobby_transport).")]
        [Min(2000)]
        [SerializeField] private int _transportTicketTimeoutMs = 10000;
        #endregion

        #region Eventos
        [Header("Eventos (Hooks de Inspector)")]
        [Tooltip("Se invoca cuando la fachada finaliza su inicialización con el perfil activo.")]
        [SerializeField] private UnityEvent _onInitialized;

        [Tooltip("Se invoca al cambiar el estado de operación asíncrona en vuelo para bloquear dobles clics (Overlay_Loading).")]
        [SerializeField] private UnityEvent<bool, string> _onBusyStateChanged;

        [Tooltip("Se invoca al iniciar o unirse correctamente a una sesión. Entrega el código de sala resultante.")]
        [SerializeField] private UnityEvent<string> _onMatchJoined;

        [Tooltip("Se invoca cuando falla un intento de hospedar o unirse a una sesión. Entrega el motivo del error.")]
        [SerializeField] private UnityEvent<string> _onMatchFailed;

        [Tooltip("Se invoca al abandonar o cerrar la sesión activa.")]
        [SerializeField] private UnityEvent _onMatchLeft;

        /// <summary>Evento C# para que routers de UI reaccionen al bloqueo de operaciones asíncronas.</summary>
        public event Action<bool, string> OnBusyStateChanged;
        #endregion

        #region Estados
        [Header("Estados (NO TOCAR - AUTO)")]
        [Tooltip("Indica si los servicios y proveedores ya fueron inicializados.")]
        [SerializeField] private bool _isInitialized;

        [Tooltip("Indica si existe una operación asíncrona de red en vuelo.")]
        [SerializeField] private bool _isBusy;

        [Tooltip("Código de invitación o unión activo de la sesión actual.")]
        [SerializeField] private string _activeJoinCode = string.Empty;

        [Tooltip("Topología efectiva que se está ejecutando en este momento.")]
        [SerializeField] private OnlineTopologyMode _effectiveTopology;

        private readonly OnlineEventBus _eventBus = new OnlineEventBus();
        private ISessionTransportProvider _transportProvider;
        private IRoomDirectoryService _roomDirectory;
        private ISocialPresenceService _socialPresence;
        private IVoiceChatService _voiceChat = new NullVoiceChatService();

#if ONLINE_USE_PURRNET
        private PurrSessionController _purrSessionController;
        private HostMigrationCoordinator _hostMigrationCoordinator;
#endif

#if ONLINE_USE_PURRNET && !UNITY_WEBGL
        private PurrNetVoiceTransportBridge _voiceTransportBridge;
#endif

#if ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL
        private IPurrVoiceDriver _registeredPurrVoiceDriver;
#endif

#if ONLINE_USE_SPACETIMEDB
        private SpacetimeSessionRunner _spacetimeRunner;
        private ISpacetimeCoreDriver _registeredSpacetimeDriver;
        private string _lastSpacetimeAuthToken = string.Empty;
#endif
        #endregion

        #region Propiedades
        /// <summary>Acceso rápido opcional a la fachada activa en escena.</summary>
        public static OnlineFacade Instance { get; private set; }

        /// <summary>Perfil declarativo actualmente cargado para multijugador.</summary>
        public OnlineProfileSO ActiveProfile => _activeProfile;

        /// <summary>Perfil declarativo utilizado al iniciar Singleplayer local.</summary>
        public OnlineProfileSO OfflineProfile => _offlineProfile;

        /// <summary>Bus de eventos de red para suscriptores de código.</summary>
        public OnlineEventBus EventBus => _eventBus;

        /// <summary>Servicio activo del directorio de salas (SpacetimeDB o NullRoomDirectoryService).</summary>
        public IRoomDirectoryService RoomDirectory => _roomDirectory;

        /// <summary>Servicio activo de presencia social (SpacetimeDB o NullSocialPresenceService).</summary>
        public ISocialPresenceService SocialPresence => _socialPresence;

        /// <summary>Servicio activo de chat de voz (PurrVoiceService opt-in o NullVoiceChatService sin checks de null).</summary>
        public IVoiceChatService VoiceChat => _voiceChat;

        /// <summary>Código de invitación o unión vigente de la sesión actual.</summary>
        public string ActiveJoinCode => _activeJoinCode;

        /// <summary>Indica si la fachada completó su inicialización.</summary>
        public bool IsInitialized => _isInitialized;

        /// <summary>Indica si hay una operación asíncrona en curso.</summary>
        public bool IsBusy => _isBusy;

        /// <summary>Topología efectiva actualmente en ejecución.</summary>
        public OnlineTopologyMode EffectiveTopology => _effectiveTopology;

        /// <summary>Indica si la conexión al backend SpacetimeDB está activa.</summary>
        public bool IsBackendConnected
        {
            get
            {
#if ONLINE_USE_SPACETIMEDB
                return _spacetimeRunner != null && _spacetimeRunner.IsConnected;
#else
                return false;
#endif
            }
        }
        #endregion

        #region Inicio
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (_dontDestroyOnLoad)
            {
                DontDestroyOnLoad(gameObject);
            }

            if (_autoInitializeOnAwake && _activeProfile != null)
            {
                Initialize(_activeProfile);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DisposeAdapters();
            _eventBus.ClearAll();
        }
        #endregion

        #region Logica
        /// <summary>
        /// Asigna perfiles desde herramientas de Bootstrap o Editor en tiempo de ejecución.
        /// </summary>
        public void ConfigureProfiles(OnlineProfileSO onlineProfile, OnlineProfileSO offlineProfile)
        {
            _activeProfile = onlineProfile;
            _offlineProfile = offlineProfile;
        }

        /// <summary>
        /// Inicializa los puertos y adaptadores en función del OnlineProfileSO suministrado.
        /// </summary>
        public void Initialize(OnlineProfileSO profile)
        {
            if (profile == null)
            {
                Debug.LogError("[OnlineFacade] No se puede inicializar sin un OnlineProfileSO asignado.");
                return;
            }

            // Debug.Log($"[OnlineFacade] Inicializando con perfil '{profile.name}' | Topología: {profile.TopologyMode} | Transporte: {profile.TransportMode}");

            DisposeDataPlaneOnly();

            _activeProfile = profile;
            _effectiveTopology = profile.TopologyMode;
            _activeJoinCode = string.Empty;

            if (_roomDirectory == null)
            {
                ConfigureControlPlaneDefaults();
            }

            ConfigureDataPlane(profile.TopologyMode, profile.TransportMode);

            _isInitialized = true;
            _onInitialized?.Invoke();
        }

#if ONLINE_USE_SPACETIMEDB
        /// <summary>
        /// Inyecta el driver concreto del juego (Patrón Driver Inyectado) y activa los adaptadores reales de SpacetimeDB.
        /// </summary>
        public void AttachSpacetimeDriver(ISpacetimeCoreDriver driver, string authToken = "")
        {
            if (!_isInitialized || _activeProfile == null)
            {
                Debug.LogError("[OnlineFacade] Inicializa OnlineFacade antes de inyectar ISpacetimeCoreDriver.");
                return;
            }

            _registeredSpacetimeDriver = driver;
            _lastSpacetimeAuthToken = authToken ?? string.Empty;

            if (_activeProfile.TopologyMode == OnlineTopologyMode.OfflineLocal ||
                _activeProfile.TopologyMode == OnlineTopologyMode.P2PLightweight)
            {
                return;
            }

            if (_spacetimeRunner == null)
            {
                _spacetimeRunner = GetComponent<SpacetimeSessionRunner>() ?? gameObject.AddComponent<SpacetimeSessionRunner>();
            }

            _spacetimeRunner.InjectDriver(driver);

            DisposeControlPlaneAdapters();
            _roomDirectory = new SpacetimeRoomDirectoryAdapter(driver);
            _socialPresence = new SpacetimeSocialAdapter(driver);

            _roomDirectory.OnTransportTicketReceived += HandleTransportTicketReceived;
            _spacetimeRunner.Connect(_activeProfile.SpacetimeServerUri, _activeProfile.SpacetimeDatabaseName, _lastSpacetimeAuthToken);
        }
#endif

#if ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL
        /// <summary>
        /// Permite inyectar un driver tipado de PurrVoice (ej. desde Samples~/PurrVoiceGlueTemplate)
        /// en reemplazo del driver automático por reflexión.
        /// </summary>
        public void AttachPurrVoiceDriver(IPurrVoiceDriver driver)
        {
            if (driver == null)
            {
                return;
            }

            _registeredPurrVoiceDriver = driver;

            if (_voiceChat is PurrVoiceService purrVoice)
            {
                purrVoice.AttachDriver(driver);
            }
        }
#endif

        /// <summary>Actualiza el nombre visible y avatar en el servicio de directorio activo.</summary>
        public Task UpdateProfileAsync(string displayName, ushort avatarId = 0, CancellationToken cancellationToken = default)
        {
            EnsureInitialized();
            return _roomDirectory != null
                ? _roomDirectory.SetProfileAsync(displayName, avatarId, cancellationToken)
                : Task.CompletedTask;
        }

        /// <summary>Actualiza el estado de listo/no listo del jugador local en el lobby.</summary>
        public Task SetReadyAsync(bool isReady, CancellationToken cancellationToken = default)
        {
            EnsureInitialized();
            return _roomDirectory != null
                ? _roomDirectory.SetReadyAsync(isReady, cancellationToken)
                : Task.CompletedTask;
        }

        /// <summary>
        /// Inicia modo Singleplayer instantáneo sobre LocalTransport de PurrNet (0 sockets, 0 UGS)
        /// y carga la escena de gameplay usando Scene Management de PurrNet para evitar ramas if (isOffline).
        /// </summary>
        public async Task<SessionStartResult> StartSingleplayerAsync(
            string gameplaySceneName,
            CancellationToken cancellationToken = default)
        {
            if (_isBusy)
            {
                return SessionStartResult.Fail("Ya hay una operación online en curso.");
            }

            SetBusy(true, "Iniciando partida individual...");
            try
            {
                if (!EnsureInitialized())
                {
                    return FailAndNotify("OnlineFacade no está inicializado.");
                }

                await LeaveMatchInternalAsync();

                _effectiveTopology = OnlineTopologyMode.OfflineLocal;
                ConfigureDataPlane(OnlineTopologyMode.OfflineLocal, OnlineTransportMode.Local);

                if (_transportProvider == null)
                {
                    return FailAndNotify("LocalTransportProvider no disponible (verifica PurrNet).");
                }

                SessionStartResult result = await _transportProvider.HostAsync(1, "LOCAL", cancellationToken);
                if (!result.Success)
                {
                    return FailAndNotify(result.ErrorMessage);
                }

                SucceedAndNotify(result);
                LoadGameplaySceneInternal(gameplaySceneName);
                return result;
            }
            finally
            {
                SetBusy(false, string.Empty);
            }
        }

        /// <summary>
        /// Orquesta el flujo completo de creación de sala privada por invitación:
        /// 1) Crea sala en SpacetimeDB (o NullProvider) -> 2) Abre Relay PurrNet -> 3) Publica ticket privado.
        /// Incluye rollback automático en SpacetimeDB si falla el Relay.
        /// </summary>
        public async Task<SessionStartResult> HostPrivateRoomAsync(
            string roomDisplayName = "Coop Room",
            byte maxPlayers = 4,
            bool allowLateJoin = true,
            CancellationToken cancellationToken = default)
        {
            if (_isBusy)
            {
                return SessionStartResult.Fail("Ya hay una operación online en curso.");
            }

            SetBusy(true, "Creando sala cooperativa...");
            try
            {
                if (!EnsureInitialized())
                {
                    return FailAndNotify("OnlineFacade no está inicializado.");
                }

                await LeaveMatchInternalAsync();
                RestoreOnlineTopology();

                _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Connecting);

                byte capacity = maxPlayers > 0 ? maxPlayers : _activeProfile.DefaultMaxPlayers;
                RoomDescriptor? createdRoom;

                try
                {
                    createdRoom = await _roomDirectory.CreateRoomAsync(
                        roomDisplayName,
                        _activeProfile.DefaultRegion,
                        _activeProfile.AppVersion,
                        _activeProfile.DefaultGameModeId,
                        capacity,
                        isPrivate: true,
                        allowLateJoin: allowLateJoin,
                        cancellationToken);
                }
                catch (Exception ex)
                {
                    return FailAndNotify($"Error al crear sala en backend: {ex.Message}");
                }

                if (_effectiveTopology == OnlineTopologyMode.SpacetimeOnly)
                {
                    string stdbCode = createdRoom?.RoomCode ?? string.Empty;
                    return SucceedAndNotify(SessionStartResult.Ok(stdbCode));
                }

                if (_transportProvider == null)
                {
                    await SafeRollbackDirectoryAsync();
                    return FailAndNotify("No hay ningún ISessionTransportProvider activo (verifica que PurrNet esté instalado).");
                }

                SetBusy(true, "Reservando Relay de partida...");

                string preferredRelayRoom = createdRoom?.RoomCode ?? string.Empty;
                SessionStartResult transportResult = await _transportProvider.HostAsync(
                    capacity,
                    preferredRelayRoom,
                    cancellationToken);

                if (!transportResult.Success)
                {
                    await SafeRollbackDirectoryAsync();
                    return FailAndNotify(transportResult.ErrorMessage);
                }

                ulong roomId = createdRoom?.RoomId ?? 0;
                TransportHandoverTicket ticket = new TransportHandoverTicket(
                    roomId,
                    _transportProvider.Mode,
                    transportResult.JoinCode,
                    fallbackEndpoint: string.Empty,
                    transportEpoch: 1);

                await _roomDirectory.PublishTransportTicketAsync(ticket, cancellationToken);

                // El código visible para el jugador es el RoomCode de SpacetimeDB (o el código de Relay en P2P).
                string publicInviteCode = !string.IsNullOrWhiteSpace(createdRoom?.RoomCode)
                    ? createdRoom.Value.RoomCode
                    : transportResult.JoinCode;

                return SucceedAndNotify(SessionStartResult.Ok(publicInviteCode));
            }
            finally
            {
                SetBusy(false, string.Empty);
            }
        }

        /// <summary>Alias compatible para crear sala desde herramientas o scripts previos.</summary>
        public Task<SessionStartResult> HostMatchAsync(
            string roomDisplayName = "Sala Cooperativa",
            bool isPrivate = false,
            CancellationToken cancellationToken = default)
        {
            byte maxPlayers = _activeProfile != null ? _activeProfile.DefaultMaxPlayers : (byte)4;
            return HostPrivateRoomAsync(roomDisplayName, maxPlayers, true, cancellationToken);
        }

        /// <summary>
        /// Une al jugador a una sala por código de invitación.
        /// En HybridFull espera el ticket privado de my_lobby_transport con timeout y ejecuta rollback si falla.
        /// </summary>
        public async Task<SessionStartResult> JoinRoomByInviteCodeAsync(
            string inviteCode,
            CancellationToken cancellationToken = default)
        {
            if (_isBusy)
            {
                return SessionStartResult.Fail("Ya hay una operación online en curso.");
            }

            SetBusy(true, "Validando código de invitación...");
            try
            {
                if (!EnsureInitialized())
                {
                    return FailAndNotify("OnlineFacade no está inicializado.");
                }

                string normalizedCode = inviteCode?.Trim().ToUpperInvariant() ?? string.Empty;
                if (string.IsNullOrEmpty(normalizedCode))
                {
                    return FailAndNotify("Debes introducir un código de invitación válido.");
                }

                await LeaveMatchInternalAsync();
                RestoreOnlineTopology();

                _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Connecting);

                bool joinedDirectory;
                try
                {
                    joinedDirectory = await _roomDirectory.JoinRoomByCodeAsync(
                        normalizedCode,
                        _activeProfile.AppVersion,
                        cancellationToken);
                }
                catch (Exception ex)
                {
                    return FailAndNotify(ex.Message);
                }

                if (!joinedDirectory)
                {
                    return FailAndNotify("Código inválido o sala no disponible.");
                }

                if (_effectiveTopology == OnlineTopologyMode.SpacetimeOnly)
                {
                    return SucceedAndNotify(SessionStartResult.Ok(normalizedCode));
                }

                if (_transportProvider == null)
                {
                    await SafeRollbackDirectoryAsync();
                    return FailAndNotify("No hay ningún ISessionTransportProvider disponible para conectar.");
                }

                string relayTargetCode = normalizedCode;

                if (_effectiveTopology == OnlineTopologyMode.HybridFull)
                {
                    SetBusy(true, "Esperando credencial segura de Relay...");
                    TransportHandoverTicket? ticket = await WaitForValidTransportTicketAsync(cancellationToken);

                    if (!ticket.HasValue || string.IsNullOrWhiteSpace(ticket.Value.RelayJoinCode))
                    {
                        await SafeRollbackDirectoryAsync();
                        return FailAndNotify("Tiempo de espera agotado esperando la conexión del Host.");
                    }

                    relayTargetCode = ticket.Value.RelayJoinCode;
                }

                SetBusy(true, "Conectando a la sala por Relay...");
                SessionStartResult transportResult = await _transportProvider.JoinAsync(relayTargetCode, cancellationToken);
                if (!transportResult.Success)
                {
                    await SafeRollbackDirectoryAsync();
                    return FailAndNotify(transportResult.ErrorMessage);
                }

                return SucceedAndNotify(SessionStartResult.Ok(normalizedCode));
            }
            finally
            {
                SetBusy(false, string.Empty);
            }
        }

        /// <summary>Alias compatible para unirse por código.</summary>
        public Task<SessionStartResult> JoinByCodeAsync(
            string roomOrRelayCode,
            CancellationToken cancellationToken = default)
        {
            return JoinRoomByInviteCodeAsync(roomOrRelayCode, cancellationToken);
        }

        /// <summary>
        /// Intenta unirse a la primera sala pública disponible en caché local (útil para Quick Match).
        /// </summary>
        public async Task<SessionStartResult> QuickJoinAsync(CancellationToken cancellationToken = default)
        {
            if (!EnsureInitialized())
            {
                return FailAndNotify("OnlineFacade no está inicializado.");
            }

            IReadOnlyList<RoomDescriptor> openRooms = _roomDirectory.GetCachedOpenRooms();
            for (int i = 0; i < openRooms.Count; i++)
            {
                RoomDescriptor candidate = openRooms[i];
                if (candidate.CurrentPlayers < candidate.MaxPlayers &&
                    string.Equals(candidate.AppVersion, _activeProfile.AppVersion, StringComparison.Ordinal))
                {
                    return await JoinRoomByInviteCodeAsync(candidate.RoomCode, cancellationToken);
                }
            }

            return FailAndNotify("No hay salas públicas abiertas compatibles en este momento.");
        }

        /// <summary>
        /// Inicia la partida desde el Lobby (exclusivo del Host): marca InGame en SpacetimeDB
        /// y dispara la carga sincronizada de escena vía PurrNet Scene Management.
        /// </summary>
        public async Task<bool> StartMatchAsync(
            string gameplaySceneName,
            CancellationToken cancellationToken = default)
        {
            if (_isBusy || !EnsureInitialized())
            {
                return false;
            }

            SetBusy(true, "Iniciando partida cooperativa...");
            try
            {
                if (_roomDirectory != null)
                {
                    await _roomDirectory.StartMatchAsync(cancellationToken);
                }

                return LoadGameplaySceneInternal(gameplaySceneName);
            }
            finally
            {
                SetBusy(false, string.Empty);
            }
        }

        /// <summary>
        /// Orden estricto de desmontaje: PurrNet -> Relay -> LeaveLobby en SpacetimeDB -> volver a escena de Menú.
        /// </summary>
        public async Task LeaveCurrentSessionAsync(string returnSceneName = "01_MainMenu")
        {
            if (_isBusy)
            {
                return;
            }

            SetBusy(true, "Saliendo de la sesión...");
            try
            {
                await LeaveMatchInternalAsync();

                if (!string.IsNullOrWhiteSpace(returnSceneName) &&
                    !string.Equals(SceneManager.GetActiveScene().name, returnSceneName, StringComparison.Ordinal))
                {
#if ONLINE_USE_PURRNET
                    // PurrNet ejecuta HierarchyV2.Cleanup() de forma diferida en el siguiente OnTick() tras StopClient/StopServer.
                    // Esperamos un ciclo breve (~2 ticks a 20Hz) antes de descargar la escena activa para evitar errores de HierarchyPool.
                    await Task.Delay(120);
#endif
                    SceneManager.LoadScene(returnSceneName, LoadSceneMode.Single);
                }
            }
            finally
            {
                SetBusy(false, string.Empty);
            }
        }

        /// <summary>Abandona la sesión activa sin forzar cambio de escena.</summary>
        public Task LeaveMatchAsync() => LeaveMatchInternalAsync();

        /// <summary>Cambia en caliente al modo OfflineLocal usando LocalTransport de PurrNet.</summary>
        public Task<SessionStartResult> SwitchToOfflineAsync(CancellationToken cancellationToken = default)
        {
            return StartSingleplayerAsync(string.Empty, cancellationToken);
        }

        private async Task LeaveMatchInternalAsync()
        {
            // Debug.Log("[OnlineFacade] Entrando a LeaveMatchInternalAsync");
            _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Disconnecting);

            _voiceChat?.ReleaseLocalCapture();

#if ONLINE_USE_PURRNET
            _purrSessionController?.ShutdownCleanly();
#endif

            if (_transportProvider != null)
            {
                await _transportProvider.LeaveAsync();
            }

            if (_roomDirectory != null && _roomDirectory.CurrentRoom.HasValue)
            {
                try
                {
                    await _roomDirectory.LeaveRoomAsync();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[OnlineFacade] Advertencia al salir de sala en directorio: {ex.Message}");
                }
            }

#if ONLINE_USE_PURRNET
            _hostMigrationCoordinator?.ResetEpoch();
#endif

            _activeJoinCode = string.Empty;
            _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Disconnected);
            _eventBus.PublishSessionEnded("El jugador abandonó la sesión.");
            _onMatchLeft?.Invoke();
        }

        private async Task<TransportHandoverTicket?> WaitForValidTransportTicketAsync(CancellationToken cancellationToken)
        {
            TransportHandoverTicket? existing = _roomDirectory.CurrentTransportTicket;
            if (existing.HasValue && !string.IsNullOrWhiteSpace(existing.Value.RelayJoinCode))
            {
                return existing;
            }

            TaskCompletionSource<TransportHandoverTicket?> tcs = new TaskCompletionSource<TransportHandoverTicket?>();

            void HandleTicket(TransportHandoverTicket ticket)
            {
                if (!string.IsNullOrWhiteSpace(ticket.RelayJoinCode))
                {
                    tcs.TrySetResult(ticket);
                }
            }

            _roomDirectory.OnTransportTicketReceived += HandleTicket;
            try
            {
                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(_transportTicketTimeoutMs);
                using (timeoutCts.Token.Register(() => tcs.TrySetResult(null)))
                {
                    return await tcs.Task;
                }
            }
            finally
            {
                _roomDirectory.OnTransportTicketReceived -= HandleTicket;
            }
        }

        private async Task SafeRollbackDirectoryAsync()
        {
            if (_roomDirectory == null)
            {
                return;
            }

            try
            {
                await _roomDirectory.LeaveRoomAsync();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OnlineFacade] Error durante rollback en directorio: {ex.Message}");
            }
        }

        private void RestoreOnlineTopology()
        {
            if (_activeProfile == null)
            {
                return;
            }

            _effectiveTopology = _activeProfile.TopologyMode;
            ConfigureDataPlane(_activeProfile.TopologyMode, _activeProfile.TransportMode);

#if ONLINE_USE_SPACETIMEDB
            if (_activeProfile.TopologyMode == OnlineTopologyMode.HybridFull &&
                _registeredSpacetimeDriver != null &&
                (_spacetimeRunner == null || !_spacetimeRunner.IsConnected))
            {
                AttachSpacetimeDriver(_registeredSpacetimeDriver, _lastSpacetimeAuthToken);
            }
#endif
        }

        private bool LoadGameplaySceneInternal(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                return true;
            }

#if ONLINE_USE_PURRNET
            if (_purrSessionController != null && _purrSessionController.LoadSceneSynchronized(sceneName))
            {
                return true;
            }
#endif

            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            return true;
        }

        private void SetBusy(bool isBusy, string statusMessage)
        {
            _isBusy = isBusy;
            OnBusyStateChanged?.Invoke(isBusy, statusMessage ?? string.Empty);
            _onBusyStateChanged?.Invoke(isBusy, statusMessage ?? string.Empty);
        }

        private void ConfigureControlPlaneDefaults()
        {
            DisposeControlPlaneAdapters();
            _roomDirectory = new NullRoomDirectoryService();
            _socialPresence = new NullSocialPresenceService();
            _roomDirectory.OnTransportTicketReceived += HandleTransportTicketReceived;
        }

        private void ConfigureDataPlane(OnlineTopologyMode topologyMode, OnlineTransportMode requestedTransport)
        {
            _transportProvider = null;

            if (topologyMode == OnlineTopologyMode.SpacetimeOnly)
            {
                ConfigureVoicePlane(topologyMode);
                return;
            }

#if ONLINE_USE_PURRNET
            OnlineTransportMode resolvedTransport = topologyMode == OnlineTopologyMode.OfflineLocal
                ? OnlineTransportMode.Local
                : requestedTransport;

            _transportProvider = TransportProviderFactory.CreateProvider(
                resolvedTransport,
                gameObject,
                _activeProfile.PurrMasterServerOverride,
                _activeProfile.ConnectionTimeoutMs);

            _purrSessionController = GetComponent<PurrSessionController>() ?? gameObject.AddComponent<PurrSessionController>();
            _purrSessionController.BindEventBus(_eventBus);
            _hostMigrationCoordinator = new HostMigrationCoordinator(_transportProvider, _eventBus);
#else
            Debug.LogWarning("[OnlineFacade] La topología requiere plano de datos en tiempo real pero PurrNet no está instalado.");
#endif

            ConfigureVoicePlane(topologyMode);
        }

        private void ConfigureVoicePlane(OnlineTopologyMode topologyMode)
        {
            IVoiceChatService previousVoice = _voiceChat;

#if ONLINE_USE_PURRNET && !UNITY_WEBGL
            bool canEnableOnlineVoice = topologyMode != OnlineTopologyMode.OfflineLocal &&
                                        topologyMode != OnlineTopologyMode.SpacetimeOnly &&
                                        _activeProfile != null &&
                                        _activeProfile.EnableVoiceChat;

            if (canEnableOnlineVoice)
            {
                VoiceSettingsDTO voiceSettings = _activeProfile.GetVoiceSettings();

#if ONLINE_USE_PURRVOICE
                if (voiceSettings.ProviderMode == VoiceProviderMode.PurrVoice)
                {
                    DisposeVoiceAdapter();
                    PurrVoiceService purrVoice = new PurrVoiceService(
                        voiceSettings,
                        _eventBus,
                        _registeredPurrVoiceDriver);
                    purrVoice.ImportPreferencesFrom(previousVoice);
                    _voiceChat = purrVoice;
                    return;
                }
#endif

                if (voiceSettings.ProviderMode == VoiceProviderMode.UniVoicePurrNet ||
                    voiceSettings.ProviderMode == VoiceProviderMode.NativePurrNet)
                {
                    DisposeVoiceAdapter();
                    _voiceTransportBridge = GetComponent<PurrNetVoiceTransportBridge>() ??
                                            gameObject.AddComponent<PurrNetVoiceTransportBridge>();

                    PurrNetVoiceService purrNetVoice = new PurrNetVoiceService(
                        voiceSettings,
                        _eventBus,
                        _voiceTransportBridge);
                    purrNetVoice.ImportPreferencesFrom(previousVoice);
                    _voiceChat = purrNetVoice;
                    return;
                }
            }
#endif

            DisposeVoiceAdapter();

            NullVoiceChatService nullVoice = new NullVoiceChatService();
            nullVoice.ImportPreferencesFrom(previousVoice);
            _voiceChat = nullVoice;
            _eventBus.PublishVoiceAvailability(false);
        }

        private void HandleTransportTicketReceived(TransportHandoverTicket ticket)
        {
            _eventBus.PublishTransportHandover(ticket);
        }

        private bool EnsureInitialized()
        {
            if (_isInitialized && _activeProfile != null)
            {
                return true;
            }

            if (_activeProfile != null)
            {
                Initialize(_activeProfile);
                return _isInitialized;
            }

            if (_offlineProfile != null)
            {
                Initialize(_offlineProfile);
                return _isInitialized;
            }

            return false;
        }

        private SessionStartResult SucceedAndNotify(SessionStartResult result)
        {
            _activeJoinCode = result.JoinCode;
            _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Connected);
            _eventBus.PublishSessionStarted(result);
            _onMatchJoined?.Invoke(result.JoinCode);
            return result;
        }

        private SessionStartResult FailAndNotify(string errorMessage)
        {
            SessionStartResult failed = SessionStartResult.Fail(errorMessage);
            _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Disconnected);
            _eventBus.PublishSessionStarted(failed);
            _onMatchFailed?.Invoke(errorMessage);
            Debug.LogWarning($"[OnlineFacade] Operación fallida: {errorMessage}");
            return failed;
        }

        private void DisposeControlPlaneAdapters()
        {
            if (_roomDirectory != null)
            {
                _roomDirectory.OnTransportTicketReceived -= HandleTransportTicketReceived;
                if (_roomDirectory is IDisposable disposableRoom)
                {
                    disposableRoom.Dispose();
                }
            }

            if (_socialPresence is IDisposable disposableSocial)
            {
                disposableSocial.Dispose();
            }
        }

        private void DisposeVoiceAdapter()
        {
            if (_voiceChat == null)
            {
                return;
            }

            _voiceChat.ReleaseLocalCapture();
            if (_voiceChat is IDisposable disposableVoice)
            {
                disposableVoice.Dispose();
            }
        }

        private void DisposeDataPlaneOnly()
        {
            _voiceChat?.ReleaseLocalCapture();

#if ONLINE_USE_PURRNET
            _purrSessionController?.ShutdownCleanly();
#endif
        }

        private void DisposeAdapters()
        {
            DisposeControlPlaneAdapters();
            DisposeVoiceAdapter();
            DisposeDataPlaneOnly();

#if ONLINE_USE_SPACETIMEDB
            _spacetimeRunner?.Disconnect();
#endif
        }
        #endregion

        #region Pruebas
#if UNITY_EDITOR
        /// <summary>Prueba rápida desde el Inspector para levantar una sala privada.</summary>
        [ContextMenu("Prueba_HostPrivateRoom")]
        private async void Prueba_HostPrivateRoom()
        {
            SessionStartResult result = await HostPrivateRoomAsync("Sala QA Editor", 4);
            Debug.Log($"[OnlineFacade][Prueba_HostPrivateRoom] Success={result.Success} | Code={result.JoinCode} | Error={result.ErrorMessage}");
        }

        /// <summary>Prueba rápida desde el Inspector para arrancar Singleplayer local.</summary>
        [ContextMenu("Prueba_StartSingleplayer")]
        private async void Prueba_StartSingleplayer()
        {
            SessionStartResult result = await StartSingleplayerAsync("02_Gameplay_Sandbox");
            Debug.Log($"[OnlineFacade][Prueba_StartSingleplayer] Success={result.Success} | Code={result.JoinCode}");
        }

        /// <summary>Prueba rápida desde el Inspector para abandonar la sesión activa.</summary>
        [ContextMenu("Prueba_LeaveMatch")]
        private async void Prueba_LeaveMatch()
        {
            await LeaveCurrentSessionAsync("01_MainMenu");
            Debug.Log("[OnlineFacade][Prueba_LeaveMatch] Sesión finalizada.");
        }
#endif
        #endregion
    }
}
