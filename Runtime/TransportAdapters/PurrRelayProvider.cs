using System;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;
using PurrNet;
using PurrNet.Transports;

namespace GolfeadoGames.Online.Transports
{
    /// <summary>
    /// Proveedor de Relay basado en PurrTransport de PurrNet.
    /// Ideal para desarrollo, pruebas indie y Friend Slop cooperativo sin exponer IPs públicas.
    /// </summary>
    public sealed class PurrRelayProvider : ISessionTransportProvider
    {
        #region Referencias
        private readonly NetworkManager _networkManager;
        private readonly PurrTransport _purrTransport;
        #endregion

        #region Configuracion
        private readonly string _masterServerOverride;
        private readonly int _connectionTimeoutMs;
        private static readonly char[] RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789".ToCharArray();
        #endregion

        #region Inicio
        /// <summary>
        /// Inicializa el proveedor de PurrRelay reutilizando o añadiendo PurrTransport al NetworkManager.
        /// </summary>
        public PurrRelayProvider(
            NetworkManager networkManager,
            PurrTransport purrTransport = null,
            string masterServerOverride = null,
            int connectionTimeoutMs = 15000)
        {
            _networkManager = networkManager ?? throw new ArgumentNullException(nameof(networkManager));
            _purrTransport = purrTransport != null
                ? purrTransport
                : _networkManager.GetComponent<PurrTransport>() ?? _networkManager.gameObject.AddComponent<PurrTransport>();

            _masterServerOverride = masterServerOverride;
            _connectionTimeoutMs = connectionTimeoutMs > 0 ? connectionTimeoutMs : 15000;
        }
        #endregion

        #region Logica
        /// <inheritdoc />
        public OnlineTransportMode Mode => OnlineTransportMode.PurrRelay;

        /// <inheritdoc />
        public async Task<SessionStartResult> HostAsync(
            int maxPlayers,
            string roomName,
            CancellationToken cancellationToken = default)
        {
            // Debug.Log($"[PurrRelayProvider] Entrando a HostAsync | Room: {roomName} | MaxPlayers: {maxPlayers}");

            await StopActiveSessionAsync();
            ConfigureTransport(string.IsNullOrWhiteSpace(roomName) ? GenerateRoomCode(6) : roomName.Trim());

            string assignedRoom = _purrTransport.roomName;
            bool connected = await WaitForConnectionAsync(isHost: true, cancellationToken);

            return connected
                ? SessionStartResult.Ok(assignedRoom)
                : SessionStartResult.Fail($"No se pudo abrir la sala '{assignedRoom}' en PurrTransport.");
        }

        /// <inheritdoc />
        public async Task<SessionStartResult> JoinAsync(string ticketOrCode, CancellationToken cancellationToken = default)
        {
            // Debug.Log($"[PurrRelayProvider] Entrando a JoinAsync | Code: {ticketOrCode}");

            if (string.IsNullOrWhiteSpace(ticketOrCode))
            {
                return SessionStartResult.Fail("El código de sala de PurrRelay no puede estar vacío.");
            }

            await StopActiveSessionAsync();
            ConfigureTransport(ticketOrCode.Trim());

            bool connected = await WaitForConnectionAsync(isHost: false, cancellationToken);

            return connected
                ? SessionStartResult.Ok(_purrTransport.roomName)
                : SessionStartResult.Fail($"No se pudo conectar a la sala '{_purrTransport.roomName}' en PurrTransport.");
        }

        /// <inheritdoc />
        public async Task LeaveAsync()
        {
            // Debug.Log("[PurrRelayProvider] Entrando a LeaveAsync");
            await StopActiveSessionAsync();
        }

        /// <summary>
        /// Asigna el transporte y parámetros de sala antes de arrancar PurrNet.
        /// </summary>
        private void ConfigureTransport(string roomCode)
        {
            if (!string.IsNullOrWhiteSpace(_masterServerOverride))
            {
                _purrTransport.masterServer = _masterServerOverride.Trim();
            }

            _purrTransport.roomName = roomCode;
            _networkManager.transport = _purrTransport;
        }

        /// <summary>
        /// Espera de forma asíncrona la confirmación de conexión del servidor/cliente con timeout seguro.
        /// </summary>
        private async Task<bool> WaitForConnectionAsync(bool isHost, CancellationToken cancellationToken)
        {
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
            bool seenConnecting = false;

            void HandleState(ConnectionState state)
            {
                if (state == ConnectionState.Connecting)
                {
                    seenConnecting = true;
                }
                else if (state == ConnectionState.Connected)
                {
                    tcs.TrySetResult(true);
                }
                else if (state == ConnectionState.Disconnected && seenConnecting)
                {
                    tcs.TrySetResult(false);
                }
            }

            if (isHost)
            {
                _networkManager.onServerConnectionState += HandleState;
            }
            else
            {
                _networkManager.onClientConnectionState += HandleState;
            }

            try
            {
                if (isHost)
                {
                    _networkManager.StartHost();
                }
                else
                {
                    _networkManager.StartClient();
                }

                if ((isHost && _networkManager.isServer) || (!isHost && _networkManager.isClient))
                {
                    return true;
                }

                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(_connectionTimeoutMs);

                using (timeoutCts.Token.Register(() => tcs.TrySetResult(false)))
                {
                    return await tcs.Task;
                }
            }
            finally
            {
                if (isHost)
                {
                    _networkManager.onServerConnectionState -= HandleState;
                }
                else
                {
                    _networkManager.onClientConnectionState -= HandleState;
                }
            }
        }

        /// <summary>
        /// Detiene cualquier sesión activa previa en el NetworkManager.
        /// </summary>
        private Task StopActiveSessionAsync()
        {
            if (_networkManager.isClient)
            {
                _networkManager.StopClient();
            }

            if (_networkManager.isServer)
            {
                _networkManager.StopServer();
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Genera un código legible de sala sin caracteres ambiguos (0/O/1/I).
        /// </summary>
        private static string GenerateRoomCode(int length)
        {
            char[] buffer = new char[length];
            Guid seed = Guid.NewGuid();
            byte[] bytes = seed.ToByteArray();

            for (int i = 0; i < length; i++)
            {
                buffer[i] = RoomCodeAlphabet[bytes[i % bytes.Length] % RoomCodeAlphabet.Length];
            }

            return new string(buffer);
        }
        #endregion
    }
}
