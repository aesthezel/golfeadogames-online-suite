#if ONLINE_USE_STEAM
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Transports
{
    /// <summary>
    /// Adaptador condicional para SteamTransport (Steamworks.NET).
    /// Compila únicamente cuando com.rlabrecque.steamworks.net está instalado.
    /// Debe configurar peerToPeer = true, dedicatedServer = false y address = hostSteamId.
    /// </summary>
    public sealed class SteamRelayProvider : ISessionTransportProvider
    {
        #region Logica
        /// <inheritdoc />
        public OnlineTransportMode Mode => OnlineTransportMode.Steam;

        /// <inheritdoc />
        public Task<SessionStartResult> HostAsync(
            int maxPlayers,
            string roomName,
            CancellationToken cancellationToken = default)
        {
            // TODO (Fase 3): Configurar SteamTransport (peerToPeer = true, dedicatedServer = false).
            return Task.FromResult(SessionStartResult.Fail("SteamRelayProvider pendiente de implementación en Fase 3."));
        }

        /// <inheritdoc />
        public Task<SessionStartResult> JoinAsync(string ticketOrCode, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(SessionStartResult.Fail("SteamRelayProvider pendiente de implementación en Fase 3."));
        }

        /// <inheritdoc />
        public Task LeaveAsync() => Task.CompletedTask;
        #endregion
    }
}
#endif
