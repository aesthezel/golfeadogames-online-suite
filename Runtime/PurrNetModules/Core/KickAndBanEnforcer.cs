using GolfeadoGames.Online.Abstractions.Events;
using PurrNet;
using PurrNet.Modules;

namespace GolfeadoGames.Online.PurrNet.Core
{
    /// <summary>
    /// Aplica expulsiones autoritativas en PurrNet sincronizadas con la tabla lobby_ban de SpacetimeDB.
    /// </summary>
    public sealed class KickAndBanEnforcer
    {
        #region Referencias
        private readonly NetworkManager _networkManager;
        private readonly OnlineEventBus _eventBus;
        #endregion

        #region Inicio
        /// <summary>
        /// Inicializa el ejecutor de expulsiones para la instancia activa de NetworkManager.
        /// </summary>
        public KickAndBanEnforcer(NetworkManager networkManager, OnlineEventBus eventBus = null)
        {
            _networkManager = networkManager;
            _eventBus = eventBus;
        }
        #endregion

        #region Logica
        /// <summary>
        /// Expulsa inmediatamente a un jugador de la sesión PurrNet si esta instancia es servidor autoritativo.
        /// </summary>
        public bool EnforceKick(PlayerID targetPlayerId, string identityLabel = "", string reason = "Expulsado por el Host")
        {
            // Debug.Log($"[KickAndBanEnforcer] Entrando a EnforceKick | PlayerID: {targetPlayerId}");

            if (_networkManager == null || !_networkManager.isServer)
            {
                return false;
            }

            if (_networkManager.TryGetModule<PlayersManager>(asServer: true, out PlayersManager playersManager))
            {
                playersManager.KickPlayer(targetPlayerId);
                _eventBus?.PublishPlayerKickedOrBanned(identityLabel, reason);
                return true;
            }

            return false;
        }
        #endregion
    }
}
