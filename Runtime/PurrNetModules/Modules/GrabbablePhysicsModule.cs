using System;
using PurrNet;

namespace GolfeadoGames.Online.PurrNet.Modules
{
    /// <summary>
    /// Estrato B (NetworkModule reutilizable para Friend Slop): gestiona la posesión autoritativa
    /// de props físicos agarrables (cajas, botín, herramientas pesadas) bajo NetworkRules: Server Auth.
    /// El Estrato C (NetworkBehaviour en el prefab) aplica físicas en servidor y Smoke &amp; Mirrors en cliente dueño.
    /// </summary>
    [Serializable]
    public sealed class GrabbablePhysicsModule : NetworkModule
    {
        #region Estados
        /// <summary>Indica si el objeto está actualmente sujetado por algún jugador.</summary>
        public readonly SyncVar<bool> IsGrabbed = new SyncVar<bool>(false);

        /// <summary>PlayerID del jugador que sostiene actualmente el objeto cuando IsGrabbed es true.</summary>
        public readonly SyncVar<PlayerID> HolderPlayerId = new SyncVar<PlayerID>();
        #endregion

        #region Logica
        /// <summary>
        /// Intenta asignar el agarre en el servidor autoritativo evitando doble posesión simultánea.
        /// </summary>
        public bool TryGrabServer(PlayerID requester)
        {
            if (!isServer || IsGrabbed.value)
            {
                return false;
            }

            // Debug.Log($"[GrabbablePhysicsModule] Objeto agarrado por {requester}");
            HolderPlayerId.value = requester;
            IsGrabbed.value = true;
            return true;
        }

        /// <summary>
        /// Libera el objeto en el servidor si el solicitante es el poseedor actual (o forzado por desconexión).
        /// </summary>
        public bool TryReleaseServer(PlayerID requester, bool forceRelease = false)
        {
            if (!isServer || !IsGrabbed.value)
            {
                return false;
            }

            if (!forceRelease && HolderPlayerId.value != requester)
            {
                return false;
            }

            // Debug.Log($"[GrabbablePhysicsModule] Objeto soltado por {requester} (Force: {forceRelease})");
            IsGrabbed.value = false;
            HolderPlayerId.value = default;
            return true;
        }
        #endregion
    }
}
