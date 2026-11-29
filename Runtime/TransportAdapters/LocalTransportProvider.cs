using System;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

namespace GolfeadoGames.Online.Transports
{
    /// <summary>
    /// Proveedor de transporte local en memoria basado en LocalTransport de PurrNet.
    /// Permite ejecutar Single Player, tutoriales y pruebas automatizadas sin ramas if (isOffline) en el gameplay.
    /// </summary>
    public sealed class LocalTransportProvider : ISessionTransportProvider
    {
        #region Referencias
        private readonly NetworkManager _networkManager;
        private readonly LocalTransport _localTransport;
        #endregion

        #region Configuracion
        private const string LocalSessionCode = "LOCAL";
        private const int ConnectionTimeoutMs = 5000;
        #endregion

        #region Inicio
        /// <summary>
        /// Inicializa el proveedor local reutilizando o añadiendo un componente LocalTransport al NetworkManager.
        /// </summary>
        public LocalTransportProvider(NetworkManager networkManager, LocalTransport localTransport = null)
        {
            _networkManager = networkManager ?? throw new ArgumentNullException(nameof(networkManager));
            _localTransport = localTransport != null
                ? localTransport
                : _networkManager.GetComponent<LocalTransport>() ?? _networkManager.gameObject.AddComponent<LocalTransport>();
        }
        #endregion

        #region Logica
        /// <inheritdoc />
        public OnlineTransportMode Mode => OnlineTransportMode.Local;

        /// <inheritdoc />
        public async Task<SessionStartResult> HostAsync(
            int maxPlayers,
            string roomName,
            CancellationToken cancellationToken = default)
        {
            // Debug.Log($"[LocalTransportProvider] Entrando a HostAsync | Room: {roomName}");

            await StopActiveSessionAsync();

            _networkManager.transport = _localTransport;

            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();

            void HandleClientState(ConnectionState state)
            {
                if (state == ConnectionState.Connected)
                {
                    tcs.TrySetResult(true);
                }
                else if (state == ConnectionState.Disconnected)
                {
                    tcs.TrySetResult(false);
                }
            }

            _networkManager.onClientConnectionState += HandleClientState;
            try
            {
                _networkManager.StartHost();

                if (_networkManager.isHost)
                {
                    return SessionStartResult.Ok(LocalSessionCode);
                }

                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(ConnectionTimeoutMs);

                using (timeoutCts.Token.Register(() => tcs.TrySetCanceled()))
                {
                    bool connected = await tcs.Task;
                    return connected
                        ? SessionStartResult.Ok(LocalSessionCode)
                        : SessionStartResult.Fail("No se pudo iniciar la sesión en LocalTransport.");
                }
            }
            catch (OperationCanceledException)
            {
                return SessionStartResult.Fail("Tiempo de espera agotado al iniciar LocalTransport.");
            }
            finally
            {
                _networkManager.onClientConnectionState -= HandleClientState;
            }
        }

        /// <inheritdoc />
        public Task<SessionStartResult> JoinAsync(string ticketOrCode, CancellationToken cancellationToken = default)
        {
            // En modo LocalTransport solo existe un Host local en memoria; unirse redirige a error explícito.
            return Task.FromResult(SessionStartResult.Fail("LocalTransport no admite clientes remotos. Usa PurrRelay o un transporte online."));
        }

        /// <inheritdoc />
        public async Task LeaveAsync()
        {
            // Debug.Log("[LocalTransportProvider] Entrando a LeaveAsync");
            await StopActiveSessionAsync();
        }

        /// <summary>
        /// Detiene limpiamente cualquier instancia de servidor o cliente antes de cambiar de transporte.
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
        #endregion
    }
}
