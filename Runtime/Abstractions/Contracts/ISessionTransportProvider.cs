using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Abstractions.Contracts
{
    /// <summary>
    /// Puerto del Plano de Datos en Tiempo Real.
    /// Encapsula la reserva de Relay y el arranque/parada del transporte subyacente (PurrNet).
    /// </summary>
    public interface ISessionTransportProvider
    {
        /// <summary>Modo de transporte que implementa este proveedor.</summary>
        OnlineTransportMode Mode { get; }

        /// <summary>
        /// Abre una sesión como Host y devuelve el código o ticket necesario para que otros clientes se unan.
        /// </summary>
        Task<SessionStartResult> HostAsync(int maxPlayers, string roomName, CancellationToken cancellationToken = default);

        /// <summary>
        /// Conecta como Cliente utilizando un código o ticket de Relay emitido por el Host.
        /// </summary>
        Task<SessionStartResult> JoinAsync(string ticketOrCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Detiene limpiamente el transporte activo (Host o Cliente) y libera recursos de red.
        /// </summary>
        Task LeaveAsync();
    }
}
