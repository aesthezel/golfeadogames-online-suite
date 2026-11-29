#if ONLINE_USE_EOS
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Transports
{
    /// <summary>
    /// Adaptador condicional para Epic Online Services (EOSTransport).
    /// Compila únicamente cuando com.playeveryware.eos está instalado.
    /// Ideal para crossplay PC + consolas sin costos por CCU.
    /// </summary>
    public sealed class EOSRelayProvider : ISessionTransportProvider
    {
        #region Logica
        /// <inheritdoc />
        public OnlineTransportMode Mode => OnlineTransportMode.EOS;

        /// <inheritdoc />
        public Task<SessionStartResult> HostAsync(
            int maxPlayers,
            string roomName,
            CancellationToken cancellationToken = default)
        {
            // TODO (Fase 3): Integrar EOSTransport con PlayEveryWare EOS UPM.
            return Task.FromResult(SessionStartResult.Fail("EOSRelayProvider pendiente de implementación en Fase 3."));
        }

        /// <inheritdoc />
        public Task<SessionStartResult> JoinAsync(string ticketOrCode, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(SessionStartResult.Fail("EOSRelayProvider pendiente de implementación en Fase 3."));
        }

        /// <inheritdoc />
        public Task LeaveAsync() => Task.CompletedTask;
        #endregion
    }
}
#endif
