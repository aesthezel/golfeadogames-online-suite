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
    /// Adaptador reutilizable de IRoomDirectoryService respaldado por ISpacetimeCoreDriver.
    /// Espera de forma reactiva las confirmaciones de vista (MyLobbyRoom) y ordena la caché local en C#.
    /// </summary>
    public sealed class SpacetimeRoomDirectoryAdapter : IRoomDirectoryService, IDisposable
    {
        #region Referencias
        private readonly ISpacetimeCoreDriver _driver;
        #endregion

        #region Configuracion
        private const int DefaultReducerWaitTimeoutMs = 10000;
        #endregion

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

        #region Propiedades
        /// <inheritdoc />
        public string LocalIdentity => _driver.LocalIdentity;

        /// <inheritdoc />
        public bool IsLocalPlayerHost
        {
            get
            {
                string localId = _driver.LocalIdentity;
                if (string.IsNullOrEmpty(localId))
                {
                    return false;
                }

                IReadOnlyList<LobbyMemberDTO> members = _driver.GetMyLobbyMembersSnapshot();
                for (int i = 0; i < members.Count; i++)
                {
                    if (string.Equals(members[i].Identity, localId, StringComparison.OrdinalIgnoreCase))
                    {
                        return members[i].Role == LobbyRole.Host;
                    }
                }

                return false;
            }
        }

        /// <inheritdoc />
        public RoomDescriptor? CurrentRoom => _driver.GetMyRoomSnapshot();

        /// <inheritdoc />
        public TransportHandoverTicket? CurrentTransportTicket => _driver.GetMyTransportTicketSnapshot();
        #endregion

        #region Inicio
        /// <summary>
        /// Crea el adaptador de directorio de salas suscribiéndose a los eventos del driver inyectado.
        /// </summary>
        public SpacetimeRoomDirectoryAdapter(ISpacetimeCoreDriver driver)
        {
            _driver = driver ?? throw new ArgumentNullException(nameof(driver));
            _driver.OnPublicRoomsChanged += HandlePublicRoomsChanged;
            _driver.OnMyRoomUpdated += HandleMyRoomUpdated;
            _driver.OnMyLobbyMembersUpdated += HandleMyLobbyMembersUpdated;
            _driver.OnTransportTicketUpdated += HandleTransportTicketUpdated;
        }
        #endregion

        #region Logica
        /// <inheritdoc />
        public Task SetProfileAsync(string displayName, ushort avatarId = 0, CancellationToken cancellationToken = default)
        {
            _driver.CallSetProfile(displayName, avatarId);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public async Task<RoomDescriptor?> CreateRoomAsync(
            string displayName,
            string region,
            string appVersion,
            string gameModeId,
            byte maxPlayers,
            bool isPrivate,
            bool allowLateJoin,
            CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<RoomDescriptor?> tcs = new TaskCompletionSource<RoomDescriptor?>();

            void HandleRoom(RoomDescriptor? room)
            {
                if (room.HasValue && !string.IsNullOrEmpty(room.Value.RoomCode))
                {
                    tcs.TrySetResult(room);
                }
            }

            void HandleError(string error) => tcs.TrySetException(new InvalidOperationException(error));

            _driver.OnMyRoomUpdated += HandleRoom;
            _driver.OnReducerError += HandleError;
            try
            {
                _driver.CallCreateLobby(displayName, region, appVersion, gameModeId, maxPlayers, isPrivate, allowLateJoin);

                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(DefaultReducerWaitTimeoutMs);
                using (timeoutCts.Token.Register(() => tcs.TrySetResult(_driver.GetMyRoomSnapshot())))
                {
                    return await tcs.Task;
                }
            }
            finally
            {
                _driver.OnMyRoomUpdated -= HandleRoom;
                _driver.OnReducerError -= HandleError;
            }
        }

        /// <inheritdoc />
        public async Task<bool> JoinRoomByCodeAsync(
            string roomCode,
            string appVersion = "",
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(roomCode))
            {
                return false;
            }

            string normalized = roomCode.Trim().ToUpperInvariant();
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();

            void HandleRoom(RoomDescriptor? room)
            {
                if (room.HasValue && string.Equals(room.Value.RoomCode, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    tcs.TrySetResult(true);
                }
            }

            void HandleError(string error) => tcs.TrySetException(new InvalidOperationException(error));

            _driver.OnMyRoomUpdated += HandleRoom;
            _driver.OnReducerError += HandleError;
            try
            {
                _driver.CallJoinLobbyByCode(normalized, appVersion);

                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(DefaultReducerWaitTimeoutMs);
                using (timeoutCts.Token.Register(() => tcs.TrySetResult(false)))
                {
                    return await tcs.Task;
                }
            }
            finally
            {
                _driver.OnMyRoomUpdated -= HandleRoom;
                _driver.OnReducerError -= HandleError;
            }
        }

        /// <inheritdoc />
        public Task LeaveRoomAsync(CancellationToken cancellationToken = default)
        {
            _driver.CallLeaveLobby();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task SetReadyAsync(bool isReady, CancellationToken cancellationToken = default)
        {
            _driver.CallSetReady(isReady);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task StartMatchAsync(CancellationToken cancellationToken = default)
        {
            _driver.CallStartMatch();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task PublishTransportTicketAsync(TransportHandoverTicket ticket, CancellationToken cancellationToken = default)
        {
            _driver.CallPublishTransport(ticket.RoomId, ticket);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public IReadOnlyList<RoomDescriptor> GetCachedOpenRooms()
        {
            return _driver.GetOpenRoomsSnapshot()
                .OrderByDescending(room => room.CurrentPlayers)
                .ThenBy(room => room.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <inheritdoc />
        public IReadOnlyList<LobbyMemberDTO> GetCurrentLobbyMembers()
        {
            return _driver.GetMyLobbyMembersSnapshot()
                .OrderBy(member => member.SlotIndex)
                .ToList();
        }

        /// <summary>Libera las suscripciones hacia el driver para evitar fugas de memoria.</summary>
        public void Dispose()
        {
            _driver.OnPublicRoomsChanged -= HandlePublicRoomsChanged;
            _driver.OnMyRoomUpdated -= HandleMyRoomUpdated;
            _driver.OnMyLobbyMembersUpdated -= HandleMyLobbyMembersUpdated;
            _driver.OnTransportTicketUpdated -= HandleTransportTicketUpdated;
        }

        private void HandlePublicRoomsChanged() => OnOpenRoomsUpdated?.Invoke();
        private void HandleMyRoomUpdated(RoomDescriptor? room) => OnMyRoomChanged?.Invoke(room);
        private void HandleMyLobbyMembersUpdated(IReadOnlyList<LobbyMemberDTO> members) => OnMyLobbyMembersChanged?.Invoke(members);
        private void HandleTransportTicketUpdated(TransportHandoverTicket ticket) => OnTransportTicketReceived?.Invoke(ticket);
        #endregion
    }
}
