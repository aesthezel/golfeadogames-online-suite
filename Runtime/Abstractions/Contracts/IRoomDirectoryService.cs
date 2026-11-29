using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Abstractions.Contracts
{
    /// <summary>
    /// Puerto del Plano de Control de Salas (metajuego, códigos de invitación, perfil y credenciales privadas de transporte).
    /// </summary>
    public interface IRoomDirectoryService
    {
        /// <summary>Se dispara cuando cambia el estado de la sala en la que participa el jugador local.</summary>
        event Action<RoomDescriptor?> OnMyRoomChanged;

        /// <summary>Se dispara cuando cambia la lista de miembros de la sala actual.</summary>
        event Action<IReadOnlyList<LobbyMemberDTO>> OnMyLobbyMembersChanged;

        /// <summary>Se dispara al recibir o actualizar el ticket de transporte (incluida migración de Host).</summary>
        event Action<TransportHandoverTicket> OnTransportTicketReceived;

        /// <summary>Se dispara cuando se actualiza el listado público de salas abiertas.</summary>
        event Action OnOpenRoomsUpdated;

        /// <summary>Identidad del jugador local en el plano de control.</summary>
        string LocalIdentity { get; }

        /// <summary>Indica si el jugador local es actualmente el Host de la sala.</summary>
        bool IsLocalPlayerHost { get; }

        /// <summary>Sala actual en la que participa el jugador local, si existe.</summary>
        RoomDescriptor? CurrentRoom { get; }

        /// <summary>Último ticket de transporte recibido para la sala actual.</summary>
        TransportHandoverTicket? CurrentTransportTicket { get; }

        /// <summary>Actualiza el nombre visible y avatar del jugador local en el backend.</summary>
        Task SetProfileAsync(string displayName, ushort avatarId = 0, CancellationToken cancellationToken = default);

        /// <summary>Crea una nueva sala en el directorio del backend y devuelve sus metadatos cuando está lista.</summary>
        Task<RoomDescriptor?> CreateRoomAsync(
            string displayName,
            string region,
            string appVersion,
            string gameModeId,
            byte maxPlayers,
            bool isPrivate,
            bool allowLateJoin,
            CancellationToken cancellationToken = default);

        /// <summary>Se une a una sala existente mediante su código de invitación validando versión.</summary>
        Task<bool> JoinRoomByCodeAsync(
            string roomCode,
            string appVersion = "",
            CancellationToken cancellationToken = default);

        /// <summary>Abandona la sala actual.</summary>
        Task LeaveRoomAsync(CancellationToken cancellationToken = default);

        /// <summary>Marca el estado de listo/no listo del jugador local en el lobby.</summary>
        Task SetReadyAsync(bool isReady, CancellationToken cancellationToken = default);

        /// <summary>Marca el inicio de la partida en la sala actual (exclusivo del Host).</summary>
        Task StartMatchAsync(CancellationToken cancellationToken = default);

        /// <summary>Publica o actualiza la credencial privada del Relay para los miembros de la sala.</summary>
        Task PublishTransportTicketAsync(TransportHandoverTicket ticket, CancellationToken cancellationToken = default);

        /// <summary>Devuelve una instantánea ordenada de las salas públicas abiertas en caché local.</summary>
        IReadOnlyList<RoomDescriptor> GetCachedOpenRooms();

        /// <summary>Devuelve los miembros actuales de la sala del jugador local ordenados por SlotIndex.</summary>
        IReadOnlyList<LobbyMemberDTO> GetCurrentLobbyMembers();
    }
}
