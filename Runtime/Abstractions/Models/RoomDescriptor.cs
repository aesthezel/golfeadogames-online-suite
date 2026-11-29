using System;

namespace GolfeadoGames.Online.Abstractions.Models
{
    /// <summary>
    /// Metadatos públicos de una sala visibles en el buscador.
    /// Por seguridad nunca incluye secretos de Relay ni direcciones IP privadas.
    /// </summary>
    [Serializable]
    public readonly struct RoomDescriptor
    {
        public ulong RoomId { get; }
        public string RoomCode { get; }
        public string DisplayName { get; }
        public string Region { get; }
        public string AppVersion { get; }
        public string GameModeId { get; }
        public byte CurrentPlayers { get; }
        public byte MaxPlayers { get; }
        public bool IsPrivate { get; }
        public bool AllowLateJoin { get; }
        public RoomState State { get; }

        /// <summary>
        /// Crea una instancia inmutable con los metadatos públicos de una sala.
        /// </summary>
        public RoomDescriptor(
            ulong roomId,
            string roomCode,
            string displayName,
            string region,
            string appVersion,
            string gameModeId,
            byte currentPlayers,
            byte maxPlayers,
            bool isPrivate,
            bool allowLateJoin,
            RoomState state)
        {
            RoomId = roomId;
            RoomCode = roomCode ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Region = region ?? string.Empty;
            AppVersion = appVersion ?? string.Empty;
            GameModeId = gameModeId ?? string.Empty;
            CurrentPlayers = currentPlayers;
            MaxPlayers = maxPlayers;
            IsPrivate = isPrivate;
            AllowLateJoin = allowLateJoin;
            State = state;
        }
    }
}
