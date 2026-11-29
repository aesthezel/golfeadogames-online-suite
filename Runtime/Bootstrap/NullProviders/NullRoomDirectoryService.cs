using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Bootstrap.NullProviders
{
    /// <summary>
    /// Implementación nula de IRoomDirectoryService inyectada automáticamente en modos
    /// P2PLightweight y OfflineLocal para evitar comprobaciones de null en la UI.
    /// </summary>
    public sealed class NullRoomDirectoryService : IRoomDirectoryService
    {
        #region Eventos
        /// <inheritdoc />
        public event Action<RoomDescriptor?> OnMyRoomChanged;

        /// <inheritdoc />
        public event Action<IReadOnlyList<LobbyMemberDTO>> OnMyLobbyMembersChanged;

        /// <inheritdoc />
        public event Action<TransportHandoverTicket> OnTransportTicketReceived;

        /// <inheritdoc />
        public event Action OnOpenRoomsUpdated;
        #endregion

        #region Estados
        private RoomDescriptor? _currentRoom;
        private TransportHandoverTicket? _currentTicket;
        private string _displayName = "Jugador Local";
        private bool _isReady = true;
        private bool _isHost = true;
        #endregion

        #region Propiedades
        /// <inheritdoc />
        public string LocalIdentity => "local-player";

        /// <inheritdoc />
        public bool IsLocalPlayerHost => _isHost;

        /// <inheritdoc />
        public RoomDescriptor? CurrentRoom => _currentRoom;

        /// <inheritdoc />
        public TransportHandoverTicket? CurrentTransportTicket => _currentTicket;
        #endregion

        #region Logica
        /// <inheritdoc />
        public Task SetProfileAsync(string displayName, ushort avatarId = 0, CancellationToken cancellationToken = default)
        {
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                _displayName = displayName.Trim();
            }

            if (_currentRoom.HasValue)
            {
                OnMyLobbyMembersChanged?.Invoke(GetCurrentLobbyMembers());
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<RoomDescriptor?> CreateRoomAsync(
            string displayName,
            string region,
            string appVersion,
            string gameModeId,
            byte maxPlayers,
            bool isPrivate,
            bool allowLateJoin,
            CancellationToken cancellationToken = default)
        {
            _isHost = true;
            _isReady = true;
            _currentRoom = new RoomDescriptor(
                roomId: 1,
                roomCode: string.Empty,
                displayName: string.IsNullOrWhiteSpace(displayName) ? "Local Room" : displayName,
                region: region,
                appVersion: appVersion,
                gameModeId: gameModeId,
                currentPlayers: 1,
                maxPlayers: maxPlayers,
                isPrivate: isPrivate,
                allowLateJoin: allowLateJoin,
                state: RoomState.Waiting);

            OnMyRoomChanged?.Invoke(_currentRoom);
            OnMyLobbyMembersChanged?.Invoke(GetCurrentLobbyMembers());
            OnOpenRoomsUpdated?.Invoke();
            return Task.FromResult(_currentRoom);
        }

        /// <inheritdoc />
        public Task<bool> JoinRoomByCodeAsync(
            string roomCode,
            string appVersion = "",
            CancellationToken cancellationToken = default)
        {
            _isHost = false;
            _isReady = false;
            _currentRoom = new RoomDescriptor(
                roomId: 1,
                roomCode: roomCode?.Trim().ToUpperInvariant() ?? string.Empty,
                displayName: "Sala P2P",
                region: "local",
                appVersion: appVersion,
                gameModeId: "friend_slop_coop",
                currentPlayers: 2,
                maxPlayers: 4,
                isPrivate: true,
                allowLateJoin: true,
                state: RoomState.Waiting);

            OnMyRoomChanged?.Invoke(_currentRoom);
            OnMyLobbyMembersChanged?.Invoke(GetCurrentLobbyMembers());
            return Task.FromResult(true);
        }

        /// <inheritdoc />
        public Task LeaveRoomAsync(CancellationToken cancellationToken = default)
        {
            _currentRoom = null;
            _currentTicket = null;
            OnMyRoomChanged?.Invoke(null);
            OnMyLobbyMembersChanged?.Invoke(Array.Empty<LobbyMemberDTO>());
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task SetReadyAsync(bool isReady, CancellationToken cancellationToken = default)
        {
            _isReady = isReady;
            OnMyLobbyMembersChanged?.Invoke(GetCurrentLobbyMembers());
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task StartMatchAsync(CancellationToken cancellationToken = default)
        {
            if (_currentRoom.HasValue)
            {
                RoomDescriptor r = _currentRoom.Value;
                _currentRoom = new RoomDescriptor(
                    r.RoomId, r.RoomCode, r.DisplayName, r.Region, r.AppVersion,
                    r.GameModeId, r.CurrentPlayers, r.MaxPlayers, r.IsPrivate, r.AllowLateJoin, RoomState.InGame);
                OnMyRoomChanged?.Invoke(_currentRoom);
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task PublishTransportTicketAsync(TransportHandoverTicket ticket, CancellationToken cancellationToken = default)
        {
            _currentTicket = ticket;

            if (_currentRoom.HasValue && string.IsNullOrEmpty(_currentRoom.Value.RoomCode))
            {
                RoomDescriptor r = _currentRoom.Value;
                _currentRoom = new RoomDescriptor(
                    r.RoomId, ticket.RelayJoinCode, r.DisplayName, r.Region, r.AppVersion,
                    r.GameModeId, r.CurrentPlayers, r.MaxPlayers, r.IsPrivate, r.AllowLateJoin, r.State);
                OnMyRoomChanged?.Invoke(_currentRoom);
            }

            OnTransportTicketReceived?.Invoke(ticket);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public IReadOnlyList<RoomDescriptor> GetCachedOpenRooms() => Array.Empty<RoomDescriptor>();

        /// <inheritdoc />
        public IReadOnlyList<LobbyMemberDTO> GetCurrentLobbyMembers()
        {
            if (!_currentRoom.HasValue)
            {
                return Array.Empty<LobbyMemberDTO>();
            }

            return new[]
            {
                new LobbyMemberDTO(
                    LocalIdentity,
                    _displayName,
                    slotIndex: 0,
                    role: _isHost ? LobbyRole.Host : LobbyRole.Member,
                    isReady: _isReady)
            };
        }
        #endregion
    }
}
