using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Events;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.PurrNet.Core
{
    /// <summary>
    /// Coordina la reconexión automática de clientes ante incrementos de TransportEpoch (Host Migration).
    /// Reacciona al ticket empujado por la vista privada my_lobby_transport de SpacetimeDB.
    /// </summary>
    public sealed class HostMigrationCoordinator
    {
        #region Referencias
        private readonly ISessionTransportProvider _transportProvider;
        private readonly OnlineEventBus _eventBus;
        #endregion

        #region Estados
        private uint _lastAppliedEpoch;
        #endregion

        #region Inicio
        /// <summary>
        /// Crea un coordinador de migración de Host vinculado al proveedor de transporte activo.
        /// </summary>
        public HostMigrationCoordinator(ISessionTransportProvider transportProvider, OnlineEventBus eventBus)
        {
            _transportProvider = transportProvider;
            _eventBus = eventBus;
        }
        #endregion

        #region Logica
        /// <summary>
        /// Evalúa un nuevo TransportHandoverTicket y reconecta el cliente si la época de transporte avanzó.
        /// </summary>
        public async Task<bool> HandleTicketUpdatedAsync(TransportHandoverTicket ticket, bool isLocalPlayerNewHost)
        {
            // Debug.Log($"[HostMigrationCoordinator] Ticket recibido | Epoch: {ticket.TransportEpoch} | Last: {_lastAppliedEpoch}");

            if (ticket.TransportEpoch <= _lastAppliedEpoch)
            {
                return false;
            }

            _lastAppliedEpoch = ticket.TransportEpoch;
            _eventBus?.PublishConnectionPhase(OnlineConnectionPhase.MigratingHost);
            _eventBus?.PublishTransportHandover(ticket);

            if (isLocalPlayerNewHost)
            {
                // El nuevo Host ya levantó el Relay antes de incrementar transport_epoch en SpacetimeDB.
                return true;
            }

            await _transportProvider.LeaveAsync();
            SessionStartResult result = await _transportProvider.JoinAsync(ticket.RelayJoinCode);
            _eventBus?.PublishSessionStarted(result);
            return result.Success;
        }

        /// <summary>
        /// Reinicia la época aplicada al abandonar la sala actual.
        /// </summary>
        public void ResetEpoch()
        {
            _lastAppliedEpoch = 0;
        }
        #endregion
    }
}
