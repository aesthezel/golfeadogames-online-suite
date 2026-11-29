using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Bootstrap.NullProviders
{
    /// <summary>
    /// Implementación nula de ISocialPresenceService para modos sin backend social (OfflineLocal / P2PLightweight).
    /// </summary>
    public sealed class NullSocialPresenceService : ISocialPresenceService
    {
        #region Eventos
        /// <inheritdoc />
        public event Action OnFriendsPresenceChanged;
        #endregion

        #region Logica
        /// <inheritdoc />
        public IReadOnlyList<FriendPresenceDTO> GetFriendsPresence() => Array.Empty<FriendPresenceDTO>();

        /// <inheritdoc />
        public Task SendFriendRequestAsync(string targetIdentity, CancellationToken cancellationToken = default)
        {
            OnFriendsPresenceChanged?.Invoke();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task AcceptFriendRequestAsync(string requesterIdentity, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task BlockUserAsync(string targetIdentity, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
        #endregion
    }
}
