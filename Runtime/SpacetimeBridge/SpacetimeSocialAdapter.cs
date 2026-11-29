using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Spacetime
{
    /// <summary>
    /// Adaptador reutilizable de ISocialPresenceService respaldado por ISpacetimeCoreDriver.
    /// </summary>
    public sealed class SpacetimeSocialAdapter : ISocialPresenceService, IDisposable
    {
        #region Referencias
        private readonly ISpacetimeCoreDriver _driver;
        #endregion

        #region Eventos
        /// <inheritdoc />
        public event Action OnFriendsPresenceChanged;
        #endregion

        #region Inicio
        /// <summary>
        /// Inicializa el adaptador social escuchando cambios de presencia desde el driver inyectado.
        /// </summary>
        public SpacetimeSocialAdapter(ISpacetimeCoreDriver driver)
        {
            _driver = driver ?? throw new ArgumentNullException(nameof(driver));
            _driver.OnFriendsPresenceUpdated += HandleFriendsPresenceUpdated;
        }
        #endregion

        #region Logica
        /// <inheritdoc />
        public IReadOnlyList<FriendPresenceDTO> GetFriendsPresence()
        {
            return _driver.GetFriendsPresenceSnapshot()
                .OrderByDescending(friend => friend.Status)
                .ThenBy(friend => friend.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <inheritdoc />
        public Task SendFriendRequestAsync(string targetIdentity, CancellationToken cancellationToken = default)
        {
            _driver.CallSendFriendRequest(targetIdentity);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task AcceptFriendRequestAsync(string requesterIdentity, CancellationToken cancellationToken = default)
        {
            _driver.CallAcceptFriendRequest(requesterIdentity);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task BlockUserAsync(string targetIdentity, CancellationToken cancellationToken = default)
        {
            _driver.CallBlockUser(targetIdentity);
            return Task.CompletedTask;
        }

        /// <summary>Libera las suscripciones del driver al destruir el servicio.</summary>
        public void Dispose()
        {
            _driver.OnFriendsPresenceUpdated -= HandleFriendsPresenceUpdated;
        }

        private void HandleFriendsPresenceUpdated() => OnFriendsPresenceChanged?.Invoke();
        #endregion
    }
}
