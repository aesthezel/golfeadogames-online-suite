using GolfeadoGames.Online.Abstractions.Events;
using GolfeadoGames.Online.Abstractions.Models;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Core
{
    /// <summary>
    /// Controlador de ciclo de vida y diagnóstico del NetworkManager de PurrNet.
    /// Traduce estados nativos de conexión al OnlineEventBus y expone configuración de QA de red.
    /// </summary>
    public sealed class PurrSessionController : MonoBehaviour
    {
        #region Referencias
        [Header("Referencias de Red")]
        [Tooltip("Instancia de NetworkManager gestionada por el controlador. Si se omite, se busca en este GameObject o en escena.")]
        [SerializeField] private NetworkManager _networkManager;
        #endregion

        #region Estados
        [Header("Estados (NO TOCAR - AUTO)")]
        [Tooltip("Indica si la sesión actual está operando como servidor autoritativo.")]
        [SerializeField] private bool _isServerActive;

        [Tooltip("Indica si el cliente local está conectado a una sesión.")]
        [SerializeField] private bool _isClientActive;

        private OnlineEventBus _eventBus;
        #endregion

        #region Propiedades
        /// <summary>Referencia resuelta al NetworkManager activo.</summary>
        public NetworkManager NetworkManager => _networkManager;

        /// <summary>Indica si existe una sesión activa (Host, Servidor o Cliente).</summary>
        public bool IsSessionActive => _networkManager != null && !_networkManager.isOffline;
        #endregion

        #region Inicio
        private void Awake()
        {
            ResolveNetworkManager();
        }

        private void OnEnable()
        {
            ResolveNetworkManager();
            SubscribeNetworkEvents();
        }

        private void OnDisable()
        {
            UnsubscribeNetworkEvents();
        }
        #endregion

        #region Logica
        /// <summary>
        /// Inyecta el bus de eventos global para propagar transiciones de PurrNet sin acoplamiento.
        /// </summary>
        public void BindEventBus(OnlineEventBus eventBus)
        {
            _eventBus = eventBus;
        }

        /// <summary>
        /// Detiene de forma ordenada tanto el cliente como el servidor de PurrNet si están activos.
        /// </summary>
        public void ShutdownCleanly()
        {
            // Debug.Log("[PurrSessionController] Entrando a ShutdownCleanly");

            if (_networkManager == null)
            {
                return;
            }

            if (_networkManager.isClient)
            {
                _networkManager.StopClient();
            }

            if (_networkManager.isServer)
            {
                _networkManager.StopServer();
            }

            _isClientActive = false;
            _isServerActive = false;
        }

        /// <summary>
        /// Dispara la carga de escena sincronizada mediante el Scene Management de PurrNet (solo servidor/Host).
        /// </summary>
        public bool LoadSceneSynchronized(string sceneName)
        {
            if (_networkManager == null || !_networkManager.isServer || string.IsNullOrWhiteSpace(sceneName))
            {
                return false;
            }

            if (_networkManager.sceneModule == null)
            {
                return false;
            }

            // Debug.Log($"[PurrSessionController] Cargando escena sincronizada PurrNet: {sceneName}");
            _networkManager.sceneModule.LoadSceneAsync(sceneName, UnityEngine.SceneManagement.LoadSceneMode.Single);
            return true;
        }

        /// <summary>
        /// Aplica parámetros de simulación de red (latencia y pérdida de paquetes) al PurrTransport activo.
        /// </summary>
        public static bool ApplyNetworkSimulation(
            bool enableLatency,
            int minLatencyMs,
            int maxLatencyMs,
            bool enablePacketLoss,
            int packetLossPercent)
        {
            PurrTransport purrTransport = FindAnyObjectByType<PurrTransport>();
            if (purrTransport == null)
            {
                return false;
            }

            NetworkSimulation sim = purrTransport.networkSimulation;
            sim.simulateLatency = enableLatency;
            sim.minLatency = Mathf.Max(0, minLatencyMs);
            sim.maxLatency = Mathf.Max(sim.minLatency, maxLatencyMs);
            sim.simulatePacketLoss = enablePacketLoss;
            sim.packetLossChance = Mathf.Clamp(packetLossPercent, 1, 100);
            purrTransport.networkSimulation = sim;
            return true;
        }

        /// <summary>
        /// Indica si existe un NetworkManager en escena con un proveedor de prefabs o listo para operar.
        /// </summary>
        public static bool HasNetworkManagerInScene(out bool hasPurrTransport)
        {
            NetworkManager manager = FindAnyObjectByType<NetworkManager>();
            hasPurrTransport = manager != null && manager.GetComponent<PurrTransport>() != null;
            return manager != null;
        }

        private void ResolveNetworkManager()
        {
            if (_networkManager == null)
            {
                _networkManager = GetComponent<NetworkManager>();
            }

            if (_networkManager == null)
            {
                _networkManager = FindAnyObjectByType<NetworkManager>();
            }
        }

        private void SubscribeNetworkEvents()
        {
            if (_networkManager == null)
            {
                return;
            }

            _networkManager.onServerConnectionState += HandleServerConnectionState;
            _networkManager.onClientConnectionState += HandleClientConnectionState;
        }

        private void UnsubscribeNetworkEvents()
        {
            if (_networkManager == null)
            {
                return;
            }

            _networkManager.onServerConnectionState -= HandleServerConnectionState;
            _networkManager.onClientConnectionState -= HandleClientConnectionState;
        }

        private void HandleServerConnectionState(ConnectionState state)
        {
            // Debug.Log($"[PurrSessionController] ServerState: {state}");
            _isServerActive = state == ConnectionState.Connected;
        }

        private void HandleClientConnectionState(ConnectionState state)
        {
            // Debug.Log($"[PurrSessionController] ClientState: {state}");
            _isClientActive = state == ConnectionState.Connected;

            if (_eventBus == null)
            {
                return;
            }

            switch (state)
            {
                case ConnectionState.Connecting:
                    _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Connecting);
                    break;
                case ConnectionState.Connected:
                    _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Connected);
                    break;
                case ConnectionState.Disconnecting:
                    _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Disconnecting);
                    break;
                case ConnectionState.Disconnected:
                    _eventBus.PublishConnectionPhase(OnlineConnectionPhase.Disconnected);
                    break;
            }
        }
        #endregion
    }
}
