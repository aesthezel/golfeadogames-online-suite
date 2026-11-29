using System;

namespace GolfeadoGames.Online.Abstractions.Models
{
    /// <summary>
    /// Proyección agnóstica de un miembro de sala para UI de lobby y mapeo con RosterModule.
    /// </summary>
    [Serializable]
    public readonly struct LobbyMemberDTO
    {
        public string Identity { get; }
        public string DisplayName { get; }
        public byte SlotIndex { get; }
        public LobbyRole Role { get; }
        public bool IsReady { get; }

        /// <summary>
        /// Crea una instancia inmutable con el estado de un miembro en sala.
        /// </summary>
        public LobbyMemberDTO(string identity, string displayName, byte slotIndex, LobbyRole role, bool isReady)
        {
            Identity = identity ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            SlotIndex = slotIndex;
            Role = role;
            IsReady = isReady;
        }
    }
}
