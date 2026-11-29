using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Transports
{
    /// <summary>
    /// Coordinador multi-transporte para crossplay simultáneo (ej. Steam PC + WebGL sobre UnityMPS wss).
    /// Base estructural lista para extender con CompositeTransport de PurrNet en Fase 3.
    /// </summary>
    public sealed class CompositeRelayCoordinator : ISessionTransportProvider
    {
        #region Referencias
        private readonly IReadOnlyList<ISessionTransportProvider> _providers;
        #endregion

        #region Inicio
        /// <summary>
        /// Crea un coordinador compuesto a partir de múltiples proveedores de transporte.
        /// </summary>
        public CompositeRelayCoordinator(IReadOnlyList<ISessionTransportProvider> providers)
        {
            _providers = providers ?? System.Array.Empty<ISessionTransportProvider>();
        }
        #endregion

        #region Logica
        /// <inheritdoc />
        public OnlineTransportMode Mode => OnlineTransportMode.Composite;

        /// <inheritdoc />
        public Task<SessionStartResult> HostAsync(
            int maxPlayers,
            string roomName,
            CancellationToken cancellationToken = default)
        {
            // TODO (Fase 3): Orquestar CompositeTransport de PurrNet para aceptar clientes multi-tienda.
            return Task.FromResult(SessionStartResult.Fail("CompositeRelayCoordinator pendiente de implementación en Fase 3."));
        }

        /// <inheritdoc />
        public Task<SessionStartResult> JoinAsync(string ticketOrCode, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(SessionStartResult.Fail("CompositeRelayCoordinator pendiente de implementación en Fase 3."));
        }

        /// <inheritdoc />
        public async Task LeaveAsync()
        {
            for (int i = 0; i < _providers.Count; i++)
            {
                await _providers[i].LeaveAsync();
            }
        }
        #endregion
    }
}
