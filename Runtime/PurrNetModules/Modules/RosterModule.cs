using System;
using PurrNet;

namespace GolfeadoGames.Online.PurrNet.Modules
{
    /// <summary>
    /// Estrato B (NetworkModule reutilizable): mantiene el mapeo bidireccional
    /// entre PlayerID (PurrNet en tiempo real) e Identity (SpacetimeDB en plano de control).
    /// </summary>
    [Serializable]
    public sealed class RosterModule : NetworkModule
    {
        #region Estados
        /// <summary>Mapa sincronizado de PlayerID de PurrNet hacia la identidad persistente del jugador.</summary>
        public readonly SyncDictionary<PlayerID, string> PlayerIdentities = new SyncDictionary<PlayerID, string>();
        #endregion

        #region Logica
        /// <summary>
        /// Registra o actualiza el vínculo de un jugador en el servidor autoritativo.
        /// </summary>
        public void RegisterPlayerServer(PlayerID playerId, string backendIdentity)
        {
            if (!isServer || string.IsNullOrWhiteSpace(backendIdentity))
            {
                return;
            }

            // Debug.Log($"[RosterModule] Registrando PlayerID {playerId} -> {backendIdentity}");
            PlayerIdentities[playerId] = backendIdentity;
        }

        /// <summary>
        /// Elimina el registro de un jugador al desconectarse en el servidor autoritativo.
        /// </summary>
        public void UnregisterPlayerServer(PlayerID playerId)
        {
            if (!isServer)
            {
                return;
            }

            PlayerIdentities.Remove(playerId);
        }

        /// <summary>
        /// Busca el PlayerID de PurrNet correspondiente a una identidad del backend (útil para KickAndBanEnforcer).
        /// </summary>
        public bool TryFindPlayerByIdentity(string backendIdentity, out PlayerID foundPlayerId)
        {
            foreach (var pair in PlayerIdentities)
            {
                if (string.Equals(pair.Value, backendIdentity, StringComparison.Ordinal))
                {
                    foundPlayerId = pair.Key;
                    return true;
                }
            }

            foundPlayerId = default;
            return false;
        }
        #endregion
    }
}
