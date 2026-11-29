#if ONLINE_USE_UNITY_MPS
using System;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Transports
{
    /// <summary>
    /// Adaptador condicional para Unity Multiplayer Services (UGS) + PurrnityTransport.
    /// Compila únicamente cuando com.unity.services.multiplayer está instalado.
    /// En WebGL debe forzar protocolo "wss" y UseWebSockets = true mediante SessionOptions.WithRelayNetwork().
    /// </summary>
    public sealed class UnityMPSRelayProvider : ISessionTransportProvider
    {
        #region Logica
        /// <inheritdoc />
        public OnlineTransportMode Mode => OnlineTransportMode.UnityMPS;

        /// <inheritdoc />
        public Task<SessionStartResult> HostAsync(
            int maxPlayers,
            string roomName,
            CancellationToken cancellationToken = default)
        {
            // TODO (Fase 3): UnityServices.InitializeAsync() + AuthenticationService.SignInAnonymouslyAsync()
            // + SessionOptions.WithRelayNetwork() (en #if UNITY_WEBGL forzar "wss" y UseWebSockets = true).
            return Task.FromResult(SessionStartResult.Fail("UnityMPSRelayProvider pendiente de implementación en Fase 3."));
        }

        /// <inheritdoc />
        public Task<SessionStartResult> JoinAsync(string ticketOrCode, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(SessionStartResult.Fail("UnityMPSRelayProvider pendiente de implementación en Fase 3."));
        }

        /// <inheritdoc />
        public Task LeaveAsync() => Task.CompletedTask;
        #endregion
    }
}
#endif
