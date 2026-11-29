using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Abstractions.Contracts
{
    /// <summary>
    /// Puerto del grafo social canónico y presencia en tiempo real de amigos.
    /// </summary>
    public interface ISocialPresenceService
    {
        /// <summary>Se dispara cuando cambia el estado de presencia o relación de algún amigo.</summary>
        event Action OnFriendsPresenceChanged;

        /// <summary>Devuelve la lista en caché de amigos aceptados y su presencia actual.</summary>
        IReadOnlyList<FriendPresenceDTO> GetFriendsPresence();

        /// <summary>Envía una solicitud de amistad al usuario indicado.</summary>
        Task SendFriendRequestAsync(string targetIdentity, CancellationToken cancellationToken = default);

        /// <summary>Acepta una solicitud de amistad pendiente.</summary>
        Task AcceptFriendRequestAsync(string requesterIdentity, CancellationToken cancellationToken = default);

        /// <summary>Bloquea al usuario indicado e impide interacciones futuras.</summary>
        Task BlockUserAsync(string targetIdentity, CancellationToken cancellationToken = default);
    }
}
