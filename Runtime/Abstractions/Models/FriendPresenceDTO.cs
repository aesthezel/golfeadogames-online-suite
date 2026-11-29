using System;

namespace GolfeadoGames.Online.Abstractions.Models
{
    /// <summary>
    /// Estado de presencia de un amigo sin acoplarse a tipos autogenerados del backend.
    /// </summary>
    [Serializable]
    public readonly struct FriendPresenceDTO
    {
        public string Identity { get; }
        public string DisplayName { get; }
        public ushort AvatarId { get; }
        public PresenceStatus Status { get; }
        public ulong? CurrentLobbyId { get; }

        /// <summary>
        /// Crea una instantánea de presencia social de un amigo.
        /// </summary>
        public FriendPresenceDTO(
            string identity,
            string displayName,
            ushort avatarId,
            PresenceStatus status,
            ulong? currentLobbyId)
        {
            Identity = identity ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            AvatarId = avatarId;
            Status = status;
            CurrentLobbyId = currentLobbyId;
        }
    }
}
